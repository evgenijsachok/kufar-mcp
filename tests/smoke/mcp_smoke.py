"""Minimal MCP stdio client: runs a scenario of tool calls against KufarMcp and checks simple expectations.

Usage: python -X utf8 mcp_smoke.py <path-to-KufarMcp.exe> <scenario.json> [--verbose]
"""
import json
import os
import subprocess
import sys


def main() -> int:
    # Windows CreateProcess rejects relative paths with forward slashes.
    exe, scenario_path = os.path.abspath(sys.argv[1]), sys.argv[2]
    verbose = "--verbose" in sys.argv
    with open(scenario_path, encoding="utf-8") as f:
        steps = json.load(f)

    proc = subprocess.Popen([exe], stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=subprocess.DEVNULL)
    next_id = 0

    def rpc(method, params=None, notify=False):
        nonlocal next_id
        msg = {"jsonrpc": "2.0", "method": method}
        if params is not None:
            msg["params"] = params
        if not notify:
            next_id += 1
            msg["id"] = next_id
        proc.stdin.write((json.dumps(msg) + "\n").encode())
        proc.stdin.flush()
        while not notify:
            reply = json.loads(proc.stdout.readline())
            if reply.get("id") == next_id:
                return reply

    rpc("initialize", {"protocolVersion": "2025-06-18", "capabilities": {}, "clientInfo": {"name": "smoke", "version": "1"}})
    rpc("notifications/initialized", notify=True)

    failures = 0
    for step in steps:
        if step["tool"] == "tools/list":
            names = [t["name"] for t in rpc("tools/list")["result"]["tools"]]
            text, is_error = json.dumps(names), False
        else:
            result = rpc("tools/call", {"name": step["tool"], "arguments": step.get("args", {})}).get("result", {})
            text = "".join(c.get("text", "") for c in result.get("content", []))
            is_error = bool(result.get("isError"))

        expect = step.get("expect", {})
        problems = []
        if is_error != expect.get("error", False):
            problems.append(f"isError={is_error}")
        problems += [f"missing {s!r}" for s in expect.get("contains", []) if s not in text]
        problems += [f"unexpected {s!r}" for s in expect.get("not_contains", []) if s in text]

        status = "PASS" if not problems else "FAIL"
        failures += bool(problems)
        print(f"{status} {step.get('id', '')} {step['tool']} {'; '.join(problems)}")
        if verbose or problems:
            print("     " + text[:600].replace("\n", " "))

    proc.stdin.close()
    proc.terminate()
    print(f"\n{len(steps) - failures}/{len(steps)} passed")
    return 1 if failures else 0


if __name__ == "__main__":
    sys.exit(main())
