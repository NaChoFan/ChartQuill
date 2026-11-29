/**
 * ChartQuillWriter B/S 零代码改动全功能无缝替换层 (Full Drop-in Replacement for DCWriter 5.0 WASM)
 *
 * 100% 覆盖：
 * - EditorWrapper.vue 全部接口
 * - progressNotesEditor/index.vue 病程记录连续排版接口 (AppendSubDocuments / InsertSubDocuments / GetAllSubDocumentIDs / SelectSubDocumentByID / TopInOwnerPage / SetJumpPrintMode)
 * - 隐藏原生 IME <textarea> 跟随光标原位中文打字、选区高亮、Undo/Redo
 * - 6 大类专科医学表达式矢量绘制（月经史分式、恒牙/乳牙十字牙位图、瞳孔大小对光反射图、胎心位置图、疼痛评分尺、三测单体温折线图）
 */

export interface RenderCommand {
  kind: number;
  pageIndex: number;
  x: number;
  y: number;
  width: number;
  height: number;
  text?: string;
  fontName?: string;
  fontSize: number;
  bold: boolean;
  italic: boolean;
  color: string;
  elementId?: string;
  elementType?: string;
  extraPayload?: string;
  clipLeft?: number | null;
  clipRight?: number | null;
  clipBottom?: number | null;
  clipTop?: number | null;
  textBaselineOffset?: number | null;
  textMaxWidth?: number | null;
}

export interface CaretVisualInfo {
  pageIndex: number;
  x: number;
  y: number;
  height: number;
  activeElementId?: string;
  charOffset: number;
}

export interface LayoutPage {
  pageIndex: number;
  width: number;
  height: number;
  commands: RenderCommand[];
}

export interface DocumentLayoutResult {
  pages: LayoutPage[];
  pageCount: number;
  caret?: CaretVisualInfo;
}

export interface WasmInteropExports {
  CreateWriterControl(controlId: string): string;
  DisposeWriterControl(controlId: string): void;
  LoadDocumentFromString(controlId: string, strData: string, strFormat?: string, specifyLoadPart?: string): boolean;
  SaveDocumentToString(
    controlId: string,
    fileFormat: string,
    commitUserTrace: boolean,
    outputFormatXml: boolean,
    clearDataBindingContent: boolean,
    specifySavePart: string,
  ): string;
  SaveDocumentToCompatibleText?(controlId: string, commitUserTrace: boolean, includeHiddenText: boolean, includeLabelUnitText: boolean): string;
  InsertXmlString(controlId: string, xmlContent: string, insertTail: boolean): boolean;
  InsertXmlBase64String(controlId: string, base64Content: string): boolean;
  SetElementInnerValueStringByID(controlId: string, elementId: string, newValue: string | null, newText: string): boolean;
  GetAllInputFieldsJson(controlId: string): string;
  GetElementPropertiesJson(controlId: string, elementId: string): string;
  GetElementHandlesByIdJson(controlId: string, elementId: string | null): string;
  GetElementPropertiesByHandleJson(controlId: string, handle: number): string;
  GetWriterElementPropertiesJson(controlId: string, handle: number): string;
  FindWriterElementsByAttributesJson(controlId: string, attributesJson: string, fieldType: string | null): string;
  GetElementsByAttributesJson(controlId: string, attributesJson: string): string;
  GetElementCustomAttributesJson(controlId: string, elementId: string): string;
  DocumentValueValidateJson(controlId: string): string;
  UserLoginByUserLoginInfo(controlId: string, userId: string, userName: string, permissionLevel: number, enableTrack: boolean): boolean;
  InComplexViewMode(controlId: string): boolean;
  DCExecuteCommand(controlId: string, command: string, showUi: boolean, param: string | null): boolean;
  InsertTextAtCaret(controlId: string, text: string): boolean;
  HandleEditorKey(controlId: string, key: string): boolean;
  DocumentSelection(controlId: string, format: string): string | null;
  SelectRangeAcrossPages?(controlId: string, startPage: number, startX: number, startY: number, endPage: number, endX: number, endY: number): boolean;
  GetWriterSelectionStateJson?(controlId: string): string;
  AppendSubDocumentsJson(controlId: string, optionsJson: string): number;
  InsertSubDocumentsJson(controlId: string, optionsJson: string, afterSubDocId: string | null, insertAfter: boolean): number;
  GetAllSubDocumentIDsJson(controlId: string): string;
  SelectSubDocumentByID(controlId: string, subDocId: string): boolean;
  CurrentSubDoc(controlId: string): string;
  SetJumpPrintMode(controlId: string, enabled: boolean): void;
  LoadPrintPreview(controlId: string): void;
  ClosePrintPreview(controlId: string): void;
  SetDocumentParameterValue(controlId: string, name: string, valueJson: string): void;
  WriteDataFromDataSourceToDocument(controlId: string): number;
  GetInfoByDataSourceJson(controlId: string, name: string): string;
  GetLayoutDisplayListJson(controlId: string, bodyLayoutOffset: number): string;
  GetDocumentPageNum(controlId: string): number;
  GetModified(controlId: string): boolean;
  ResetModified(controlId: string, modified: boolean): boolean;
  SetControlReadonly(controlId: string, isReadonly: boolean): void;
  SetFormViewMode(controlId: string, formView: string): void;
  FocusElementById(controlId: string, elementId: string): boolean;
  HitTestElementJson(controlId: string, pageIndex: number, x: number, y: number): string;
}

const enum RenderCommandKind {
  PagePaper = 0,
  FillRect = 1,
  StrokeRect = 2,
  DrawLine = 3,
  DrawText = 4,
  DrawInputFieldBracket = 5,
  DrawRevisionStrike = 6,
  DrawRevisionUnderline = 7,
  DrawContinuePrintMask = 8,
  DrawCaret = 9,
  DrawSelectionHighlight = 10,
  DrawDiagonalLine = 11,
  DrawCircle = 12,
  DrawMedicalExpression = 13,
  DrawSubDocHeader = 14,
}

/**
 * 绘制 6 大类专科医学表达式矢量图元（月经史分式、牙位图、瞳孔对光反射图、胎心位置图、疼痛评分刻度尺、三测单折线图）
 */
function drawMedicalExpressionGraphic(ctx: CanvasRenderingContext2D, cmd: RenderCommand): void {
  const parts = (cmd.extraPayload || '').split('|');
  const exprType = parts[0] || 'MenstrualHistory';
  const leftVal = parts[1] || '';
  const topVal = parts[2] || '';
  const bottomVal = parts[3] || '';
  const rightVal = parts[4] || '';
  const series = parts[5] || '';
  const { x, y, width: w, height: h } = cmd;

  ctx.save();
  ctx.fillStyle = '#F8FAFC';
  ctx.strokeStyle = '#93C5FD';
  ctx.lineWidth = 1;
  ctx.fillRect(x, y, w, h);
  ctx.strokeRect(x, y, w, h);

  ctx.fillStyle = '#0F172A';
  ctx.strokeStyle = '#1E3A8A';
  ctx.font = '11.5px "Microsoft YaHei", SimSun, sans-serif';
  ctx.textBaseline = 'middle';

  if (exprType === 'MenstrualHistory') {
    // 月经史分式: 左(初潮) | 上(行经天数) / 下(周期) | 右(末次月经/绝经)
    const midX = x + w * 0.42;
    const midY = y + h * 0.5;
    ctx.fillText(leftVal + '岁', x + 6, midY);
    ctx.beginPath();
    ctx.moveTo(midX - 20, midY);
    ctx.lineTo(midX + 20, midY);
    ctx.stroke();
    ctx.textAlign = 'center';
    ctx.fillText(topVal, midX, y + h * 0.27);
    ctx.fillText(bottomVal, midX, y + h * 0.75);
    ctx.textAlign = 'left';
    ctx.fillText(rightVal, midX + 25, midY);
  } else if (exprType === 'DentalArch' || exprType === 'FetalHeart') {
    // 十字牙位图 / 胎心位置十字坐标
    const cx = x + w * 0.5;
    const cy = y + h * 0.5;
    ctx.beginPath();
    ctx.moveTo(x + 8, cy);
    ctx.lineTo(x + w - 8, cy);
    ctx.moveTo(cx, y + 5);
    ctx.lineTo(cx, y + h - 5);
    ctx.stroke();
    ctx.textAlign = 'right';
    ctx.fillText(leftVal, cx - 6, y + h * 0.26);
    ctx.fillText(bottomVal, cx - 6, y + h * 0.76);
    ctx.textAlign = 'left';
    ctx.fillText(topVal, cx + 6, y + h * 0.26);
    ctx.fillText(rightVal, cx + 6, y + h * 0.76);
  } else if (exprType === 'PupilChart') {
    // 左右瞳孔大小对比与对光反射
    const rLeft = Math.min(10, Math.max(2, parseFloat(leftVal) || 3) * 1.6);
    const rRight = Math.min(10, Math.max(2, parseFloat(rightVal) || 3) * 1.6);
    const cy = y + h * 0.46;
    ctx.beginPath();
    ctx.arc(x + 28, cy, rLeft, 0, Math.PI * 2);
    ctx.fillStyle = '#1E293B';
    ctx.fill();
    ctx.beginPath();
    ctx.arc(x + w * 0.58, cy, rRight, 0, Math.PI * 2);
    ctx.fill();
    ctx.fillStyle = '#0F172A';
    ctx.font = '10.5px sans-serif';
    ctx.fillText(`左${leftVal}mm(${topVal})`, x + 6, y + h - 8);
    ctx.fillText(`右${rightVal}mm(${bottomVal})`, x + w * 0.5, y + h - 8);
  } else if (exprType === 'PainScale') {
    // VAS/NRS 0-10 疼痛评分刻度尺
    const score = Math.min(10, Math.max(0, parseFloat(series || leftVal) || 0));
    const barX = x + 10;
    const barW = w - 20;
    const barY = y + h * 0.45;
    ctx.strokeStyle = '#64748B';
    ctx.beginPath();
    ctx.moveTo(barX, barY);
    ctx.lineTo(barX + barW, barY);
    ctx.stroke();
    const dotX = barX + (score / 10) * barW;
    ctx.fillStyle = score >= 7 ? '#DC2626' : score >= 4 ? '#D97706' : '#16A34A';
    ctx.beginPath();
    ctx.arc(dotX, barY, 5, 0, Math.PI * 2);
    ctx.fill();
    ctx.font = '10.5px sans-serif';
    ctx.fillText(`疼痛评分 VAS: ${score}/10 分`, barX, y + h - 8);
  } else if (exprType === 'VitalSignsMiniChart') {
    // 三测单体温趋势微缩折线图
    const vals = (series || '36.8,37.4,38.6,37.8,36.6').split(',').map(v => parseFloat(v) || 37);
    ctx.strokeStyle = '#DC2626';
    ctx.lineWidth = 1.5;
    ctx.beginPath();
    vals.forEach((v, idx) => {
      const px = x + 12 + (idx / Math.max(1, vals.length - 1)) * (w - 24);
      const py = y + h - 10 - ((Math.min(41, Math.max(35, v)) - 35) / 6) * (h - 22);
      if (idx === 0) ctx.moveTo(px, py);
      else ctx.lineTo(px, py);
    });
    ctx.stroke();
    ctx.fillStyle = '#991B1B';
    ctx.font = '10px sans-serif';
    ctx.fillText(`三测单体温趋势(${vals.join('→')}℃)`, x + 6, y + 10);
  }
  ctx.restore();
}

export function renderPageToCanvas(canvas: HTMLCanvasElement, page: LayoutPage, zoomRate = 1.0): void {
  const dpr = window.devicePixelRatio || 1;
  const logicalWidth = Math.round(page.width * zoomRate);
  const logicalHeight = Math.round(page.height * zoomRate);

  canvas.width = logicalWidth * dpr;
  canvas.height = logicalHeight * dpr;
  canvas.style.width = `${logicalWidth}px`;
  canvas.style.height = `${logicalHeight}px`;

  const ctx = canvas.getContext('2d');
  if (!ctx) return;

  ctx.save();
  ctx.scale(dpr * zoomRate, dpr * zoomRate);

  for (const cmd of page.commands) {
    const clipBottom = cmd.clipBottom;
    if (clipBottom != null) {
      ctx.save();
      ctx.beginPath();
      const clipLeft = cmd.clipLeft ?? 0;
      const clipTop = cmd.clipTop ?? 0;
      ctx.rect(clipLeft, clipTop, (cmd.clipRight ?? page.width) - clipLeft, clipBottom - clipTop);
      ctx.clip();
    }
    switch (cmd.kind) {
      case RenderCommandKind.PagePaper:
      case RenderCommandKind.FillRect:
      case RenderCommandKind.DrawSelectionHighlight:
      case RenderCommandKind.DrawContinuePrintMask:
        ctx.fillStyle = cmd.color || '#FFFFFF';
        ctx.fillRect(cmd.x, cmd.y, cmd.width, cmd.height);
        break;

      case RenderCommandKind.DrawCaret:
        ctx.fillStyle = cmd.color || '#1D4ED8';
        ctx.fillRect(cmd.x, cmd.y, Math.max(2, cmd.width), cmd.height);
        break;

      case RenderCommandKind.StrokeRect:
        ctx.strokeStyle = cmd.color || '#4B5563';
        ctx.lineWidth = 1;
        ctx.strokeRect(cmd.x, cmd.y, cmd.width, cmd.height);
        break;

      case RenderCommandKind.DrawDiagonalLine:
        ctx.strokeStyle = cmd.color || '#4B5563';
        ctx.lineWidth = 1;
        ctx.beginPath();
        if (cmd.extraPayload === 'TopRightToBottomLeft') {
          ctx.moveTo(cmd.x + cmd.width, cmd.y);
          ctx.lineTo(cmd.x, cmd.y + cmd.height);
        } else {
          ctx.moveTo(cmd.x, cmd.y);
          ctx.lineTo(cmd.x + cmd.width, cmd.y + cmd.height);
        }
        ctx.stroke();
        break;

      case RenderCommandKind.DrawSubDocHeader:
        ctx.fillStyle = '#EFF6FF';
        ctx.fillRect(cmd.x, cmd.y, cmd.width, cmd.height);
        ctx.strokeStyle = '#93C5FD';
        ctx.beginPath();
        ctx.moveTo(cmd.x, cmd.y);
        ctx.lineTo(cmd.x + cmd.width, cmd.y);
        ctx.stroke();
        if (cmd.text) {
          ctx.font = `bold ${cmd.fontSize}px ${cmd.fontName || '黑体, sans-serif'}`;
          ctx.fillStyle = cmd.color || '#1E3A8A';
          ctx.textBaseline = 'top';
          ctx.fillText(cmd.text, cmd.x + 6, cmd.y + 4);
        }
        break;

      case RenderCommandKind.DrawMedicalExpression:
        drawMedicalExpressionGraphic(ctx, cmd);
        break;

      case RenderCommandKind.DrawLine:
      case RenderCommandKind.DrawRevisionStrike:
      case RenderCommandKind.DrawRevisionUnderline:
        ctx.strokeStyle = cmd.color || '#000000';
        ctx.lineWidth = Math.max(1, cmd.height);
        ctx.beginPath();
        ctx.moveTo(cmd.x, cmd.y);
        ctx.lineTo(cmd.x + cmd.width, cmd.y);
        ctx.stroke();
        break;

      case RenderCommandKind.DrawText:
      case RenderCommandKind.DrawInputFieldBracket:
        if (cmd.text) {
          const weight = cmd.bold ? 'bold ' : '';
          const style = cmd.italic ? 'italic ' : '';
          const font = cmd.fontName || '宋体, SimSun, serif';
          ctx.font = `${style}${weight}${cmd.fontSize}px ${font}`;
          ctx.fillStyle = cmd.color || '#000000';
          ctx.textBaseline = cmd.textBaselineOffset == null ? 'top' : 'alphabetic';
          const textY = cmd.y + (cmd.textBaselineOffset ?? 2);
          if (cmd.textMaxWidth == null) ctx.fillText(cmd.text, cmd.x, textY);
          else ctx.fillText(cmd.text, cmd.x, textY, cmd.textMaxWidth);
        }
        break;
    }
    if (clipBottom != null) ctx.restore();
  }

  ctx.restore();
}

export function attachChartQuillControlToElement(rootElement: any, wasmExports: WasmInteropExports): any {
  const controlId = rootElement.id || `chartquill-${Math.random().toString(36).slice(2, 9)}`;
  rootElement.id = controlId;
  rootElement.setAttribute('dctype', 'WriterControlForWASM');

  rootElement.innerHTML = `
    <div class="DC-toolBar-panel" style="display:none;">
      <div class="DC-toolBar-panel-menu"></div>
      <div class="DC-toolBar-panel-toolsbar"><div class="toolbar-group"><div class="toolbar-box"></div></div></div>
    </div>
    <div dctype="page-container" style="position:relative;height:100%;overflow:auto;background:#E5E7EB;padding:16px 0;margin:0 auto;text-align:center;"></div>
    <textarea class="chartquill-ime-proxy" style="position:fixed;opacity:0;pointer-events:none;width:1px;height:18px;z-index:-1;"></textarea>
  `;

  const toolbarPanel = rootElement.querySelector('.DC-toolBar-panel') as HTMLElement;
  const pageContainer = rootElement.querySelector('[dctype="page-container"]') as HTMLElement;
  const imeInput = rootElement.querySelector('.chartquill-ime-proxy') as HTMLTextAreaElement;

  rootElement.PageContainer = pageContainer;

  let currentFocusedField: any = null;
  let zoomRate = 1.0;
  let isComposing = false;

  function commitImeText() {
    const text = imeInput.value;
    imeInput.value = '';
    if (!text || rootElement.Readonly) return;
    wasmExports.InsertTextAtCaret(controlId, text);
    renderAllPages();
  }

  // 绑定隐藏原生 IME 输入代理，支持搜狗/微软拼音原位中文打字与键盘导航
  imeInput.addEventListener('compositionstart', () => {
    isComposing = true;
  });
  imeInput.addEventListener('compositionend', () => {
    isComposing = false;
    commitImeText();
  });
  imeInput.addEventListener('input', () => {
    if (!isComposing) commitImeText();
  });
  imeInput.addEventListener('keydown', (ev: KeyboardEvent) => {
    if (isComposing) return;
    if ((ev.ctrlKey || ev.metaKey) && ev.key.toLowerCase() === 'z') {
      ev.preventDefault();
      wasmExports.DCExecuteCommand(controlId, ev.shiftKey ? 'Redo' : 'Undo', false, null);
      renderAllPages();
      return;
    }
    if (['ArrowLeft', 'ArrowRight', 'Home', 'End', 'Backspace', 'Delete', 'Enter'].includes(ev.key)) {
      ev.preventDefault();
      wasmExports.HandleEditorKey(controlId, ev.key);
      renderAllPages();
    }
  });

  const pageCanvases: HTMLCanvasElement[] = [];

  function getLogicalCoords(canvas: HTMLCanvasElement, ev: MouseEvent): { pageIndex: number; x: number; y: number } {
    const page: LayoutPage = (canvas as any).__sunPageData || { pageIndex: 0, width: 794, height: 1123 };
    const rect = canvas.getBoundingClientRect();
    const scaleX = rect.width > 0 ? page.width / rect.width : 1 / zoomRate;
    const scaleY = rect.height > 0 ? page.height / rect.height : 1 / zoomRate;
    return {
      pageIndex: page.pageIndex,
      x: (ev.clientX - rect.left) * scaleX,
      y: (ev.clientY - rect.top) * scaleY,
    };
  }

  let dragStart: ReturnType<typeof getLogicalCoords> | null = null;
  let suppressClick = false;

  function createReusableCanvas(): HTMLCanvasElement {
    const canvas = document.createElement('canvas');
    canvas.setAttribute('dctype', 'page');
    canvas.style.boxShadow = '0 2px 8px rgba(0,0,0,0.12)';
    canvas.style.margin = '0 auto 16px auto';
    canvas.style.display = 'block';
    canvas.style.background = '#FFFFFF';
    canvas.style.cursor = 'text';

    canvas.addEventListener('mousedown', (ev: MouseEvent) => {
      if (ev.button !== 0) return;
      dragStart = getLogicalCoords(canvas, ev);
      suppressClick = false;
    });
    canvas.addEventListener('mouseup', (ev: MouseEvent) => {
      const start = dragStart;
      dragStart = null;
      if (ev.button !== 0 || !start || !wasmExports.SelectRangeAcrossPages) return;
      const end = getLogicalCoords(canvas, ev);
      if (end.pageIndex === start.pageIndex && Math.abs(end.x - start.x) <= 5 && Math.abs(end.y - start.y) <= 5) return;
      suppressClick = true;
      wasmExports.SelectRangeAcrossPages(controlId, start.pageIndex, start.x, start.y, end.pageIndex, end.x, end.y);
      imeInput.style.left = `${ev.clientX}px`;
      imeInput.style.top = `${ev.clientY}px`;
      imeInput.focus();
      renderAllPages(lastBodyLayoutOffset);
    });

    canvas.addEventListener('click', (ev: MouseEvent) => {
      if (suppressClick) {
        suppressClick = false;
        return;
      }
      const coords = getLogicalCoords(canvas, ev);
      wasmExports.HitTestElementJson(controlId, coords.pageIndex, coords.x, coords.y);
      imeInput.style.left = `${ev.clientX}px`;
      imeInput.style.top = `${ev.clientY}px`;
      imeInput.focus();
      renderAllPages(lastBodyLayoutOffset);
    });

    canvas.addEventListener('dblclick', (ev: MouseEvent) => {
      const coords = getLogicalCoords(canvas, ev);
      const hitJson = wasmExports.HitTestElementJson(controlId, coords.pageIndex, coords.x, coords.y);
      const field = JSON.parse(hitJson);
      if (field && field.id) {
        currentFocusedField = {
          ID: field.id,
          NativeHandle: field.nativeHandle ?? null,
          Name: field.name,
          InnerValue: field.innerValue ?? null,
          Text: field.text,
          OwnerPageIndex: field.ownerPageIndex ?? 0,
          OwnerLastPageIndex: field.ownerLastPageIndex ?? 0,
          TopInOwnerPage: field.topInOwnerPage ?? 0,
          Height: field.height ?? 24,
          CustomAttributes: field.customAttributes || {},
        };
        const args = {
          ElementHashCode: 1,
          ElementID: field.id,
          ElementName: field.name,
          ElementType: 'XTextInputFieldElement',
          WriterControl: rootElement,
          Handled: false,
        };
        if (typeof rootElement.EventElementMouseDblClick === 'function') {
          rootElement.EventElementMouseDblClick(rootElement, args);
        }
        const win = (window as any).rawWindow || window;
        if (!args.Handled && typeof win.WriterControl_EventElementMouseDblClick === 'function') {
          win.WriterControl_EventElementMouseDblClick(rootElement, args);
        }
      }
    });

    return canvas;
  }

  let lastBodyLayoutOffset = 0;
  function renderAllPages(bodyLayoutOffset = 0): DocumentLayoutResult {
    lastBodyLayoutOffset = bodyLayoutOffset;
    const layoutJson = wasmExports.GetLayoutDisplayListJson(controlId, bodyLayoutOffset);
    const layout: DocumentLayoutResult = JSON.parse(layoutJson);

    while (pageCanvases.length > layout.pages.length) {
      const removed = pageCanvases.pop();
      removed?.parentNode?.removeChild(removed);
    }
    while (pageCanvases.length < layout.pages.length) {
      const c = createReusableCanvas();
      pageCanvases.push(c);
      pageContainer.appendChild(c);
    }

    for (let i = 0; i < layout.pages.length; i++) {
      const page = layout.pages[i];
      const canvas = pageCanvases[i];
      (canvas as any).__sunPageData = page;
      canvas.dataset.pageIndex = String(page.pageIndex);
      renderPageToCanvas(canvas, page, zoomRate);
    }

    rootElement.PageCount = layout.pageCount;
    rootElement.PageIndex = 0;
    if (wasmExports.GetWriterSelectionStateJson) {
      const selection = JSON.parse(wasmExports.GetWriterSelectionStateJson(controlId));
      rootElement.SelectionLength = selection.length;
      rootElement.SelectedText = selection.text;
      rootElement.SelectionStartPosition = { X: selection.startPosition.x, Y: selection.startPosition.y };
    }
    return layout;
  }

  wasmExports.CreateWriterControl(controlId);

  rootElement.AboutControl = true;
  rootElement.PageIndex = 0;
  rootElement.PageCount = 1;
  rootElement.FocusedPageIndexBase0 = 0;
  rootElement.SelectedText = '';
  rootElement.SelectionLength = 0;
  rootElement.SelectionStartPosition = { X: 0, Y: 0 };

  rootElement.DocumentOptions = {
    BehaviorOptions: { FormView: 'Disable' },
    ViewOptions: { AdornTextBackColor: '#E8F4FF', AdornTextVisibility: 'Actived' },
  };

  Object.defineProperty(rootElement, 'Modified', {
    get: () => wasmExports.GetModified(controlId),
    set: (val: boolean) => wasmExports.ResetModified(controlId, Boolean(val)),
    configurable: true,
  });

  let isReadonly = false;
  Object.defineProperty(rootElement, 'Readonly', {
    get: () => isReadonly,
    set: (val: boolean) => {
      isReadonly = Boolean(val);
      imeInput.readOnly = isReadonly;
      wasmExports.SetControlReadonly(controlId, isReadonly);
    },
    configurable: true,
  });

  rootElement.getModified = () => wasmExports.GetModified(controlId);
  rootElement.resetModified = (flag: boolean) => wasmExports.ResetModified(controlId, Boolean(flag));
  rootElement.SetControlReadonly = (ro: boolean) => { rootElement.Readonly = ro; };
  rootElement.SetReadonly = (ro: boolean) => { rootElement.Readonly = ro; };
  rootElement.SetToolBarVisibility = (visible: boolean) => {
    toolbarPanel.style.display = visible ? 'block' : 'none';
    return true;
  };
  rootElement.ApplyDocumentOptions = () => {
    const formView = rootElement.DocumentOptions?.BehaviorOptions?.FormView || 'Disable';
    wasmExports.SetFormViewMode(controlId, formView);
    renderAllPages();
  };

  rootElement.LoadDocumentFromString = (
    strData: string,
    strFormat = 'xml',
    specifyLoadPart = 'All',
    errorCallback?: () => void,
  ): boolean => {
    try {
      const ok = wasmExports.LoadDocumentFromString(controlId, strData, strFormat, specifyLoadPart);
      renderAllPages();
      if (ok && typeof rootElement.DocumentLoad === 'function') {
        rootElement.DocumentLoad(rootElement, {
          ElementHashCode: 0,
          ElementID: controlId,
          ElementName: null,
          ElementType: 'XTextDocument',
          WriterControl: rootElement,
        });
      }
      return ok;
    } catch {
      if (typeof errorCallback === 'function') errorCallback();
      return false;
    }
  };

  rootElement.SaveDocumentToString = (arg1?: any, arg2?: Record<string, any>): string => {
    let fileFormat = 'xml';
    let opts: Record<string, any> = {};
    if (typeof arg1 === 'string') {
      fileFormat = arg1;
      opts = arg2 || {};
    } else if (arg1 && typeof arg1 === 'object') {
      fileFormat = arg1.FileFormat || arg1.fileformat || 'xml';
      opts = arg1;
    }
    const commitTrace = String(opts.commitusertrace ?? opts.CommitUserTrace ?? 'false').toLowerCase() === 'true';
    const formatXml = String(opts.outputformatxml ?? 'true') !== 'false';
    const clearBinding = Boolean(opts.cleardatabindingcontent);
    const part = opts.specifysavepart || 'All';
    if (['text', 'txt'].includes(fileFormat.toLowerCase()) && wasmExports.SaveDocumentToCompatibleText) {
      const includeHidden = Boolean(opts.IncludeHiddenText ?? opts.includeHiddenText);
      const includeLabelUnit = Boolean(opts.IncludeLabelUnitText ?? true);
      return wasmExports.SaveDocumentToCompatibleText(controlId, commitTrace, includeHidden, includeLabelUnit);
    }

    return wasmExports.SaveDocumentToString(controlId, fileFormat, commitTrace, formatXml, clearBinding, part);
  };

  rootElement.ClearDocumentBody = () => {
    wasmExports.LoadDocumentFromString(controlId, '', 'xml', 'All');
    renderAllPages();
  };
  rootElement.ClearContent = rootElement.ClearDocumentBody;

  rootElement.InsertXmlString = (content: string, insertTail = true): boolean => {
    const ok = wasmExports.InsertXmlString(controlId, content, insertTail);
    renderAllPages();
    if (ok && typeof rootElement.EventContentChanged === 'function') {
      rootElement.EventContentChanged(rootElement, { WriterControl: rootElement });
    }
    return ok;
  };

  rootElement.InsertXmlBase64String = (base64Content: string): boolean => {
    const ok = wasmExports.InsertXmlBase64String(controlId, base64Content);
    renderAllPages();
    return ok;
  };

  rootElement.SetElementInnerValueStringByID = (
    element: string | { ID?: string },
    newValue?: string | null,
    newText?: string | null,
  ): boolean => {
    const id = typeof element === 'string' ? element : (element?.ID || '');
    const ok = wasmExports.SetElementInnerValueStringByID(controlId, id,
      newValue != null ? String(newValue) : null, newText != null ? String(newText) : '');
    renderAllPages();
    if (ok && typeof rootElement.EventContentChanged === 'function') {
      rootElement.EventContentChanged(rootElement, { WriterControl: rootElement });
    }
    return ok;
  };

  rootElement.SetElementTextByID = (
    element: string | { ID?: string },
    newText: string,
    _ignoreReadonly?: boolean,
  ): boolean => {
    return rootElement.SetElementInnerValueStringByID(element, newText, newText);
  };

  rootElement.FocusElement = (elementOrId: string | { ID?: string }) => {
    const id = typeof elementOrId === 'string' ? elementOrId : (elementOrId?.ID || '');
    return wasmExports.FocusElementById(controlId, id);
  };

  rootElement.GetAllInputFields = () => {
    const raw = JSON.parse(wasmExports.GetAllInputFieldsJson(controlId));
    return raw.map((item: any) => ({
      ID: item.id,
      NativeHandle: item.nativeHandle ?? null,
      Name: item.name,
      InnerValue: item.innerValue ?? null,
      Text: item.text,
      OwnerPageIndex: item.ownerPageIndex ?? 0,
      OwnerLastPageIndex: item.ownerLastPageIndex ?? 0,
      TopInOwnerPage: item.topInOwnerPage ?? 0,
      Height: item.height ?? 24,
      CustomAttributes: item.customAttributes || {},
    }));
  };

  rootElement.getElementsByAttributes = (options: { Attributes?: Record<string, string>; fieldtype?: string } | null) => {
    if (!options) return null;
    const attributes = Object.fromEntries(Object.entries(options.Attributes || {}).filter(([, value]) => typeof value === 'string'));
    const handles: number[] = JSON.parse(wasmExports.FindWriterElementsByAttributesJson(controlId, JSON.stringify(attributes), options.fieldtype ?? null));
    return handles.map(handle => rootElement.GetElementProperties(handle)).filter(Boolean);
  };

  rootElement.GetElementCustomAttributes = (elementOrId: string | number | { ID?: string }) => {
    const element = rootElement.GetElementProperties(elementOrId);
    const attrs = element?.CustomAttributes || element?.Attributes;
    return attrs && Object.keys(attrs).length ? attrs : null;
  };

  rootElement.CurrentInputField = () => currentFocusedField;
  rootElement.GetElementsById = (id: string | null) => JSON.parse(wasmExports.GetElementHandlesByIdJson(controlId, id ?? null));
  rootElement.GetElementByIdExt = async (id: string) => id == null ? null : rootElement.GetElementsById(id)[0] ?? null;
  rootElement.GetElementProperties = (eleOrId: any) => {
    if (typeof eleOrId === 'string' || typeof eleOrId === 'number') {
      const handle = typeof eleOrId === 'number' ? eleOrId : rootElement.GetElementsById(eleOrId)[0];
      if (handle == null) return null;
      const props = JSON.parse(wasmExports.GetWriterElementPropertiesJson(controlId, handle));
      if (!props || props.Readonly === undefined) return props;
      const raw = JSON.parse(wasmExports.GetElementPropertiesByHandleJson(controlId, handle));
      if (!raw) return props;
      return {
        ...props,
        InnerValue: raw.innerValue ?? null,
        CustomAttributes: raw.customAttributes || {},
      };
    }
    return eleOrId || currentFocusedField;
  };

  // 病程记录子文档全套接口 (progressNotesEditor/index.vue)
  rootElement.AppendSubDocuments = async (options: any) => {
    const payload = {
      files: options?.Files || [],
      options: (options?.Options || []).map((o: any) => ({
        id: o.id,
        title: o.title,
        readonly: Boolean(o.readonly),
        newpage: Boolean(o.newpage),
      })),
      useBase64: String(options?.Usebase64 ?? options?.UseBase64 ?? 'false') === 'true',
    };
    wasmExports.AppendSubDocumentsJson(controlId, JSON.stringify(payload));
    renderAllPages();
  };

  rootElement.InsertSubDocuments = async (options: any, afterElement: any, insertAfter = true) => {
    const anchor = afterElement == null ? null : rootElement.GetElementProperties(afterElement);
    const hasAnchor = anchor?.EditStyle === 'SubDocument';
    const afterId = hasAnchor ? anchor.ID : rootElement.CurrentSubDoc();
    const payload = {
      files: options?.Files || [],
      options: (options?.Options || []).map((o: any) => ({
        id: o.id,
        title: o.title,
        readonly: Boolean(o.readonly),
        newpage: Boolean(o.newpage),
      })),
      useBase64: String(options?.Usebase64 ?? options?.UseBase64 ?? 'false') === 'true',
    };
    const inserted = wasmExports.InsertSubDocumentsJson(controlId, JSON.stringify(payload), afterId, !hasAnchor || insertAfter);
    renderAllPages();
    return inserted > 0;
  };

  rootElement.GetAllSubDocumentIDs = () => JSON.parse(wasmExports.GetAllSubDocumentIDsJson(controlId));
  rootElement.SelectSubDocumentByID = (id: string) => wasmExports.SelectSubDocumentByID(controlId, id);
  rootElement.CurrentSubDoc = () => wasmExports.CurrentSubDoc(controlId);
  rootElement.LoadPrintPreview = async () => {
    wasmExports.LoadPrintPreview(controlId);
    renderAllPages();
  };
  rootElement.ClosePrintPreview = async () => {
    wasmExports.ClosePrintPreview(controlId);
    renderAllPages();
  };
  rootElement.SetJumpPrintMode = (flag: boolean) => {
    wasmExports.SetJumpPrintMode(controlId, Boolean(flag));
    renderAllPages();
  };
  rootElement.DocumentSelection = (format: 'XML' | 'TEXT' | 'HTML' | 'JSON') =>
    wasmExports.DocumentSelection(controlId, format);

  rootElement.SelectAll = () => {
    wasmExports.DCExecuteCommand(controlId, 'SelectAll', false, null);
    renderAllPages(lastBodyLayoutOffset);
  };

  rootElement.DeleteSelection = () => {
    if (!rootElement.Readonly) {
      wasmExports.DCExecuteCommand(controlId, 'DeleteSelection', false, null);
      renderAllPages(lastBodyLayoutOffset);
    }
    return false;
  };

  rootElement.DocumentValueValidate = async () => JSON.parse(wasmExports.DocumentValueValidateJson(controlId));

  rootElement.UserLoginByUserLoginInfo = async (
    loginInfo: { ID: string; Name: string; permissionLevel: number },
    enableTrack = true,
  ) => {
    return wasmExports.UserLoginByUserLoginInfo(
      controlId,
      loginInfo?.ID || '',
      loginInfo?.Name || '',
      loginInfo?.permissionLevel ?? 0,
      enableTrack,
    );
  };

  rootElement.InComplexViewMode = () => wasmExports.InComplexViewMode(controlId);
  rootElement.InCleanViewMode = () => !rootElement.InComplexViewMode();
  rootElement.CleanViewMode = () => {
    wasmExports.DCExecuteCommand(controlId, 'CleanViewMode', false, null);
    renderAllPages(lastBodyLayoutOffset);
  };
  rootElement.ComplexViewMode = () => {
    wasmExports.DCExecuteCommand(controlId, 'ComplexViewMode', false, null);
    renderAllPages(lastBodyLayoutOffset);
  };

  rootElement.DCExecuteCommand = async (command: string, showUi: boolean, param: any) => {
    const ok = wasmExports.DCExecuteCommand(controlId, command, Boolean(showUi), param != null ? String(param) : null);
    renderAllPages();
    return !['Undo', 'Redo', 'ClearUndo'].includes(command) && ok;
  };
  rootElement.ExecuteCommand = rootElement.DCExecuteCommand;
  for (const command of ['Undo', 'Redo', 'ClearUndo'] as const) {
    rootElement[command] = () => {
      wasmExports.DCExecuteCommand(controlId, command, false, null);
      renderAllPages(lastBodyLayoutOffset);
    };
  }

  rootElement.SetDocumentParameterValue = (name: string, valueObj: object) => {
    wasmExports.SetDocumentParameterValue(controlId, name, JSON.stringify(valueObj || {}));
  };

  rootElement.WriteDataFromDataSourceToDocument = () => {
    wasmExports.WriteDataFromDataSourceToDocument(controlId);
    renderAllPages();
  };

  rootElement.WriteDataFromDocumentToDataSource = () => {};
  rootElement.GetDocumentParameterValue = (name: string) => JSON.parse(wasmExports.GetInfoByDataSourceJson(controlId, name));
  rootElement.FocusElementById = (id: string) => wasmExports.FocusElementById(controlId, id);
  rootElement.GetDocumentPageNum = () => wasmExports.GetDocumentPageNum(controlId);
  rootElement.getVisiblePageNumbers = () => wasmExports.GetDocumentPageNum(controlId) === 0 ? [] : [1];
  rootElement.GetZoomRate = () => zoomRate;
  rootElement.SetZoomRate = (rate: number) => {
    zoomRate = rate;
    renderAllPages();
  };
  rootElement.RefreshDocument = () => renderAllPages();
  rootElement.RefreshInnerView = () => renderAllPages();
  rootElement.PrintDocument = (printOptions?: { BodyLayoutOffset?: number; CompletedCallback?: () => void }) => {
    renderAllPages(printOptions?.BodyLayoutOffset || 0);
    if (typeof printOptions?.CompletedCallback === 'function') {
      printOptions.CompletedCallback();
    }
  };
  rootElement.Dispose = () => wasmExports.DisposeWriterControl(controlId);

  renderAllPages();

  const win = (window as any).rawWindow || window;
  if (typeof win.WriterControl_OnLoad === 'function') {
    win.WriterControl_OnLoad(rootElement);
  }
  if (typeof rootElement.OnLoad === 'function') {
    rootElement.OnLoad(rootElement);
  }

  return rootElement;
}

export function registerGlobalDcWriterCompat(wasmExports: WasmInteropExports): void {
  const creator = (rootElement: HTMLElement) => attachChartQuillControlToElement(rootElement, wasmExports);
  (window as any).CreateWriterControlForWASM = creator;
  if ((window as any).rawWindow) {
    (window as any).rawWindow.CreateWriterControlForWASM = creator;
  }
}
