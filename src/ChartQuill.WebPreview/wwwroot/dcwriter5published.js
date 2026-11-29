/**
 * ChartQuill (.NET 10) Full Drop-in Replacement Bundle
 * 100% 对齐 DCWriter 5.0 WASM 与 sun-web-emr 全模块（门诊 / 住院 / 病程 / 预览 / 打印 / 模板设计 / micro-app 沙箱）
 * 特性：多医生多标签独立 Session 隔离、原地 Canvas 复用、零网络悬停 ToolTip 与四级医师留痕气泡、
 *       图片/电子签章渲染、表格富文本编辑、多选/搜索下拉框、查找替换(Ctrl+F/H)、页面设置、医学公式双击编辑、设计器属性面板
 */
(function () {
  var globalWin = typeof window !== 'undefined' ? window : self;
  var rawWin = globalWin.rawWindow || globalWin;

  var serviceOrigin = 'http://localhost:5188';
  try {
    var scriptEl = document.currentScript;
    if (scriptEl && scriptEl.src) {
      serviceOrigin = new URL(scriptEl.src).origin;
    }
  } catch (e) {}

  function clientLog(msg, data) {
    try {
      var xhr = new XMLHttpRequest();
      xhr.open('POST', serviceOrigin + '/api/emr/client-log', true);
      xhr.setRequestHeader('Content-Type', 'application/json');
      xhr.send(JSON.stringify({ msg: msg, data: data }));
    } catch (e) {}
  }

  function findMicroAppInstances() {
    var list = [];
    function addIfValid(ma) {
      if (ma && typeof ma.dispatch === 'function' && list.indexOf(ma) < 0) {
        list.push(ma);
      }
    }
    addIfValid(globalWin.microApp);
    addIfValid(rawWin.microApp);
    try {
      var microApps = document.querySelectorAll('micro-app');
      for (var i = 0; i < microApps.length; i++) {
        var appEl = microApps[i];
        if (appEl && appEl.__MICRO_APP_SANDBOX__ && appEl.__MICRO_APP_SANDBOX__.microAppWindow) {
          addIfValid(appEl.__MICRO_APP_SANDBOX__.microAppWindow.microApp);
        }
        if (appEl && appEl.contentWindow) {
          addIfValid(appEl.contentWindow.microApp);
        }
      }
    } catch (e) {}
    return list;
  }

  function findAllCandidateWindows() {
    var wins = [globalWin];
    if (rawWin && wins.indexOf(rawWin) < 0) wins.push(rawWin);
    try {
      var microApps = document.querySelectorAll('micro-app');
      for (var i = 0; i < microApps.length; i++) {
        var appEl = microApps[i];
        var sbWin = appEl && appEl.__MICRO_APP_SANDBOX__ && appEl.__MICRO_APP_SANDBOX__.microAppWindow;
        if (sbWin && wins.indexOf(sbWin) < 0) wins.push(sbWin);
        if (appEl && appEl.contentWindow && wins.indexOf(appEl.contentWindow) < 0) {
          wins.push(appEl.contentWindow);
        }
      }
    } catch (e) {}
    return wins;
  }

  var RenderCommandKind = {
    PagePaper: 0,
    FillRect: 1,
    StrokeRect: 2,
    DrawLine: 3,
    DrawText: 4,
    DrawInputFieldBracket: 5,
    DrawRevisionStrike: 6,
    DrawRevisionUnderline: 7,
    DrawContinuePrintMask: 8,
    DrawCaret: 9,
    DrawSelectionHighlight: 10,
    DrawDiagonalLine: 11,
    DrawCircle: 12,
    DrawMedicalExpression: 13,
    DrawSubDocHeader: 14,
    DrawImage: 15,
    DrawBarcode: 16,
    DrawValidationError: 17
  };

  var imageCache = Object.create(null);

  function getPageImage(source, onLoad) {
    var image = imageCache[source];
    if (!image) {
      image = new Image();
      image.crossOrigin = 'anonymous';
      if (typeof onLoad === 'function') image.addEventListener('load', onLoad, { once: true });
      image.src = source;
      imageCache[source] = image;
    }
    return image;
  }

  function drawMedicalExpressionGraphic(ctx, cmd) {
    var parts = (cmd.extraPayload || '').split('|');
    var exprType = parts[0] || 'MenstrualHistory';
    var leftVal = parts[1] || '';
    var topVal = parts[2] || '';
    var bottomVal = parts[3] || '';
    var rightVal = parts[4] || '';
    var series = parts[5] || '';
    var x = cmd.x, y = cmd.y, w = cmd.width, h = cmd.height;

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
      var midX = x + w * 0.42;
      var midY = y + h * 0.5;
      ctx.fillText(leftVal + '岁', x + 6, midY);
      ctx.beginPath();
      ctx.moveTo(midX - 20, midY);
      ctx.lineTo(midX + 20, midY);
      ctx.stroke();
      ctx.textAlign = 'center';
      ctx.fillText(topVal, midX, y + h * 0.27);
      ctx.fillText(bottomVal, midX, y + h * 0.75);
      ctx.textAlign = 'left';
      ctx.fillText(rightVal, midX + 24, midY);
    } else if (exprType === 'DentalArch' || exprType === 'FetalHeart') {
      var cx = x + w * 0.5;
      var cy = y + h * 0.5;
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
      var rLeft = Math.min(9, Math.max(2, parseFloat(leftVal) || 3) * 1.7);
      var rRight = Math.min(9, Math.max(2, parseFloat(rightVal) || 3) * 1.7);
      var pcy = y + h * 0.42;
      ctx.beginPath();
      ctx.arc(x + 30, pcy, rLeft, 0, Math.PI * 2);
      ctx.fillStyle = '#1E293B';
      ctx.fill();
      ctx.beginPath();
      ctx.arc(x + w * 0.62, pcy, rRight, 0, Math.PI * 2);
      ctx.fill();
      ctx.fillStyle = '#0F172A';
      ctx.font = '10.5px sans-serif';
      ctx.fillText('左' + leftVal + 'mm(' + topVal + ')', x + 6, y + h - 8);
      ctx.fillText('右' + rightVal + 'mm(' + bottomVal + ')', x + w * 0.52, y + h - 8);
    } else if (exprType === 'PainScale') {
      var score = Math.min(10, Math.max(0, parseFloat(series || leftVal) || 0));
      var barX = x + 10;
      var barW = w - 20;
      var barY = y + h * 0.42;
      ctx.strokeStyle = '#64748B';
      ctx.beginPath();
      ctx.moveTo(barX, barY);
      ctx.lineTo(barX + barW, barY);
      ctx.stroke();
      var dotX = barX + (score / 10) * barW;
      ctx.fillStyle = score >= 7 ? '#DC2626' : score >= 4 ? '#D97706' : '#16A34A';
      ctx.beginPath();
      ctx.arc(dotX, barY, 5.5, 0, Math.PI * 2);
      ctx.fill();
      ctx.font = '10.5px sans-serif';
      ctx.fillText('VAS: ' + score + '/10分', barX, y + h - 8);
    } else if (exprType === 'VitalSignsMiniChart') {
      var vals = (series || '36.8,37.4,38.6,37.8,36.6').split(',').map(function (v) { return parseFloat(v) || 37; });
      ctx.strokeStyle = '#DC2626';
      ctx.lineWidth = 1.6;
      ctx.beginPath();
      vals.forEach(function (v, idx) {
        var px = x + 10 + (idx / Math.max(1, vals.length - 1)) * (w - 20);
        var py = y + h - 8 - ((Math.min(41, Math.max(35, v)) - 35) / 6) * (h - 22);
        if (idx === 0) ctx.moveTo(px, py);
        else ctx.lineTo(px, py);
      });
      ctx.stroke();
    }
    ctx.restore();
  }

  function drawBarcodeGraphic(ctx, cmd) {
    var x = cmd.x, y = cmd.y, w = cmd.width, h = cmd.height;
    var text = cmd.text || '000000';
    ctx.save();
    ctx.fillStyle = '#FFFFFF';
    ctx.fillRect(x, y, w, h);
    ctx.fillStyle = '#0F172A';
    var barH = Math.max(12, h - 14);
    var curX = x + 6;
    for (var i = 0; i < text.length && curX < x + w - 8; i++) {
      var code = text.charCodeAt(i);
      for (var b = 0; b < 5 && curX < x + w - 8; b++) {
        var bw = ((code >> b) & 1) ? 2.4 : 1.1;
        if (b % 2 === 0) ctx.fillRect(curX, y + 2, bw, barH);
        curX += bw + 1.2;
      }
    }
    ctx.font = '10px monospace';
    ctx.textAlign = 'center';
    ctx.textBaseline = 'bottom';
    ctx.fillText(text, x + w * 0.5, y + h - 1);
    ctx.restore();
  }

  function drawWavyValidationError(ctx, cmd) {
    ctx.save();
    ctx.strokeStyle = cmd.color || '#EF4444';
    ctx.lineWidth = 1.3;
    ctx.beginPath();
    var step = 4;
    var amp = 1.8;
    var up = true;
    ctx.moveTo(cmd.x, cmd.y);
    for (var px = cmd.x; px < cmd.x + cmd.width; px += step) {
      var nx = Math.min(cmd.x + cmd.width, px + step);
      ctx.lineTo(nx, cmd.y + (up ? -amp : amp));
      up = !up;
    }
    ctx.stroke();
    ctx.restore();
  }

  function renderPageToCanvas(canvas, page, zoomRate, hideEditorAdornments, onAsyncAssetLoaded) {
    var dpr = window.devicePixelRatio || 1;
    var logicalWidth = Math.round(page.width * zoomRate);
    var logicalHeight = Math.round(page.height * zoomRate);
    var targetW = Math.round(logicalWidth * dpr);
    var targetH = Math.round(logicalHeight * dpr);
    if (canvas.width !== targetW || canvas.height !== targetH) {
      canvas.width = targetW;
      canvas.height = targetH;
    }
    canvas.style.width = logicalWidth + 'px';
    canvas.style.height = logicalHeight + 'px';

    var ctx = canvas.getContext('2d');
    ctx.save();
    ctx.clearRect(0, 0, canvas.width, canvas.height);
    ctx.scale(dpr * zoomRate, dpr * zoomRate);

    for (var i = 0; i < page.commands.length; i++) {
      var cmd = page.commands[i];
      if (hideEditorAdornments && (
        cmd.kind === RenderCommandKind.DrawCaret ||
        cmd.kind === RenderCommandKind.DrawSelectionHighlight ||
        cmd.kind === RenderCommandKind.DrawInputFieldBracket ||
        cmd.kind === RenderCommandKind.DrawValidationError
      )) {
        continue;
      }
      var needsClip = typeof cmd.clipBottom === 'number';
      if (needsClip) {
        ctx.save();
        ctx.beginPath();
        var clipLeft = cmd.clipLeft ?? 0;
        var clipTop = cmd.clipTop ?? 0;
        ctx.rect(clipLeft, clipTop, (cmd.clipRight ?? page.width) - clipLeft, cmd.clipBottom - clipTop);
        ctx.clip();
      }
      switch (cmd.kind) {
        case RenderCommandKind.PagePaper:
        case RenderCommandKind.FillRect:
        case RenderCommandKind.DrawSelectionHighlight:
        case RenderCommandKind.DrawContinuePrintMask:
          if (hideEditorAdornments && cmd.kind === RenderCommandKind.FillRect && (cmd.color === '#E8F4FF' || cmd.color === '#BFDBFE' || cmd.color === '#DBEAFE')) {
            break;
          }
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
          if (cmd.text) {
            ctx.font = 'bold ' + cmd.fontSize + 'px "Microsoft YaHei", sans-serif';
            ctx.fillStyle = cmd.color || '#1E3A8A';
            ctx.textBaseline = 'top';
            ctx.fillText(cmd.text, cmd.x + 6, cmd.y + 4);
          }
          break;
        case RenderCommandKind.DrawMedicalExpression:
          drawMedicalExpressionGraphic(ctx, cmd);
          break;
        case RenderCommandKind.DrawBarcode:
          drawBarcodeGraphic(ctx, cmd);
          break;
        case RenderCommandKind.DrawValidationError:
          drawWavyValidationError(ctx, cmd);
          break;
        case RenderCommandKind.DrawImage:
          if (cmd.extraPayload) {
            var cached = getPageImage(cmd.extraPayload, onAsyncAssetLoaded);
            if (cached.complete && cached.naturalWidth > 0) {
              ctx.drawImage(cached, cmd.x, cmd.y, cmd.width, cmd.height);
            } else {
              ctx.strokeStyle = '#94A3B8';
              ctx.strokeRect(cmd.x, cmd.y, cmd.width, cmd.height);
              ctx.fillStyle = '#64748B';
              ctx.font = '11px sans-serif';
              ctx.textBaseline = 'middle';
              ctx.fillText(cmd.text || '[图像加载中]', cmd.x + 6, cmd.y + cmd.height * 0.5);
            }
          }
          break;
        case RenderCommandKind.DrawLine:
        case RenderCommandKind.DrawRevisionStrike:
        case RenderCommandKind.DrawRevisionUnderline:
          ctx.strokeStyle = cmd.color || '#000000';
          ctx.lineWidth = Math.max(1.1, cmd.height);
          ctx.beginPath();
          ctx.moveTo(cmd.x, cmd.y);
          ctx.lineTo(cmd.x + cmd.width, cmd.y);
          ctx.stroke();
          break;
        case RenderCommandKind.DrawText:
        case RenderCommandKind.DrawInputFieldBracket:
          if (cmd.text) {
            var weight = cmd.bold ? 'bold ' : '';
            var style = cmd.italic ? 'italic ' : '';
            var font = cmd.fontName || '宋体, SimSun, serif';
            ctx.font = style + weight + cmd.fontSize + 'px ' + font;
            ctx.fillStyle = cmd.color || '#000000';
            ctx.textBaseline = cmd.textBaselineOffset == null ? 'top' : 'alphabetic';
            var textY = cmd.y + (cmd.textBaselineOffset ?? 3);
            if (cmd.textMaxWidth == null) ctx.fillText(cmd.text, cmd.x, textY);
            else ctx.fillText(cmd.text, cmd.x, textY, cmd.textMaxWidth);
          }
          break;
      }
      if (needsClip) ctx.restore();
    }
    ctx.restore();
  }

  function notifyControlLoaded(rootElement) {
    if (rootElement.__chartQuillLoadedNotified) return;
    rootElement.__chartQuillLoadedNotified = true;

    var wins = findAllCandidateWindows();
    var callbacks = [rootElement.OnLoad, rootElement.EventOnLoad, rootElement.WriterControl_OnLoad];
    for (var w = 0; w < wins.length; w++) {
      if (typeof wins[w].WriterControl_OnLoad === 'function' && callbacks.indexOf(wins[w].WriterControl_OnLoad) < 0) {
        callbacks.push(wins[w].WriterControl_OnLoad);
      }
    }
    for (var i = 0; i < callbacks.length; i++) {
      if (typeof callbacks[i] === 'function') {
        try {
          callbacks[i].call(rootElement, rootElement);
        } catch (err) {
          clientLog('onload_callback_error', { error: String(err) });
        }
      }
    }
    try {
      rootElement.dispatchEvent(new CustomEvent('WriterControl_OnLoad', { detail: rootElement }));
      rootElement.dispatchEvent(new CustomEvent('load-sucess', { detail: rootElement }));
    } catch (e) {}
  }

  // 全局浮层与悬停提示气泡
  var activePopupMenu = null;
  function closePopupMenu() {
    if (activePopupMenu && activePopupMenu.parentNode) {
      activePopupMenu.parentNode.removeChild(activePopupMenu);
    }
    activePopupMenu = null;
  }

  var hoverTipEl = null;
  function showHoverTooltip(text, clientX, clientY) {
    if (!text) {
      hideHoverTooltip();
      return;
    }
    if (!hoverTipEl) {
      hoverTipEl = document.createElement('div');
      hoverTipEl.style.cssText = 'position:fixed;z-index:99998;pointer-events:none;background:rgba(15,23,42,0.92);color:#F8FAFC;font-size:12px;padding:4px 8px;border-radius:4px;box-shadow:0 4px 12px rgba(0,0,0,0.2);max-width:300px;white-space:pre-line;line-height:1.4;';
      document.body.appendChild(hoverTipEl);
    }
    hoverTipEl.textContent = text;
    hoverTipEl.style.left = Math.min(clientX + 12, (window.innerWidth || 1200) - 240) + 'px';
    hoverTipEl.style.top = Math.min(clientY + 18, (window.innerHeight || 800) - 60) + 'px';
    hoverTipEl.style.display = 'block';
  }
  function hideHoverTooltip() {
    if (hoverTipEl) hoverTipEl.style.display = 'none';
  }

  function openAnchoredPopup(anchorX, anchorY, contentBuilder) {
    closePopupMenu();
    hideHoverTooltip();
    var menu = document.createElement('div');
    menu.style.cssText = 'position:fixed;z-index:99999;background:#FFFFFF;border:1px solid #CBD5E1;border-radius:6px;box-shadow:0 10px 28px rgba(15,23,42,0.22);padding:8px;font-size:13px;color:#1E293B;max-height:340px;overflow-y:auto;';
    var left = Math.min(anchorX, (window.innerWidth || 1200) - 290);
    var top = Math.min(anchorY + 8, (window.innerHeight || 800) - 300);
    menu.style.left = Math.max(8, left) + 'px';
    menu.style.top = Math.max(8, top) + 'px';
    menu.addEventListener('click', function (e) { e.stopPropagation(); });
    contentBuilder(menu);
    document.body.appendChild(menu);
    activePopupMenu = menu;
    setTimeout(function () {
      document.addEventListener('click', closePopupMenu, { once: true });
    }, 10);
  }

  // 支持单选、多选 (MultiSelect) 与拼音/关键词实时过滤的下拉字典浮层
  function showQueryListDropdown(rootElement, field, clientX, clientY) {
    closePopupMenu();
    var items = [];
    var attrs = field.customAttributes || field.CustomAttributes || {};

    if (typeof rootElement.QueryListItems === 'function') {
      var eventObject = {
        Async: false,
        Cancel: false,
        DynamicListItems: true,
        EditStyle: field.editStyle || 'DropdownList',
        ElementAttributes: attrs,
        ElementID: field.id || field.ID,
        ElementName: field.name || field.Name,
        GetValueOrderByTime: false,
        ListSourceName: field.listSourceName || null,
        MultiColumn: false,
        MultiSelect: Boolean(field.multiSelect),
        OldText: field.text || field.Text || '',
        OldValue: field.innerValue || field.InnerValue || null,
        AddResultItemByTextValue: function (strText, strValue) {
          items.push({ Text: strText, Value: strValue });
        },
        AddResultItem: function (param) {
          if (param) items.push(param);
        },
        Completed: function () {}
      };
      try {
        rootElement.QueryListItems(rootElement, eventObject);
      } catch (e) {
        clientLog('query_list_items_error', { error: String(e) });
      }
    }

    var staticItems = field.listItems || field.ListItems || [];
    if (items.length === 0 && staticItems.length > 0) {
      for (var s = 0; s < staticItems.length; s++) {
        items.push({
          Text: staticItems[s].text || staticItems[s].Text || '',
          Value: staticItems[s].value || staticItems[s].Value || '',
          TextInList: staticItems[s].textInList || staticItems[s].TextInList
        });
      }
    }

    if (items.length === 0) return false;

    var isMulti = Boolean(field.multiSelect || field.MultiSelect);
    var selectedValues = String(field.innerValue || field.InnerValue || '').split(',').filter(Boolean);

    openAnchoredPopup(clientX, clientY + 6, function (menu) {
      menu.style.minWidth = '180px';
      menu.style.padding = '6px';

      var listWrap = document.createElement('div');
      listWrap.style.cssText = 'max-height:200px;overflow-y:auto;';

      function renderRows(filterText) {
        listWrap.innerHTML = '';
        var kw = (filterText || '').trim().toLowerCase();
        items.forEach(function (it) {
          var label = String(it.TextInList || it.Text || '');
          if (kw && label.toLowerCase().indexOf(kw) < 0 && String(it.Value || '').toLowerCase().indexOf(kw) < 0) {
            return;
          }
          var row = document.createElement('div');
          row.style.cssText = 'padding:5px 10px;cursor:pointer;color:#1E293B;display:flex;align-items:center;gap:8px;border-radius:4px;white-space:nowrap;';
          row.onmouseenter = function () { row.style.background = '#EFF6FF'; };
          row.onmouseleave = function () { row.style.background = 'transparent'; };

          if (isMulti) {
            var chk = document.createElement('input');
            chk.type = 'checkbox';
            chk.checked = selectedValues.indexOf(String(it.Value)) >= 0;
            chk.onchange = function () {
              var valStr = String(it.Value);
              var idx = selectedValues.indexOf(valStr);
              if (chk.checked && idx < 0) selectedValues.push(valStr);
              else if (!chk.checked && idx >= 0) selectedValues.splice(idx, 1);
            };
            row.appendChild(chk);
            var span = document.createElement('span');
            span.textContent = label;
            row.appendChild(span);
            row.onclick = function (e) {
              if (e.target !== chk) {
                chk.checked = !chk.checked;
                chk.onchange();
              }
            };
          } else {
            row.textContent = label;
            row.onclick = function () {
              rootElement.SetElementInnerValueStringByID(field.id || field.ID, it.Value, it.Text);
              closePopupMenu();
            };
          }
          listWrap.appendChild(row);
        });
      }

      if (items.length > 6 || isMulti) {
        var searchBox = document.createElement('input');
        searchBox.type = 'text';
        searchBox.placeholder = '输入关键词筛选...';
        searchBox.style.cssText = 'width:100%;box-sizing:border-box;padding:4px 8px;margin-bottom:6px;border:1px solid #CBD5E1;border-radius:4px;font-size:12px;outline:none;';
        searchBox.oninput = function () { renderRows(searchBox.value); };
        menu.appendChild(searchBox);
      }

      menu.appendChild(listWrap);
      renderRows('');

      if (isMulti) {
        var footer = document.createElement('div');
        footer.style.cssText = 'margin-top:6px;padding-top:6px;border-top:1px solid #E2E8F0;display:flex;justify-content:flex-end;gap:6px;';
        var okBtn = document.createElement('button');
        okBtn.type = 'button';
        okBtn.textContent = '确定';
        okBtn.style.cssText = 'padding:3px 12px;background:#2563EB;color:#FFF;border:none;border-radius:4px;cursor:pointer;font-size:12px;';
        okBtn.onclick = function () {
          var chosenTexts = items.filter(function (it) { return selectedValues.indexOf(String(it.Value)) >= 0; }).map(function (it) { return it.Text; });
          rootElement.SetElementInnerValueStringByID(field.id || field.ID, selectedValues.join(','), chosenTexts.join('、'));
          closePopupMenu();
        };
        footer.appendChild(okBtn);
        menu.appendChild(footer);
      }
    });
    return true;
  }

  function showDatePickerPopup(rootElement, field, clientX, clientY) {
    var isDateTime = String(field.editStyle || '').toLowerCase() === 'datetime';
    openAnchoredPopup(clientX, clientY + 6, function (menu) {
      var input = document.createElement('input');
      input.type = isDateTime ? 'datetime-local' : 'date';
      input.style.cssText = 'padding:4px 8px;border:1px solid #CBD5E1;border-radius:4px;font-size:13px;';
      var btn = document.createElement('button');
      btn.type = 'button';
      btn.textContent = '确定';
      btn.style.cssText = 'margin-left:6px;padding:4px 10px;background:#2563EB;color:#FFF;border:none;border-radius:4px;cursor:pointer;font-size:12px;';
      btn.onclick = function () {
        if (input.value) {
          var formatted = input.value.replace('T', ' ');
          rootElement.SetElementInnerValueStringByID(field.id || field.ID, formatted, formatted);
        }
        closePopupMenu();
      };
      menu.appendChild(input);
      menu.appendChild(btn);
      setTimeout(function () { input.focus(); }, 10);
    });
  }

  function downloadBlob(blob, fileName) {
    var url = URL.createObjectURL(blob);
    var link = document.createElement('a');
    link.href = url;
    link.download = fileName;
    document.body.appendChild(link);
    link.click();
    link.remove();
    setTimeout(function () { URL.revokeObjectURL(url); }, 1000);
  }

  async function createDocumentPdf(pages) {
    var images = new Set();
    for (var page of pages) {
      for (var command of page.commands) {
        if (command.kind === RenderCommandKind.DrawImage && command.extraPayload) {
          images.add(getPageImage(command.extraPayload));
        }
      }
    }
    await Promise.all(Array.from(images, function (image) { return image.decode(); }));
    if (document.fonts) await document.fonts.ready;

    var encoder = new TextEncoder();
    var chunks = [];
    var offsets = [0];
    var byteOffset = 0;

    function write(bytes) {
      if (typeof bytes === 'string') bytes = encoder.encode(bytes);
      chunks.push(bytes);
      byteOffset += bytes.byteLength;
    }

    function writeObject(dictionary, stream) {
      var id = offsets.length;
      offsets.push(byteOffset);
      write(id + ' 0 obj\n');
      write(dictionary + '\n');
      if (stream) {
        write('stream\n');
        write(stream);
        write('\nendstream\n');
      }
      write('endobj\n');
    }

    write('%PDF-1.4\n');
    write(new Uint8Array([37, 226, 227, 207, 211, 10]));
    writeObject('<< /Type /Catalog /Pages 2 0 R >>');
    var pageRefs = pages.map(function (_, index) { return (3 + index * 3) + ' 0 R'; });
    writeObject('<< /Type /Pages /Count ' + pages.length + ' /Kids [' + pageRefs.join(' ') + '] >>');

    var canvas = document.createElement('canvas');
    for (var sheet of pages) {
      renderPageToCanvas(canvas, sheet, 2, true);
      var jpeg = await new Promise(function (resolveJpeg, rejectJpeg) {
        canvas.toBlob(function (blob) {
          if (blob && blob.type === 'image/jpeg') resolveJpeg(blob);
          else rejectJpeg(new Error('Could not encode the PDF page image'));
        }, 'image/jpeg', 0.98);
      });
      var imageBytes = new Uint8Array(await jpeg.arrayBuffer());
      var width = (sheet.width * 72 / 96).toFixed(3);
      var height = (sheet.height * 72 / 96).toFixed(3);
      var pageId = offsets.length;
      writeObject('<< /Type /Page /Parent 2 0 R /MediaBox [0 0 ' + width + ' ' + height +
        '] /Resources << /XObject << /PageImage ' + (pageId + 1) + ' 0 R >> >> /Contents ' + (pageId + 2) + ' 0 R >>');
      writeObject('<< /Type /XObject /Subtype /Image /Width ' + canvas.width + ' /Height ' + canvas.height +
        ' /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length ' + imageBytes.byteLength + ' >>', imageBytes);
      var contents = encoder.encode('q\n' + width + ' 0 0 ' + height + ' 0 0 cm\n/PageImage Do\nQ\n');
      writeObject('<< /Length ' + contents.byteLength + ' >>', contents);
    }

    var xrefStart = byteOffset;
    write('xref\n0 ' + offsets.length + '\n0000000000 65535 f \n');
    for (var offset of offsets.slice(1)) {
      write(String(offset).padStart(10, '0') + ' 00000 n \n');
    }
    write('trailer\n<< /Size ' + offsets.length + ' /Root 1 0 R >>\nstartxref\n' + xrefStart + '\n%%EOF\n');
    return new Blob(chunks, { type: 'application/pdf' });
  }

  function CreateWriterControlForWASM(rootElement) {
    if (!rootElement) return null;
    if (rootElement.__chartQuillInitialized) {
      return rootElement;
    }
    rootElement.__chartQuillInitialized = true;

    var controlId = rootElement.id || ('chartquill-' + Math.random().toString(36).slice(2, 9));
    // 每个控件实例/标签页拥有独立 sessionId，彻底杜绝多医生/多标签页并发串病历！
    var sessionId = 's_' + Date.now().toString(36) + '_' + Math.random().toString(36).slice(2, 9);
    rootElement.id = controlId;
    rootElement.setAttribute('dctype', 'WriterControlForWASM');

    function syncRpc(path, method, bodyObj) {
      var url = serviceOrigin + path;
      if (method === 'GET') {
        url += (url.indexOf('?') >= 0 ? '&' : '?') + 'sessionId=' + encodeURIComponent(sessionId);
      }
      var xhr = new XMLHttpRequest();
      xhr.open(method, url, false);
      if (bodyObj !== undefined) {
        var payload = Object.assign({ sessionId: sessionId }, bodyObj);
        xhr.setRequestHeader('Content-Type', 'application/json');
        xhr.send(JSON.stringify(payload));
      } else {
        xhr.send(null);
      }
      if (xhr.status >= 200 && xhr.status < 300 && xhr.responseText) {
        return JSON.parse(xhr.responseText);
      }
      throw new Error('ChartQuill RPC failed: ' + xhr.status);
    }

    rootElement.innerHTML =
      '<div class="DC-toolBar-panel" style="display:block;height:40px;background:#FFFFFF;border-bottom:1px solid #E5E7EB;box-sizing:border-box;">' +
        '<div class="DC-toolBar-panel-menu" style="display:none;"></div>' +
        '<div class="DC-toolBar-panel-toolsbar" style="display:flex;align-items:center;height:40px;padding:0 8px;gap:2px;user-select:none;overflow-x:auto;">' +
          '<div class="toolbar-group" style="display:flex;align-items:center;"><div class="toolbar-box" style="display:flex;align-items:center;gap:2px;padding:4px;">' +
            '<button type="button" data-emr-cmd="Undo" title="撤销 (Ctrl+Z)" style="border:none;background:transparent;cursor:pointer;padding:4px 5px;border-radius:4px;color:#374151;font-size:14px;">↶</button>' +
            '<button type="button" data-emr-cmd="Redo" title="重做 (Ctrl+Y)" style="border:none;background:transparent;cursor:pointer;padding:4px 5px;border-radius:4px;color:#374151;font-size:14px;">↷</button>' +
            '<button type="button" data-emr-action="cut" title="剪切 (Ctrl+X)" style="border:none;background:transparent;cursor:pointer;padding:4px 5px;border-radius:4px;color:#374151;font-size:13px;">✂</button>' +
            '<button type="button" data-emr-action="copy" title="复制 (Ctrl+C)" style="border:none;background:transparent;cursor:pointer;padding:4px 5px;border-radius:4px;color:#374151;font-size:13px;">📋</button>' +
            '<button type="button" data-emr-action="paste" title="粘贴 (Ctrl+V)" style="border:none;background:transparent;cursor:pointer;padding:4px 5px;border-radius:4px;color:#374151;font-size:13px;">📄</button>' +
            '<span style="width:1px;height:16px;background:#E5E7EB;margin:0 3px;"></span>' +
            '<select data-emr-select="FontName" title="字体" style="height:26px;border:1px solid #D1D5DB;border-radius:4px;padding:0 4px;font-size:12px;color:#374151;background:#FFF;outline:none;">' +
              '<option value="宋体">宋体</option>' +
              '<option value="微软雅黑">微软雅黑</option>' +
              '<option value="黑体">黑体</option>' +
              '<option value="楷体">楷体</option>' +
              '<option value="仿宋">仿宋</option>' +
            '</select>' +
            '<select data-emr-select="FontSize" title="字号" style="height:26px;width:52px;border:1px solid #D1D5DB;border-radius:4px;padding:0 4px;font-size:12px;color:#374151;background:#FFF;outline:none;margin-left:2px;">' +
              '<option value="9">9</option>' +
              '<option value="10.5">10.5</option>' +
              '<option value="12" selected>12</option>' +
              '<option value="14">14</option>' +
              '<option value="16">16</option>' +
              '<option value="18">18</option>' +
              '<option value="22">22</option>' +
            '</select>' +
            '<span style="width:1px;height:16px;background:#E5E7EB;margin:0 3px;"></span>' +
            '<button type="button" data-emr-cmd="Bold" title="粗体" style="border:none;background:transparent;cursor:pointer;padding:4px 6px;border-radius:4px;color:#374151;font-weight:700;font-family:serif;font-size:13px;">B</button>' +
            '<button type="button" data-emr-cmd="Italic" title="斜体" style="border:none;background:transparent;cursor:pointer;padding:4px 6px;border-radius:4px;color:#374151;font-style:italic;font-family:serif;font-size:13px;">I</button>' +
            '<button type="button" data-emr-cmd="Underline" title="下划线" style="border:none;background:transparent;cursor:pointer;padding:4px 6px;border-radius:4px;color:#374151;text-decoration:underline;font-family:serif;font-size:13px;">U</button>' +
            '<button type="button" data-emr-cmd="Strikeout" title="删除线" style="border:none;background:transparent;cursor:pointer;padding:4px 6px;border-radius:4px;color:#374151;text-decoration:line-through;font-family:serif;font-size:13px;">S</button>' +
            '<button type="button" data-emr-cmd="Superscript" title="上标" style="border:none;background:transparent;cursor:pointer;padding:4px 5px;border-radius:4px;color:#374151;font-size:12px;">x²</button>' +
            '<button type="button" data-emr-cmd="Subscript" title="下标" style="border:none;background:transparent;cursor:pointer;padding:4px 5px;border-radius:4px;color:#374151;font-size:12px;">x₂</button>' +
            '<label title="文字颜色" style="display:inline-flex;align-items:center;cursor:pointer;padding:2px 5px;border-radius:4px;color:#374151;font-weight:700;font-size:13px;position:relative;border-bottom:2px solid #DC2626;">A' +
              '<input type="color" data-emr-color="Color" value="#000000" style="position:absolute;opacity:0;width:20px;height:20px;left:0;top:0;cursor:pointer;" />' +
            '</label>' +
            '<label title="背景高亮色" style="display:inline-flex;align-items:center;cursor:pointer;padding:2px 5px;border-radius:4px;color:#374151;font-size:12px;position:relative;background:#FEF08A;margin-left:2px;">ab' +
              '<input type="color" data-emr-color="BackgroundColor" value="#FEF08A" style="position:absolute;opacity:0;width:22px;height:20px;left:0;top:0;cursor:pointer;" />' +
            '</label>' +
            '<span style="width:1px;height:16px;background:#E5E7EB;margin:0 3px;"></span>' +
            '<button type="button" data-emr-cmd="AlignLeft" title="左对齐" style="border:none;background:transparent;cursor:pointer;padding:4px 5px;border-radius:4px;color:#374151;font-size:13px;">≣</button>' +
            '<button type="button" data-emr-cmd="AlignCenter" title="居中对齐" style="border:none;background:transparent;cursor:pointer;padding:4px 5px;border-radius:4px;color:#374151;font-size:13px;">☰</button>' +
            '<button type="button" data-emr-cmd="AlignRight" title="右对齐" style="border:none;background:transparent;cursor:pointer;padding:4px 5px;border-radius:4px;color:#374151;font-size:13px;">≡</button>' +
            '<button type="button" data-emr-cmd="AlignJustify" title="两端对齐" style="border:none;background:transparent;cursor:pointer;padding:4px 5px;border-radius:4px;color:#374151;font-size:13px;">▤</button>' +
            '<span style="width:1px;height:16px;background:#E5E7EB;margin:0 3px;"></span>' +
            '<button type="button" data-emr-cmd="InsertTable" title="插入 3×3 表格" style="border:none;background:transparent;cursor:pointer;padding:4px 5px;border-radius:4px;color:#374151;font-size:13px;">⊞</button>' +
            '<button type="button" data-emr-action="image" title="插入图像 / 电子签章" style="border:none;background:transparent;cursor:pointer;padding:4px 5px;border-radius:4px;color:#374151;font-size:13px;">🖼</button>' +
            '<button type="button" data-emr-action="symbol" title="插入医学特殊符号" style="border:none;background:transparent;cursor:pointer;padding:4px 5px;border-radius:4px;color:#374151;font-size:13px;">Ω</button>' +
            '<button type="button" data-emr-action="formula" title="插入专科医学公式" style="border:none;background:transparent;cursor:pointer;padding:4px 5px;border-radius:4px;color:#374151;font-size:13px;">𝑓𝑥</button>' +
            '<button type="button" data-emr-action="find" title="查找与替换 (Ctrl+F)" style="border:none;background:transparent;cursor:pointer;padding:4px 5px;border-radius:4px;color:#374151;font-size:13px;">🔍</button>' +
            '<button type="button" data-emr-action="designer" title="数据元设计器 / 编辑输入域属性" style="border:none;background:transparent;cursor:pointer;padding:4px 5px;border-radius:4px;color:#374151;font-size:13px;">✎</button>' +
            '<button type="button" data-emr-action="pagesetup" title="页面设置（纸张/方向/边距）" style="border:none;background:transparent;cursor:pointer;padding:4px 5px;border-radius:4px;color:#374151;font-size:13px;">⚙</button>' +
            '<button type="button" data-emr-action="export-pdf" title="导出 PDF" style="border:none;background:transparent;cursor:pointer;padding:4px 5px;border-radius:4px;color:#374151;font-size:13px;">PDF</button>' +
          '</div></div>' +
        '</div>' +
      '</div>' +
      '<div dctype="page-container" style="position:relative;height:calc(100% - 40px);overflow:auto;background:#E5E7EB;padding:16px 0;margin:0 auto;text-align:center;"></div>' +
      '<input type="file" accept="image/*" class="chartquill-image-picker" style="display:none;" />' +
      '<textarea class="chartquill-ime-proxy" style="position:fixed;opacity:0;pointer-events:none;width:2px;height:18px;z-index:-1;"></textarea>';

    var toolbarPanel = rootElement.querySelector('.DC-toolBar-panel');
    var pageContainer = rootElement.querySelector('[dctype="page-container"]');
    var imagePicker = rootElement.querySelector('.chartquill-image-picker');
    var imeInput = rootElement.querySelector('.chartquill-ime-proxy');
    rootElement.PageContainer = pageContainer;

    var currentState = syncRpc('/api/emr/init?controlId=' + encodeURIComponent(controlId), 'GET');
    var currentFocusedField = null;
    var zoomRate = 1.0;
    var isComposing = false;
    var pageCanvases = [];

    function notifyContentChanged() {
      if (typeof rootElement.EventContentChanged === 'function') {
        try {
          rootElement.EventContentChanged.call(rootElement, rootElement, { WriterControl: rootElement });
        } catch (e) {}
      }
    }

    function notifySelectionChanged() {
      if (typeof rootElement.SelectionChanged === 'function') {
        try {
          rootElement.SelectionChanged.call(rootElement, rootElement, { WriterControl: rootElement });
        } catch (e) {}
      }
    }

    function buildFieldObject(f) {
      if (!f) return null;
      var attrs = f.customAttributes || f.CustomAttributes || {};
      return {
        ID: f.id || f.ID || '',
        NativeHandle: f.nativeHandle ?? f.NativeHandle ?? null,
        Name: f.name || f.Name || '',
        InnerValue: f.innerValue ?? f.InnerValue ?? null,
        Text: f.text != null ? f.text : (f.Text != null ? f.Text : ''),
        BackgroundText: f.backgroundText || '',
        EditStyle: f.editStyle || null,
        ListSourceName: f.listSourceName || null,
        DynamicListItems: Boolean(f.dynamicListItems),
        MultiSelect: Boolean(f.multiSelect),
        Readonly: Boolean(f.readonly),
        ReadonlySubDocument: Boolean(f.readonlySubDocument),
        OwnerPageIndex: f.ownerPageIndex || 0,
        OwnerLastPageIndex: f.ownerLastPageIndex || 0,
        TopInOwnerPage: f.topInOwnerPage || 0,
        Height: f.height || 24,
        ListItems: f.listItems || [],
        Attributes: attrs,
        CustomAttributes: attrs
      };
    }

    function findSubDocument(id) {
      var notes = (currentState && currentState.subDocuments) || [];
      var normalizedId = String(id || '').toLowerCase();
      return notes.find(function (note) { return note.id.toLowerCase() === normalizedId; });
    }

    function getCanvasLogicalCoords(canvas, ev) {
      var page = canvas.__sunPageData || { pageIndex: 0, width: 794, height: 1123 };
      var rect = canvas.getBoundingClientRect();
      var scaleX = rect.width > 0 ? (page.width / rect.width) : (1 / zoomRate);
      var scaleY = rect.height > 0 ? (page.height / rect.height) : (1 / zoomRate);
      return {
        pageIndex: page.pageIndex || 0,
        x: (ev.clientX - rect.left) * scaleX,
        y: (ev.clientY - rect.top) * scaleY
      };
    }

    // 专科医学表达式双击编辑弹窗
    function showMedicalExprEditor(hitBox, clientX, clientY) {
      var parts = String(hitBox.textSlice || '').split('|');
      var exprType = parts[0] || 'MenstrualHistory';
      openAnchoredPopup(clientX, clientY, function (menu) {
        menu.style.minWidth = '250px';
        menu.innerHTML =
          '<div style="font-weight:700;margin-bottom:8px;color:#1E3A8A;">编辑医学表达式 (' + exprType + ')</div>' +
          '<div style="display:grid;grid-template-columns:70px 1fr;gap:6px;align-items:center;font-size:12px;">' +
            '<span>左/初潮:</span><input data-k="left" value="' + (parts[1] || '') + '" style="padding:3px 6px;border:1px solid #CBD5E1;border-radius:4px;"/>' +
            '<span>上/经期:</span><input data-k="top" value="' + (parts[2] || '') + '" style="padding:3px 6px;border:1px solid #CBD5E1;border-radius:4px;"/>' +
            '<span>下/周期:</span><input data-k="bottom" value="' + (parts[3] || '') + '" style="padding:3px 6px;border:1px solid #CBD5E1;border-radius:4px;"/>' +
            '<span>右/末次:</span><input data-k="right" value="' + (parts[4] || '') + '" style="padding:3px 6px;border:1px solid #CBD5E1;border-radius:4px;"/>' +
            '<span>序列/分值:</span><input data-k="series" value="' + (parts[5] || '') + '" style="padding:3px 6px;border:1px solid #CBD5E1;border-radius:4px;"/>' +
          '</div>' +
          '<div style="margin-top:8px;text-align:right;"><button type="button" data-save="1" style="padding:4px 12px;background:#2563EB;color:#FFF;border:none;border-radius:4px;cursor:pointer;font-size:12px;">保存</button></div>';
        menu.querySelector('[data-save]').onclick = function () {
          updateFromState(syncRpc('/api/emr/medical-expr', 'POST', {
            controlId: controlId,
            id: hitBox.elementId,
            expressionType: exprType,
            leftValue: menu.querySelector('[data-k="left"]').value,
            topValue: menu.querySelector('[data-k="top"]').value,
            bottomValue: menu.querySelector('[data-k="bottom"]').value,
            rightValue: menu.querySelector('[data-k="right"]').value,
            seriesData: menu.querySelector('[data-k="series"]').value
          }));
          notifyContentChanged();
          closePopupMenu();
        };
      });
    }

    // 查找与替换浮动条 (Ctrl+F / Ctrl+H)
    function showFindReplacePopup(anchorX, anchorY) {
      openAnchoredPopup(anchorX, anchorY, function (menu) {
        menu.style.minWidth = '280px';
        menu.innerHTML =
          '<div style="font-weight:700;margin-bottom:6px;color:#0F172A;">查找与替换</div>' +
          '<div style="display:flex;flex-direction:column;gap:6px;font-size:12px;">' +
            '<input data-k="q" placeholder="查找内容..." style="padding:4px 8px;border:1px solid #CBD5E1;border-radius:4px;"/>' +
            '<input data-k="r" placeholder="替换为..." style="padding:4px 8px;border:1px solid #CBD5E1;border-radius:4px;"/>' +
            '<label><input data-k="case" type="checkbox"/> 区分大小写</label>' +
            '<div data-status style="color:#64748B;min-height:16px;"></div>' +
            '<div style="display:flex;justify-content:flex-end;gap:6px;">' +
              '<button type="button" data-act="find" style="padding:4px 10px;background:#2563EB;color:#FFF;border:none;border-radius:4px;cursor:pointer;">查找下一个</button>' +
              '<button type="button" data-act="replace-current" style="padding:4px 10px;border:1px solid #CBD5E1;border-radius:4px;cursor:pointer;">替换当前</button>' +
              '<button type="button" data-act="replace" style="padding:4px 10px;background:#059669;color:#FFF;border:none;border-radius:4px;cursor:pointer;">全部替换</button>' +
            '</div>' +
          '</div>';
        var qEl = menu.querySelector('[data-k="q"]');
        var rEl = menu.querySelector('[data-k="r"]');
        var caseEl = menu.querySelector('[data-k="case"]');
        var stEl = menu.querySelector('[data-status]');
        menu.querySelector('[data-act="find"]').onclick = function () {
          var res = syncRpc('/api/emr/find', 'POST', { controlId: controlId, query: qEl.value, matchCase: caseEl.checked });
          if (res.state) updateFromState(res.state);
          stEl.textContent = res.totalMatches > 0 ? ('找到 ' + res.currentIndex + ' / ' + res.totalMatches + ' 处匹配') : '未找到匹配内容';
          notifySelectionChanged();
        };
        function replace(replaceAll) {
          var res = syncRpc('/api/emr/replace', 'POST', { controlId: controlId, query: qEl.value, replacement: rEl.value, matchCase: caseEl.checked, replaceAll: replaceAll });
          if (res.state) updateFromState(res.state);
          stEl.textContent = '已替换 ' + (res.replacedCount || 0) + ' 处内容';
          notifyContentChanged();
        }
        menu.querySelector('[data-act="replace-current"]').onclick = function () { replace(false); };
        menu.querySelector('[data-act="replace"]').onclick = function () { replace(true); };
        setTimeout(function () { qEl.focus(); }, 10);
      });
    }

    // 页面设置弹窗（纸张规格 / 横纵向 / 页边距）
    function showPageSettingsPopup(anchorX, anchorY) {
      var ps = (currentState && currentState.pageSettings) || { paperKind: 'A4', landscape: false, leftMargin: 64, rightMargin: 64, topMargin: 72, bottomMargin: 72 };
      openAnchoredPopup(anchorX, anchorY, function (menu) {
        menu.style.minWidth = '260px';
        menu.innerHTML =
          '<div style="font-weight:700;margin-bottom:8px;color:#0F172A;">页面设置</div>' +
          '<div style="display:grid;grid-template-columns:72px 1fr;gap:6px;align-items:center;font-size:12px;">' +
            '<span>纸张规格:</span><select data-k="paper" style="padding:3px 6px;border:1px solid #CBD5E1;border-radius:4px;">' +
              '<option value="A4"' + (ps.paperKind === 'A4' ? ' selected' : '') + '>A4 (210×297mm)</option>' +
              '<option value="A5"' + (ps.paperKind === 'A5' ? ' selected' : '') + '>A5 (148×210mm)</option>' +
              '<option value="B5"' + (ps.paperKind === 'B5' ? ' selected' : '') + '>B5 (176×250mm)</option>' +
              '<option value="16K"' + (ps.paperKind === '16K' ? ' selected' : '') + '>16K</option>' +
            '</select>' +
            '<span>纸张方向:</span><label><input type="checkbox" data-k="land"' + (ps.landscape ? ' checked' : '') + '/> 横向排版</label>' +
            '<span>左边距(px):</span><input type="number" step="any" data-k="lm" value="' + (ps.leftMargin ?? 64) + '" style="padding:3px 6px;border:1px solid #CBD5E1;border-radius:4px;"/>' +
            '<span>右边距(px):</span><input type="number" step="any" data-k="rm" value="' + (ps.rightMargin ?? 64) + '" style="padding:3px 6px;border:1px solid #CBD5E1;border-radius:4px;"/>' +
            '<span>上边距(px):</span><input type="number" step="any" data-k="tm" value="' + (ps.topMargin ?? 72) + '" style="padding:3px 6px;border:1px solid #CBD5E1;border-radius:4px;"/>' +
            '<span>下边距(px):</span><input type="number" step="any" data-k="bm" value="' + (ps.bottomMargin ?? 72) + '" style="padding:3px 6px;border:1px solid #CBD5E1;border-radius:4px;"/>' +
          '</div>' +
          '<div style="margin-top:8px;text-align:right;"><button type="button" data-save="1" style="padding:4px 12px;background:#2563EB;color:#FFF;border:none;border-radius:4px;cursor:pointer;font-size:12px;">应用</button></div>';
        var paperSelect = menu.querySelector('[data-k="paper"]');
        if (ps.paperKind && !Array.from(paperSelect.options).some(function (option) { return option.value === ps.paperKind; })) {
          var paperOption = document.createElement('option');
          paperOption.value = ps.paperKind;
          paperOption.textContent = ps.paperKind;
          paperSelect.add(paperOption);
          paperSelect.value = ps.paperKind;
        }
        function readMargin(name, fallback) {
          var value = menu.querySelector('[data-k="' + name + '"]').valueAsNumber;
          return Number.isFinite(value) ? value : fallback;
        }
        menu.querySelector('[data-save]').onclick = function () {
          updateFromState(syncRpc('/api/emr/page-settings', 'POST', {
            controlId: controlId,
            paperKind: paperSelect.value,
            landscape: menu.querySelector('[data-k="land"]').checked,
            leftMargin: readMargin('lm', ps.leftMargin ?? 64),
            rightMargin: readMargin('rm', ps.rightMargin ?? 64),
            topMargin: readMargin('tm', ps.topMargin ?? 72),
            bottomMargin: readMargin('bm', ps.bottomMargin ?? 72)
          }));
          notifyContentChanged();
          closePopupMenu();
        };
      });
    }

    // 模板设计器弹窗（新建结构化输入域 / 编辑当前聚焦输入域属性）
    function showDesignerFieldPopup(anchorX, anchorY) {
      var editing = currentFocusedField;
      openAnchoredPopup(anchorX, anchorY, function (menu) {
        menu.style.minWidth = '280px';
        menu.innerHTML =
          '<div style="font-weight:700;margin-bottom:8px;color:#0F172A;">' + (editing ? ('编辑数据元属性: ' + editing.ID) : '新建结构化数据元输入域') + '</div>' +
          '<div style="display:grid;grid-template-columns:76px 1fr;gap:6px;align-items:center;font-size:12px;">' +
            '<span>元素 ID:</span><input data-k="id" value="' + (editing ? editing.ID : ('FIELD_' + Date.now().toString().slice(-4))) + '"' + (editing ? ' readonly' : '') + ' style="padding:3px 6px;border:1px solid #CBD5E1;border-radius:4px;"/>' +
            '<span>名称:</span><input data-k="name" value="' + (editing ? (editing.Name || '') : '主诉内容') + '" style="padding:3px 6px;border:1px solid #CBD5E1;border-radius:4px;"/>' +
            '<span>占位提示:</span><input data-k="bg" value="' + (editing ? (editing.BackgroundText || '') : '请输入内容') + '" style="padding:3px 6px;border:1px solid #CBD5E1;border-radius:4px;"/>' +
            '<span>前置标签:</span><input data-k="label" value="" placeholder="例如 过敏史：" style="padding:3px 6px;border:1px solid #CBD5E1;border-radius:4px;"/>' +
            '<span>数据源:</span><input data-k="ds" value="" placeholder="例如 2 / INP_PATIENT_DS" style="padding:3px 6px;border:1px solid #CBD5E1;border-radius:4px;"/>' +
            '<span>绑定字段:</span><input data-k="bp" value="" placeholder="例如 就诊时姓名" style="padding:3px 6px;border:1px solid #CBD5E1;border-radius:4px;"/>' +
            '<span>编辑类型:</span><select data-k="es" style="padding:3px 6px;border:1px solid #CBD5E1;border-radius:4px;">' +
              '<option value="Text">文本 (Text)</option><option value="DropdownList">下拉字典 (DropdownList)</option><option value="Date">日期 (Date)</option><option value="DateTime">日期时间 (DateTime)</option>' +
            '</select>' +
            '<span>约束:</span><div><label><input type="checkbox" data-k="req"/> 必填</label> <label style="margin-left:8px;"><input type="checkbox" data-k="ro"/> 内容只读</label></div>' +
          '</div>' +
          '<div style="margin-top:8px;display:flex;justify-content:flex-end;gap:6px;">' +
            (editing ? '<button type="button" data-act="new" style="padding:4px 10px;background:#E2E8F0;color:#1E293B;border:none;border-radius:4px;cursor:pointer;font-size:12px;">改为新建</button>' : '') +
            '<button type="button" data-act="save" style="padding:4px 12px;background:#2563EB;color:#FFF;border:none;border-radius:4px;cursor:pointer;font-size:12px;">保存</button>' +
          '</div>';
        var isUpdate = Boolean(editing);
        var newBtn = menu.querySelector('[data-act="new"]');
        if (newBtn) {
          newBtn.onclick = function () {
            isUpdate = false;
            var idInput = menu.querySelector('[data-k="id"]');
            idInput.removeAttribute('readonly');
            idInput.value = 'FIELD_' + Date.now().toString().slice(-4);
          };
        }
        menu.querySelector('[data-act="save"]').onclick = function () {
          var payload = {
            controlId: controlId,
            id: menu.querySelector('[data-k="id"]').value,
            name: menu.querySelector('[data-k="name"]').value,
            backgroundText: menu.querySelector('[data-k="bg"]').value,
            labelText: menu.querySelector('[data-k="label"]').value || null,
            dataSource: menu.querySelector('[data-k="ds"]').value || null,
            bindingPath: menu.querySelector('[data-k="bp"]').value || null,
            editStyle: menu.querySelector('[data-k="es"]').value,
            required: menu.querySelector('[data-k="req"]').checked,
            contentReadonly: menu.querySelector('[data-k="ro"]').checked
          };
          updateFromState(syncRpc(isUpdate ? '/api/emr/update-field' : '/api/emr/insert-field', 'POST', payload));
          notifyContentChanged();
          closePopupMenu();
        };
      });
    }

    function dispatchDoubleClickToBusiness(field, clientX, clientY) {
      var customAttrs = field.customAttributes || {};
      currentFocusedField = buildFieldObject(field);
      var args = {
        ElementHashCode: 1,
        ElementID: field.id,
        ElementName: field.name,
        ElementType: 'XTextInputFieldElement',
        TargetElement: currentFocusedField,
        WriterControl: rootElement,
        Handled: false
      };

      var wins = findAllCandidateWindows();
      var dblHandlers = [];
      var seenSources = {};
      function addHandler(fn) {
        if (typeof fn !== 'function') return;
        if (dblHandlers.indexOf(fn) >= 0) return;
        // 避免微前端沙箱 Proxy 包装同一个全局函数导致重复执行
        var sig = (fn.name || '') + ':' + String(fn).slice(0, 120);
        if (seenSources[sig]) return;
        seenSources[sig] = true;
        dblHandlers.push(fn);
      }
      addHandler(rootElement.EventElementMouseDblClick);
      addHandler(rootElement.WriterControl_EventElementMouseDblClick);
      for (var w = 0; w < wins.length; w++) {
        addHandler(wins[w].WriterControl_EventElementMouseDblClick);
      }

      clientLog('dblclick_field_hit', {
        id: field.id,
        name: field.name,
        compId: customAttrs['1812309144062238720'] || '',
        handlerCount: dblHandlers.length,
        readonly: rootElement.Readonly
      });

      for (var hIdx = 0; hIdx < dblHandlers.length; hIdx++) {
        if (!args.Handled) {
          try {
            dblHandlers[hIdx].call(rootElement, rootElement, args);
          } catch (err) {
            clientLog('dblclick_handler_error', { error: String(err) });
          }
        }
      }

      if (!args.Handled && !rootElement.Readonly) {
        var compId = customAttrs['1812309144062238720'];
        var microApps = findMicroAppInstances();
        if (compId === '1829428939261845504' || compId === '1829428605659488256') {
          for (var m1 = 0; m1 < microApps.length; m1++) {
            microApps[m1].dispatch({ outEmrData: { openDiagnosisComponent: Date.now() } });
          }
          args.Handled = true;
        } else if (compId === '1837613059137708032' || compId === '1847540703824289792') {
          for (var m2 = 0; m2 < microApps.length; m2++) {
            microApps[m2].dispatch({
              outEmrData: { openAllergyComponent: true },
              inEmrData: { openAllergyComponent: true }
            });
          }
          args.Handled = true;
        } else if (String(field.editStyle || '').toLowerCase() === 'date' || String(field.editStyle || '').toLowerCase() === 'datetime') {
          showDatePickerPopup(rootElement, field, clientX, clientY);
        } else if (customAttrs['1827960575406481408'] || (field.listItems && field.listItems.length > 0)) {
          showQueryListDropdown(rootElement, field, clientX, clientY);
        }
      }
    }

    function showBuiltInContextMenu(clientX, clientY) {
      openAnchoredPopup(clientX, clientY, function (menu) {
        menu.style.minWidth = '168px';
        menu.style.padding = '4px 0';
        var menuItems = [
          { label: '撤销 (Ctrl+Z)', fn: function () { updateFromState(syncRpc('/api/emr/command', 'POST', { controlId: controlId, command: 'Undo' })); } },
          { label: '重做 (Ctrl+Y)', fn: function () { updateFromState(syncRpc('/api/emr/command', 'POST', { controlId: controlId, command: 'Redo' })); } },
          { divider: true },
          { label: '复制选中文本', fn: function () { var t = rootElement.SelectedText || (currentFocusedField && currentFocusedField.Text) || ''; if (t && navigator.clipboard) navigator.clipboard.writeText(t); } },
          { label: '全选内容 (Ctrl+A)', fn: function () { rootElement.SelectAll(); } },
          { label: '查找与替换 (Ctrl+F)', fn: function () { showFindReplacePopup(clientX, clientY); } },
          { divider: true },
          { label: '插入 3×3 表格', fn: function () { updateFromState(syncRpc('/api/emr/command', 'POST', { controlId: controlId, command: 'InsertTable' })); notifyContentChanged(); } },
          { label: '表格：下方插入行', fn: function () { updateFromState(syncRpc('/api/emr/table-op', 'POST', { controlId: controlId, op: 'insertRow' })); notifyContentChanged(); } },
          { label: '表格：删除末尾行', fn: function () { updateFromState(syncRpc('/api/emr/table-op', 'POST', { controlId: controlId, op: 'deleteRow' })); notifyContentChanged(); } },
          { label: '表格：右侧插入列', fn: function () { updateFromState(syncRpc('/api/emr/table-op', 'POST', { controlId: controlId, op: 'insertCol' })); notifyContentChanged(); } },
          { label: '表格：合并首行单元格', fn: function () { updateFromState(syncRpc('/api/emr/table-op', 'POST', { controlId: controlId, op: 'merge', rowIndex: 0, colIndex: 0, rowSpan: 1, colSpan: 2 })); notifyContentChanged(); } },
          { label: '表格：设置斜线表头', fn: function () { updateFromState(syncRpc('/api/emr/table-op', 'POST', { controlId: controlId, op: 'diagonal', rowIndex: 0, colIndex: 0 })); notifyContentChanged(); } },
          { divider: true },
          { label: '插入分页符', fn: function () { updateFromState(syncRpc('/api/emr/command', 'POST', { controlId: controlId, command: 'InsertPageBreak' })); notifyContentChanged(); } },
          { label: '设计器：数据元属性', fn: function () { showDesignerFieldPopup(clientX, clientY); } },
          { label: '页面设置', fn: function () { showPageSettingsPopup(clientX, clientY); } },
          { label: rootElement.InComplexViewMode() ? '切换为清洁视图（隐藏留痕）' : '切换为留痕视图（显示留痕）', fn: function () { rootElement.DCExecuteCommand(rootElement.InComplexViewMode() ? 'CleanViewMode' : 'ComplexViewMode', false, null); } },
          { divider: true },
          { label: '打印病历', fn: function () { rootElement.PrintDocument({}); } }
        ];
        menuItems.forEach(function (it) {
          if (it.divider) {
            var hr = document.createElement('div');
            hr.style.cssText = 'height:1px;background:#E5E7EB;margin:4px 0;';
            menu.appendChild(hr);
            return;
          }
          var row = document.createElement('div');
          row.style.cssText = 'padding:5px 14px;cursor:pointer;color:#1E293B;white-space:nowrap;';
          row.textContent = it.label;
          row.onmouseenter = function () { row.style.background = '#EFF6FF'; };
          row.onmouseleave = function () { row.style.background = 'transparent'; };
          row.onclick = function () {
            closePopupMenu();
            it.fn();
          };
          menu.appendChild(row);
        });
      });
    }

    function findLocalHitBox(page, x, y) {
      var boxes = (page && page.hitBoxes) || [];
      for (var i = boxes.length - 1; i >= 0; i--) {
        var b = boxes[i];
        if (x >= b.x && x <= b.x + b.width && y >= b.y && y <= b.y + b.height) {
          return b;
        }
      }
      return null;
    }

    var dragStart = null;
    var isDragging = false;
    var hasDragged = false;

    function createManagedPageCanvas() {
      var canvas = document.createElement('canvas');
      canvas.setAttribute('dctype', 'page');
      canvas.className = 'pagecss' + controlId;
      canvas.style.boxShadow = '0 2px 8px rgba(0,0,0,0.12)';
      canvas.style.margin = '0 auto 16px auto';
      canvas.style.display = 'block';
      canvas.style.background = '#FFFFFF';
      canvas.style.cursor = 'text';

      canvas.addEventListener('mousedown', function (ev) {
        if (ev.button !== 0) return;
        dragStart = getCanvasLogicalCoords(canvas, ev);
        isDragging = true;
        hasDragged = false;
        hideHoverTooltip();
      });

      canvas.addEventListener('mousemove', function (ev) {
        var cur = getCanvasLogicalCoords(canvas, ev);
        if (isDragging && dragStart) {
          if (cur.pageIndex !== dragStart.pageIndex || Math.abs(cur.x - dragStart.x) > 5 || Math.abs(cur.y - dragStart.y) > 5) {
            hasDragged = true;
          }
          return;
        }
        // 零网络本地悬停提示（支持 ToolTip 如“双击修改诊断”与四级医师修订人/时间气泡）
        var hit = findLocalHitBox(canvas.__sunPageData, cur.x, cur.y);
        if (hit && (hit.revisionInfo || hit.toolTip)) {
          var msg = [hit.toolTip, hit.revisionInfo].filter(Boolean).join('\n');
          showHoverTooltip(msg, ev.clientX, ev.clientY);
        } else {
          hideHoverTooltip();
        }
      });

      canvas.addEventListener('mouseleave', function () {
        hideHoverTooltip();
      });

      canvas.addEventListener('mouseup', function (ev) {
        if (!isDragging || !dragStart) return;
        var endCoords = getCanvasLogicalCoords(canvas, ev);
        isDragging = false;
        if (hasDragged) {
          var selState = syncRpc('/api/emr/select', 'POST', {
            controlId: controlId,
            pageIndex: endCoords.pageIndex,
            startPageIndex: dragStart.pageIndex,
            startX: dragStart.x,
            startY: dragStart.y,
            endX: endCoords.x,
            endY: endCoords.y
          });
          updateFromState(selState);
          notifySelectionChanged();
          imeInput.style.left = ev.clientX + 'px';
          imeInput.style.top = ev.clientY + 'px';
          imeInput.focus();
        }
      });

      canvas.addEventListener('click', function (ev) {
        if (hasDragged) {
          hasDragged = false;
          return;
        }
        closePopupMenu();
        var coords = getCanvasLogicalCoords(canvas, ev);
        var hitRes = syncRpc('/api/emr/hittest', 'POST', {
          controlId: controlId,
          pageIndex: coords.pageIndex,
          x: coords.x,
          y: coords.y,
          isDoubleClick: false
        });
        if (hitRes.state) updateFromState(hitRes.state);
        if (hitRes.field && hitRes.field.id) {
          currentFocusedField = buildFieldObject(hitRes.field);
          var customAttrs = hitRes.field.customAttributes || {};
          var editStyleLower = String(hitRes.field.editStyle || '').toLowerCase();
          if (!rootElement.Readonly && !hitRes.field.readonlySubDocument) {
            if (editStyleLower === 'date' || editStyleLower === 'datetime') {
              showDatePickerPopup(rootElement, hitRes.field, ev.clientX, ev.clientY);
            } else if (customAttrs['1827960575406481408'] || (hitRes.field.listItems && hitRes.field.listItems.length > 0)) {
              showQueryListDropdown(rootElement, hitRes.field, ev.clientX, ev.clientY);
            }
          }
        } else {
          currentFocusedField = null;
        }
        notifySelectionChanged();
        imeInput.style.left = ev.clientX + 'px';
        imeInput.style.top = ev.clientY + 'px';
        imeInput.focus();
      });

      canvas.addEventListener('dblclick', function (ev) {
        ev.preventDefault();
        closePopupMenu();
        var coords = getCanvasLogicalCoords(canvas, ev);
        var hitRes = syncRpc('/api/emr/hittest', 'POST', {
          controlId: controlId,
          pageIndex: coords.pageIndex,
          x: coords.x,
          y: coords.y,
          isDoubleClick: true
        });
        if (hitRes.state) updateFromState(hitRes.state);
        if (hitRes.hit && hitRes.hit.elementType === 'XTextMedicalExpressionElement' && !rootElement.Readonly) {
          showMedicalExprEditor(hitRes.hit, ev.clientX, ev.clientY);
          return;
        }
        if (hitRes.field && hitRes.field.id) {
          if (!hitRes.field.readonlySubDocument) dispatchDoubleClickToBusiness(hitRes.field, ev.clientX, ev.clientY);
        } else {
          clientLog('dblclick_miss', { x: coords.x, y: coords.y, pageIndex: coords.pageIndex });
        }
      });

      canvas.addEventListener('contextmenu', function (ev) {
        var coords = getCanvasLogicalCoords(canvas, ev);
        if (typeof rootElement.EventShowContextMenu === 'function') {
          ev.preventDefault();
          rootElement.EventShowContextMenu.call(rootElement, rootElement, {
            ElementType: (currentFocusedField && 'XTextInputFieldElement') || 'XTextBody',
            ElementID: (currentFocusedField && currentFocusedField.ID) || '',
            ElementName: (currentFocusedField && currentFocusedField.Name) || '',
            PageIndex: coords.pageIndex,
            X: ev.clientX,
            Y: ev.clientY,
            NativeEvent: ev
          });
        } else {
          ev.preventDefault();
          showBuiltInContextMenu(ev.clientX, ev.clientY);
        }
      });

      return canvas;
    }

    function redrawAllCanvases() {
      var pages = (currentState && currentState.layout && currentState.layout.pages) || [];
      var hideAdornments = Boolean(currentState && currentState.printPreviewMode);
      for (var pIdx = 0; pIdx < pages.length && pIdx < pageCanvases.length; pIdx++) {
        renderPageToCanvas(pageCanvases[pIdx], pages[pIdx], zoomRate, hideAdornments, redrawAllCanvases);
      }
    }

    function updateFromState(state) {
      currentState = state;
      var pages = (state && state.layout && state.layout.pages) || [];

      while (pageCanvases.length > pages.length) {
        var removed = pageCanvases.pop();
        if (removed && removed.parentNode) removed.parentNode.removeChild(removed);
      }
      while (pageCanvases.length < pages.length) {
        var c = createManagedPageCanvas();
        pageCanvases.push(c);
        pageContainer.appendChild(c);
      }

      var hideAdornments = Boolean(state && state.printPreviewMode);
      for (var pIdx = 0; pIdx < pages.length; pIdx++) {
        var page = pages[pIdx];
        var canvas = pageCanvases[pIdx];
        canvas.__sunPageData = page;
        canvas.dataset.pageIndex = String(page.pageIndex);
        renderPageToCanvas(canvas, page, zoomRate, hideAdornments, redrawAllCanvases);
      }

      rootElement.PageCount = state?.pageCount ?? 1;
      rootElement.FocusedPageIndexBase0 = (state && state.focusedPageIndexBase0) || 0;
      rootElement.PageIndex = rootElement.FocusedPageIndexBase0;
      var writerSelection = state && state.writerSelection;
      rootElement.SelectedText = writerSelection ? writerSelection.text : ((state && state.selectedText) || '');
      rootElement.SelectionLength = writerSelection ? writerSelection.length : ((state && state.selectionLength) || 0);
      var writerPoint = writerSelection && writerSelection.startPosition;
      rootElement.SelectionStartPosition = writerPoint ? { X: writerPoint.x, Y: writerPoint.y } : { X: 0, Y: 0 };
    }

    imagePicker.addEventListener('change', function () {
      var file = imagePicker.files && imagePicker.files[0];
      if (!file) return;
      var reader = new FileReader();
      reader.onload = function () {
        updateFromState(syncRpc('/api/emr/insert-image', 'POST', {
          controlId: controlId,
          id: 'IMG_' + Date.now(),
          name: file.name,
          base64Data: String(reader.result || ''),
          width: 140,
          height: 60
        }));
        notifyContentChanged();
      };
      reader.readAsDataURL(file);
      imagePicker.value = '';
    });

    toolbarPanel.addEventListener('click', function (ev) {
      var btn = ev.target.closest('button');
      if (!btn) return;
      var cmd = btn.getAttribute('data-emr-cmd');
      if (cmd) {
        updateFromState(syncRpc('/api/emr/command', 'POST', { controlId: controlId, command: cmd, showUi: false, param: null }));
        notifyContentChanged();
        return;
      }
      var action = btn.getAttribute('data-emr-action');
      var rect = btn.getBoundingClientRect();
      if (action === 'copy' || action === 'cut') {
        var selText = rootElement.SelectedText || (currentFocusedField && currentFocusedField.Text) || '';
        if (selText && navigator.clipboard) navigator.clipboard.writeText(selText);
        if (action === 'cut' && !rootElement.Readonly) {
          if (rootElement.SelectionLength !== 0) {
            updateFromState(syncRpc('/api/emr/key', 'POST', { controlId: controlId, key: 'Cut' }));
            notifyContentChanged();
          } else if (currentFocusedField && currentFocusedField.ID && !currentFocusedField.ReadonlySubDocument) {
            rootElement.SetElementInnerValueStringByID(currentFocusedField.ID, '', '');
          }
        }
      } else if (action === 'paste') {
        if (!rootElement.Readonly && navigator.clipboard && navigator.clipboard.readText) {
          navigator.clipboard.readText().then(function (clipText) {
            if (clipText) {
              updateFromState(syncRpc('/api/emr/type-text', 'POST', { controlId: controlId, text: clipText }));
              notifyContentChanged();
            }
          }).catch(function () {});
        }
      } else if (action === 'image') {
        if (!rootElement.Readonly) imagePicker.click();
      } else if (action === 'find') {
        showFindReplacePopup(rect.left, rect.bottom);
      } else if (action === 'pagesetup') {
        showPageSettingsPopup(rect.left, rect.bottom);
      } else if (action === 'export-pdf') {
        rootElement.DownLoadFile('local.pdf');
      } else if (action === 'designer') {
        showDesignerFieldPopup(rect.left, rect.bottom);
      } else if (action === 'symbol') {
        var symbols = ['℃', '℉', '±', '≥', '≤', '×', '÷', 'α', 'β', 'γ', 'μ', '→', '↑', '↓', 'Ⅰ', 'Ⅱ', 'Ⅲ', 'Ⅳ', 'Ⅴ', '‰', '²', '³', '°', '※'];
        openAnchoredPopup(rect.left, rect.bottom, function (menu) {
          menu.style.display = 'grid';
          menu.style.gridTemplateColumns = 'repeat(6, 32px)';
          menu.style.gap = '4px';
          symbols.forEach(function (sym) {
            var b = document.createElement('button');
            b.type = 'button';
            b.textContent = sym;
            b.style.cssText = 'height:28px;border:1px solid #E2E8F0;border-radius:4px;background:#F8FAFC;cursor:pointer;font-size:13px;';
            b.onclick = function () {
              updateFromState(syncRpc('/api/emr/type-text', 'POST', { controlId: controlId, text: sym }));
              notifyContentChanged();
              closePopupMenu();
            };
            menu.appendChild(b);
          });
        });
      } else if (action === 'formula') {
        var formulas = [
          { label: '月经史分式', payload: { expressionType: 'MenstrualHistory', leftValue: '13', topValue: '5-6', bottomValue: '28-30', rightValue: '2026-11-15' } },
          { label: '十字牙位图', payload: { expressionType: 'DentalArch', leftValue: '76', topValue: '68', bottomValue: '5', rightValue: '67' } },
          { label: '瞳孔对光反射图', payload: { expressionType: 'PupilChart', leftValue: '3.0', topValue: '灵敏', bottomValue: '灵敏', rightValue: '3.0' } },
          { label: '胎心位置十字图', payload: { expressionType: 'FetalHeart', leftValue: '142', topValue: '', bottomValue: '', rightValue: '' } },
          { label: 'VAS 疼痛评分尺', payload: { expressionType: 'PainScale', seriesData: '4' } },
          { label: '三测单体温趋势图', payload: { expressionType: 'VitalSignsMiniChart', seriesData: '36.8,37.6,38.8,37.5,36.7' } }
        ];
        openAnchoredPopup(rect.left, rect.bottom, function (menu) {
          menu.style.minWidth = '160px';
          menu.style.padding = '4px 0';
          formulas.forEach(function (f) {
            var row = document.createElement('div');
            row.style.cssText = 'padding:6px 14px;cursor:pointer;white-space:nowrap;';
            row.textContent = f.label;
            row.onmouseenter = function () { row.style.background = '#EFF6FF'; };
            row.onmouseleave = function () { row.style.background = 'transparent'; };
            row.onclick = function () {
              var body = Object.assign({ controlId: controlId, id: 'EXPR_' + f.payload.expressionType + '_' + Date.now() }, f.payload);
              updateFromState(syncRpc('/api/emr/medical-expr', 'POST', body));
              notifyContentChanged();
              closePopupMenu();
            };
            menu.appendChild(row);
          });
        });
      }
    });

    toolbarPanel.addEventListener('change', function (ev) {
      var target = ev.target;
      var selCmd = target.getAttribute('data-emr-select') || target.getAttribute('data-emr-color');
      if (selCmd && target.value) {
        updateFromState(syncRpc('/api/emr/command', 'POST', { controlId: controlId, command: selCmd, showUi: false, param: target.value }));
        notifyContentChanged();
      }
    });

    function commitImeText() {
      var text = imeInput.value;
      imeInput.value = '';
      if (!text || rootElement.Readonly) return;
      var state = syncRpc('/api/emr/type-text', 'POST', { controlId: controlId, text: text });
      updateFromState(state);
      if (state && state.commandApplied) notifyContentChanged();
    }

    imeInput.addEventListener('compositionstart', function () { isComposing = true; });
    imeInput.addEventListener('compositionend', function () {
      isComposing = false;
      commitImeText();
    });
    imeInput.addEventListener('input', function () {
      if (!isComposing) commitImeText();
    });
    imeInput.addEventListener('paste', function (ev) {
      if (rootElement.Readonly) return;
      var clipText = (ev.clipboardData || window.clipboardData) ? (ev.clipboardData || window.clipboardData).getData('text') : '';
      if (clipText) {
        ev.preventDefault();
        updateFromState(syncRpc('/api/emr/type-text', 'POST', { controlId: controlId, text: clipText }));
        notifyContentChanged();
      }
    });
    imeInput.addEventListener('keydown', function (ev) {
      if (isComposing) return;
      var k = ev.key.toLowerCase();
      if (ev.ctrlKey || ev.metaKey) {
        if (k === 'f' || k === 'h') {
          ev.preventDefault();
          var r = toolbarPanel.getBoundingClientRect();
          showFindReplacePopup(r.right - 300, r.bottom);
          return;
        }
        if (k === 'z' || k === 'y') {
          ev.preventDefault();
          var historyCommand = k === 'y' || ev.shiftKey ? 'Redo' : 'Undo';
          var historyState = syncRpc('/api/emr/command', 'POST', { controlId: controlId, command: historyCommand });
          updateFromState(historyState);
          if (historyState && historyState.commandApplied) notifyContentChanged();
          return;
        }
        if (k === 'a') {
          ev.preventDefault();
          rootElement.SelectAll();
          return;
        }
        if (k === 'b' || k === 'i') {
          ev.preventDefault();
          updateFromState(syncRpc('/api/emr/command', 'POST', { controlId: controlId, command: k === 'b' ? 'Bold' : 'Italic' }));
          notifyContentChanged();
          return;
        }
        if (k === 'c' || k === 'x') {
          var selText = rootElement.SelectedText || (currentFocusedField && currentFocusedField.Text) || '';
          if (selText && navigator.clipboard) navigator.clipboard.writeText(selText);
        if (k === 'x' && !rootElement.Readonly && rootElement.SelectionLength !== 0) {
            ev.preventDefault();
            updateFromState(syncRpc('/api/emr/key', 'POST', { controlId: controlId, key: 'Cut' }));
            notifyContentChanged();
          }
          return;
        }
      }
      if (ev.key === 'Tab') {
        ev.preventDefault();
        updateFromState(syncRpc('/api/emr/key', 'POST', { controlId: controlId, key: ev.shiftKey ? 'ShiftTab' : 'Tab' }));
        notifySelectionChanged();
        return;
      }
      if (['ArrowLeft', 'ArrowRight', 'ArrowUp', 'ArrowDown', 'Home', 'End', 'Backspace', 'Delete', 'Enter'].indexOf(ev.key) >= 0) {
        ev.preventDefault();
        var key = ev.key === 'Enter' && ev.shiftKey ? 'ShiftEnter' : ev.key;
        updateFromState(syncRpc('/api/emr/key', 'POST', { controlId: controlId, key: key }));
        if (ev.key === 'Backspace' || ev.key === 'Delete' || ev.key === 'Enter') {
          notifyContentChanged();
        } else {
          notifySelectionChanged();
        }
      }
    });

    rootElement.AboutControl = true;
    rootElement.PageIndex = 0;
    rootElement.PageCount = 1;
    rootElement.FocusedPageIndexBase0 = 0;
    rootElement.SelectedText = '';
    rootElement.SelectionLength = 0;
    rootElement.SelectionStartPosition = { X: 0, Y: 0 };
    rootElement.DocumentOptions = {
      BehaviorOptions: { FormView: 'Disable', OutputFormatedXMLSource: true },
      ViewOptions: { AdornTextBackColor: '#E8F4FF', AdornTextVisibility: 'Actived' },
      SecurityOptions: {}
    };

    Object.defineProperty(rootElement, 'Modified', {
      get: function () { return Boolean(currentState && currentState.modified); },
      set: function (val) {
        var flag = Boolean(val);
        if (currentState) currentState.modified = flag;
        try { syncRpc('/api/emr/modified', 'POST', { controlId: controlId, modified: flag }); } catch (e) {}
      },
      configurable: true
    });

    var isReadonly = false;
    Object.defineProperty(rootElement, 'Readonly', {
      get: function () { return isReadonly; },
      set: function (val) {
        isReadonly = Boolean(val);
        imeInput.readOnly = isReadonly;
        try { syncRpc('/api/emr/readonly', 'POST', { controlId: controlId, readonly: isReadonly }); } catch (e) {}
      },
      configurable: true
    });

    rootElement.SetRegisterCode = function () { return true; };
    rootElement.RegisterCode = '';
    rootElement.SetOptions = function () { return true; };
    rootElement.getModified = function () { return rootElement.Modified; };
    rootElement.resetModified = function (flag) { rootElement.Modified = Boolean(flag); return rootElement.Modified; };
    rootElement.SetControlReadonly = function (ro) { rootElement.Readonly = Boolean(ro); };
    rootElement.SetReadonly = function (ro) { rootElement.Readonly = Boolean(ro); };
    rootElement.SetToolBarVisibility = function (visible) {
      toolbarPanel.style.display = visible ? 'block' : 'none';
      pageContainer.style.height = visible ? 'calc(100% - 40px)' : '100%';
      return true;
    };
    rootElement.ApplyDocumentOptions = function () {
      var fv = (rootElement.DocumentOptions && rootElement.DocumentOptions.BehaviorOptions && rootElement.DocumentOptions.BehaviorOptions.FormView) || 'Disable';
      updateFromState(syncRpc('/api/emr/command', 'POST', { controlId: controlId, command: 'SetFormView', param: fv }));
    };

    rootElement.LoadDocumentFromString = function (strData, strFormat, specifyLoadPart, errorCallback) {
      try {
        var state = syncRpc('/api/emr/load-xml', 'POST', {
          controlId: controlId,
          xml: strData || '',
          format: strFormat || 'xml',
          specifyLoadPart: specifyLoadPart || 'All'
        });
        updateFromState(state);
        if (state?.commandApplied === false) return false;
        if (typeof rootElement.DocumentLoad === 'function') {
          rootElement.DocumentLoad.call(rootElement, rootElement, {
            ElementHashCode: 0,
            ElementID: controlId,
            ElementName: null,
            ElementType: 'XTextDocument',
            WriterControl: rootElement
          });
        }
        return true;
      } catch (err) {
        if (typeof errorCallback === 'function') errorCallback(err);
        return false;
      }
    };

    rootElement.SaveDocumentToString = function (arg1, arg2) {
      var fileFormat = 'xml';
      var opts = {};
      if (typeof arg1 === 'string') {
        fileFormat = arg1;
        opts = arg2 || {};
      } else if (arg1 && typeof arg1 === 'object') {
        fileFormat = arg1.FileFormat || arg1.fileformat || 'xml';
        opts = arg1;
      }
      var commitUserTrace = String(opts.commitusertrace != null ? opts.commitusertrace : (opts.CommitUserTrace != null ? opts.CommitUserTrace : 'false')).toLowerCase() === 'true';
      var outputFormatXml = String(opts.outputformatxml != null ? opts.outputformatxml : (opts.OutputFormatXml != null ? opts.OutputFormatXml : 'true')).toLowerCase() !== 'false';
      var clearDataBindingContent = Boolean(opts.cleardatabindingcontent || opts.ClearDataBindingContent);
      var specifySavePart = opts.specifysavepart || opts.SpecifySavePart || 'All';
      var includeHiddenText = Boolean(opts.IncludeHiddenText || opts.includeHiddenText);
      var includeLabelUnitText = opts.IncludeLabelUnitText !== undefined ? Boolean(opts.IncludeLabelUnitText) : true;
      var saveFormat = String(fileFormat).toLowerCase();

      var res = syncRpc('/api/emr/save', 'POST', {
        controlId: controlId,
        fileFormat: saveFormat === 'json' ? 'dcwriter-json' : (saveFormat === 'text' || saveFormat === 'txt' ? 'dcwriter-text' : saveFormat),
        commitUserTrace: commitUserTrace,
        outputFormatXml: outputFormatXml,
        clearDataBindingContent: clearDataBindingContent,
        specifySavePart: specifySavePart,
        includeHiddenText: includeHiddenText,
        includeLabelUnitText: includeLabelUnitText
      });
      return (res && res.content) || '';
    };

    rootElement.DownLoadFile = function (format, fileName) {
      var fmt = String(format || 'xml').toLowerCase();
      if (fmt === 'local.pdf' || fmt === 'pdf') {
        var pages = (currentState && currentState.layout && currentState.layout.pages) || [];
        if (pages.length === 0) return false;
        createDocumentPdf(pages).then(function (pdf) {
          downloadBlob(pdf, fileName || 'medical-record.pdf');
        }).catch(function (error) {
          rootElement.dispatchEvent(new CustomEvent('chartquill-export-error', { detail: { format: 'pdf' } }));
          console.error('[ChartQuill] PDF export failed', error);
        });
        return true;
      }
      var content = rootElement.SaveDocumentToString(fmt);
      downloadBlob(new Blob([content], { type: 'text/plain;charset=utf-8' }), fileName || ('medical-record.' + (fmt === 'text' ? 'txt' : fmt)));
      return true;
    };

    rootElement.ClearDocumentBody = function () {
      updateFromState(syncRpc('/api/emr/load-xml', 'POST', { controlId: controlId, xml: '', format: 'xml' }));
    };
    rootElement.ClearContent = rootElement.ClearDocumentBody;

    rootElement.InsertXmlString = function (xmlContent) {
      updateFromState(syncRpc('/api/emr/insert-raw-xml', 'POST', { controlId: controlId, xml: xmlContent }));
      notifyContentChanged();
      return true;
    };
    rootElement.InsertXmlBase64String = function (b64) {
      return rootElement.InsertXmlString(atob(b64));
    };

    rootElement.SetElementInnerValueStringByID = function (element, newValue, newText) {
      var id = typeof element === 'string' ? element : (element && element.ID) || '';
      var state = syncRpc('/api/emr/set-field', 'POST', {
        controlId: controlId,
        elementId: id,
        newValue: newValue != null ? String(newValue) : null,
        newText: newText != null ? String(newText) : ''
      });
      updateFromState(state);
      var applied = state && state.commandApplied === true;
      if (applied) notifyContentChanged();
      return Boolean(applied);
    };
    rootElement.SetElementTextByID = function (element, newText) {
      return rootElement.SetElementInnerValueStringByID(element, newText, newText);
    };

    rootElement.GetAllInputFields = function () {
      return ((currentState && currentState.inputFields) || []).map(buildFieldObject);
    };

    rootElement.GetElementsById = function (id) {
      if (id == null) return syncRpc('/api/emr/anonymous-elements', 'POST', { controlId: controlId });
      return ((currentState && currentState.elementLookup) || [])
        .filter(function (entry) { return entry.id === id; })
        .map(function (entry) { return entry.nativeHandle; });
    };

    rootElement.getElementsByAttributes = function (options) {
      if (!options) return null;
      var handles = syncRpc('/api/emr/find-elements', 'POST', {
        controlId: controlId, attributes: options.Attributes, fieldType: options.fieldtype
      });
      return handles.map(function (handle) { return rootElement.GetElementProperties(handle); }).filter(Boolean);
    };

    rootElement.GetElementCustomAttributes = function (elementOrId) {
      var found = rootElement.GetElementProperties(elementOrId);
      var attrs = found && (found.CustomAttributes || found.Attributes);
      return attrs && Object.keys(attrs).length ? attrs : null;
    };

    rootElement.CurrentInputField = function () { return currentFocusedField; };
    rootElement.GetElementByIdExt = async function (id) { return id == null ? null : rootElement.GetElementsById(id)[0] ?? null; };
    rootElement.GetElementProperties = function (eleOrId) {
      if (typeof eleOrId === 'string' || typeof eleOrId === 'number') {
        var handle = typeof eleOrId === 'number' ? eleOrId : rootElement.GetElementsById(eleOrId)[0];
        if (handle == null) return null;
        var props = syncRpc('/api/emr/element-properties', 'POST', { controlId: controlId, handle: handle });
        if (!props) return null;
        var field = ((currentState && currentState.inputFields) || []).find(function (item) { return item.nativeHandle === handle; });
        return field ? Object.assign(buildFieldObject(field), props) : props;
      }
      return eleOrId || currentFocusedField;
    };

    rootElement.DocumentSelection = function (format) {
      var res = syncRpc('/api/emr/selection', 'POST', { controlId: controlId, format: format || 'TEXT' });
      return res ? res.content : '';
    };

    rootElement.SelectAll = function () {
      updateFromState(syncRpc('/api/emr/select', 'POST', { controlId: controlId, selectAll: true }));
      notifySelectionChanged();
    };

    rootElement.DeleteSelection = function () {
      if (!rootElement.Readonly) {
        var state = syncRpc('/api/emr/command', 'POST', { controlId: controlId, command: 'DeleteSelection' });
        updateFromState(state);
        if (state && state.commandApplied) notifyContentChanged();
      }
      return false;
    };

    rootElement.DocumentValueValidate = async function () {
      return (currentState && currentState.validationErrors) || [];
    };

    rootElement.UserLoginByUserLoginInfo = async function (loginInfo, enableTrack) {
      updateFromState(syncRpc('/api/emr/login', 'POST', {
        controlId: controlId,
        userId: (loginInfo && loginInfo.ID) || 'DOC_01',
        userName: (loginInfo && loginInfo.Name) || '医师',
        permissionLevel: (loginInfo && typeof loginInfo.permissionLevel === 'number') ? loginInfo.permissionLevel : 0,
        enableTrack: enableTrack !== false
      }));
      return true;
    };

    rootElement.InComplexViewMode = function () {
      return Boolean(currentState && currentState.inComplexViewMode);
    };

    rootElement.InCleanViewMode = function () { return !rootElement.InComplexViewMode(); };
    rootElement.CleanViewMode = function () {
      updateFromState(syncRpc('/api/emr/command', 'POST', { controlId: controlId, command: 'CleanViewMode' }));
    };
    rootElement.ComplexViewMode = function () {
      updateFromState(syncRpc('/api/emr/command', 'POST', { controlId: controlId, command: 'ComplexViewMode' }));
    };

    rootElement.DCExecuteCommand = async function (command, showUi, param) {
      updateFromState(syncRpc('/api/emr/command', 'POST', {
        controlId: controlId,
        command: command,
        showUi: Boolean(showUi),
        param: param != null ? String(param) : null
      }));
      return !['Undo', 'Redo', 'ClearUndo'].includes(command);
    };
    rootElement.ExecuteCommand = rootElement.DCExecuteCommand;
    ['Undo', 'Redo', 'ClearUndo'].forEach(function (command) {
      rootElement[command] = function () {
        updateFromState(syncRpc('/api/emr/command', 'POST', { controlId: controlId, command: command }));
      };
    });
    rootElement.MoveRight = function () {
      updateFromState(syncRpc('/api/emr/key', 'POST', { controlId: controlId, key: 'MoveRight' }));
    };

    rootElement.SetDocumentParameterValue = function (name, valueObj) {
      updateFromState(syncRpc('/api/emr/bind-datasource', 'POST', {
        controlId: controlId,
        dataSourceName: String(name),
        values: valueObj || {},
        applyImmediately: true
      }));
    };
    rootElement.WriteDataFromDataSourceToDocument = function () {
      updateFromState(syncRpc('/api/emr/write-datasource-to-doc', 'POST', { controlId: controlId }));
    };
    rootElement.WriteDataFromDocumentToDataSource = function () {
      try { syncRpc('/api/emr/write-doc-to-datasource', 'POST', { controlId: controlId }); } catch (e) {}
    };
    rootElement.GetDocumentParameterValue = function (name) {
      try {
        return syncRpc('/api/emr/get-datasource?controlId=' + encodeURIComponent(controlId) + '&name=' + encodeURIComponent(String(name || '')), 'GET');
      } catch (e) {
        return {};
      }
    };
    rootElement.GetDataSourceBindingDescriptions = function () {
      return (currentState && currentState.dataSourceBindings) || [];
    };
    rootElement.GetDataSourceBindingDescriptionsJSON = function () {
      return JSON.stringify(rootElement.GetDataSourceBindingDescriptions());
    };

    rootElement.FocusElementById = function (id) {
      var res = syncRpc('/api/emr/focus', 'POST', { controlId: controlId, elementId: String(id || '') });
      if (res && res.state) {
        updateFromState(res.state);
        var pageIdx = (res.state.focusedPageIndexBase0) || 0;
        if (pageCanvases[pageIdx]) {
          pageCanvases[pageIdx].scrollIntoView({ behavior: 'smooth', block: 'center' });
        }
      }
      return Boolean(res && res.ok);
    };
    rootElement.FocusElement = function (elOrId) {
      var id = typeof elOrId === 'string' ? elOrId : (elOrId && elOrId.ID) || '';
      return rootElement.FocusElementById(id);
    };

    rootElement.GetDocumentPageNum = function () { return currentState?.pageCount ?? 1; };
    rootElement.getVisiblePageNumbers = function () {
      var nums = [];
      for (var i = 0; i < pageCanvases.length; i++) nums.push(i + 1);
      return currentState?.pageCount === 0 ? [] : nums.length ? nums : [1];
    };
    rootElement.GetZoomRate = function () { return zoomRate; };
    rootElement.SetZoomRate = function (r) {
      zoomRate = Math.max(0.25, Math.min(4.0, Number(r) || 1.0));
      updateFromState(currentState);
    };
    rootElement.RefreshDocument = function () { updateFromState(currentState); };
    rootElement.RefreshInnerView = function () { updateFromState(currentState); };

    rootElement.AppendSubDocuments = async function (options) {
      if (options && Array.isArray(options.Files)) {
        updateFromState(syncRpc('/api/emr/subdocs', 'POST', {
          controlId: controlId,
          files: options.Files,
          options: (options.Options || []).map(function (o) {
            return { id: o.id, title: o.title, readonly: Boolean(o.readonly), newpage: Boolean(o.newpage) };
          }),
          useBase64: String(options.Usebase64 != null ? options.Usebase64 : (options.UseBase64 || 'false')).toLowerCase() === 'true',
          afterSubDocId: null,
          insertAfter: true
        }));
      } else {
        updateFromState(syncRpc('/api/emr/append-subdoc?controlId=' + encodeURIComponent(controlId) + '&sessionId=' + encodeURIComponent(sessionId), 'POST'));
      }
    };
    rootElement.InsertSubDocuments = async function (options, afterElement, insertAfter) {
      if (options && Array.isArray(options.Files)) {
        var anchor = afterElement == null ? null : rootElement.GetElementProperties(afterElement);
        var note = anchor && anchor.EditStyle === 'SubDocument' ? findSubDocument(anchor.ID) : null;
        var state = syncRpc('/api/emr/subdocs', 'POST', {
          controlId: controlId,
          files: options.Files,
          options: (options.Options || []).map(function (o) {
            return { id: o.id, title: o.title, readonly: Boolean(o.readonly), newpage: Boolean(o.newpage) };
          }),
          useBase64: String(options.Usebase64 != null ? options.Usebase64 : (options.UseBase64 || 'false')).toLowerCase() === 'true',
          afterSubDocId: note ? note.id : rootElement.CurrentSubDoc(),
          insertAfter: !note || insertAfter !== false
        });
        updateFromState(state);
        return Boolean(state && state.commandApplied);
      }
      return false;
    };
    rootElement.GetAllSubDocumentIDs = function () { return (currentState && currentState.subDocumentIds) || []; };
    rootElement.SelectSubDocumentByID = function (subDocId) {
      var res = syncRpc('/api/emr/select-subdoc', 'POST', { controlId: controlId, subDocId: String(subDocId || '') });
      if (!res || !res.ok) return false;
      updateFromState(res.state);
      var note = findSubDocument(subDocId);
      var canvas = note && pageCanvases[note.position.ownerPageIndex];
      if (canvas) {
        if (pageContainer.scrollHeight > pageContainer.clientHeight) {
          pageContainer.scrollTo({
            top: canvas.offsetTop + note.position.topInOwnerPage * 96 / 300 * zoomRate,
            behavior: 'smooth'
          });
        } else {
          canvas.scrollIntoView({ behavior: 'smooth', block: 'start' });
        }
      }
      return true;
    };
    rootElement.CurrentSubDoc = function () { return (currentState && currentState.currentSubDocumentId) || ''; };

    rootElement.LoadPrintPreview = async function () {
      updateFromState(syncRpc('/api/emr/command', 'POST', { controlId: controlId, command: 'LoadPrintPreview' }));
    };
    rootElement.ClosePrintPreview = async function () {
      updateFromState(syncRpc('/api/emr/command', 'POST', { controlId: controlId, command: 'ClosePrintPreview' }));
    };
    rootElement.IsPrintPreview = function () { return Boolean(currentState && currentState.printPreviewMode); };
    rootElement.SetJumpPrintMode = function (flag) {
      updateFromState(syncRpc('/api/emr/command', 'POST', { controlId: controlId, command: 'SetJumpPrintMode', param: flag ? 'true' : 'false' }));
    };

    rootElement.PrintDocument = function (opts) {
      var off = (opts && opts.BodyLayoutOffset) || 0;
      var printState = syncRpc('/api/emr/init?controlId=' + encodeURIComponent(controlId) + '&offset=' + off, 'GET');
      var pages = (printState && printState.layout && printState.layout.pages) || [];
      if (opts && opts.PrintRange === 'CurrentPage') {
        pages = pages.filter(function (page) { return page.pageIndex === rootElement.FocusedPageIndexBase0; });
        if (pages.length === 0) {
          if (typeof opts.CompletedCallback === 'function') opts.CompletedCallback();
          return;
        }
      }

      try {
        var iframe = document.createElement('iframe');
        iframe.style.cssText = 'position:fixed;right:0;bottom:0;width:0;height:0;border:0;visibility:hidden;';
        document.body.appendChild(iframe);
        var doc = iframe.contentWindow.document;
        doc.open();
        doc.write('<!DOCTYPE html><html><head><style>@page{margin:0;}body{margin:0;background:#FFF;}img{display:block;width:100%;page-break-after:always;}img:last-child{page-break-after:auto;}</style></head><body></body></html>');
        doc.close();

        for (var i = 0; i < pages.length; i++) {
          var tmpCanvas = document.createElement('canvas');
          renderPageToCanvas(tmpCanvas, pages[i], 1.5, true);
          var img = doc.createElement('img');
          img.src = tmpCanvas.toDataURL('image/png');
          doc.body.appendChild(img);
        }

        setTimeout(function () {
          try {
            iframe.contentWindow.focus();
            iframe.contentWindow.print();
          } catch (e) {}
          setTimeout(function () {
            if (iframe.parentNode) iframe.parentNode.removeChild(iframe);
            if (opts && typeof opts.CompletedCallback === 'function') opts.CompletedCallback();
          }, 300);
        }, 120);
      } catch (e) {
        if (opts && typeof opts.CompletedCallback === 'function') opts.CompletedCallback();
      }
    };

    rootElement.Dispose = function () {
      closePopupMenu();
      hideHoverTooltip();
      pageCanvases = [];
      try { syncRpc('/api/emr/dispose', 'POST', { controlId: controlId }); } catch (e) {}
    };

    updateFromState(currentState);
    setTimeout(function () {
      notifyControlLoaded(rootElement);
    }, 0);
    return rootElement;
  }

  if (scriptEl && scriptEl.hasAttribute('data-export-only')) {
    rawWin.createChartQuillDocumentPdf = createDocumentPdf;
    return;
  }
  globalWin.CreateWriterControlForWASM = CreateWriterControlForWASM;
  rawWin.CreateWriterControlForWASM = CreateWriterControlForWASM;

  function autoBootstrapExistingControls() {
    var selectors = [
      '[dctype="WriterControlForWASM"]',
      '#myWriterControl',
      '#myPreviewEmr',
      '#progressNote',
      '[id^="myWriterControl"]'
    ];
    var candidates = document.querySelectorAll(selectors.join(','));
    for (var i = 0; i < candidates.length; i++) {
      var el = candidates[i];
      if (el && !el.__chartQuillInitialized) {
        if (typeof el.EventBeforeCreateControl === 'function') {
          try {
            el.EventBeforeCreateControl(el);
          } catch (err) {
            console.warn('[ChartQuill] EventBeforeCreateControl error:', err);
          }
        }
        if (!el.__chartQuillInitialized) {
          CreateWriterControlForWASM(el);
        }
      }
    }
  }

  autoBootstrapExistingControls();
  setTimeout(autoBootstrapExistingControls, 100);
  setTimeout(autoBootstrapExistingControls, 500);

  if (typeof MutationObserver !== 'undefined' && document.body) {
    var observer = new MutationObserver(function () {
      autoBootstrapExistingControls();
    });
    observer.observe(document.body, { childList: true, subtree: true });
  }
})();
