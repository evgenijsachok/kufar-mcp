using System.ComponentModel;
using System.Text.Json.Nodes;
using KufarMcp.Infrastructure;
using ModelContextProtocol.Server;

namespace KufarMcp.Tools;

/// <summary>Kufar chat (Сообщения): reading goes through the API, sending through the browser.</summary>
[McpServerToolType]
public static class MessagingTools
{
    private const string Base = "/messaging-api";

    [McpServerTool(Name = "get_unread_count", ReadOnly = true)]
    [Description("Number of unread chat messages.")]
    public static async Task<string> GetUnreadCount(KufarApi api, CancellationToken ct = default) =>
        Json.Out(await api.GetAsync($"{Base}/v1/counter", auth: true, ct: ct));

    [McpServerTool(Name = "list_conversations", ReadOnly = true)]
    [Description("Chat conversations, most recent first: the ad discussed, the other participant, last message, unseen count.")]
    public static async Task<string> ListConversations(
        KufarApi api,
        int limit = 20,
        int offset = 0,
        [Description("Only conversations with unseen messages.")] bool unreadOnly = false,
        CancellationToken ct = default)
    {
        var node = await api.GetAsync(
            $"{Base}/v4/conversations?limit={Math.Clamp(limit, 1, 50)}&offset={Math.Max(offset, 0)}", auth: true, ct: ct);
        var items = AccountMapper.Map(node?["conversations"], AccountMapper.Conversation);
        if (unreadOnly)
            items = new JsonArray([.. items.Where(c => c?["unseen"]?.GetValue<int>() > 0).Select(c => c!.DeepClone())]);
        return Json.Out(new JsonObject { ["offset"] = offset, ["conversations"] = items });
    }

    [McpServerTool(Name = "get_conversation", ReadOnly = true)]
    [Description("One conversation: the ad, the participant and messages (newest first). Use before replying.")]
    public static async Task<string> GetConversation(
        KufarApi api,
        string conversationId,
        int limit = 30,
        int offset = 0,
        CancellationToken ct = default)
    {
        var node = await api.GetAsync(
            $"{Base}/v4/conversations/{Uri.EscapeDataString(conversationId)}/messages?limit={Math.Clamp(limit, 1, 100)}&offset={Math.Max(offset, 0)}",
            auth: true, ct: ct);
        return Json.Out(new JsonObject
        {
            ["conversation"] = node?["conversation_info"] is { } info ? AccountMapper.Conversation(info) : null,
            ["messages"] = AccountMapper.Map(node?["messages"], AccountMapper.Message),
        });
    }

    [McpServerTool(Name = "send_message", OpenWorld = true)]
    [Description("""
        Sends a reply in a Kufar conversation on the user's behalf (via the website in a background browser).
        Show the exact text to the user first and call with confirm=true only after they approve it.
        """)]
    public static async Task<string> SendMessage(
        KufarApi api,
        BrowserAutomation browser,
        string conversationId,
        [Description("Exact message text.")] string text,
        [Description("Must be true; set only after the user approved this exact text.")] bool confirm = false,
        CancellationToken ct = default)
    {
        if (!confirm) return $"Not sent. Show the user this text and ask for approval, then call again with confirm=true:\n{text}";

        var result = await browser.SendMessageAsync(conversationId, text, ct);

        // Verify through the API rather than trusting the UI.
        var latest = await api.GetAsync(
            $"{Base}/v4/conversations/{Uri.EscapeDataString(conversationId)}/messages?limit=5&offset=0", auth: true, ct: ct);
        result["delivered"] = latest?.ToJsonString().Contains(Escape(text.Trim()), StringComparison.Ordinal) ?? false;
        return Json.Out(result);
    }

    // Match the message as it appears inside serialized JSON.
    private static string Escape(string text) => JsonValue.Create(text).ToJsonString()[1..^1];
}
