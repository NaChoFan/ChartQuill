const formats = {
  xml: 'application/xml', json: 'application/json', txt: 'text/plain', html: 'text/html', rtf: 'application/rtf'
};

const medicalExamples = {
  MenstrualHistory: { leftValue: '13', topValue: '5-6', bottomValue: '28-30', rightValue: '2026-11-12' },
  DentalArch: { leftValue: '76', topValue: '68', bottomValue: '5', rightValue: '67' },
  PupilChart: { leftValue: '3.0', topValue: '灵敏', bottomValue: '灵敏', rightValue: '3.0' },
  FetalHeart: { leftValue: '142' },
  VitalSignsMiniChart: { seriesData: '36.8,37.6,38.8,37.5,36.7' }
};

async function editorPost(path, body) {
  const response = await fetch('/api/emr/' + path, {
    method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body)
  });
  if (!response.ok) throw new Error('编辑器操作失败，请重试。');
  return response.json();
}

function download(blob, filename) {
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = filename;
  link.click();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}

async function exportLongImage() {
  const canvases = [...document.querySelectorAll('#pageContainer canvas')];
  if (!canvases.length) throw new Error('没有可以导出的页面。');
  const output = document.createElement('canvas');
  output.width = Math.max(...canvases.map(page => page.width));
  output.height = canvases.reduce((sum, page) => sum + page.height, 0);
  if (output.height > 16000 || output.width * output.height > 32000000)
    throw new Error('文档太长，长图无法生成。可以下载 PDF。');
  const context = output.getContext('2d');
  let y = 0;
  for (const page of canvases) {
    context.drawImage(page, 0, y);
    y += page.height;
  }
  return new Promise((resolve, reject) => output.toBlob(blob => {
    if (blob) resolve(blob);
    else reject(new Error('图片编码失败，请重试。'));
  }, 'image/png'));
}

export function bindEditorTools({ getState, updateState, setZoom, newDocument, run }) {
  const tabList = document.querySelector('.ribbon-tabs');
  const tabs = [...tabList.querySelectorAll('[role="tab"]')];
  const paperForm = document.getElementById('paperSettings');
  const tableSelect = document.getElementById('editorTable');
  const hint = document.getElementById('hitTestHint');
  const findResult = document.getElementById('findResult');

  const tools = {
    new: newDocument,
    async export({ format }) {
      const pages = getState()?.layout.pages ?? [];
      if (format === 'pdf' && !pages.length) throw new Error('没有可以导出的页面。');
      let blob;
      if (format === 'pdf') blob = await window.createChartQuillDocumentPdf(pages);
      else if (format === 'png') blob = await exportLongImage();
      else {
        const { content } = await editorPost('save', {
          fileFormat: format === 'json' ? 'dcwriter-json' : format,
          commitUserTrace: format === 'txt' || format === 'rtf'
        });
        blob = new Blob([content], { type: formats[format] + ';charset=utf-8' });
      }
      download(blob, 'synthetic-demo.' + format);
    },
    async selection({ format }) {
      if (!getState()?.writerSelection?.length)
        throw new Error('请先在病历里选择要导出的内容。');
      const { content } = await editorPost('selection', { format: format === 'txt' ? 'text' : format });
      download(new Blob([content], { type: formats[format] + ';charset=utf-8' }), 'synthetic-selection.' + format);
    },
    async copy() {
      const { content } = await editorPost('selection', { format: 'text' });
      if (!content) throw new Error('请先选择要复制的文字。');
      await navigator.clipboard.writeText(content);
      hint.textContent = '已复制所选内容';
    },
    async cut() {
      await tools.copy();
      await execCmd('DeleteSelection');
    },
    async paste() {
      const text = await navigator.clipboard.readText();
      if (text) updateState(await editorPost('type-text', { text }));
    },
    async replace() { await replace(false); },
    async 'replace-all'() { await replace(true); },
    async expression({ expression }) {
      const fields = medicalExamples[expression];
      updateState(await editorPost('medical-expr', { id: 'EXPR_' + crypto.randomUUID(), expressionType: expression, ...fields }));
    },
    validate() {
      const output = document.getElementById('editorValidation');
      const errors = getState()?.validationErrors;
      output.textContent = !errors ? '病历仍在加载' : errors.length
        ? errors.map(item => item.message).join('\n') : '字段校验通过';
    },
    async table({ operation }) {
      const tableId = tableSelect.value;
      if (!tableId) throw new Error('请先选择一张表格。');
      if (operation.startsWith('delete') && !window.confirm('删除选中表格的末行或末列？可用撤销恢复。')) return;
      updateState(await editorPost('table-op', { op: operation, tableId }));
    }
  };

  async function replace(replaceAll) {
    const query = document.getElementById('findQuery').value;
    if (!query.trim()) { findResult.textContent = '请填写要查找的文字'; return; }
    const replacement = document.getElementById('replaceQuery').value;
    const result = await editorPost('replace', { query, replacement, replaceAll });
    updateState(result.state);
    findResult.textContent = `已替换 ${result.replacedCount} 处`;
  }

  function selectTab(tab) {
    if (tab.getAttribute('aria-selected') === 'true') return;
    const panel = document.getElementById(tab.getAttribute('aria-controls'));
    for (const item of tabs) {
      const selected = item === tab;
      item.setAttribute('aria-selected', String(selected));
      item.tabIndex = selected ? 0 : -1;
      document.getElementById(item.getAttribute('aria-controls')).hidden = !selected;
    }
    document.getElementById('findBar').hidden = true;
    document.getElementById('btnFind').setAttribute('aria-expanded', 'false');
    if (panel.contains(paperForm)) {
      const settings = getState()?.pageSettings;
      if (settings) {
        for (const field of ['paperKind', 'leftMargin', 'rightMargin', 'topMargin', 'bottomMargin'])
          paperForm.elements.namedItem(field).value = settings[field];
        paperForm.elements.namedItem('landscape').checked = settings.landscape;
      }
    }
    if (panel.contains(tableSelect)) {
      const savedTable = tableSelect.value;
      tableSelect.replaceChildren(...(getState()?.tables ?? []).map(
        (table, index) => new Option(table.name || '表格 ' + (index + 1), table.id)));
      if ([...tableSelect.options].some(option => option.value === savedTable)) tableSelect.value = savedTable;
    }
  }

  tabList.addEventListener('click', event => {
    const tab = event.target.closest('[role="tab"]');
    if (tab) selectTab(tab);
  });
  tabList.addEventListener('keydown', event => {
    const index = tabs.indexOf(event.target);
    if (index < 0) return;
    let next;
    switch (event.key) {
      case 'ArrowLeft': next = (index + tabs.length - 1) % tabs.length; break;
      case 'ArrowRight': next = (index + 1) % tabs.length; break;
      case 'Home': next = 0; break;
      case 'End': next = tabs.length - 1; break;
      default: return;
    }
    event.preventDefault();
    selectTab(tabs[next]);
    tabs[next].focus();
  });

  document.addEventListener('click', event => {
    const button = event.target.closest('[data-editor-tool]');
    if (!button) return;
    const tool = button.dataset.editorTool;
    run(async () => {
      try { await tools[tool](button.dataset); }
      catch (error) { hint.textContent = error.message; }
    });
  });

  paperForm.addEventListener('submit', event => {
    event.preventDefault();
    const fields = paperForm.elements;
    run(async () => {
      const pageSettings = { paperKind: fields.namedItem('paperKind').value, landscape: fields.namedItem('landscape').checked };
      for (const key of ['topMargin', 'bottomMargin', 'leftMargin', 'rightMargin'])
        pageSettings[key] = fields.namedItem(key).valueAsNumber;
      updateState(await editorPost('page-settings', pageSettings));
    });
  });
  document.getElementById('editorZoom').addEventListener('change', event => setZoom(Number(event.target.value)));
}
