using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using ChartQuill.Core.Dom;
using ChartQuill.Core.Engine;
using ChartQuill.Core.Layout;
using ChartQuill.Core.Serialization;
using ChartQuill.DesktopHost;

Console.OutputEncoding = Encoding.UTF8;
Console.WriteLine("=========================================================================");
Console.WriteLine("  落笔成历 · ChartQuill (.NET 10 / C# 14) 电子病历编辑器核心验收测试");
Console.WriteLine("=========================================================================\n");

int passed = 0;
int failed = 0;

void Assert(bool condition, string testName)
{
    if (condition)
    {
        passed++;
        Console.WriteLine($"  [PASS] {testName}");
    }
    else
    {
        failed++;
        Console.WriteLine($"  [FAIL] {testName}");
    }
}

const string sampleAdmissionXml = """
<?xml version="1.0" encoding="utf-8"?>
<XTextDocument xmlns:xsd="http://www.w3.org/2001/XMLSchema" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" EditorVersionString="10.0.0.0">
  <PageSettings>
    <PaperKind>A4</PaperKind>
    <PaperWidth>794</PaperWidth>
    <PaperHeight>1123</PaperHeight>
    <LeftMargin>64</LeftMargin>
    <RightMargin>64</RightMargin>
    <TopMargin>72</TopMargin>
    <BottomMargin>72</BottomMargin>
  </PageSettings>
  <ContentStyles>
    <Styles>
      <Style Index="0"><FontName>宋体</FontName><FontSize>10.5</FontSize><Color>#000000</Color></Style>
      <Style Index="1"><FontName>黑体</FontName><FontSize>14</FontSize><Bold>true</Bold><Align>Center</Align></Style>
    </Styles>
  </ContentStyles>
  <XElements>
    <Element xsi:type="XTextHeader">
      <XElements>
        <Element xsi:type="XString" StyleIndex="1"><Text>测试医院 · 住院病历（入院记录）</Text></Element>
      </XElements>
    </Element>
    <Element xsi:type="XTextBody">
      <XElements>
        <Element xsi:type="XTextTable">
          <ID>TABLE_MAIN</ID>
          <Columns>
            <Element xsi:type="XTextTableColumn"><Width>220</Width></Element>
            <Element xsi:type="XTextTableColumn"><Width>220</Width></Element>
            <Element xsi:type="XTextTableColumn"><Width>220</Width></Element>
          </Columns>
          <XElements>
            <Element xsi:type="XTextTableRow">
              <HeaderStyle>true</HeaderStyle>
              <XElements>
                <Element xsi:type="XTextTableCell">
                  <XElements>
                    <Element xsi:type="XString"><Text>姓名：</Text></Element>
                    <Element xsi:type="XTextInputFieldElement">
                      <ID>FIELD_PATIENT_NAME</ID>
                      <Name>患者姓名</Name>
                      <ValueBinding><DataSource>INP_PATIENT_DS</DataSource><BindingPath>patientName</BindingPath></ValueBinding>
                      <ValidateStyle><Required>true</Required></ValidateStyle>
                      <CustomAttributes>
                        <Attribute><Name>mrControlId</Name><Value>1833946416050184001</Value></Attribute>
                        <Attribute><Name>mrCtrlObjectNo</Name><Value>OBJ_PATIENT_NAME</Value></Attribute>
                      </CustomAttributes>
                    </Element>
                  </XElements>
                </Element>
                <Element xsi:type="XTextTableCell">
                  <XElements>
                    <Element xsi:type="XString"><Text>体温(℃)：</Text></Element>
                    <Element xsi:type="XTextInputFieldElement">
                      <ID>FIELD_TEMP</ID>
                      <Name>入院体温</Name>
                      <InnerValue>36.8</InnerValue>
                      <ValidateStyle><Required>true</Required><ValueType>Numeric</ValueType><CheckMinValue>35.0</CheckMinValue><CheckMaxValue>42.5</CheckMaxValue></ValidateStyle>
                      <CustomAttributes>
                        <Attribute><Name>mrControlId</Name><Value>1833946416050184002</Value></Attribute>
                        <Attribute><Name>mrCtrlObjectNo</Name><Value>OBJ_BODY_TEMP</Value></Attribute>
                      </CustomAttributes>
                      <XElements><Element xsi:type="XString"><Text>36.8</Text></Element></XElements>
                    </Element>
                  </XElements>
                </Element>
                <Element xsi:type="XTextTableCell">
                  <XElements>
                    <Element xsi:type="XString"><Text>性别：</Text></Element>
                    <Element xsi:type="XTextInputFieldElement">
                      <ID>FIELD_SEX</ID>
                      <Name>性别</Name>
                      <EditStyle>DropdownList</EditStyle>
                      <ListItems>
                        <Item><Text>男</Text><Value>1</Value></Item>
                        <Item><Text>女</Text><Value>2</Value></Item>
                      </ListItems>
                      <XElements><Element xsi:type="XString"><Text>男</Text></Element></XElements>
                    </Element>
                  </XElements>
                </Element>
              </XElements>
            </Element>
          </XElements>
        </Element>
        <Element xsi:type="XParagraphFlag" />
        <Element xsi:type="XTextInputFieldElement">
          <ID>FIELD_HEIGHT</ID><Name>身高cm</Name><InnerValue>175</InnerValue>
          <XElements><Element xsi:type="XString"><Text>175</Text></Element></XElements>
        </Element>
        <Element xsi:type="XTextInputFieldElement">
          <ID>FIELD_WEIGHT</ID><Name>体重kg</Name><InnerValue>70</InnerValue>
          <XElements><Element xsi:type="XString"><Text>70</Text></Element></XElements>
        </Element>
        <Element xsi:type="XTextInputFieldElement">
          <ID>FIELD_BMI</ID><Name>BMI</Name><ValueExpression>BMI(FIELD_WEIGHT,FIELD_HEIGHT)</ValueExpression>
        </Element>
        <Element xsi:type="XTextCheckBoxElement"><ID>CHK_ALLERGY</ID><Checked>true</Checked><Caption>药物过敏</Caption></Element>
        <Element xsi:type="XTextInputFieldElement">
          <ID>FIELD_ALLERGY_DRUG</ID><Name>过敏药物</Name><VisibleExpression>CHK_ALLERGY==true</VisibleExpression>
          <XElements><Element xsi:type="XString"><Text>青霉素</Text></Element></XElements>
        </Element>
        <Element xsi:type="XParagraphFlag" />
        <Element xsi:type="XString"><Text>主诉：</Text></Element>
        <Element xsi:type="XTextInputFieldElement">
          <ID>FIELD_CHIEF_COMPLAINT</ID>
          <Name>主诉</Name>
          <InnerValue>反复咳嗽、咳痰3天，加重伴发热1天。</InnerValue>
          <ValidateStyle><Required>true</Required></ValidateStyle>
          <CustomAttributes>
            <Attribute><Name>mrControlId</Name><Value>1833946416050184192</Value></Attribute>
            <Attribute><Name>mrCtrlObjectNo</Name><Value>OBJ_CHIEF_COMPLAINT</Value></Attribute>
          </CustomAttributes>
          <XElements><Element xsi:type="XString"><Text>反复咳嗽、咳痰3天，加重伴发热1天。</Text></Element></XElements>
        </Element>
        <Element xsi:type="XParagraphFlag" />
      </XElements>
    </Element>
  </XElements>
</XTextDocument>
""";

var editor = new EmrEditorInstance("myWriterControl-1");
Assert(editor.LoadDocumentFromString(sampleAdmissionXml, "xml"), "1. 成功解析 DCWriter XTextDocument 入院记录 XML");
Assert(editor.GetAllInputFields().Count == 8, $"2. 准确识别全部结构化输入域与内联下拉字典 (Count={editor.GetAllInputFields().Count})");
Assert(editor.DocumentValueValidate().Count == 1, "3. 必填项校验准确拦截未填写的【患者姓名】");

editor.SetDocumentParameterValue("INP_PATIENT_DS", new Dictionary<string, string> { ["patientName"] = "张三" });
Assert(editor.WriteDataFromDataSourceToDocument() == 1 && editor.DocumentValueValidate().Count == 0, "4. HIS 数据源回填成功且必填项校验全部通过");

editor.SetElementInnerValueStringById("OBJ_BODY_TEMP", "45.0", "45.0");
Assert(editor.DocumentValueValidate().Any(e => e.ErrorType == "MaxValue"), "5. 数据元值域范围校验成功拦截超高体温 (45.0℃)");
editor.SetElementInnerValueStringById("OBJ_BODY_TEMP", "37.2", "37.2");

// 测试级联表达式 (BMI 自动计算 + 勾选框显隐联动)
var bmiField = editor.FindInputFieldById("FIELD_BMI");
Assert(bmiField?.Text == "22.86", $"6. 文档内级联表达式自动算出初始 BMI = {bmiField?.Text} (70kg / 1.75m²)");
editor.SetElementInnerValueStringById("FIELD_WEIGHT", "80", "80");
Assert(bmiField?.Text == "26.12", $"7. 修改体重为 80kg 后级联表达式实时重算 BMI = {bmiField?.Text}");

editor.ToggleCheckBox("CHK_ALLERGY", false);
Assert(editor.FindInputFieldById("FIELD_ALLERGY_DRUG")?.Visible == false, "8. 取消勾选【药物过敏】后自动隐藏过敏药物详情输入域 (VisibleExpression)");
editor.ToggleCheckBox("CHK_ALLERGY", true);

var radioEditor = new EmrEditorInstance("native-radio-score");
const string radioScoreXml = """
    <XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
      <XElements><Element xsi:type="XTextBody"><XElements>
        <Element xsi:type="XInputField"><ID>total</ID><ValueExpression>[score-a]+[score-b]</ValueExpression></Element>
        <Element xsi:type="XInputField"><ID>score-a</ID><ValueExpression>[choice-a]</ValueExpression></Element>
        <Element xsi:type="XInputField"><ID>score-b</ID><ValueExpression>[choice-b]</ValueExpression></Element>
        <Element xsi:type="XParagraphFlag" />
        <Element xsi:type="XTextRadioBox"><ID>radio-a4</ID><Caption>Four</Caption><Width>200</Width><Height>62</Height>
          <GroupName>choice-a</GroupName><CheckedValue>4</CheckedValue><VisualStyle>CheckBox</VisualStyle><Deleteable>false</Deleteable>
        </Element>
        <Element xsi:type="XTextRadioBox"><ID>radio-a3</ID><Caption>Three</Caption><GroupName>choice-a</GroupName><CheckedValue>3</CheckedValue></Element>
        <Element xsi:type="XTextRadioBox"><ID>radio-b6</ID><Caption>Six</Caption><GroupName>choice-b</GroupName><CheckedValue>6</CheckedValue></Element>
      </XElements></Element></XElements>
    </XTextDocument>
    """;
bool radioLoaded = radioEditor.LoadDocumentFromString(radioScoreXml, "xml");
bool radioHit = radioEditor.CurrentLayout.Pages[0].HitBoxes.Any(hit => hit.ElementId == "radio-a4" && Math.Abs(hit.Width - 56.32) < 0.01);
bool toggledRadio = radioEditor.ToggleCheckBox("radio-a4") && radioEditor.FindInputFieldById("total")?.InnerValue == "4" &&
    radioEditor.ToggleCheckBox("radio-a3") && radioEditor.FindElementById("radio-a4") is XTextCheckBoxElement { Checked: false } &&
    radioEditor.FindInputFieldById("score-a")?.InnerValue == "3" && radioEditor.ToggleCheckBox("radio-b6") &&
    radioEditor.FindInputFieldById("total")?.InnerValue == "9";
bool clearedRadio = radioEditor.ToggleCheckBox("radio-a3") && radioEditor.FindInputFieldById("score-a")?.InnerValue == "" &&
    radioEditor.FindInputFieldById("total")?.InnerValue == "6" && radioEditor.Undo() && radioEditor.FindInputFieldById("total")?.InnerValue == "9";
string radioSaved = radioEditor.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.Xml });
Assert(radioLoaded && radioHit && toggledRadio && clearedRadio && radioSaved.Contains("<Deleteable>false</Deleteable>") &&
       radioEditor.LoadDocumentFromString(radioSaved, "xml") && radioEditor.FindInputFieldById("total")?.InnerValue == "9" &&
       radioEditor.FindElementById("radio-a3") is XTextCheckBoxElement { Checked: true, XsiType: "XTextRadioBox" },
    "原版单选框按标题确定宽度并保留类型和属性，支持组内切换、分项合计及撤销重开");

// 测试自由富文本光标、原位 IME 打字、退格与选区导出
editor.SetCaretAndSelection("FIELD_PATIENT_NAME", 2);
editor.InsertTextAtCaret("（急诊）");
Assert(editor.FindInputFieldById("FIELD_PATIENT_NAME")?.Text == "张三（急诊）", "9. 原位光标处 IME 中文输入成功 ('张三' -> '张三（急诊）')");
editor.HandleEditorKey("Backspace");
Assert(editor.FindInputFieldById("FIELD_PATIENT_NAME")?.Text == "张三（急诊", "10. 键盘 Backspace 退格删除单个字符成功");
editor.SetCaretAndSelection("FIELD_PATIENT_NAME", 0, 2);
Assert(editor.DocumentSelection("TEXT") == "张三", $"11. 跨字符选区提取 DocumentSelection('TEXT') == '{editor.DocumentSelection("TEXT")}'");

// 测试无限 Undo / Redo 事务栈
int undoBefore = editor.CanUndoCount;
editor.Undo();
editor.Undo();
Assert(editor.FindInputFieldById("FIELD_PATIENT_NAME")?.Text == "张三" && editor.CanRedoCount >= 2,
    $"12. Undo 撤销事务栈恢复原值成功 (UndoStack={undoBefore}, RedoStack={editor.CanRedoCount})");
editor.Redo();
Assert(editor.FindInputFieldById("FIELD_PATIENT_NAME")?.Text == "张三（急诊）", "13. Redo 重做事务栈恢复成功");

// 测试四级医师审签红蓝双色字符级 Diff 留痕
editor.UserLoginByUserLoginInfo("DOC_2001", "李主任", (int)PhysicianPermissionLevel.ChiefPhysician, enableRevisionTrack: true);
editor.SetElementInnerValueStringById("FIELD_CHIEF_COMPLAINT", "反复咳嗽、咳痰5天，伴高热2天。", "反复咳嗽、咳痰5天，伴高热2天。");
var htmlWithTrace = editor.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.Html, CommitUserTrace = false });
Assert(htmlWithTrace.Contains("emr-del") && htmlWithTrace.Contains("emr-ins") && htmlWithTrace.Contains("3天，加重伴发热1"),
    "14. 主任医师修改主诉后自动执行字符级 Diff 保留原下级医师删除线与下划线留痕");

// 测试复杂表格动态编辑（增删行列、合并/拆分单元格、斜线表头）
editor.TableInsertRow("TABLE_MAIN", insertBelow: true);
editor.TableMergeCells("TABLE_MAIN", 1, 0, 1, 2);
editor.TableSetCellDiagonal("TABLE_MAIN", 0, 0, "TopLeftToBottomRight");
var tableLayout = editor.RefreshLayout();
Assert(tableLayout.Pages[0].Commands.Any(c => c.Kind == RenderCommandKind.DrawDiagonalLine), "15. 表格动态新增行、跨列合并单元格与斜线表头渲染成功");
editor.TableSplitCell("TABLE_MAIN", 1, 0);

// 测试 6 大类专科医学表达式图元与 25+ 项临床公式计算器
editor.InsertOrUpdateMedicalExpression("EXPR_MENSTRUAL", "MenstrualHistory", "13", "5-6", "28-30", "2026-11-10");
editor.InsertOrUpdateMedicalExpression("EXPR_DENTAL", "DentalArch", "76", "68", "5", "67");
editor.InsertOrUpdateMedicalExpression("EXPR_PUPIL", "PupilChart", "3.0", "灵敏", "灵敏", "3.0");
editor.InsertOrUpdateMedicalExpression("EXPR_VITALS", "VitalSignsMiniChart", null, null, null, null, "36.8,37.8,38.9,37.4,36.6");
Assert(editor.GetAllMedicalExpressions().Count == 4 &&
       editor.CurrentLayout.Pages[0].Commands.Count(c => c.Kind == RenderCommandKind.DrawMedicalExpression) == 4,
    "16. 专科医学表达式图元（月经史分式、十字牙位图、瞳孔对光反射图、三测单体温趋势图）序列化与矢量排版成功");

var calcSodium = EmrEditorInstance.CalculateClinicalFormula("SODIUM_DEFICIT", new Dictionary<string, double> { ["gender"] = 0, ["na"] = 130, ["weight"] = 60 });
Assert(calcSodium == "432.0", $"17. 内置临床医学公式计算器准确计算男性应补钠总量 = {calcSodium} mmol");

// 测试病程记录连续排版与子文档懒加载契约 (progressNotesEditor/index.vue)
int subCount = editor.AppendSubDocuments(new SubDocumentsBatchOptions
{
    Files =
    [
        "<XTextDocument><XElements><Element xsi:type=\"XTextBody\"><XElements><Element xsi:type=\"XString\"><Text>2026-11-26 首次病程记录内容</Text></Element></XElements></Element></XElements></XTextDocument>",
        "<XTextDocument><XElements><Element xsi:type=\"XTextBody\"><XElements><Element xsi:type=\"XString\"><Text>2026-11-27 主治医师查房记录内容</Text></Element></XElements></Element></XElements></XTextDocument>"
    ],
    Options =
    [
        new SubDocumentOptionItem { Id = "SUB_COURSE_01", Title = "首次病程记录", Readonly = true, Newpage = false },
        new SubDocumentOptionItem { Id = "SUB_COURSE_02", Title = "日常病程记录", Readonly = false, Newpage = false }
    ]
});
var subIds = editor.GetAllSubDocumentIDs();
var subProps = editor.GetElementProperties("SUB_COURSE_02");
Assert(subCount == 2 && subIds.Count == 2 && subProps?.TopInOwnerPage > 0,
    $"18. 病程记录子文档连续追加与 300-DPI 位置度量成功 (SubDocs={string.Join(",", subIds)}, TopInOwnerPage={subProps?.TopInOwnerPage})");
Assert(editor.SelectSubDocumentByID("SUB_COURSE_02") && editor.CurrentSubDoc() == "SUB_COURSE_02",
    "19. SelectSubDocumentByID 与 CurrentSubDoc 病程定位成功");

const string nativeNotesXml = """
    <XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
      <ContentStyles><Default><FontName>Times New Roman</FontName><FontSize>12</FontSize></Default></ContentStyles>
      <XElements><Element xsi:type="XTextBody"><XElements>
        <Element xsi:type="XTextSubDocument"><ID>note-a</ID><NewPage>true</NewPage><AcceptTab>true</AcceptTab>
          <CompressOwnerLineSpacing>true</CompressOwnerLineSpacing><XElements>
            <Element xsi:type="XInputField"><ID>note-a-field</ID><Text>First note</Text></Element><Element xsi:type="XParagraphFlag" />
          </XElements>
        </Element>
        <Element xsi:type="XTextSubDocument"><ID>note-b</ID><NewPage>true</NewPage><ContentReadonly>true</ContentReadonly>
          <EnablePermission>true</EnablePermission><XElements>
            <Element xsi:type="XInputField"><ID>note-b-field</ID><Text>Second note</Text></Element><Element xsi:type="XParagraphFlag" />
          </XElements>
        </Element>
      </XElements></Element></XElements>
    </XTextDocument>
    """;
var nativeNotes = new EmrEditorInstance("native-notes");
nativeNotes.LoadDocumentFromString(nativeNotesXml, "xml");
var noteLayouts = nativeNotes.GetSubDocumentLayouts();
Assert(nativeNotes.GetAllSubDocumentIDs().SequenceEqual(["note-a", "note-b"]) && nativeNotes.CurrentSubDoc() == "note-a" &&
       nativeNotes.CurrentLayout.PageCount == 2 && noteLayouts[0].Position.OwnerPageIndex == 0 && noteLayouts[1].Position.OwnerPageIndex == 1 &&
       noteLayouts[1].Elements.Last().OwnerPageIndex == 1 && Math.Abs(noteLayouts[1].Position.TopInOwnerPage * 0.32 - 97) < 0.01 &&
       Math.Abs(noteLayouts[1].Position.Height * 0.32 - 21.12) < 0.01,
    "原版病程子文档保留 ID 和实际位置，页首首条不增加空白页，第二条支持强制换页");

bool selectedProtectedNote = nativeNotes.SelectSubDocumentByID("note-b") && nativeNotes.CurrentSubDoc() == "note-b" &&
    nativeNotes.FocusedPageIndexBase0 == 1 && !nativeNotes.SelectSubDocumentByID("missing") &&
    nativeNotes.CurrentSubDoc() == "note-b" && !nativeNotes.InsertTextAtCaret("Blocked");
bool protectedNoteField = nativeNotes.FocusElementById("note-b-field") &&
    nativeNotes.GetCurrentInputField() is { ReadonlySubDocument: true } &&
    !nativeNotes.InsertTextAtCaret("Blocked") && nativeNotes.FindInputFieldById("note-b-field")?.Text == "Second note";
bool scopedEdit = nativeNotes.SelectSubDocumentByID("note-a") && nativeNotes.InsertTextAtCaret("Rewritten note") &&
    nativeNotes.Document.Body!.Elements is [XTextSubDocumentElement edited, XTextSubDocumentElement] &&
    edited.GetPlainText() == "Rewritten note\n" && nativeNotes.FindInputFieldById("note-b-field")?.Text == "Second note";
Assert(selectedProtectedNote && protectedNoteField && scopedEdit && nativeNotes.Undo() &&
       nativeNotes.FindInputFieldById("note-a-field")?.Text == "First note" && nativeNotes.CurrentSubDoc() == "note-a",
    "定位后编辑只作用于所选病程，锁定病程拒绝交互编辑，撤销保留病程和字段");

string nativeNotesSaved = nativeNotes.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.Xml });
var nativeNotesXmlRoot = XDocument.Parse(nativeNotesSaved);
var notesRoundTrip = nativeNotes.LoadDocumentFromString(nativeNotesSaved, "xml");
Assert(notesRoundTrip && nativeNotes.GetAllSubDocumentIDs().SequenceEqual(["note-a", "note-b"]) && nativeNotes.CurrentSubDoc() == "note-a" &&
       nativeNotes.CurrentLayout.PageCount == 2 && nativeNotesXmlRoot.Descendants("CompressOwnerLineSpacing").Single().Value == "true" &&
       nativeNotesXmlRoot.Descendants("EnablePermission").Single().Value == "true" &&
       nativeNotesXmlRoot.Descendants("NewPage").Count() == 2 && nativeNotesXmlRoot.Descendants("AcceptTab").Single().Value == "true",
    "原版病程 XML 重开保留层级、换页与附加属性");

const string nativeParagraph = """<Element xsi:type="XParagraphFlag"/>""";
const string fillerLine = """<Element xsi:type="XString"><Text>Filler</Text></Element>""" + nativeParagraph;
var endOfPageNotes = new EmrEditorInstance("native-terminal-note");
endOfPageNotes.LoadDocumentFromString($$"""
    <XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
      <ContentStyles><Default><FontName>Times New Roman</FontName><FontSize>12</FontSize></Default></ContentStyles>
      <XElements><Element xsi:type="XTextBody"><XElements>
        {{string.Concat(Enumerable.Repeat(fillerLine, 42))}}
        <Element xsi:type="XTextSubDocument"><ID>terminal-note</ID><XElements>{{fillerLine}}</XElements></Element>
        {{nativeParagraph}}
      </XElements></Element></XElements>
    </XTextDocument>
    """, "xml");
var endOfPageRoundTrip = XDocument.Parse(endOfPageNotes.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.Xml }));
var endOfPageBody = endOfPageRoundTrip.Root!.Element("XElements")!.Element("Element")!.Element("XElements")!;
var savedTerminalParagraph = endOfPageBody.Elements("Element").Last();
bool closesNativeNote = endOfPageNotes.CurrentLayout.PageCount == 1 &&
    savedTerminalParagraph.Attribute(XName.Get("type", "http://www.w3.org/2001/XMLSchema-instance"))?.Value == "XParagraphFlag";
endOfPageBody.Add(new XElement(savedTerminalParagraph));
Assert(closesNativeNote && endOfPageNotes.LoadDocumentFromString(endOfPageRoundTrip.ToString(), "xml") &&
       endOfPageNotes.CurrentLayout.PageCount == 2,
    "页底原版病程后的首个外层段落标记随 XML 保存，第二个标记才增加空白行");

// 测试跳跃续打 JumpPrintMode 与纵向续打偏移 BodyLayoutOffset
editor.SetJumpPrintMode(true);
Assert(editor.CurrentLayout.Pages[0].Commands.Any(c => c.Kind == RenderCommandKind.DrawContinuePrintMask),
    "20. SetJumpPrintMode / BodyLayoutOffset 病历续打跳过区域遮罩生成成功");
editor.SetJumpPrintMode(false);

// 测试多格式导出与 C/S 桌面宿主控制器字符级双击命中
var exportedXml = editor.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.Xml, CommitUserTrace = true });
var exportedJson = editor.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.Json });
Assert(exportedXml.Contains("XTextMedicalExpressionElement") && exportedXml.Contains("XTextSubDocumentElement") && exportedJson.Contains("1833946416050184192"),
    "21. 导出 XML 与 JSON 完整保留专科医学表达式、病程子文档及 Java 后端结构化数据元");

using var desktopCtrl = new ChartQuillDesktopControl("cs-winforms-wpf-host");
InputFieldPropertiesDto? dblClickedField = null;
desktopCtrl.InputFieldDoubleClicked += (_, field) => dblClickedField = field;
desktopCtrl.LoadDocumentFromString(exportedXml, "xml");
var targetBox = desktopCtrl.Engine.CurrentLayout.Pages[0].HitBoxes.First(b => b.ElementId == "FIELD_CHIEF_COMPLAINT");
desktopCtrl.HandleCanvasDoubleClick(0, targetBox.X + 5, targetBox.Y + 5);
Assert(dblClickedField?.ID == "FIELD_CHIEF_COMPLAINT",
    $"22. C/S 桌面宿主控制器双击坐标 ({targetBox.X + 5}, {targetBox.Y + 5}) 精准命中输入域【{dblClickedField?.Name}】");

// 测试 23: 验证从真实 sun-web-emr 捕获的客户端模板（内置固化副本，不依赖易变的临时文件）
const string realOutpTemplate1 = """
<XTextDocument xmlns:xsd="http://www.w3.org/2001/XMLSchema" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" EditorVersionString="1.0.0.0">
  <XElements>
    <Element xsi:type="XTextHeader"><XElements><Element xsi:type="XParagraphFlag" StyleIndex="1"><AutoCreate>true</AutoCreate></Element></XElements></Element>
    <Element xsi:type="XTextBody">
      <XElements>
        <Element xsi:type="XString"><Text>患者姓名：</Text></Element>
        <Element xsi:type="XInputField">
          <Attributes><Attribute><Name>1812309144062238720</Name><Value>1824974350651101184</Value></Attribute></Attributes>
          <ID>patName</ID><ValueBinding><DataSource>2</DataSource><BindingPath>就诊时姓名</BindingPath></ValueBinding>
          <ContentReadonly>False</ContentReadonly><Name>姓名内容</Name><BackgroundText>姓名</BackgroundText>
        </Element>
        <Element xsi:type="XParagraphFlag" />
        <Element xsi:type="XString"><Text>性别：</Text></Element>
        <Element xsi:type="XInputField">
          <Attributes>
            <Attribute><Name>1812309144062238720</Name><Value>1828646068141821952</Value></Attribute>
            <Attribute><Name>1827960575406481408</Name><Value>GB/T 2261.1-2003</Value></Attribute>
          </Attributes>
          <ID>patSex</ID><ValueBinding><DataSource>2</DataSource><BindingPath>性别代码描述</BindingPath></ValueBinding>
          <ContentReadonly>False</ContentReadonly><Name>性别内容</Name><BackgroundText>性别</BackgroundText>
        </Element>
        <Element xsi:type="XParagraphFlag" />
        <Element xsi:type="XInputField">
          <Attributes>
            <Attribute><Name>1812309144062238720</Name><Value>1837613059137708032</Value></Attribute>
            <Attribute><Name>1827960575406481408</Name></Attribute>
          </Attributes>
          <ID>过敏史</ID><ToolTip>双击修改</ToolTip><LabelText>过敏史：</LabelText><Name>过敏史</Name><BackgroundText>过敏史</BackgroundText>
          <ContentReadonly>False</ContentReadonly><EditorActiveMode>MouseDblClick</EditorActiveMode>
        </Element>
        <Element xsi:type="XParagraphFlag" />
        <Element xsi:type="XString"><Text>诊断：</Text></Element>
        <Element xsi:type="XInputField" StyleIndex="2">
          <Attributes>
            <Attribute><Name>1812309144062238720</Name><Value>1829428939261845504</Value></Attribute>
            <Attribute><Name>1827960575406481408</Name></Attribute>
          </Attributes>
          <ID>HDSD00.02.405</ID><ToolTip>双击修改诊断</ToolTip>
          <ValueBinding><DataSource>4</DataSource><BindingPath>门诊西医诊断</BindingPath></ValueBinding>
          <ContentReadonly>True</ContentReadonly><Name>门急诊西医诊断</Name><BackgroundText>西医诊断</BackgroundText>
          <EditorActiveMode>MouseDblClick</EditorActiveMode>
        </Element>
        <Element xsi:type="XParagraphFlag" />
        <Element xsi:type="XString"><Text>门诊医师签名：</Text></Element>
        <Element xsi:type="XInputField">
          <Attributes>
            <Attribute><Name>1812309144062238720</Name><Value>1833946416050184192</Value></Attribute>
            <Attribute><Name>1833944771987873792</Name><Value>1</Value></Attribute>
          </Attributes>
          <ID>HDSD00.02.693</ID><ToolTip>双击签名</ToolTip><Name>门诊医师签名</Name><BackgroundText>门诊医师签名</BackgroundText>
          <ContentReadonly>False</ContentReadonly><EditorActiveMode>MouseDblClick</EditorActiveMode>
        </Element>
      </XElements>
    </Element>
  </XElements>
  <ContentStyles>
    <Default xsi:type="DocumentContentStyle"><FontName>宋体</FontName><FontSize>12</FontSize></Default>
    <Styles>
      <Style Index="2"><BackgroundColor>#0DFF00</BackgroundColor><FontName>宋体</FontName><FontSize>12</FontSize></Style>
    </Styles>
  </ContentStyles>
</XTextDocument>
""";

{
    var realInst = new EmrEditorInstance("myWriterControl");
    realInst.LoadDocumentFromString(realOutpTemplate1, "xml");

    var diagField = realInst.FindInputFieldById("HDSD00.02.405");
    diagField!.CustomAttributes.TryGetValue("1812309144062238720", out var compId);
    diagField.CustomAttributes.TryGetValue("1827960575406481408", out var emptyCodingSys);

    Assert(compId == "1829428939261845504" && string.IsNullOrEmpty(emptyCodingSys),
        $"23. 真实客户端模板【西医诊断 (HDSD00.02.405)】组件属性 1812309144062238720={compId} 解析无误，且空属性不被污染");

    realInst.SetDocumentParameterValue("2", new Dictionary<string, string>
    {
        ["就诊时姓名"] = "zcc测试",
        ["性别代码描述"] = "男"
    });
    realInst.SetDocumentParameterValue("4", new Dictionary<string, string>
    {
        ["门诊西医诊断"] = "焦虑抑郁状态"
    });
    int filled = realInst.WriteDataFromDataSourceToDocument();
    Assert(filled == 3 && realInst.FindInputFieldById("patName")?.Text == "zcc测试" && diagField.Text == "焦虑抑郁状态",
        $"24. 真实客户端模板数据源 (DataSource 2 & 4) 自动回填【zcc测试 / 男 / 焦虑抑郁状态】成功 (回填数={filled})");

    var diagHitBox = realInst.CurrentLayout.Pages[0].HitBoxes.FirstOrDefault(b => b.ElementId == "HDSD00.02.405");
    var hitResult = PageLayoutEngine.HitTest(realInst.CurrentLayout, 0, diagHitBox!.X + 4, diagHitBox.Y + 4);
    Assert(hitResult?.ElementId == "HDSD00.02.405",
        $"25. 真实客户端模板双击【西医诊断】坐标 ({diagHitBox.X + 4}, {diagHitBox.Y + 4}) 100% 命中 HDSD00.02.405");

    // 测试 26: 严防双光标回归！在带有 LabelText("过敏史：") 的输入域输入文本后，整个页面 DrawCaret 必须严格等于 1 个且位于输入框内部
    realInst.SetElementInnerValueStringById("过敏史", "发safdsaa", "发safdsaa");
    realInst.SetCaretAndSelection("过敏史", 1);
    var carets = realInst.CurrentLayout.Pages[0].Commands.Where(c => c.Kind == RenderCommandKind.DrawCaret).ToList();
    Assert(carets.Count == 1 && carets[0].X > 120,
        $"26. 【过敏史】(含 LabelText) 光标定位在偏移 1 处严格仅绘制 1 个光标 (CaretCount={carets.Count}, X={carets.FirstOrDefault()?.X})");

    // 测试 27: ContentReadonly=True 保护验证（西医诊断禁止键盘直接修改或退格，但仍允许程序接口与双击弹窗命中）
    realInst.SetCaretAndSelection("HDSD00.02.405", 2);
    var typedReadonly = realInst.InsertTextAtCaret("非法输入");
    var bsReadonly = realInst.HandleEditorKey("Backspace");
    Assert(!typedReadonly && !bsReadonly && realInst.FindInputFieldById("HDSD00.02.405")?.Text == "焦虑抑郁状态",
        "27. ContentReadonly=True 准确拦截【西医诊断】键盘输入与退格，且不影响程序回填和双击命中");

    // 测试 28: 真实模板无损 XML 回写兼容（保留 <Attributes>、XInputField、LabelText、BackgroundColor=#0DFF00、BodyText）
    var roundTripXml = realInst.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.Xml, CommitUserTrace = true });
    var roundTripPlain = realInst.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.Text, IncludeLabelUnitText = true });
    Assert(roundTripXml.Contains("<Attributes>") &&
           roundTripXml.Contains("xsi:type=\"XInputField\"") &&
           roundTripXml.Contains("<LabelText>过敏史：</LabelText>") &&
           roundTripXml.Contains("<BackgroundColor>#0DFF00</BackgroundColor>") &&
           roundTripPlain.Contains("过敏史：发safdsaa"),
        "28. 真实模板 XML 保存 100% 保留 <Attributes> / XInputField / LabelText / #0DFF00 背景色与含标签纯文本");

    // 测试 29: 自由正文 XString 原位编辑、Enter 拆分段落与 Tab 跳域
    var firstFreeStr = realInst.Document.Body!.Elements.OfType<XString>().First();
    realInst.SetCaretAndSelection(firstFreeStr.ID, firstFreeStr.Text.Length);
    realInst.InsertTextAtCaret("(急诊)");
    Assert(firstFreeStr.Text.EndsWith("(急诊)"), $"29. 自由正文 XString 原位输入成功 ('{firstFreeStr.Text}')");

    realInst.SetCaretAndSelection("patName", 0);
    realInst.HandleEditorKey("Tab");
    Assert(realInst.FocusedElementId == "patSex", $"30. Tab 键顺畅跳转至下一个输入域 ({realInst.FocusedElementId})");

    // 测试 31: 鼠标拖拽选区计算与 SelectedText 更新（供【存片语】按钮启用）
    var allergyBox = realInst.CurrentLayout.Pages[0].HitBoxes.Last(b => b.ElementId == "过敏史" && !string.IsNullOrEmpty(b.TextSlice));
    realInst.SelectRangeByPoints(0, allergyBox.X + 1, allergyBox.Y + 4, allergyBox.X + allergyBox.Width - 1, allergyBox.Y + 4);
    Assert(!string.IsNullOrEmpty(realInst.SelectedText) && realInst.SelectedText.Contains("safdsaa"),
        $"31. 鼠标拖拽选区精准提取 SelectedText = '{realInst.SelectedText}'");

    // 测试 32: 工具栏对齐/下划线/插入表格命令生效
    realInst.ExecuteCommand("Underline", false, null);
    realInst.ExecuteCommand("AlignCenter", false, null);
    realInst.ExecuteCommand("InsertTable", false, "2x3");
    Assert(realInst.Document.DescendantsAndSelf().OfType<XTextTable>().Any(),
        "32. 工具栏下划线、居中对齐与动态插入 2×3 表格命令全部生效");

    // 测试 33: 编码型下拉域 InnerValue 不被显示文本覆盖（修复严重 Bug）
    realInst.SetElementInnerValueStringById("patSex", "2", "女");
    var sexField = realInst.FindInputFieldById("patSex");
    Assert(sexField?.InnerValue == "2" && sexField?.Text == "女",
        $"33. 编码型输入域保存 InnerValue='{sexField?.InnerValue}' 与 Text='{sexField?.Text}' 互不覆盖");

    // 测试 34: CleanViewMode（隐藏留痕）状态下后台持续记录字符级 Diff，切回 ComplexViewMode 展示四级医师红双线
    var revInst = new EmrEditorInstance("rev-test");
    revInst.LoadDocumentFromString(sampleAdmissionXml, "xml");
    revInst.UserLoginByUserLoginInfo("DOC_CHIEF", "张主任", (int)PhysicianPermissionLevel.ChiefPhysician, enableRevisionTrack: true);
    revInst.ExecuteCommand("CleanViewMode", false, "true");
    revInst.SetElementInnerValueStringById("FIELD_CHIEF_COMPLAINT", "反复咳嗽、咳痰5天，加重伴发热1天。", "反复咳嗽、咳痰5天，加重伴发热1天。");
    revInst.ExecuteCommand("ComplexViewMode", false, null);
    var revField = revInst.FindInputFieldById("FIELD_CHIEF_COMPLAINT")!;
    var delRun = revField.Elements.OfType<XString>().FirstOrDefault(s => s.IsDeletedTrack);
    var insRun = revField.Elements.OfType<XString>().FirstOrDefault(s => !s.IsDeletedTrack && s.Revisions.Count > 0);
    var chiefStrike = revInst.CurrentLayout.Pages[0].Commands.FirstOrDefault(c => c.Kind == RenderCommandKind.DrawRevisionStrike);
    Assert(delRun?.Text == "3" && insRun?.Text == "5" && chiefStrike?.Color == "#DC2626" && chiefStrike?.ExtraPayload == "double",
        $"34. CleanViewMode 后台持续留痕 + 字符级 Diff (仅删'{delRun?.Text}'增'{insRun?.Text}') + 主任医师红色双划线成功");

    // 测试 35: 留痕元数据 XML 持久化（保存再重新加载不丢修改人/级别/时间与悬停 RevisionInfo）
    var revXml = revInst.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.Xml, CommitUserTrace = false });
    var revReload = new EmrEditorInstance("rev-reload");
    revReload.LoadDocumentFromString(revXml, "xml");
    revReload.ExecuteCommand("ComplexViewMode", false, null);
    var revHitBox = revReload.CurrentLayout.Pages[0].HitBoxes.FirstOrDefault(b => !string.IsNullOrEmpty(b.RevisionInfo));
    Assert(revXml.Contains("<Revisions>") && revXml.Contains("张主任") && revHitBox?.RevisionInfo?.Contains("张主任") == true,
        $"35. 四级医师留痕 XML 持久化与悬停气泡 RevisionInfo='{revHitBox?.RevisionInfo}' 验证成功");

    // 测试 36: 表格单元格内完整流式富文本（自动折行、多输入域独立命中与单元格内单光标绘制）
    var tblInst = new EmrEditorInstance("tbl-test");
    tblInst.LoadDocumentFromString(sampleAdmissionXml, "xml");
    tblInst.SetCaretAndSelection("FIELD_TEMP", 2);
    var tblCarets = tblInst.CurrentLayout.Pages[0].Commands.Where(c => c.Kind == RenderCommandKind.DrawCaret && c.ElementId == "FIELD_TEMP").ToList();
    var tblBrackets = tblInst.CurrentLayout.Pages[0].Commands.Where(c => c.Kind == RenderCommandKind.DrawInputFieldBracket && c.ElementId == "FIELD_TEMP").ToList();
    Assert(tblCarets.Count == 1 && tblBrackets.Count == 2,
        $"36. 表格单元格内输入域独立绘制括号与唯一蓝色光标成功 (Carets={tblCarets.Count}, Brackets={tblBrackets.Count})");

    // 测试 37: 图像/手写电子签章 (XTextImageElement) 排版渲染 + C/S SVG 导出
    var imgCtrl = new ChartQuillDesktopControl("img-cs");
    imgCtrl.Engine.InsertImage("IMG_SIGN_01", "主任医师电子签名", "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==", null, 120, 40);
    var imgCmd = imgCtrl.Engine.CurrentLayout.Pages[0].Commands.FirstOrDefault(c => c.Kind == RenderCommandKind.DrawImage);
    var svgOut = imgCtrl.RenderPageToSvg(0);
    Assert(imgCmd is not null && svgOut.Contains("<image ") && svgOut.Contains("data:image/png;base64,"),
        "37. XTextImageElement 电子签章/医学图像渲染指令与 C/S 矢量 SVG 导出成功");

    // 测试 38: 条形码图元 + 手动分页符 (XTextPageBreakElement) 强制分页
    imgCtrl.Engine.InsertBarcode("BC_01", "PAT20261128001", "Code128");
    imgCtrl.Engine.InsertPageBreak();
    imgCtrl.Engine.InsertTextAtCaret("第二页正文内容");
    Assert(imgCtrl.Engine.CurrentLayout.PageCount == 2 &&
           imgCtrl.Engine.CurrentLayout.Pages[0].Commands.Any(c => c.Kind == RenderCommandKind.DrawBarcode),
        $"38. 条形码渲染与手动分页符强制分 2 页成功 (PageCount={imgCtrl.Engine.CurrentLayout.PageCount})");

    // 测试 39: 选区局部富文本样式拆分（仅选中的子串变粗/上标，不影响整段）
    var styleInst = new EmrEditorInstance("style-test");
    styleInst.LoadDocumentFromString("<XTextDocument><XElements><Element xsi:type=\"XTextBody\"><XElements><Element xsi:type=\"XString\"><ID>S1</ID><Text>发热咳嗽伴胸痛</Text></Element></XElements></Element></XElements></XTextDocument>", "xml");
    styleInst.SetCaretAndSelection("S1", 2, 2); // 选中 "咳嗽"
    styleInst.ExecuteCommand("Bold", false, null);
    styleInst.ExecuteCommand("Superscript", false, null);
    var runs = styleInst.Document.Body!.Elements.OfType<XString>().ToList();
    Assert(runs.Count == 3 && runs[0].Text == "发热" && runs[1].Text == "咳嗽" && runs[2].Text == "伴胸痛" &&
           styleInst.Document.GetStyle(runs[1].StyleIndex).Bold && styleInst.Document.GetStyle(runs[1].StyleIndex).Superscript &&
           !styleInst.Document.GetStyle(runs[0].StyleIndex).Bold,
        "39. 局部选区样式精准拆分 XString（仅'咳嗽'加粗+上标，前后文字保持原样式）");

    // 测试 40: 查找与全部替换 (FindText / ReplaceAllText)
    var findRes = styleInst.FindText("胸痛");
    int repCount = styleInst.ReplaceAllText("胸痛", "气促");
    Assert(findRes.TotalMatches == 1 && repCount == 1 && styleInst.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.Text }).Contains("伴气促"),
        $"40. 查找(Matches={findRes.TotalMatches})与全部替换(Replaced={repCount})功能正常");

    // 测试 41: 原版 XML 的 A5 横向纸张按 827 × 583 个百分之一英寸换算。
    styleInst.SetPageSettings("A5", landscape: true, leftMargin: 40, rightMargin: 40, topMargin: 48, bottomMargin: 48);
    Assert(styleInst.CurrentLayout.Pages[0].Width == 794 && styleInst.CurrentLayout.Pages[0].Height == 560,
        $"41. 页面设置切换 A5 横向成功 ({styleInst.CurrentLayout.Pages[0].Width}×{styleInst.CurrentLayout.Pages[0].Height})");

    // 测试 42: 必填项缺失自动在画布生成红色质控波浪线 (DrawValidationError)
    var valInst = new EmrEditorInstance("val-test");
    valInst.LoadDocumentFromString(sampleAdmissionXml, "xml");
    Assert(valInst.CurrentLayout.Pages[0].Commands.Any(c => c.Kind == RenderCommandKind.DrawValidationError && c.ElementId == "FIELD_PATIENT_NAME"),
        "42. 必填项为空自动生成红色质控波浪线 (DrawValidationError)");

    // 测试 43: 真实模板 ToolTip 透传至 HitTestBox（零网络本地悬停提示）
    var diagTipBox = realInst.CurrentLayout.Pages[0].HitBoxes.FirstOrDefault(b => b.ElementId == "HDSD00.02.405" && !string.IsNullOrEmpty(b.ToolTip));
    Assert(diagTipBox?.ToolTip == "双击修改诊断",
        $"43. 真实模板 ToolTip='{diagTipBox?.ToolTip}' 精准透传至 HitTestBox");

    // 测试 44: Undo / Redo 恢复光标与焦点位置
    valInst.SetCaretAndSelection("FIELD_TEMP", 1);
    valInst.InsertTextAtCaret("9");
    valInst.Undo();
    Assert(valInst.FocusedElementId == "FIELD_TEMP" && valInst.CaretCharOffset == 1,
        $"44. Undo 撤销后精准恢复原焦点与光标位置 ({valInst.FocusedElementId}@{valInst.CaretCharOffset})");

    // 测试 45: 模板设计器新增数据元与修改属性 (InsertInputField / UpdateInputFieldProperties)
    valInst.InsertInputField("DESIGN_01", "手术名称", "请输入手术名称", "拟行手术：", "SURG_DS", "operName", required: true);
    valInst.UpdateInputFieldProperties("DESIGN_01", toolTip: "双击选择手术编码");
    var designed = valInst.FindInputFieldById("DESIGN_01");
    Assert(designed is not null && designed.LabelText == "拟行手术：" && designed.ToolTip == "双击选择手术编码" && designed.ValidateStyle?.Required == true,
        "45. 模板设计器动态插入与修改结构化数据元属性成功");

    // 测试 46: 丰富页眉页脚排版（页脚动态页码 XTextPageInfoElement 替换 [%PageIndex%]/[%NumOfPages%]）
    var hfInst = new EmrEditorInstance("hf-test");
    hfInst.LoadDocumentFromString("<XTextDocument><XElements><Element xsi:type=\"XTextHeader\"><XElements><Element xsi:type=\"XString\"><Text>示范医院页眉</Text></Element></XElements></Element><Element xsi:type=\"XTextBody\"><XElements><Element xsi:type=\"XString\"><Text>第一页</Text></Element><Element xsi:type=\"XTextPageBreakElement\" /><Element xsi:type=\"XString\"><Text>第二页</Text></Element></XElements></Element><Element xsi:type=\"XTextFooter\"><XElements><Element xsi:type=\"XTextPageInfoElement\"><FormatString>第[%PageIndex%]页/共[%NumOfPages%]页</FormatString></Element></XElements></Element></XElements></XTextDocument>", "xml");
    var footerPage2 = hfInst.CurrentLayout.Pages[1].Commands.FirstOrDefault(c => c.Kind == RenderCommandKind.DrawText && c.Text == "第2页/共2页");
    Assert(hfInst.CurrentLayout.PageCount == 2 && footerPage2 is not null,
        "46. 自定义页眉与动态页码页脚 (第2页/共2页) 跨页渲染成功");

    var pagedXml = hfInst.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.Xml });
    var bodyText = System.Xml.Linq.XDocument.Parse(pagedXml).Root?.Element("BodyText")?.Value;
    var reloaded = new EmrEditorInstance("page-break-round-trip");
    Assert(bodyText == "第一页第二页" && pagedXml.Contains("XTextPageBreakElement") &&
           reloaded.LoadDocumentFromString(pagedXml, "xml") && reloaded.CurrentLayout.PageCount == 2 &&
           hfInst.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.Text }).Contains('\f'),
        "分页文档可导出合法 XML，摘要忽略分页符，重开后的结构仍保留两页");

    // 测试 47: 真实复合嵌套输入域模板（如 last-loaded-client.xml 中“一般情况”嵌套 体温/脉搏/呼吸/血压/身高/体重 7 个子输入域）保护验证
    var nestedPath = Environment.GetEnvironmentVariable("CHARTQUILL_NESTED_XML")
        ?? Path.Combine("src", "ChartQuill.WebPreview", "last-loaded-client.xml");
    if (File.Exists(nestedPath))
    {
        var nestedInst = new EmrEditorInstance("nested-test");
        nestedInst.LoadDocumentFromString(File.ReadAllText(nestedPath, Encoding.UTF8), "xml");
        var parentField = nestedInst.FindInputFieldById("field1");
        if (parentField is not null)
        {
            // 对父级复合域尝试直接打字不应破坏子域；对子域 field1_1(体温) 打字必须成功
            nestedInst.SetCaretAndSelection("field1", 0);
            bool blockedParent = !nestedInst.InsertTextAtCaret("破坏");
            nestedInst.SetCaretAndSelection("field1_1", 0);
            bool okChild = nestedInst.InsertTextAtCaret("36.6");
            Assert(blockedParent && okChild && nestedInst.FindInputFieldById("field1_1")?.Text == "36.6" && nestedInst.FindInputFieldById("field1_7") is not null,
                "47. 真实复合嵌套输入域（一般情况->体温/脉搏/呼吸/血压/身高/体重）独立编辑且不破坏嵌套子域");
        }
    }
}

Console.WriteLine("\n=========================================================================");
const string nativePageXml = """
    <XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
      <PageSettings>
        <LeftMargin>60</LeftMargin><RightMargin>80</RightMargin><TopMargin>50</TopMargin><BottomMargin>60</BottomMargin>
        <HeaderDistance>35</HeaderDistance><FooterDistance>60</FooterDistance>
      </PageSettings>
      <ContentStyles><Default><FontName>Times New Roman</FontName><FontSize>12</FontSize></Default></ContentStyles>
      <XElements>
        <Element xsi:type="XTextHeader"><XElements><Element xsi:type="XString" ID="header"><Text>Header</Text></Element><Element xsi:type="XParagraphFlag" /></XElements></Element>
        <Element xsi:type="XTextBody"><XElements><Element xsi:type="XString" ID="body"><Text>Body</Text></Element><Element xsi:type="XParagraphFlag" /></XElements></Element>
        <Element xsi:type="XTextFooter"><XElements><Element xsi:type="XString" ID="footer"><Text>Footer</Text></Element><Element xsi:type="XParagraphFlag" /></XElements></Element>
      </XElements>
    </XTextDocument>
    """;
var paperEditor = new EmrEditorInstance("native-page-geometry");
var nativePageLoaded = paperEditor.LoadDocumentFromString(nativePageXml, "xml");
var exportedPage = paperEditor.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.Xml });
var paperRoundTrip = paperEditor.LoadDocumentFromString(exportedPage, "xml");
var paperPage = paperEditor.CurrentLayout.Pages[0];
var paperPositions = paperPage.Commands.Where(c => c is { Kind: RenderCommandKind.DrawText, ElementId: not null })
    .ToDictionary(c => c.ElementId!);
var rawMargins = XDocument.Parse(exportedPage).Root?.Element("PageSettings");
Assert(nativePageLoaded && paperRoundTrip && paperPage.Width == 794 && paperPage.Height == 1122 &&
       paperPositions.TryGetValue("header", out var headerPosition) && Math.Abs(headerPosition.Y - 34.6) < 0.01 &&
       paperPositions.TryGetValue("body", out var bodyPosition) && Math.Abs(bodyPosition.X - 57.6) < 0.01 && Math.Abs(bodyPosition.Y - 55.72) < 0.25 &&
       paperPositions.TryGetValue("footer", out var footerPosition) && Math.Abs(footerPosition.Y - 1044.52) < 0.25 &&
       (double?)rawMargins?.Element("HeaderDistance") == 35 && (double?)rawMargins?.Element("LeftMargin") == 60,
    "原版 XML 的纸张、页边距和页眉页脚距离按百分之一英寸换算，导出重开后保持位置");

var customPaperDoc = XDocument.Parse(nativePageXml);
customPaperDoc.Root!.Element("PageSettings")!.ReplaceNodes(
    new XElement("PaperKind", "Custom"), new XElement("PaperWidth", 500), new XElement("PaperHeight", 1000), new XElement("Landscape", true));
paperEditor.LoadDocumentFromString(customPaperDoc.ToString(), "xml");
paperEditor.SetPageSettings("Custom", landscape: true, leftMargin: 0);
var customPage = paperEditor.CurrentLayout.Pages[0];
var customMatches = customPage.Width == 960 && customPage.Height == 480 && paperEditor.Document.PageSettings.LeftMargin == 0;
paperEditor.LoadDocumentFromString(sampleAdmissionXml, "xml");
paperEditor.SetPageSettings("A5", landscape: true);
Assert(customMatches && paperEditor.CurrentLayout.Pages[0] is { Width: 794, Height: 559 },
    "原版自定义纸张保留尺寸及零边距，旧版自研 A5 页面继续使用旧像素尺寸");

const string nativeFieldWidthXml = """
    <XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
      <ContentStyles><Default><FontName>Times New Roman</FontName><FontSize>12</FontSize></Default></ContentStyles>
      <XElements><Element xsi:type="XTextBody"><XElements>
        <Element xsi:type="XInputField"><ID>empty</ID><XElements><Element xsi:type="XString"><Text /></Element></XElements></Element>
        <Element xsi:type="XInputField"><ID>placeholder</ID><BackgroundText>Missing</BackgroundText><XElements><Element xsi:type="XString"><Text /></Element></XElements></Element>
        <Element xsi:type="XInputField"><ID>bracketed</ID><StartBorderText>[</StartBorderText><EndBorderText>]</EndBorderText><Text>MW</Text></Element>
        <Element xsi:type="XParagraphFlag" />
      </XElements></Element></XElements>
    </XTextDocument>
    """;
const string embeddedPicture = "iVBORw0K GgoAAAANSUhEUgAAAAEAAAABCAIAAACQd1PeAAAADElEQVR4nGP4IKoMAAMhASmx9ah+AAAAAElFTkSuQmCC";
var floatingPicture = new EmrEditorInstance("native-image");
string frontImageXml = NativeImageDocument("InFrontOfText", embeddedPicture);
floatingPicture.LoadDocumentFromString(frontImageXml, "xml");
var frontPage = floatingPicture.CurrentLayout.Pages[0];
var floatingCommand = frontPage.Commands.Single(command => command.Kind == RenderCommandKind.DrawImage);
var afterImage = frontPage.Commands.Single(command => command.Kind == RenderCommandKind.DrawText && command.ElementId == "image-after");
var besideImage = frontPage.HitBoxes.First(hit => hit.ElementId == "image-beside");
string savedPicture = floatingPicture.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.Xml });
var savedImage = XDocument.Parse(savedPicture).Descendants("Image").Single();
var imagePayload = floatingCommand.ExtraPayload;
floatingPicture.LoadDocumentFromString(savedPicture, "xml");
var reopenedPicture = floatingPicture.CurrentLayout.Pages[0].Commands.Single(command => command.Kind == RenderCommandKind.DrawImage);
Assert(Math.Abs(floatingCommand.X - 192) < 0.05 && Math.Abs(floatingCommand.Y - 162.438) < 0.2 &&
       floatingCommand.Width == 96 && floatingCommand.Height == 48 &&
       Math.Abs(besideImage.X - 96.96) < 0.05 && Math.Abs(afterImage.Y - 118.12) < 0.05 &&
       ReferenceEquals(frontPage.Commands.Last(), floatingCommand) &&
       savedImage.Element("HorizontalResolution")?.Value == "96" && savedImage.Element("ImageDataBase64String")?.Value == embeddedPicture.Replace(" ", "") &&
       imagePayload == "data:image/png;base64," + embeddedPicture.Replace(" ", "") && reopenedPicture == floatingCommand,
    "原版浮动图片按 300 DPI 坐标和文字基线定位，保留嵌入资源及 XML 格式，正文继续按原行高排版");

floatingPicture.LoadDocumentFromString(NativeImageDocument("UnderText", embeddedPicture), "xml");
var underPage = floatingPicture.CurrentLayout.Pages[0];
floatingPicture.LoadDocumentFromString(NativeImageDocument("Normal", embeddedPicture), "xml");
var inlinePage = floatingPicture.CurrentLayout.Pages[0];
Assert(underPage.Commands[1] is { Kind: RenderCommandKind.DrawImage, X: 192 } &&
       Math.Abs(inlinePage.Commands.Single(command => command.Kind == RenderCommandKind.DrawText && command.ElementId == "image-after").Y - 147.88) < 0.05,
    "原版底层图片先于正文绘制，行内图片以转换后的高度撑开正文");

static string NativeImageDocument(string order, string image) => $"""
    <XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
      <ContentStyles><Default><FontName>Times New Roman</FontName><FontSize>12</FontSize></Default></ContentStyles>
      <XElements><Element xsi:type="XTextBody"><XElements>
        <Element xsi:type="XImage"><ID>graphic</ID><Width>300</Width><Height>150</Height>
          <OffsetX>300</OffsetX><OffsetY>150</OffsetY><ZOrderStyle>{order}</ZOrderStyle>
          <Image><HorizontalResolution>96</HorizontalResolution><VerticalResolution>96</VerticalResolution>
            <ImageDataBase64String>{image}</ImageDataBase64String></Image>
        </Element>
        <Element xsi:type="XInputField"><ID>image-beside</ID><Text>Anchor</Text></Element><Element xsi:type="XParagraphFlag"/>
        <Element xsi:type="XInputField"><ID>image-after</ID><Text>Anchor</Text></Element><Element xsi:type="XParagraphFlag"/>
      </XElements></Element></XElements>
    </XTextDocument>
    """;

var nativeFieldEditor = new EmrEditorInstance("native-field-width");
var nativeFieldsLoaded = nativeFieldEditor.LoadDocumentFromString(nativeFieldWidthXml, "xml");
var nativeFieldPage = nativeFieldEditor.CurrentLayout.Pages[0];
var emptyFieldHit = nativeFieldPage.HitBoxes.SingleOrDefault(box => box.ElementId == "empty");
var placeholderDraw = nativeFieldPage.Commands.SingleOrDefault(command => command is { Kind: RenderCommandKind.DrawText, ElementId: "placeholder" });
var nativeBrackets = nativeFieldPage.Commands.Where(command => command.Kind == RenderCommandKind.DrawInputFieldBracket).ToArray();
var nativeFieldRoundTrip = nativeFieldEditor.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.Xml });
var nativeFieldsReopened = nativeFieldEditor.LoadDocumentFromString(nativeFieldRoundTrip, "xml");
nativeFieldEditor.SetCaretAndSelection("placeholder", 0);
var placeholderEdited = nativeFieldEditor.InsertTextAtCaret("Value");
Assert(nativeFieldsLoaded && nativeFieldsReopened && emptyFieldHit is { Width: 8, CharLength: 0, TextSlice: null } &&
       placeholderDraw is { Text: "Missing" } && Math.Abs(placeholderDraw.X - emptyFieldHit.X - 9) < 0.01 &&
       nativeBrackets.Length == 2 && nativeBrackets.All(command => command.ElementId == "bracketed") &&
       nativeFieldEditor.FindInputFieldById("empty") is { StartBorderText: null, EndBorderText: null } &&
       nativeFieldEditor.FindInputFieldById("bracketed") is { StartBorderText: "[", EndBorderText: "]" } &&
       placeholderEdited && nativeFieldEditor.FindInputFieldById("placeholder")?.Text == "Value",
    "原版输入域无缺省括号，空字段保持命中，背景文字可显示与替换，显式界符可往返");

const string measuredFontXml = """
    <XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
      <ContentStyles><Default><FontName>Times New Roman</FontName><FontSize>12</FontSize></Default></ContentStyles>
      <XElements><Element xsi:type="XTextBody"><XElements>
        <Element xsi:type="XString" ID="letters"><Text>abcdefghij</Text></Element>
        <Element xsi:type="XString" ID="marker"><Text>Wia</Text></Element>
        <Element xsi:type="XParagraphFlag"/>
      </XElements></Element></XElements>
    </XTextDocument>
    """;
var measuredEditor = new EmrEditorInstance("font-metrics");
measuredEditor.LoadDocumentFromString(measuredFontXml, "xml");
var textPage = measuredEditor.CurrentLayout.Pages[0];
var letters = textPage.HitBoxes.Single(hit => hit.ElementId == "letters");
var marker = textPage.HitBoxes.Single(hit => hit.ElementId == "marker");
var firstGap = PageLayoutEngine.HitTestCharacter(measuredEditor.CurrentLayout, 0, marker.X + 16.9, marker.Y + 2);
measuredEditor.SetCaretAndSelection("marker", 2);
bool caretMatches = Math.Abs(measuredEditor.CurrentLayout.Caret!.X - marker.X - 19.552) < 0.05;
var legacyMeasuredFont = XDocument.Parse(measuredFontXml);
legacyMeasuredFont.Root!.SetAttributeValue("EditorVersionString", XTextDocument.DefaultEditorVersion);
measuredEditor.LoadDocumentFromString(legacyMeasuredFont.ToString(), "xml");
double legacyLettersWidth = measuredEditor.CurrentLayout.Pages[0].HitBoxes.Single(hit => hit.ElementId == "letters").Width;
Assert(Math.Abs(marker.X - letters.X - 67.5234368) < 0.05 && firstGap.ExactCharIndex == 1 &&
       caretMatches && Math.Abs(legacyLettersWidth - 78.56) < 0.05,
    "原版 Times New Roman 字符推进量用于排版、命中和光标，旧文档继续使用旧测量");

measuredEditor.LoadDocumentFromString(measuredFontXml.Replace("abcdefghij", "↑↓×’"), "xml");
var symbolHits = measuredEditor.CurrentLayout.Pages[0].HitBoxes;
double symbolWidth = symbolHits.Single(hit => hit.ElementId == "marker").X -
                     symbolHits.Single(hit => hit.ElementId == "letters").X;
Assert(Math.Abs(symbolWidth - 36.576) < 0.02,
    "原版 Times New Roman 的检验箭头、乘号和弯引号使用实测字宽");

string simSunXml = measuredFontXml.Replace("Times New Roman", "宋体").Replace("abcdefghij", "abc123! 天。");
measuredEditor.LoadDocumentFromString(simSunXml, "xml");
double simSunRegularWidth = measuredEditor.CurrentLayout.Pages[0].HitBoxes.Single(hit => hit.ElementId == "letters").Width;
measuredEditor.LoadDocumentFromString(simSunXml.Replace("<FontName>宋体</FontName>", "<FontName>SimSun</FontName><Bold>true</Bold>"), "xml");
double simSunBoldWidth = measuredEditor.CurrentLayout.Pages[0].HitBoxes.Single(hit => hit.ElementId == "letters").Width;
Assert(Math.Abs(simSunRegularWidth - 96) < 0.01 && Math.Abs(simSunBoldWidth - 98.8) < 0.01,
    "原版宋体和 SimSun 混排使用实测半角、空格、粗体与全角字宽");

measuredEditor.LoadDocumentFromString($$"""
    <XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
      <ContentStyles><Default><FontName>宋体</FontName><FontSize>12</FontSize></Default>
        <Styles><Style Index="0"><FontName>Arial</FontName><FontSize>12</FontSize></Style></Styles>
      </ContentStyles>
      <XElements><Element xsi:type="XTextBody"><XElements>
        <Element xsi:type="XString" ID="arial-indent" StyleIndex="0"><Text>{{new string(' ', 59)}}</Text></Element>
        <Element xsi:type="XString" ID="simsun-indent"><Text>{{new string(' ', 42)}}</Text></Element>
        <Element xsi:type="XParagraphFlag"/>
        <Element xsi:type="XString" ID="next-line"><Text>Next line</Text></Element>
      </XElements></Element></XElements>
    </XTextDocument>
    """, "xml");
var mixedFontHits = measuredEditor.CurrentLayout.Pages[0].HitBoxes;
var arialIndent = mixedFontHits.Single(hit => hit.ElementId == "arial-indent");
var simSunIndent = mixedFontHits.Single(hit => hit.ElementId == "simsun-indent");
var nextLine = mixedFontHits.Single(hit => hit.ElementId == "next-line");
Assert(Math.Abs(arialIndent.Width - 262.432) < 0.01 &&
       Math.Abs(simSunIndent.Y - arialIndent.Y - 0.1484375) < 0.001 &&
       Math.Abs(nextLine.Y - arialIndent.Y - 21.12) < 0.01,
    "同一行的 Arial 和宋体空格按各自实测字宽换行，字形底边对齐并保持行距");

var boldFontXml = XDocument.Parse(measuredFontXml);
boldFontXml.Root!.Element("ContentStyles")!.Element("Default")!.Add(new XElement("Bold", true));
measuredEditor.LoadDocumentFromString(boldFontXml.ToString(), "xml");
double boldLettersWidth = measuredEditor.CurrentLayout.Pages[0].HitBoxes.Single(hit => hit.ElementId == "letters").Width;
measuredEditor.LoadDocumentFromString(measuredFontXml, "xml");
double regularLettersWidth = measuredEditor.CurrentLayout.Pages[0].HitBoxes.Single(hit => hit.ElementId == "letters").Width;
Assert(Math.Abs(boldLettersWidth - 72) < 0.05 && Math.Abs(regularLettersWidth - letters.Width) < 0.01,
    "先打开粗体文档再打开常规字重文档时，渲染按各自声明的字体样式测量");

Assert(Math.Abs(NativeLineAdvance("Times New Roman", 8) - 15.04) < 0.01 &&
       Math.Abs(NativeLineAdvance("Times New Roman", 12) - 21.12) < 0.01 &&
       Math.Abs(NativeLineAdvance("Times New Roman", 24, "SpaceDouble") - 55.68) < 0.01 &&
       Math.Abs(NativeLineAdvance("Arial", 14) - 24.32) < 0.01 &&
       Math.Abs(NativeLineAdvance("宋体", 24, "SpaceMultiple") - 47.36) < 0.01,
    "原版普通正文按字高计算单倍行距，双倍和多倍行距使用对应字号");

Assert(Math.Abs(NativeLineAdvance("Times New Roman", 8, "SpaceExactly") - 14.72) < 0.01 &&
       Math.Abs(NativeLineAdvance("Arial", 12, "SpaceExactly") - 20.8) < 0.01 &&
       Math.Abs(NativeLineAdvance("宋体", 24, "SpaceExactly") - 39.04) < 0.01,
    "原版 SpaceExactly 按对应字号比单倍行距少一个文档单位");

var fitEightPoint = LayoutNearBottom(8, 241);
var overflowEightPoint = LayoutNearBottom(8, 238);
var fitTwelvePoint = LayoutNearBottom(12, 244);
Assert(fitEightPoint.PageCount == 1 && fitEightPoint.Pages[0].HitBoxes.Any(hit => hit.ElementId == "fit-tail") &&
       overflowEightPoint.PageCount == 2 && overflowEightPoint.Pages[1].HitBoxes.Any(hit => hit.ElementId == "fit-tail") &&
       fitTwelvePoint.PageCount == 1 && fitTwelvePoint.Pages[0].HitBoxes.Any(hit => hit.ElementId == "fit-tail"),
    "按实际行高处理页底正文，能容纳时留在本页，需要换页时不产生尾部空白页");

static DocumentLayoutResult LayoutNearBottom(int fontSize, int paperHeight)
{
    var editor = new EmrEditorInstance("native-page-fit");
    editor.LoadDocumentFromString($"""
        <XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
          <ContentStyles><Default><FontName>Times New Roman</FontName><FontSize>{fontSize}</FontSize></Default></ContentStyles>
          <PageSettings><PaperKind>Custom</PaperKind><PaperWidth>600</PaperWidth><PaperHeight>{paperHeight}</PaperHeight>
            <TopMargin>100</TopMargin><BottomMargin>100</BottomMargin><LeftMargin>50</LeftMargin><RightMargin>50</RightMargin>
          </PageSettings>
          <XElements><Element xsi:type="XTextBody"><XElements>
            <Element xsi:type="XInputField"><ID>fit-head</ID><Text>MARK</Text></Element><Element xsi:type="XParagraphFlag"/>
            <Element xsi:type="XInputField"><ID>fit-tail</ID><Text>MARK</Text></Element><Element xsi:type="XParagraphFlag"/>
          </XElements></Element></XElements>
        </XTextDocument>
        """, "xml");
    return editor.CurrentLayout;
}

static double NativeLineAdvance(string font, double fontSize, string? spacing = null)
{
    string lineSpacing = spacing is null ? "" : $"<LineSpacingStyle>{spacing}</LineSpacingStyle><LineSpacing>1.5</LineSpacing>";
    var editor = new EmrEditorInstance("native-line-advance");
    editor.LoadDocumentFromString($"""
        <XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"><ContentStyles>
        <Default><FontName>{font}</FontName><FontSize>{fontSize}</FontSize>{lineSpacing}</Default></ContentStyles>
        <XElements><Element xsi:type="XTextBody"><XElements>
          <Element xsi:type="XString"><Text>MMyg</Text></Element><Element xsi:type="XParagraphFlag"/>
          <Element xsi:type="XString"><Text>MMyg</Text></Element><Element xsi:type="XParagraphFlag"/>
        </XElements></Element></XElements></XTextDocument>
        """, "xml");
    var text = editor.CurrentLayout.Pages[0].Commands.Where(command => command.Kind == RenderCommandKind.DrawText).ToArray();
    return text[1].Y - text[0].Y;
}

string wordWrapPrefix = new('天', 35);
var wrapStyledWord = WordWrapLayout($"""
    <Element xsi:type="XString" ID="first-slice"><Text>{wordWrapPrefix} abc</Text></Element>
    <Element xsi:type="XString" ID="bold-slice" StyleIndex="0"><Text>defg</Text></Element>
    """);
var regularSlices = wrapStyledWord.HitBoxes.Where(hit => hit.ElementId == "first-slice").ToArray();
var boldSlice = wrapStyledWord.HitBoxes.Single(hit => hit.ElementId == "bold-slice");
Assert(regularSlices is [{ CharLength: 36 }, { CharOffset: 36, TextSlice: "abc" }] &&
       regularSlices[1].Y > regularSlices[0].Y && boldSlice is { TextSlice: "defg", CharOffset: 0 } &&
       boldSlice.Y == regularSlices[1].Y && Math.Abs(boldSlice.X - regularSlices[1].X - regularSlices[1].Width) < 0.01,
    "跨样式的英文单词整体换到下一行，保留样式边界和字符偏移");

var wrapFieldWord = WordWrapLayout($"""
    <Element xsi:type="XString"><Text>{wordWrapPrefix} </Text></Element>
    <Element xsi:type="XInputField"><ID>field-word</ID><XElements><Element xsi:type="XString"><Text>123.456</Text></Element></XElements></Element>
    """);
var fieldWord = wrapFieldWord.Commands.Single(command => command.Kind == RenderCommandKind.DrawText && command.ElementId == "field-word");
var wrapSeparator = WordWrapLayout($"""<Element xsi:type="XString" ID="separator"><Text>{wordWrapPrefix}abc-def</Text></Element>""");
var separated = wrapSeparator.HitBoxes.Where(hit => hit.ElementId == "separator").ToArray();
Assert(fieldWord.Text == "123.456" && fieldWord.Y > wrapFieldWord.Commands.First(command => command.Kind == RenderCommandKind.DrawText).Y &&
       separated is [{ CharLength: 39 }, { CharOffset: 39, TextSlice: "def" }],
    "字段中的小数整体换行，正文可在连字符后换行");

string overlongWord = string.Concat(Enumerable.Repeat("abcdefghijklmnopqrst", 7));
var wrapLongWord = WordWrapLayout($"""<Element xsi:type="XString" ID="long-word"><Text>{wordWrapPrefix} {overlongWord}</Text></Element>""");
var longWordSlices = wrapLongWord.HitBoxes.Where(hit => hit.ElementId == "long-word").ToArray();
Assert(longWordSlices is [{ CharLength: 36 }, { CharOffset: 36 }, { CharLength: > 0 }] &&
       longWordSlices[0].Y < longWordSlices[1].Y && longWordSlices[1].Y < longWordSlices[2].Y &&
       string.Concat(longWordSlices.Skip(1).Select(hit => hit.TextSlice)) == overlongWord,
    "超长英文单词先移到新行，再按字符折行，命中片段无缺字");

string[] narrowFieldTexts =
[
    "<BackgroundText>Quantity</BackgroundText>",
    "<XElements><Element xsi:type=\"XString\"><Text>Quantity</Text></Element></XElements>",
    "<BackgroundText>Quantity</BackgroundText><StartBorderText>[</StartBorderText><EndBorderText>]</EndBorderText>"
];
string narrowRows = string.Concat(narrowFieldTexts.Select((value, index) => $"""
    <Element xsi:type="XTextTableRow"><XElements><Element xsi:type="XTextTableCell">
      <ID>narrow-cell-{index}</ID><XElements><Element xsi:type="XInputField"><ID>narrow-field-{index}</ID>{value}</Element>
      <Element xsi:type="XParagraphFlag"/></XElements>
    </Element></XElements></Element>
    """));
var narrowTable = WordWrapLayout($"""
    <Element xsi:type="XTextTable">
      <Columns><Element xsi:type="XTextTableColumn"><Width>160</Width></Element></Columns>
      <XElements>{narrowRows}</XElements>
    </Element>
    """);
Assert(Enumerable.Range(0, narrowFieldTexts.Length).All(index =>
    {
        var border = narrowTable.Commands.Single(command => command.Kind == RenderCommandKind.StrokeRect &&
            command.ElementId == $"narrow-cell-{index}");
        var draws = narrowTable.Commands.Where(command => command.Kind == RenderCommandKind.DrawText &&
            command.ElementId == $"narrow-field-{index}").ToArray();
        return Math.Abs(border.Height - 42.24) < 0.25 && draws.Length == 2 &&
            Math.Abs(draws[0].Y - border.Y - 1) < 0.01 && string.Concat(draws.Select(draw => draw.Text)) == "Quantity";
    }),
    "表格首字段的提示、实填值和有界符文本均从第一行拆分长词，不增加空白行");

const string nativeSmallFieldsXml = """
    <XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
      <ContentStyles><Default><FontName>宋体</FontName><FontSize>12</FontSize></Default><Styles>
        <Style Index="0"><FontSize>8</FontSize></Style><Style Index="1"><FontSize>18</FontSize></Style>
      </Styles></ContentStyles><XElements><Element xsi:type="XTextBody"><XElements>
        <Element xsi:type="XTextTable"><Columns><Element xsi:type="XTextTableColumn"><Width>160</Width></Element></Columns><XElements>
          <Element xsi:type="XTextTableRow"><XElements><Element xsi:type="XTextTableCell" ID="small-field-cell"><XElements>
            <Element xsi:type="XInputField" StyleIndex="1" ID="small-field"><XElements><Element xsi:type="XString" StyleIndex="0"><Text>E</Text></Element></XElements></Element>
          </XElements></Element></XElements></Element>
          <Element xsi:type="XTextTableRow"><SpecifyHeight>55</SpecifyHeight><XElements><Element xsi:type="XTextTableCell" ID="small-text-cell"><XElements>
            <Element xsi:type="XString" StyleIndex="0"><Text>D</Text></Element>
          </XElements></Element></XElements></Element>
          <Element xsi:type="XTextTableRow"><XElements><Element xsi:type="XTextTableCell" ID="blank-field-cell"><XElements>
            <Element xsi:type="XInputField" StyleIndex="1"/>
          </XElements></Element></XElements></Element>
          <Element xsi:type="XTextTableRow"><XElements><Element xsi:type="XTextTableCell" ID="wrapped-field-cell"><XElements>
            <Element xsi:type="XString"><Text>Q</Text></Element>
            <Element xsi:type="XInputField" ID="wrapped-field"><LabelText>L</LabelText><UnitText>U</UnitText>
              <StartBorderText>[</StartBorderText><EndBorderText>]</EndBorderText>
              <XElements><Element xsi:type="XString"><Text>ABCDEFGHIJK</Text></Element></XElements>
            </Element>
          </XElements></Element></XElements></Element>
        </XElements></Element>
      </XElements></Element></XElements>
    </XTextDocument>
    """;
var smallFieldsEditor = new EmrEditorInstance("native-small-fields");
var smallFieldsLoaded = smallFieldsEditor.LoadDocumentFromString(nativeSmallFieldsXml, "xml");
WriterElementProperties SmallFieldElement(string id) =>
    smallFieldsEditor.GetWriterElementProperties(smallFieldsEditor.GetElementHandlesById(id).Single())!;
var smallFieldBackground = smallFieldsEditor.CurrentLayout.Pages[0].Commands.Single(command =>
    command is { Kind: RenderCommandKind.FillRect, ElementId: "small-field" });
var smallFieldCell = SmallFieldElement("small-field-cell");
Assert(smallFieldsLoaded && Math.Abs(smallFieldCell.Height - 59) < 0.001 &&
       (smallFieldBackground.Y + smallFieldBackground.Height) * 3.125 <= smallFieldCell.TopInOwnerPage + smallFieldCell.Height &&
       Math.Abs(SmallFieldElement("small-text-cell").Height - 55) < 0.001 &&
       Math.Abs(SmallFieldElement("blank-field-cell").Height - 66) < 0.001,
    "小字号内容决定自然行高，指定最小行高和空白输入域分别保留对应的高度");
var wrappedFieldCell = SmallFieldElement("wrapped-field-cell");
var wrappedField = SmallFieldElement("wrapped-field");
var wrappedFieldHits = smallFieldsEditor.CurrentLayout.Pages[0].HitBoxes
    .Where(hit => hit.ElementId == "wrapped-field" && hit.CharLength is > 0 and < 11).ToArray();
Assert(Math.Abs(wrappedFieldCell.Height - 198) < 0.001 && Math.Abs(wrappedField.LeftInOwnerPage - 325) < 0.001 &&
       wrappedFieldHits.Select(hit => hit.TextSlice).SequenceEqual(["ABC", "DEFGHI", "JK"]) &&
       Math.Abs(wrappedFieldHits[0].X * 3.125 - 375) < 0.001,
    "带标签和界符的窄输入域在当前行剩余空间开始拆分长词，保留各行的命中范围");

static LayoutPage WordWrapLayout(string body)
{
    var editor = new EmrEditorInstance("word-wrap");
    editor.LoadDocumentFromString($"""
        <XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
          <ContentStyles><Default><FontName>Times New Roman</FontName><FontSize>12</FontSize></Default>
            <Styles><Style Index="0"><FontName>Times New Roman</FontName><FontSize>12</FontSize><Bold>true</Bold></Style></Styles>
          </ContentStyles><XElements><Element xsi:type="XTextBody"><XElements>{body}<Element xsi:type="XParagraphFlag"/>
          </XElements></Element></XElements>
        </XTextDocument>
        """, "xml");
    return editor.CurrentLayout.Pages[0];
}

var wrapFieldDoc = XDocument.Parse(nativeFieldWidthXml);
XNamespace nativeFieldXsi = "http://www.w3.org/2001/XMLSchema-instance";
var wrapBody = wrapFieldDoc.Root!.Element("XElements")!.Element("Element")!.Element("XElements")!;
wrapBody.ReplaceNodes(
    new XElement("Element", new XAttribute(nativeFieldXsi + "type", "XString"), new XElement("Text", new string('天', 35))),
    new XElement("Element", new XAttribute(nativeFieldXsi + "type", "XInputField"), new XElement("ID", "wrap"), new XElement("Text", "测试字段")),
    new XElement("Element", new XAttribute(nativeFieldXsi + "type", "XParagraphFlag")));
var wrapFieldsLoaded = nativeFieldEditor.LoadDocumentFromString(wrapFieldDoc.ToString(), "xml");
var wrapFieldPage = nativeFieldEditor.CurrentLayout.Pages[0];
var fieldRuns = wrapFieldPage.Commands.Where(command => command is { Kind: RenderCommandKind.DrawText, ElementId: "wrap" }).ToArray();
var fieldHits = wrapFieldPage.HitBoxes.Where(box => box.ElementId == "wrap" && box.TextSlice?.Length == 2).ToArray();
Assert(wrapFieldsLoaded && fieldRuns is [{ Text: "测试" }, { Text: "字段" }] && fieldRuns[1].Y > fieldRuns[0].Y &&
       fieldRuns[0].X > fieldRuns[1].X && fieldHits is [{ CharOffset: 0 }, { CharOffset: 2 }],
    "行尾已有空间时原版字段接着排，折行后文字与字符命中偏移连续");

var multilineField = wrapBody.Elements("Element").Single(element => (string?)element.Attribute(nativeFieldXsi + "type") == "XInputField");
multilineField.Element("Text")!.ReplaceWith(new XElement("XElements",
    new XElement("Element", new XAttribute(nativeFieldXsi + "type", "XString"), new XElement("Text", "Before")),
    new XElement("Element", new XAttribute(nativeFieldXsi + "type", "XLineBreak")),
    new XElement("Element", new XAttribute(nativeFieldXsi + "type", "XString"), new XElement("Text", "After")),
    new XElement("Element", new XAttribute(nativeFieldXsi + "type", "XParagraphFlag")),
    new XElement("Element", new XAttribute(nativeFieldXsi + "type", "XString"), new XElement("Text", "Last"))));
wrapBody.Elements("Element").First().Remove();
var multilineLoaded = nativeFieldEditor.LoadDocumentFromString(wrapFieldDoc.ToString(), "xml");
var multilineHits = nativeFieldEditor.CurrentLayout.Pages[0].HitBoxes.Where(box => box.ElementId == "wrap").ToArray();
Assert(multilineLoaded && nativeFieldEditor.FindInputFieldById("wrap")?.Text == "Before\nAfter\nLast" &&
       multilineHits.Any(hit => hit is { TextSlice: "After", CharOffset: 7 }) &&
       multilineHits.Any(hit => hit is { TextSlice: "Last", CharOffset: 13 }),
    "原版字段导入已有软换行或段落后，第二行及后续字符命中偏移计入换行");

const string editableFieldXml = """
    <XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"><XElements>
      <Element xsi:type="XTextBody"><XElements>
        <Element xsi:type="XInputField"><ID>focus</ID><XElements><Element xsi:type="XString"><Text>BeforeKey</Text></Element></XElements></Element>
        <Element xsi:type="XParagraphFlag" />
        <Element xsi:type="XInputField"><ID>tail</ID><Text>TailField</Text></Element>
      </XElements></Element>
    </XElements></XTextDocument>
    """;
var multilineEditor = new EmrEditorInstance("editable-native-multiline");
foreach (var (key, type) in new[] { ("ShiftEnter", "XLineBreak"), ("Enter", "XParagraphFlag") })
{
    multilineEditor.LoadDocumentFromString(editableFieldXml, "xml");
    multilineEditor.SetCaretAndSelection("focus", 4);
    bool inserted = multilineEditor.HandleEditorKey(key);
    bool caretInField = multilineEditor.FocusedElementId == "focus" && multilineEditor.CaretCharOffset == 5;
    bool typed = multilineEditor.InsertTextAtCaret("AfterKey");
    var field = multilineEditor.FindInputFieldById("focus");
    bool structured = field?.Text == "Befo\nAfterKeyreKey" && field.Elements.Select(element => element.XsiType).SequenceEqual(["XString", type, "XString"]);
    bool undidTyping = multilineEditor.Undo() && multilineEditor.FindInputFieldById("focus")?.Text == "Befo\nreKey";
    bool undidBreak = multilineEditor.Undo() && multilineEditor.FindInputFieldById("focus")?.Elements is [XString { Text: "BeforeKey" }];
    bool redid = multilineEditor.Redo() && multilineEditor.Redo();
    var saved = multilineEditor.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.Xml });
    bool reopened = multilineEditor.LoadDocumentFromString(saved, "xml");
    var reopenedField = multilineEditor.FindInputFieldById("focus");
    Assert(inserted && caretInField && typed && structured && undidTyping && undidBreak && redid && reopened &&
           reopenedField?.Text == "Befo\nAfterKeyreKey" && reopenedField.Elements[1].XsiType == type &&
           multilineEditor.FindInputFieldById("tail")?.Text == "TailField" && multilineEditor.Document.Body?.Elements.Count == 3,
        $"字段内 {key} 保持 {type}，继续输入、撤销重做和 XML 重开均保留文档层级");
}

multilineEditor.LoadDocumentFromString(editableFieldXml, "xml");
multilineEditor.SetCaretAndSelection("focus", 4, 2);
bool selectedBreak = multilineEditor.HandleEditorKey("ShiftEnter") && multilineEditor.FindInputFieldById("focus")?.Text == "Befo\nKey";
bool replacedNearBreak = multilineEditor.ReplaceAllText("Key", "New") == 1 &&
                        multilineEditor.FindInputFieldById("focus")?.Elements[1] is XTextLineBreakElement;
multilineEditor.SetCaretAndSelection("focus", 4);
bool joinedDelete = multilineEditor.HandleEditorKey("Delete") && multilineEditor.FindInputFieldById("focus")?.Text == "BefoNew";
bool undidJoin = multilineEditor.Undo();
multilineEditor.SetCaretAndSelection("focus", 5);
Assert(selectedBreak && replacedNearBreak && joinedDelete && undidJoin && multilineEditor.HandleEditorKey("Backspace") &&
       multilineEditor.FindInputFieldById("focus")?.Text == "BefoNew" && multilineEditor.FindInputFieldById("tail")?.Text == "TailField",
    "字段选区换行及替换文字不破坏换行结构，Delete 与 Backspace 能在字段内合并两行");

multilineEditor.LoadDocumentFromString(editableFieldXml, "xml");
multilineEditor.UserLoginByUserLoginInfo("SYNTH_1", "合成医生", (int)PhysicianPermissionLevel.ResidentPhysician, enableRevisionTrack: true);
multilineEditor.SetCaretAndSelection("focus", 4, 2);
bool trackedBreak = multilineEditor.HandleEditorKey("ShiftEnter");
bool trackedTyping = multilineEditor.InsertTextAtCaret("Next");
var trackedXml = multilineEditor.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.Xml });
bool trackedReopened = multilineEditor.LoadDocumentFromString(trackedXml, "xml");
var trackedField = multilineEditor.FindInputFieldById("focus");
Assert(trackedBreak && trackedTyping && trackedReopened && trackedField?.Text == "Befo\nNextKey" &&
       trackedField.Elements.Any(element => element is XTextLineBreakElement && element.Revisions.Any(track => track.Type == RevisionType.Insert)) &&
       trackedField.Elements.OfType<XString>().Any(run => run.IsDeletedTrack && run.Text == "re" && run.Revisions.Any(track => track.Type == RevisionType.Delete)),
    "字段换行和选区删除的修订留痕可往返，保留原有结构与历史内容");

multilineEditor.LoadDocumentFromString(editableFieldXml, "xml");
var protectedField = multilineEditor.FindInputFieldById("focus")!;
protectedField.ContentReadonly = true;
multilineEditor.SetCaretAndSelection("focus", 4);
bool protectedBreakRejected = !multilineEditor.HandleEditorKey("Enter") && !multilineEditor.HandleEditorKey("ShiftEnter");
protectedField.ContentReadonly = false;
protectedField.Elements[0].ContentReadonly = true;
Assert(protectedBreakRejected && !multilineEditor.HandleEditorKey("ShiftEnter") && protectedField.Text == "BeforeKey" &&
       multilineEditor.CanUndoCount == 0 && multilineEditor.Document.Body?.Elements.Count == 3,
    "只读字段和受保护的字段文本拒绝插入换行且无需恢复快照");

const string selectionFlowXml = """
    <XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
      <ContentStyles><Default><FontName>Courier New</FontName><FontSize>12</FontSize></Default>
        <Styles><Style Index="0"><FontName>Courier New</FontName><FontSize>12</FontSize><Bold>true</Bold><Underline>true</Underline></Style></Styles>
      </ContentStyles>
      <XElements><Element xsi:type="XTextBody"><XElements>
        <Element xsi:type="XString" ID="first"><Text>Alpha b</Text></Element>
        <Element xsi:type="XString" ID="second" StyleIndex="0"><Text>eta gamma</Text></Element>
        <Element xsi:type="XParagraphFlag" />
        <Element xsi:type="XInputField"><ID>specimen</ID><Text>Field beta</Text></Element>
        <Element xsi:type="XParagraphFlag" />
        <Element xsi:type="XString" ID="tail-run"><Text>Tail beta</Text></Element>
        <Element xsi:type="XParagraphFlag" />
      </XElements></Element></XElements>
    </XTextDocument>
    """;
var selectionFlow = new EmrEditorInstance("selection-flow");
selectionFlow.LoadDocumentFromString(selectionFlowXml, "xml");
var selectPage = selectionFlow.CurrentLayout.Pages[0];
var firstRunHit = selectPage.HitBoxes.Single(hit => hit.ElementId == "first");
var secondRunHit = selectPage.HitBoxes.Single(hit => hit.ElementId == "second");
bool selectedRuns = selectionFlow.SelectRangeByPoints(0,
    secondRunHit.X + secondRunHit.Width * 0.99, secondRunHit.Y + 1, firstRunHit.X + firstRunHit.Width * 0.28, firstRunHit.Y + 1);
var highlightIds = selectionFlow.CurrentLayout.Pages[0].Commands
    .Where(command => command.Kind == RenderCommandKind.DrawSelectionHighlight).Select(command => command.ElementId).ToArray();
string dragText = selectionFlow.DocumentSelection();
bool movedToEnd = selectionFlow.HandleEditorKey("ArrowRight") && selectionFlow.FocusedElementId == "second" &&
    selectionFlow.CaretCharOffset == "eta gamma".Length && selectionFlow.SelectionLength == 0;
selectionFlow.SelectRangeByPoints(0, secondRunHit.X + secondRunHit.Width * 0.99, secondRunHit.Y + 1,
    firstRunHit.X + firstRunHit.Width * 0.28, firstRunHit.Y + 1);
bool typedOverRuns = selectionFlow.InsertTextAtCaret("X");
bool restoredRuns = selectionFlow.Undo() && selectionFlow.FindElementById("second") is XString { Text: "eta gamma", StyleIndex: 0 };
Assert(selectedRuns && dragText == "pha beta gamma" && highlightIds.SequenceEqual(["first", "second"]) && movedToEnd && typedOverRuns &&
       restoredRuns && selectionFlow.FindInputFieldById("specimen")?.Text == "Field beta",
    "反向拖选跨样式正文时精确复制和高亮，输入替换及撤销保留相邻字段");

var groupedFind = selectionFlow.FindText("beta");
var fieldFind = selectionFlow.FindText("beta");
var tailFind = selectionFlow.FindText("beta");
var wrappedFind = selectionFlow.FindText("beta");
bool replacedCurrent = selectionFlow.ReplaceSelectedText("beta", "TAG");
var afterCurrent = selectionFlow.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.Text });
int replacedRemaining = selectionFlow.ReplaceAllText("beta", "TAG");
var afterAll = selectionFlow.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.Text });
Assert(groupedFind.TotalMatches == 3 && groupedFind.ElementId == "first" &&
       fieldFind.ElementId == "specimen" && fieldFind.CurrentIndex == 2 &&
       tailFind.ElementId == "tail-run" && tailFind.CurrentIndex == 3 && wrappedFind == groupedFind && replacedCurrent &&
       afterCurrent == "Alpha TAG gamma\nField beta\nTail beta" && replacedRemaining == 2 &&
       afterAll == "Alpha TAG gamma\nField TAG\nTail TAG" &&
       selectionFlow.FindElementById("second") is XString { StyleIndex: 0 } && selectionFlow.FindInputFieldById("specimen") is not null,
    "可查找跨样式的词，单次替换只作用于所选匹配，全部替换保留输入域与后续样式");

selectionFlow.LoadDocumentFromString(selectionFlowXml, "xml");
selectionFlow.SetCaretAndSelection("specimen", 2);
bool selectedAllBody = selectionFlow.SelectAll() && selectionFlow.SelectedText == "Alpha beta gamma\nField beta\nTail beta";
bool deletedEntireBody = selectionFlow.HandleEditorKey("Delete") && selectionFlow.Document.Body?.Elements.Count == 0;
bool restoredBody = selectionFlow.Undo() && selectionFlow.FindInputFieldById("specimen")?.Text == "Field beta";
selectionFlow.FindInputFieldById("specimen")!.Deleteable = false;
selectionFlow.SelectAll();
Assert(selectedAllBody && deletedEntireBody && restoredBody && !selectionFlow.HandleEditorKey("Delete") &&
       selectionFlow.FindInputFieldById("specimen")?.Text == "Field beta" && selectionFlow.FindElementById("first") is XString { Text: "Alpha b" },
    "原版全选从字段内覆盖整个正文，删除可撤销，遇到不可删除字段保留整段");

var formatFlow = new EmrEditorInstance("format-flow");
formatFlow.LoadDocumentFromString(selectionFlowXml, "xml");
formatFlow.FindText("pha beta g");
bool appliedBold = formatFlow.ExecuteCommand("Bold", false, null) is true;
Assert(appliedBold && formatFlow.SelectedText == "pha beta g" && BodyRunStyles(formatFlow).SequenceEqual([
        ("Al", false, false, false), ("pha b", true, false, false),
        ("eta g", true, false, true), ("amma", true, false, true), ("Tail beta", false, false, false)]),
    "混合样式加粗按选区首字符决定开关，保留原下划线和选区外文字样式");

bool removedBold = formatFlow.ExecuteCommand("Bold", false, null) is true;
bool appliedItalic = formatFlow.ExecuteCommand("Italic", false, null) is true;
var exportedFormat = formatFlow.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.Xml });
var reopenedFormat = new EmrEditorInstance("reopened-format");
bool loadedFormat = reopenedFormat.LoadDocumentFromString(exportedFormat, "xml");
Assert(removedBold && appliedItalic && loadedFormat && BodyRunStyles(reopenedFormat).SequenceEqual([
        ("Al", false, false, false), ("pha b", false, true, false),
        ("eta g", false, true, true), ("amma", true, false, true), ("Tail beta", false, false, false)]) &&
       formatFlow.Undo() && BodyRunStyles(formatFlow).All(run => !run.Italic),
    "连续格式命令只改动所选属性，XML 重开保留样式，撤销恢复上一次格式");

formatFlow.LoadDocumentFromString(selectionFlowXml, "xml");
formatFlow.FindInputFieldById("specimen")!.ContentReadonly = true;
formatFlow.SelectAll();
bool rejectedProtectedFormat = formatFlow.ExecuteCommand("Bold", false, null) is false &&
    !BodyRunStyles(formatFlow).First().Bold;
formatFlow.FindInputFieldById("specimen")!.ContentReadonly = false;
bool allBold = formatFlow.ExecuteCommand("Bold", false, null) is true;
var formattedInput = formatFlow.FindInputFieldById("specimen")!;
Assert(rejectedProtectedFormat && allBold && formattedInput.Text == "Field beta" &&
       formatFlow.Document.GetStyle(formattedInput.StyleIndex).Bold &&
       formattedInput.Elements.All(run => formatFlow.Document.GetStyle(run.StyleIndex).Bold) &&
       formatFlow.Document.Body!.Elements.OfType<XParagraphFlag>().All(end => formatFlow.Document.GetStyle(end.StyleIndex).Bold) &&
       formatFlow.SelectedText == "Alpha beta gamma\nField beta\nTail beta",
    "全选格式可覆盖合成输入域与段落标记，受保护输入域会在任何修改前拦截操作");

static IEnumerable<(string Text, bool Bold, bool Italic, bool Underline)> BodyRunStyles(EmrEditorInstance editor) =>
    editor.Document.Body!.Elements.OfType<XString>().Select(run =>
    {
        var style = editor.Document.GetStyle(run.StyleIndex);
        return (run.Text, style.Bold, style.Italic, style.Underline);
    });

const string paragraphSpacingXml = """
    <XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
      <ContentStyles>
        <Default><FontName>Times New Roman</FontName><FontSize>12</FontSize><LineSpacingStyle>SpaceSpecify</LineSpacingStyle><LineSpacing>83.3333359</LineSpacing></Default>
        <Styles>
          <Style Index="0"><FontSize>12</FontSize><LineSpacing>2</LineSpacing><FirstLineIndent>-75</FirstLineIndent><LeftIndent>75</LeftIndent></Style>
          <Style Index="1"><FontSize>12</FontSize><LineSpacingStyle>SpaceSpecify</LineSpacingStyle><LineSpacing>30</LineSpacing></Style>
        </Styles>
      </ContentStyles>
      <XElements><Element xsi:type="XTextBody"><XElements>
        <Element xsi:type="XString"><Text>Spacing A</Text></Element><Element xsi:type="XParagraphFlag" />
        <Element xsi:type="XString" StyleIndex="0"><Text>Spacing B</Text></Element><Element xsi:type="XParagraphFlag" StyleIndex="0" />
        <Element xsi:type="XString" StyleIndex="1"><Text>Spacing C</Text></Element><Element xsi:type="XParagraphFlag" StyleIndex="1" />
        <Element xsi:type="XString"><Text>Spacing D</Text></Element>
      </XElements></Element></XElements>
    </XTextDocument>
    """;
var spacingEditor = new EmrEditorInstance("paragraph-spacing");
var spacingLoaded = spacingEditor.LoadDocumentFromString(paragraphSpacingXml, "xml");
var spacingRoundTrip = spacingEditor.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.Xml });
var spacingOutput = XDocument.Parse(spacingRoundTrip);
var reloadedSpacing = spacingEditor.LoadDocumentFromString(spacingRoundTrip, "xml");
var spacingLines = spacingEditor.CurrentLayout.Pages.SelectMany(p => p.Commands)
    .Where(c => c.Kind == RenderCommandKind.DrawText && c.Text?.StartsWith("Spacing ", StringComparison.Ordinal) == true)
    .Select(c => c.Y).ToArray();
double tightSpacingShift = (57.4951171875 - 30) * 96.0 / 300.0;
Assert(spacingLoaded && reloadedSpacing && spacingEditor.CurrentLayout.PageCount == 1 && spacingLines.Length == 4 &&
       Math.Abs(spacingLines[1] - spacingLines[0] - 26.6666675) < 0.01 &&
       Math.Abs(spacingLines[2] - spacingLines[1] - (32 - tightSpacingShift)) < 0.01 &&
       Math.Abs(spacingLines[3] - spacingLines[2] - (9.6 + tightSpacingShift)) < 0.01 &&
       spacingOutput.Descendants("LineSpacingStyle").Count() == 2 &&
       spacingOutput.Descendants("FirstLineIndent").Single().Value == "-75" &&
       spacingOutput.Descendants("LeftIndent").Single().Value == "75",
    "固定行距按 300 DPI 换算，行距小于字形时字形上移，XML 往返保留间距和缩进值");

const string paragraphXml = """
    <XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
      <ContentStyles>
        <Default><FontName>Times New Roman</FontName><FontSize>12</FontSize></Default>
        <Styles>
          <Style Index="0"><FontSize>12</FontSize><LeftIndent>150</LeftIndent><FirstLineIndent>-150</FirstLineIndent><LineSpacingStyle>SpaceSpecify</LineSpacingStyle><LineSpacing>150</LineSpacing></Style>
          <Style Index="1"><FontSize>12</FontSize><FirstLineIndent>150</FirstLineIndent><LineSpacingStyle>SpaceDouble</LineSpacingStyle></Style>
          <Style Index="2"><FontSize>12</FontSize><LineSpacingStyle>SpaceMultiple</LineSpacingStyle><LineSpacing>1.5</LineSpacing></Style>
        </Styles>
      </ContentStyles>
      <XElements><Element xsi:type="XTextBody"><XElements>
        <Element xsi:type="XString"><Text>Hanging first</Text></Element><Element xsi:type="XLineBreak" />
        <Element xsi:type="XString"><Text>Hanging next</Text></Element><Element xsi:type="XParagraphFlag" StyleIndex="0" />
        <Element xsi:type="XString"><Text>Double first</Text></Element><Element xsi:type="XLineBreak" />
        <Element xsi:type="XString"><Text>Double next</Text></Element><Element xsi:type="XParagraphFlag" StyleIndex="1" />
        <Element xsi:type="XString" StyleIndex="0"><Text>Plain first</Text></Element><Element xsi:type="XLineBreak" />
        <Element xsi:type="XString" StyleIndex="0"><Text>Plain next</Text></Element><Element xsi:type="XParagraphFlag" />
        <Element xsi:type="XString"><Text>Multiple first</Text></Element><Element xsi:type="XLineBreak" />
        <Element xsi:type="XString"><Text>Multiple next</Text></Element><Element xsi:type="XParagraphFlag" StyleIndex="2" />
      </XElements></Element></XElements>
    </XTextDocument>
    """;
var paragraphLoaded = spacingEditor.LoadDocumentFromString(paragraphXml, "xml");
var paragraphRuns = spacingEditor.CurrentLayout.Pages.SelectMany(page => page.Commands)
    .Where(command => command is { Kind: RenderCommandKind.DrawText, ElementType: "XString" }).ToArray();
Assert(paragraphLoaded && paragraphRuns.Length == 8 &&
       Math.Abs(paragraphRuns[1].X - paragraphRuns[0].X - 48) < 0.01 &&
       Math.Abs(paragraphRuns[1].Y - paragraphRuns[0].Y - 48) < 0.01 &&
       Math.Abs(paragraphRuns[2].X - paragraphRuns[3].X - 48) < 0.01 &&
       Math.Abs(paragraphRuns[3].Y - paragraphRuns[2].Y - 37.3) < 0.5 &&
       Math.Abs(paragraphRuns[4].X - paragraphRuns[0].X) < 0.01 &&
       Math.Abs(paragraphRuns[5].Y - paragraphRuns[4].Y - 21.3) < 0.5 &&
       Math.Abs(paragraphRuns[7].Y - paragraphRuns[6].Y - 29.3) < 0.5,
    "段落结尾样式控制首行与悬挂缩进，软换行延续段落行距，行内样式不覆盖段落模式");

const string nativeTableXml = """
    <XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
      <ContentStyles>
        <Default><FontName>Times New Roman</FontName><FontSize>12</FontSize></Default>
        <Styles><Style Index="0"><FontSize>12</FontSize><PaddingLeft>50</PaddingLeft><PaddingTop>40</PaddingTop><PaddingBottom>20</PaddingBottom></Style></Styles>
      </ContentStyles>
      <XElements><Element xsi:type="XTextBody"><XElements>
        <Element xsi:type="XTextTable"><ID>native-table</ID><Columns>
          <Element xsi:type="XTextTableColumn"><Width>200</Width></Element>
          <Element xsi:type="XTextTableColumn"><Width>400</Width></Element>
        </Columns><XElements>
          <Element xsi:type="XTextTableRow"><HeaderStyle>true</HeaderStyle><Height>120</Height><XElements>
            <Element xsi:type="XTextTableCell"><ID>automatic-left</ID><XElements><Element xsi:type="XString" ID="plain-cell-text"><Text>MM</Text></Element><Element xsi:type="XParagraphFlag" /></XElements></Element>
            <Element xsi:type="XTextTableCell"><ID>automatic-right</ID></Element>
          </XElements></Element>
          <Element xsi:type="XTextTableRow"><SpecifyHeight>120</SpecifyHeight><CanSplitByPageLine>false</CanSplitByPageLine><XElements>
            <Element xsi:type="XTextTableCell"><ID>fixed-medium</ID></Element><Element xsi:type="XTextTableCell" />
          </XElements></Element>
          <Element xsi:type="XTextTableRow"><SpecifyHeight>300</SpecifyHeight><XElements>
            <Element xsi:type="XTextTableCell"><ID>fixed-tall</ID></Element><Element xsi:type="XTextTableCell" />
          </XElements></Element>
          <Element xsi:type="XTextTableRow"><SpecifyHeight>30</SpecifyHeight><XElements>
            <Element xsi:type="XTextTableCell"><ID>fixed-small</ID></Element><Element xsi:type="XTextTableCell" />
          </XElements></Element>
          <Element xsi:type="XTextTableRow"><XElements>
            <Element xsi:type="XTextTableCell" StyleIndex="0"><ID>padded-cell</ID><XElements><Element xsi:type="XString" ID="padded-cell-text"><Text>MM</Text></Element><Element xsi:type="XParagraphFlag" /></XElements></Element>
            <Element xsi:type="XTextTableCell" />
          </XElements></Element>
        </XElements></Element>
      </XElements></Element></XElements>
    </XTextDocument>
    """;
var nativeTableEditor = new EmrEditorInstance("native-table-geometry");
var nativeTableLoaded = nativeTableEditor.LoadDocumentFromString(nativeTableXml, "xml");
var nativeTableExport = nativeTableEditor.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.Xml });
var exportedTable = XDocument.Parse(nativeTableExport);
var nativeTableReopened = nativeTableEditor.LoadDocumentFromString(nativeTableExport, "xml");
var tableCommands = nativeTableEditor.CurrentLayout.Pages.SelectMany(page => page.Commands).ToArray();
var nativeCellIds = new[] { "automatic-left", "automatic-right", "fixed-medium", "fixed-tall", "fixed-small", "padded-cell" };
var nativeCells = nativeCellIds.Select(id => tableCommands.FirstOrDefault(c => c.Kind == RenderCommandKind.StrokeRect && c.ElementId == id)).ToArray();
var plainCellText = tableCommands.FirstOrDefault(c => c.Kind == RenderCommandKind.DrawText && c.ElementId == "plain-cell-text");
var paddedCellText = tableCommands.FirstOrDefault(c => c.Kind == RenderCommandKind.DrawText && c.ElementId == "padded-cell-text");
var reopenedTable = nativeTableEditor.Document.DescendantsAndSelf().OfType<XTextTable>().SingleOrDefault();
Assert(nativeTableLoaded && nativeTableReopened && nativeCells.All(cell => cell is not null) &&
       nativeCells[0]!.Width == 64 && nativeCells[1]!.Width == 128 && Math.Abs(nativeCells[0]!.Height - 21.12) < 0.25 &&
       Math.Abs(nativeCells[2]!.Height - 38.4) < 0.01 && Math.Abs(nativeCells[3]!.Height - 96) < 0.01 &&
       Math.Abs(nativeCells[4]!.Height - nativeCells[0]!.Height) < 0.01 &&
       Math.Abs(nativeCells[5]!.Height - nativeCells[0]!.Height - 19.2) < 0.01 &&
       plainCellText is not null && paddedCellText is not null && Math.Abs(paddedCellText.X - plainCellText.X - 16) < 0.01 &&
       Math.Abs(plainCellText.Y - nativeCells[0]!.Y - 1) < 0.001 &&
       Math.Abs(paddedCellText.Y - nativeCells[5]!.Y - 13.8) < 0.001 &&
       reopenedTable?.Rows[1].CanSplitByPageLine == false &&
       exportedTable.Descendants("Width").Select(el => (double)el).SequenceEqual([200, 400]) &&
       exportedTable.Descendants("SpecifyHeight").Select(el => (double)el).SequenceEqual([120, 300, 30]),
    "都昌表格保留固定列宽、指定最小行高和样式内边距，XML 往返保留原属性");

const string nativeTableTailXml = """
    <XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" EditorVersionString="1.0.0.0">
      <XElements><Element xsi:type="XTextBody"><XElements>
        <Element xsi:type="XTextTable"><ID>table-tail</ID><Columns>
          <Element xsi:type="XTextTableColumn"><Width>600</Width></Element>
        </Columns><XElements><Element xsi:type="XTextTableRow"><XElements>
          <Element xsi:type="XTextTableCell"><ID>tail-cell</ID><XElements>
            <Element xsi:type="XString"><Text>D</Text></Element><Element xsi:type="XParagraphFlag"/>
            <Element xsi:type="XString"><Text>E</Text></Element>
          </XElements></Element>
        </XElements></Element></XElements></Element>
        <Element xsi:type="XParagraphFlag"/><Element xsi:type="XString"><Text>O</Text></Element>
      </XElements></Element></XElements>
    </XTextDocument>
    """;
nativeTableEditor.LoadDocumentFromString(nativeTableTailXml, "xml");
var tableTailBody = nativeTableEditor.GetElementHandlesById(null).Select(nativeTableEditor.GetWriterElementProperties)
    .Single(properties => properties is { Text: "D\nE \nO", Elements: not null })!;
var tableTailNodes = tableTailBody.Elements!.Select(nativeTableEditor.GetWriterElementProperties).ToArray();
var tailCell = nativeTableEditor.GetWriterElementProperties(nativeTableEditor.GetElementHandlesById("tail-cell").Single())!;
var tailCellGlyph = nativeTableEditor.GetWriterElementProperties(tailCell.Elements![0]);
Assert(Math.Abs(tableTailBody.Height - 206) < 0.001 && Math.Abs(tailCell.Height - 132) < 0.001 &&
       tailCellGlyph is { Text: "D" } && Math.Abs(tailCellGlyph.TopInOwnerPage - 306.25) < 0.001 &&
       tableTailNodes[1] is { Text: "\n", LeftInOwnerPage: 900 } tableEndMarker &&
       Math.Abs(tableEndMarker.TopInOwnerPage - 378.09375) < 0.001 &&
       tableTailNodes[2] is { Text: "O" } afterTableLetter && Math.Abs(afterTableLetter.TopInOwnerPage - 443.125) < 0.001,
    "都昌表格保留单元格文字的一像素偏移和表格后间距，段落标记位于表格右下角");

nativeTableEditor.LoadDocumentFromString(nativeTableTailXml.Replace(
    "<Element xsi:type=\"XParagraphFlag\"/><Element xsi:type=\"XString\"><Text>O</Text></Element>", ""), "xml");
var terminalTableBody = nativeTableEditor.GetElementHandlesById(null).Select(nativeTableEditor.GetWriterElementProperties)
    .Single(properties => properties is { Text: "D\nE ", Elements.Length: 2 })!;
var inferredTableEnd = nativeTableEditor.GetWriterElementProperties(terminalTableBody.Elements![1]);
Assert(Math.Abs(terminalTableBody.Height - 135.125) < 0.001 && inferredTableEnd is { Text: "\n", LeftInOwnerPage: 900 } &&
       Math.Abs(inferredTableEnd.TopInOwnerPage - 378.09375) < 0.001,
    "表格在文末时，自动段落标记沿用表格右下角坐标，正文高度包含末尾像素");

const string shortTableAtPageEndXml = """
    <XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" EditorVersionString="1.0.0.0">
      <PageSettings><PaperKind>Custom</PaperKind><PaperWidth>450</PaperWidth><PaperHeight>242</PaperHeight>
        <LeftMargin>100</LeftMargin><TopMargin>100</TopMargin><RightMargin>100</RightMargin><BottomMargin>100</BottomMargin>
        <HeaderDistance>50</HeaderDistance><FooterDistance>50</FooterDistance></PageSettings>
      <ContentStyles><Default><FontName>宋体</FontName><FontSize>12</FontSize></Default><Styles>
        <Style Index="0"><FontSize>8</FontSize></Style>
      </Styles></ContentStyles><XElements><Element xsi:type="XTextBody"><XElements>
        <Element xsi:type="XString"><Text>P</Text></Element><Element xsi:type="XParagraphFlag"/>
        <Element xsi:type="XTextTable" ID="short-table"><Columns><Element xsi:type="XTextTableColumn"><Width>600</Width></Element></Columns>
          <XElements><Element xsi:type="XTextTableRow"><XElements><Element xsi:type="XTextTableCell" ID="short-cell"><XElements>
            <Element xsi:type="XString" ID="short-text" StyleIndex="0"><Text>D</Text></Element>
          </XElements></Element></XElements></Element></XElements>
        </Element>
      </XElements></Element></XElements>
    </XTextDocument>
    """;
nativeTableEditor.LoadDocumentFromString(shortTableAtPageEndXml, "xml");
var shortTable = nativeTableEditor.GetWriterElementProperties(nativeTableEditor.GetElementHandlesById("short-table").Single())!;
var alignedShortBody = nativeTableEditor.GetElementHandlesById(null).Select(nativeTableEditor.GetWriterElementProperties)
    .Single(node => node is { Text: "P\n\nD ", Elements.Length: 4 })!;
var alignedShortMarker = nativeTableEditor.GetWriterElementProperties(alignedShortBody.Elements![^1]);
Assert(nativeTableEditor.CurrentLayout.PageCount == 1 && Math.Abs(shortTable.Height - 47) < 0.001 &&
       Math.Abs(shortTable.TopInOwnerPage - 379.15625) < 0.001 && alignedShortMarker is { LeftInOwnerPage: 900 } &&
       Math.Abs(alignedShortMarker.TopInOwnerPage + alignedShortMarker.Height - shortTable.TopInOwnerPage - shortTable.Height) < 0.001,
    "页底可容纳的小字号短表格保留在原页，并与结束段落标记底边对齐");

string clippedShortTableXml = shortTableAtPageEndXml.Replace("<Element xsi:type=\"XTextTableRow\"><XElements>",
    "<Element xsi:type=\"XTextTableRow\"><SpecifyHeight>-40</SpecifyHeight><XElements>");
nativeTableEditor.LoadDocumentFromString(clippedShortTableXml, "xml");
var alignedShortPage = nativeTableEditor.CurrentLayout.Pages.Single();
var shiftedText = alignedShortPage.Commands.Single(command => command is { Kind: RenderCommandKind.DrawText, ElementId: "short-text" });
var shiftedBorder = alignedShortPage.Commands.Single(command => command is { Kind: RenderCommandKind.StrokeRect, ElementId: "short-cell" });
var shiftedHit = alignedShortPage.HitBoxes.Single(hit => hit.ElementId == "short-text");
var shortTableWithBreak = XDocument.Parse(shortTableAtPageEndXml);
shortTableWithBreak.Descendants("Element").Single(element => (string?)element.Attribute("ID") == "short-table")
    .AddAfterSelf(new XElement("Element", new XAttribute(nativeFieldXsi + "type", "XPageBreak")),
        new XElement("Element", new XAttribute(nativeFieldXsi + "type", "XString"), new XElement("Text", "Q")));
string shortThenBreakXml = shortTableWithBreak.ToString();
nativeTableEditor.LoadDocumentFromString(shortThenBreakXml, "xml");
var shortBeforeBreak = nativeTableEditor.GetWriterElementProperties(nativeTableEditor.GetElementHandlesById("short-table").Single());
Assert(Math.Abs(shiftedBorder.Y * 3.125 - 386.15625) < 0.001 && Math.Abs(shiftedText.Y - shiftedBorder.Y - 1) < 0.001 &&
       Math.Abs(shiftedHit.Y - shiftedText.Y) < 0.001 &&
       Math.Abs(shiftedText.ClipBottom.GetValueOrDefault() - shiftedBorder.Y - shiftedBorder.Height) < 0.001 &&
       nativeTableEditor.CurrentLayout.PageCount == 2 && shortBeforeBreak is { OwnerPageIndex: 0 } &&
       Math.Abs(shortBeforeBreak.TopInOwnerPage - 369.125) < 0.001,
    "短表格底边对齐时同步移动边框、文字、裁剪区域和命中坐标，直接分页时保留行起点");

shortTableWithBreak.Descendants("Element").Single(element => (string?)element.Attribute(nativeFieldXsi + "type") == "XTextTableRow")
    .AddFirst(new XElement("SpecifyHeight", -55));
nativeTableEditor.LoadDocumentFromString(shortTableWithBreak.ToString(), "xml");
var overflowBody = nativeTableEditor.GetElementHandlesById(null).Select(nativeTableEditor.GetWriterElementProperties)
    .Single(node => node is { Text: "P\n\nD Q", Elements.Length: 6 })!;
var overflowBreak = nativeTableEditor.GetWriterElementProperties(overflowBody.Elements![^3]);
var overflowText = nativeTableEditor.GetWriterElementProperties(overflowBody.Elements[^2]);
Assert(nativeTableEditor.CurrentLayout.PageCount == 3 &&
       overflowBreak is { Text: "", OwnerPageIndex: 1, OwnerLastPageIndex: 2 } &&
       Math.Abs(overflowBreak.TopInOwnerPage - 303) < 0.001 &&
       overflowText is { Text: "Q", OwnerPageIndex: 2 } && Math.Abs(overflowText.TopInOwnerPage - 306.125) < 0.001,
    "表格后间距跨越页底时保留续页上的剩余高度，后续分页符按实际位置继续排版");

shortTableWithBreak.Descendants("PaperHeight").Single().Value = "241";
shortTableWithBreak.Descendants("Element").Single(element => (string?)element.Attribute(nativeFieldXsi + "type") == "XPageBreak").Remove();
nativeTableEditor.LoadDocumentFromString(shortTableWithBreak.ToString(), "xml");
var continuedShort = nativeTableEditor.GetWriterElementProperties(nativeTableEditor.GetElementHandlesById("short-table").Single());
var textAfterContinuedShort = nativeTableEditor.CurrentLayout.Pages.SelectMany(page => page.Commands)
    .Single(command => command is { Kind: RenderCommandKind.DrawText, Text: "Q" });
Assert(nativeTableEditor.CurrentLayout.PageCount == 2 && continuedShort is { OwnerPageIndex: 0, OwnerLastPageIndex: 1 } &&
       Math.Abs(continuedShort.Height - 55) < 0.001 && textAfterContinuedShort.PageIndex == 1 &&
       Math.Abs(textAfterContinuedShort.Y * 3.125 - 309.125) < 0.001,
    "页底能容纳首行内容时固定行高可跨页续排，不把整张短表挪到下一页");

nativeTableEditor.LoadDocumentFromString(shortTableAtPageEndXml.Replace(" StyleIndex=\"0\"", ""), "xml");
var retriedRowBody = nativeTableEditor.GetElementHandlesById(null).Select(nativeTableEditor.GetWriterElementProperties)
    .Single(node => node is { Text: "P\n\nD ", Elements.Length: 4 })!;
Assert(nativeTableEditor.CurrentLayout.PageCount == 2 && Math.Abs(retriedRowBody.Height - 135.125) < 0.001,
    "页底试排不下的行移到下一页，丢弃试排结果不重复累计正文高度");

var shortRowsAtPageEnd = XDocument.Parse(shortTableAtPageEndXml);
shortRowsAtPageEnd.Descendants("PaperHeight").Single().Value = "239";
var compactFirstRow = shortRowsAtPageEnd.Descendants("Element").Single(element =>
    (string?)element.Attribute(nativeFieldXsi + "type") == "XTextTableRow");
compactFirstRow.AddFirst(new XElement("SpecifyHeight", -20));
compactFirstRow.Descendants("Element").Single(element => (string?)element.Attribute("ID") == "short-text").Attribute("StyleIndex")!.Remove();
var compactSecondRow = new XElement(compactFirstRow);
compactSecondRow.Descendants("Element").Single(element => (string?)element.Attribute("ID") == "short-cell").SetAttributeValue("ID", "short-cell-continuation");
compactSecondRow.Descendants("Element").Single(element => (string?)element.Attribute("ID") == "short-text").SetAttributeValue("ID", "short-text-continuation");
compactSecondRow.Descendants("Text").Single().Value = "E";
compactFirstRow.AddAfterSelf(compactSecondRow);
nativeTableEditor.LoadDocumentFromString(shortRowsAtPageEnd.ToString(), "xml");
var compactTable = NativeTableNode("short-table");
var compactFirst = NativeTableNode("short-cell");
var compactContinuation = NativeTableNode("short-cell-continuation");
Assert(nativeTableEditor.CurrentLayout.PageCount == 2 && compactTable is { OwnerPageIndex: 0, OwnerLastPageIndex: 1 } &&
       Math.Abs(compactTable.Height - 40) < 0.001 && Math.Abs(compactFirst.TopInOwnerPage - 386.15625) < 0.001 &&
       compactContinuation.OwnerPageIndex == 1 && Math.Abs(compactContinuation.TopInOwnerPage - 300) < 0.001,
    "短多行表格在安排结束标记的垂直间距后按行跨页，表格高度仍为各行之和");

shortRowsAtPageEnd.Descendants("PaperHeight").Single().Value = "237";
shortRowsAtPageEnd.Descendants("Styles").Single().Add(new XElement("Style", new XAttribute("Index", 1), new XElement("FontSize", 18)));
var compactLargeMarker = new XElement("Element", new XAttribute(nativeFieldXsi + "type", "XParagraphFlag"), new XAttribute("StyleIndex", 1));
shortRowsAtPageEnd.Descendants("Element").Single(element => (string?)element.Attribute("ID") == "short-table").AddAfterSelf(compactLargeMarker);
nativeTableEditor.LoadDocumentFromString(shortRowsAtPageEnd.ToString(), "xml");
var compactAcrossGap = NativeTableNode("short-table");
var compactAfterGap = NativeTableNode("short-cell");
Assert(nativeTableEditor.CurrentLayout.PageCount == 2 && compactAcrossGap is { OwnerPageIndex: 0, OwnerLastPageIndex: 1 } &&
       Math.Abs(compactAcrossGap.TopInOwnerPage - 414.671875) < 0.001 &&
       compactAfterGap.OwnerPageIndex == 1 && Math.Abs(compactAfterGap.TopInOwnerPage - 303.671875) < 0.001,
    "段落标记的对齐间距可跨过页底，表格逻辑起页与首行实际绘制页分别保留");

compactLargeMarker.Remove();
shortRowsAtPageEnd.Descendants("PaperHeight").Single().Value = "247";
shortRowsAtPageEnd.Descendants("SpecifyHeight").Remove();
shortRowsAtPageEnd.Descendants("Style").Single(style => (string?)style.Attribute("Index") == "0").SetElementValue("FontSize", 4);
foreach (var textElement in shortRowsAtPageEnd.Descendants("Element").Where(element =>
    (string?)element.Attribute("ID") is "short-text" or "short-text-continuation"))
    textElement.SetAttributeValue("StyleIndex", 0);
nativeTableEditor.LoadDocumentFromString(shortRowsAtPageEnd.ToString(), "xml");
var compactNatural = NativeTableNode("short-table");
var tinyCellMarker = nativeTableEditor.GetWriterElementProperties(NativeTableNode("short-cell").Elements!.Last());
Assert(nativeTableEditor.CurrentLayout.PageCount == 1 && Math.Abs(compactNatural.Height - 56) < 0.001 &&
       Math.Abs(compactNatural.TopInOwnerPage - 370.15625) < 0.001 &&
       Math.Abs(NativeTableNode("short-cell-continuation").TopInOwnerPage - 398.15625) < 0.001,
    "两个自然行高较短的单元格按试排高度留在当前页");
Assert(tinyCellMarker is { Text: "\n" } && Math.Abs(tinyCellMarker.Height - 20.875) < 0.001,
    "四磅宋体的单元格末尾段落标记随自然行高缩小");

shortRowsAtPageEnd.Descendants("Style").Single(style => (string?)style.Attribute("Index") == "0").SetElementValue("FontSize", 2);
nativeTableEditor.LoadDocumentFromString(shortRowsAtPageEnd.ToString(), "xml");
var minimumLineCell = NativeTableNode("short-cell");
var minimumLineGlyph = nativeTableEditor.GetWriterElementProperties(minimumLineCell.Elements![0]);
var minimumLineMarker = nativeTableEditor.GetWriterElementProperties(minimumLineCell.Elements[1]);
Assert(Math.Abs(minimumLineCell.Height - 19) < 0.001 && minimumLineGlyph is { Text: "D" } &&
       Math.Abs(minimumLineGlyph.TopInOwnerPage - minimumLineCell.TopInOwnerPage - 3.6197917) < 0.001 &&
       minimumLineMarker is { Text: "\n" } && Math.Abs(minimumLineMarker.TopInOwnerPage - minimumLineGlyph.TopInOwnerPage) < 0.001 &&
       Math.Abs(minimumLineMarker.Height - 11.3802083) < 0.001,
    "两磅宋体保留 19 个文档单位的自然行高，字形和段落标记一起按最小基线对齐");

var tightCellsAtPageEnd = new XDocument(shortRowsAtPageEnd);
var tightCellStyle = tightCellsAtPageEnd.Descendants("Style").Single(style => (string?)style.Attribute("Index") == "0");
tightCellStyle.SetElementValue("FontSize", 8);
tightCellStyle.SetElementValue("LineSpacingStyle", "SpaceSpecify");
tightCellStyle.SetElementValue("LineSpacing", 20);
foreach (var cell in tightCellsAtPageEnd.Descendants("Element")
    .Where(element => (string?)element.Attribute(nativeFieldXsi + "type") == "XTextTableCell"))
    cell.Element("XElements")!.Add(new XElement("Element", new XAttribute(nativeFieldXsi + "type", "XParagraphFlag"),
        new XAttribute("StyleIndex", 0)));
tightCellsAtPageEnd.Descendants("PaperHeight").Single().Value = "237";
nativeTableEditor.LoadDocumentFromString(tightCellsAtPageEnd.ToString(), "xml");
var tightFirstCell = NativeTableNode("short-cell");
var tightCellGlyph = nativeTableEditor.GetWriterElementProperties(tightFirstCell.Elements![0]);
var tightCellFlag = nativeTableEditor.GetWriterElementProperties(tightFirstCell.Elements[1]);
Assert(nativeTableEditor.CurrentLayout.PageCount == 2 && tightFirstCell is { OwnerPageIndex: 0, OwnerLastPageIndex: 0 } &&
       tightCellGlyph is { Text: "D", OwnerPageIndex: 0, OwnerLastPageIndex: 1 } &&
       tightCellFlag is { Text: "\n", OwnerPageIndex: 0, OwnerLastPageIndex: 1 } &&
       Math.Abs(tightCellGlyph.TopInOwnerPage - 371.2604167) < 0.001,
    "紧行距自然行的文字与显式段落标记可以查询到续页，单元格仍归属原页");

tightCellStyle.SetElementValue("LineSpacing", 21);
tightCellsAtPageEnd.Descendants("PaperHeight").Single().Value = "235";
nativeTableEditor.LoadDocumentFromString(tightCellsAtPageEnd.ToString(), "xml");
var relocatedTightTable = NativeTableNode("short-table");
Assert(nativeTableEditor.CurrentLayout.PageCount == 2 && relocatedTightTable is { OwnerPageIndex: 1, OwnerLastPageIndex: 1 } &&
       Math.Abs(relocatedTightTable.TopInOwnerPage - 318.15625) < 0.001,
    "自然表格首行略超页底时整表换页，保留与结束标记对齐的间距");

compactFirstRow.AddFirst(new XElement("SpecifyHeight", -20));
shortRowsAtPageEnd.Descendants("Style").Single(style => (string?)style.Attribute("Index") == "0").SetElementValue("FontSize", 8);
nativeTableEditor.LoadDocumentFromString(shortRowsAtPageEnd.ToString(), "xml");
var compactMixed = NativeTableNode("short-table");
Assert(nativeTableEditor.CurrentLayout.PageCount == 1 && Math.Abs(compactMixed.Height - 67) < 0.001 &&
       Math.Abs(compactMixed.TopInOwnerPage - 369.125) < 0.001 &&
       Math.Abs(NativeTableNode("short-cell-continuation").TopInOwnerPage - 389.125) < 0.001,
    "多行短表格的总高度超过默认段落时，固定行和自然行仍按各自行高判断是否换页");

var compactTail = new XElement("Element", new XAttribute(nativeFieldXsi + "type", "XString"), new XElement("Text", "Q"));
var compactSourceTable = shortRowsAtPageEnd.Descendants("Element").Single(element => (string?)element.Attribute("ID") == "short-table");
compactSourceTable.AddAfterSelf(compactTail);
shortRowsAtPageEnd.Descendants("PaperHeight").Single().Value = "240";
nativeTableEditor.LoadDocumentFromString(shortRowsAtPageEnd.ToString(), "xml");
var tailOnContinuation = nativeTableEditor.GetWriterElementProperties(CompactSampleBody().Elements![^2]);
Assert(nativeTableEditor.CurrentLayout.PageCount == 2 && tailOnContinuation is { Text: "Q", OwnerPageIndex: 1 } &&
       Math.Abs(tailOnContinuation.TopInOwnerPage - 355) < 0.001 &&
       NativeTableNode("short-table") is { OwnerLastPageIndex: 1 } &&
       Math.Abs(NativeTableNode("short-cell-continuation").Height - 47) < 0.001,
    "续页表格的末行从页边距结束，表后正文放得下时在同一页绘制");

shortRowsAtPageEnd.Descendants("PaperHeight").Single().Value = "247";
compactTail.AddBeforeSelf(new XElement("Element", new XAttribute(nativeFieldXsi + "type", "XParagraphFlag")),
    new XElement("Element", new XAttribute(nativeFieldXsi + "type", "XPageBreak")),
    new XElement("Element", new XAttribute(nativeFieldXsi + "type", "XParagraphFlag")));
nativeTableEditor.LoadDocumentFromString(shortRowsAtPageEnd.ToString(), "xml");
var boundaryElements = CompactSampleBody().Elements!;
var boundaryBreak = nativeTableEditor.GetWriterElementProperties(boundaryElements[^4]);
var boundaryTail = nativeTableEditor.GetWriterElementProperties(boundaryElements[^2]);
Assert(nativeTableEditor.CurrentLayout.PageCount == 3 && boundaryBreak is { OwnerPageIndex: 1, OwnerLastPageIndex: 1, TopInOwnerPage: 300 } &&
       boundaryTail is { Text: "Q", OwnerPageIndex: 2 } && Math.Abs(boundaryTail.TopInOwnerPage - 303.125) < 0.001,
    "表后间距恰好达到页底时，显式分页符位于下一页页首并将正文送到后一页");

WriterElementProperties CompactSampleBody() => nativeTableEditor.GetElementHandlesById(null)
    .Select(nativeTableEditor.GetWriterElementProperties)
    .Single(node => node is { Text: { } text, Elements.Length: > 0 } && text.StartsWith("P\n\nD \nE", StringComparison.Ordinal))!;

var overflowMarkerDocument = new XDocument(shortRowsAtPageEnd);
overflowMarkerDocument.Descendants("PaperHeight").Single().Value = "240";
var overflowMarkerTable = overflowMarkerDocument.Descendants("Element").Single(element => (string?)element.Attribute("ID") == "short-table");
overflowMarkerTable.ElementsAfterSelf().Where(element => (string?)element.Attribute(nativeFieldXsi + "type") != "XString").Remove();
var overflowMarkerRows = overflowMarkerTable.Element("XElements")!.Elements().ToArray();
overflowMarkerRows[0].SetElementValue("SpecifyHeight", -10);
overflowMarkerRows[1].SetElementValue("SpecifyHeight", -18);
var overflowMarkerFinalRow = new XElement(overflowMarkerRows[1]);
overflowMarkerFinalRow.SetElementValue("SpecifyHeight", -20);
overflowMarkerFinalRow.Descendants("Element").Single(element => (string?)element.Attribute("ID") == "short-cell-continuation")
    .SetAttributeValue("ID", "short-cell-last");
overflowMarkerFinalRow.Descendants("Text").Single().Value = "Q";
overflowMarkerRows[1].AddAfterSelf(overflowMarkerFinalRow);
nativeTableEditor.LoadDocumentFromString(overflowMarkerDocument.ToString(), "xml");
var overflowMarkerCell = NativeTableNode("short-cell-continuation");
var shortCellGlyph = nativeTableEditor.GetWriterElementProperties(overflowMarkerCell.Elements![0]);
var shortCellEndMarker = nativeTableEditor.GetWriterElementProperties(overflowMarkerCell.Elements[1]);
Assert(nativeTableEditor.CurrentLayout.PageCount == 2 &&
       shortCellGlyph is { Text: "E", OwnerPageIndex: 0, OwnerLastPageIndex: 0 } &&
       shortCellEndMarker is { Text: "\n", OwnerPageIndex: 0, OwnerLastPageIndex: 1 },
    "被裁剪单元格的隐式段落标记按自身高度判断末页，正文字符保留原页");

const string nativeEmptyCellsXml = """
    <XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
      <ContentStyles><Default><FontName>宋体</FontName><FontSize>12</FontSize></Default><Styles>
        <Style Index="0"><PaddingLeft>24</PaddingLeft><PaddingTop>24</PaddingTop><PaddingBottom>12</PaddingBottom></Style>
      </Styles></ContentStyles>
      <XElements><Element xsi:type="XTextBody"><XElements><Element xsi:type="XTextTable">
        <Columns><Element xsi:type="XTextTableColumn"><Width>200</Width></Element>
          <Element xsi:type="XTextTableColumn"><Width>400</Width></Element></Columns>
        <XElements><Element xsi:type="XTextTableRow"><XElements>
          <Element xsi:type="XTextTableCell"><ID>empty-plain</ID></Element>
          <Element xsi:type="XTextTableCell" StyleIndex="0"><ID>empty-padded</ID></Element>
        </XElements></Element>
        <Element xsi:type="XTextTableRow"><XElements>
          <Element xsi:type="XTextTableCell"><ID>cell-flags</ID><XElements>
            <Element xsi:type="XString"><Text>D</Text></Element><Element xsi:type="XParagraphFlag"/>
            <Element xsi:type="XParagraphFlag"/>
          </XElements></Element>
          <Element xsi:type="XTextTableCell"><ID>cell-field</ID><XElements><Element xsi:type="XInputField">
            <BackgroundText>Blank</BackgroundText><LabelText>L</LabelText><UnitText>U</UnitText>
            <StartBorderText>[</StartBorderText><EndBorderText>]</EndBorderText>
          </Element></XElements></Element>
        </XElements></Element></XElements>
      </Element></XElements></Element></XElements>
    </XTextDocument>
    """;
nativeTableEditor.LoadDocumentFromString(nativeEmptyCellsXml, "xml");
WriterElementProperties NativeTableNode(string id) => nativeTableEditor.GetWriterElementProperties(nativeTableEditor.GetElementHandlesById(id).Single())!;
var emptyPlain = NativeTableNode("empty-plain");
var emptyPadded = NativeTableNode("empty-padded");
var emptyPlainMarker = nativeTableEditor.GetWriterElementProperties(emptyPlain.Elements!.Single());
var emptyPaddedMarker = nativeTableEditor.GetWriterElementProperties(emptyPadded.Elements!.Single());
Assert(Math.Abs(emptyPlain.Height - 102) < 0.001 && Math.Abs(emptyPadded.Height - 102) < 0.001 &&
       emptyPlainMarker is { Text: "\n", LeftInOwnerPage: 300, TopInOwnerPage: 306.25 } &&
       emptyPaddedMarker is { Text: "\n", LeftInOwnerPage: 524, TopInOwnerPage: 330.25 },
    "空单元格的自然行高包含内边距，自动段落标记位于内容左上角");
Assert(NativeTableNode("cell-flags").Text == "D\n" && NativeTableNode("cell-field").Text == "[LBlankU]",
    "单元格摘要保留末尾空段落，包含输入域的提示文字和界符");
var terminalFieldCell = NativeTableNode("cell-field");
var fieldTerminal = nativeTableEditor.GetWriterElementProperties(terminalFieldCell.Elements![^1]);
Assert(fieldTerminal is { Text: "\n", OwnerPageIndex: 0, LeftInOwnerPage: 725 } &&
       Math.Abs(fieldTerminal.TopInOwnerPage - terminalFieldCell.TopInOwnerPage - 3.125) < 0.001,
    "末尾输入域的段落标记跟随提示文字、标签、界符和单位之后的位置");

string terminalSoftBreakCellXml = nativeTableTailXml.Replace("<Text>E</Text></Element>", "<Text>E</Text></Element>" +
    "<Element xsi:type=\"XLineBreak\"/><Element xsi:type=\"XLineBreak\"/>");
nativeTableEditor.LoadDocumentFromString(terminalSoftBreakCellXml, "xml");
var cellEndingInBreak = NativeTableNode("tail-cell");
var terminalAfterBreak = nativeTableEditor.GetWriterElementProperties(cellEndingInBreak.Elements![^1]);
var savedSoftBreakCell = nativeTableEditor.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.Xml });
var exportedTerminalCell = XDocument.Parse(savedSoftBreakCell).Descendants("Element")
    .Single(element => (string?)element.Element("ID") == "tail-cell");
var reopenedSoftBreakCell = nativeTableEditor.LoadDocumentFromString(savedSoftBreakCell, "xml");
var reopenedEndingInBreak = NativeTableNode("tail-cell");
var reopenedTerminal = nativeTableEditor.GetWriterElementProperties(reopenedEndingInBreak.Elements![^1]);
var (terminalCellHit, terminalCellOffset) = PageLayoutEngine.HitTestCharacter(nativeTableEditor.CurrentLayout, 0,
    (reopenedTerminal!.LeftInOwnerPage + 8) * 96 / 300, (reopenedTerminal.TopInOwnerPage + reopenedTerminal.Height / 2) * 96 / 300);
nativeTableEditor.SetCaretAndSelection(terminalCellHit?.ElementId, terminalCellOffset);
bool wroteInReopenedCell = terminalCellHit?.ElementId is not null && nativeTableEditor.InsertTextAtCaret("AfterCellReopen") &&
    NativeTableNode("tail-cell").Text == "D\nE\n\nAfterCellReopen";
Assert(Math.Abs(cellEndingInBreak.Height - 268) < 0.001 && terminalAfterBreak is { Text: "\n", LeftInOwnerPage: 300 } &&
       Math.Abs(terminalAfterBreak.TopInOwnerPage - 508.25) < 0.001 && reopenedSoftBreakCell &&
       reopenedTerminal is { Text: "\n" } && Math.Abs(reopenedTerminal.TopInOwnerPage - terminalAfterBreak.TopInOwnerPage) < 0.001 &&
       (string?)exportedTerminalCell.Element("XElements")?.Elements().Last().Attribute(nativeFieldXsi + "type") == "XLineBreak" &&
       wroteInReopenedCell,
    "单元格末尾连续软换行保留下一行和段落标记，XML 重开后可点击末行继续输入");

const string tailAfterTable = "<Element xsi:type=\"XParagraphFlag\"/><Element xsi:type=\"XString\"><Text>O</Text></Element>";
string clippedTableTailXml = nativeTableTailXml.Replace("<Element xsi:type=\"XTextTableRow\"><XElements>",
    "<Element xsi:type=\"XTextTableRow\"><SpecifyHeight>-100</SpecifyHeight><XElements>");
string clippedTableBreakXml = clippedTableTailXml.Replace(tailAfterTable,
    "<Element xsi:type=\"XPageBreak\"/><Element xsi:type=\"XString\"><Text>O</Text></Element>");
nativeTableEditor.LoadDocumentFromString(clippedTableBreakXml, "xml");
var partlyClippedLetter = nativeTableEditor.GetWriterElementProperties(NativeTableNode("tail-cell").Elements![2]);
var partlyClippedMarker = nativeTableEditor.GetWriterElementProperties(NativeTableNode("tail-cell").Elements![3]);
nativeTableEditor.LoadDocumentFromString(clippedTableBreakXml.Replace(">-100<", ">-60<"), "xml");
var fullyClippedLetter = nativeTableEditor.GetWriterElementProperties(NativeTableNode("tail-cell").Elements![2]);
Assert(partlyClippedLetter is { Text: "E", OwnerPageIndex: 0, OwnerLastPageIndex: 1, TopInOwnerPage: 372.25 } &&
       partlyClippedMarker is { Text: "\n", OwnerPageIndex: 0, OwnerLastPageIndex: 1, TopInOwnerPage: 372.25 } &&
       fullyClippedLetter is { Text: "E", OwnerPageIndex: 1, OwnerLastPageIndex: 1, Width: > 0 } &&
       Math.Abs(fullyClippedLetter.TopInOwnerPage - 304.25) < 0.001 &&
       nativeTableEditor.CurrentLayout.Pages.SelectMany(page => page.Commands)
           .All(command => command.Kind != RenderCommandKind.DrawText || command.Text != "E"),
    "固定行高下的裁剪字符仍能查询原字宽、排版位置和跨页归属，画布仍按行高裁剪");

var clippedEmptyCellDocument = XDocument.Parse(clippedTableBreakXml.Replace(">-100<", ">-40<"));
var clippedEmptyColumns = clippedEmptyCellDocument.Descendants("Columns").Single();
clippedEmptyColumns.Elements().Single().SetElementValue("Width", 400);
clippedEmptyColumns.Add(new XElement("Element", new XAttribute(nativeFieldXsi + "type", "XTextTableColumn"),
    new XElement("Width", 200)));
clippedEmptyCellDocument.Descendants("Element").Single(element => (string?)element.Element("ID") == "tail-cell")
    .AddAfterSelf(new XElement("Element", new XAttribute(nativeFieldXsi + "type", "XTextTableCell"), new XElement("ID", "clipped-empty-cell")));
nativeTableEditor.LoadDocumentFromString(clippedEmptyCellDocument.ToString(), "xml");
var clippedEmptyCell = NativeTableNode("clipped-empty-cell");
var clippedEmptyMarker = nativeTableEditor.GetWriterElementProperties(clippedEmptyCell.Elements!.Single());
Assert(nativeTableEditor.CurrentLayout.PageCount == 2 && clippedEmptyCell is { OwnerPageIndex: 0, OwnerLastPageIndex: 0 } &&
       clippedEmptyMarker is { Text: "\n", OwnerPageIndex: 0, OwnerLastPageIndex: 1, LeftInOwnerPage: 700, TopInOwnerPage: 306.25 },
    "行高不足时空单元格的隐式段落标记可跨页查询，单元格边框仍留在原页");

var cellPageBreakDocument = XDocument.Parse(nativeTableTailXml);
var pageBreakColumns = cellPageBreakDocument.Descendants("Columns").Single();
pageBreakColumns.Elements().Single().SetElementValue("Width", 400);
pageBreakColumns.Add(new XElement("Element", new XAttribute(nativeFieldXsi + "type", "XTextTableColumn"),
    new XElement("Width", 200)));
var cellContainingPageBreak = cellPageBreakDocument.Descendants("Element").Single(element => (string?)element.Element("ID") == "tail-cell");
var cellPageBreakContents = cellContainingPageBreak.Element("XElements")!;
cellPageBreakContents.Elements().ElementAt(1).SetAttributeValue(nativeFieldXsi + "type", "XPageBreak");
cellContainingPageBreak.AddAfterSelf(new XElement("Element", new XAttribute(nativeFieldXsi + "type", "XTextTableCell"),
    new XElement("ID", "parallel-break-cell"), new XElement("XElements", new XElement("Element",
        new XAttribute(nativeFieldXsi + "type", "XString"), new XElement("Text", "F")))));
nativeTableEditor.LoadDocumentFromString(cellPageBreakDocument.ToString(), "xml");
var splitCell = NativeTableNode("tail-cell");
var splitCellBreak = nativeTableEditor.GetWriterElementProperties(splitCell.Elements![1]);
var splitCellText = nativeTableEditor.GetWriterElementProperties(splitCell.Elements[2]);
var textAfterCellBreakTable = nativeTableEditor.CurrentLayout.Pages[1].Commands.Single(command =>
    command is { Kind: RenderCommandKind.DrawText, Text: "O" });
Assert(nativeTableEditor.CurrentLayout.PageCount == 2 && splitCell is { OwnerPageIndex: 0, OwnerLastPageIndex: 1 } &&
       Math.Abs(splitCell.Height - 182) < 0.001 && splitCellBreak is { OwnerPageIndex: 1, OwnerLastPageIndex: 1 } &&
       Math.Abs(splitCellBreak.TopInOwnerPage - 300.125) < 0.001 &&
       splitCellText is { Text: "E", OwnerPageIndex: 1 } && Math.Abs(splitCellText.TopInOwnerPage - 353.25) < 0.001 &&
       Math.Abs(textAfterCellBreakTable.Y * 3.125 - 424.125) < 0.001,
    "单元格内部显式分页保留实际换页和续页坐标，逻辑行高仅累加内容和分页符");

var fixedCellBreakDocument = new XDocument(cellPageBreakDocument);
var fixedCellBreakRow = fixedCellBreakDocument.Descendants("Element")
    .Single(element => (string?)element.Attribute(nativeFieldXsi + "type") == "XTextTableRow");
fixedCellBreakRow.AddFirst(new XElement("SpecifyHeight", -100));
nativeTableEditor.LoadDocumentFromString(fixedCellBreakDocument.ToString(), "xml");
var fixedCellWithBreak = NativeTableNode("tail-cell");
var fixedCellClippedText = nativeTableEditor.GetWriterElementProperties(fixedCellWithBreak.Elements![2]);
var textAfterFixedPageBreak = nativeTableEditor.CurrentLayout.Pages[1].Commands.Single(command =>
    command is { Kind: RenderCommandKind.DrawText, Text: "O" });
Assert(nativeTableEditor.CurrentLayout.PageCount == 2 && fixedCellWithBreak is { OwnerPageIndex: 0, OwnerLastPageIndex: 1 } &&
       Math.Abs(fixedCellWithBreak.Height - 100) < 0.001 && fixedCellClippedText is { Text: "E", OwnerPageIndex: 1 } &&
       Math.Abs(fixedCellClippedText.TopInOwnerPage - 353.25) < 0.001 && Math.Abs(textAfterFixedPageBreak.Y * 3.125 - 342.125) < 0.001 &&
       nativeTableEditor.CurrentLayout.Pages[1].Commands.All(command => command is not { Kind: RenderCommandKind.DrawText, Text: "E" }),
    "固定行高按显式分页分配，超出行尾的续页文字保留查询位置并单独裁剪绘制");

var doubleFixedCellBreakDocument = new XDocument(fixedCellBreakDocument);
doubleFixedCellBreakDocument.Descendants("Element").Single(element => (string?)element.Attribute(nativeFieldXsi + "type") == "XPageBreak")
    .AddAfterSelf(new XElement("Element", new XAttribute(nativeFieldXsi + "type", "XPageBreak")));
nativeTableEditor.LoadDocumentFromString(doubleFixedCellBreakDocument.ToString(), "xml");
var fixedCellWithTwoBreaks = NativeTableNode("tail-cell");
var twicePagedText = nativeTableEditor.GetWriterElementProperties(fixedCellWithTwoBreaks.Elements![^2]);
var doubleFixedBreakBody = nativeTableEditor.GetElementHandlesById(null).Select(nativeTableEditor.GetWriterElementProperties)
    .Single(node => node is { Elements.Length: 4, OwnerPageIndex: 0 } && node.Text?.EndsWith("\nO", StringComparison.Ordinal) == true)!;
Assert(nativeTableEditor.CurrentLayout.PageCount == 3 && fixedCellWithTwoBreaks.OwnerLastPageIndex == 1 &&
       twicePagedText is { Text: "E", OwnerPageIndex: 2 } && Math.Abs(twicePagedText.TopInOwnerPage - 353.25) < 0.001 &&
       Math.Abs(doubleFixedBreakBody.Height - 174) < 0.001,
    "固定行高之外的显式分页保留续页查询，正文逻辑高度不重复计入只用于查询的页面");

fixedCellBreakRow.Element("SpecifyHeight")!.Remove();
fixedCellBreakRow.AddFirst(new XElement("CanSplitByPageLine", false));
nativeTableEditor.LoadDocumentFromString(fixedCellBreakDocument.ToString(), "xml");
var nonSplittingCell = NativeTableNode("tail-cell");
var forcedBreakInNonSplittingCell = nativeTableEditor.GetWriterElementProperties(nonSplittingCell.Elements![1]);
Assert(nativeTableEditor.CurrentLayout.PageCount == 2 && Math.Abs(nonSplittingCell.Height - 182) < 0.001 &&
       forcedBreakInNonSplittingCell is { OwnerPageIndex: 1, OwnerLastPageIndex: 1 } &&
       Math.Abs(forcedBreakInNonSplittingCell.TopInOwnerPage - 300.125) < 0.001,
    "关闭自动拆行时仍执行单元格内的显式分页符");

cellPageBreakContents.Elements().First().Remove();
nativeTableEditor.LoadDocumentFromString(cellPageBreakDocument.ToString(), "xml");
var leadingBreakCell = NativeTableNode("tail-cell");
var leadingCellPageBreak = nativeTableEditor.GetWriterElementProperties(leadingBreakCell.Elements![0]);
var parallelCellText = nativeTableEditor.GetWriterElementProperties(NativeTableNode("parallel-break-cell").Elements![0]);
Assert(nativeTableEditor.CurrentLayout.PageCount == 2 && Math.Abs(leadingBreakCell.Height - 116) < 0.001 &&
       leadingCellPageBreak is { OwnerPageIndex: 0, OwnerLastPageIndex: 1, TopInOwnerPage: 303.125 } &&
       parallelCellText is { Text: "F", OwnerPageIndex: 0, OwnerLastPageIndex: 1 },
    "单元格行首分页符跨页，同行其他单元格的文字按首页实际使用高度查询末页");

var narrowLeadingCellBreak = new XDocument(cellPageBreakDocument);
narrowLeadingCellBreak.Root!.AddFirst(new XElement("PageSettings",
    new XElement("PaperKind", "Custom"), new XElement("PaperWidth", 450), new XElement("PaperHeight", 237),
    new XElement("LeftMargin", 100), new XElement("RightMargin", 100), new XElement("TopMargin", 100), new XElement("BottomMargin", 100),
    new XElement("HeaderDistance", 50), new XElement("FooterDistance", 50)));
var narrowCellBreakTable = narrowLeadingCellBreak.Descendants("Element")
    .Single(element => (string?)element.Attribute(nativeFieldXsi + "type") == "XTextTable");
narrowCellBreakTable.AddBeforeSelf(new XElement("Element", new XAttribute(nativeFieldXsi + "type", "XString"), new XElement("Text", "X")),
    new XElement("Element", new XAttribute(nativeFieldXsi + "type", "XParagraphFlag")));
nativeTableEditor.LoadDocumentFromString(narrowLeadingCellBreak.ToString(), "xml");
var narrowLeadingBreakCell = NativeTableNode("tail-cell");
var narrowLeadingBreakMark = nativeTableEditor.GetWriterElementProperties(narrowLeadingBreakCell.Elements![0]);
var narrowParallelText = nativeTableEditor.GetWriterElementProperties(NativeTableNode("parallel-break-cell").Elements![0]);
Assert(nativeTableEditor.CurrentLayout.PageCount == 4 && narrowLeadingBreakCell is { OwnerPageIndex: 1, OwnerLastPageIndex: 2 } &&
       Math.Abs(narrowLeadingBreakCell.Height - 116) < 0.001 && narrowLeadingBreakMark is { OwnerPageIndex: 1 } &&
       Math.Abs(narrowLeadingBreakMark.TopInOwnerPage - 300.125) < 0.001 &&
       narrowParallelText is { Text: "F", OwnerPageIndex: 2, OwnerLastPageIndex: 2 } &&
       Math.Abs(narrowParallelText.TopInOwnerPage - 303.125) < 0.001,
    "表前已有正文时行首分页符移到续页，页首正文空间不足时同行的起笔同步移到后一页");

cellContainingPageBreak.SetAttributeValue("StyleIndex", 0);
cellPageBreakDocument.Root!.AddFirst(new XElement("ContentStyles",
    new XElement("Default", new XElement("FontName", "宋体"), new XElement("FontSize", 12)),
    new XElement("Styles", new XElement("Style", new XAttribute("Index", 0), new XElement("PaddingTop", 24)))));
nativeTableEditor.LoadDocumentFromString(cellPageBreakDocument.ToString(), "xml");
var paddedLeadingCell = NativeTableNode("tail-cell");
var paddedContinuation = nativeTableEditor.GetWriterElementProperties(paddedLeadingCell.Elements![1]);
var paddedParallel = nativeTableEditor.GetWriterElementProperties(NativeTableNode("parallel-break-cell").Elements![0]);
Assert(Math.Abs(paddedLeadingCell.Height - 140) < 0.001 &&
       paddedContinuation is { Text: "E", OwnerPageIndex: 1 } && Math.Abs(paddedContinuation.TopInOwnerPage - 330.25) < 0.001 &&
       paddedParallel is { Text: "F", OwnerPageIndex: 0, OwnerLastPageIndex: 1 },
    "行首分页后的单元格保留顶部内边距，文档只累计一次内边距");

const string signedHeightTableXml = """
    <XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
      <ContentStyles><Default><FontName>Times New Roman</FontName><FontSize>12</FontSize></Default></ContentStyles>
      <XElements><Element xsi:type="XTextBody"><XElements><Element xsi:type="XTextTable">
        <Columns><Element xsi:type="XTextTableColumn"><Width>850</Width></Element></Columns>
        <XElements>
          <Element xsi:type="XTextTableRow"><ID>exact-row</ID><SpecifyHeight>-30</SpecifyHeight><XElements>
            <Element xsi:type="XTextTableCell"><XElements>
              <Element xsi:type="XString" ID="partly-shown"><Text>Short</Text></Element><Element xsi:type="XParagraphFlag" />
              <Element xsi:type="XString" ID="content-below-fixed-row"><Text>Hidden</Text></Element><Element xsi:type="XParagraphFlag" />
            </XElements></Element>
          </XElements></Element>
          <Element xsi:type="XTextTableRow"><ID>minimum-row</ID><SpecifyHeight>30</SpecifyHeight><XElements>
            <Element xsi:type="XTextTableCell"><XElements>
              <Element xsi:type="XString" ID="following-signed-row"><Text>Following</Text></Element><Element xsi:type="XParagraphFlag" />
            </XElements></Element>
          </XElements></Element>
        </XElements>
      </Element></XElements></Element></XElements>
    </XTextDocument>
    """;
var signedHeightEditor = new EmrEditorInstance("native-signed-row-height");
signedHeightEditor.LoadDocumentFromString(signedHeightTableXml, "xml");
var clippedPage = signedHeightEditor.CurrentLayout.Pages.Single();
var partlyShown = clippedPage.Commands.Single(command => command.ElementId == "partly-shown" && command.Kind == RenderCommandKind.DrawText);
var clippedSvg = new ChartQuillSvgCanvasSurface();
clippedSvg.BeginPage(clippedPage.Width, clippedPage.Height);
foreach (var command in clippedPage.Commands) clippedSvg.ExecuteCommand(command);
clippedSvg.EndPage();
bool signedRowLayout = Math.Abs(partlyShown.ClipBottom.GetValueOrDefault() - 106.6) < 0.02 &&
    clippedSvg.GetSvg().Contains("clip-path=\"url(#row-clip-0)\"") &&
    clippedPage.Commands.All(command => command.ElementId != "content-below-fixed-row") &&
    clippedPage.HitBoxes.All(hit => hit.ElementId != "content-below-fixed-row") &&
    signedHeightEditor.FindElementById("minimum-row") is { LayoutHeight: > 21 and < 21.2 };
string signedHeightSaved = signedHeightEditor.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.Xml });
Assert(signedRowLayout && signedHeightSaved.Contains("<SpecifyHeight>-30</SpecifyHeight>") &&
       signedHeightEditor.LoadDocumentFromString(signedHeightSaved, "xml") &&
       signedHeightEditor.FindElementById("exact-row") is { LayoutHeight: > 9.5 and < 9.7 } &&
       signedHeightEditor.FindElementById("content-below-fixed-row") is XString { Text: "Hidden" },
    "负行高仅影响排版和命中，保留原始 XML 和被裁剪内容，正行高仍是最小高度");

signedHeightEditor.LoadDocumentFromString(signedHeightTableXml.Replace(">-30<", ">-3500<"), "xml");
Assert(signedHeightEditor.CurrentLayout.PageCount == 2 &&
       signedHeightEditor.FindElementById("exact-row") is { OwnerPageIndex: 0, OwnerLastPageIndex: 1 } &&
       signedHeightEditor.FindElementById("minimum-row") is { OwnerPageIndex: 1 },
    "超高的固定表格行按指定高度跨页，后续行留在正确页");

var cellSelectionDocument = XDocument.Parse(signedHeightTableXml);
var selectionTableXml = cellSelectionDocument.Descendants("Element").Single(e =>
    (string?)e.Attribute(nativeFieldXsi + "type") == "XTextTable");
selectionTableXml.Element("Columns")!.Add(new XElement(selectionTableXml.Element("Columns")!.Elements().Single()));
string[] selectableValues = ["Alpha", "Bravo", "Charlie", "Delta", "Echo", "Foxtrot"];
var tableRows = selectableValues.Select((value, i) => new XElement("Element", new XAttribute(nativeFieldXsi + "type", "XTextTableCell"),
    new XElement("XElements", new XElement("Element", new XAttribute(nativeFieldXsi + "type", "XString"),
        new XAttribute("ID", $"selectable-{i}"), new XElement("Text", value)))))
    .Chunk(2).Select(cells => new XElement("Element", new XAttribute(nativeFieldXsi + "type", "XTextTableRow"), new XElement("XElements", cells)));
selectionTableXml.Element("XElements")!.ReplaceNodes(tableRows);
var tableSelectionEditor = new EmrEditorInstance("native-table-selection");
tableSelectionEditor.LoadDocumentFromString(cellSelectionDocument.ToString(), "xml");

bool SelectFixtureCells(int first, int last)
{
    var a = tableSelectionEditor.CurrentLayout.Pages[0].HitBoxes.Single(hit => hit.ElementId == $"selectable-{first}");
    var b = tableSelectionEditor.CurrentLayout.Pages[0].HitBoxes.Single(hit => hit.ElementId == $"selectable-{last}");
    return tableSelectionEditor.SelectRangeByPoints(0, a.X + 3, a.Y + 5, b.X + 3, b.Y + 5);
}

bool rectangleCleared = SelectFixtureCells(3, 0) && tableSelectionEditor.SelectedText == "Alpha   Bravo\nCharlie   Delta" &&
    tableSelectionEditor.CurrentLayout.Pages[0].Commands.Count(command => command.Kind == RenderCommandKind.DrawSelectionHighlight) == 4 &&
    tableSelectionEditor.HandleEditorKey("Delete") && tableSelectionEditor.FindElementById("selectable-3") is null &&
    tableSelectionEditor.FindElementById("selectable-4") is XString { Text: "Echo" } &&
    tableSelectionEditor.Document.DescendantsAndSelf().OfType<XTextTableRow>().Count() == 3 && tableSelectionEditor.Undo();
bool columnReplaced = SelectFixtureCells(1, 3) && tableSelectionEditor.SelectedText == "Bravo\nDelta" &&
    tableSelectionEditor.InsertTextAtCaret("Tag") &&
    tableSelectionEditor.Document.DescendantsAndSelf().OfType<XTextTable>().Single().Rows[0].Cells[1].GetPlainText().TrimEnd() == "Tag" &&
    tableSelectionEditor.Undo();
bool completeRowRemoved = SelectFixtureCells(0, 1) && tableSelectionEditor.HandleEditorKey("Backspace") &&
    tableSelectionEditor.Document.DescendantsAndSelf().OfType<XTextTableRow>().Count() == 2 && tableSelectionEditor.Undo();
bool completeTableRemoved = SelectFixtureCells(1, 4) && tableSelectionEditor.HandleEditorKey("Delete") &&
    !tableSelectionEditor.Document.DescendantsAndSelf().OfType<XTextTable>().Any();
Assert(rectangleCleared && columnReplaced && completeRowRemoved && completeTableRemoved,
    "原版表格跨格选区按矩形复制、删除、替换与撤销，整行退格保留其余行");

foreach (var row in selectionTableXml.Element("XElements")!.Elements()) row.AddFirst(new XElement("SpecifyHeight", -2500));
tableSelectionEditor.LoadDocumentFromString(cellSelectionDocument.ToString(), "xml");
var acrossPageHits = tableSelectionEditor.CurrentLayout.Pages.SelectMany(page => page.HitBoxes).ToArray();
var acrossPageStart = acrossPageHits.Single(hit => hit.ElementId == "selectable-1");
var acrossPageEnd = acrossPageHits.Single(hit => hit.ElementId == "selectable-4");
Assert(acrossPageEnd.PageIndex > acrossPageStart.PageIndex &&
       tableSelectionEditor.SelectRangeByPoints(acrossPageEnd.PageIndex, acrossPageStart.X + 3, acrossPageStart.Y + 4,
           acrossPageEnd.X + 3, acrossPageEnd.Y + 4, acrossPageStart.PageIndex) &&
       tableSelectionEditor.SelectedText == "Alpha   Bravo\nCharlie   Delta\nEcho   Foxtrot" &&
       tableSelectionEditor.CurrentLayout.Pages.All(page => page.Commands.Any(command => command.Kind == RenderCommandKind.DrawSelectionHighlight)),
    "跨页拖选使用起止点各自的页码，在跨页表格内保持同一选区");

var mixedSelectionDoc = new XDocument(cellSelectionDocument);
mixedSelectionDoc.Descendants("SpecifyHeight").Remove();
var mixedTableNode = mixedSelectionDoc.Descendants("Element").Single(node => (string?)node.Attribute(nativeFieldXsi + "type") == "XTextTable");
XElement MixedField(string id, string text) => new("Element", new XAttribute(nativeFieldXsi + "type", "XInputField"),
    new XElement("ID", id), new XElement("Text", text));
XElement MixedParagraph() => new("Element", new XAttribute(nativeFieldXsi + "type", "XParagraphFlag"));
mixedTableNode.AddBeforeSelf(MixedField("body-before", "Before"), MixedParagraph());
mixedTableNode.AddAfterSelf(MixedParagraph(), MixedField("body-after", "After"), MixedParagraph());
var mixedEditor = new EmrEditorInstance("native-text-table-selection");
string mixedSelectionXml = mixedSelectionDoc.ToString();

bool SelectMixed(string first, double firstOffset, string last, double lastOffset)
{
    var hits = mixedEditor.CurrentLayout.Pages.SelectMany(page => page.HitBoxes).ToArray();
    var a = hits.First(hit => hit.ElementId == first && hit.TextSlice is not null);
    var b = hits.First(hit => hit.ElementId == last && hit.TextSlice is not null);
    return mixedEditor.SelectRangeByPoints(b.PageIndex, a.X + firstOffset, a.Y + 5, b.X + lastOffset, b.Y + 5, a.PageIndex);
}

mixedEditor.LoadDocumentFromString(mixedSelectionXml, "xml");
bool forwardMetadata = SelectMixed("selectable-2", 4, "body-after", 12) && mixedEditor.SelectionLength == 30 &&
    mixedEditor.GetWriterSelectionState() is { Length: 31, StartPosition.X: > 96, StartPosition.Y: > 97 };
bool reverseMetadata = SelectMixed("body-after", 12, "selectable-2", 4) && mixedEditor.SelectionLength == 29 &&
    mixedEditor.GetWriterSelectionState() is { Length: -30, StartPosition.X: 96, StartPosition.Y: > 97 };
bool rectangleMetadata = SelectMixed("selectable-3", 4, "selectable-1", 4) && mixedEditor.SelectedText == "Bravo\nDelta" &&
    mixedEditor.GetWriterSelectionState() is { Length: -12, Text: "Bravo\nDelta" };
bool fullFieldMarker = SelectMixed("selectable-2", 4, "body-after", 42) && mixedEditor.SelectionLength == 33 &&
    mixedEditor.GetWriterSelectionState().Length == 35 && SelectMixed("body-after", 42, "selectable-2", 4) &&
    mixedEditor.GetWriterSelectionState().Length == -35;
bool allMetadata = mixedEditor.SelectAll() && mixedEditor.GetWriterSelectionState().Length == -mixedEditor.SelectedText.Length - 4;
mixedEditor.SetCaretAndSelection("body-before", 2);
Assert(forwardMetadata && reverseMetadata && rectangleMetadata && fullFieldMarker && allMetadata &&
       mixedEditor.GetWriterSelectionState() is { Length: 0, Text: "" },
    "兼容选区返回拖动方向、字段边界和坐标，内部编辑仍使用纯文本范围");
bool mixedPrefixDeleted = SelectMixed("body-before", 11, "selectable-2", 4) &&
    mixedEditor.SelectedText == "efore\nAlpha\nBravo\nCharlie\nDelta\n" && mixedEditor.HandleEditorKey("Delete") &&
    mixedEditor.FindInputFieldById("body-before")?.Text == "B" &&
    mixedEditor.Document.DescendantsAndSelf().OfType<XTextTable>().Single().Rows.Count == 1 &&
    mixedEditor.FindElementById("selectable-4") is XString { Text: "Echo" } && mixedEditor.Undo();
bool mixedPrefixReplaced = SelectMixed("selectable-0", 4, "body-before", 11) &&
    mixedEditor.SelectedText == "efore\nAlpha\nBravo\n" && mixedEditor.InsertTextAtCaret("Tag") &&
    mixedEditor.FindInputFieldById("body-before")?.Text == "B" &&
    mixedEditor.Document.DescendantsAndSelf().OfType<XTextTable>().Single().Rows[0].Cells[0].GetPlainText() == "TagCharlie" && mixedEditor.Undo();
bool mixedSuffixReplaced = SelectMixed("selectable-2", 4, "body-after", 12) &&
    mixedEditor.SelectedText == "Charlie\nDelta\nEcho\nFoxtrot\n\nAf" && mixedEditor.InsertTextAtCaret("Tag") &&
    mixedEditor.FindInputFieldById("body-after")?.Text == "Tagter" &&
    mixedEditor.Document.DescendantsAndSelf().OfType<XTextTable>().Single().Rows.Count == 1 && mixedEditor.Undo() &&
    SelectMixed("body-after", 12, "selectable-4", 4) && mixedEditor.SelectedText == "Echo\nFoxtrot\n\nA";
bool mixedWholeTableReplaced = SelectMixed("body-before", 11, "selectable-4", 4) && mixedEditor.InsertTextAtCaret("Tag") &&
    !mixedEditor.Document.DescendantsAndSelf().OfType<XTextTable>().Any() &&
    mixedEditor.Document.Body!.Elements[1] is XString { Text: "Tag" };
Assert(mixedPrefixDeleted && mixedPrefixReplaced && mixedSuffixReplaced && mixedWholeTableReplaced,
    "混合拖选按整行和部分正文删除，正反向替换落在原版对应的单元格或正文");

mixedTableNode.Element("XElements")!.Elements().First().AddFirst(new XElement("ContentReadonly", true));
mixedEditor.LoadDocumentFromString(mixedSelectionDoc.ToString(), "xml");
Assert(SelectMixed("body-before", 11, "selectable-2", 4) && !mixedEditor.HandleEditorKey("Delete") &&
       mixedEditor.FindInputFieldById("body-before")?.Text == "Before" && mixedEditor.Document.DescendantsAndSelf().OfType<XTextTableRow>().Count() == 3,
    "混合选区里的只读表格行阻止整次删除，正文及行数据均保留");

mixedEditor.LoadDocumentFromString(mixedSelectionXml, "xml");
var selectionFragmentEditor = new EmrEditorInstance("native-selection-fragment");
bool copiedMixed = SelectMixed("body-before", 11, "selectable-2", 4) &&
    selectionFragmentEditor.LoadDocumentFromString(mixedEditor.DocumentSelection("XML"), "xml") &&
    selectionFragmentEditor.FindInputFieldById("body-before")?.Text == "efore" &&
    selectionFragmentEditor.FindInputFieldById("body-after") is null &&
    selectionFragmentEditor.Document.DescendantsAndSelf().OfType<XTextTableRow>().Count() == 2 &&
    mixedEditor.DocumentSelection("HTML").Contains("<table>") && mixedEditor.FindInputFieldById("body-before")?.Text == "Before";
bool copiedColumn = SelectMixed("selectable-1", 4, "selectable-3", 4) &&
    selectionFragmentEditor.LoadDocumentFromString(mixedEditor.DocumentSelection("XML"), "xml") &&
    selectionFragmentEditor.Document.DescendantsAndSelf().OfType<XTextTable>().Single().Columns.Count == 1 &&
    selectionFragmentEditor.FindElementById("selectable-1") is XString { Text: "Bravo" } &&
    selectionFragmentEditor.FindElementById("selectable-3") is XString { Text: "Delta" } &&
    selectionFragmentEditor.FindElementById("selectable-0") is null && selectionFragmentEditor.FindElementById("selectable-5") is null;
Assert(copiedMixed && copiedColumn,
    "选区 XML 可重开为输入域和所选行列，HTML 保留表格结构，导出不修改原文档");

string selectedNativeJson = mixedEditor.DocumentSelection("JSON");
using var selectedNativeDocument = JsonDocument.Parse(selectedNativeJson);
Assert(selectedNativeDocument.RootElement.GetProperty("Type").GetString() == "DCDocument2022" &&
       selectionFragmentEditor.LoadDocumentFromString(selectedNativeJson, "json") &&
       selectionFragmentEditor.Document.DescendantsAndSelf().OfType<XTextTable>().Single() is { Columns.Count: 1, Rows.Count: 2 } &&
       selectionFragmentEditor.FindElementById("selectable-1") is XString { Text: "Bravo" } &&
       selectionFragmentEditor.FindElementById("selectable-0") is null,
    "都昌 JSON 选区保留实际选中列及行，重开后仍能定位文字");

const string nativeJsonFixture = """
    {
      "Type":"DCDocument2022", "DocumentContentVersion":4, "EditorVersionString":"1.0.0.0",
      "FileName":"synthetic.json", "Attributes":[{"Name":"Fixture","Value":"Native JSON"}],
      "PageSettings":{"LeftMargin":73,"Landscape":true},
      "ContentStyles":{"Default":{"FontName":"Times New Roman","FontSize":12},"Styles":[{"Index":0,"FontName":"Arial","FontSize":14,"Bold":true,"GridLineType":"ExtentToBottom"}]},
      "Elements":[{"Type":"Header","Elements":[{"Type":"Text","Text":"Header"}]},
        {"Type":"Body","Elements":[
          {"Type":"InputField","ID":"json-value","StyleIndex":0,"InnerValue":"01","StartBorderText":"[","EndBorderText":"]",
            "FieldSettings":{"EditStyle":"DropdownList","ListSource":{"Items":[{"Text":"First","Value":"01"},{"Text":"Second","Value":"02"}]}},
            "ValidateStyle":{"Required":true,"CheckMinValue":true,"MinValue":1,"CheckMaxValue":true,"MaxValue":42},
            "Elements":[{"Type":"Text","Text":"First"}]},
          {"Type":"Table","Columns":[{"Width":450}],"Rows":[{"ID":"json-row","HeaderStyle":true,"SpecifyHeight":-120,
            "Cells":[{"StyleIndex":0,"GridLine":{"GridSpanInCM":0.6,"Visible":true},"Elements":[{"Type":"Text","Text":"Cell"},{"Type":"PFlag"}]}]}]},
          {"Type":"RadioBox","ID":"json-radio","Name":"group","Caption":"Option","CheckedValue":"3","Checked":true},
          {"Type":"SubDocument","ID":"json-note","ContentReadonly":"True","NewPage":true,
            "Elements":[{"Type":"Text","Text":"Note"},{"Type":"LineBreak"},{"Type":"Text","Text":"Tail"}]}
        ]},{"Type":"Footer","Elements":[{"Type":"PageInfo","Width":100,"Height":54.89258,"AutoHeight":true,"FormatString":"Page [%PageIndex%]"}]}]
    }
    """;
var jsonCompatibilityEditor = new EmrEditorInstance("dcwriter-json-round-trip");
bool nativeJsonLoaded = jsonCompatibilityEditor.LoadDocumentFromString(nativeJsonFixture, "json");
string nativeJsonSaved = jsonCompatibilityEditor.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.DcWriterJson });
using var nativeJsonDocument = JsonDocument.Parse(nativeJsonSaved);
var jsonBody = nativeJsonDocument.RootElement.GetProperty("Elements").EnumerateArray().Single(element => element.GetProperty("Type").GetString() == "Body");
var jsonTable = jsonBody.GetProperty("Elements").EnumerateArray().Single(element => element.GetProperty("Type").GetString() == "Table");
var jsonValidation = jsonBody.GetProperty("Elements").EnumerateArray().Single(element => element.GetProperty("Type").GetString() == "InputField").GetProperty("ValidateStyle");
var jsonField = jsonCompatibilityEditor.FindInputFieldById("json-value");
Assert(nativeJsonLoaded && nativeJsonDocument.RootElement.GetProperty("Type").GetString() == "DCDocument2022" &&
       Math.Abs(nativeJsonDocument.RootElement.GetProperty("PageSettings").GetProperty("LeftMargin").GetDouble() - 73) < 0.01 &&
       nativeJsonDocument.RootElement.GetProperty("Attributes")[0].GetProperty("Value").GetString() == "Native JSON" &&
       jsonCompatibilityEditor.Document.FileName == "synthetic.json" && jsonCompatibilityEditor.Document.GetStyle(0).Bold &&
       jsonField is { InnerValue: "01", Text: "First", ListItems.Count: 2, ValidateStyle: { Required: true, CheckMinValue: 1, CheckMaxValue: 42 } } &&
       jsonValidation.GetProperty("CheckMinValue").GetBoolean() && jsonValidation.GetProperty("MinValue").GetDouble() == 1 &&
       jsonValidation.GetProperty("CheckMaxValue").GetBoolean() && jsonValidation.GetProperty("MaxValue").GetDouble() == 42 &&
       jsonTable.GetProperty("Rows")[0].GetProperty("SpecifyHeight").GetDouble() == -120 &&
       jsonCompatibilityEditor.FindElementById("json-radio") is XTextCheckBoxElement { GroupName: "group", Checked: true } &&
       jsonCompatibilityEditor.FindElementById("json-note") is XTextSubDocumentElement { NewPage: true, ContentReadonly: true } &&
       jsonCompatibilityEditor.LoadDocumentFromString(nativeJsonSaved, "json") && jsonCompatibilityEditor.FindInputFieldById("json-value")?.InnerValue == "01",
    "都昌 JSON 文档往返保留页面、样式、字典编码、数值校验、固定行高、单选组和病程结构");

const string nativeTextExportXml = """
    <XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"><XElements>
      <Element xsi:type="XTextHeader"><XElements><Element xsi:type="XString"><Text>Header!</Text></Element></XElements></Element>
      <Element xsi:type="XTextBody"><XElements>
        <Element xsi:type="XString"><Text>Lead</Text></Element><Element xsi:type="XParagraphFlag" />
        <Element xsi:type="XTextTable"><Columns><Element xsi:type="XTextTableColumn"><Width>630</Width></Element>
          <Element xsi:type="XTextTableColumn"><Width>630</Width></Element></Columns><XElements>
          <Element xsi:type="XTextTableRow"><XElements><Element xsi:type="XTextTableCell"><XElements>
            <Element xsi:type="XString"><Text>A</Text></Element><Element xsi:type="XLineBreak" />
            <Element xsi:type="XString"><Text>B</Text></Element><Element xsi:type="XParagraphFlag" /><Element xsi:type="XParagraphFlag" />
          </XElements></Element><Element xsi:type="XTextTableCell" /></XElements></Element>
          <Element xsi:type="XTextTableRow"><XElements><Element xsi:type="XTextTableCell"><XElements>
            <Element xsi:type="XString"><Text>C</Text></Element></XElements></Element><Element xsi:type="XTextTableCell"><XElements>
            <Element xsi:type="XString"><Text>D</Text></Element></XElements></Element></XElements></Element>
        </XElements></Element><Element xsi:type="XParagraphFlag" />
        <Element xsi:type="XInputField"><ID>decorated</ID><LabelText>L:</LabelText><UnitText>kg</UnitText><StartBorderText>[</StartBorderText><EndBorderText>]</EndBorderText>
          <XElements><Element xsi:type="XString"><Text>V</Text></Element></XElements></Element>
        <Element xsi:type="XInputField"><BackgroundText>Ph</BackgroundText></Element><Element xsi:type="XPageBreak" />
        <Element xsi:type="XString"><Text>Tail</Text></Element><Element xsi:type="XParagraphFlag" />
      </XElements></Element>
      <Element xsi:type="XTextFooter"><XElements><Element xsi:type="XString"><Text>Footer!</Text></Element></XElements></Element>
    </XElements></XTextDocument>
    """;
var nativeTextEditor = new EmrEditorInstance("dcwriter-text-export");
nativeTextEditor.LoadDocumentFromString(nativeTextExportXml, "xml");
string nativeTextSummary = "Lead\n\nA\nB\n   \nC D \n[L:Vkg]PhTail";
string nativeTextDownload = "Header!\n\nLead\nA\nB\n   \nC D \nL:VkgTail\n\nFooter!\n";
var nativeSummaryXml = XDocument.Parse(nativeTextEditor.SaveDocumentToString()).Root?.Element("BodyText")?.Value;
using var nativeSummaryJson = JsonDocument.Parse(nativeTextEditor.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.DcWriterJson }));
string nativePlain = nativeTextEditor.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.DcWriterText });
string nativePlainWithoutLabels = nativeTextEditor.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.DcWriterText, IncludeLabelUnitText = false });
Assert(nativeSummaryXml == nativeTextSummary && nativeSummaryJson.RootElement.GetProperty("BodyText").GetString() == nativeTextSummary &&
       nativePlain == nativeTextDownload && nativePlainWithoutLabels == nativeTextDownload.Replace("L:Vkg", "V", StringComparison.Ordinal),
    "都昌 XML/JSON 正文摘要与纯文本分别导出表格空格、输入域界符、占位符及页眉页脚");

const string nativeTraceSummaryXml = """
    <XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" EditorVersionString="1.0.0.0">
      <UserHistories><History><ID>demo</ID><Name>Test Reviewer</Name><SavedTime>2020-01-01T00:00:00Z</SavedTime><PermissionLevel>2</PermissionLevel></History></UserHistories>
      <ContentStyles><Styles><Style Index="0"><CreatorIndex>0</CreatorIndex></Style>
        <Style Index="1"><DeleterIndex>0</DeleterIndex></Style></Styles></ContentStyles>
      <XElements><Element xsi:type="XTextBody"><XElements>
        <Element xsi:type="XString" StyleIndex="0"><Text>New</Text></Element>
        <Element xsi:type="XString" StyleIndex="1"><Text>Dropped</Text></Element>
        <Element xsi:type="XParagraphFlag" StyleIndex="1" />
        <Element xsi:type="XInputField" StyleIndex="1"><ID>drop-field</ID><Text>Old field</Text></Element>
        <Element xsi:type="XInputField"><ID>keep-field</ID><XElements><Element xsi:type="XString"><Text>Kept</Text></Element>
          <Element xsi:type="XString" StyleIndex="1"><Text>Old field suffix</Text></Element></XElements></Element>
      </XElements></Element></XElements>
    </XTextDocument>
    """;
nativeTextEditor.LoadDocumentFromString(nativeTraceSummaryXml, "xml");
var retainedTrace = XDocument.Parse(nativeTextEditor.SaveDocumentToString());
string traceJson = nativeTextEditor.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.DcWriterJson });
using var traceJsonTree = JsonDocument.Parse(traceJson);
Assert(retainedTrace.Root?.Element("BodyText")?.Value == "NewKept" && retainedTrace.Descendants("DeleterIndex").Single().Value == "0" &&
       retainedTrace.Descendants("Text").Any(el => el.Value == "Dropped") &&
       traceJsonTree.RootElement.GetProperty("UserHistories")[0].GetProperty("Name").GetString() == "Test Reviewer" &&
       traceJsonTree.RootElement.GetProperty("UserHistories")[0].GetProperty("PermissionLevel").GetInt32() == 2 &&
       traceJsonTree.RootElement.GetProperty("ContentStyles").GetProperty("Styles")[0].GetProperty("CreatorIndex").GetInt32() == 0 &&
       nativeTextEditor.LoadDocumentFromString(traceJson, "json") && nativeTextEditor.FindElementById("drop-field") is not null &&
       nativeTextEditor.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.DcWriterText }) == "NewKept\n",
    "修订样式与作者历史随结构化病历保留，XML/JSON 摘要和纯文本省略删除标记内容");

var nativeTraceView = new EmrEditorInstance("dcwriter-native-trace-view");
nativeTraceView.LoadDocumentFromString(nativeTraceSummaryXml, "xml");
bool startsInComplexView = nativeTraceView.InComplexViewMode() &&
    nativeTraceView.CurrentLayout.Pages[0].Commands.Any(command => command.Text == "Dropped");
nativeTraceView.ExecuteCommand("CleanViewMode", false, null);
var cleanTracePage = nativeTraceView.CurrentLayout.Pages[0];
Assert(startsInComplexView && !nativeTraceView.InComplexViewMode() &&
       cleanTracePage.Commands.Any(command => command.Text == "Kept") &&
       cleanTracePage.Commands.All(command => command.Text is not ("Dropped" or "Old field" or "Old field suffix")) &&
       cleanTracePage.HitBoxes.All(hit => hit.ElementId != "drop-field") &&
       nativeTraceView.FindElementById("drop-field") is { OwnerPageIndex: -1 } && !nativeTraceView.FocusElementById("drop-field"),
    "清洁视图隐藏原版删除样式标记的文字和输入域，并清除隐藏页坐标及点击区域");

bool editRetainedField = nativeTraceView.FocusElementById("keep-field") && nativeTraceView.CaretCharOffset == 4 &&
    nativeTraceView.InsertTextAtCaret("!") && nativeTraceView.FindInputFieldById("keep-field")?.Text == "Kept!";
var editedTrace = XDocument.Parse(nativeTraceView.SaveDocumentToString());
bool preservesDeletedSuffix = editedTrace.Descendants("Text").Any(text => text.Value == "Old field suffix" &&
    text.Parent?.Attribute("StyleIndex")?.Value == "1");
bool undoInCleanView = nativeTraceView.Undo() && !nativeTraceView.InComplexViewMode() &&
    nativeTraceView.FindInputFieldById("keep-field")?.Text == "Kept";
nativeTraceView.ExecuteCommand("ComplexViewMode", false, null);
Assert(editRetainedField && preservesDeletedSuffix && undoInCleanView && nativeTraceView.InComplexViewMode() &&
       nativeTraceView.CurrentLayout.Pages[0].Commands.Any(command => command.Text == "Old field suffix"),
    "编辑保留文字时跳过原版删除修订，撤销保留清洁视图，切回留痕后可见原修订");

bool replacedNativeTraceValue = nativeTraceView.SetElementInnerValueStringById("keep-field", "02", "Replacement");
var replacedTrace = XDocument.Parse(nativeTraceView.SaveDocumentToString());
Assert(replacedNativeTraceValue && nativeTraceView.FindInputFieldById("keep-field") is { Text: "Replacement", InnerValue: "02" } &&
       replacedTrace.Descendants("Text").Any(text => text.Value == "Old field suffix" && text.Parent?.Attribute("StyleIndex")?.Value == "1") &&
       replacedTrace.Root?.Element("BodyText")?.Value == "NewReplacement",
    "通过字段 API 更换编码及显示文字时，保留已导入的历史删除修订");

nativeTraceView.LoadDocumentFromString(nativeTraceSummaryXml, "xml");
nativeTraceView.UserLoginByUserLoginInfo("synthetic-reviewer", "Synthetic Reviewer", 2, enableRevisionTrack: true);
nativeTraceView.SetElementInnerValueStringById("keep-field", "02", "Replacement");
var newlyTrackedTrace = XDocument.Parse(nativeTraceView.SaveDocumentToString());
using var newlyTrackedJson = JsonDocument.Parse(nativeTraceView.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.DcWriterJson }));
Assert(nativeTraceView.InComplexViewMode() && newlyTrackedTrace.Root?.Element("BodyText")?.Value == "NewReplacement" &&
       newlyTrackedJson.RootElement.GetProperty("BodyText").GetString() == "NewReplacement" &&
       nativeTraceView.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.DcWriterText }) == "NewReplacement\n" &&
       newlyTrackedTrace.Descendants("IsDeletedTrack").Any(node => node.Value == "true"),
    "留痕视图的都昌 XML、JSON 摘要及 TXT 仅含当前有效文字，XML 节点保留编辑器新增的修订");

var traceAuthors = newlyTrackedTrace.Root?.Element("UserHistories")?.Elements("History").ToArray() ?? [];
int newTraceAuthor = Array.FindIndex(traceAuthors, author => author.Element("ID")?.Value == "synthetic-reviewer");
var exportedTraceStyles = newlyTrackedTrace.Root!.Element("ContentStyles")!.Element("Styles")!.Elements("Style").ToArray();
var removedRunStyle = newlyTrackedTrace.Descendants("IsDeletedTrack").Single().Parent?.Attribute("StyleIndex")?.Value;
string authorIndex = newTraceAuthor.ToString(System.Globalization.CultureInfo.InvariantCulture);
var trackedTraceReopen = new EmrEditorInstance("native-trace-reopen");
trackedTraceReopen.LoadDocumentFromString(newlyTrackedTrace.ToString(), "xml");
var reexportedTrace = XDocument.Parse(trackedTraceReopen.SaveDocumentToString());
Assert(newTraceAuthor == 1 && traceAuthors[newTraceAuthor].Element("PermissionLevel")?.Value == "2" &&
       exportedTraceStyles.Any(style => style.Attribute("Index")?.Value == removedRunStyle && style.Element("DeleterIndex")?.Value == authorIndex) &&
       exportedTraceStyles.Any(style => style.Element("CreatorIndex")?.Value == authorIndex) &&
       reexportedTrace.Descendants("History").Count() == traceAuthors.Length && reexportedTrace.Descendants("Style").Count() == exportedTraceStyles.Length &&
       trackedTraceReopen.FindInputFieldById("keep-field")?.Text == "Replacement",
    "导出时为自研新增修订生成都昌能解析的作者和样式引用，重开保存时复用原引用");

Assert(nativeTraceView.FindInputFieldById("keep-field")?.Elements.OfType<XString>().Select(run => (run.Text, run.IsDeletedTrack))
           .SequenceEqual(new[] { ("Replacement", false), ("Kept", true), ("Old field suffix", true) }) == true,
    "都昌字段 API 留痕按整值替换，保留新值、旧有效值和既有删除记录的顺序");

var formattedTraceFixture = XDocument.Parse(nativeTraceSummaryXml);
var formattedFieldChildren = formattedTraceFixture.Descendants("Element")
    .Single(element => element.Element("ID")?.Value == "keep-field").Element("XElements")!;
var firstFormattedRun = formattedFieldChildren.Elements().First();
XNamespace xsiTrace = "http://www.w3.org/2001/XMLSchema-instance";
firstFormattedRun.SetAttributeValue("StyleIndex", 0);
firstFormattedRun.AddAfterSelf(
    new XElement("Element", new XAttribute(xsiTrace + "type", "XLineBreak")),
    new XElement("Element", new XAttribute(xsiTrace + "type", "XString"), new XElement("Text", "Two")));
var multilineTrace = new EmrEditorInstance("dcwriter-native-multiline-trace");
multilineTrace.LoadDocumentFromString(formattedTraceFixture.ToString(), "xml");
multilineTrace.UserLoginByUserLoginInfo("first-reviewer", "First Reviewer", 3);
multilineTrace.ExecuteCommand("CleanViewMode", false, null);
multilineTrace.SetElementInnerValueStringById("keep-field", "20", "One\r\nNew");
multilineTrace.SetElementInnerValueStringById("keep-field", "22", "One\nNew");
var multiTraceField = multilineTrace.FindInputFieldById("keep-field")!;
bool tracksMultiline = multiTraceField is { Text: "One\nNew", InnerValue: "22" } &&
    multiTraceField.Elements[1] is XParagraphFlag && multiTraceField.Elements.OfType<XParagraphFlag>().Count() == 1 &&
    multiTraceField.Elements.OfType<XTextLineBreakElement>().Single().Revisions.Single() is { Type: RevisionType.Delete, UserId: "first-reviewer" };
multilineTrace.UserLoginByUserLoginInfo("second-reviewer", "Second Reviewer", 2);
multilineTrace.SetElementInnerValueStringById("keep-field", "30", "Final");
int undoCountBeforeRepeatedValue = multilineTrace.CanUndoCount;
multilineTrace.SetElementInnerValueStringById("keep-field", "30", "Final");
bool repeatedValueSkippedUndo = multilineTrace.CanUndoCount == undoCountBeforeRepeatedValue;
var secondTraceRun = multiTraceField.Elements.OfType<XString>().Single(run => run.Text == "One");
string multiTraceJson = multilineTrace.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.DcWriterJson });
using var multiTraceJsonTree = JsonDocument.Parse(multiTraceJson);
bool authorsRetained = secondTraceRun.Revisions.Select(revision => (revision.UserId, revision.Type)).SequenceEqual(
    new[] { ("first-reviewer", RevisionType.Insert), ("second-reviewer", RevisionType.Delete) });
Assert(tracksMultiline && authorsRetained && repeatedValueSkippedUndo && multiTraceJsonTree.RootElement.GetProperty("BodyText").GetString() == "NewFinal" &&
       multilineTrace.Undo() && multilineTrace.FindInputFieldById("keep-field") is { Text: "One\nNew", InnerValue: "22" },
    "字段整值替换保留换行和前后两位作者，重复写入不额外占用一次撤销");

multilineTrace.ClearUndo();
bool clearsBothHistories = multilineTrace.Modified && !multilineTrace.Undo() && !multilineTrace.Redo();
multilineTrace.SetElementInnerValueStringById("keep-field", "40", "Next");
Assert(clearsBothHistories && multilineTrace.Undo() && multilineTrace.Modified &&
       multilineTrace.FindInputFieldById("keep-field") is { Text: "One\nNew", InnerValue: "22" },
    "清空撤销与重做历史保留当前文档，后续撤销恢复原值并维持已有修改状态");

var jsonGridLine = jsonTable.GetProperty("Rows")[0].GetProperty("Cells")[0].GetProperty("GridLine");
var jsonFooter = nativeJsonDocument.RootElement.GetProperty("Elements").EnumerateArray().Single(element => element.GetProperty("Type").GetString() == "Footer");
var jsonPageInfo = jsonFooter.GetProperty("Elements")[0];
var jsonStyle = nativeJsonDocument.RootElement.GetProperty("ContentStyles").GetProperty("Styles")[0];
var gridLineXml = XDocument.Parse(jsonCompatibilityEditor.SaveDocumentToString());
Assert(jsonGridLine.GetProperty("GridSpanInCM").GetDouble() == 0.6 && jsonGridLine.GetProperty("Visible").GetBoolean() &&
       jsonStyle.GetProperty("GridLineType").GetString() == "ExtentToBottom" && jsonPageInfo.GetProperty("AutoHeight").GetBoolean() &&
       jsonPageInfo.GetProperty("Width").GetDouble() == 100 && jsonPageInfo.GetProperty("Height").GetDouble() == 54.89258 &&
       gridLineXml.Descendants("GridSpanInCM").Single().Value == "0.6" && gridLineXml.Descendants("GridLineType").Single().Value == "ExtentToBottom" &&
       gridLineXml.Descendants("AutoHeight").Single().Value == "true",
    "长表格和护理记录的网格与页码尺寸可随 XML 和都昌 JSON 往返");

const string ruledCellXml = """
    <XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"><ContentStyles><Default>
      <FontName>Times New Roman</FontName><FontSize>12</FontSize></Default><Styles>
        <Style Index="0"><FontName>Times New Roman</FontName><FontSize>12</FontSize><GridLineType>ExtentToBottom</GridLineType></Style>
      </Styles></ContentStyles>
      <XElements><Element xsi:type="XTextBody"><XElements><Element xsi:type="XTextTable">
        <Columns><Element xsi:type="XTextTableColumn"><Width>500</Width></Element></Columns><XElements>
          <Element xsi:type="XTextTableRow"><ID>ruled-fixed</ID><SpecifyHeight>-200</SpecifyHeight><XElements>
            <Element xsi:type="XTextTableCell"><ID>ruled-cell</ID><GridLine><Visible>true</Visible><GridSpanInCM>0.3</GridSpanInCM></GridLine>
              <XElements><Element xsi:type="XParagraphFlag" /></XElements>
            </Element></XElements></Element>
          <Element xsi:type="XTextTableRow"><ID>ruled-auto</ID><XElements>
            <Element xsi:type="XTextTableCell"><ID>ruled-auto-cell</ID><GridLine><Visible>true</Visible><GridSpanInCM>0.4</GridSpanInCM></GridLine>
              <XElements><Element xsi:type="XString"><Text>First</Text></Element><Element xsi:type="XParagraphFlag" />
                <Element xsi:type="XString"><Text>Second</Text></Element><Element xsi:type="XParagraphFlag" /></XElements>
            </Element></XElements></Element>
          <Element xsi:type="XTextTableRow"><SpecifyHeight>-200</SpecifyHeight><XElements>
            <Element xsi:type="XTextTableCell" StyleIndex="0"><ID>ruled-style</ID><XElements>
              <Element xsi:type="XParagraphFlag" />
            </XElements></Element></XElements></Element>
          <Element xsi:type="XTextTableRow"><SpecifyHeight>-248</SpecifyHeight><XElements>
            <Element xsi:type="XTextTableCell" StyleIndex="0"><ID>ruled-style-boundary</ID><XElements>
              <Element xsi:type="XParagraphFlag" />
            </XElements></Element></XElements></Element>
        </XElements>
      </Element></XElements></Element></XElements>
    </XTextDocument>
    """;
jsonCompatibilityEditor.LoadDocumentFromString(ruledCellXml, "xml");
var ruledPage = jsonCompatibilityEditor.CurrentLayout.Pages[0];
var fixedRules = ruledPage.Commands.Where(command => command is { Kind: RenderCommandKind.DrawLine, ElementId: "ruled-cell" }).OrderBy(command => command.Y).ToArray();
var autoRules = ruledPage.Commands.Where(command => command is { Kind: RenderCommandKind.DrawLine, ElementId: "ruled-auto-cell" }).ToArray();
var styledRules = ruledPage.Commands.Where(command => command is { Kind: RenderCommandKind.DrawLine, ElementId: "ruled-style" }).ToArray();
int boundaryRules = ruledPage.Commands.Count(command => command is { Kind: RenderCommandKind.DrawLine, ElementId: "ruled-style-boundary" });
double fixedRuledTop = ruledPage.Commands.Single(command => command is { Kind: RenderCommandKind.StrokeRect, ElementId: "ruled-cell" }).Y;
double autoRuledHeight = ruledPage.Commands.Single(command => command is { Kind: RenderCommandKind.StrokeRect, ElementId: "ruled-auto-cell" }).Height;
Assert(fixedRules.Length == 4 && fixedRules[0].Color == "rgba(0, 0, 0, 0.2)" && fixedRules.Skip(1).All(line => line.Color == "#000000") &&
       Math.Abs(fixedRules[1].Y - fixedRuledTop - 22.68) < 0.01 && autoRules.Length == 2 &&
       Math.Abs(autoRuledHeight - 60.47) < 0.01 && styledRules.Length == 2 && boundaryRules == 3 && Math.Abs(styledRules[1].Y - styledRules[0].Y - 21.12) < 0.01,
    "网格单元格用厘米间距确定行高、主线和分隔线，并给底边留出空间");

var continuedGridXml = XDocument.Parse(ruledCellXml);
var continuedGridRows = continuedGridXml.Descendants("Element").Where(node => (string?)node.Attribute(nativeFieldXsi + "type") == "XTextTableRow").ToArray();
continuedGridRows[0].Element("SpecifyHeight")!.Value = "-7000";
continuedGridRows[0].Descendants("GridSpanInCM").Single().Value = "0.6";
foreach (var row in continuedGridRows.Skip(1)) row.Remove();
jsonCompatibilityEditor.LoadDocumentFromString(continuedGridXml.ToString(), "xml");
var continuationRules = jsonCompatibilityEditor.CurrentLayout.Pages.Select(page => page.Commands
    .Where(command => command is { Kind: RenderCommandKind.DrawLine, ElementId: "ruled-cell" }).ToArray()).ToArray();
Assert(continuationRules.Select(lines => lines.Length).SequenceEqual([40, 41, 16]) &&
       Math.Abs(continuationRules[1][0].Y - 97) < 0.01 && Math.Abs(continuationRules[2][0].Y - 97) < 0.01,
    "带网格的超高固定行在空白续页从页顶重新连续绘线");

const string pageLabelXml = """
    <XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
      <ContentStyles><Default><FontName>Times New Roman</FontName><FontSize>12</FontSize></Default></ContentStyles>
      <XElements>
        <Element xsi:type="XTextHeader"><XElements>
          <Element xsi:type="XTextLabelElement"><ID>page-label</ID><Width>500</Width><Height>100</Height>
            <Text>Default label</Text><AutoSize>false</AutoSize><Alignment>MiddleLeft</Alignment><PageTexts>
              <PageText><Text>Alpha</Text></PageText><PageText><PageIndex>1</PageIndex><Text>Beta</Text></PageText>
            </PageTexts><ContactAction>TableRow</ContactAction>
          </Element>
          <Element xsi:type="XString" ID="label-tail"><Text>Marker</Text></Element><Element xsi:type="XParagraphFlag" />
        </XElements></Element>
        <Element xsi:type="XTextBody"><XElements>
          <Element xsi:type="XString"><Text>Page one</Text></Element><Element xsi:type="XPageBreak" />
          <Element xsi:type="XString"><Text>Page two</Text></Element><Element xsi:type="XPageBreak" />
          <Element xsi:type="XString"><Text>Page three</Text></Element>
        </XElements></Element>
      </XElements>
    </XTextDocument>
    """;
var labelEditor = new EmrEditorInstance("native-page-label");
labelEditor.LoadDocumentFromString(pageLabelXml, "xml");
var labelPositions = labelEditor.CurrentLayout.Pages.Select(page => page.Commands.Single(command => command.ElementId == "page-label")).ToArray();
var firstLabelTail = labelEditor.CurrentLayout.Pages[0].Commands.Single(command => command.ElementId == "label-tail" && command.Kind == RenderCommandKind.DrawText);
string labelJsonSaved = labelEditor.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.DcWriterJson });
Assert(labelPositions.Select(command => command.Text).SequenceEqual(["Alpha", "Beta", "Beta"]) &&
       Math.Abs(firstLabelTail.X - labelPositions[0].ClipLeft!.Value - 160) < 0.01 &&
       labelJsonSaved.Contains("\"ContactAction\":\"TableRow\"") && labelEditor.LoadDocumentFromString(labelJsonSaved, "json") &&
       labelEditor.CurrentLayout.Pages[2].Commands.Any(command => command is { ElementId: "page-label", Text: "Beta" }),
    "页眉标签保留原版尺寸和每页文本，未显式赋值的续页沿用最近文本，JSON 重开保持标签");

var dynamicLabelFixture = XDocument.Parse(pageLabelXml);
var dynamicLabelElement = dynamicLabelFixture.Descendants("Element").Single(el => el.Element("ID")?.Value == "page-label");
dynamicLabelElement.Add(new XElement("AttributeNameForContactAction", "ward"), new XElement("LinkTextForContactAction", " / "));
var dynamicBody = dynamicLabelFixture.Descendants("Element").Single(el => el.Attribute(nativeFieldXsi + "type")?.Value == "XTextBody").Element("XElements")!;
dynamicBody.RemoveNodes();
var wardRows = Enumerable.Range(0, 26).Select(index => new XElement("Element", new XAttribute(nativeFieldXsi + "type", "XTextTableRow"),
    new XElement("SpecifyHeight", -290), new XElement("Attributes", new XElement("Attribute", new XElement("Name", "ward"),
        new XElement("Value", index < 6 ? "East" : index < 14 ? "West" : index < 21 ? "North" : "South"))),
    new XElement("XElements", new XElement("Element", new XAttribute(nativeFieldXsi + "type", "XTextTableCell"),
        new XElement("XElements", new XElement("Element", new XAttribute(nativeFieldXsi + "type", "XString"), new XElement("Text", "Record " + index)),
            new XElement("Element", new XAttribute(nativeFieldXsi + "type", "XParagraphFlag")))))));
dynamicBody.Add(new XElement("Element", new XAttribute(nativeFieldXsi + "type", "XTextTable"),
    new XElement("Columns", new XElement("Element", new XAttribute(nativeFieldXsi + "type", "XTextTableColumn"), new XElement("Width", 1000))),
    new XElement("XElements", wardRows)), new XElement("Element", new XAttribute(nativeFieldXsi + "type", "XPageBreak")),
    new XElement("Element", new XAttribute(nativeFieldXsi + "type", "XString"), new XElement("Text", "After table")));
labelEditor.LoadDocumentFromString(dynamicLabelFixture.ToString(), "xml");
string[] labelPageValues = ["East / West", "West / North", "North / South", "North / South"];
string[] renderedDynamicLabels = labelEditor.CurrentLayout.Pages.Select(page => page.Commands.Single(command => command.ElementId == "page-label").Text!).ToArray();
string dynamicLabelJson = labelEditor.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.DcWriterJson });
bool dynamicLabelsReopened = labelEditor.LoadDocumentFromString(dynamicLabelJson, "json") &&
    labelEditor.CurrentLayout.Pages.Select(page => page.Commands.Single(command => command.ElementId == "page-label").Text).SequenceEqual(labelPageValues);
dynamicLabelElement.Element("AttributeNameForContactAction")!.Value = "WARD";
labelEditor.LoadDocumentFromString(dynamicLabelFixture.ToString(), "xml");
Assert(renderedDynamicLabels.SequenceEqual(labelPageValues) && dynamicLabelsReopened &&
       XDocument.Parse(labelEditor.SaveDocumentToString()).Descendants("PageTexts").Any() == false &&
       labelEditor.CurrentLayout.Pages.All(page => page.Commands.Any(command => command is { ElementId: "page-label", Text: "Default label" })),
    "页眉从当前页表格行属性生成文本，刷新旧值、匹配名称大小写并在后续空页沿用上页");

const string labelWrapXml = """
    <XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"><ContentStyles><Default>
      <FontName>Times New Roman</FontName><FontSize>12</FontSize></Default></ContentStyles>
      <XElements><Element xsi:type="XTextBody"><XElements>
        <Element xsi:type="XTextLabelElement"><ID>wrapped</ID><Width>185</Width><Height>245</Height><AutoSize>false</AutoSize>
          <Alignment>TopLeft</Alignment><Text>Alpha bravo charlie delta</Text></Element><Element xsi:type="XParagraphFlag" />
        <Element xsi:type="XTextLabelElement"><ID>single</ID><Width>95</Width><Height>80</Height><AutoSize>false</AutoSize>
          <Multiline>false</Multiline><Alignment>TopLeft</Alignment><Text>WWWWWW</Text></Element><Element xsi:type="XParagraphFlag" />
        <Element xsi:type="XTextLabelElement"><ID>auto-lines</ID><Alignment>TopLeft</Alignment><Text>Alpha
    Bravo
    Charlie</Text><Multiline>false</Multiline></Element><Element xsi:type="XParagraphFlag" />
      </XElements></Element></XElements>
    </XTextDocument>
    """;
labelEditor.LoadDocumentFromString(labelWrapXml, "xml");
var wrapPage = labelEditor.CurrentLayout.Pages[0];
var wrappedLabel = wrapPage.Commands.Where(command => command.ElementId == "wrapped").ToArray();
var singleLabel = wrapPage.Commands.Single(command => command.ElementId == "single");
var autoLabel = wrapPage.Commands.Single(command => command.ElementId == "auto-lines");
var labelSvg = new ChartQuillSvgCanvasSurface();
labelSvg.BeginPage(wrapPage.Width, wrapPage.Height);
labelSvg.ExecuteCommand(singleLabel);
labelSvg.EndPage();
Assert(wrappedLabel.Select(command => command.Text).SequenceEqual(["Alpha ", "bravo ", "charlie ", "delta"]) &&
       Math.Abs(wrappedLabel[1].Y - wrappedLabel[0].Y - 18.4) < 0.01 && wrappedLabel[0].TextBaselineOffset == 14 &&
       singleLabel is { Text: "WWWWWW", TextMaxWidth: 34 } && Math.Abs((singleLabel.ClipRight - singleLabel.ClipLeft)!.Value - 30.4) < 0.01 &&
       Math.Abs(singleLabel.ClipBottom!.Value - singleLabel.Y - 25.6) < 0.01 &&
       Math.Abs((autoLabel.ClipRight - autoLabel.ClipLeft)!.Value - 125.3) < 0.1 &&
       labelSvg.GetSvg().Contains("textLength=\"34\"", StringComparison.Ordinal),
    "多行标签按框宽折行，单行标签保留全文并裁切，自适应标签保持一行高度");

const string breakNoteXml = """
    <XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"><XElements><Element xsi:type="XTextBody"><XElements>
      <Element xsi:type="XString" ID="before-break-note"><Text>Before</Text></Element><Element xsi:type="XPageBreak" />
      <Element xsi:type="XTextSubDocument"><ID>break-note</ID><NewPage>true</NewPage><XElements>
        <Element xsi:type="XString" ID="inside-break-note"><Text>Note</Text></Element><Element xsi:type="XParagraphFlag" />
      </XElements></Element>
    </XElements></Element></XElements></XTextDocument>
    """;
labelEditor.LoadDocumentFromString(breakNoteXml, "xml");
bool independentBreaks = labelEditor.CurrentLayout.PageCount == 3 &&
    labelEditor.FindElementById("inside-break-note")?.OwnerPageIndex == 2;
labelEditor.LoadDocumentFromString(breakNoteXml.Replace("""<Element xsi:type="XString" ID="before-break-note"><Text>Before</Text></Element>""", ""), "xml");
Assert(independentBreaks && labelEditor.CurrentLayout.PageCount == 2 &&
       labelEditor.FindElementById("inside-break-note")?.OwnerPageIndex == 1,
    "已有正文后的手动分页与病程强制换页各自保留，文档开头的换页不重复");

var tableParagraphEditor = new EmrEditorInstance("table-paragraph-spacing");
var tableParagraphXml = XDocument.Parse(nativeTableXml);
var tableBody = tableParagraphXml.Root!.Element("XElements")!.Element("Element")!.Element("XElements")!;
tableBody.Add(new XElement("Element", new XAttribute(nativeFieldXsi + "type", "XString"),
    new XAttribute("ID", "table-tail"), new XElement("Text", "AFTER")));
var tail = tableBody.Elements().Last();
double tailYWithoutMarker = TailPosition(tableParagraphEditor, tableParagraphXml.ToString());
tail.AddBeforeSelf(new XElement("Element", new XAttribute(nativeFieldXsi + "type", "XParagraphFlag")));
double tailYWithMarker = TailPosition(tableParagraphEditor, tableParagraphXml.ToString());
tail.AddBeforeSelf(new XElement("Element", new XAttribute(nativeFieldXsi + "type", "XParagraphFlag")));
double tailYWithBlankLine = TailPosition(tableParagraphEditor, tableParagraphXml.ToString());
string serializedTableParagraph = tableParagraphEditor.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.Xml });
double reopenedTailY = TailPosition(tableParagraphEditor, serializedTableParagraph);
Assert(Math.Abs(tailYWithoutMarker - tailYWithMarker) < 0.01 &&
       Math.Abs(tailYWithBlankLine - tailYWithMarker - 21.12) < 0.25 &&
       Math.Abs(reopenedTailY - tailYWithBlankLine) < 0.01 &&
       tableParagraphEditor.Document.Body!.Elements.OfType<XParagraphFlag>().Count() == 2,
    "原版表格的首个段落标记结束表格所在行，第二个标记产生空行，两个标记均可往返");

static double TailPosition(EmrEditorInstance editor, string xml)
{
    editor.LoadDocumentFromString(xml, "xml");
    return editor.CurrentLayout.Pages.SelectMany(page => page.HitBoxes).Single(hit => hit.ElementId == "table-tail").Y;
}

var legacyTableDoc = XDocument.Parse(nativeTableXml);
legacyTableDoc.Root!.SetAttributeValue("EditorVersionString", XTextDocument.DefaultEditorVersion);
legacyTableDoc.Descendants("SpecifyHeight").Remove();
var legacyTableLoaded = nativeTableEditor.LoadDocumentFromString(legacyTableDoc.ToString(), "xml");
var legacyTableExport = nativeTableEditor.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.Xml });
var legacyTableReopened = nativeTableEditor.LoadDocumentFromString(legacyTableExport, "xml");
var legacyPage = nativeTableEditor.CurrentLayout.Pages[0];
var legacyColumns = legacyPage.Commands.Where(c => c.Kind == RenderCommandKind.StrokeRect &&
                                                   c.ElementId is "automatic-left" or "automatic-right").ToArray();
Assert(legacyTableLoaded && legacyTableReopened && legacyColumns.Length == 2 && legacyColumns[0].Height == 120 &&
       Math.Abs(legacyColumns.Sum(c => c.Width) - (legacyPage.Width - nativeTableEditor.Document.PageSettings.LeftMargin - nativeTableEditor.Document.PageSettings.RightMargin)) < 0.01,
    "旧版自研表格重开后保留像素行高和相对列宽");

var pageTableDoc = XDocument.Parse(nativeTableXml);
var bodyXml = pageTableDoc.Root!.Element("XElements")!.Element("Element")!.Element("XElements")!;
XNamespace tableXsi = "http://www.w3.org/2001/XMLSchema-instance";
bodyXml.AddFirst(Enumerable.Range(0, 34).SelectMany(_ => new[]
{
    new XElement("Element", new XAttribute(tableXsi + "type", "XString"), new XElement("Text", "Synthetic table preface")),
    new XElement("Element", new XAttribute(tableXsi + "type", "XParagraphFlag"))
}));
pageTableDoc.Descendants("SpecifyHeight").First().Value = "1200";
var pageTableLoaded = nativeTableEditor.LoadDocumentFromString(pageTableDoc.ToString(), "xml");
var nativeTablePages = nativeTableEditor.CurrentLayout.Pages;
Assert(pageTableLoaded && nativeTablePages.Count == 2 &&
       nativeTablePages.All(page => page.Commands.Any(c => c is { Kind: RenderCommandKind.StrokeRect, ElementId: "automatic-left" })) &&
       nativeTablePages[1].Commands.Any(c => c is { Kind: RenderCommandKind.DrawText, ElementId: "plain-cell-text" }) &&
       nativeTablePages[1].HitBoxes.All(hit => hit.ElementId != "plain-cell-text") &&
       nativeTablePages[1].Commands.Single(c => c is { Kind: RenderCommandKind.StrokeRect, ElementId: "fixed-medium" }).Y >=
       nativeTablePages[1].Commands.Single(c => c is { Kind: RenderCommandKind.StrokeRect, ElementId: "automatic-left" }).Y + 21,
    "原版表格的首个标题行在续页绘制并占位，重复显示不产生第二个编辑目标");

string ContinuedTableXml(bool canSplit, int lines)
{
    var doc = new XDocument(pageTableDoc);
    var tableXml = doc.Descendants("Element").Single(element => (string?)element.Attribute(tableXsi + "type") == "XTextTable");
    tableXml.Element("Columns")!.ReplaceNodes(Enumerable.Range(0, 2).Select(_ =>
        Element("XTextTableColumn", new XElement("Width", 850))));
    tableXml.Element("XElements")!.ReplaceNodes(Element("XTextTableRow", new XElement("ID", "continuing-row"),
        new XElement("CanSplitByPageLine", canSplit), new XElement("XElements", new[] { "left", "right" }.Select(column =>
            Element("XTextTableCell", new XElement("ID", $"continuing-{column}"),
                new XElement("XElements", Enumerable.Range(1, lines).SelectMany(index => new[]
                {
                    Element("XInputField", new XElement("ID", $"{column}-{index}"), new XElement("Text", $"Line {index}")),
                    Element("XParagraphFlag")
                })))))));
    return doc.ToString();

    XElement Element(string type, params object[] content) =>
        new("Element", new XAttribute(tableXsi + "type", type), content);
}

var splitTableXml = ContinuedTableXml(canSplit: true, lines: 18);
var splitTableLoaded = nativeTableEditor.LoadDocumentFromString(splitTableXml, "xml");
var splitPages = nativeTableEditor.CurrentLayout.Pages;
var continuedFieldHit = splitPages.ElementAtOrDefault(1)?.HitBoxes.LastOrDefault(h => h.ElementId == "right-18");
var continuedField = nativeTableEditor.GetElementProperties("right-18");
var splitRow = nativeTableEditor.FindElementById("continuing-row");
var continuedHitIsEditable = continuedFieldHit is not null &&
    PageLayoutEngine.HitTestCharacter(nativeTableEditor.CurrentLayout, 1, continuedFieldHit.X + 1, continuedFieldHit.Y + 1).Box?.ElementId == "right-18";
nativeTableEditor.SetCaretAndSelection("right-18", "Line 18".Length);
var caretOnContinuation = nativeTableEditor.CurrentLayout.Caret?.PageIndex == 1;
var editedContinuation = nativeTableEditor.InsertTextAtCaret("!");
var continuedXml = nativeTableEditor.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.Xml });
Assert(splitTableLoaded && splitPages.Count == 2 && splitRow is { OwnerPageIndex: 0, OwnerLastPageIndex: 1 } &&
       splitPages[0].HitBoxes.Any(h => h.ElementId == "left-6") && splitPages[0].HitBoxes.Any(h => h.ElementId == "right-6") &&
       splitPages[1].HitBoxes.Any(h => h.ElementId == "left-12") && continuedField is { OwnerPageIndex: 1 } &&
       splitPages.All(p => p.Commands.Count(c => c.Kind == RenderCommandKind.StrokeRect &&
                                                 c.ElementId is "continuing-left" or "continuing-right") == 2) &&
       continuedHitIsEditable && caretOnContinuation && editedContinuation &&
       nativeTableEditor.LoadDocumentFromString(continuedXml, "xml") && nativeTableEditor.FindInputFieldById("right-18")?.Text == "Line 18!",
    "跨页表格的两列共用续页，边框、可编辑字段和光标跟随各页位置");

var wholeRowLoaded = nativeTableEditor.LoadDocumentFromString(ContinuedTableXml(canSplit: false, lines: 18), "xml");
var wholeRowMoved = nativeTableEditor.CurrentLayout.PageCount == 2 &&
                    nativeTableEditor.FindElementById("continuing-row") is { OwnerPageIndex: 1, OwnerLastPageIndex: 1 } &&
                    nativeTableEditor.CurrentLayout.Pages[0].HitBoxes.All(h => h.ElementId != "left-1");
var oversizedRowLoaded = nativeTableEditor.LoadDocumentFromString(ContinuedTableXml(canSplit: false, lines: 68), "xml");
var oversizedPages = nativeTableEditor.CurrentLayout.Pages;
Assert(wholeRowLoaded && wholeRowMoved && oversizedRowLoaded && oversizedPages.Count == 3 &&
       nativeTableEditor.FindElementById("continuing-row") is { OwnerPageIndex: 1, OwnerLastPageIndex: 2 } &&
       oversizedPages[1].HitBoxes.Any(h => h.ElementId == "left-1") && oversizedPages[2].HitBoxes.Any(h => h.ElementId == "left-68") &&
       oversizedPages.SelectMany(p => p.HitBoxes).Select(h => h.ElementId).Where(id => id?.StartsWith("left-") == true).Distinct().Count() == 68,
    "禁止拆分的表格行先整体移到空白页，超过整页时仍保留全部续页内容");

const string nativeMergedTableXml = """
    <XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"><XElements>
      <Element xsi:type="XTextBody"><XElements><Element xsi:type="XTextTable"><Columns>
        <Element xsi:type="XTextTableColumn"><Width>200</Width></Element><Element xsi:type="XTextTableColumn"><Width>300</Width></Element><Element xsi:type="XTextTableColumn"><Width>400</Width></Element>
      </Columns><XElements>
        <Element xsi:type="XTextTableRow"><XElements>
          <Element xsi:type="XTextTableCell"><ID>merge-anchor</ID><ColSpan>2</ColSpan><RowSpan>2</RowSpan><XElements><Element xsi:type="XInputField"><ID>anchor-edit</ID><Text>Anchor</Text></Element><Element xsi:type="XParagraphFlag" /></XElements></Element>
          <Element xsi:type="XTextTableCell"><ID>covered-top</ID><XElements><Element xsi:type="XInputField"><ID>top-edit</ID><Text>Preserved upper data</Text></Element></XElements></Element>
          <Element xsi:type="XTextTableCell"><ID>right-top</ID><XElements><Element xsi:type="XInputField"><ID>right-edit</ID><Text>Right</Text></Element></XElements></Element>
        </XElements></Element>
        <Element xsi:type="XTextTableRow"><XElements>
          <Element xsi:type="XTextTableCell"><ID>covered-bottom</ID><XElements><Element xsi:type="XInputField"><ID>bottom-edit</ID><Text>Preserved lower data</Text></Element></XElements></Element>
          <Element xsi:type="XTextTableCell" /><Element xsi:type="XTextTableCell"><ID>right-bottom</ID></Element>
        </XElements></Element>
      </XElements></Element></XElements></Element>
    </XElements></XTextDocument>
    """;
var mergeLoaded = nativeTableEditor.LoadDocumentFromString(nativeMergedTableXml, "xml");
var mergedPage = nativeTableEditor.CurrentLayout.Pages[0];
var mergeBorders = mergedPage.Commands.Where(command => command is { Kind: RenderCommandKind.StrokeRect, ElementId: not null })
    .ToDictionary(command => command.ElementId!);
nativeTableEditor.SetCaretAndSelection("anchor-edit", 0);
var tabPastCovered = nativeTableEditor.HandleEditorKey("Tab") && nativeTableEditor.FocusedElementId == "right-edit";
var mergeExport = nativeTableEditor.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.Xml });
var mergeReopened = nativeTableEditor.LoadDocumentFromString(mergeExport, "xml");
var coveredFieldsRestored = nativeTableEditor.FindInputFieldById("top-edit") is { Text: "Preserved upper data", OwnerPageIndex: -1 } &&
                            nativeTableEditor.FindInputFieldById("bottom-edit") is { Text: "Preserved lower data", OwnerPageIndex: -1 };
Assert(mergeLoaded && mergeBorders.Count == 3 && mergeBorders.TryGetValue("merge-anchor", out var mergedAnchor) &&
       Math.Abs(mergedAnchor.Width - 160) < 0.01 && mergeBorders.TryGetValue("right-top", out var rightTop) &&
       Math.Abs(rightTop.X - mergedAnchor.X - 160) < 0.01 && mergeBorders.TryGetValue("right-bottom", out var rightBottom) &&
       Math.Abs(mergedAnchor.Height - rightTop.Height - rightBottom.Height) < 0.01 &&
       mergedPage.HitBoxes.All(hit => hit.ElementId is not ("top-edit" or "bottom-edit")) && tabPastCovered && mergeReopened && coveredFieldsRestored,
    "原版横纵合并保留占位格原始数据，布局省略其边框、内容命中和键盘焦点");

const string softBreakXml = """
    <XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
      <XElements><Element xsi:type="XTextBody"><XElements>
        <Element xsi:type="XString"><Text>Soft A</Text></Element><Element xsi:type="XLineBreak" />
        <Element xsi:type="XString"><Text>Soft B</Text></Element><Element xsi:type="XTextLineBreakElement" />
        <Element xsi:type="XString"><Text>Soft C</Text></Element><Element xsi:type="XParagraphFlag" />
        <Element xsi:type="XString"><Text>Hard D</Text></Element>
      </XElements></Element></XElements>
    </XTextDocument>
    """;
var breakEditor = new EmrEditorInstance("soft-break");
var breakLoaded = breakEditor.LoadDocumentFromString(softBreakXml, "xml");
var breakXml = breakEditor.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.Xml });
var breakHtml = breakEditor.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.Html });
var breakText = breakEditor.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.Text });
var breakOutput = XDocument.Parse(breakXml);
XNamespace xsi = "http://www.w3.org/2001/XMLSchema-instance";
Assert(breakLoaded && breakEditor.LoadDocumentFromString(breakXml, "xml") && breakEditor.CurrentLayout.PageCount == 1 &&
       breakEditor.CurrentLayout.Pages[0].Commands.Where(c => c is { Kind: RenderCommandKind.DrawText, ElementType: "XString" })
           .Select(c => c.Y).Distinct().Count() == 4 &&
       breakOutput.Descendants("Element").Count(e => e.Attribute(xsi + "type")?.Value == "XLineBreak") == 2 &&
       breakOutput.Root?.Element("BodyText")?.Value == "Soft A\nSoft B\nSoft C\nHard D" &&
       breakText.TrimEnd() == "Soft A\nSoft B\nSoft C\nHard D" &&
       breakHtml.Contains("<p>Soft A<br>Soft B<br>Soft C</p><p>Hard D</p>", StringComparison.Ordinal),
    "软换行重开后保留行界，原版 XML 类型保持为 XLineBreak，HTML 保持原段落");

const string terminalBreakEditXml = """
    <XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"><XElements>
      <Element xsi:type="XTextBody"><XElements>
        <Element xsi:type="XString" ID="terminal-run"><Text>BeforeKey</Text></Element>
      </XElements></Element>
    </XElements></XTextDocument>
    """;
breakEditor.LoadDocumentFromString(terminalBreakEditXml, "xml");
breakEditor.SetCaretAndSelection("terminal-run", "BeforeKey".Length);
var insertedTerminalBreak = breakEditor.HandleEditorKey("ShiftEnter");
var terminalCaret = breakEditor.CurrentLayout.Caret;
var typedAfterTerminalBreak = breakEditor.InsertTextAtCaret("AfterKey");
var typedBody = breakEditor.Document.Body?.GetPlainText();
var undoneTerminalText = breakEditor.Undo();
var restoredTerminalCaret = breakEditor.CurrentLayout.Caret;
var terminalBreakOutput = XDocument.Parse(breakEditor.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.Xml }));
var terminalBreakElements = terminalBreakOutput.Root!.Element("XElements")!.Element("Element")!.Element("XElements")!.Elements();
Assert(insertedTerminalBreak && terminalCaret is { CharOffset: 0 } && typedAfterTerminalBreak &&
       typedBody == "BeforeKey\nAfterKey" && undoneTerminalText && restoredTerminalCaret == terminalCaret &&
       terminalBreakElements.Select(element => (string?)element.Attribute(xsi + "type")).SequenceEqual(["XString", "XLineBreak"]),
    "键盘追加软换行后可在新行输入，撤销恢复光标，公开 XML 只保存文档字符和软换行");

const string editableBreakXml = """
    <XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"><XElements>
      <Element xsi:type="XTextBody"><XElements>
        <Element xsi:type="XString" ID="normal"><Text>Before replace After</Text></Element>
        <Element xsi:type="XTextSubDocumentElement"><Readonly>true</Readonly><XElements>
          <Element xsi:type="XString" ID="locked"><Text>Locked</Text></Element>
        </XElements></Element>
      </XElements></Element>
    </XElements></XTextDocument>
    """;
breakEditor.LoadDocumentFromString(editableBreakXml, "xml");
breakEditor.SetCaretAndSelection("locked", 3);
var lockedBreakRejected = !breakEditor.HandleEditorKey("ShiftEnter");
breakEditor.SetCaretAndSelection("normal", 6, 9);
var insertedBreak = breakEditor.HandleEditorKey("ShiftEnter");
var editedBody = breakEditor.Document.Body?.GetPlainText();
var undoBreak = breakEditor.Undo();
Assert(lockedBreakRejected && insertedBreak && editedBody?.StartsWith("Before\nAfter", StringComparison.Ordinal) == true &&
       undoBreak && breakEditor.Document.Body?.GetPlainText().StartsWith("Before replace After", StringComparison.Ordinal) == true,
    "Shift+Enter 可替换正文选区并撤销，只读子文档禁止插入软换行");

const string nestedFieldSettingsXml = """
    <XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
      <XElements><Element xsi:type="XTextBody"><XElements>
        <Element xsi:type="XInputField"><ID>coded</ID><InnerValue>02</InnerValue>
          <FieldSettings><EditStyle>DropdownList</EditStyle><ListValueFormatString>{0}</ListValueFormatString>
            <ListSource><SourceName>DEMO_CODES</SourceName><Items>
              <Item><Text>甲</Text><Value>01</Value><TextInList>选项甲</TextInList><Group>演示分类</Group></Item>
              <Item><Text>乙</Text><Value>02</Value></Item>
            </Items></ListSource>
          </FieldSettings>
        </Element>
        <Element xsi:type="XInputField"><ID>date</ID><FieldSettings><EditStyle>DateTime</EditStyle></FieldSettings></Element>
        <Element xsi:type="XInputField"><ID>flat</ID><EditStyle>DropdownList</EditStyle><ListItems>
          <Item Text="丙" Value="03" />
        </ListItems></Element>
      </XElements></Element></XElements>
    </XTextDocument>
    """;
var settingsEditor = new EmrEditorInstance("field-settings");
var loadedSettings = settingsEditor.LoadDocumentFromString(nestedFieldSettingsXml, "xml");
var codedField = settingsEditor.FindInputFieldById("coded");
var settingsExport = settingsEditor.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.Xml });
var settingsDocument = XDocument.Parse(settingsExport);
var nestedSettings = settingsDocument.Descendants("FieldSettings").ToArray();
var outerList = nestedSettings.FirstOrDefault()?.Element("ListSource");
var flatList = settingsDocument.Descendants("ListItems").LastOrDefault();
Assert(loadedSettings && codedField?.InnerValue == "02" && codedField.ListSourceName == "DEMO_CODES" &&
       codedField.ListItems is [{ Text: "甲", Value: "01", TextInList: "选项甲", Group: "演示分类" }, { Value: "02" }] &&
       nestedSettings.Length == 2 && nestedSettings[0].Element("ListValueFormatString")?.Value == "{0}" &&
       outerList?.Element("SourceName")?.Value == "DEMO_CODES" && outerList.Element("Items")?.Elements("Item").Count() == 2 &&
       nestedSettings[1].Element("EditStyle")?.Value == "DateTime" && nestedSettings[1].Element("ListSource") is null &&
       flatList?.Element("Item")?.Element("Value")?.Value == "03",
    "嵌套字段设置保持下拉选项、编码、分组及列表来源，扁平配置保持兼容");

settingsEditor.FindInputFieldById("coded")!.CustomAttributes["Purpose"] = "ValueA";
settingsEditor.FindInputFieldById("date")!.CustomAttributes["Category"] = "Secondary";
settingsEditor.FindInputFieldById("flat")!.CustomAttributes["Purpose"] = string.Empty;
Assert(settingsEditor.GetElementsByAttributes(new Dictionary<string, string> { ["Purpose"] = "ValueA", ["Category"] = "Secondary" })
           .Select(field => field.ID).SequenceEqual(new[] { "coded", "date" }) &&
       settingsEditor.GetElementsByAttributes(new Dictionary<string, string> { ["purpose"] = "ValueA" }).Count == 0 &&
       settingsEditor.GetElementsByAttributes(new Dictionary<string, string> { ["Purpose"] = "valuea" }).Count == 0 &&
       settingsEditor.GetElementsByAttributes(new Dictionary<string, string> { ["Missing"] = string.Empty }).Count == 0 &&
       settingsEditor.GetElementsByAttributes(new Dictionary<string, string> { ["Purpose"] = string.Empty }).Single().ID == "flat",
    "都昌字段属性查找匹配任一条件，区分大小写、空值和缺失属性");

settingsEditor.Document.EnsureBody().Elements.Add(new XTextInputFieldElement { ID = "coded", Text = "Second match" });
var duplicateFieldHandles = settingsEditor.GetElementHandlesById("coded");
Assert(duplicateFieldHandles.Count == 2 && duplicateFieldHandles[0] != duplicateFieldHandles[1] &&
       settingsEditor.GetElementPropertiesByHandle(duplicateFieldHandles[0])?.InnerValue == "02" &&
       settingsEditor.GetElementPropertiesByHandle(duplicateFieldHandles[1])?.Text == "Second match" &&
       settingsEditor.GetElementHandlesById("CODED").Count == 0,
    "重复 ID 返回各自的数值元素引用，按引用读取准确的字段内容");

const string nativeAnonymousXml = """
    <XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" EditorVersionString="1.0.0.0">
      <ContentStyles><Styles><Style Index="0" /></Styles></ContentStyles>
      <XElements><Element xsi:type="XTextBody"><XElements>
        <Element xsi:type="XInputField"><BackgroundText>Anonymous</BackgroundText>
          <XElements><Element xsi:type="XString"><Text>Value</Text></Element></XElements>
        </Element>
      </XElements></Element></XElements>
    </XTextDocument>
    """;
var anonymousWriter = new EmrEditorInstance("native-anonymous-field");
anonymousWriter.LoadDocumentFromString(nativeAnonymousXml, "xml");
var anonymousField = anonymousWriter.Document.DescendantsAndSelf().OfType<XTextInputFieldElement>().Single();
string generatedFieldId = anonymousField.ID!;
bool anonymousEdited = anonymousWriter.FocusElementById(generatedFieldId) && anonymousWriter.InsertTextAtCaret("!");
bool anonymousUndo = anonymousWriter.Undo() && anonymousWriter.FocusedElementId == generatedFieldId;
var anonymousSaved = XDocument.Parse(anonymousWriter.SaveDocumentToString());
var anonymousProps = anonymousWriter.GetElementHandlesById(null).Select(anonymousWriter.GetWriterElementProperties)
    .Single(element => element is { Text: "Value", Elements.Length: 5 });
XNamespace xsiAnonymous = "http://www.w3.org/2001/XMLSchema-instance";
Assert(anonymousEdited && anonymousUndo && anonymousWriter.FindInputFieldById(generatedFieldId)?.Text == "Value" &&
       anonymousProps?.ID is null && anonymousWriter.GetElementHandlesById(generatedFieldId).Count == 0 &&
       anonymousSaved.Descendants("Element").Single(element => (string?)element.Attribute(xsiAnonymous + "type") == "XInputField").Element("ID") is null,
    "无 ID 输入域保持兼容引用，内部生成标识支持编辑撤销且无需写进病历文件");
Assert(anonymousWriter.Document.GetStyle(-1).FontSize == 9 && anonymousWriter.Document.GetStyle(0).FontSize == 9,
    "都昌样式表省略默认及单项字号时使用其原始宋体 9 磅默认值");

const string pageSectionsXml = """
    <XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" EditorVersionString="1.0.0.0">
      <PageSettings><PaperKind>Custom</PaperKind><PaperWidth>450</PaperWidth><PaperHeight>450</PaperHeight></PageSettings>
      <XElements>
        <Element xsi:type="XTextHeader"><XElements><Element xsi:type="XString"><Text>H</Text></Element></XElements></Element>
        <Element xsi:type="XTextBody"><XElements><Element xsi:type="XString"><Text>A</Text></Element>
          <Element xsi:type="XPageBreak"/><Element xsi:type="XString"><Text>B</Text></Element>
        </XElements></Element>
        <Element xsi:type="XTextFooter"><XElements><Element xsi:type="XString"><Text>F</Text></Element></XElements></Element>
        <Element xsi:type="XTextHeaderForFirstPage"><XElements><Element xsi:type="XString"><Text>R</Text></Element></XElements></Element>
        <Element xsi:type="XTextFooterForFirstPage"><XElements><Element xsi:type="XString"><Text>S</Text></Element></XElements></Element>
      </XElements>
    </XTextDocument>
    """;
var pageSectionsWriter = new EmrEditorInstance("native-page-sections");
pageSectionsWriter.LoadDocumentFromString(pageSectionsXml, "xml");
string TextOnPage(int page) => string.Concat(pageSectionsWriter.CurrentLayout.Pages[page].Commands
    .Where(command => command.Kind == RenderCommandKind.DrawText).Select(command => command.Text));
WriterElementProperties SectionWith(string text) => pageSectionsWriter.GetElementHandlesById(null)
    .Select(pageSectionsWriter.GetWriterElementProperties).Single(properties => properties is { Elements: not null } && properties.Text == text)!;
var hiddenFirst = SectionWith("R");
var hiddenFirstGlyph = pageSectionsWriter.GetWriterElementProperties(hiddenFirst.Elements![0]);
var splitBody = SectionWith("AB");
Assert(TextOnPage(0) == "AHF" && TextOnPage(1) == "BHF" &&
       hiddenFirst is { OwnerPageIndex: -1, OwnerLastPageIndex: -1, Height: 0 } &&
       hiddenFirstGlyph is { OwnerPageIndex: -1, OwnerLastPageIndex: 0, TopInOwnerPage: 150, Width: 25 } &&
       splitBody.OwnerLastPageIndex == 1 && Math.Abs(splitBody.Height - 182) < 0.001,
    "首页不同关闭时两页都显示普通页眉页脚，保留未显示内容及显式分页的正文高度");

pageSectionsWriter.LoadDocumentFromString(pageSectionsXml.Replace("</PageSettings>",
    "<HeaderFooterDifferentFirstPage>true</HeaderFooterDifferentFirstPage></PageSettings>"), "xml");
var separateFirst = SectionWith("R");
string separateJson = pageSectionsWriter.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.DcWriterJson });
using var separateJsonDocument = JsonDocument.Parse(separateJson);
bool firstPageOption = separateJsonDocument.RootElement.GetProperty("PageSettings").GetProperty("HeaderFooterDifferentFirstPage").GetBoolean();
bool separateXmlEnabled = (bool?)XDocument.Parse(pageSectionsWriter.SaveDocumentToString()).Root?
    .Element("PageSettings")?.Element("HeaderFooterDifferentFirstPage") == true;
bool separateJsonLoaded = pageSectionsWriter.LoadDocumentFromString(separateJson, "json");
Assert(firstPageOption && separateXmlEnabled && separateJsonLoaded && TextOnPage(0) == "ARS" && TextOnPage(1) == "BHF" &&
       separateFirst.OwnerLastPageIndex == 0 && Math.Abs(separateFirst.Height - 66) < 0.001,
    "开启首页不同时首页显示独立页眉页脚，后续页使用普通页眉页脚，设置可通过 XML 和 JSON 保存");

string multiLineSectionXml = pageSectionsXml.Replace("</PageSettings>",
    "<HeaderFooterDifferentFirstPage>true</HeaderFooterDifferentFirstPage></PageSettings>").Replace("<Text>R</Text></Element>",
    """
    <Text>R</Text></Element><Element xsi:type="XParagraphFlag"/>
    <Element xsi:type="XString"><Text>U</Text></Element><Element xsi:type="XParagraphFlag"/>
    <Element xsi:type="XString"><Text>V</Text></Element>
    """);
pageSectionsWriter.LoadDocumentFromString(multiLineSectionXml, "xml");
var multiLineHeader = SectionWith("R\nU\nV");
var multiLineHeaderChildren = multiLineHeader.Elements!.Select(pageSectionsWriter.GetWriterElementProperties).ToArray();
Assert(multiLineHeader is { OwnerPageIndex: -1, OwnerLastPageIndex: 1 } &&
       multiLineHeaderChildren.Select(node => node?.OwnerLastPageIndex).SequenceEqual(new int?[] { 0, 0, 1, 1, 1, 1 }) &&
       TextOnPage(0).Contains("RUV", StringComparison.Ordinal) && !TextOnPage(1).Contains('R'),
    "首页页眉的末页索引随对应正文行变化，实际首页仍显示完整页眉");

const string leadingBreakXml = """
    <XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" EditorVersionString="1.0.0.0">
      <XElements><Element xsi:type="XTextBody"><XElements>
        <Element xsi:type="XPageBreak"/><Element xsi:type="XParagraphFlag"/>
        <Element xsi:type="XString"><Text>A</Text></Element>
      </XElements></Element></XElements>
    </XTextDocument>
    """;
pageSectionsWriter.LoadDocumentFromString(leadingBreakXml, "xml");
var leadingBody = SectionWith("\nA");
var leadingNodes = leadingBody.Elements!.Select(pageSectionsWriter.GetWriterElementProperties).ToArray();
Assert(pageSectionsWriter.CurrentLayout.PageCount == 2 &&
       Math.Abs(leadingBody.Height - 116) < 0.001 &&
       leadingNodes[0] is { OwnerPageIndex: 0, Height: 50 } &&
       leadingNodes[1] is { OwnerPageIndex: 0, OwnerLastPageIndex: 1, Height: 50 } &&
       leadingNodes[2] is { OwnerPageIndex: 1, Text: "A" } letter &&
       Math.Abs(letter.TopInOwnerPage - 303.125) < 0.001,
    "文首分页符留在第一页，紧随的段落标记与之同行，下一页从正文起点排版");
var frontSections = pageSectionsWriter.GetElementHandlesById(null).Select(pageSectionsWriter.GetWriterElementProperties)
    .Where(properties => properties is { OwnerPageIndex: -1, Elements: not null }).ToArray();
Assert(frontSections.Select(section => section?.OwnerLastPageIndex).SequenceEqual(new int?[] { 1, 1, -1, -1 }) &&
       frontSections.Select(section => pageSectionsWriter.GetWriterElementProperties(section!.Elements![0])?.OwnerLastPageIndex)
           .SequenceEqual(new int?[] { 1, 1, 1, 1 }),
    "文首分页后默认页眉页脚子节点按首条正文行返回末页索引，关闭的首页区外层仍无页码");

static string SectionLines(string letters) => string.Join("<Element xsi:type=\"XParagraphFlag\"/>",
    letters.Select(letter => $"<Element xsi:type=\"XString\"><Text>{letter}</Text></Element>"));
string tightPageSectionsXml = pageSectionsXml
    .Replace("</PageSettings>", "<BottomMargin>240</BottomMargin></PageSettings>")
    .Replace("<Element xsi:type=\"XPageBreak\"/><Element xsi:type=\"XString\"><Text>B</Text></Element>", "")
    .Replace(SectionLines("H"), SectionLines("HIJM"))
    .Replace(SectionLines("F"), SectionLines("FGKO"));
pageSectionsWriter.LoadDocumentFromString(tightPageSectionsXml, "xml");
var clippedHeader = SectionWith("H\nI\nJ\nM");
var clippedHeaderLetter = pageSectionsWriter.GetWriterElementProperties(clippedHeader.Elements![6]);
Assert(Math.Abs(clippedHeader.Height - 33) < 0.001 && SectionWith("A").TopInOwnerPage == 300 &&
       TextOnPage(0) == "AHFGKO" && clippedHeaderLetter is { Text: "M" } && Math.Abs(clippedHeaderLetter.TopInOwnerPage - 351.125) < 0.001,
    "可用页面空间不足时保留可容纳的完整页脚，压缩页眉显示区并保留隐藏文字的查询位置");

pageSectionsWriter.LoadDocumentFromString(tightPageSectionsXml.Replace(SectionLines("FGKO"), SectionLines("FGKOPQ")), "xml");
var clippedFooter = SectionWith("F\nG\nK\nO\nP\nQ");
Assert(Math.Abs(clippedFooter.Height - 33) < 0.001 && Math.Abs(clippedFooter.TopInOwnerPage - 1167) < 0.001 &&
       Math.Abs(SectionWith("A").TopInOwnerPage - 414) < 0.001 && TextOnPage(0) == "AHIJMF",
    "页脚超过可分配区域时保留完整页眉，并按剩余高度调整可见页脚位置");

string noPageXml = tightPageSectionsXml.Replace("<BottomMargin>240</BottomMargin>", "<BottomMargin>300</BottomMargin>")
    .Replace(SectionLines("A"), SectionLines("A") + """
        <Element xsi:type="XPageBreak"/><Element xsi:type="XString"><Text>B</Text></Element>
        <Element xsi:type="XParagraphFlag"/><Element xsi:type="XInputField"><ID>probe</ID><XElements>
          <Element xsi:type="XString"><Text>C</Text></Element></XElements>
        </Element>
        """);
bool loadedNoPage = pageSectionsWriter.LoadDocumentFromString(noPageXml, "xml");
var noPageBody = SectionWith("AB\nC");
var noPageNodes = noPageBody.Elements!.Select(pageSectionsWriter.GetWriterElementProperties).ToArray();
var noPageField = pageSectionsWriter.GetWriterElementProperties(pageSectionsWriter.GetElementHandlesById("probe").Single());
string noPageSaved = pageSectionsWriter.SaveDocumentToString();
Assert(loadedNoPage && pageSectionsWriter.CurrentLayout.PageCount == 0 && pageSectionsWriter.CurrentLayout.Caret is null &&
       noPageBody is { OwnerPageIndex: -1, OwnerLastPageIndex: -1, TopInOwnerPage: 0 } &&
       Math.Abs(noPageBody.Height - 248) < 0.001 &&
       noPageNodes[1] is { OwnerPageIndex: -1 } noPageBreak && Math.Abs(noPageBreak.TopInOwnerPage - 66) < 0.001 &&
       noPageField is { Text: "C", OwnerPageIndex: -1 } && Math.Abs(noPageField.TopInOwnerPage - 185.125) < 0.001,
    "正文区不足 50 个文档单位时保持零页，并保留病历节点的连续坐标和字段内容");
bool noPageReopened = pageSectionsWriter.LoadDocumentFromString(noPageSaved, "xml") &&
    pageSectionsWriter.CurrentLayout.PageCount == 0 && pageSectionsWriter.FindInputFieldById("probe")?.Text == "C";
bool invalidMarginsRejected = !pageSectionsWriter.LoadDocumentFromString(
    noPageXml.Replace("<BottomMargin>300</BottomMargin>", "<BottomMargin>330</BottomMargin>"), "xml") &&
    pageSectionsWriter.CurrentLayout.PageCount == 0 && pageSectionsWriter.FindInputFieldById("probe")?.Text == "C";
bool recoveredPage = pageSectionsWriter.LoadDocumentFromString(
    noPageSaved.Replace("<BottomMargin>300</BottomMargin>", "<BottomMargin>280</BottomMargin>"), "xml") &&
    pageSectionsWriter.CurrentLayout.PageCount > 0 && pageSectionsWriter.FindInputFieldById("probe")?.Text == "C";
Assert(noPageReopened && invalidMarginsRejected && recoveredPage,
    "零页病历可以保存再打开，过大的页边距报告失败，恢复页边距后原有字段重新分页");

string splitLinesXml = tightPageSectionsXml.Replace("<BottomMargin>240</BottomMargin>", "<BottomMargin>295</BottomMargin>")
    .Replace(SectionLines("FGKO"), SectionLines("FGKOPQ"));
pageSectionsWriter.LoadDocumentFromString(splitLinesXml.Replace("<BottomMargin>295", "<BottomMargin>291"), "xml");
var splitNormalBody = SectionWith("A");
var splitNormalCharacter = pageSectionsWriter.GetWriterElementProperties(splitNormalBody.Elements![0]);
Assert(pageSectionsWriter.CurrentLayout.PageCount == 2 && splitNormalBody.OwnerLastPageIndex == 1 &&
       splitNormalCharacter is { OwnerPageIndex: 0, OwnerLastPageIndex: 0 } &&
       TextOnPage(0).Contains('A') && !TextOnPage(1).Contains('A'),
    "行距尾部跨页时，正文末页包含该页，已在第一页完整显示的字符仍归第一页");

string tallLineXml = splitLinesXml.Replace("</PageSettings>", """
    </PageSettings><ContentStyles><Default><FontName>宋体</FontName><FontSize>12</FontSize></Default>
      <Styles><Style Index="0"><FontSize>24</FontSize></Style><Style Index="1"><FontSize>8</FontSize></Style></Styles>
    </ContentStyles>
    """).Replace(SectionLines("A"), SectionLines("A").Replace("<Element ", "<Element StyleIndex=\"0\" "));
pageSectionsWriter.LoadDocumentFromString(tallLineXml, "xml");
var tallBody = SectionWith("A");
var tallLetter = pageSectionsWriter.GetWriterElementProperties(tallBody.Elements![0]);
var tallMarker = pageSectionsWriter.GetWriterElementProperties(tallBody.Elements[1]);
var tallGlyphCommands = pageSectionsWriter.CurrentLayout.Pages.SelectMany(page => page.Commands)
    .Where(command => command.Kind == RenderCommandKind.DrawText && command.Text == "A").ToArray();
Assert(pageSectionsWriter.CurrentLayout.PageCount == 3 && Math.Abs(tallBody.Height - 123) < 0.001 &&
       tallLetter is { OwnerPageIndex: 0, OwnerLastPageIndex: 2 } && Math.Abs(tallLetter.TopInOwnerPage - 417.125) < 0.001 &&
       tallMarker is { OwnerPageIndex: 0, OwnerLastPageIndex: 2 } && Math.Abs(tallMarker.TopInOwnerPage - 474.15625) < 0.001 &&
       tallGlyphCommands.Select(command => command.PageIndex).SequenceEqual(new[] { 0, 1, 2 }) &&
       tallGlyphCommands.All(command => command.ClipTop.HasValue && command.ClipBottom > command.ClipTop),
    "超高字符分三页绘制，每页裁剪到正文区，查询保留首个坐标和字符真正的末页索引");

string tallAfterShortXml = tallLineXml.Replace("<Element StyleIndex=\"0\" xsi:type=\"XString\"><Text>A",
    "<Element StyleIndex=\"1\" xsi:type=\"XString\"><Text>C</Text></Element><Element xsi:type=\"XParagraphFlag\"/>" +
    "<Element StyleIndex=\"0\" xsi:type=\"XString\"><Text>A");
pageSectionsWriter.LoadDocumentFromString(tallAfterShortXml, "xml");
var tallAfterShortBody = SectionWith("C\nA");
var tallAfterShort = pageSectionsWriter.GetWriterElementProperties(tallAfterShortBody.Elements![2]);
Assert(pageSectionsWriter.CurrentLayout.PageCount == 4 && Math.Abs(tallAfterShortBody.Height - 170) < 0.001 &&
       tallAfterShort is { OwnerPageIndex: 0, OwnerLastPageIndex: 3 } && Math.Abs(tallAfterShort.TopInOwnerPage - 464.125) < 0.001,
    "首页已用正文不足 50 个文档单位时，后一行从本页开始并跨页续排");

const string nativePageBreak = "<Element xsi:type=\"XPageBreak\"/>";
string StyledLetter(string letter, int styleIndex) => SectionLines(letter)
    .Replace("<Element ", $"<Element StyleIndex=\"{styleIndex}\" ");
string breakAfterSmallXml = tallLineXml.Replace(StyledLetter("A", 0),
    StyledLetter("C", 1) + nativePageBreak + StyledLetter("A", 1));
pageSectionsWriter.LoadDocumentFromString(breakAfterSmallXml, "xml");
var shortBreakBody = SectionWith("CA");
var shortBreakChildren = shortBreakBody.Elements!.Select(pageSectionsWriter.GetWriterElementProperties).ToArray();
Assert(pageSectionsWriter.CurrentLayout.PageCount == 3 && Math.Abs(shortBreakBody.Height - 144) < 0.001 &&
       shortBreakChildren[1] is { OwnerPageIndex: 0, OwnerLastPageIndex: 1, Height: 50 } shortBreak &&
       Math.Abs(shortBreak.TopInOwnerPage - 461) < 0.001 &&
       shortBreakChildren[2] is { OwnerPageIndex: 1, OwnerLastPageIndex: 2 } afterShortBreak &&
       Math.Abs(afterShortBreak.TopInOwnerPage - 464.125) < 0.001,
    "短行后的分页符跨过 50 个文档单位的分页边界，续页保留分页符剩余高度");

pageSectionsWriter.LoadDocumentFromString(breakAfterSmallXml.Replace(StyledLetter("A", 1), ""), "xml");
var shortTailMarker = pageSectionsWriter.GetWriterElementProperties(SectionWith("C").Elements![2]);
Assert(pageSectionsWriter.CurrentLayout.PageCount == 2 &&
       shortTailMarker is { Text: "\n", OwnerPageIndex: 0, OwnerLastPageIndex: 1, Height: 50 } &&
       Math.Abs(shortTailMarker.TopInOwnerPage - 464.125) < 0.001,
    "文末跨页分页符的段落结束标记使用分页符起止页和高度");

string breakAfterSpanningXml = breakAfterSmallXml.Replace(StyledLetter("C", 1), SectionLines("C"));
pageSectionsWriter.LoadDocumentFromString(breakAfterSpanningXml, "xml");
var spanningBreakBody = SectionWith("CA");
var spanningBreakChildren = spanningBreakBody.Elements!.Select(pageSectionsWriter.GetWriterElementProperties).ToArray();
Assert(pageSectionsWriter.CurrentLayout.PageCount == 4 && Math.Abs(spanningBreakBody.Height - 163) < 0.001 &&
       spanningBreakChildren[0] is { OwnerPageIndex: 0, OwnerLastPageIndex: 1 } &&
       spanningBreakChildren[1] is { OwnerPageIndex: 1, OwnerLastPageIndex: 2 } spanningBreak &&
       Math.Abs(spanningBreak.TopInOwnerPage - 429) < 0.001 &&
       spanningBreakChildren[2] is { OwnerPageIndex: 2, OwnerLastPageIndex: 3 } afterSpanningBreak &&
       Math.Abs(afterSpanningBreak.TopInOwnerPage - 432.125) < 0.001,
    "正文先跨页时分页符接在末段后，它跨页的剩余高度决定再下一行的位置");

string breakWithTallNextXml = breakAfterSpanningXml.Replace(StyledLetter("A", 1), StyledLetter("A", 0));
pageSectionsWriter.LoadDocumentFromString(breakWithTallNextXml.Replace("<BottomMargin>295", "<BottomMargin>289"), "xml");
var tallAfterRoomyBreak = pageSectionsWriter.GetWriterElementProperties(SectionWith("CA").Elements![2]);
pageSectionsWriter.LoadDocumentFromString(breakWithTallNextXml.Replace("<BottomMargin>295", "<BottomMargin>290"), "xml");
var tallAfterTightBreak = pageSectionsWriter.GetWriterElementProperties(SectionWith("CA").Elements![2]);
Assert(tallAfterRoomyBreak is { OwnerPageIndex: 1 } && Math.Abs(tallAfterRoomyBreak.TopInOwnerPage - 467.125) < 0.001 &&
       tallAfterTightBreak is { OwnerPageIndex: 2 } && Math.Abs(tallAfterTightBreak.TopInOwnerPage - 417.125) < 0.001,
    "完整分页符后的剩余空间决定超高下一行从当前页还是再下一页开始");

string subpixelBreakXml = tallLineXml.Replace(StyledLetter("A", 0),
        StyledLetter("C", 1) + nativePageBreak + StyledLetter("A", 0))
    .Replace("<FontSize>8</FontSize>", "<FontSize>8.5</FontSize>")
    .Replace("<BottomMargin>295", "<BottomMargin>290");
pageSectionsWriter.LoadDocumentFromString(subpixelBreakXml, "xml");
var subpixelBreakBody = SectionWith("CA");
var subpixelBreak = pageSectionsWriter.GetWriterElementProperties(subpixelBreakBody.Elements![1]);
var afterSubpixelBreak = pageSectionsWriter.GetWriterElementProperties(subpixelBreakBody.Elements[2]);
Assert(Math.Abs(subpixelBreakBody.Height - 222) < 0.001 &&
       subpixelBreak is { OwnerPageIndex: 1, OwnerLastPageIndex: 1 } &&
       Math.Abs(subpixelBreak.TopInOwnerPage - 413) < 0.001 &&
       afterSubpixelBreak is { OwnerPageIndex: 1 } && Math.Abs(afterSubpixelBreak.TopInOwnerPage - 466.125) < 0.001,
    "分页符的第一页片段不足半个排版像素时，查询归到续页并保留原起点");

const string mixedBaselineXml = """
    <XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" EditorVersionString="1.0.0.0">
      <ContentStyles><Default><FontName>宋体</FontName><FontSize>12</FontSize></Default>
        <Styles><Style Index="0"><FontSize>24</FontSize></Style><Style Index="1"><FontSize>8</FontSize></Style></Styles>
      </ContentStyles>
      <XElements>
        <Element xsi:type="XTextHeader"><XElements>
          <Element xsi:type="XString" StyleIndex="1"><Text>E</Text></Element>
          <Element xsi:type="XString" StyleIndex="0"><Text>F</Text></Element>
          <Element xsi:type="XString"><Text>G</Text></Element>
        </XElements></Element>
        <Element xsi:type="XTextBody"><XElements>
          <Element xsi:type="XString" StyleIndex="1"><Text>C</Text></Element>
          <Element xsi:type="XString" StyleIndex="0"><Text>A</Text></Element>
          <Element xsi:type="XString"><Text>D</Text></Element>
          <Element xsi:type="XParagraphFlag"/>
        </XElements></Element>
      </XElements>
    </XTextDocument>
    """;
pageSectionsWriter.LoadDocumentFromString(mixedBaselineXml, "xml");
var mixedBody = SectionWith("CAD");
var mixedHeader = SectionWith("EFG");
var mixedBodyChildren = mixedBody.Elements!.Select(pageSectionsWriter.GetWriterElementProperties).ToArray();
var mixedHeaderChildren = mixedHeader.Elements!.Select(pageSectionsWriter.GetWriterElementProperties).ToArray();
bool SharesGlyphBottom(WriterElementProperties?[] children) => children.All(child => child is not null &&
    Math.Abs((child.TopInOwnerPage + child.Height) -
        (children[1]!.TopInOwnerPage + children[1]!.Height)) < 0.001);
var firstSmallGlyph = pageSectionsWriter.CurrentLayout.Pages[0].Commands.Single(command => command.Text == "C");
var hitAtGlyphTop = PageLayoutEngine.HitTest(pageSectionsWriter.CurrentLayout, 0, firstSmallGlyph.X + 1, firstSmallGlyph.Y + 1);
Assert(SharesGlyphBottom(mixedBodyChildren) && SharesGlyphBottom(mixedHeaderChildren) &&
       Math.Abs(mixedBodyChildren[0]!.TopInOwnerPage - 379.1666667) < 0.001 &&
       Math.Abs(mixedHeaderChildren[0]!.TopInOwnerPage - 229.1666667) < 0.001 &&
       hitAtGlyphTop is { TextSlice: "C" } && Math.Abs(hitAtGlyphTop.Y - firstSmallGlyph.Y) < 0.001,
    "正文与页眉的混合字号按同一字形底边对齐，显式及虚拟段落标记和命中坐标随文字移动");

var fieldBaselineDocument = XDocument.Parse(mixedBaselineXml);
var fieldBaselineBody = fieldBaselineDocument.Root!.Element("XElements")!.Elements("Element")
    .Single(element => (string?)element.Attribute(nativeFieldXsi + "type") == "XTextBody").Element("XElements")!;
var mixedBaselineField = new XElement("Element", new XAttribute(nativeFieldXsi + "type", "XInputField"), new XElement("ID", "mixed-baseline"),
    new XElement("XElements", fieldBaselineBody.Elements("Element")
        .Where(element => (string?)element.Attribute(nativeFieldXsi + "type") == "XString")));
fieldBaselineBody.ReplaceNodes(mixedBaselineField);
pageSectionsWriter.LoadDocumentFromString(fieldBaselineDocument.ToString(), "xml");
var fieldWithoutBorder = pageSectionsWriter.GetWriterElementProperties(pageSectionsWriter.GetElementHandlesById("mixed-baseline").Single());
mixedBaselineField.Add(new XElement("StartBorderText", "["), new XElement("EndBorderText", "]"));
pageSectionsWriter.LoadDocumentFromString(fieldBaselineDocument.ToString(), "xml");
var fieldWithBorder = pageSectionsWriter.GetWriterElementProperties(pageSectionsWriter.GetElementHandlesById("mixed-baseline").Single());
var fieldGlyphs = fieldWithBorder!.Elements!.Select(pageSectionsWriter.GetWriterElementProperties).ToArray();
var openingBracket = pageSectionsWriter.CurrentLayout.Pages[0].Commands.Single(command =>
    command.ElementId == "mixed-baseline" && command.Text == "[");
Assert(fieldWithoutBorder is not null && Math.Abs(fieldWithoutBorder.TopInOwnerPage - 367.1875) < 0.001 &&
       Math.Abs(fieldWithBorder.TopInOwnerPage - 360.15625) < 0.001 &&
       Math.Abs(openingBracket.Y * 3.125 - fieldWithBorder.TopInOwnerPage) < 0.001 &&
       SharesGlyphBottom(fieldGlyphs),
    "输入域外层查询随首字符或边框对齐，域内混合字号和边框共用该行字形底边");

pageSectionsWriter.LoadDocumentFromString(leadingBreakXml.Replace(
    "<Element xsi:type=\"XString\"><Text>A</Text></Element>", ""), "xml");
var breakOnlyBody = pageSectionsWriter.GetElementHandlesById(null).Select(pageSectionsWriter.GetWriterElementProperties)
    .Single(properties => properties is { OwnerPageIndex: 0, Elements: not null });
Assert(pageSectionsWriter.CurrentLayout.PageCount == 1 &&
       breakOnlyBody?.Height == 50,
    "仅包含分页符和末尾段落标记的正文保持一页");

const string smallRuledCellXml = """
    <XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" EditorVersionString="1.0.0.0">
      <ContentStyles><Default><FontName>宋体</FontName><FontSize>10.5</FontSize></Default><Styles>
        <Style Index="0"><FontName>宋体</FontName><FontSize>9.5</FontSize><GridLineType>ExtentToBottom</GridLineType></Style>
      </Styles></ContentStyles><XElements><Element xsi:type="XTextBody"><XElements>
        <Element xsi:type="XTextTable"><Columns><Element xsi:type="XTextTableColumn"><Width>350</Width></Element></Columns>
          <XElements><Element xsi:type="XTextTableRow"><XElements><Element xsi:type="XTextTableCell" StyleIndex="0"><ID>ruled</ID><XElements>
            <Element xsi:type="XString" StyleIndex="0"><Text>A</Text></Element><Element xsi:type="XParagraphFlag"/>
            <Element xsi:type="XString" StyleIndex="0"><Text>B</Text></Element><Element xsi:type="XParagraphFlag"/>
          </XElements></Element></XElements></Element></XElements>
        </Element>
      </XElements></Element></XElements>
    </XTextDocument>
    """;
var ruledLineEditor = new EmrEditorInstance("native-small-ruled-cell");
ruledLineEditor.LoadDocumentFromString(smallRuledCellXml, "xml");
double? ruledHeight = ruledLineEditor.GetWriterElementProperties(ruledLineEditor.GetElementHandlesById("ruled").Single())?.Height;
ruledLineEditor.LoadDocumentFromString(smallRuledCellXml.Replace("<GridLineType>ExtentToBottom</GridLineType>", ""), "xml");
double? plainHeight = ruledLineEditor.GetWriterElementProperties(ruledLineEditor.GetElementHandlesById("ruled").Single())?.Height;
Assert(ruledHeight is > 117.99 and < 118.01 && plainHeight is > 107.99 and < 108.01,
    "单元格网格延伸到底边时以文档默认字号保证行高，普通小字号单元格维持自身行距");

if (Environment.GetEnvironmentVariable("CHARTQUILL_PUBLIC_XML") is { Length: > 0 } publicXmlPath)
{
    var publicSample = File.ReadAllText(publicXmlPath);
    var publicInput = XDocument.Parse(publicSample);
    var publicEditor = new EmrEditorInstance("public-admission-roundtrip");
    var publicLoaded = publicEditor.LoadDocumentFromString(publicSample, "xml");
    var publicOutput = XDocument.Parse(publicEditor.SaveDocumentToString(new EmrSaveOptions { FileFormat = EmrDocumentFormat.Xml }));
    var containers = new[] { "FieldSettings", "ListSource", "Items", "Item" };
    var values = new[] { "SourceName", "ListValueFormatString", "Group" };
    Assert(publicLoaded && containers.All(name => publicInput.Descendants(name).Count() == publicOutput.Descendants(name).Count()) &&
           values.All(name => publicInput.Descendants(name).Select(node => node.Value)
               .SequenceEqual(publicOutput.Descendants(name).Select(node => node.Value))),
        "公开入院记录往返保留字段设置、列表及分组节点");
    var paragraphProperties = new[] { "LineSpacingStyle", "LineSpacing", "FirstLineIndent", "LeftIndent" };
    Assert(paragraphProperties.All(name => publicInput.Descendants("ContentStyles").Descendants(name).Select(node => node.Value)
               .SequenceEqual(publicOutput.Descendants("ContentStyles").Descendants(name).Select(node => node.Value))),
        "公开入院记录往返保留段落间距模式、数值和缩进");
    var publicHash = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(publicSample)));
    if (publicHash == "bd4e38f56c196a2c102b93a80ae32360538fec17dd4d8271ea4b0b34fd603771")
    {
        Assert(publicEditor.CurrentLayout.PageCount == 4, "同一构建的公开入院记录与原版的总页数均为四页");
    }
    Console.WriteLine($"  公开入院记录分页：{publicEditor.CurrentLayout.PageCount} 页");
}

Console.WriteLine($"  测试汇总: 通过 {passed} 项, 失败 {failed} 项");
Console.WriteLine("=========================================================================");

return failed == 0 ? 0 : 1;
