using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Text.Json;
using ChartQuill.Core.Dom;
using ChartQuill.Core.Engine;
using ChartQuill.Core.Layout;
using ChartQuill.Core.Serialization;

namespace ChartQuill.DesktopHost;

/// <summary>
/// C/S 架构桌面端宿主控制器（面向三类 C/S 医疗厂商对接场景）：
/// 1. 现代 .NET 桌面（WPF / WinForms / Avalonia / WinUI 3）：直接引用 ChartQuillDesktopControl 并在 SkiaSharp / DrawingContext 上绘制 RenderCommand。
/// 2. 混合 C/S 桌面（WebView2 / CEF）：通过 BindHostObject 注入本对象，与 B/S 前端共用同一套页面。
/// 3. 传统原生 C/S 桌面（C++ MFC / Qt / Delphi / PowerBuilder）：通过 Native AOT 编译为原生 DLL，导出标准 C-ABI 函数指针（见 ChartQuillNativeExports）。
/// </summary>
public sealed class ChartQuillDesktopControl : IDisposable
{
    public EmrEditorInstance Engine { get; }

    /// <summary>当文档加载完成时触发（对应 B/S 的 DocumentLoad）</summary>
    public event Action<ChartQuillDesktopControl>? DocumentLoaded;

    /// <summary>当文档内容变更时触发（对应 B/S 的 EventContentChanged）</summary>
    public event Action<ChartQuillDesktopControl>? ContentChanged;

    /// <summary>当输入域被双击时触发（对应 B/S 的 EventElementMouseDblClick）</summary>
    public event Action<ChartQuillDesktopControl, InputFieldPropertiesDto>? InputFieldDoubleClicked;

    public ChartQuillDesktopControl(string controlId = "cs-desktop-writer")
    {
        Engine = new EmrEditorInstance(controlId);
    }

    public bool LoadDocumentFromString(string content, string format = "xml", string? specifyLoadPart = null)
    {
        bool ok = Engine.LoadDocumentFromString(content, format, specifyLoadPart);
        if (ok) DocumentLoaded?.Invoke(this);
        return ok;
    }

    public string SaveDocumentToString(string format = "xml", bool commitUserTrace = false, bool outputFormatXml = true)
    {
        var fmt = format.ToLowerInvariant() switch
        {
            "json" => EmrDocumentFormat.Json,
            "html" => EmrDocumentFormat.Html,
            "text" => EmrDocumentFormat.Text,
            _ => EmrDocumentFormat.Xml
        };

        return Engine.SaveDocumentToString(new EmrSaveOptions
        {
            FileFormat = fmt,
            CommitUserTrace = commitUserTrace,
            OutputFormatXml = outputFormatXml
        });
    }

    public bool SetFieldValue(string elementId, string? newValue, string? newText)
    {
        bool ok = Engine.SetElementInnerValueStringById(elementId, newValue, newText);
        if (ok) ContentChanged?.Invoke(this);
        return ok;
    }

    /// <summary>
    /// 处理桌面端画布（GDI+ / WPF / Skia）鼠标双击事件，自动命中输入域并触发弹窗事件
    /// </summary>
    public InputFieldPropertiesDto? HandleCanvasDoubleClick(int pageIndex, double x, double y)
    {
        var hit = PageLayoutEngine.HitTest(Engine.CurrentLayout, pageIndex, x, y);
        if (hit?.ElementId is not null)
        {
            Engine.FocusElementById(hit.ElementId);
            var field = Engine.GetCurrentInputField();
            if (field is not null)
            {
                InputFieldDoubleClicked?.Invoke(this, field);
                return field;
            }
        }
        return null;
    }

    /// <summary>
    /// 将当前排版结果交给任意桌面渲染器（GDI+ Graphics / Skia SKCanvas / WPF DrawingContext）进行绘制
    /// </summary>
    public void RenderPage(int pageIndex, IChartQuillCanvasSurface surface)
    {
        if (pageIndex < 0 || pageIndex >= Engine.CurrentLayout.Pages.Count) return;
        var page = Engine.CurrentLayout.Pages[pageIndex];
        surface.BeginPage(page.Width, page.Height);
        foreach (var cmd in page.Commands)
        {
            surface.ExecuteCommand(cmd);
        }
        surface.EndPage();
    }

    /// <summary>
    /// 将指定页渲染为高质量矢量 SVG 字符串（开箱即用：可直接用于 WPF/WinForms/Qt/打印预览/PDF 转换）
    /// </summary>
    public string RenderPageToSvg(int pageIndex)
    {
        var svgSurface = new ChartQuillSvgCanvasSurface();
        RenderPage(pageIndex, svgSurface);
        return svgSurface.GetSvg();
    }

    public bool HandleTextInput(string text)
    {
        bool ok = Engine.InsertTextAtCaret(text);
        if (ok) ContentChanged?.Invoke(this);
        return ok;
    }

    public bool HandleKeyDown(string key)
    {
        bool ok = Engine.HandleEditorKey(key);
        if (ok) ContentChanged?.Invoke(this);
        return ok;
    }

    public (int TotalMatches, int CurrentIndex) FindText(string query, bool matchCase = false)
    {
        var r = Engine.FindText(query, matchCase);
        return (r.TotalMatches, r.CurrentIndex);
    }

    public int ReplaceAll(string query, string replacement, bool matchCase = false)
    {
        int count = Engine.ReplaceAllText(query, replacement, matchCase);
        if (count > 0) ContentChanged?.Invoke(this);
        return count;
    }

    public void Dispose()
    {
    }
}

/// <summary>
/// 内置零依赖矢量 SVG 渲染器实现（演示 IChartQuillCanvasSurface 适配器并可供 C/S 与后端无头渲染直接使用）
/// </summary>
public sealed class ChartQuillSvgCanvasSurface : IChartQuillCanvasSurface
{
    private readonly System.Text.StringBuilder _sb = new();
    private readonly Dictionary<(double Left, double Right, double Top, double Bottom), int> _clips = [];
    private double _pageWidth;

    public void BeginPage(double width, double height)
    {
        _sb.Clear();
        _clips.Clear();
        _pageWidth = width;
        _sb.AppendLine($"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{width}\" height=\"{height}\" viewBox=\"0 0 {width} {height}\">");
    }

    public void ExecuteCommand(RenderCommand cmd)
    {
        static string Esc(string? s) => string.IsNullOrEmpty(s) ? "" : System.Net.WebUtility.HtmlEncode(s);
        if (cmd.ClipBottom is double bottom)
        {
            var clip = (Left: cmd.ClipLeft ?? 0, Right: cmd.ClipRight ?? _pageWidth, Top: cmd.ClipTop ?? 0, Bottom: bottom);
            if (!_clips.TryGetValue(clip, out int clipIndex))
            {
                clipIndex = _clips.Count;
                _clips.Add(clip, clipIndex);
                _sb.AppendLine(FormattableString.Invariant($"  <defs><clipPath id=\"row-clip-{clipIndex}\"><rect x=\"{clip.Left}\" y=\"{clip.Top}\" width=\"{clip.Right - clip.Left}\" height=\"{bottom - clip.Top}\" /></clipPath></defs>"));
            }
            _sb.AppendLine($"  <g clip-path=\"url(#row-clip-{clipIndex})\">");
        }
        switch (cmd.Kind)
        {
            case RenderCommandKind.PagePaper:
            case RenderCommandKind.FillRect:
            case RenderCommandKind.DrawSelectionHighlight:
            case RenderCommandKind.DrawContinuePrintMask:
                _sb.AppendLine($"  <rect x=\"{cmd.X}\" y=\"{cmd.Y}\" width=\"{cmd.Width}\" height=\"{cmd.Height}\" fill=\"{Esc(cmd.Color)}\" />");
                break;
            case RenderCommandKind.StrokeRect:
                _sb.AppendLine($"  <rect x=\"{cmd.X}\" y=\"{cmd.Y}\" width=\"{cmd.Width}\" height=\"{cmd.Height}\" fill=\"none\" stroke=\"{Esc(cmd.Color)}\" stroke-width=\"1\" />");
                break;
            case RenderCommandKind.DrawLine:
            case RenderCommandKind.DrawRevisionStrike:
            case RenderCommandKind.DrawRevisionUnderline:
                _sb.AppendLine($"  <line x1=\"{cmd.X}\" y1=\"{cmd.Y}\" x2=\"{cmd.X + cmd.Width}\" y2=\"{cmd.Y}\" stroke=\"{Esc(cmd.Color)}\" stroke-width=\"{Math.Max(1, cmd.Height)}\" />");
                break;
            case RenderCommandKind.DrawDiagonalLine:
                _sb.AppendLine($"  <line x1=\"{cmd.X}\" y1=\"{cmd.Y}\" x2=\"{cmd.X + cmd.Width}\" y2=\"{cmd.Y + cmd.Height}\" stroke=\"{Esc(cmd.Color)}\" stroke-width=\"1\" />");
                break;
            case RenderCommandKind.DrawImage when !string.IsNullOrEmpty(cmd.ExtraPayload):
                _sb.AppendLine($"  <image x=\"{cmd.X}\" y=\"{cmd.Y}\" width=\"{cmd.Width}\" height=\"{cmd.Height}\" href=\"{Esc(cmd.ExtraPayload)}\" preserveAspectRatio=\"xMidYMid meet\" />");
                break;
            case RenderCommandKind.DrawText:
            case RenderCommandKind.DrawInputFieldBracket:
                if (!string.IsNullOrEmpty(cmd.Text))
                {
                    var weight = cmd.Bold ? " font-weight=\"bold\"" : "";
                    var style = cmd.Italic ? " font-style=\"italic\"" : "";
                    var length = cmd.TextMaxWidth is double maximumWidth && cmd.Width > maximumWidth
                        ? FormattableString.Invariant($" textLength=\"{maximumWidth}\" lengthAdjust=\"spacingAndGlyphs\"") : "";
                    double textY = cmd.Y + (cmd.TextBaselineOffset ?? cmd.FontSize);
                    _sb.AppendLine($"  <text x=\"{cmd.X}\" y=\"{textY}\" font-family=\"{Esc(cmd.FontName ?? "SimSun")}\" font-size=\"{cmd.FontSize}\" fill=\"{Esc(cmd.Color)}\"{weight}{style}{length}>{Esc(cmd.Text)}</text>");
                }
                break;
        }
        if (cmd.ClipBottom.HasValue) _sb.AppendLine("  </g>");
    }

    public void EndPage() => _sb.AppendLine("</svg>");
    public string GetSvg() => _sb.ToString();
}

/// <summary>
/// 桌面端渲染画布抽象接口（只需 30 行代码即可适配 WinForms GDI+、WPF DrawingContext 或 SkiaSharp SKCanvas）
/// </summary>
public interface IChartQuillCanvasSurface
{
    void BeginPage(double width, double height);
    void ExecuteCommand(RenderCommand command);
    void EndPage();
}

/// <summary>
/// 原生 C-ABI 导出接口（支持 `dotnet publish -p:PublishAot=true` 生成无依赖原生 Win32/x64 动态库 `ChartQuill.DesktopHost.dll`）
/// 供医院老旧 C/S HIS 客户端（Delphi / PowerBuilder / C++ MFC / Qt / VB6）直接通过 LoadLibrary + GetProcAddress 调用
/// </summary>
public static class ChartQuillNativeExports
{
    private static readonly ConcurrentDictionary<int, ChartQuillDesktopControl> NativeHandles = new();
    private static int _nextHandle;

    [UnmanagedCallersOnly(EntryPoint = "ChartQuill_Create")]
    public static int Create()
    {
        int handle = Interlocked.Increment(ref _nextHandle);
        NativeHandles[handle] = new ChartQuillDesktopControl($"native_{handle}");
        return handle;
    }

    [UnmanagedCallersOnly(EntryPoint = "ChartQuill_Destroy")]
    public static void Destroy(int handle)
    {
        if (NativeHandles.TryRemove(handle, out var ctrl))
        {
            ctrl.Dispose();
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "ChartQuill_LoadXmlUtf8")]
    public static int LoadXmlUtf8(int handle, IntPtr utf8XmlPtr)
    {
        if (!NativeHandles.TryGetValue(handle, out var ctrl) || utf8XmlPtr == IntPtr.Zero)
            return 0;
        var xml = Marshal.PtrToStringUTF8(utf8XmlPtr) ?? string.Empty;
        return ctrl.LoadDocumentFromString(xml, "xml") ? 1 : 0;
    }

    [UnmanagedCallersOnly(EntryPoint = "ChartQuill_SaveToUtf8")]
    public static IntPtr SaveToUtf8(int handle, IntPtr utf8FormatPtr)
    {
        if (!NativeHandles.TryGetValue(handle, out var ctrl))
            return IntPtr.Zero;
        var fmt = utf8FormatPtr != IntPtr.Zero ? (Marshal.PtrToStringUTF8(utf8FormatPtr) ?? "xml") : "xml";
        var output = ctrl.SaveDocumentToString(fmt);
        return Marshal.StringToCoTaskMemUTF8(output);
    }

    [UnmanagedCallersOnly(EntryPoint = "ChartQuill_GetLayoutJsonUtf8")]
    public static IntPtr GetLayoutJsonUtf8(int handle)
    {
        if (!NativeHandles.TryGetValue(handle, out var ctrl))
            return IntPtr.Zero;
        var json = JsonSerializer.Serialize(ctrl.Engine.CurrentLayout, EmrEngineJsonContext.Default.DocumentLayoutResult);
        return Marshal.StringToCoTaskMemUTF8(json);
    }

    [UnmanagedCallersOnly(EntryPoint = "ChartQuill_FreeString")]
    public static void FreeString(IntPtr ptr)
    {
        if (ptr != IntPtr.Zero)
        {
            Marshal.FreeCoTaskMem(ptr);
        }
    }
}
