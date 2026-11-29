using System.Text.Json;

namespace ChartQuill.Mcp.Protocol;

/// <summary>病历工具和宿主之间的边界；协议层不直接访问病历文件或临床后端。</summary>
public interface IEditorToolExecutor
{
    /// <summary>按已发现的工具名查询病历或创建待复核预览。</summary>
    /// <param name="name">tools/list 已声明的工具名称。</param>
    /// <param name="arguments">符合工具输入契约的参数。</param>
    /// <param name="serverAddress">本机 HTTP 地址，用于生成可打开的复核链接。</param>
    /// <returns>可序列化的工具结果；失败时抛出可读异常，由协议层返回 isError。</returns>
    object Execute(string name, JsonElement arguments, Uri serverAddress);
}
