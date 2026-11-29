namespace ChartQuill.WebPreview;

/// <summary>
/// 内置标准临床病历模板库（包含完整结构化输入域、下拉字典、BMI 联动表达式、6 大类专科医学表达式图元、病程记录子文档样例）
/// </summary>
public static class SampleMedicalRecords
{
    internal const string DefaultPhysicianName = "测试医生D（主任医师）";

    public static string GetAdmissionRecordXml() => """
<?xml version="1.0" encoding="utf-8"?>
<XTextDocument xmlns:xsd="http://www.w3.org/2001/XMLSchema" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" EditorVersionString="10.0.0.0">
  <PageSettings>
    <PaperKind>A4</PaperKind>
    <PaperWidth>794</PaperWidth>
    <PaperHeight>1123</PaperHeight>
    <LeftMargin>64</LeftMargin>
    <RightMargin>64</RightMargin>
    <TopMargin>76</TopMargin>
    <BottomMargin>72</BottomMargin>
  </PageSettings>
  <ContentStyles>
    <Styles>
      <Style Index="0">
        <FontName>宋体</FontName>
        <FontSize>10.5</FontSize>
        <Color>#111827</Color>
        <LineSpacing>1.55</LineSpacing>
      </Style>
      <Style Index="1">
        <FontName>黑体</FontName>
        <FontSize>15</FontSize>
        <Bold>true</Bold>
        <Color>#0F172A</Color>
      </Style>
      <Style Index="2">
        <FontName>宋体</FontName>
        <FontSize>11</FontSize>
        <Bold>true</Bold>
        <Color>#1E3A8A</Color>
      </Style>
    </Styles>
  </ContentStyles>
  <XElements>
    <Element xsi:type="XTextHeader">
      <XElements>
        <Element xsi:type="XString" StyleIndex="1">
          <Text>测试医院 · 住院病历（全功能入院记录 &amp; 专科图元）</Text>
        </Element>
      </XElements>
    </Element>
    <Element xsi:type="XTextBody">
      <XElements>
        <Element xsi:type="XTextTable">
          <ID>TABLE_PATIENT_HEADER</ID><Name>患者信息</Name>
          <Columns>
            <Element xsi:type="XTextTableColumn"><Width>220</Width></Element>
            <Element xsi:type="XTextTableColumn"><Width>220</Width></Element>
            <Element xsi:type="XTextTableColumn"><Width>226</Width></Element>
          </Columns>
          <XElements>
            <Element xsi:type="XTextTableRow">
              <HeaderStyle>true</HeaderStyle>
              <Height>30</Height>
              <XElements>
                <Element xsi:type="XTextTableCell">
                  <XElements>
                    <Element xsi:type="XString"><Text>姓名：</Text></Element>
                    <Element xsi:type="XTextInputFieldElement">
                      <ID>FIELD_PATIENT_NAME</ID>
                      <Name>患者姓名</Name>
                      <InnerValue>测试患者A</InnerValue>
                      <BackgroundText>必填姓名</BackgroundText>
                      <ValueBinding><DataSource>INP_PATIENT_DS</DataSource><BindingPath>patientName</BindingPath></ValueBinding>
                      <ValidateStyle><Required>true</Required></ValidateStyle>
                      <CustomAttributes>
                        <Attribute><Name>mrControlId</Name><Value>1833946416050184001</Value></Attribute>
                        <Attribute><Name>mrCtrlObjectNo</Name><Value>OBJ_PATIENT_NAME</Value></Attribute>
                      </CustomAttributes>
                      <XElements><Element xsi:type="XString"><Text>测试患者A</Text></Element></XElements>
                    </Element>
                  </XElements>
                </Element>
                <Element xsi:type="XTextTableCell">
                  <XElements>
                    <Element xsi:type="XString"><Text>性别：</Text></Element>
                    <Element xsi:type="XTextInputFieldElement">
                      <ID>FIELD_SEX</ID>
                      <Name>性别</Name>
                      <InnerValue>1</InnerValue>
                      <EditStyle>DropdownList</EditStyle>
                      <ListItems>
                        <Item><Text>男</Text><Value>1</Value></Item>
                        <Item><Text>女</Text><Value>2</Value></Item>
                      </ListItems>
                      <ValueBinding><DataSource>INP_PATIENT_DS</DataSource><BindingPath>genderName</BindingPath></ValueBinding>
                      <ValidateStyle><Required>true</Required></ValidateStyle>
                      <CustomAttributes>
                        <Attribute><Name>mrControlId</Name><Value>1833946416050184002</Value></Attribute>
                        <Attribute><Name>mrCtrlObjectNo</Name><Value>OBJ_GENDER</Value></Attribute>
                        <Attribute><Name>CodingSystem</Name><Value>GB_T_2261_1</Value></Attribute>
                      </CustomAttributes>
                      <XElements><Element xsi:type="XString"><Text>男</Text></Element></XElements>
                    </Element>
                  </XElements>
                </Element>
                <Element xsi:type="XTextTableCell">
                  <XElements>
                    <Element xsi:type="XString"><Text>年龄：</Text></Element>
                    <Element xsi:type="XTextInputFieldElement">
                      <ID>FIELD_AGE</ID>
                      <Name>年龄</Name>
                      <InnerValue>58岁</InnerValue>
                      <ValueBinding><DataSource>INP_PATIENT_DS</DataSource><BindingPath>ageText</BindingPath></ValueBinding>
                      <ValidateStyle><Required>true</Required></ValidateStyle>
                      <CustomAttributes>
                        <Attribute><Name>mrControlId</Name><Value>1833946416050184003</Value></Attribute>
                        <Attribute><Name>mrCtrlObjectNo</Name><Value>OBJ_AGE</Value></Attribute>
                      </CustomAttributes>
                      <XElements><Element xsi:type="XString"><Text>58岁</Text></Element></XElements>
                    </Element>
                  </XElements>
                </Element>
              </XElements>
            </Element>
            <Element xsi:type="XTextTableRow">
              <Height>30</Height>
              <XElements>
                <Element xsi:type="XTextTableCell">
                  <XElements>
                    <Element xsi:type="XString"><Text>身高(cm)：</Text></Element>
                    <Element xsi:type="XTextInputFieldElement">
                      <ID>FIELD_HEIGHT</ID>
                      <Name>身高(cm)</Name>
                      <InnerValue>172</InnerValue>
                      <CustomAttributes>
                        <Attribute><Name>mrControlId</Name><Value>1833946416050184010</Value></Attribute>
                        <Attribute><Name>mrCtrlObjectNo</Name><Value>OBJ_HEIGHT</Value></Attribute>
                      </CustomAttributes>
                      <XElements><Element xsi:type="XString"><Text>172</Text></Element></XElements>
                    </Element>
                  </XElements>
                </Element>
                <Element xsi:type="XTextTableCell">
                  <XElements>
                    <Element xsi:type="XString"><Text>体重(kg)：</Text></Element>
                    <Element xsi:type="XTextInputFieldElement">
                      <ID>FIELD_WEIGHT</ID>
                      <Name>体重(kg)</Name>
                      <InnerValue>71</InnerValue>
                      <CustomAttributes>
                        <Attribute><Name>mrControlId</Name><Value>1833946416050184011</Value></Attribute>
                        <Attribute><Name>mrCtrlObjectNo</Name><Value>OBJ_WEIGHT</Value></Attribute>
                      </CustomAttributes>
                      <XElements><Element xsi:type="XString"><Text>71</Text></Element></XElements>
                    </Element>
                  </XElements>
                </Element>
                <Element xsi:type="XTextTableCell">
                  <XElements>
                    <Element xsi:type="XString"><Text>BMI(自动联动)：</Text></Element>
                    <Element xsi:type="XTextInputFieldElement">
                      <ID>FIELD_BMI</ID>
                      <Name>体重指数BMI</Name>
                      <InnerValue>24.00</InnerValue>
                      <ValueExpression>BMI(FIELD_WEIGHT,FIELD_HEIGHT)</ValueExpression>
                      <CustomAttributes>
                        <Attribute><Name>mrControlId</Name><Value>1833946416050184012</Value></Attribute>
                        <Attribute><Name>mrCtrlObjectNo</Name><Value>OBJ_BMI</Value></Attribute>
                      </CustomAttributes>
                      <XElements><Element xsi:type="XString"><Text>24.00</Text></Element></XElements>
                    </Element>
                  </XElements>
                </Element>
              </XElements>
            </Element>
          </XElements>
        </Element>
        <Element xsi:type="XParagraphFlag" />

        <Element xsi:type="XString" StyleIndex="2"><Text>【主 诉】</Text></Element>
        <Element xsi:type="XTextInputFieldElement">
          <ID>FIELD_CHIEF_COMPLAINT</ID>
          <Name>主诉</Name>
          <InnerValue>反复咳嗽、咳黄脓痰5天，加重伴发热、气促1天。</InnerValue>
          <ValidateStyle><Required>true</Required></ValidateStyle>
          <CustomAttributes>
            <Attribute><Name>mrControlId</Name><Value>1833946416050184192</Value></Attribute>
            <Attribute><Name>mrCtrlObjectNo</Name><Value>OBJ_CHIEF_COMPLAINT</Value></Attribute>
          </CustomAttributes>
          <XElements>
            <Element xsi:type="XString"><Text>反复咳嗽、咳黄脓痰5天，加重伴发热、气促1天。</Text></Element>
          </XElements>
        </Element>
        <Element xsi:type="XParagraphFlag" />

        <Element xsi:type="XString" StyleIndex="2"><Text>【现病史】</Text></Element>
        <Element xsi:type="XTextInputFieldElement">
          <ID>FIELD_PRESENT_ILLNESS</ID>
          <Name>现病史</Name>
          <InnerValue>患者5天前受凉后出现阵发性咳嗽，咳中等量黄色黏脓痰。1天前发热达38.9℃，伴活动后气促，胸部CT示右肺下叶斑片状实变影，门诊拟“社区获得性肺炎”收住入院。</InnerValue>
          <ValidateStyle><Required>true</Required></ValidateStyle>
          <CustomAttributes>
            <Attribute><Name>mrControlId</Name><Value>1833946416050184193</Value></Attribute>
            <Attribute><Name>mrCtrlObjectNo</Name><Value>OBJ_PRESENT_ILLNESS</Value></Attribute>
          </CustomAttributes>
          <XElements>
            <Element xsi:type="XString"><Text>患者5天前受凉后出现阵发性咳嗽，咳中等量黄色黏脓痰。1天前发热达38.9℃，伴活动后气促，胸部CT示右肺下叶斑片状实变影，门诊拟“社区获得性肺炎”收住入院。</Text></Element>
          </XElements>
        </Element>
        <Element xsi:type="XParagraphFlag" />

        <Element xsi:type="XString" StyleIndex="2"><Text>【既往史与勾选级联】</Text></Element>
        <Element xsi:type="XTextCheckBoxElement"><ID>CHK_HTN</ID><Name>高血压史</Name><Checked>true</Checked><Caption>高血压病史</Caption></Element>
        <Element xsi:type="XTextInputFieldElement">
          <ID>FIELD_HTN_YEARS</ID><Name>高血压病史年限（年）</Name><InnerValue>5</InnerValue>
          <VisibleExpression>CHK_HTN==true</VisibleExpression>
          <ValidateStyle><ValueType>Numeric</ValueType><CheckMinValue>0</CheckMinValue></ValidateStyle>
          <XElements><Element xsi:type="XString"><Text>5</Text></Element></XElements>
        </Element>
        <Element xsi:type="XString"><Text>年　</Text><VisibleExpression>CHK_HTN==true</VisibleExpression></Element>
        <Element xsi:type="XTextCheckBoxElement"><ID>CHK_ALLERGY_YES</ID><Name>有药物过敏</Name><Checked>true</Checked><Caption>有药物过敏史 </Caption></Element>
        <Element xsi:type="XTextInputFieldElement">
          <ID>FIELD_ALLERGY</ID>
          <Name>过敏药物详情(受勾选框联动显隐)</Name>
          <InnerValue>青霉素皮试阳性（过敏）</InnerValue>
          <VisibleExpression>CHK_ALLERGY_YES==true</VisibleExpression>
          <CustomAttributes>
            <Attribute><Name>mrControlId</Name><Value>1833946416050184194</Value></Attribute>
            <Attribute><Name>mrCtrlObjectNo</Name><Value>OBJ_ALLERGY_HISTORY</Value></Attribute>
          </CustomAttributes>
          <XElements><Element xsi:type="XString"><Text>青霉素皮试阳性（过敏）</Text></Element></XElements>
        </Element>
        <Element xsi:type="XParagraphFlag" />

        <Element xsi:type="XString" StyleIndex="2"><Text>【生命体征表格】</Text></Element>
        <Element xsi:type="XParagraphFlag" />
        <Element xsi:type="XTextTable">
          <ID>TABLE_VITAL_SIGNS</ID><Name>生命体征</Name>
          <Columns>
            <Element xsi:type="XTextTableColumn"><Width>165</Width></Element>
            <Element xsi:type="XTextTableColumn"><Width>165</Width></Element>
            <Element xsi:type="XTextTableColumn"><Width>165</Width></Element>
            <Element xsi:type="XTextTableColumn"><Width>171</Width></Element>
          </Columns>
          <XElements>
            <Element xsi:type="XTextTableRow">
              <Height>30</Height>
              <XElements>
                <Element xsi:type="XTextTableCell">
                  <XElements>
                    <Element xsi:type="XString"><Text>体温(℃)：</Text></Element>
                    <Element xsi:type="XTextInputFieldElement">
                      <ID>FIELD_BODY_TEMP</ID>
                      <Name>入院体温</Name>
                      <InnerValue>38.6</InnerValue>
                      <ValidateStyle><Required>true</Required><ValueType>Numeric</ValueType><CheckMinValue>35.0</CheckMinValue><CheckMaxValue>42.0</CheckMaxValue></ValidateStyle>
                      <CustomAttributes>
                        <Attribute><Name>mrControlId</Name><Value>1833946416050184201</Value></Attribute>
                        <Attribute><Name>mrCtrlObjectNo</Name><Value>OBJ_VITAL_TEMP</Value></Attribute>
                      </CustomAttributes>
                      <XElements><Element xsi:type="XString"><Text>38.6</Text></Element></XElements>
                    </Element>
                  </XElements>
                </Element>
                <Element xsi:type="XTextTableCell">
                  <XElements>
                    <Element xsi:type="XString"><Text>脉搏(次/分)：</Text></Element>
                    <Element xsi:type="XTextInputFieldElement">
                      <ID>FIELD_PULSE</ID>
                      <Name>脉搏</Name>
                      <InnerValue>98</InnerValue>
                      <ValidateStyle><Required>true</Required><ValueType>Numeric</ValueType><CheckMinValue>30</CheckMinValue><CheckMaxValue>220</CheckMaxValue></ValidateStyle>
                      <CustomAttributes>
                        <Attribute><Name>mrControlId</Name><Value>1833946416050184202</Value></Attribute>
                        <Attribute><Name>mrCtrlObjectNo</Name><Value>OBJ_VITAL_PULSE</Value></Attribute>
                      </CustomAttributes>
                      <XElements><Element xsi:type="XString"><Text>98</Text></Element></XElements>
                    </Element>
                  </XElements>
                </Element>
                <Element xsi:type="XTextTableCell">
                  <XElements>
                    <Element xsi:type="XString"><Text>呼吸(次/分)：</Text></Element>
                    <Element xsi:type="XTextInputFieldElement">
                      <ID>FIELD_RESP</ID>
                      <Name>呼吸频率</Name>
                      <InnerValue>22</InnerValue>
                      <CustomAttributes>
                        <Attribute><Name>mrControlId</Name><Value>1833946416050184203</Value></Attribute>
                        <Attribute><Name>mrCtrlObjectNo</Name><Value>OBJ_VITAL_RESP</Value></Attribute>
                      </CustomAttributes>
                      <XElements><Element xsi:type="XString"><Text>22</Text></Element></XElements>
                    </Element>
                  </XElements>
                </Element>
                <Element xsi:type="XTextTableCell">
                  <XElements>
                    <Element xsi:type="XString"><Text>血压(mmHg)：</Text></Element>
                    <Element xsi:type="XTextInputFieldElement">
                      <ID>FIELD_BP</ID>
                      <Name>血压</Name>
                      <InnerValue>138/86</InnerValue>
                      <CustomAttributes>
                        <Attribute><Name>mrControlId</Name><Value>1833946416050184204</Value></Attribute>
                        <Attribute><Name>mrCtrlObjectNo</Name><Value>OBJ_VITAL_BP</Value></Attribute>
                      </CustomAttributes>
                      <XElements><Element xsi:type="XString"><Text>138/86</Text></Element></XElements>
                    </Element>
                  </XElements>
                </Element>
              </XElements>
            </Element>
          </XElements>
        </Element>
        <Element xsi:type="XParagraphFlag" />

        <Element xsi:type="XString" StyleIndex="2"><Text>【专科医学表达式与特种矢量图元】</Text></Element>
        <Element xsi:type="XParagraphFlag" />
        <Element xsi:type="XTextMedicalExpressionElement">
          <ID>EXPR_MENSTRUAL</ID>
          <Name>月经史分式</Name>
          <ExpressionType>MenstrualHistory</ExpressionType>
          <Width>155</Width>
          <Height>46</Height>
          <LeftValue>13</LeftValue>
          <TopValue>5-6</TopValue>
          <BottomValue>28-30</BottomValue>
          <RightValue>2026-11-12</RightValue>
        </Element>
        <Element xsi:type="XTextMedicalExpressionElement">
          <ID>EXPR_DENTAL</ID>
          <Name>十字牙位图</Name>
          <ExpressionType>DentalArch</ExpressionType>
          <Width>145</Width>
          <Height>46</Height>
          <LeftValue>76</LeftValue>
          <TopValue>68</TopValue>
          <BottomValue>5</BottomValue>
          <RightValue>67</RightValue>
        </Element>
        <Element xsi:type="XTextMedicalExpressionElement">
          <ID>EXPR_PUPIL</ID>
          <Name>瞳孔对光反射</Name>
          <ExpressionType>PupilChart</ExpressionType>
          <Width>155</Width>
          <Height>46</Height>
          <LeftValue>3.0</LeftValue>
          <TopValue>灵敏</TopValue>
          <BottomValue>灵敏</BottomValue>
          <RightValue>3.0</RightValue>
        </Element>
        <Element xsi:type="XTextMedicalExpressionElement">
          <ID>EXPR_VITALS_CHART</ID>
          <Name>三测单体温趋势</Name>
          <ExpressionType>VitalSignsMiniChart</ExpressionType>
          <Width>185</Width>
          <Height>46</Height>
          <SeriesData>36.8,37.6,38.9,38.1,37.2,36.6</SeriesData>
        </Element>
        <Element xsi:type="XParagraphFlag" />

        <Element xsi:type="XString" StyleIndex="2"><Text>【初步诊断】</Text></Element>
        <Element xsi:type="XTextInputFieldElement">
          <ID>FIELD_PRIMARY_DIAGNOSIS</ID>
          <Name>西医初步诊断</Name>
          <InnerValue>1. 社区获得性肺炎（右肺下叶，非重症）；2. 原发性高血压2级（中危）</InnerValue>
          <ValidateStyle><Required>true</Required></ValidateStyle>
          <CustomAttributes>
            <Attribute><Name>mrControlId</Name><Value>1833946416050184301</Value></Attribute>
            <Attribute><Name>mrCtrlObjectNo</Name><Value>OBJ_PRIMARY_DIAG</Value></Attribute>
          </CustomAttributes>
          <XElements>
            <Element xsi:type="XString"><Text>1. 社区获得性肺炎（右肺下叶，非重症）；2. 原发性高血压2级（中危）</Text></Element>
          </XElements>
        </Element>
        <Element xsi:type="XParagraphFlag" />
        <Element xsi:type="XString" StyleIndex="2"><Text>【精神检查选项演示】</Text></Element>
        <Element xsi:type="XParagraphFlag" />
        <Element xsi:type="XTextTable">
          <ID>TABLE_EXAM_CHOICES</ID><Name>精神检查选项</Name>
          <Columns>
            <Element xsi:type="XTextTableColumn"><Width>172</Width></Element>
            <Element xsi:type="XTextTableColumn"><Width>494</Width></Element>
          </Columns>
          <XElements>
            <Element xsi:type="XTextTableRow"><XElements>
              <Element xsi:type="XTextTableCell"><XElements>
                <Element xsi:type="XString"><Text>思维内容障碍（复选）</Text></Element>
              </XElements></Element>
              <Element xsi:type="XTextTableCell"><XElements>
                <Element xsi:type="XTextCheckBoxElement"><ID>CHK_THOUGHT_PRIMARY</ID><Name>思维内容障碍 · 原发性</Name><Caption>原发性　</Caption></Element>
                <Element xsi:type="XTextCheckBoxElement"><ID>CHK_THOUGHT_SECONDARY</ID><Name>思维内容障碍 · 继发性</Name><Caption>继发性　</Caption></Element>
              </XElements></Element>
            </XElements></Element>
            <Element xsi:type="XTextTableRow"><XElements>
              <Element xsi:type="XTextTableCell"><XElements>
                <Element xsi:type="XString"><Text>对工作人员态度（单选）</Text></Element>
              </XElements></Element>
              <Element xsi:type="XTextTableCell"><XElements>
                <Element xsi:type="XTextRadioBoxElement"><ID>RAD_STAFF_HOSTILE</ID><Name>对工作人员态度 · 敌意</Name><GroupName>对工作人员态度</GroupName><Caption>敌意　</Caption></Element>
                <Element xsi:type="XTextRadioBoxElement"><ID>RAD_STAFF_FRIENDLY</ID><Name>对工作人员态度 · 友好</Name><GroupName>对工作人员态度</GroupName><Caption>友好　</Caption></Element>
                <Element xsi:type="XTextRadioBoxElement"><ID>RAD_STAFF_NEUTRAL</ID><Name>对工作人员态度 · 一般</Name><GroupName>对工作人员态度</GroupName><Caption>一般　</Caption><Checked>true</Checked></Element>
                <Element xsi:type="XTextRadioBoxElement"><ID>RAD_STAFF_POOR</ID><Name>对工作人员态度 · 差</Name><GroupName>对工作人员态度</GroupName><Caption>差</Caption></Element>
              </XElements></Element>
            </XElements></Element>
          </XElements>
        </Element>
        <Element xsi:type="XParagraphFlag" />
      </XElements>
    </Element>
    <Element xsi:type="XTextFooter">
      <XElements>
        <Element xsi:type="XTextPageInfoElement">
          <FormatString>第[%PageIndex%]页 共[%NumOfPages%]页</FormatString>
        </Element>
      </XElements>
    </Element>
  </XElements>
</XTextDocument>
""";

    public static (string Id, string Title, bool Readonly, string Xml) GetSampleProgressNote(int index)
    {
        return index switch
        {
            1 => ("SUBDOC_FIRST_COURSE", "2026-11-26 09:30  首次病程记录", true, """
                <XTextDocument>
                  <XElements>
                    <Element xsi:type="XTextBody">
                      <XElements>
                        <Element xsi:type="XString"><Text>测试患者A，男，58岁，因“反复咳嗽、咳黄脓痰5天，加重伴发热1天”入院。病例特点：老年男性，急性起病；右下肺叩诊浊音，可闻及湿性啰音；胸部CT示右肺下叶实变影。拟诊：社区获得性肺炎。诊疗计划：完善痰培养及血气分析，予莫西沙星抗感染治疗。——测试医生A（住院医师 已签名锁定）</Text></Element>
                        <Element xsi:type="XParagraphFlag" />
                      </XElements>
                    </Element>
                  </XElements>
                </XTextDocument>
                """),
            2 => ("SUBDOC_ATTENDING_ROUND", "2026-11-27 10:15  测试医生B（主治医师）查房记录", false, """
                <XTextDocument>
                  <XElements>
                    <Element xsi:type="XTextBody">
                      <XElements>
                        <Element xsi:type="XString"><Text>今日测试医生B（主治医师）查房：患者诉咳嗽较前减轻，体温最高37.5℃。查体：双肺呼吸音粗，右下肺湿啰音较前减少。主治医师指示：目前抗感染方案有效，继续当前治疗，复查炎症指标。——测试医生A / 测试医生B</Text></Element>
                        <Element xsi:type="XParagraphFlag" />
                      </XElements>
                    </Element>
                  </XElements>
                </XTextDocument>
                """),
            _ => ($"SUBDOC_CHIEF_ROUND_{index}", $"2026-11-27 16:00  测试医生D（主任医师）查房记录 #{index}", false, """
                <XTextDocument>
                  <XElements>
                    <Element xsi:type="XTextBody">
                      <XElements>
                        <Element xsi:type="XString"><Text>测试医生D（主任医师）查房后指出：患者感染指标明显下降，体温恢复正常，注意监测血压波动及肝肾功能，3天后复查胸片评估吸收情况。——测试医生D（主任医师）</Text></Element>
                        <Element xsi:type="XParagraphFlag" />
                      </XElements>
                    </Element>
                  </XElements>
                </XTextDocument>
                """)
        };
    }
}
