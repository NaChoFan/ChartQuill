using System.Security.Cryptography;
using ChartQuill.Core.Dom;
using ChartQuill.Core.Engine;
using ChartQuill.WebPreview.Drafts.Services;
using ChartQuill.WebPreview.Mcp.Services;

namespace ChartQuill.WebPreview;

internal sealed class PublicDemoWorkspaces
{
    private const string CookieName = "chartquill-demo";
    private const int Capacity = 24;
    private static readonly TimeSpan IdleTimeout = TimeSpan.FromMinutes(30);
    private static readonly HashSet<string> EditorRoutes = new(StringComparer.OrdinalIgnoreCase)
    {
        "/api/emr/init", "/api/emr/reset", "/api/emr/save", "/api/emr/set-field", "/api/emr/type-text",
        "/api/emr/key", "/api/emr/select", "/api/emr/selection", "/api/emr/login", "/api/emr/command",
        "/api/emr/medical-expr", "/api/emr/append-subdoc", "/api/emr/bind-datasource", "/api/emr/find",
        "/api/emr/replace", "/api/emr/page-settings", "/api/emr/insert-image", "/api/emr/table-op", "/api/emr/hittest"
    };
    internal static readonly object RequestKey = new();
    private readonly Lock gate = new();
    private readonly Dictionary<string, Workspace> workspaces = new(StringComparer.Ordinal);

    public static bool SupportsEditorRoute(PathString path) => path.Value is { } value && EditorRoutes.Contains(value);

    public Workspace? Resolve(HttpContext context, bool openPage)
    {
        var now = DateTimeOffset.UtcNow;
        lock (gate)
        {
            foreach (var expired in workspaces.Where(entry => now - entry.Value.LastAccess >= IdleTimeout).ToArray())
                workspaces.Remove(expired.Key);

            if (context.Request.Cookies.TryGetValue(CookieName, out var id) && workspaces.TryGetValue(id, out var existing))
            {
                existing.LastAccess = now;
                return existing;
            }

            if (!openPage || workspaces.Count >= Capacity) return null;

            id = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(24));
            var created = new Workspace { LastAccess = now };
            workspaces.Add(id, created);
            context.Response.Cookies.Append(CookieName, id, new CookieOptions
            {
                HttpOnly = true,
                Secure = context.Request.IsHttps,
                SameSite = SameSiteMode.Strict,
                Path = "/"
            });
            return created;
        }
    }

    internal sealed class Workspace
    {
        private const int MaxEditBytes = 512 * 1024;
        private long editBytes;
        public DateTimeOffset LastAccess { get; set; }
        public int SubDocumentCount { get; set; }
        public DemoDraftStore Draft { get; } = new();
        private EmrEditorInstance? editor;
        private DemoEditorToolExecutor? executor;

        public EmrEditorInstance Editor => editor ??= NewEditor();
        public DemoEditorToolExecutor Executor => executor ??= new(() => Editor, Draft, auditPath: null);

        public bool TryReserveEdit(long size)
        {
            if (size == 0) return true;
            if (editBytes + size > MaxEditBytes) return false;
            editBytes += size;
            return true;
        }

        public EmrEditorInstance Reset()
        {
            editor = null;
            executor?.ClearPreviews();
            SubDocumentCount = 0;
            editBytes = 0;
            return Editor;
        }

        private static EmrEditorInstance NewEditor()
        {
            var editor = new EmrEditorInstance("default-preview", maxUndoSteps: 12);
            editor.LoadDocumentFromString(SampleMedicalRecords.GetAdmissionRecordXml(), "xml");
            editor.UserLoginByUserLoginInfo("DOC_9001", SampleMedicalRecords.DefaultPhysicianName,
                (int)PhysicianPermissionLevel.ChiefPhysician, enableRevisionTrack: true);
            return editor;
        }
    }
}
