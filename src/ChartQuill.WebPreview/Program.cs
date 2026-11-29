using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.WebUtilities;
using ChartQuill.Core.Dom;
using ChartQuill.Core.Engine;
using ChartQuill.Core.Layout;
using ChartQuill.Core.Serialization;
using ChartQuill.WebPreview;
using ChartQuill.WebPreview.Drafts.Services;
using ChartQuill.Mcp.Protocol;
using ChartQuill.WebPreview.Mcp.Services;
using ChartQuill.WebPreview.Mcp.Models;
using ChartQuill.WebPreview.Ai.Services;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHttpContextAccessor();
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod());
});
var app = builder.Build();
var mcpDemoEnabled = app.Configuration.GetValue<bool?>("ChartQuill:EnableMcpDemo")
    ?? app.Configuration.GetValue<bool>("SunEmr:EnableMcpDemo");
var configuredOrigin = app.Configuration["ChartQuill:PublicDemoOrigin"];
Uri? publicOrigin = null;
if (!string.IsNullOrWhiteSpace(configuredOrigin) &&
    (!mcpDemoEnabled || !Uri.TryCreate(configuredOrigin, UriKind.Absolute, out publicOrigin) ||
     publicOrigin.Scheme is not ("https" or "http") || publicOrigin.PathAndQuery != "/" ||
     publicOrigin.Fragment.Length != 0 || publicOrigin.UserInfo.Length != 0))
    throw new InvalidOperationException("PublicDemoOrigin must be a single HTTP or HTTPS origin, with demo mode enabled.");
var publicWorkspaces = publicOrigin is null ? null : new PublicDemoWorkspaces();
var contextAccessor = app.Services.GetRequiredService<IHttpContextAccessor>();
var draftStore = new DemoDraftStore(Path.Combine(app.Environment.ContentRootPath, mcpDemoEnabled ? "saved-mcp-demo-drafts" : "saved-drafts"));
var requestGate = new SemaphoreSlim(1, 1);
if (publicWorkspaces is not null && app.Configuration.GetValue<bool>("ChartQuill:TrustLoopbackProxy"))
{
    var proxy = new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto };
    proxy.KnownProxies.Clear();
    proxy.KnownIPNetworks.Clear();
    proxy.KnownProxies.Add(IPAddress.Loopback);
    app.UseForwardedHeaders(proxy);
}

static string BaseAddress(HttpRequest request) => $"{request.Scheme}://{request.Host}";

static bool IsLocal(HttpContext context) =>
    context.Connection.RemoteIpAddress is { } address && System.Net.IPAddress.IsLoopback(address) &&
    context.Request.Host.Host is "127.0.0.1" or "localhost" or "::1" or "[::1]";

static bool IsRequestFromWorkbench(HttpContext context) =>
    context.Request.Headers["Sec-Fetch-Site"] == "same-origin" &&
    string.Equals(context.Request.Headers.Origin, BaseAddress(context.Request), StringComparison.OrdinalIgnoreCase);

PublicDemoWorkspaces.Workspace? CurrentWorkspace() =>
    contextAccessor.HttpContext?.Items[PublicDemoWorkspaces.RequestKey] as PublicDemoWorkspaces.Workspace;

DemoDraftStore CurrentDraftStore() => CurrentWorkspace()?.Draft ?? draftStore;

// 同一合成病历的 REST 与 MCP 操作串行，避免保存、预览校验和修改之间发生竞争。
app.Use(async (context, next) =>
{
    var request = context.Request;
    if (mcpDemoEnabled)
    {
        var trustedOrigin = publicOrigin is null ? IsLocal(context) :
            string.Equals(publicOrigin.GetLeftPart(UriPartial.Authority), BaseAddress(request), StringComparison.OrdinalIgnoreCase);
        if (!trustedOrigin)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }
        context.Response.Headers.ContentSecurityPolicy = "frame-ancestors 'none'";
        context.Response.Headers["Referrer-Policy"] = "no-referrer";
        if (publicWorkspaces is not null)
        {
            if (request.Path.StartsWithSegments("/mcp"))
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }
            if (request.Path == "/index.html")
            {
                context.Response.Redirect("/scenario.html");
                return;
            }
        }
        if (request.Path.StartsWithSegments("/api"))
        {
            if (!HttpMethods.IsGet(request.Method) && !IsRequestFromWorkbench(context))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return;
            }
            if (request.Path.StartsWithSegments("/api/emr/load-xml") ||
                request.Path.StartsWithSegments("/api/emr/insert-raw-xml") ||
                request.Path.StartsWithSegments("/api/emr/subdocs") ||
                (publicWorkspaces is not null && request.Path.StartsWithSegments("/api/emr") &&
                    !PublicDemoWorkspaces.SupportsEditorRoute(request.Path)))
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }
        }
        if (publicWorkspaces is not null)
        {
            bool openPage = HttpMethods.IsGet(request.Method) && (request.Path == "/" || request.Path == "/scenario.html");
            bool isApi = request.Path.StartsWithSegments("/api");
            if (openPage || isApi)
            {
                context.Response.Headers.CacheControl = "no-store";
                var workspace = publicWorkspaces.Resolve(context, openPage);
                if (workspace is null)
                {
                    context.Response.StatusCode = openPage ? StatusCodes.Status503ServiceUnavailable : StatusCodes.Status409Conflict;
                    await context.Response.WriteAsJsonAsync(new { message = openPage
                        ? "当前演示访客较多，请稍后重试。"
                        : "演示会话已失效，请刷新页面。" });
                    return;
                }
                context.Items[PublicDemoWorkspaces.RequestKey] = workspace;
            }
            if (request.Path.StartsWithSegments("/api/emr") && !HttpMethods.IsGet(request.Method))
            {
                const int maxEditorRequest = 320 * 1024;
                if (request.ContentLength > maxEditorRequest || (request.ContentLength is null && request.Headers.ContainsKey("Transfer-Encoding")))
                {
                    context.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
                    await context.Response.WriteAsJsonAsync(new { message = "本次编辑内容过大，请缩短文字或缩小图片。" });
                    return;
                }
                SetAgentBodyLimit(context, maxEditorRequest);
            }
        }
    }

    // 模型 API 在锁外等待。智能体调用 MCP 时仅短暂锁定病历读写。
    if (request.Path.StartsWithSegments("/api/demo/agent") ||
        !request.Path.StartsWithSegments("/api") && !request.Path.StartsWithSegments("/mcp"))
    {
        await next();
        return;
    }
    await requestGate.WaitAsync(context.RequestAborted);
    try
    {
        if (request.Path.StartsWithSegments("/api/emr") && CurrentWorkspace() is { } workspace &&
            !workspace.TryReserveEdit(request.ContentLength.GetValueOrDefault()))
        {
            context.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
            await context.Response.WriteAsJsonAsync(new { message = "草稿已达到演示容量，请先下载 XML，再载入合成样例。" });
            return;
        }
        await next();
    }
    finally { requestGate.Release(); }
});

if (!mcpDemoEnabled) app.UseCors();
if (publicWorkspaces is null) app.UseDefaultFiles();
else app.UseDefaultFiles(new DefaultFilesOptions { DefaultFileNames = ["scenario.html"] });
app.UseStaticFiles();

// 兼容编辑器宿主的前端服务 URL 拼接方式（无论配置的是完整 .js 路径还是基础 URL 自动拼接后缀）
app.MapGet("/dcwriter5published.js/{**rest}", async (HttpContext ctx) =>
{
    ctx.Response.ContentType = "application/javascript; charset=utf-8";
    ctx.Response.Headers.CacheControl = "no-cache, no-store, must-revalidate";
    await ctx.Response.SendFileAsync(Path.Combine(app.Environment.WebRootPath, "dcwriter5published.js"));
});

var sessions = new ConcurrentDictionary<string, (EmrEditorInstance Instance, DateTimeOffset LastAccess)>(StringComparer.OrdinalIgnoreCase);
var subDocCounters = new ConcurrentDictionary<string, int>(StringComparer.OrdinalIgnoreCase);

string ResolveSessionKey(string? controlId, string? sessionId)
{
    var cid = string.IsNullOrWhiteSpace(controlId) ? "default-preview" : controlId.Trim();
    if (!string.IsNullOrWhiteSpace(sessionId))
        return $"{cid}::{sessionId.Trim()}";
    return cid;
}

EmrEditorInstance GetSession(string? controlId, string? sessionId = null)
{
    if (CurrentWorkspace() is { } workspace) return workspace.Editor;
    var key = ResolveSessionKey(controlId, sessionId);
    // 定期清理超过 2 小时无活动的游离会话，防止内存累积
    if (sessions.Count > 128)
    {
        var cutoff = DateTimeOffset.UtcNow.AddHours(-2);
        foreach (var kv in sessions)
        {
            if (kv.Value.LastAccess < cutoff)
                sessions.TryRemove(kv.Key, out _);
        }
    }

    var entry = sessions.AddOrUpdate(
        key,
        k =>
        {
            var inst = new EmrEditorInstance(string.IsNullOrWhiteSpace(controlId) ? "default-preview" : controlId);
            if (string.Equals(k, "default-preview", StringComparison.OrdinalIgnoreCase))
            {
                var xml = draftStore.Read()?.Xml ?? SampleMedicalRecords.GetAdmissionRecordXml();
                inst.LoadDocumentFromString(xml, "xml");
                inst.UserLoginByUserLoginInfo("DOC_9001", SampleMedicalRecords.DefaultPhysicianName, (int)PhysicianPermissionLevel.ChiefPhysician, enableRevisionTrack: true);
            }
            return (inst, DateTimeOffset.UtcNow);
        },
        (_, existing) => (existing.Instance, DateTimeOffset.UtcNow));

    return entry.Instance;
}

string? GetJsonSessionId(JsonElement root) =>
    root.TryGetProperty("sessionId", out var sid) && sid.ValueKind == JsonValueKind.String ? sid.GetString() : null;

object BuildStatePayload(EmrEditorInstance inst, double? bodyLayoutOffset = null, bool? commandApplied = null)
{
    var layout = inst.RefreshLayout(bodyLayoutOffset);
    var subDocuments = inst.GetSubDocumentLayouts();
    return new
    {
        controlId = inst.Id,
        modified = inst.Modified,
        isReadonly = inst.Readonly,
        inComplexViewMode = inst.InComplexViewMode(),
        printPreviewMode = inst.IsPrintPreview(),
        formView = inst.Document.Options.BehaviorOptions.FormView,
        jumpPrintMode = inst.Document.Options.ViewOptions.JumpPrintMode,
        canUndoCount = inst.CanUndoCount,
        canRedoCount = inst.CanRedoCount,
        focusedElementId = inst.FocusedElementId,
        caretCharOffset = inst.CaretCharOffset,
        selectionStart = inst.SelectionStart,
        selectionLength = inst.SelectionLength,
        writerSelection = inst.GetWriterSelectionState(),
        commandApplied,
        selectedText = inst.SelectedText,
        currentUser = inst.CurrentUser,
        pageSettings = inst.Document.PageSettings,
        pageCount = layout.PageCount,
        focusedPageIndexBase0 = inst.FocusedPageIndexBase0,
        layout,
        inputFields = inst.GetAllInputFields(),
        elementLookup = inst.GetElementLookup(),
        dataSourceBindings = inst.GetDataSourceBindingDescriptions(),
        medicalExpressions = inst.GetAllMedicalExpressions(),
        tables = inst.Document.EnsureBody().Elements.OfType<XTextTable>()
            .Where(table => !string.IsNullOrWhiteSpace(table.ID))
            .Select(table => new { id = table.ID, table.Name }).ToArray(),
        subDocumentIds = subDocuments.Select(subDoc => subDoc.Id),
        subDocuments,
        currentSubDocumentId = inst.CurrentSubDoc(),
        validationErrors = inst.DocumentValueValidate(),
        xmlPreview = inst.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.Xml, OutputFormatXml = true }),
        jsonPreview = inst.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.Json }),
        htmlPreview = inst.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.Html }),
        textPreview = inst.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.Text })
    };
}

app.MapGet("/api/emr/init", (string? controlId, string? sessionId, double? offset) =>
{
    var inst = GetSession(controlId, sessionId);
    return Results.Json(BuildStatePayload(inst, offset));
});

app.MapPost("/api/emr/reset", (string? controlId, string? sessionId) =>
{
    if (CurrentWorkspace() is { } workspace) return Results.Json(BuildStatePayload(workspace.Reset(), 0));
    var key = ResolveSessionKey(controlId, sessionId);
    var inst = new EmrEditorInstance(string.IsNullOrWhiteSpace(controlId) ? "default-preview" : controlId);
    inst.LoadDocumentFromString(SampleMedicalRecords.GetAdmissionRecordXml(), "xml");
    inst.UserLoginByUserLoginInfo("DOC_9001", SampleMedicalRecords.DefaultPhysicianName, (int)PhysicianPermissionLevel.ChiefPhysician, enableRevisionTrack: true);
    sessions[key] = (inst, DateTimeOffset.UtcNow);
    subDocCounters[key] = 0;
    return Results.Json(BuildStatePayload(inst, 0));
});

app.MapPost("/api/emr/dispose", async (HttpContext ctx) =>
{
    if (publicWorkspaces is not null) return Results.NotFound();
    using var doc = await JsonDocument.ParseAsync(ctx.Request.Body);
    var root = doc.RootElement;
    var controlId = root.TryGetProperty("controlId", out var cid) ? cid.GetString() : null;
    var key = ResolveSessionKey(controlId, GetJsonSessionId(root));
    sessions.TryRemove(key, out _);
    subDocCounters.TryRemove(key, out _);
    return Results.Json(new { ok = true });
});

app.MapPost("/api/emr/load-xml", async (HttpContext ctx) =>
{
    using var doc = await JsonDocument.ParseAsync(ctx.Request.Body);
    var root = doc.RootElement;
    var controlId = root.TryGetProperty("controlId", out var cid) ? cid.GetString() : "default-preview";
    var xml = root.TryGetProperty("xml", out var x) ? x.GetString() ?? "" : "";
    var format = root.TryGetProperty("format", out var f) ? f.GetString() ?? "xml" : "xml";
    var specifyLoadPart = root.TryGetProperty("specifyLoadPart", out var sp) ? sp.GetString() : null;

    if (!string.IsNullOrWhiteSpace(xml))
    {
        try
        {
            await File.WriteAllTextAsync(Path.Combine(app.Environment.ContentRootPath, "last-loaded-client.xml"), xml);
        }
        catch { }
    }

    var inst = GetSession(controlId, GetJsonSessionId(root));
    bool loaded = inst.LoadDocumentFromString(xml, format, specifyLoadPart);
    return Results.Json(BuildStatePayload(inst, commandApplied: loaded));
});

app.MapPost("/api/emr/save", async (HttpContext ctx) =>
{
    using var doc = await JsonDocument.ParseAsync(ctx.Request.Body);
    var root = doc.RootElement;
    var controlId = root.TryGetProperty("controlId", out var cid) ? cid.GetString() : "default-preview";
    var fmtStr = root.TryGetProperty("fileFormat", out var ff) ? ff.GetString() ?? "xml" : "xml";
    var commitUserTrace = root.TryGetProperty("commitUserTrace", out var cut) && cut.GetBoolean();
    var outputFormatXml = !root.TryGetProperty("outputFormatXml", out var ofx) || ofx.GetBoolean();
    var clearBinding = root.TryGetProperty("clearDataBindingContent", out var cdb) && cdb.GetBoolean();
    var specifySavePart = root.TryGetProperty("specifySavePart", out var ssp) ? ssp.GetString() ?? "All" : "All";
    var includeHidden = root.TryGetProperty("includeHiddenText", out var iht) && iht.GetBoolean();
    var includeLabelUnit = !root.TryGetProperty("includeLabelUnitText", out var ilu) || ilu.GetBoolean();

    var format = fmtStr.Trim().ToLowerInvariant() switch
    {
        "json" => EmrDocumentFormat.Json,
        "dcwriter-json" => EmrDocumentFormat.DcWriterJson,
        "dcwriter-text" => EmrDocumentFormat.DcWriterText,
        "html" => EmrDocumentFormat.Html,
        "rtf" => EmrDocumentFormat.Rtf,
        "text" or "txt" => EmrDocumentFormat.Text,
        _ => EmrDocumentFormat.Xml
    };

    var inst = GetSession(controlId, GetJsonSessionId(root));
    var content = inst.SaveDocumentToString(new EmrSaveOptions
    {
        FileFormat = format,
        CommitUserTrace = commitUserTrace,
        OutputFormatXml = outputFormatXml,
        ClearDataBindingContent = clearBinding,
        SpecifySavePart = specifySavePart,
        IncludeHiddenText = includeHidden,
        IncludeLabelUnitText = includeLabelUnit
    });
    return Results.Json(new { content });
});

app.MapPost("/api/emr/insert-raw-xml", async (HttpContext ctx) =>
{
    using var doc = await JsonDocument.ParseAsync(ctx.Request.Body);
    var root = doc.RootElement;
    var controlId = root.TryGetProperty("controlId", out var cid) ? cid.GetString() : "default-preview";
    var xml = root.TryGetProperty("xml", out var x) ? x.GetString() ?? "" : "";

    var inst = GetSession(controlId, GetJsonSessionId(root));
    inst.InsertXmlString(xml);
    return Results.Json(BuildStatePayload(inst));
});

app.MapPost("/api/emr/set-field", async (HttpContext ctx) =>
{
    using var doc = await JsonDocument.ParseAsync(ctx.Request.Body);
    var root = doc.RootElement;
    var controlId = root.TryGetProperty("controlId", out var cid) ? cid.GetString() : "default-preview";
    var elementId = root.GetProperty("elementId").GetString() ?? "";
    var newValue = root.TryGetProperty("newValue", out var nv) ? nv.GetString() : "";
    var newText = root.TryGetProperty("newText", out var nt) ? nt.GetString() : newValue;

    var inst = GetSession(controlId, GetJsonSessionId(root));
    bool updated = inst.SetElementInnerValueStringById(elementId, newValue, newText);
    return Results.Json(BuildStatePayload(inst, commandApplied: updated));
});

app.MapPost("/api/emr/element-properties", async (HttpContext ctx) =>
{
    using var doc = await JsonDocument.ParseAsync(ctx.Request.Body);
    var request = doc.RootElement;
    string? controlId = request.TryGetProperty("controlId", out var id) ? id.GetString() : null;
    int handle = request.TryGetProperty("handle", out var value) && value.ValueKind == JsonValueKind.Number &&
        value.TryGetInt32(out int number) ? number : -1;
    var element = GetSession(controlId, GetJsonSessionId(request)).GetWriterElementProperties(handle);
    return element is null ? Results.Text("null", "application/json") :
        Results.Json(element, WriterElementLookupJsonContext.Default.WriterElementProperties);
});

app.MapPost("/api/emr/anonymous-elements", async (HttpContext ctx) =>
{
    using var doc = await JsonDocument.ParseAsync(ctx.Request.Body);
    var request = doc.RootElement;
    string? controlId = request.TryGetProperty("controlId", out var id) ? id.GetString() : null;
    var handles = GetSession(controlId, GetJsonSessionId(request)).GetElementHandlesById(null);
    return Results.Json(handles, WriterElementLookupJsonContext.Default.ListInt32);
});

app.MapPost("/api/emr/find-elements", async (HttpContext ctx) =>
{
    using var doc = await JsonDocument.ParseAsync(ctx.Request.Body);
    var request = doc.RootElement;
    string? controlId = request.TryGetProperty("controlId", out var id) ? id.GetString() : null;
    string? fieldType = request.TryGetProperty("fieldType", out var type) && type.ValueKind == JsonValueKind.String ? type.GetString() : null;
    var attributes = new Dictionary<string, string>(StringComparer.Ordinal);
    if (request.TryGetProperty("attributes", out var pairs) && pairs.ValueKind == JsonValueKind.Object)
    {
        foreach (var pair in pairs.EnumerateObject())
        {
            if (pair.Value.ValueKind == JsonValueKind.String) attributes[pair.Name] = pair.Value.GetString()!;
        }
    }
    var handles = GetSession(controlId, GetJsonSessionId(request)).FindWriterElementsByAttributes(attributes, fieldType);
    return Results.Json(handles, WriterElementLookupJsonContext.Default.ListInt32);
});

app.MapPost("/api/emr/type-text", async (HttpContext ctx) =>
{
    using var doc = await JsonDocument.ParseAsync(ctx.Request.Body);
    var root = doc.RootElement;
    var controlId = root.TryGetProperty("controlId", out var cid) ? cid.GetString() : "default-preview";
    var text = root.TryGetProperty("text", out var t) ? t.GetString() ?? "" : "";

    var inst = GetSession(controlId, GetJsonSessionId(root));
    bool inserted = inst.InsertTextAtCaret(text);
    return Results.Json(BuildStatePayload(inst, commandApplied: inserted));
});

app.MapPost("/api/emr/key", async (HttpContext ctx) =>
{
    using var doc = await JsonDocument.ParseAsync(ctx.Request.Body);
    var root = doc.RootElement;
    var controlId = root.TryGetProperty("controlId", out var cid) ? cid.GetString() : "default-preview";
    var key = root.GetProperty("key").GetString() ?? "";

    var inst = GetSession(controlId, GetJsonSessionId(root));
    inst.HandleEditorKey(key);
    return Results.Json(BuildStatePayload(inst));
});

app.MapPost("/api/emr/select", async (HttpContext ctx) =>
{
    using var doc = await JsonDocument.ParseAsync(ctx.Request.Body);
    var root = doc.RootElement;
    var controlId = root.TryGetProperty("controlId", out var cid) ? cid.GetString() : "default-preview";
    var inst = GetSession(controlId, GetJsonSessionId(root));

    if (root.TryGetProperty("selectAll", out var sa) && sa.GetBoolean())
    {
        inst.SelectAll();
    }
    else
    {
        var pageIndex = root.TryGetProperty("pageIndex", out var pi) ? pi.GetInt32() : 0;
        var startPageIndex = root.TryGetProperty("startPageIndex", out var spi) ? spi.GetInt32() : pageIndex;
        var startX = root.GetProperty("startX").GetDouble();
        var startY = root.GetProperty("startY").GetDouble();
        var endX = root.GetProperty("endX").GetDouble();
        var endY = root.GetProperty("endY").GetDouble();
        inst.SelectRangeByPoints(pageIndex, startX, startY, endX, endY, startPageIndex);
    }
    return Results.Json(BuildStatePayload(inst));
});

app.MapPost("/api/emr/selection", async (HttpContext ctx) =>
{
    using var doc = await JsonDocument.ParseAsync(ctx.Request.Body);
    var root = doc.RootElement;
    var controlId = root.TryGetProperty("controlId", out var cid) ? cid.GetString() : "default-preview";
    var format = root.TryGetProperty("format", out var f) ? f.GetString() ?? "TEXT" : "TEXT";
    var inst = GetSession(controlId, GetJsonSessionId(root));
    return Results.Json(new { content = inst.ExportWriterSelection(format) });
});

app.MapPost("/api/emr/focus", async (HttpContext ctx) =>
{
    using var doc = await JsonDocument.ParseAsync(ctx.Request.Body);
    var root = doc.RootElement;
    var controlId = root.TryGetProperty("controlId", out var cid) ? cid.GetString() : "default-preview";
    var elementId = root.TryGetProperty("elementId", out var eid) ? eid.GetString() ?? "" : "";
    var inst = GetSession(controlId, GetJsonSessionId(root));
    var ok = inst.FocusElementById(elementId);
    return Results.Json(new { ok, state = BuildStatePayload(inst) });
});

app.MapPost("/api/emr/readonly", async (HttpContext ctx) =>
{
    using var doc = await JsonDocument.ParseAsync(ctx.Request.Body);
    var root = doc.RootElement;
    var controlId = root.TryGetProperty("controlId", out var cid) ? cid.GetString() : "default-preview";
    var isReadonly = root.TryGetProperty("readonly", out var ro) && ro.GetBoolean();
    var inst = GetSession(controlId, GetJsonSessionId(root));
    inst.Readonly = isReadonly;
    return Results.Json(new { ok = true, isReadonly = inst.Readonly });
});

app.MapPost("/api/emr/modified", async (HttpContext ctx) =>
{
    using var doc = await JsonDocument.ParseAsync(ctx.Request.Body);
    var root = doc.RootElement;
    var controlId = root.TryGetProperty("controlId", out var cid) ? cid.GetString() : "default-preview";
    var modified = root.TryGetProperty("modified", out var m) && m.GetBoolean();
    var inst = GetSession(controlId, GetJsonSessionId(root));
    inst.Modified = modified;
    return Results.Json(new { ok = true, modified = inst.Modified });
});

app.MapPost("/api/emr/login", async (HttpContext ctx) =>
{
    using var doc = await JsonDocument.ParseAsync(ctx.Request.Body);
    var root = doc.RootElement;
    var controlId = root.TryGetProperty("controlId", out var cid) ? cid.GetString() : "default-preview";
    var userId = root.TryGetProperty("userId", out var uid) ? uid.GetString() ?? "DOC_01" : "DOC_01";
    var userName = root.TryGetProperty("userName", out var uname) ? uname.GetString() ?? "医师" : "医师";
    var level = root.TryGetProperty("permissionLevel", out var lvl) && lvl.ValueKind == JsonValueKind.Number ? lvl.GetInt32() : 0;
    var track = !root.TryGetProperty("enableTrack", out var et) || et.GetBoolean();

    var inst = GetSession(controlId, GetJsonSessionId(root));
    inst.UserLoginByUserLoginInfo(userId, userName, level, track);
    return Results.Json(BuildStatePayload(inst));
});

app.MapPost("/api/emr/command", async (HttpContext ctx) =>
{
    using var doc = await JsonDocument.ParseAsync(ctx.Request.Body);
    var root = doc.RootElement;
    var controlId = root.TryGetProperty("controlId", out var cid) ? cid.GetString() : "default-preview";
    var command = root.GetProperty("command").GetString() ?? "";
    var showUi = root.TryGetProperty("showUi", out var su) && su.GetBoolean();
    var param = root.TryGetProperty("param", out var p) && p.ValueKind != JsonValueKind.Null ? p.GetString() : null;
    double? offset = root.TryGetProperty("offset", out var off) && off.ValueKind == JsonValueKind.Number ? off.GetDouble() : null;

    var inst = GetSession(controlId, GetJsonSessionId(root));
    bool? commandApplied = null;
    switch (command)
    {
        case "SetFormView":
            inst.Document.Options.BehaviorOptions.FormView = param ?? "Normal";
            break;
        case "LoadPrintPreview":
            inst.LoadPrintPreview();
            break;
        case "ClosePrintPreview":
            inst.ClosePrintPreview();
            break;
        case "SetJumpPrintMode":
            inst.SetJumpPrintMode(string.Equals(param, "true", StringComparison.OrdinalIgnoreCase));
            break;
        case "ToggleAllergyCheckBox":
            inst.ToggleCheckBox("CHK_ALLERGY_YES");
            break;
        case "TableMergeDemo":
            inst.TableMergeCells("TABLE_VITAL_SIGNS", 0, 0, 1, 2);
            break;
        case "TableSplitDemo":
            inst.TableSplitCell("TABLE_VITAL_SIGNS", 0, 0);
            break;
        case "TableDiagonalDemo":
            inst.TableSetCellDiagonal("TABLE_PATIENT_HEADER", 0, 0, "TopLeftToBottomRight");
            break;
        case "Undo":
        case "Redo":
        case "DeleteSelection":
        case "FontName":
        case "FontSize":
        case "Bold":
        case "Italic":
        case "Underline":
        case "Strikeout":
        case "Color":
        case "BackgroundColor":
        case "AlignLeft":
        case "AlignCenter":
        case "AlignRight":
        case "AlignJustify":
        case "InsertTable":
        case "InsertPageBreak":
            commandApplied = inst.ExecuteCommand(command, showUi, param) is true;
            break;
        default:
            inst.ExecuteCommand(command, showUi, param);
            break;
    }
    return Results.Json(BuildStatePayload(inst, offset, commandApplied));
});

app.MapPost("/api/emr/medical-expr", async (HttpContext ctx) =>
{
    using var doc = await JsonDocument.ParseAsync(ctx.Request.Body);
    var root = doc.RootElement;
    var controlId = root.TryGetProperty("controlId", out var cid) ? cid.GetString() : "default-preview";
    var id = root.GetProperty("id").GetString() ?? $"EXPR_{Guid.NewGuid():N}"[..10];
    var exprType = root.GetProperty("expressionType").GetString() ?? "MenstrualHistory";
    var leftVal = root.TryGetProperty("leftValue", out var lv) ? lv.GetString() : "";
    var topVal = root.TryGetProperty("topValue", out var tv) ? tv.GetString() : "";
    var bottomVal = root.TryGetProperty("bottomValue", out var bv) ? bv.GetString() : "";
    var rightVal = root.TryGetProperty("rightValue", out var rv) ? rv.GetString() : "";
    var series = root.TryGetProperty("seriesData", out var sd) ? sd.GetString() : "";

    var inst = GetSession(controlId, GetJsonSessionId(root));
    inst.InsertOrUpdateMedicalExpression(id, exprType, leftVal, topVal, bottomVal, rightVal, series);
    return Results.Json(BuildStatePayload(inst));
});

app.MapPost("/api/emr/append-subdoc", (string? controlId) =>
{
    var workspace = CurrentWorkspace();
    if (workspace?.SubDocumentCount >= 4) return Results.BadRequest(new { message = "本次演示可追加四份病程记录。" });
    var key = string.IsNullOrWhiteSpace(controlId) ? "default-preview" : controlId;
    int nextIdx = workspace is null ? subDocCounters.AddOrUpdate(key, 1, (_, c) => c + 1) : ++workspace.SubDocumentCount;
    var sample = SampleMedicalRecords.GetSampleProgressNote(nextIdx);
    var inst = GetSession(key);

    inst.AppendSubDocuments(new SubDocumentsBatchOptions
    {
        Files = [sample.Xml],
        Options =
        [
            new SubDocumentOptionItem
            {
                Id = sample.Id,
                Title = sample.Title,
                Readonly = sample.Readonly,
                Newpage = false
            }
        ]
    });
    return Results.Json(BuildStatePayload(inst));
});

// 真实住院病程记录 AppendSubDocuments / InsertSubDocuments 接口
app.MapPost("/api/emr/subdocs", async (HttpContext ctx) =>
{
    using var doc = await JsonDocument.ParseAsync(ctx.Request.Body);
    var root = doc.RootElement;
    var controlId = root.TryGetProperty("controlId", out var cid) ? cid.GetString() : "default-preview";
    var afterSubDocId = root.TryGetProperty("afterSubDocId", out var aid) && aid.ValueKind == JsonValueKind.String ? aid.GetString() : null;
    var insertAfter = !root.TryGetProperty("insertAfter", out var ia) || ia.GetBoolean();
    var useBase64 = root.TryGetProperty("useBase64", out var ub) && ub.GetBoolean();

    var batch = new SubDocumentsBatchOptions { UseBase64 = useBase64 };
    if (root.TryGetProperty("files", out var filesEl) && filesEl.ValueKind == JsonValueKind.Array)
    {
        foreach (var item in filesEl.EnumerateArray())
            batch.Files.Add(item.GetString() ?? "");
    }
    if (root.TryGetProperty("options", out var optsEl) && optsEl.ValueKind == JsonValueKind.Array)
    {
        foreach (var item in optsEl.EnumerateArray())
        {
            batch.Options.Add(new SubDocumentOptionItem
            {
                Id = item.TryGetProperty("id", out var idEl) ? idEl.GetString() ?? "" : "",
                Title = item.TryGetProperty("title", out var tEl) ? tEl.GetString() : null,
                Readonly = item.TryGetProperty("readonly", out var rEl) && rEl.GetBoolean(),
                Newpage = item.TryGetProperty("newpage", out var npEl) && npEl.GetBoolean()
            });
        }
    }

    var inst = GetSession(controlId, GetJsonSessionId(root));
    int inserted = string.IsNullOrEmpty(afterSubDocId)
        ? inst.AppendSubDocuments(batch)
        : inst.InsertSubDocuments(batch, afterSubDocId, insertAfter);
    return Results.Json(BuildStatePayload(inst, commandApplied: inserted > 0));
});

app.MapPost("/api/emr/select-subdoc", async (HttpContext ctx) =>
{
    using var doc = await JsonDocument.ParseAsync(ctx.Request.Body);
    var root = doc.RootElement;
    var controlId = root.TryGetProperty("controlId", out var cid) ? cid.GetString() : "default-preview";
    var subDocId = root.TryGetProperty("subDocId", out var sid) ? sid.GetString() ?? "" : "";
    var inst = GetSession(controlId, GetJsonSessionId(root));
    var ok = inst.SelectSubDocumentByID(subDocId);
    return Results.Json(new { ok, state = BuildStatePayload(inst) });
});

app.MapPost("/api/emr/insert-xml", async (HttpContext ctx) =>
{
    using var doc = await JsonDocument.ParseAsync(ctx.Request.Body);
    var root = doc.RootElement;
    var controlId = root.TryGetProperty("controlId", out var cid) ? cid.GetString() : "default-preview";
    var text = root.TryGetProperty("text", out var t) ? t.GetString() ?? "" : "";

    var fragmentXml = $"""
    <XTextDocument xmlns:xsd="http://www.w3.org/2001/XMLSchema" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" EditorVersionString="10.0.0.0">
      <XElements>
        <Element xsi:type="XTextBody">
          <XElements>
            <Element xsi:type="XString">
              <Text>{System.Security.SecurityElement.Escape(text)}</Text>
            </Element>
          </XElements>
        </Element>
        <Element xsi:type="XParagraphFlag">
          <AutoCreate>true</AutoCreate>
        </Element>
      </XElements>
    </XTextDocument>
    """;

    var inst = GetSession(controlId, GetJsonSessionId(root));
    inst.InsertXmlString(fragmentXml);
    return Results.Json(BuildStatePayload(inst));
});

app.MapPost("/api/emr/bind-datasource", async (HttpContext ctx) =>
{
    using var doc = await JsonDocument.ParseAsync(ctx.Request.Body);
    var root = doc.RootElement;
    var controlId = root.TryGetProperty("controlId", out var cid) ? cid.GetString() : "default-preview";
    var dataSourceName = root.GetProperty("dataSourceName").GetString() ?? "INP_PATIENT_DS";
    var applyImmediately = !root.TryGetProperty("applyImmediately", out var ai) || ai.GetBoolean();
    var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    if (root.TryGetProperty("values", out var vObj) && vObj.ValueKind == JsonValueKind.Object)
    {
        foreach (var prop in vObj.EnumerateObject())
        {
            values[prop.Name] = prop.Value.ValueKind switch
            {
                JsonValueKind.String => prop.Value.GetString() ?? "",
                JsonValueKind.Null or JsonValueKind.Undefined => "",
                _ => prop.Value.GetRawText()
            };
        }
    }

    var inst = GetSession(controlId, GetJsonSessionId(root));
    inst.SetDocumentParameterValue(dataSourceName, values);
    if (applyImmediately)
    {
        inst.WriteDataFromDataSourceToDocument();
    }
    return Results.Json(BuildStatePayload(inst));
});

app.MapPost("/api/emr/write-datasource-to-doc", async (HttpContext ctx) =>
{
    using var doc = await JsonDocument.ParseAsync(ctx.Request.Body);
    var root = doc.RootElement;
    var controlId = root.TryGetProperty("controlId", out var cid) ? cid.GetString() : "default-preview";
    var inst = GetSession(controlId, GetJsonSessionId(root));
    inst.WriteDataFromDataSourceToDocument();
    return Results.Json(BuildStatePayload(inst));
});

app.MapPost("/api/emr/write-doc-to-datasource", async (HttpContext ctx) =>
{
    using var doc = await JsonDocument.ParseAsync(ctx.Request.Body);
    var root = doc.RootElement;
    var controlId = root.TryGetProperty("controlId", out var cid) ? cid.GetString() : "default-preview";
    var inst = GetSession(controlId, GetJsonSessionId(root));
    inst.WriteDataFromDocumentToDataSource();
    return Results.Json(new { ok = true });
});

app.MapGet("/api/emr/get-datasource", (string? controlId, string? sessionId, string? name) =>
{
    var inst = GetSession(controlId, sessionId);
    var dict = inst.WriteDataFromDocumentToDataSource(name);
    return Results.Json(dict);
});

app.MapPost("/api/emr/find", async (HttpContext ctx) =>
{
    using var doc = await JsonDocument.ParseAsync(ctx.Request.Body);
    var root = doc.RootElement;
    var controlId = root.TryGetProperty("controlId", out var cid) ? cid.GetString() : "default-preview";
    var query = root.TryGetProperty("query", out var q) ? q.GetString() ?? "" : "";
    var matchCase = root.TryGetProperty("matchCase", out var mc) && mc.GetBoolean();

    var inst = GetSession(controlId, GetJsonSessionId(root));
    var (total, current, elId, offset) = inst.FindText(query, matchCase);
    return Results.Json(new { totalMatches = total, currentIndex = current, elementId = elId, offset, state = BuildStatePayload(inst) });
});

app.MapPost("/api/emr/replace", async (HttpContext ctx) =>
{
    using var doc = await JsonDocument.ParseAsync(ctx.Request.Body);
    var root = doc.RootElement;
    var controlId = root.TryGetProperty("controlId", out var cid) ? cid.GetString() : "default-preview";
    var query = root.TryGetProperty("query", out var q) ? q.GetString() ?? "" : "";
    var replacement = root.TryGetProperty("replacement", out var r) ? r.GetString() ?? "" : "";
    var matchCase = root.TryGetProperty("matchCase", out var mc) && mc.GetBoolean();
    bool replaceAll = !root.TryGetProperty("replaceAll", out var mode) || mode.GetBoolean();

    var inst = GetSession(controlId, GetJsonSessionId(root));
    int count = replaceAll ? inst.ReplaceAllText(query, replacement, matchCase)
        : inst.ReplaceSelectedText(query, replacement, matchCase) ? 1 : 0;
    return Results.Json(new { replacedCount = count, state = BuildStatePayload(inst) });
});

app.MapPost("/api/emr/page-settings", async (HttpContext ctx) =>
{
    using var doc = await JsonDocument.ParseAsync(ctx.Request.Body);
    var root = doc.RootElement;
    var controlId = root.TryGetProperty("controlId", out var cid) ? cid.GetString() : "default-preview";
    var paperKind = root.TryGetProperty("paperKind", out var pk) ? pk.GetString() : null;
    bool? landscape = root.TryGetProperty("landscape", out var ls) && ls.ValueKind is JsonValueKind.True or JsonValueKind.False ? ls.GetBoolean() : null;
    double? left = root.TryGetProperty("leftMargin", out var lm) && lm.ValueKind == JsonValueKind.Number ? lm.GetDouble() : null;
    double? right = root.TryGetProperty("rightMargin", out var rm) && rm.ValueKind == JsonValueKind.Number ? rm.GetDouble() : null;
    double? top = root.TryGetProperty("topMargin", out var tm) && tm.ValueKind == JsonValueKind.Number ? tm.GetDouble() : null;
    double? bottom = root.TryGetProperty("bottomMargin", out var bm) && bm.ValueKind == JsonValueKind.Number ? bm.GetDouble() : null;

    var inst = GetSession(controlId, GetJsonSessionId(root));
    inst.SetPageSettings(paperKind, landscape, left, right, top, bottom);
    return Results.Json(BuildStatePayload(inst));
});

app.MapPost("/api/emr/insert-image", async (HttpContext ctx) =>
{
    using var doc = await JsonDocument.ParseAsync(ctx.Request.Body);
    var root = doc.RootElement;
    var controlId = root.TryGetProperty("controlId", out var cid) ? cid.GetString() : "default-preview";
    var id = root.TryGetProperty("id", out var eid) ? eid.GetString() ?? "" : "";
    var name = root.TryGetProperty("name", out var n) ? n.GetString() : null;
    var base64 = root.TryGetProperty("base64Data", out var b64) ? b64.GetString() : null;
    var url = root.TryGetProperty("imageUrl", out var u) ? u.GetString() : null;
    var w = root.TryGetProperty("width", out var we) && we.ValueKind == JsonValueKind.Number ? we.GetDouble() : 140;
    var h = root.TryGetProperty("height", out var he) && he.ValueKind == JsonValueKind.Number ? he.GetDouble() : 56;

    var inst = GetSession(controlId, GetJsonSessionId(root));
    inst.InsertImage(id, name, base64, url, w, h);
    return Results.Json(BuildStatePayload(inst));
});

app.MapPost("/api/emr/insert-field", async (HttpContext ctx) =>
{
    using var doc = await JsonDocument.ParseAsync(ctx.Request.Body);
    var root = doc.RootElement;
    var controlId = root.TryGetProperty("controlId", out var cid) ? cid.GetString() : "default-preview";
    var id = root.TryGetProperty("id", out var eid) ? eid.GetString() ?? "" : "";
    var name = root.TryGetProperty("name", out var n) ? n.GetString() ?? "新建数据元" : "新建数据元";
    var bgText = root.TryGetProperty("backgroundText", out var bt) ? bt.GetString() : name;
    var labelText = root.TryGetProperty("labelText", out var lt) ? lt.GetString() : null;
    var ds = root.TryGetProperty("dataSource", out var dse) ? dse.GetString() : null;
    var bp = root.TryGetProperty("bindingPath", out var bpe) ? bpe.GetString() : null;
    var req = root.TryGetProperty("required", out var re) && re.GetBoolean();
    var cro = root.TryGetProperty("contentReadonly", out var cre) && cre.GetBoolean();
    var es = root.TryGetProperty("editStyle", out var ese) ? ese.GetString() : null;

    var inst = GetSession(controlId, GetJsonSessionId(root));
    inst.InsertInputField(id, name, bgText, labelText, ds, bp, req, cro, es);
    return Results.Json(BuildStatePayload(inst));
});

app.MapPost("/api/emr/update-field", async (HttpContext ctx) =>
{
    using var doc = await JsonDocument.ParseAsync(ctx.Request.Body);
    var root = doc.RootElement;
    var controlId = root.TryGetProperty("controlId", out var cid) ? cid.GetString() : "default-preview";
    var id = root.TryGetProperty("id", out var eid) ? eid.GetString() ?? "" : "";
    var name = root.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() : null;
    var bgText = root.TryGetProperty("backgroundText", out var bt) && bt.ValueKind == JsonValueKind.String ? bt.GetString() : null;
    var labelText = root.TryGetProperty("labelText", out var lt) && lt.ValueKind == JsonValueKind.String ? lt.GetString() : null;
    var toolTip = root.TryGetProperty("toolTip", out var tt) && tt.ValueKind == JsonValueKind.String ? tt.GetString() : null;
    var ds = root.TryGetProperty("dataSource", out var dse) && dse.ValueKind == JsonValueKind.String ? dse.GetString() : null;
    var bp = root.TryGetProperty("bindingPath", out var bpe) && bpe.ValueKind == JsonValueKind.String ? bpe.GetString() : null;
    bool? req = root.TryGetProperty("required", out var re) && re.ValueKind is JsonValueKind.True or JsonValueKind.False ? re.GetBoolean() : null;
    bool? cro = root.TryGetProperty("contentReadonly", out var cre) && cre.ValueKind is JsonValueKind.True or JsonValueKind.False ? cre.GetBoolean() : null;
    var es = root.TryGetProperty("editStyle", out var ese) && ese.ValueKind == JsonValueKind.String ? ese.GetString() : null;

    var inst = GetSession(controlId, GetJsonSessionId(root));
    inst.UpdateInputFieldProperties(id, name, bgText, labelText, toolTip, ds, bp, req, cro, es);
    return Results.Json(BuildStatePayload(inst));
});

app.MapPost("/api/emr/table-op", async (HttpContext ctx) =>
{
    using var doc = await JsonDocument.ParseAsync(ctx.Request.Body);
    var root = doc.RootElement;
    var controlId = root.TryGetProperty("controlId", out var cid) ? cid.GetString() : "default-preview";
    var op = root.TryGetProperty("op", out var ope) ? ope.GetString() ?? "" : "";
    var tableId = root.TryGetProperty("tableId", out var tid) ? tid.GetString() : null;
    int rowIndex = root.TryGetProperty("rowIndex", out var ri) && ri.ValueKind == JsonValueKind.Number ? ri.GetInt32() : -1;
    int colIndex = root.TryGetProperty("colIndex", out var ci) && ci.ValueKind == JsonValueKind.Number ? ci.GetInt32() : -1;
    int rowSpan = root.TryGetProperty("rowSpan", out var rs) && rs.ValueKind == JsonValueKind.Number ? rs.GetInt32() : 1;
    int colSpan = root.TryGetProperty("colSpan", out var cs) && cs.ValueKind == JsonValueKind.Number ? cs.GetInt32() : 2;
    double width = root.TryGetProperty("width", out var w) && w.ValueKind == JsonValueKind.Number ? w.GetDouble() : 140;

    var inst = GetSession(controlId, GetJsonSessionId(root));
    switch (op)
    {
        case "insertRow": inst.TableInsertRow(tableId, true); break;
        case "insertRowAbove": inst.TableInsertRow(tableId, false); break;
        case "deleteRow": inst.TableDeleteRow(tableId, rowIndex); break;
        case "insertCol": inst.TableInsertColumn(tableId, width); break;
        case "deleteCol": inst.TableDeleteColumn(tableId, colIndex); break;
        case "merge": inst.TableMergeCells(tableId, Math.Max(0, rowIndex), Math.Max(0, colIndex), rowSpan, colSpan); break;
        case "split": inst.TableSplitCell(tableId, Math.Max(0, rowIndex), Math.Max(0, colIndex)); break;
        case "diagonal": inst.TableSetCellDiagonal(tableId, Math.Max(0, rowIndex), Math.Max(0, colIndex)); break;
        case "resizeCol": inst.TableSetColumnWidth(tableId, Math.Max(0, colIndex), width); break;
    }
    return Results.Json(BuildStatePayload(inst));
});

app.MapPost("/api/emr/client-log", async (HttpContext ctx) =>
{
    using var reader = new StreamReader(ctx.Request.Body);
    var body = await reader.ReadToEndAsync();
    Console.WriteLine($"[CLIENT-LOG] {body}");
    return Results.Ok(new { ok = true });
});

app.MapPost("/api/emr/hittest", async (HttpContext ctx) =>
{
    using var doc = await JsonDocument.ParseAsync(ctx.Request.Body);
    var root = doc.RootElement;
    var controlId = root.TryGetProperty("controlId", out var cid) ? cid.GetString() : "default-preview";
    var pageIndex = root.GetProperty("pageIndex").GetInt32();
    var x = root.GetProperty("x").GetDouble();
    var y = root.GetProperty("y").GetDouble();
    var isDoubleClick = root.TryGetProperty("isDoubleClick", out var dc) && dc.GetBoolean();

    var inst = GetSession(controlId, GetJsonSessionId(root));
    var (hit, exactCharIdx) = PageLayoutEngine.HitTestCharacter(inst.CurrentLayout, pageIndex, x, y);
    if (pageIndex >= 0 && pageIndex < inst.CurrentLayout.PageCount) inst.FocusedPageIndexBase0 = pageIndex;
    InputFieldPropertiesDto? field = null;
    if (hit?.ElementId is not null)
    {
        if (!isDoubleClick && inst.FindElementById(hit.ElementId) is XTextCheckBoxElement)
        {
            inst.ToggleCheckBox(hit.ElementId);
        }
        else
        {
            inst.SetCaretAndSelection(hit.ElementId, exactCharIdx);
            field = inst.GetCurrentInputField();
        }
    }
    return Results.Json(new { hit, exactCharIdx, field, state = BuildStatePayload(inst) });
});

// 场景保存与旧兼容导出接口分开，只有本机工作台的默认会话参与持久化。
app.MapGet("/api/demo/draft", () =>
{
    var saved = CurrentDraftStore().Read();
    return Results.Json(new { saved = saved is not null, revision = saved?.Revision, savedAt = saved?.SavedAt });
});

app.MapPost("/api/demo/draft/save", async (HttpContext ctx) =>
{
    using var request = await JsonDocument.ParseAsync(ctx.Request.Body);
    var expected = request.RootElement.TryGetProperty("expectedRevision", out var revision) ? revision.GetString() : null;
    var inst = GetSession(null);
    try
    {
        var saved = CurrentDraftStore().Save(inst.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.Xml }), expected);
        inst.Modified = false;
        return Results.Json(new { saved = true, saved.Revision, saved.SavedAt, state = BuildStatePayload(inst) });
    }
    catch (InvalidOperationException error)
    {
        return Results.Conflict(new { message = error.Message });
    }
});

app.MapPost("/api/demo/draft/open", () =>
{
    var saved = CurrentDraftStore().Read();
    if (saved is null) return Results.NotFound(new { message = "还没有保存的病历。请先点击保存。" });
    var inst = GetSession(null);
    inst.LoadDocumentFromString(saved.Xml, "xml");
    return Results.Json(new { saved = true, saved.Revision, saved.SavedAt, state = BuildStatePayload(inst) });
});

app.MapPost("/api/demo/draft/new", () =>
{
    var inst = GetSession(null);
    inst.LoadDocumentFromString("");
    inst.Modified = true;
    return Results.Json(BuildStatePayload(inst));
});

if (mcpDemoEnabled)
{
    var localExecutor = new DemoEditorToolExecutor(() => GetSession(null), draftStore,
        Path.Combine(app.Environment.ContentRootPath, "editor-mcp-audit.jsonl"));
    DemoEditorToolExecutor CurrentExecutor() => CurrentWorkspace()?.Executor ?? localExecutor;
    var editorMcp = new EditorMcpServer(localExecutor);
    var agentConfiguration = new ConfigurationBuilder()
        .AddConfiguration(app.Configuration.GetSection("SunEmr:Agent"))
        .AddConfiguration(app.Configuration.GetSection("ChartQuill:Agent"))
        .Build();
    var agent = new DemoAgent(agentConfiguration);
    var trialQuota = new DemoTrialQuota(Path.Combine(app.Environment.ContentRootPath, "agent-trial-usage.json"),
        agentConfiguration.GetValue("TrialLimit", 10));
    var agentGate = new SemaphoreSlim(2, 2);

    app.MapGet("/api/demo/agent/status", (HttpContext context) =>
    {
        context.Response.Headers.CacheControl = "no-store";
        return publicWorkspaces is null
            ? Results.Json(new { agent.Available, agent.VoiceAvailable, agent.SpeechAvailable, agent.ConfigurationIssue })
            : Results.Json(new { agent.Available, VoiceAvailable = context.Request.IsHttps && agent.VoiceAvailable,
                agent.SpeechAvailable, agent.ConfigurationIssue, publicDemo = true });
    });
    app.MapPost("/api/demo/agent/plan", (Delegate)((HttpContext context) => RunAgentRequest(context, async () =>
    {
        if (!agent.Available) return Results.Json(new { message = agent.ConfigurationIssue }, statusCode: 503);
        if (!context.Request.HasJsonContentType()) return Results.StatusCode(415);
        SetAgentBodyLimit(context, 160 * 1024);
        var input = await context.Request.ReadFromJsonAsync<AgentRequest>(context.RequestAborted);
        if (input is null) return Results.BadRequest(new { message = "请输入要查询或修改的内容。" });
        DemoAgent.ValidatePlanRequest(input);
        var address = new Uri(BaseAddress(context.Request));
        BatchChangePreview? pendingReview = null;
        if (input.PendingReviewToken is { } pendingToken)
        {
            await requestGate.WaitAsync(context.RequestAborted);
            try { pendingReview = CurrentExecutor().GetPreview(pendingToken); }
            catch (InvalidOperationException error) { return Results.Conflict(new { message = error.Message }); }
            finally { requestGate.Release(); }
        }

        async Task<JsonElement> CallMcp(string method, object? parameters, CancellationToken token)
        {
            await requestGate.WaitAsync(token);
            try
            {
                var executor = CurrentExecutor();
                if (pendingReview is not null && method == "tools/call")
                {
                    var call = JsonSerializer.SerializeToElement(parameters);
                    if (call.GetProperty("name").GetString() == EditorToolCatalog.PreviewChanges)
                    {
                        try
                        {
                            var current = executor.GetPreview(pendingReview.PreviewToken);
                            parameters = new
                            {
                                name = EditorToolCatalog.PreviewChanges,
                                arguments = executor.MergePreviewArguments(current, call.GetProperty("arguments"))
                            };
                        }
                        catch (Exception error) when (error is InvalidOperationException or ArgumentException)
                        {
                            return JsonSerializer.SerializeToElement(new { isError = true, message = error.Message });
                        }
                    }
                }
                var rpc = JsonSerializer.SerializeToElement(new { jsonrpc = "2.0", id = 1, method, @params = parameters });
                var mcp = publicWorkspaces is null ? editorMcp : new EditorMcpServer(executor);
                var result = JsonSerializer.SerializeToElement(mcp.Handle(rpc, address),
                    new JsonSerializerOptions(JsonSerializerDefaults.Web));
                return result.GetProperty("result");
            }
            finally { requestGate.Release(); }
        }

        var peer = context.Connection.RemoteIpAddress!;
        var trialToken = input.TrialToken;
        if (string.IsNullOrEmpty(trialToken)) trialToken = trialQuota.Begin(peer);
        else trialQuota.UseForPlan(peer, trialToken);

        var reply = await agent.PlanAsync(input, pendingReview, CallMcp, context.RequestAborted);
        if (reply.ReviewUrl is { } reviewUrl && QueryHelpers.ParseQuery(new Uri(reviewUrl).Query).TryGetValue("review", out var reviewId))
            trialQuota.AttachReview(peer, trialToken, reviewId.ToString());
        return Results.Json(reply with { TrialToken = trialToken });
    })));
    app.MapPost("/api/demo/agent/transcribe", (Delegate)((HttpContext context) => RunAgentRequest(context, async () =>
    {
        if (publicWorkspaces is not null && !context.Request.IsHttps)
            return Results.Json(new { message = "请使用 HTTPS 地址开启麦克风。" }, statusCode: 403);
        if (!agent.VoiceAvailable) return Results.Json(new { message = "服务端还未配置语音转写模型。" }, statusCode: 503);
        var contentType = context.Request.ContentType?.Split(';', 2)[0].Trim().ToLowerInvariant();
        var extension = contentType switch
        {
            "audio/webm" => "webm",
            "audio/mp4" => "m4a",
            "audio/ogg" => "ogg",
            "audio/wav" => "wav",
            _ => null
        };
        if (extension is null) return Results.Json(new { message = "当前录音格式不受支持。" }, statusCode: 415);
        SetAgentBodyLimit(context, DemoAgent.MaxAudioBytes);
        using var audio = new MemoryStream();
        await context.Request.Body.CopyToAsync(audio, context.RequestAborted);
        if (audio.Length == 0) return Results.BadRequest(new { message = "没有录到音频，请重试。" });
        var trialToken = trialQuota.Begin(context.Connection.RemoteIpAddress!, needsPlan: true);
        var text = await agent.TranscribeAsync(audio.GetBuffer().AsMemory(0, (int)audio.Length),
            contentType!, extension, context.RequestAborted);
        return Results.Json(new { text, trialToken });
    })));

    app.MapPost("/api/demo/agent/speech", (Delegate)((HttpContext context) => RunAgentRequest(context, async () =>
    {
        if (!agent.SpeechAvailable) return Results.StatusCode(503);
        if (!context.Request.HasJsonContentType()) return Results.StatusCode(415);
        SetAgentBodyLimit(context, 4 * 1024);
        var input = await context.Request.ReadFromJsonAsync<AgentSpeechRequest>(context.RequestAborted);
        if (string.IsNullOrWhiteSpace(input?.Text) || input.Text.Length > DemoAgent.MaxSpeechLength)
            return Results.BadRequest(new { message = "朗读内容为空或过长。" });
        if (input.Voice is not (null or "" or "sage" or "shimmer" or "coral"))
            return Results.BadRequest(new { message = "请选择工作台提供的音色。" });
        if (input.ReviewOutcome && string.IsNullOrEmpty(input.TrialToken))
            return Results.BadRequest(new { message = "缺少本轮试用凭证。" });
        var peer = context.Connection.RemoteIpAddress!;
        var speechToken = string.IsNullOrEmpty(input.TrialToken) ? trialQuota.Begin(peer) : input.TrialToken;
        var speechText = trialQuota.UseForSpeech(peer, speechToken, input.Text, input.ReviewOutcome);
        return Results.File(await agent.SpeakAsync(speechText, input.Voice, context.RequestAborted), "audio/wav");
    })));

    async Task<IResult> RunAgentRequest(HttpContext context, Func<Task<IResult>> action)
    {
        context.Response.Headers.CacheControl = "no-store";
        if (!await agentGate.WaitAsync(0, context.RequestAborted))
            return Results.Json(new { message = "智能体正在处理请求，请稍后再试。" }, statusCode: 429);
        try { return await action(); }
        catch (BadHttpRequestException error) when (error.StatusCode == 413)
        {
            return Results.Json(new { message = "请求超过长度限制，请缩短指令或录音。" }, statusCode: 413);
        }
        catch (ArgumentException error) when (error is not (ArgumentNullException or ArgumentOutOfRangeException))
        {
            return Results.BadRequest(new { message = error.Message });
        }
        catch (OperationCanceledException) when (!context.RequestAborted.IsCancellationRequested)
        {
            return Results.Json(new { message = "模型服务响应超时，请重试。" }, statusCode: 504);
        }
        catch (AgentApiException error)
        {
            if (error.RetryAfter is { TotalSeconds: > 0 } retryAfter)
                context.Response.Headers.RetryAfter = Math.Ceiling(retryAfter.TotalSeconds).ToString(System.Globalization.CultureInfo.InvariantCulture);
            return Results.Json(new { message = error.Message, error.Code }, statusCode: error.StatusCode);
        }
        catch (Exception error) when (error is JsonException or HttpRequestException or FormatException or KeyNotFoundException or
            InvalidOperationException or ArgumentOutOfRangeException or IndexOutOfRangeException)
        {
            return Results.Json(new { message = "智能体暂时无法完成请求，请检查模型 API 配置。" }, statusCode: 502);
        }
        finally { agentGate.Release(); }
    }

    app.MapGet("/api/demo/review/{token}", (HttpContext context, string token) =>
    {
        context.Response.Headers.CacheControl = "no-store";
        try { return Results.Json(CurrentExecutor().GetPreview(token)); }
        catch (InvalidOperationException error) { return Results.Conflict(new { message = error.Message }); }
    });
    app.MapPost("/api/demo/review/{token}/apply", (string token) =>
    {
        try
        {
            var state = BuildStatePayload(CurrentExecutor().ApplyPreview(token));
            trialQuota.RecordReviewOutcome(token, "已应用到草稿。");
            return Results.Json(state);
        }
        catch (InvalidOperationException error) { return Results.Conflict(new { message = error.Message }); }
    });
    app.MapPost("/api/demo/review/{token}/cancel", (string token) =>
    {
        if (CurrentExecutor().CancelPreview(token)) trialQuota.RecordReviewOutcome(token, "已取消这批预览。");
        return Results.NoContent();
    });

    app.MapMethods("/mcp", ["GET", "POST", "DELETE"], async (HttpContext context) =>
    {
        var address = BaseAddress(context.Request);
        var origin = context.Request.Headers.Origin.ToString();
        if (origin.Length > 0 && !string.Equals(origin, address, StringComparison.OrdinalIgnoreCase))
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        if (!HttpMethods.IsPost(context.Request.Method))
        {
            context.Response.Headers.Allow = "POST";
            return Results.StatusCode(StatusCodes.Status405MethodNotAllowed);
        }
        if (context.Request.Headers.TryGetValue("MCP-Protocol-Version", out var protocol) && !EditorMcpServer.SupportsVersion(protocol.ToString()))
            return Results.BadRequest(new { message = "不支持该 MCP 协议版本。" });
        if (!context.Request.HasJsonContentType()) return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);
        const int maxMessageBytes = 256 * 1024;
        if (context.Request.ContentLength > maxMessageBytes)
            return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
        var bodyLimit = context.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>();
        if (bodyLimit is { IsReadOnly: false }) bodyLimit.MaxRequestBodySize = maxMessageBytes;

        context.Response.Headers.CacheControl = "no-store";
        try
        {
            using var request = await JsonDocument.ParseAsync(context.Request.Body, cancellationToken: context.RequestAborted);
            var response = editorMcp.Handle(request.RootElement, new Uri(address));
            return response is null ? Results.Accepted() : Results.Json(response);
        }
        catch (JsonException)
        {
            return Results.Json(new { jsonrpc = "2.0", id = (object?)null, error = new { code = -32700, message = "Parse error" } });
        }
        catch (BadHttpRequestException error) when (error.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
        }
    });
}

app.Run();

static void SetAgentBodyLimit(HttpContext context, int maxBytes)
{
    if (context.Request.ContentLength > maxBytes) throw new BadHttpRequestException("Request too large", 413);
    var limit = context.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>();
    if (limit is { IsReadOnly: false }) limit.MaxRequestBodySize = maxBytes;
}
