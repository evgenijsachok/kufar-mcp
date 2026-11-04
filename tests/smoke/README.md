# Smoke-тесты через MCP

Небольшой клиент `mcp_smoke.py` запускает сервер по stdio и выполняет сценарий вызовов инструментов
с простыми проверками (`error`, `contains`, `not_contains`). Каталог кейсов — [../TEST_CASES.md](../TEST_CASES.md).

```bash
dotnet build
```

Каталог, без входа:

```bash
python -X utf8 tests/smoke/mcp_smoke.py src/KufarMcp/bin/Debug/net10.0/KufarMcp.exe tests/smoke/public.json
```

Аккаунт, только чтение (нужен `KufarMcp login`):

```bash
python -X utf8 tests/smoke/mcp_smoke.py src/KufarMcp/bin/Debug/net10.0/KufarMcp.exe tests/smoke/account-read.json
```

`--verbose` печатает ответы. Сценарии намеренно не меняют аккаунт: изменяющие кейсы (TC-40…TC-45, TC-50…TC-52)
запускаются вручную и только с согласия владельца аккаунта.
