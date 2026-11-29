using System.Text.Json;

namespace ChartQuill.Mcp.Protocol;

/// <summary>无会话的 MCP JSON-RPC 协议处理器；由宿主提供受控本机 HTTP 传输。</summary>
/// <param name="executor">具有文档范围、确认和版本校验的工具执行器。</param>
public sealed class EditorMcpServer(IEditorToolExecutor executor)
{
    private const string LatestProtocolVersion = "2025-11-25";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static bool SupportsVersion(string version) => version is LatestProtocolVersion or "2025-06-18" or "2025-03-26";

    /// <summary>处理初始化、工具发现及调用；通知返回空，传输层应响应 202。</summary>
    /// <param name="request">一个 JSON-RPC 请求，不支持批量或服务端主动请求。</param>
    /// <param name="serverAddress">当前本机服务地址。</param>
    /// <returns>JSON-RPC 响应对象；无 id 通知返回空。</returns>
    public object? Handle(JsonElement request, Uri serverAddress)
    {
        if (request.ValueKind != JsonValueKind.Object || !request.TryGetProperty("jsonrpc", out var protocol) ||
            protocol.ValueKind != JsonValueKind.String || protocol.GetString() != "2.0")
            return new { jsonrpc = "2.0", id = (object?)null, error = new { code = -32600, message = "Invalid Request" } };
        if (!request.TryGetProperty("id", out var id)) return null;
        if (id.ValueKind is not (JsonValueKind.Number or JsonValueKind.String or JsonValueKind.Null) ||
            !request.TryGetProperty("method", out var methodElement) || methodElement.ValueKind != JsonValueKind.String)
            return new { jsonrpc = "2.0", id = (object?)null, error = new { code = -32600, message = "Invalid Request" } };
        // HTTP 响应在请求 JsonDocument 释放之后序列化，必须复制 id 的底层数据。
        var replyId = id.Clone();
        var method = methodElement.GetString();
        object result;
        switch (method)
        {
            case "initialize":
                var preferredVersion = request.TryGetProperty("params", out var options) && options.ValueKind == JsonValueKind.Object &&
                    options.TryGetProperty("protocolVersion", out var requestedVersion) && requestedVersion.ValueKind == JsonValueKind.String
                    ? requestedVersion.GetString()! : "";
                result = new
                {
                    protocolVersion = SupportsVersion(preferredVersion) ? preferredVersion : LatestProtocolVersion,
                    capabilities = new { tools = new { listChanged = false } },
                    serverInfo = new { name = "chartquill-writer-demo", version = "0.2.0" },
                    instructions = "仅支持 synthetic-outpatient 合成草稿。先读取字段，按用户意图生成预览，向用户提供复核链接。复核、应用、保存和撤销在病历工作台进行。"
                };
                break;
            case "ping": result = new { }; break;
            case "tools/list": result = new { tools = EditorToolCatalog.Create() }; break;
            case "tools/call":
                try
                {
                    var parameters = request.GetProperty("params");
                    var payload = executor.Execute(parameters.GetProperty("name").GetString() ?? "", parameters.GetProperty("arguments"), serverAddress);
                    result = new { content = new[] { new { type = "text", text = JsonSerializer.Serialize(payload, JsonOptions) } }, structuredContent = payload, isError = false };
                }
                catch (Exception error) when (error is InvalidOperationException or ArgumentException or KeyNotFoundException or JsonException)
                {
                    result = new { content = new[] { new { type = "text", text = error.Message } }, isError = true };
                }
                break;
            default: return new { jsonrpc = "2.0", id = replyId, error = new { code = -32601, message = "Method not found" } };
        }
        return new { jsonrpc = "2.0", id = replyId, result };
    }
}
