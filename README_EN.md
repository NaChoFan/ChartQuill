<div align="center">

<img src="assets/readme/hero-banner-en.svg" alt="ChartQuill — AI-Native Structured EMR Engine" width="100%" />

<br />

![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4?style=flat-square&logo=dotnet)
![MCP](https://img.shields.io/badge/MCP-2025--11--25-14B8A6?style=flat-square)
![Hosts](https://img.shields.io/badge/Hosts-Web%20%7C%20WASM%20%7C%20Desktop-334155?style=flat-square)
[![License: MITNC-1.0](https://img.shields.io/badge/License-MITNC--1.0-22C55E?style=flat-square)](LICENSE)

<p><a href="README.md">简体中文</a> · <b>English</b></p>

**A source-available AI-native structured Electronic Medical Record (EMR) engine for physician workflows — editable, verifiable, and built for end-to-end AI collaboration.**
Make clinical records **machine-readable, syncable across visits, validatable, and reviewable**, so AI assists with precision while physicians stay in full control of every final commit.

[Why ChartQuill](#why-chartquill) · [AI Physician Workflows](#ai-physician-workflows) · [Human-in-the-Loop Flow](#human-in-the-loop-flow) · [Quick Start](#quick-start) · [MCP Integration](#mcp-integration) · [HIS & Workstation Integration](#his--clinical-workstation-integration) · [Architecture](#architecture)

</div>

---

<div align="center">
  <img src="assets/readme/chartquill-workbench.png" alt="ChartQuill Workbench: structured inpatient admission record with clinical vector graphics on the left, and AI/MCP field diff review panel on the right" width="100%" />
  <p><sub>Demo using a synthetic admission record. Left: structured clinical document canvas with auto-calculated fields, vector medical expressions, and 4-level physician revision views. Right: AI/MCP pending change review cards — edits are written to the draft only after the physician clicks Confirm.</sub></p>
</div>

## Why ChartQuill?

Generic rich-text editors store medical records as unstructured prose. Connecting AI to plain text quickly breaks clinical requirements: dictionary codes disappear, tables and pagination drift, validation rules are bypassed, and nobody can audit what changed.

**ChartQuill** is built from the ground up as an **AI-native structured clinical document engine**:

- **AI-Native Structured EMR Substrate**
  Every input field, coded dictionary option, checkbox/radio group, calculated expression (such as BMI and clinical scoring scales), table, and continuous progress note sub-document carries a stable node ID, data binding (`ValueBinding`), and validation rules. AI agents operate on **structured clinical semantics**, making historical record inspection, cross-visit syncing, and assisted drafting reliable.
- **Clinical-Grade Layout Engine (Pure `.NET 10`, Zero External Dependencies)**
  Built-in support for **6 families of clinical vector expressions** (menstrual history fraction, permanent/deciduous dental charts, pupillary light reflex diagram, fetal heart diagram, pain scale, and vital-sign temperature curves), **4-level physician revision tracking** (with Revision / Clean view toggle), repeating cross-page table headers, exact A4 pagination & jump printing, and XML / JSON / HTML / plain-text / PDF output.
- **Human-in-the-Loop Safety Boundary Built for Healthcare**
  AI never silently overwrites a clinical draft. Agents inspect real field schemas and document versions first, then submit version-locked **change previews (10-minute TTL)**. Physicians review before/after values and reasons before applying, with single-click batch undo and read-only field protection.
- **Multi-Modal Collaboration, Open MCP & Multi-Host Targets**
  Exposes standard **Streamable HTTP and stdio MCP** endpoints for Claude, Cursor, Codex, or custom clinical copilots. Built-in text chat and continuous interruptible voice dictation are just additional input channels on top of the same engine. One core powers the **Web Workbench**, **WASM / TypeScript SDK**, and **.NET / Native AOT Desktop Host**.

## AI Physician Workflows

ChartQuill is designed around real **physician-side AI EMR workflows**, providing the structured foundation needed for clinical collaboration:

| Physician Workflow | What Structured EMR Enables | How ChartQuill Supports It |
| --- | --- | --- |
| **AI Historical Record Inspection** | Parse structured XML/JSON documents and continuous progress note sub-documents to read past history, allergies, diagnoses, vitals, and coded values accurately — without fragile plain-text extraction | Built-in structured DOM, field inspection, and progress-note sub-document model; connect your hospital record store for multi-visit retrieval |
| **AI Historical Record Sync** | Carry forward valid prior fields during follow-ups, transfers, or progress notes using stable field IDs and data bindings, preserving dictionary codes and triggering recalculation & validation | Supports field-level batch preview diffs and one-click apply; deployers wire in their HIS/EMR historical data source |
| **AI-Assisted Drafting & QA** | Physicians collaborate via text chat, continuous interruptible voice, or external MCP agents; AI drafts into real template fields and runs required-field, range, and read-only checks | Included out of the box in the Web Workbench and MCP server; preview-first by default, with optional undoable auto-apply |
| **Revision Tracking & Clinical Delivery** | Confirmed AI-assisted edits enter 4-level physician revision tracking (Resident / Attending / Associate Chief / Chief), supporting Revision/Clean views, A4 printing, and XML/JSON/PDF export | Included out of the box in `ChartQuill.Core` and the Web Workbench |

## Human-in-the-Loop Flow

```mermaid
flowchart LR
    History["Historical Patient Records / HIS<br/>(XML · JSON · Structured Fields)"] -. Structured Read & Sync .-> Agent
    Doctor["Physician Input<br/>Manual Edit · Text · Voice"] --> WB["ChartQuill Web Workbench"]
    Agent["AI Agent / Clinical Copilot<br/>(External MCP Client or Built-in)"] -->|Streamable HTTP / stdio| MCP["ChartQuill.Mcp"]
    WB <--> Core["ChartQuill.Core<br/>Structured DOM · Validation · Formulas · Layout"]
    MCP -->|1. Inspect fields & version| Core
    MCP -->|2. Submit version-locked preview| Review["Pending Diff Review Panel<br/>(Before / After / Reason · 10m TTL)"]
    Review -->|3. Physician Apply / Batch Undo| Core
    Core --> Output["4-Level Revisions · XML / JSON / PDF Print"]
```

**Typical structured collaboration turn:**
1. **Inspect real schema**: The agent calls `editor_inspect_document` to retrieve the active document version and real fields (e.g., `Height = 172`, `Weight = 71`, `BMI = 24.00 [calculated]`, dictionary options, and read-only constraints).
2. **Submit diff preview**: Whether updating vitals or syncing historical fields, the agent calls `editor_preview_changes` with the expected document version. The server validates constraints and returns a review link.
3. **Physician confirms & commits**: The physician verifies each diff card in the workbench and clicks **Apply to Draft** — **BMI automatically recalculates to `24.22`** with revision tracking preserved, and the entire batch can be undone in one click.

## Live Demo

**[Open the ChartQuill live demo](https://8.222.136.184:5090/scenario.html)** to edit synthetic records and try the AI assistant. Each IP address gets 10 AI trial turns.

## Quick Start

Install the **[.NET 10 SDK](https://dotnet.microsoft.com/)** and run this command from the repository root:

~~~powershell
dotnet build .\ChartQuill.slnx
~~~

This builds the MCP protocol library. Use `IEditorToolExecutor` to connect an editor service. Try document editing, voice interaction, and change review in the live demo above.

## MCP Integration

Any **Streamable HTTP** or **stdio** MCP client (Claude Desktop, Cursor, Codex, or custom clinical agents) can connect to a running EMR workbench using its own model.

### Option 1: Streamable HTTP (Recommended)

Endpoint: `http://127.0.0.1:5090/mcp`

```powershell
# Example: Codex CLI
codex mcp add chartquill --url http://127.0.0.1:5090/mcp
```

### Option 2: stdio Bridge (Universal MCP Clients)

Requires Node.js 20+. Replace the script path with the absolute path in your local checkout:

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

### Exposed MCP Tools

| Tool | Purpose | Safety Boundary |
| --- | --- | --- |
| `editor_inspect_document` | Read current document version, stable node IDs, display/coded values, dictionary options, and validation/read-only rules | Read-only |
| `editor_preview_changes` | Submit structured field changes against the current version and receive item-by-item diffs plus a review link | Creates a 10-minute preview only; never mutates the draft directly |
| `editor_validate` | Run template required-field and numeric range checks on the active draft | Read-only |

## HIS & Clinical Workstation Integration

ChartQuill is built to embed cleanly into existing hospital information systems (HIS) and physician workstations across **B/S web apps, modern desktop apps, and legacy native C/S clients**:

### 1. Embedding Options by Workstation Type

| Target Workstation | Integration Pattern | Key Entry Points / Modules |
| --- | --- | --- |
| **B/S Web Workstations (Vue / React / JS)** | Embed via the TypeScript / WASM interop layer or connect over HTTP APIs inside existing outpatient/inpatient portals | `ChartQuill.Wasm` (`chartquill-writer-compat.ts`), `/api/emr/*` |
| **Modern .NET Desktop (WPF / WinForms / Avalonia)** | Reference `ChartQuillDesktopControl` directly and implement a minimal 3-method canvas adapter (`BeginPage` / `ExecuteCommand` / `EndPage`) for SkiaSharp or GDI+, or use the built-in SVG renderer | `ChartQuill.DesktopHost` (`IChartQuillCanvasSurface`) |
| **Hybrid Desktop (WebView2 / CEF)** | Host the web workbench inside a desktop shell while sharing a single UI codebase with B/S deployments | `ChartQuill.WebPreview` + `ChartQuill.DesktopHost` |
| **Legacy Native HIS (C++ MFC / Qt / Delphi / PowerBuilder)** | Publish with `dotnet publish -p:PublishAot=true` into a self-contained native DLL exposing standard C-ABI functions | `ChartQuill_Create` / `ChartQuill_LoadXmlUtf8` / `ChartQuill_SaveToUtf8` / `ChartQuill_GetLayoutJsonUtf8` |

### 2. HIS Data, Identity & Archive Wiring

- **Bidirectional HIS Data Binding (`ValueBinding`)**: Template fields bind to external HIS data sources and paths (e.g., `DataSource="INP_PATIENT_DS"`, `BindingPath="patientName"`). Workstations use `/api/emr/bind-datasource`, `write-datasource-to-doc`, and `write-doc-to-datasource` to **auto-populate patient demographics, vitals, and lab results from HIS** and **write structured clinical data back to HIS / CDR**.
- **Physician Identity & 4-Level Sign-off**: Pass the authenticated clinician's ID, name, and privilege tier (`/api/emr/login` / `EmrUserLoginInfo`) from your HIS session to drive 4-level revision tracking and edit protection automatically.
- **Progress Notes & Archive Round-Trip**: Manage multi-entry progress note sub-documents (`AppendSubDocuments` / `GetAllSubDocumentIDs` / `/api/emr/subdocs`) and round-trip XML, JSON, HTML, plain text, and PDF with existing template repositories and hospital archives.
- **Headless Backend QA & Extraction**: Reference the zero-dependency `ChartQuill.Core` library on the server for batch structured extraction, automated validation, and headless SVG/layout rendering.

## Architecture

| Project | Responsibility | Typical Integration |
| --- | --- | --- |
| [ChartQuill.WebPreview](src/ChartQuill.WebPreview) | Physician web workbench, local draft store, AI diff review panel, and voice/model proxy APIs | B/S workbench integration reference |
| [ChartQuill.Mcp](src/ChartQuill.Mcp) | MCP protocol server and structured field tool catalog | Connect external AI agents and clinical copilots |
| [ChartQuill.Wasm](src/ChartQuill.Wasm) | WebAssembly interop and TypeScript SDK (`chartquill-writer-compat.ts`) | Embed in Vue / React and modern web frontends |
| [ChartQuill.DesktopHost](src/ChartQuill.DesktopHost) | Desktop host control and Native AOT C-ABI exports | Integrate with WPF, WinForms, WebView2, or native C++ clients |
| [tests](tests) | Core engine acceptance suite and browser end-to-end regression tests | Verify serialization round-trips, pagination, selection, and printing |

## Medical Compliance Notice

> [!IMPORTANT]
> The built-in workbench samples and MCP demo operate exclusively on **synthetic medical records** for development, technical evaluation, and integration. Deploying ChartQuill in real hospital HIS/EMR environments requires the deployer to implement authentication, encounter-scoped authorization, audit logging, and compliant clinical e-signature workflows.

## License

The original code of ChartQuill is source-available under the [MIT + NO CLAUDE License (MITNC-1.0)](LICENSE). Section 2 excludes Anthropic and other specified parties. See the license for the full terms of use, modification and redistribution. Third-party components retain their own licenses.
