namespace ChartQuill.WebPreview.Mcp.Models;

/// <summary>由 AI 选择并经服务器校验的单项改写，不允许客户端指定文件或就诊范围。</summary>
public sealed record PlannedFieldChange
{
    /// <summary>编辑器字段的稳定标识。</summary>
    public required string NodeId { get; init; }
    /// <summary>编辑器返回的实际字段名称，供用户核对定位。</summary>
    public required string Name { get; init; }
    /// <summary>预览时读取的实际旧显示值。</summary>
    public required string OriginalText { get; init; }
    /// <summary>待确认的新显示文字。</summary>
    public required string NewText { get; init; }
    /// <summary>待确认的结构化值；字典字段使用服务器按选项匹配的编码。</summary>
    public required string NewValue { get; init; }
    /// <summary>AI 对字段选择和改写的简短理由，不作为授权依据。</summary>
    public required string Reason { get; init; }
    public bool ImplicitChoiceChange { get; init; }
}
