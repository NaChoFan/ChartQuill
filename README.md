<div align="center">

<img src="assets/readme/hero-banner.svg" alt="落笔成历 · ChartQuill" width="100%" />

<br />

![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4?style=flat-square&logo=dotnet)
![MCP](https://img.shields.io/badge/MCP-2025--11--25-14B8A6?style=flat-square)
![Hosts](https://img.shields.io/badge/Hosts-Web%20%7C%20WASM%20%7C%20Desktop-334155?style=flat-square)
[![License: MITNC-1.0](https://img.shields.io/badge/License-MITNC--1.0-22C55E?style=flat-square)](LICENSE)

<p><b>简体中文</b> · <a href="README_EN.md">English</a></p>

**面向 AI 医生端的结构化电子病历（EMR）引擎——一套可编辑、可复核、支持全链路 AI 协作的临床文档底座。**
让病历对 AI **可读、可同步历史记录、可校验、可提议修改**，让每一笔写入都经医生**复核落笔、留痕可追溯**。

[为什么是 ChartQuill](#为什么是-chartquill) · [AI 医生端场景](#ai-医生端场景) · [人机协同闭环](#人机协同闭环) · [本地快速体验](#本地快速体验) · [接入 MCP](#接入-mcp) · [与医生站 / HIS 集成](#与医生站--his-系统集成) · [架构与模块](#架构与模块)

</div>

---

<div align="center">
  <img src="assets/readme/chartquill-workbench.png" alt="落笔成历工作台：左侧为结构化入院病历与专科医学图元，右侧为 AI/MCP 待复核修改差异面板与交互区" width="100%" />
  <p><sub>上图使用合成入院病历演示：左侧为结构化临床文档画布（含自动联动字段、专科矢量图元与四级审签视图），右侧为 AI / MCP 提交的待复核差异卡片，点击「确认应用到草稿」后才会写入文档。</sub></p>
</div>

## 为什么是 ChartQuill？

普通富文本编辑器只保存“一段文字”，一旦引入 AI，极易出现**丢失字典编码、破坏表格与分页、绕过字段校验、改了什么无法审计**的问题。

**落笔成历 · ChartQuill** 从底层构建了一套**AI 原生的临床结构化文档引擎**：

- **AI 结构化病历底座（机器可读、字段级精准协作）**
  每个输入域、字典选项、单选/复选组、计算公式（如 BMI、评分量表）、表格与连续病程子文档都拥有稳定节点标识、数据绑定（`ValueBinding`）与校验规则。AI 面向的是**真实结构化字段**而非脆弱纯文本，天然适合历史病历解析、跨就诊字段同步与临床辅助起草。
- **真·临床文档排版内核（纯 `.NET 10` 零外部依赖）**
  内置 **6 大类专科医学矢量图元**（月经史分式、恒牙/乳牙十字牙位、瞳孔对光反射、胎心图、疼痛评分尺、三测单体温曲线），支持**四级医师审签红蓝留痕**与**留痕/清洁双视图**、跨页重复表头、A4 精准分页续打，以及 XML / JSON / HTML / 纯文本 / PDF 导出。
- **为医疗设计的 Human-in-the-Loop 安全边界**
  AI 不会黑盒覆写医生草稿——先读取真实字段清单与文档版本，再基于乐观锁提交**变更预览（10 分钟有效）**；医生逐项核对“修改前 / 修改后 / 理由”后一键落笔，并支持整批撤销与只读字段保护。
- **一套核心，多端宿主 + 开放 MCP**
  对外暴露标准 **Streamable HTTP / stdio MCP**，可对接 Claude、Cursor、Codex 或自研医疗智能体；内置对话与连续可打断语音交互只是众多入口之一；同一套内核同时驱动 **Web 工作台**、**WASM / TypeScript SDK** 与 **.NET / Native AOT 桌面宿主**。

## AI 医生端场景

ChartQuill 围绕 **AI 医生端工作流**设计，核心引擎与 MCP 协议为以下临床场景提供结构化基础设施：

| 医生端场景 | 结构化病历带来的能力 | 支撑方式 |
| --- | --- | --- |
| **AI 查看历史患者病历** | 直接解析结构化 XML/JSON 与连续病程子文档，精准读取既往史、过敏史、诊断、体征与字典编码，避免纯文本摘要漏项或误读 | 内置结构化 DOM、字段查询与多病程子文档模型；对接院内病历库即可支持跨历史就诊调阅 |
| **AI 同步历史患者病历** | 在复诊、转科或续写病程时，按稳定字段标识与数据绑定自动同步既往有效信息，保留编码值并触发校验与联动公式重算 | 支持按字段标识批量生成同步预览、逐项比对前后差异与一键应用；由部署方接入 HIS/EMR 历史记录源 |
| **AI 辅助起草与病历质控** | 医生通过对话、连续可打断语音或外部 Copilot 下达指令，AI 按当前模板字段提出修改并运行必填、范围及只读约束校验 | Web 工作台与 MCP 服务开箱内置；默认先预览后应用，亦支持可撤销的自动应用模式 |
| **医师审签留痕与归档交付** | AI 起草并经医生确认的变更自动纳入住院 / 主治 / 副主任 / 主任四级审签留痕，支持留痕/清洁双视图、分页打印与 XML/JSON/PDF 归档 | `ChartQuill.Core` 与 Web 工作台开箱内置 |

## 人机协同闭环

```mermaid
flowchart LR
    History["历史患者病历 / HIS 数据源<br/>(XML · JSON · 结构化字段)"] -. 结构化读取与同步 .-> Agent
    Doctor["医生端操作<br/>手动编辑 · 对话 · 语音"] --> WB["ChartQuill Web 工作台"]
    Agent["AI 智能体 / 临床 Copilot<br/>(MCP 客户端或内置助手)"] -->|Streamable HTTP / stdio| MCP["ChartQuill.Mcp"]
    WB <--> Core["ChartQuill.Core<br/>结构化 DOM · 校验 · 联动计算 · 留痕排版"]
    MCP -->|1. 读取真实字段与版本| Core
    MCP -->|2. 提交带版本锁的差异预览| Review["待复核差异面板<br/>(修改前 / 修改后 / 理由 · 10分钟有效)"]
    Review -->|3. 医生确认应用 / 整批撤销| Core
    Core --> Output["四级审签留痕 · XML / JSON / PDF 打印"]
```

**一轮典型的结构化协作示例：**
1. **读取真实结构**：AI 调用 `editor_inspect_document`，拿到文档当前版本及真实字段（如 `身高 = 172`、`体重 = 71`、`BMI = 24.00 [自动计算]`、字典选项及只读状态）。
2. **提交差异预览**：针对“将身高改为 170、体重改为 70”或同步历史记录的请求，AI 调用 `editor_preview_changes` 提交字段级变更，服务端校验版本一致性与数值范围后返回复核链接。
3. **医生落笔定稿**：医生在右侧核对修改前后值，点击「确认应用到草稿」后写入草稿，**BMI 自动联动重算为 `24.22`** 并保留修订留痕；随时可一键整批撤销。

## 在线示例

**[打开落笔成历在线示例](https://8.222.136.184:5090/scenario.html)**，直接体验合成病历编辑与 AI 助手。

## 本地快速体验

安装 **[.NET 10 SDK](https://dotnet.microsoft.com/)**，从仓库根目录运行：

~~~powershell
dotnet build .\ChartQuill.slnx
~~~

该命令构建 MCP 协议库。可通过 `IEditorToolExecutor` 接入已有编辑器服务。病历编辑、语音和人工复核可以在上方的在线示例中体验。

## 接入 MCP

任何支持 **Streamable HTTP** 或 **stdio** 的 AI 客户端（Claude Desktop、Cursor、Codex 或自研医生端 Agent）均可连接已运行的病历服务，并使用客户端自身的模型能力。

### 方式一：Streamable HTTP（推荐）

服务地址：`http://127.0.0.1:5090/mcp`

```powershell
# 以 Codex CLI 为例
codex mcp add chartquill --url http://127.0.0.1:5090/mcp
```

### 方式二：stdio 桥接（通用 MCP 客户端）

需要 Node.js 20+，将脚本路径替换为本机仓库的绝对路径：

```json
{
  "mcpServers": {
    "chartquill": {
      "command": "node",
      "args": [
        "C:/path/to/ChartQuill/scripts/Connect-EditorMcp.mjs",
        "http://127.0.0.1:5090/mcp"
      ]
    }
  }
}
```

### 暴露的结构化工具

| 工具 | 用途 | 安全约束 |
| --- | --- | --- |
| `editor_inspect_document` | 读取当前病历版本号、字段稳定标识、显示值/编码值、选项列表及只读/校验规则 | 只读 |
| `editor_preview_changes` | 基于当前文档版本提交一批结构化字段修改，返回差异明细与人工复核链接 | 仅生成 10 分钟有效的预览批次，不直接改写草稿 |
| `editor_validate` | 运行模板的必填与数值范围校验，返回结构化质控结果 | 只读 |

## 与医生站 / HIS 系统集成

ChartQuill 定位为可嵌入现有医疗信息系统的轻量级结构化内核，覆盖 **B/S、C/S 与老旧原生客户端**四类主流医生站形态，并提供标准的 HIS 业务数据与医师权限对接入口：

### 1. 多端宿主嵌入方式

| 目标医生站形态 | 推荐接入方式 | 关键接口 / 模块 |
| --- | --- | --- |
| **B/S Web 医生站（Vue / React / JS）** | 引入 TypeScript / WASM 接入层或直接对接 HTTP API，以组件方式嵌入现有门诊/住院医生站 | `ChartQuill.Wasm`（`chartquill-writer-compat.ts`）、`/api/emr/*` |
| **现代 .NET C/S 桌面（WPF / WinForms / Avalonia）** | 直接引用 `ChartQuillDesktopControl`，实现 3 个画布回调（`BeginPage` / `ExecuteCommand` / `EndPage`）对接 SkiaSharp / GDI+，或直接使用内置 SVG 渲染器 | `ChartQuill.DesktopHost`（`IChartQuillCanvasSurface`） |
| **混合 C/S 桌面（WebView2 / CEF）** | 在桌面壳内加载 Web 病历工作台，与 B/S 医生站复用同一套页面与交互逻辑 | `ChartQuill.WebPreview` + `ChartQuill.DesktopHost` |
| **传统原生 HIS（C++ MFC / Qt / Delphi / PowerBuilder）** | 通过 `dotnet publish -p:PublishAot=true` 编译为无运行时依赖的原生 DLL，使用标准 C-ABI 调用 | `ChartQuill_Create` / `ChartQuill_LoadXmlUtf8` / `ChartQuill_SaveToUtf8` / `ChartQuill_GetLayoutJsonUtf8` |

### 2. 与 HIS / 业务数据打通

- **HIS 双向数据绑定（`ValueBinding`）**：模板字段可声明外部数据源与绑定路径（如 `DataSource="INP_PATIENT_DS"`、`BindingPath="patientName"`）。医生站可通过数据源接口（`/api/emr/bind-datasource`、`write-datasource-to-doc`、`write-doc-to-datasource`）实现**从 HIS 自动回填患者主索引/体征/检验结果**，以及**将结构化病历写回 HIS / CDR**。
- **医师登录态与四级审签联动**：由医生站传入当前登录医师信息与职称权限等级（`/api/emr/login` / `EmrUserLoginInfo`），自动驱动住院、主治、副主任、主任四级医师红蓝留痕与只读保护。
- **连续病程与模板往返**：提供病程子文档追加、定位与锁定接口（`AppendSubDocuments` / `GetAllSubDocumentIDs` / `/api/emr/subdocs`），并支持 XML / JSON / HTML / 纯文本 / PDF 导出，便于对接既有模板库与电子归档系统。
- **服务端无头质控与提取**：业务后端可直接引用零依赖的 `ChartQuill.Core`，在服务端执行结构化字段提取、自动化质控校验与无头排版。

## 架构与模块

| 项目 | 核心职责 | 典型集成方式 |
| --- | --- | --- |
| [ChartQuill.WebPreview](src/ChartQuill.WebPreview) | 医生端 Web 工作台、本机草稿存储、AI 复核面板与语音/模型代理 API | B/S 工作台集成参考 |
| [ChartQuill.Mcp](src/ChartQuill.Mcp) | MCP 协议实现与结构化字段工具目录 | 对接外部 AI 智能体与院内临床 Copilot |
| [ChartQuill.Wasm](src/ChartQuill.Wasm) | WebAssembly 互操作与 TypeScript 接入层（`chartquill-writer-compat.ts`） | 集成至 Vue / React 等前端框架 |
| [ChartQuill.DesktopHost](src/ChartQuill.DesktopHost) | 桌面端宿主控件与 Native AOT C-ABI 原生导出接口 | 集成至 WPF / WinForms / WebView2 / C++ 客户端 |
| [tests](tests) | 核心引擎验收测试套件与浏览器端到端回归测试 | 持续验证文档往返、分页、选区与打印 |

## 医疗合规与使用声明

> [!IMPORTANT]
> 当前仓库内置的工作台样例与 MCP 演示均基于**合成病历数据**，面向开发、技术验证与二次集成。将 ChartQuill 接入真实医疗机构 HIS/EMR 生产环境时，需由部署方补齐医院身份认证、患者就诊级授权范围校验、审计日志与合规电子审签流程。

## 许可协议

ChartQuill 的原创代码采用 [MIT + NO CLAUDE（MITNC-1.0）](LICENSE) 许可公开源码。第 2 条明确排除 Anthropic 等特定主体。使用、修改和再分发须遵守完整许可条款。第三方组件保留各自的许可。
