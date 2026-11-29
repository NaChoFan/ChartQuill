namespace ChartQuill.Mcp.Protocol;

/// <summary>智能体可以查询文档或生成预览。应用、保存和撤销由病历工作台处理。</summary>
public static class EditorToolCatalog
{
    public const string DocumentId = "synthetic-outpatient";
    public const string InspectDocument = "editor_inspect_document";
    public const string PreviewChanges = "editor_preview_changes";
    public const string Validate = "editor_validate";

    public static object[] Create() =>
    [
        Tool(InspectDocument, "读取当前合成病历的版本和真实字段，包括稳定标识、名称、已有内容、字典选项、复选和单选项的当前状态及只读状态。修改前先调用此工具。"),
        Tool(PreviewChanges, "用刚读取的版本预览一组字段修改，返回逐项差异和人工复核链接。按用户明确要求选字段、保留其余事实。字段指代不明时先问用户。请将复核链接交给用户。", new Dictionary<string, object>
        {
            ["expectedVersion"] = new { type = "string", minLength = 1 },
            ["changes"] = new
            {
                type = "array", minItems = 1, maxItems = 8,
                items = new
                {
                    type = "object",
                    properties = new
                    {
                        nodeId = new { type = "string", minLength = 1 },
                        newText = new { type = "string", maxLength = 4000, description = "修改后的完整值。清空非必填字段时传空字符串。字典字段使用选项文本或编码。复选和单选项用字符串 true 选中，false 取消。选择单选项时，同组其他选项由工具取消。" },
                        reason = new { type = "string", minLength = 1, maxLength = 500 }
                    },
                    required = new[] { "nodeId", "newText", "reason" },
                    additionalProperties = false
                }
            }
        }),
        Tool(Validate, "校验当前合成草稿的必填和范围错误。")
    ];

    private static object Tool(string name, string description, Dictionary<string, object>? extraProperties = null)
    {
        var properties = new Dictionary<string, object>
        {
            ["documentId"] = new { type = "string", @enum = new[] { DocumentId } }
        };
        if (extraProperties is not null)
            foreach (var property in extraProperties)
                properties.Add(property.Key, property.Value);

        return new
        {
            name, description,
            inputSchema = new { type = "object", properties, required = properties.Keys, additionalProperties = false },
            annotations = new { readOnlyHint = true, destructiveHint = false, openWorldHint = false }
        };
    }
}
