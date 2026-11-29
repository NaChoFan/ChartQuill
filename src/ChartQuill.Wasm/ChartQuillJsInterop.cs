using System.Collections.Concurrent;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using System.Text.Json;
using ChartQuill.Core.Dom;
using ChartQuill.Core.Engine;
using ChartQuill.Core.Layout;
using ChartQuill.Core.Serialization;

namespace ChartQuill.Wasm;

/// <summary>
/// .NET 10 零反射 [JSExport] 互操作桥接层（完整覆盖 EditorWrapper.vue + progressNotesEditor/index.vue 全部方法）
/// </summary>
[SupportedOSPlatform("browser")]
public static partial class ChartQuillJsInterop
{
    private static readonly ConcurrentDictionary<string, EmrEditorInstance> Instances = new(StringComparer.Ordinal);

    private static EmrEditorInstance GetOrCreate(string controlId) =>
        Instances.GetOrAdd(controlId, id => new EmrEditorInstance(id));

    [JSExport]
    public static string CreateWriterControl(string controlId)
    {
        var instance = GetOrCreate(controlId);
        return JsonSerializer.Serialize(instance.CurrentLayout, EmrEngineJsonContext.Default.DocumentLayoutResult);
    }

    [JSExport]
    public static void DisposeWriterControl(string controlId)
    {
        Instances.TryRemove(controlId, out _);
    }

    [JSExport]
    public static bool LoadDocumentFromString(string controlId, string strData, string? strFormat, string? specifyLoadPart)
    {
        return GetOrCreate(controlId).LoadDocumentFromString(strData, strFormat, specifyLoadPart);
    }

    [JSExport]
    public static string SaveDocumentToString(
        string controlId,
        string? fileFormat,
        bool commitUserTrace,
        bool outputFormatXml,
        bool clearDataBindingContent,
        string? specifySavePart)
    {
        var instance = GetOrCreate(controlId);
        var fmt = (fileFormat?.ToLowerInvariant()) switch
        {
            "json" => EmrDocumentFormat.DcWriterJson,
            "html" => EmrDocumentFormat.Html,
            "text" or "txt" => EmrDocumentFormat.DcWriterText,
            "rtf" => EmrDocumentFormat.Rtf,
            _ => EmrDocumentFormat.Xml
        };

        return instance.SaveDocumentToString(new EmrSaveOptions
        {
            FileFormat = fmt,
            CommitUserTrace = commitUserTrace,
            OutputFormatXml = outputFormatXml,
            ClearDataBindingContent = clearDataBindingContent,
            SpecifySavePart = specifySavePart ?? "All"
        });
    }

    [JSExport]
    public static string SaveDocumentToCompatibleText(string controlId, bool commitUserTrace, bool includeHiddenText, bool includeLabelUnitText) =>
        GetOrCreate(controlId).SaveDocumentToString(new EmrSaveOptions
        {
            FileFormat = EmrDocumentFormat.DcWriterText,
            CommitUserTrace = commitUserTrace,
            IncludeHiddenText = includeHiddenText,
            IncludeLabelUnitText = includeLabelUnitText
        });

    [JSExport]
    public static bool InsertXmlString(string controlId, string xmlContent, bool insertTail) =>
        GetOrCreate(controlId).InsertXmlString(xmlContent, insertTail);

    [JSExport]
    public static bool InsertXmlBase64String(string controlId, string base64Content) =>
        GetOrCreate(controlId).InsertXmlBase64String(base64Content);

    [JSExport]
    public static bool SetElementInnerValueStringByID(string controlId, string elementId, string? newValue, string? newText) =>
        GetOrCreate(controlId).SetElementInnerValueStringById(elementId, newValue, newText);

    [JSExport]
    public static string GetAllInputFieldsJson(string controlId)
    {
        var list = GetOrCreate(controlId).GetAllInputFields();
        return JsonSerializer.Serialize(list, EmrEngineJsonContext.Default.ListInputFieldPropertiesDto);
    }

    [JSExport]
    public static string GetElementPropertiesJson(string controlId, string elementId)
    {
        var props = GetOrCreate(controlId).GetElementProperties(elementId);
        return props is not null
            ? JsonSerializer.Serialize(props, EmrEngineJsonContext.Default.InputFieldPropertiesDto)
            : "{}";
    }

    [JSExport]
    public static string GetElementHandlesByIdJson(string controlId, string? elementId) =>
        JsonSerializer.Serialize(GetOrCreate(controlId).GetElementHandlesById(elementId), EmrEngineJsonContext.Default.ListInt32);

    [JSExport]
    public static string GetElementPropertiesByHandleJson(string controlId, int handle) =>
        JsonSerializer.Serialize(GetOrCreate(controlId).GetElementPropertiesByHandle(handle), EmrEngineJsonContext.Default.InputFieldPropertiesDto);

    [JSExport]
    public static string GetWriterElementPropertiesJson(string controlId, int handle) =>
        JsonSerializer.Serialize(GetOrCreate(controlId).GetWriterElementProperties(handle), WriterElementLookupJsonContext.Default.WriterElementProperties);

    [JSExport]
    public static string FindWriterElementsByAttributesJson(string controlId, string attributesJson, string? fieldType)
    {
        var attributes = JsonSerializer.Deserialize(attributesJson, EmrJsonContext.Default.DictionaryStringString)
                         ?? new Dictionary<string, string>();
        var handles = GetOrCreate(controlId).FindWriterElementsByAttributes(attributes, fieldType);
        return JsonSerializer.Serialize(handles, WriterElementLookupJsonContext.Default.ListInt32);
    }

    [JSExport]
    public static string GetElementsByAttributesJson(string controlId, string attributesJson)
    {
        var attrs = JsonSerializer.Deserialize(attributesJson, EmrJsonContext.Default.DictionaryStringString)
                    ?? new Dictionary<string, string>();
        var list = GetOrCreate(controlId).GetElementsByAttributes(attrs);
        return JsonSerializer.Serialize(list, EmrEngineJsonContext.Default.ListInputFieldPropertiesDto);
    }

    [JSExport]
    public static string GetElementCustomAttributesJson(string controlId, string elementId)
    {
        var attrs = GetOrCreate(controlId).GetElementCustomAttributes(elementId);
        return JsonSerializer.Serialize(attrs, EmrJsonContext.Default.DictionaryStringString);
    }

    [JSExport]
    public static string DocumentValueValidateJson(string controlId)
    {
        var result = GetOrCreate(controlId).DocumentValueValidate();
        return JsonSerializer.Serialize(result, EmrEngineJsonContext.Default.ListValueValidateItem);
    }

    [JSExport]
    public static bool UserLoginByUserLoginInfo(string controlId, string userId, string userName, int permissionLevel, bool enableRevisionTrack) =>
        GetOrCreate(controlId).UserLoginByUserLoginInfo(userId, userName, permissionLevel, enableRevisionTrack);

    [JSExport]
    public static bool InComplexViewMode(string controlId) =>
        GetOrCreate(controlId).InComplexViewMode();

    [JSExport]
    public static bool DCExecuteCommand(string controlId, string command, bool showUi, string? param) =>
        GetOrCreate(controlId).ExecuteCommand(command, showUi, param) is not false;

    [JSExport]
    public static bool InsertTextAtCaret(string controlId, string text) =>
        GetOrCreate(controlId).InsertTextAtCaret(text);

    [JSExport]
    public static bool HandleEditorKey(string controlId, string key) =>
        GetOrCreate(controlId).HandleEditorKey(key);

    [JSExport]
    public static string? DocumentSelection(string controlId, string format) =>
        GetOrCreate(controlId).ExportWriterSelection(format);

    [JSExport]
    public static int AppendSubDocumentsJson(string controlId, string optionsJson)
    {
        var opts = JsonSerializer.Deserialize(optionsJson, EmrEngineJsonContext.Default.SubDocumentsBatchOptions)
                   ?? new SubDocumentsBatchOptions();
        return GetOrCreate(controlId).AppendSubDocuments(opts);
    }

    [JSExport]
    public static int InsertSubDocumentsJson(string controlId, string optionsJson, string? afterSubDocId, bool insertAfter)
    {
        var opts = JsonSerializer.Deserialize(optionsJson, EmrEngineJsonContext.Default.SubDocumentsBatchOptions)
                   ?? new SubDocumentsBatchOptions();
        return GetOrCreate(controlId).InsertSubDocuments(opts, afterSubDocId, insertAfter);
    }

    [JSExport]
    public static string GetAllSubDocumentIDsJson(string controlId)
    {
        var ids = GetOrCreate(controlId).GetAllSubDocumentIDs();
        return JsonSerializer.Serialize(ids, EmrEngineJsonContext.Default.ListString);
    }

    [JSExport]
    public static bool SelectSubDocumentByID(string controlId, string subDocId) =>
        GetOrCreate(controlId).SelectSubDocumentByID(subDocId);

    [JSExport]
    public static string CurrentSubDoc(string controlId) =>
        GetOrCreate(controlId).CurrentSubDoc();

    [JSExport]
    public static void SetJumpPrintMode(string controlId, bool enabled) =>
        GetOrCreate(controlId).SetJumpPrintMode(enabled);

    [JSExport]
    public static void LoadPrintPreview(string controlId) =>
        GetOrCreate(controlId).LoadPrintPreview();

    [JSExport]
    public static void ClosePrintPreview(string controlId) =>
        GetOrCreate(controlId).ClosePrintPreview();

    [JSExport]
    public static void SetDocumentParameterValue(string controlId, string name, string valueJson)
    {
        var dict = JsonSerializer.Deserialize(valueJson, EmrJsonContext.Default.DictionaryStringString)
                   ?? new Dictionary<string, string>();
        GetOrCreate(controlId).SetDocumentParameterValue(name, dict);
    }

    [JSExport]
    public static int WriteDataFromDataSourceToDocument(string controlId) =>
        GetOrCreate(controlId).WriteDataFromDataSourceToDocument();

    [JSExport]
    public static string GetInfoByDataSourceJson(string controlId, string name)
    {
        var dict = GetOrCreate(controlId).WriteDataFromDocumentToDataSource(name);
        return JsonSerializer.Serialize(dict, EmrJsonContext.Default.DictionaryStringString);
    }

    [JSExport]
    public static string GetLayoutDisplayListJson(string controlId, double bodyLayoutOffset)
    {
        var layout = GetOrCreate(controlId).RefreshLayout(bodyLayoutOffset);
        return JsonSerializer.Serialize(layout, EmrEngineJsonContext.Default.DocumentLayoutResult);
    }

    [JSExport]
    public static int GetDocumentPageNum(string controlId) =>
        GetOrCreate(controlId).CurrentLayout.PageCount;

    [JSExport]
    public static bool GetModified(string controlId) =>
        GetOrCreate(controlId).Modified;

    [JSExport]
    public static bool ResetModified(string controlId, bool modified)
    {
        var inst = GetOrCreate(controlId);
        inst.Modified = modified;
        return inst.Modified;
    }

    [JSExport]
    public static void SetControlReadonly(string controlId, bool isReadonly) =>
        GetOrCreate(controlId).Readonly = isReadonly;

    [JSExport]
    public static void SetFormViewMode(string controlId, string formView)
    {
        var inst = GetOrCreate(controlId);
        inst.Document.Options.BehaviorOptions.FormView = formView;
        inst.RefreshLayout();
    }

    [JSExport]
    public static bool FocusElementById(string controlId, string elementId) =>
        GetOrCreate(controlId).FocusElementById(elementId);

    [JSExport]
    public static int FindTextMatchCount(string controlId, string query, bool matchCase) =>
        GetOrCreate(controlId).FindText(query, matchCase).TotalMatches;

    [JSExport]
    public static int ReplaceAllText(string controlId, string query, string replacement, bool matchCase) =>
        GetOrCreate(controlId).ReplaceAllText(query, replacement, matchCase);

    [JSExport]
    public static bool SelectRangeByPoints(string controlId, int pageIndex, double startX, double startY, double endX, double endY) =>
        GetOrCreate(controlId).SelectRangeByPoints(pageIndex, startX, startY, endX, endY);

    [JSExport]
    public static bool SelectRangeAcrossPages(string controlId, int startPage, double startX, double startY, int endPage, double endX, double endY) =>
        GetOrCreate(controlId).SelectRangeByPoints(endPage, startX, startY, endX, endY, startPage);

    [JSExport]
    public static string GetWriterSelectionStateJson(string controlId) =>
        JsonSerializer.Serialize(GetOrCreate(controlId).GetWriterSelectionState(), EmrEngineJsonContext.Default.WriterSelectionState);

    [JSExport]
    public static void SetPageSettings(string controlId, string paperKind, bool landscape, double left, double right, double top, double bottom) =>
        GetOrCreate(controlId).SetPageSettings(paperKind, landscape, left, right, top, bottom);

    [JSExport]
    public static bool InsertImage(string controlId, string id, string name, string base64OrUrl, double width, double height)
    {
        bool isUrl = base64OrUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase);
        GetOrCreate(controlId).InsertImage(id, name, isUrl ? null : base64OrUrl, isUrl ? base64OrUrl : null, width, height);
        return true;
    }

    [JSExport]
    public static string HitTestElementJson(string controlId, int pageIndex, double x, double y)
    {
        var inst = GetOrCreate(controlId);
        var (hit, charIndex) = PageLayoutEngine.HitTestCharacter(inst.CurrentLayout, pageIndex, x, y);
        if (hit?.ElementId is not null)
        {
            inst.SetCaretAndSelection(hit.ElementId, charIndex);
            var field = inst.GetCurrentInputField();
            if (field is not null)
            {
                return JsonSerializer.Serialize(field, EmrEngineJsonContext.Default.InputFieldPropertiesDto);
            }
        }
        return "{}";
    }
}
