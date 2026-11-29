using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ChartQuill.Core.Dom;
using ChartQuill.Core.Engine;
using ChartQuill.Core.Serialization;
using ChartQuill.Mcp.Protocol;
using ChartQuill.WebPreview.Drafts.Services;
using ChartQuill.WebPreview.Mcp.Models;
using static ChartQuill.Mcp.Protocol.EditorToolCatalog;

namespace ChartQuill.WebPreview.Mcp.Services;

/// <summary>将 MCP 绑定到合成草稿。宿主串行执行工具和工作台请求。</summary>
public sealed class DemoEditorToolExecutor(Func<EmrEditorInstance> getEditor, DemoDraftStore store, string? auditPath) : IEditorToolExecutor
{
    internal const string NoChangesMessage = "草稿已经是这个值，无需改动。";
    private readonly Dictionary<string, BatchChangePreview> previews = new(StringComparer.Ordinal);

    public object Execute(string name, JsonElement arguments, Uri serverAddress)
    {
        if (name is not (InspectDocument or PreviewChanges or Validate))
            throw new ArgumentException("未知 MCP 工具。修改只能在病历工作台复核后应用。");

        CheckKeys(arguments, name == PreviewChanges ? ["documentId", "expectedVersion", "changes"] : ["documentId"]);
        if (ReadString(arguments, "documentId", 100) != DocumentId)
            throw new InvalidOperationException("此服务仅授权 synthetic-outpatient 合成草稿。");

        var editor = getEditor();
        var version = Version(editor);
        Audit(name, editor, version);
        if (name == Validate) return new { version, errors = editor.DocumentValueValidate() };
        var fields = editor.GetAllInputFields();
        var byId = IndexFields(fields);
        var choices = IndexChoices(editor);
        if (name == InspectDocument)
            return new
            {
                documentId = DocumentId, version, savedRevision = store.Read()?.Revision,
                nodes = fields.Select<InputFieldPropertiesDto, object>(field =>
                {
                    var element = editor.FindInputFieldById(field.ID);
                    var rules = element?.ValidateStyle;
                    return new
                    {
                        nodeId = field.ID, field.Name, field.Text, value = field.InnerValue,
                        readOnly = byId[field.ID].Count() != 1 || choices.Contains(field.ID) || IsProtected(editor, field, element),
                        options = field.ListItems, field.MultiSelect,
                        validation = rules is null ? null : new { rules.Required, rules.ValueType, min = rules.CheckMinValue, max = rules.CheckMaxValue, rules.MaxLength }
                    };
                }).Concat(choices.SelectMany(group => group).Select(choice => new
                {
                    nodeId = choice.ID, name = ChoiceName(choice), text = ChoiceText(choice.Checked),
                    value = ChoiceValue(choice.Checked), kind = choice.IsRadio ? "radio" : "checkbox", choice.Checked,
                    group = choice.GroupName, caption = choice.Caption,
                    readOnly = !CanChangeChoice(editor, byId, choices, choice)
                })).ToArray()
            };

        var preview = Preview(editor, byId, choices, arguments, version);
        return new
        {
            documentId = DocumentId, preview.Version, preview.ExpiresAt, preview.Changes, preview.Unchanged,
            reviewUrl = new Uri(serverAddress, $"/scenario.html?review={preview.PreviewToken}").AbsoluteUri
        };
    }

    public BatchChangePreview GetPreview(string token)
    {
        if (!previews.TryGetValue(token, out var preview) || preview.ExpiresAt <= DateTimeOffset.UtcNow)
            throw new InvalidOperationException("预览已过期、取消或应用。请让智能体重新读取并提交。");
        if (preview.Version != Version(getEditor()))
            throw new InvalidOperationException("病历已有其他修改。请让智能体重新读取并提交。");
        return preview;
    }

    public bool CancelPreview(string token) => previews.Remove(token);

    internal void ClearPreviews() => previews.Clear();

    public JsonElement MergePreviewArguments(BatchChangePreview pending, JsonElement arguments)
    {
        CheckKeys(arguments, ["documentId", "expectedVersion", "changes"]);
        var changes = arguments.GetProperty("changes");
        if (changes.ValueKind != JsonValueKind.Array || changes.GetArrayLength() is < 1 or > 8)
            throw new ArgumentException("每批接受 1 至 8 项字段修改。");
        var changedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var updatedRadioGroups = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var choices = IndexChoices(getEditor());
        foreach (var change in changes.EnumerateArray())
        {
            CheckKeys(change, ["nodeId", "newText", "reason"]);
            var id = ReadString(change, "nodeId", 4000);
            if (!changedIds.Add(id)) throw new ArgumentException("同一个字段只能修改一次。");
            if (RadioGroup(choices[id].FirstOrDefault()) is { } group && ReadChoiceValue(ReadString(change, "newText", 4000)))
                updatedRadioGroups.Add(group);
        }
        var existing = pending.Changes
            .Where(change => !change.ImplicitChoiceChange && !changedIds.Contains(change.NodeId) &&
                !(change.NewValue == "true" && RadioGroup(choices[change.NodeId].FirstOrDefault()) is { } group && updatedRadioGroups.Contains(group)))
            .Select(change => JsonSerializer.SerializeToElement(new { nodeId = change.NodeId, newText = change.NewText, reason = change.Reason }));
        return JsonSerializer.SerializeToElement(new
        {
            documentId = arguments.GetProperty("documentId"),
            expectedVersion = arguments.GetProperty("expectedVersion"),
            changes = existing.Concat(changes.EnumerateArray()).ToArray()
        });
    }

    public EmrEditorInstance ApplyPreview(string token)
    {
        var preview = GetPreview(token);
        var editor = getEditor();
        var fields = IndexFields(editor.GetAllInputFields());
        var choices = IndexChoices(editor);
        Audit("workbench_apply_preview", editor, preview.Version);
        editor.WithFieldEditUndoGroup(() =>
        {
            foreach (var change in preview.Changes)
            {
                if (choices.Contains(change.NodeId))
                {
                    var choice = GetEditableChoice(editor, fields, choices, change.NodeId);
                    if (!editor.ToggleCheckBox(choice.ID!, ReadChoiceValue(change.NewValue)))
                        throw new InvalidOperationException("编辑器拒绝修改：" + change.Name);
                    continue;
                }
                var field = GetEditableField(editor, fields, change.NodeId);
                if (!editor.SetElementInnerValueStringById(field.ID, change.NewValue, change.NewText))
                    throw new InvalidOperationException("编辑器拒绝修改：" + change.Name);
            }
        });
        previews.Remove(token);
        return editor;
    }

    private BatchChangePreview Preview(EmrEditorInstance editor, ILookup<string, InputFieldPropertiesDto> fields,
        ILookup<string, XTextCheckBoxElement> choices, JsonElement arguments, string version)
    {
        if (ReadString(arguments, "expectedVersion", 64) != version)
            throw new InvalidOperationException("病历版本已改变，请重新读取并预览。");
        var changes = arguments.GetProperty("changes");
        if (changes.ValueKind != JsonValueKind.Array || changes.GetArrayLength() is < 1 or > 8)
            throw new ArgumentException("每批接受 1 至 8 项字段修改。");

        var planned = new List<PlannedFieldChange>();
        var unchanged = new List<UnchangedField>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var selectedRadioGroups = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var impliedChanges = new List<PlannedFieldChange>();
        foreach (var item in changes.EnumerateArray())
        {
            CheckKeys(item, ["nodeId", "newText", "reason"]);
            if (item.GetProperty("nodeId").ValueKind != JsonValueKind.String || item.GetProperty("nodeId").GetString() is not { Length: > 0 } id)
                throw new ArgumentException("nodeId 必须是病历字段的稳定标识。");
            if (!seen.Add(id)) throw new ArgumentException("同一个字段只能修改一次。");
            var text = ReadString(item, "newText", 4000, allowEmpty: true);
            var reason = ReadString(item, "reason", 500);
            if (choices.Contains(id))
            {
                var choice = GetEditableChoice(editor, fields, choices, id);
                bool next = ReadChoiceValue(text);
                if (next && RadioGroup(choice) is { } group)
                {
                    if (!selectedRadioGroups.Add(group)) throw new ArgumentException($"【{group}】只能选择一项。");
                    foreach (var sibling in editor.Document.DescendantsAndSelf().OfType<XTextCheckBoxElement>()
                                 .Where(candidate => candidate.Checked && candidate != choice &&
                                     string.Equals(RadioGroup(candidate), group, StringComparison.OrdinalIgnoreCase)))
                    {
                        if (!CanChangeChoice(editor, fields, choices, sibling))
                            throw new InvalidOperationException("当前单选组包含无法取消的选项：" + ChoiceName(sibling));
                        impliedChanges.Add(PlanChoice(sibling, false, "同一组单选项联动", implicitChange: true));
                    }
                }
                if (next != choice.Checked) planned.Add(PlanChoice(choice, next, reason));
                else unchanged.Add(new UnchangedField(ChoiceName(choice), ChoiceText(next)));
                continue;
            }
            var field = GetEditableField(editor, fields, id);
            var label = field.Name ?? id;
            var value = text;
            if (field.ListItems.Count > 0 && text.Length > 0 && !field.MultiSelect)
            {
                var option = field.ListItems.FirstOrDefault(option => option.Text == text)
                    ?? field.ListItems.FirstOrDefault(option => option.Value == text)
                    ?? throw new ArgumentException($"【{label}】请使用该字段现有的字典选项。");
                text = option.Text;
                value = option.Value;
            }

            ValidateReplacement(label, text, editor.FindInputFieldById(field.ID)?.ValidateStyle);
            if (field.Text == text && (field.InnerValue ?? field.Text) == value)
            {
                unchanged.Add(new UnchangedField(label, text));
                continue;
            }
            planned.Add(new PlannedFieldChange { NodeId = id, Name = label, OriginalText = field.Text, NewText = text, NewValue = value, Reason = reason });
        }

        planned.InsertRange(0, impliedChanges.Where(change => !seen.Contains(change.NodeId)));
        if (planned.Count == 0) throw new ArgumentException(NoChangesMessage);
        var now = DateTimeOffset.UtcNow;
        foreach (var expired in previews.Where(pair => pair.Value.ExpiresAt <= now).Select(pair => pair.Key).ToArray())
            previews.Remove(expired);
        if (previews.Count >= 64) throw new InvalidOperationException("待复核的预览过多，请先取消或完成已有预览。");
        var preview = new BatchChangePreview
        {
            PreviewToken = Guid.NewGuid().ToString("N"), Version = version, ExpiresAt = now.AddMinutes(10),
            Changes = planned, Unchanged = unchanged
        };
        previews.Add(preview.PreviewToken, preview);
        return preview;
    }

    private static void ValidateReplacement(string label, string text, ValidateStyle? rules)
    {
        if (rules is null) return;
        if (rules.Required && string.IsNullOrWhiteSpace(text))
            throw new ArgumentException($"【{label}】是必填字段。");
        if (text.Length > rules.MaxLength)
            throw new ArgumentException($"【{label}】最多接受 {rules.MaxLength} 个字符。");
        if (string.IsNullOrWhiteSpace(text) ||
            !(string.Equals(rules.ValueType, "Numeric", StringComparison.OrdinalIgnoreCase) || rules.CheckMinValue.HasValue || rules.CheckMaxValue.HasValue))
            return;
        if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) || !double.IsFinite(number))
            throw new ArgumentException($"【{label}】需要数值，请按字段格式提交。");
        if (number < rules.CheckMinValue)
            throw new ArgumentException($"【{label}】的值 {text} 小于模板下限 {rules.CheckMinValue:g}。");
        if (number > rules.CheckMaxValue)
            throw new ArgumentException($"【{label}】的值 {text} 大于模板上限 {rules.CheckMaxValue:g}。");
    }

    private static InputFieldPropertiesDto GetEditableField(EmrEditorInstance editor, ILookup<string, InputFieldPropertiesDto> fields, string id)
    {
        var matches = fields[id];
        if (matches.Count() != 1) throw new InvalidOperationException("字段不存在或标识不唯一：" + id);
        var field = matches.First();
        if (!string.Equals(field.ID, id, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("请使用读取病历时返回的字段标识：" + field.ID);
        if (IsProtected(editor, field, editor.FindInputFieldById(field.ID)))
            throw new InvalidOperationException("字段受保护或由模板自动计算：" + (field.Name ?? id));
        return field;
    }

    private static ILookup<string, InputFieldPropertiesDto> IndexFields(IEnumerable<InputFieldPropertiesDto> fields) =>
        fields.SelectMany(field => new[]
            {
                field.ID,
                field.CustomAttributes.GetValueOrDefault("mrCtrlObjectNo"),
                field.CustomAttributes.GetValueOrDefault("mrControlId")
            }
            .OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(id => (Id: id, Field: field)))
        .ToLookup(entry => entry.Id, entry => entry.Field, StringComparer.OrdinalIgnoreCase);

    private static bool IsProtected(EmrEditorInstance editor, InputFieldPropertiesDto field, XTextElement? element) =>
        string.IsNullOrWhiteSpace(field.ID) || editor.Readonly || editor.Document.Readonly || editor.Document.ContentReadonly ||
        field.Readonly || field.ReadonlySubDocument || element is null || element.ContentReadonly || element.ValueExpression is { Length: > 0 };

    private static ILookup<string, XTextCheckBoxElement> IndexChoices(EmrEditorInstance editor) =>
        editor.Document.DescendantsAndSelf().OfType<XTextCheckBoxElement>()
            .Where(choice => !string.IsNullOrWhiteSpace(choice.ID))
            .ToLookup(choice => choice.ID!, StringComparer.OrdinalIgnoreCase);

    private static bool CanChangeChoice(EmrEditorInstance editor, ILookup<string, InputFieldPropertiesDto> fields,
        ILookup<string, XTextCheckBoxElement> choices, XTextCheckBoxElement choice) =>
        choice.ID is { Length: > 0 } id && choices[id].Count() == 1 && !fields.Contains(id) && editor.CanEditChoice(choice);

    private static XTextCheckBoxElement GetEditableChoice(EmrEditorInstance editor, ILookup<string, InputFieldPropertiesDto> fields,
        ILookup<string, XTextCheckBoxElement> choices, string id)
    {
        var choice = choices[id].First();
        if (!CanChangeChoice(editor, fields, choices, choice)) throw new InvalidOperationException("选项受保护或标识不唯一：" + ChoiceName(choice));
        return choice;
    }

    private static string? RadioGroup(XTextCheckBoxElement? choice) =>
        choice is { IsRadio: true, GroupName.Length: > 0 } ? choice.GroupName : null;

    private static string ChoiceName(XTextCheckBoxElement choice) => choice.Name ?? choice.Caption ?? choice.ID ?? "单选项";
    private static string ChoiceText(bool selected) => selected ? "已选中" : "未选中";
    private static string ChoiceValue(bool selected) => selected ? "true" : "false";

    private static bool ReadChoiceValue(string value) => value.Trim().ToLowerInvariant() switch
    {
        "true" or "已选中" => true,
        "false" or "未选中" => false,
        _ => throw new ArgumentException("勾选项请用 true 或 false 指定目标状态。")
    };

    private static PlannedFieldChange PlanChoice(XTextCheckBoxElement choice, bool selected, string reason, bool implicitChange = false) => new()
    {
        NodeId = choice.ID!, Name = ChoiceName(choice), OriginalText = ChoiceText(choice.Checked),
        NewText = ChoiceText(selected), NewValue = ChoiceValue(selected), Reason = reason, ImplicitChoiceChange = implicitChange
    };

    private void Audit(string tool, EmrEditorInstance editor, string version)
    {
        if (auditPath is not null)
            File.AppendAllText(auditPath, JsonSerializer.Serialize(new { time = DateTimeOffset.UtcNow, tool, documentId = DocumentId, version, actor = editor.CurrentUser?.Id }) + Environment.NewLine);
    }

    private static string Version(EmrEditorInstance editor) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(editor.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.Xml }))));

    private static void CheckKeys(JsonElement arguments, string[] keys)
    {
        if (arguments.ValueKind != JsonValueKind.Object) throw new ArgumentException("工具参数必须为对象。");
        var found = new HashSet<string>(StringComparer.Ordinal);
        foreach (var argument in arguments.EnumerateObject())
            if (!keys.Contains(argument.Name, StringComparer.Ordinal) || !found.Add(argument.Name))
                throw new ArgumentException("未知或重复的参数：" + argument.Name);
        foreach (var key in keys)
            if (!found.Contains(key)) throw new ArgumentException("缺少参数：" + key);
    }

    private static string ReadString(JsonElement arguments, string name, int maxLength, bool allowEmpty = false) =>
        arguments.GetProperty(name).ValueKind == JsonValueKind.String && arguments.GetProperty(name).GetString() is { } text &&
        text.Length <= maxLength && (allowEmpty || !string.IsNullOrWhiteSpace(text))
            ? text : throw new ArgumentException($"参数 {name} 必须为有效字符串，最多 {maxLength} 个字符。");
}
