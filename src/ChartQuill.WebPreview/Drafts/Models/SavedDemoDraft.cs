namespace ChartQuill.WebPreview.Drafts.Models;

/// <summary>本机合成病历的不可变保存版本；版本号用于阻止其他标签页覆盖较新的保存。</summary>
public sealed record SavedDemoDraft
{
    /// <summary>服务器生成的版本号，同时对应保存目录中的 XML 文件名，不接收客户端路径。</summary>
    public required string Revision { get; init; }

    /// <summary>实际完成保存的 UTC 时间，用于向演示者反馈文件已落盘。</summary>
    public required DateTimeOffset SavedAt { get; init; }

    /// <summary>完整 XML，包含结构化字段和修订留痕，仅保存到当前本机演示目录。</summary>
    public required string Xml { get; init; }
}
