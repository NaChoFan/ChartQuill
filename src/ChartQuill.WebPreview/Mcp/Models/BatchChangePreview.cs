namespace ChartQuill.WebPreview.Mcp.Models;

/// <summary>一组字段修改的预览，整批共享版本和一次性确认令牌。</summary>
public sealed record BatchChangePreview
{
    /// <summary>十分钟内可使用一次的服务器令牌。</summary>
    public required string PreviewToken { get; init; }
    /// <summary>预览对应的完整病历版本。</summary>
    public required string Version { get; init; }
    /// <summary>整批修改的失效时间。</summary>
    public required DateTimeOffset ExpiresAt { get; init; }
    /// <summary>逐项显示的稳定字段标识、旧值、新值和选择理由。</summary>
    public required IReadOnlyList<PlannedFieldChange> Changes { get; init; }
    public IReadOnlyList<UnchangedField> Unchanged { get; init; } = [];
}

public sealed record UnchangedField(string Name, string Text);
