using System.Text.Json;
using ChartQuill.WebPreview.Drafts.Models;

namespace ChartQuill.WebPreview.Drafts.Services;

/// <summary>将本机演示病历按版本保存，原子更新最新指针；不承担真实病历的送审或签名。</summary>
public sealed class DemoDraftStore
{
    private readonly string? directory;
    private SavedDemoDraft? sessionDraft;
    private readonly object gate = new();
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    internal DemoDraftStore() { }

    /// <summary>初始化独立保存目录；调用方必须提供宿主配置的目录，不能来自浏览器参数。</summary>
    /// <param name="directory">本机演示数据的绝对目录。</param>
    public DemoDraftStore(string directory)
    {
        this.directory = Path.GetFullPath(directory);
    }

    /// <summary>读取最近一次完整保存；没有保存时返回空，损坏文件不回退到样例掩盖错误。</summary>
    /// <returns>最近的完整病历版本，或尚未保存时的空值。</returns>
    public SavedDemoDraft? Read()
    {
        lock (gate)
        {
            if (directory is null) return sessionDraft;
            var head = Path.Combine(directory, "latest.json");
            return File.Exists(head) ? JsonSerializer.Deserialize<SavedDemoDraft>(File.ReadAllText(head), JsonOptions)
                ?? throw new InvalidDataException("保存的病历无法读取。") : null;
        }
    }

    /// <summary>核对客户端版本后写入不可变 XML 和完整 JSON，最后原子替换最新指针。</summary>
    /// <param name="xml">当前合成病历的完整 XML。</param>
    /// <param name="expectedRevision">浏览器最近读到的保存版本；首次保存使用空值。</param>
    /// <returns>已经写入磁盘的版本。</returns>
    /// <exception cref="InvalidOperationException">其他窗口已经保存了更新版本，拒绝覆盖。</exception>
    public SavedDemoDraft Save(string xml, string? expectedRevision)
    {
        lock (gate)
        {
            if (!string.Equals(Read()?.Revision, expectedRevision, StringComparison.Ordinal))
                throw new InvalidOperationException("已有较新保存。请先下载当前 XML，再重开已保存病历核对。");
            var saved = new SavedDemoDraft { Revision = Guid.NewGuid().ToString("N"), SavedAt = DateTimeOffset.UtcNow, Xml = xml };
            if (directory is null) return sessionDraft = saved;
            Directory.CreateDirectory(directory);
            // 每个版本都保留 XML；指针失败时旧版本仍可读，避免覆盖唯一副本。
            File.WriteAllText(Path.Combine(directory, saved.Revision + ".xml"), xml);
            var temporary = Path.Combine(directory, saved.Revision + ".json.tmp");
            File.WriteAllText(temporary, JsonSerializer.Serialize(saved, JsonOptions));
            File.Move(temporary, Path.Combine(directory, "latest.json"), overwrite: true);
            return saved;
        }
    }
}
