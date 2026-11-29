import assert from 'node:assert/strict';
import { spawn } from 'node:child_process';
import { mkdtemp, readFile, rmdir, unlink } from 'node:fs/promises';
import { createRequire } from 'node:module';
import { homedir, tmpdir } from 'node:os';
import { join, resolve } from 'node:path';
import { setTimeout as delay } from 'node:timers/promises';
import { fileURLToPath } from 'node:url';

const preview = fileURLToPath(new URL('../../src/ChartQuill.WebPreview/', import.meta.url));
const playwright = process.env.PLAYWRIGHT_CORE ?? join(process.env.CODEX_HOME ?? join(homedir(), '.codex'),
  'plugins', 'cache', 'rea', 'rea', '6.10.1', 'node_modules', 'playwright-core');
const { chromium } = createRequire(import.meta.url)(resolve(playwright));
const contentRoot = await mkdtemp(join(tmpdir(), 'chartquill-print-test-'));
const server = spawn('dotnet', [process.env.CHARTQUILL_PREVIEW_DLL ?? join(preview, 'bin', 'Debug', 'net10.0', 'ChartQuill.WebPreview.dll'),
  '--urls', 'http://127.0.0.1:0', '--contentRoot', contentRoot, '--webroot', join(preview, 'wwwroot')], { windowsHide: true });
const stopped = new Promise(resolveStopped => server.once('close', resolveStopped));
let logs = '';
server.stdout.on('data', chunk => { logs += chunk; });
server.stderr.on('data', chunk => { logs += chunk; });
server.on('error', error => { logs += String(error); });

let browser;
try {
  let address;
  for (let attempt = 0; attempt < 100 && server.exitCode === null; attempt++) {
    address = logs.match(/Now listening on: (http:\/\/127\.0\.0\.1:\d+)/)?.[1];
    if (address) break;
    await delay(100);
  }
  assert(address, `Preview did not start. Build the solution first.\n${logs}`);

  browser = await chromium.launch({ executablePath: process.env.CHROME_PATH ??
    'C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe', headless: true });
  const page = await browser.newPage({ acceptDownloads: true });
  await page.goto(address, { waitUntil: 'domcontentloaded' });
  await page.addScriptTag({ url: `${address}/dcwriter5published.js` });

  const result = await page.evaluate(async () => {
    const root = document.createElement('div');
    root.id = 'print-range-test';
    document.body.appendChild(root);
    window.CreateWriterControlForWASM(root);
    const swatch = document.createElement('canvas');
    swatch.width = 32;
    swatch.height = 32;
    const context = swatch.getContext('2d');
    context.fillStyle = '#165fcc';
    context.fillRect(0, 0, 32, 32);
    const imageData = swatch.toDataURL('image/png').split(',')[1];
    const loaded = root.LoadDocumentFromString(`<XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
      <XElements><Element xsi:type="XTextBody"><XElements>
        <Element xsi:type="XString"><Text>FIRST PAGE 中文第一页</Text></Element>
        <Element xsi:type="XTextPageBreakElement" />
        <Element xsi:type="XString"><Text>SECOND PAGE 中文第二页</Text></Element>
        <Element xsi:type="XParagraphFlag" />
        <Element xsi:type="XTextImageElement"><Width>80</Width><Height>48</Height><ImageDataBase64>${imageData}</ImageDataBase64></Element>
      </XElements></Element></XElements></XTextDocument>`, 'xml');
    const readyImage = new Image();
    readyImage.src = 'data:image/png;base64,' + imageData;
    await readyImage.decode();
    function collectPrintImages(options) {
      return new Promise(resolveImages => {
        let images = [];
        root.PrintDocument({ ...options, CompletedCallback: () => resolveImages(images) });
        const frame = document.querySelector('body > iframe:last-of-type');
        if (frame) {
          frame.contentWindow.print = () => {};
          images = Array.from(frame.contentDocument.images, image => image.src);
        }
      });
    }
    const full = await collectPrintImages({});
    const secondPage = root.querySelector('canvas[data-page-index="1"]');
    const bounds = secondPage.getBoundingClientRect();
    secondPage.dispatchEvent(new MouseEvent('click', { bubbles: true, clientX: bounds.left + 20, clientY: bounds.top + 20 }));
    const current = await collectPrintImages({ PrintRange: 'CurrentPage' });
    return { loaded, pageCount: root.PageCount, focusedPage: root.FocusedPageIndexBase0, all: full.length, current: current.length,
      secondPageMatches: current[0] === full[1] && full[0] !== full[1] };
  });
  assert.equal(result.loaded, true, JSON.stringify(result));
  assert.equal(result.pageCount, 2, JSON.stringify(result));
  assert.equal(result.all, 2, 'Print without a range must still render both pages');
  assert.equal(result.focusedPage, 1, 'Clicking the second page must focus it');
  assert.equal(result.current, 1, 'Current-page print must render exactly one page');
  assert.equal(result.secondPageMatches, true, 'The printed image must be the focused second page');
  console.log('Print range verified: whole document = 2 pages, current page = the focused second page.');

  const [pdf] = await Promise.all([
    page.waitForEvent('download', { timeout: 10000 }),
    page.evaluate(() => document.getElementById('print-range-test').DownLoadFile('local.pdf')),
  ]);
  const pdfPath = await pdf.path();
  const pdfBytes = await readFile(pdfPath);
  assert.equal(pdfBytes.subarray(0, 5).toString('ascii'), '%PDF-', 'PDF export must download PDF bytes');
  assert.ok(pdf.suggestedFilename().endsWith('.pdf'));
  assert.match(pdfBytes.toString('latin1'), /\/Type \/Pages \/Count 2\b/);
  if (process.env.CHARTQUILL_TEST_PDF) await pdf.saveAs(process.env.CHARTQUILL_TEST_PDF);
  const [toolbarPdf] = await Promise.all([
    page.waitForEvent('download', { timeout: 10000 }),
    page.locator('#print-range-test [data-emr-action="export-pdf"]').click(),
  ]);
  assert.equal((await readFile(await toolbarPdf.path())).subarray(0, 5).toString('ascii'), '%PDF-');
  const [xml] = await Promise.all([
    page.waitForEvent('download', { timeout: 10000 }),
    page.evaluate(() => document.getElementById('print-range-test').DownLoadFile('xml')),
  ]);
  const xmlBytes = await readFile(await xml.path(), 'utf8');
  assert.match(xmlBytes, /<XTextDocument\b/);
  assert.match(xmlBytes, /XTextPageBreakElement/);
  console.log('Download verified: local.pdf is a two-page PDF and XML remains a paginated XTextDocument.');

  const labelLayout = await page.evaluate(() => {
    const root = document.getElementById('print-range-test');
    root.LoadDocumentFromString(`<XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
      <ContentStyles><Default><FontName>Times New Roman</FontName><FontSize>12</FontSize><Color>#FF0000</Color></Default></ContentStyles>
      <XElements><Element xsi:type="XTextBody"><XElements>
        <Element xsi:type="XTextLabelElement"><ID>narrow-label</ID><Width>95</Width><Height>80</Height>
          <AutoSize>false</AutoSize><Multiline>false</Multiline><Alignment>TopLeft</Alignment><Text>WWWWWW</Text></Element>
      </XElements></Element></XElements></XTextDocument>`, 'xml');
    const canvas = root.querySelector('canvas[data-page-index="0"]');
    const layout = canvas.__sunPageData;
    const label = layout.commands.find(command => command.elementId === 'narrow-label');
    const scale = canvas.width / layout.width;
    const startX = Math.floor(label.clipLeft * scale);
    const startY = Math.floor(label.y * scale);
    const pixelsWidth = Math.ceil((label.clipRight - label.clipLeft + 40) * scale);
    const pixelsHeight = Math.ceil((label.clipBottom - label.y + 15) * scale);
    const pixels = canvas.getContext('2d').getImageData(startX, startY, pixelsWidth, pixelsHeight).data;
    let inside = 0;
    let outside = 0;
    for (let y = 0; y < pixelsHeight; y++) {
      for (let x = 0; x < pixelsWidth; x++) {
        const pixel = (y * pixelsWidth + x) * 4;
        if (pixels[pixel] < 180 || pixels[pixel + 1] > 150 || pixels[pixel + 2] > 150) continue;
        if (startX + x >= Math.ceil(label.clipRight * scale) || startY + y >= Math.ceil(label.clipBottom * scale)) outside++;
        else inside++;
      }
    }
    return { inside, outside };
  });
  assert.ok(labelLayout.inside > 0, 'The single-line label should paint visible text inside its frame');
  assert.equal(labelLayout.outside, 0, 'The long single-line label should not leak pixels outside its frame');
  console.log('Label clipping verified: long text paints within its fixed-width canvas frame.');

  const fieldIsVisible = await page.evaluate(() => {
    const root = document.getElementById('print-range-test');
    const loaded = root.LoadDocumentFromString(`<XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
      <XElements><Element xsi:type="XTextBody"><XElements>
        <Element xsi:type="XInputField"><ID>demo-dictionary</ID><BackgroundText>请选择</BackgroundText>
          <FieldSettings><EditStyle>DropdownList</EditStyle><ListSource><Items>
            <Item><Text>甲</Text><Value>01</Value><TextInList>演示选项甲</TextInList></Item>
          </Items></ListSource></FieldSettings>
          <XElements><Element xsi:type="XString"><Text /></Element></XElements>
        </Element>
      </XElements></Element></XElements></XTextDocument>`, 'xml');
    const canvas = root.querySelector('canvas[data-page-index="0"]');
    const data = canvas?.__sunPageData;
    const field = data?.hitBoxes.find(box => box.elementId === 'demo-dictionary' && box.width > 0 && box.height > 0);
    const fieldCommands = data?.commands.filter(command => command.elementId === 'demo-dictionary') ?? [];
    if (!loaded || !field || !fieldCommands.some(command => command.kind === 4 && command.text === '请选择') ||
        fieldCommands.some(command => command.kind === 5)) return false;
    const bounds = canvas.getBoundingClientRect();
    canvas.dispatchEvent(new MouseEvent('click', { bubbles: true,
      clientX: bounds.left + (field.x + field.width / 2) * bounds.width / data.width,
      clientY: bounds.top + (field.y + field.height / 2) * bounds.height / data.height }));
    return true;
  });
  assert.equal(fieldIsVisible, true);
  await page.getByText('演示选项甲', { exact: true }).click({ timeout: 5000 });
  const savedField = await page.evaluate(() => document.getElementById('print-range-test').SaveDocumentToString('xml'));
  assert.match(savedField, /<InnerValue>01<\/InnerValue>/);
  assert.match(savedField, /<Text>甲<\/Text>/);
  assert.match(savedField, /<TextInList>演示选项甲<\/TextInList>/);
  assert.doesNotMatch(savedField, /<(Start|End)BorderText\b/);
  console.log('Field settings verified: the blank field displayed its placeholder without bracket text and saved the chosen code and text.');

  const caretPosition = await page.evaluate(() => {
    const root = document.getElementById('print-range-test');
    const loaded = root.LoadDocumentFromString(`<XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
      <XElements><Element xsi:type="XTextBody"><XElements>
        <Element xsi:type="XString" ID="soft-break-body"><Text>BeforeKey</Text></Element>
      </XElements></Element></XElements></XTextDocument>`, 'xml');
    const canvas = root.querySelector('canvas[data-page-index="0"]');
    const data = canvas?.__sunPageData;
    const hit = data?.hitBoxes.find(box => box.elementId === 'soft-break-body');
    if (!loaded || !hit) return null;
    return {
      x: (hit.x + hit.width / 2) * canvas.clientWidth / data.width,
      y: (hit.y + hit.height / 2) * canvas.clientHeight / data.height,
    };
  });
  assert.ok(caretPosition);
  await page.locator('#print-range-test canvas[data-page-index="0"]').click({ position: caretPosition });
  await page.keyboard.press('End');
  await page.keyboard.press('Shift+Enter');
  const terminalBreak = await page.evaluate(() => {
    const root = document.getElementById('print-range-test');
    const body = root.GetElementsById(null).map(handle => root.GetElementProperties(handle))
      .find(node => node?.Text === 'BeforeKey\n' && node.Elements);
    const breakMarker = root.GetElementProperties(body.Elements.at(-2));
    const paragraph = root.GetElementProperties(body.Elements.at(-1));
    const source = root.SaveDocumentToString('xml');
    const xml = new DOMParser().parseFromString(source, 'text/xml');
    const bodyXml = [...xml.querySelectorAll('Element')].find(node =>
      node.getAttributeNS('http://www.w3.org/2001/XMLSchema-instance', 'type') === 'XTextBody');
    const last = bodyXml.querySelector('XElements').lastElementChild;
    const caret = root.querySelector('canvas[data-page-index="0"]').__sunPageData.commands.find(command => command.kind === 9);
    return { source, height: body.Height, sameLeft: paragraph.LeftInOwnerPage === body.LeftInOwnerPage,
      nextLine: paragraph.TopInOwnerPage - breakMarker.TopInOwnerPage,
      caretOnNewLine: !!caret && Math.abs(caret.x * 300 / 96 - paragraph.LeftInOwnerPage) < 0.001 &&
        caret.y * 300 / 96 >= paragraph.TopInOwnerPage,
      savedType: last.getAttributeNS('http://www.w3.org/2001/XMLSchema-instance', 'type') };
  });
  assert.equal(terminalBreak.sameLeft, true);
  assert.equal(terminalBreak.savedType, 'XLineBreak');
  assert.equal(terminalBreak.caretOnNewLine, true);
  assert.ok(terminalBreak.nextLine > 0 && Math.abs(terminalBreak.height - 2 * terminalBreak.nextLine) < 0.001);
  await page.keyboard.insertText('AfterKey');
  const savedBreak = await page.evaluate(() => document.getElementById('print-range-test').SaveDocumentToString('xml'));
  assert.match(savedBreak, /xsi:type="XLineBreak"/);
  assert.match(savedBreak, /<BodyText>BeforeKey\r?\nAfterKey<\/BodyText>/);
  const reopenedBreakPosition = await page.evaluate(source => {
    const root = document.getElementById('print-range-test');
    if (!root.LoadDocumentFromString(source, 'xml')) return null;
    const body = root.GetElementsById(null).map(handle => root.GetElementProperties(handle))
      .find(node => node?.Text === 'BeforeKey\n' && node.Elements);
    const mark = root.GetElementProperties(body.Elements.at(-1));
    const canvas = root.querySelector('canvas[data-page-index="0"]');
    return { x: (mark.LeftInOwnerPage * 96 / 300 + 2) * canvas.clientWidth / canvas.__sunPageData.width,
      y: (mark.TopInOwnerPage + mark.Height / 2) * 96 / 300 * canvas.clientHeight / canvas.__sunPageData.height };
  }, terminalBreak.source);
  assert.ok(reopenedBreakPosition);
  await page.locator('#print-range-test canvas[data-page-index="0"]').click({ position: reopenedBreakPosition });
  await page.keyboard.insertText('AfterReopen');
  const reopenedBreak = await page.evaluate(() => document.getElementById('print-range-test').SaveDocumentToString('xml'));
  assert.match(reopenedBreak, /<BodyText>BeforeKey\r?\nAfterReopen<\/BodyText>/);
  console.log('Soft line break verified: Shift+Enter and clicking the reopened terminal line both accept text on that line.');

  const continuation = await page.evaluate(() => {
    const root = document.getElementById('print-range-test');
    const prefix = '<Element xsi:type="XString"><Text>Synthetic preface</Text></Element><Element xsi:type="XParagraphFlag" />'.repeat(34);
    const cells = ['left', 'right'].map(column => `<Element xsi:type="XTextTableCell"><XElements>
      ${Array.from({ length: 18 }, (_, index) => `<Element xsi:type="XInputField"><ID>${column}-${index + 1}</ID><Text>Line ${index + 1}</Text></Element><Element xsi:type="XParagraphFlag" />`).join('')}
      </XElements></Element>`).join('');
    const loaded = root.LoadDocumentFromString(`<XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
      <ContentStyles><Default><FontName>Times New Roman</FontName><FontSize>12</FontSize></Default></ContentStyles>
      <XElements><Element xsi:type="XTextBody"><XElements>${prefix}
        <Element xsi:type="XTextTable"><Columns>${'<Element xsi:type="XTextTableColumn"><Width>850</Width></Element>'.repeat(2)}</Columns>
          <XElements>
            <Element xsi:type="XTextTableRow"><HeaderStyle>true</HeaderStyle><XElements>
              <Element xsi:type="XTextTableCell"><XElements>
                <Element xsi:type="XString" ID="continued-table-header"><Text>Table header</Text></Element>
                <Element xsi:type="XParagraphFlag" />
              </XElements></Element><Element xsi:type="XTextTableCell" />
            </XElements></Element>
            <Element xsi:type="XTextTableRow"><CanSplitByPageLine>true</CanSplitByPageLine><XElements>${cells}</XElements></Element>
          </XElements>
        </Element>
      </XElements></Element></XElements></XTextDocument>`, 'xml');
    const first = root.querySelector('canvas[data-page-index="0"]')?.__sunPageData;
    const second = root.querySelector('canvas[data-page-index="1"]');
    const data = second?.__sunPageData;
    const hit = data?.hitBoxes.find(box => box.elementId === 'right-18' && box.textSlice === 'Line 18');
    if (!loaded || root.PageCount !== 2 || !first?.hitBoxes.some(box => box.elementId === 'left-1') || !hit) return null;
    const repeatedHeader = data.commands.find(command => command.elementId === 'continued-table-header' && command.text === 'Table header');
    if (!repeatedHeader || repeatedHeader.y >= hit.y || data.hitBoxes.some(box => box.elementId === 'continued-table-header')) return null;
    return { x: (hit.x + hit.width / 2) * second.clientWidth / data.width,
      y: (hit.y + hit.height / 2) * second.clientHeight / data.height };
  });
  assert.ok(continuation, 'A split table must paint the repeated header and retain editable data on both pages');
  await page.locator('#print-range-test canvas[data-page-index="1"]').click({ position: continuation });
  await page.keyboard.press('End');
  await page.keyboard.insertText('!');
  const continuedEdit = await page.evaluate(() => {
    const root = document.getElementById('print-range-test');
    const selectedPage = root.FocusedPageIndexBase0;
    const saved = root.SaveDocumentToString('xml');
    const reopened = root.LoadDocumentFromString(saved, 'xml');
    const field = root.GetElementProperties('right-18');
    return { selectedPage, reopened, text: field?.Text, pageCount: root.PageCount };
  });
  assert.deepEqual(continuedEdit, { selectedPage: 1, reopened: true, text: 'Line 18!', pageCount: 2 });
  console.log('Table continuation verified: repeated header, editable second-page field, and two pages after reopening.');

  const jsonRoundTrip = await page.evaluate(() => {
    const root = document.getElementById('print-range-test');
    const saved = root.SaveDocumentToString('json');
    const doc = JSON.parse(saved);
    const table = doc.Elements.find(node => node.Type === 'Body').Elements.find(node => node.Type === 'Table');
    const opened = root.LoadDocumentFromString(saved, 'json');
    return { type: doc.Type, opened, rowCount: table.Rows.length, pageCount: root.PageCount,
      text: root.GetElementProperties('right-18')?.Text };
  });
  assert.deepEqual(jsonRoundTrip, { type: 'DCDocument2022', opened: true, rowCount: 2, pageCount: 2, text: 'Line 18!' });

  const continuedSelection = await page.evaluate(() => {
    const root = document.getElementById('print-range-test');
    const first = root.querySelector('canvas[data-page-index="0"]');
    const second = root.querySelector('canvas[data-page-index="1"]');
    function send(canvas, elementId, type) {
      const data = canvas.__sunPageData;
      const hit = data.hitBoxes.find(box => box.elementId === elementId && box.textSlice);
      const bounds = canvas.getBoundingClientRect();
      canvas.dispatchEvent(new MouseEvent(type, { bubbles: true, button: 0,
        clientX: bounds.left + (hit.x + 3) * bounds.width / data.width,
        clientY: bounds.top + (hit.y + 5) * bounds.height / data.height }));
    }
    send(second, 'right-18', 'mousedown');
    send(first, 'left-1', 'mousemove');
    send(first, 'left-1', 'mouseup');
    return { text: root.SelectedText, length: root.SelectionLength, position: root.SelectionStartPosition };
  });
  assert.match(continuedSelection.text, /^Line 1\nLine 2/);
  assert.match(continuedSelection.text, /Line 18!$/);
  assert.ok(continuedSelection.length < 0, 'Reverse selection must expose a negative writer length');
  assert.ok(Number.isFinite(continuedSelection.position.X) && Number.isFinite(continuedSelection.position.Y));
  const selectionJson = await page.evaluate(() => {
    const root = document.getElementById('print-range-test');
    const doc = JSON.parse(root.DocumentSelection('JSON'));
    const table = doc.Elements.find(node => node.Type === 'Body').Elements.find(node => node.Type === 'Table');
    return {type: doc.Type, rows: table.Rows.length, columns: table.Columns.length};
  });
  assert.deepEqual(selectionJson, { type: 'DCDocument2022', rows: 1, columns: 2 });
  console.log('Native JSON verified: full document and table selection preserve their rows and fields.');
  await page.context().grantPermissions(['clipboard-read', 'clipboard-write'], { origin: address });
  await page.keyboard.press('Control+x');
  await page.waitForFunction(async value => await navigator.clipboard.readText() === value, continuedSelection.text);
  const cutXml = await page.evaluate(() => document.getElementById('print-range-test').SaveDocumentToString('xml'));
  assert.equal((cutXml.match(/xsi:type="XTextTableRow"/g) ?? []).length, 2);
  assert.doesNotMatch(cutXml, /<ID>right-18<\/ID>/);
  console.log('Table selection verified: reverse cross-page drag exposes a signed length and still cuts the selected cells.');

  const fixedRow = await page.evaluate(() => {
    const root = document.getElementById('print-range-test');
    root.LoadDocumentFromString(`<XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
      <ContentStyles><Default><FontName>Times New Roman</FontName><FontSize>12</FontSize></Default>
        <Styles><Style Index="0"><FontName>Times New Roman</FontName><FontSize>12</FontSize><Color>#ff00ff</Color></Style></Styles></ContentStyles>
      <XElements><Element xsi:type="XTextBody"><XElements><Element xsi:type="XTextTable">
        <Columns><Element xsi:type="XTextTableColumn"><Width>850</Width></Element></Columns><XElements>
          <Element xsi:type="XTextTableRow"><SpecifyHeight>-30</SpecifyHeight><XElements>
            <Element xsi:type="XTextTableCell"><XElements>
              <Element xsi:type="XString" ID="partial-row-text" StyleIndex="0"><Text>MMMMMMMM</Text></Element>
              <Element xsi:type="XParagraphFlag" />
              <Element xsi:type="XString" StyleIndex="0"><Text>MMMMMMMM</Text></Element>
            </XElements></Element>
          </XElements></Element>
          <Element xsi:type="XTextTableRow"><XElements><Element xsi:type="XTextTableCell"><XElements>
            <Element xsi:type="XString"><Text>Next row</Text></Element>
          </XElements></Element></XElements></Element>
        </XElements></Element></XElements></Element></XElements>
    </XTextDocument>`, 'xml');
    const canvas = root.querySelector('canvas[data-page-index="0"]');
    const layout = canvas.__sunPageData;
    const command = layout.commands.find(cmd => cmd.elementId === 'partial-row-text' && cmd.text);
    const bottom = Math.ceil(command.clipBottom * canvas.height / layout.height);
    const pixels = canvas.getContext('2d').getImageData(0, bottom - 12, canvas.width, 40);
    let above = 0;
    let below = 0;
    for (let i = 0; i < pixels.data.length; i += 4) {
      if (pixels.data[i] < 160 || pixels.data[i + 1] > 120 || pixels.data[i + 2] < 160) continue;
      if (Math.floor(i / (4 * pixels.width)) < 12) above++;
      else below++;
    }
    return { above, below, pageCount: root.PageCount };
  });
  assert.ok(fixedRow.above > 0);
  assert.equal(fixedRow.below, 0);
  assert.equal(fixedRow.pageCount, 1);
  console.log('Fixed table row verified: visible text clips at the border without leaking into the next row.');

  for (const [key, type, expectedText] of [
    ['Shift+Enter', 'XLineBreak', 'Befo\nAfterKeyreKey'],
    ['Enter', 'XParagraphFlag', 'Befo\nAfterKeyreKey'],
    ['Control+V', 'XParagraphFlag', 'BefoPasteOne\nPasteTworeKey'],
  ]) {
    const fieldPosition = await page.evaluate(() => {
      const root = document.getElementById('print-range-test');
      const loaded = root.LoadDocumentFromString(`<XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
        <XElements><Element xsi:type="XTextBody"><XElements>
          <Element xsi:type="XInputField"><ID>native-multiline</ID><Text>BeforeKey</Text></Element>
          <Element xsi:type="XParagraphFlag" />
          <Element xsi:type="XInputField"><ID>tail-field</ID><Text>TailField</Text></Element>
        </XElements></Element></XElements></XTextDocument>`, 'xml');
      const canvas = root.querySelector('canvas[data-page-index="0"]');
      const data = canvas?.__sunPageData;
      const hit = data?.hitBoxes.findLast(box => box.elementId === 'native-multiline' && box.textSlice === 'BeforeKey');
      if (!loaded || !hit) return null;
      return { x: (hit.x + hit.width * 0.45) * canvas.clientWidth / data.width,
        y: (hit.y + hit.height / 2) * canvas.clientHeight / data.height };
    });
    assert.ok(fieldPosition);
    await page.locator('#print-range-test canvas[data-page-index="0"]').click({ position: fieldPosition });
    if (key === 'Control+V') await page.evaluate(() => navigator.clipboard.writeText('PasteOne\r\nPasteTwo'));
    await page.keyboard.press(key);
    if (key !== 'Control+V') await page.keyboard.insertText('AfterKey');
    const editResult = await page.evaluate(() => {
      const root = document.getElementById('print-range-test');
      const xml = root.SaveDocumentToString('xml');
      const doc = new DOMParser().parseFromString(xml, 'text/xml');
      const typeOf = element => element.getAttributeNS('http://www.w3.org/2001/XMLSchema-instance', 'type');
      const field = Array.from(doc.querySelectorAll('ID')).find(element => element.textContent === 'native-multiline').parentElement;
      const fieldTypes = Array.from(field.querySelector(':scope > XElements').children, typeOf);
      const bodyTypes = Array.from(field.parentElement.children, typeOf);
      const reopened = root.LoadDocumentFromString(xml, 'xml');
      return { fieldTypes, bodyTypes, reopened, text: root.GetElementProperties('native-multiline')?.Text,
        tail: root.GetElementProperties('tail-field')?.Text };
    });
    assert.deepEqual(editResult, { fieldTypes: ['XString', type, 'XString'], bodyTypes: ['XInputField', 'XParagraphFlag', 'XInputField'],
      reopened: true, text: expectedText, tail: 'TailField' });
  }
  console.log('Field breaks verified: Shift+Enter, Enter and multiline paste retain their nodes after XML export and reopening.');

  async function loadSelectionExample() {
    return page.evaluate(() => {
      const root = document.getElementById('print-range-test');
      const loaded = root.LoadDocumentFromString(`<XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
        <ContentStyles><Default><FontName>Courier New</FontName><FontSize>12</FontSize></Default>
          <Styles><Style Index="0"><FontName>Courier New</FontName><FontSize>12</FontSize><Bold>true</Bold><Underline>true</Underline></Style></Styles>
        </ContentStyles><XElements><Element xsi:type="XTextBody"><XElements>
          <Element xsi:type="XString" ID="first"><Text>Alpha b</Text></Element>
          <Element xsi:type="XString" ID="second" StyleIndex="0"><Text>eta gamma</Text></Element><Element xsi:type="XParagraphFlag" />
          <Element xsi:type="XInputField"><ID>specimen</ID><Text>Field beta</Text></Element><Element xsi:type="XParagraphFlag" />
          <Element xsi:type="XString" ID="tail-run"><Text>Tail beta</Text></Element><Element xsi:type="XParagraphFlag" />
        </XElements></Element></XElements></XTextDocument>`, 'xml');
      const canvas = root.querySelector('canvas[data-page-index="0"]');
      const data = canvas.__sunPageData;
      function point(id, fraction) {
        const hit = data.hitBoxes.findLast(box => box.elementId === id);
        return { x: (hit.x + hit.width * fraction) * canvas.clientWidth / data.width,
          y: (hit.y + hit.height / 2) * canvas.clientHeight / data.height };
      }
      return { loaded, start: point('first', 0.28), end: point('second', 0.99),
        styleEnd: point('second', 0.5), field: point('specimen', 0.4) };
    });
  }

  const selectionCanvas = page.locator('#print-range-test canvas[data-page-index="0"]');
  const selectionPoints = await loadSelectionExample();
  assert.equal(selectionPoints.loaded, true);
  await selectionCanvas.scrollIntoViewIfNeeded();
  const canvasBounds = await selectionCanvas.boundingBox();
  await page.mouse.move(canvasBounds.x + selectionPoints.end.x, canvasBounds.y + selectionPoints.end.y);
  await page.mouse.down();
  await page.mouse.move(canvasBounds.x + selectionPoints.start.x, canvasBounds.y + selectionPoints.start.y, { steps: 10 });
  await page.mouse.up();
  assert.equal(await page.evaluate(() => document.getElementById('print-range-test').SelectedText), 'pha beta gamma');
  await page.keyboard.press('Delete');
  assert.equal(await page.evaluate(() => document.getElementById('print-range-test').SaveDocumentToString('text')), 'Al\nField beta\nTail beta\n');
  await page.keyboard.press('Control+z');

  await selectionCanvas.click({ position: selectionPoints.start });
  await page.keyboard.press('Control+f');
  await page.getByPlaceholder('查找内容...').fill('beta');
  await page.getByPlaceholder('替换为...').fill('TAG');
  await page.getByRole('button', { name: '查找下一个' }).click();
  assert.equal(await page.evaluate(() => document.getElementById('print-range-test').SelectedText), 'beta');
  await page.getByRole('button', { name: '替换当前' }).click();
  assert.equal(await page.evaluate(() => document.getElementById('print-range-test').SaveDocumentToString('text')), 'Alpha TAG gamma\nField beta\nTail beta\n');
  await page.getByRole('button', { name: '全部替换' }).click();
  assert.equal(await page.evaluate(() => document.getElementById('print-range-test').SaveDocumentToString('text')), 'Alpha TAG gamma\nField TAG\nTail TAG\n');
  console.log('Selection verified: cross-style drag, deletion, undo, search, and replacement produce the expected text.');

  const publicSelectionMethods = await page.evaluate(() => {
    const root = document.getElementById('print-range-test');
    const fixture = `<XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"><XElements>
      <Element xsi:type="XTextBody"><XElements><Element xsi:type="XInputField"><ID>first-api-field</ID><Text>ABCDEFGHIJ</Text></Element>
        <Element xsi:type="XParagraphFlag" />
      </XElements></Element></XElements></XTextDocument>`;
    root.LoadDocumentFromString(fixture, 'xml');
    const allReturnsUndefined = root.SelectAll() === undefined;
    const selectedText = root.DocumentSelection('TEXT');
    const selectedLength = root.SelectionLength;
    const deleteReturn = root.DeleteSelection();
    const afterDeletingAll = root.SaveDocumentToString('text');

    root.LoadDocumentFromString(fixture, 'xml');
    const unselectedDeleteReturn = root.DeleteSelection();
    const afterDeletingAtCaret = root.SaveDocumentToString('text');
    const clearText = root.DocumentSelection('TEXT');
    const clearHtml = root.DocumentSelection('HTML');
    const clearXml = new DOMParser().parseFromString(root.DocumentSelection('XML'), 'text/xml');
    const clearJson = JSON.parse(root.DocumentSelection('JSON'));
    const clearExports = { text: clearText, html: clearHtml, xmlHasField: [...clearXml.querySelectorAll('ID')]
      .some(node => node.textContent === 'first-api-field'), jsonType: clearJson.Type,
      jsonHasField: JSON.stringify(clearJson).includes('first-api-field') };

    root.LoadDocumentFromString(fixture, 'xml');
    root.SelectAll();
    root.Readonly = true;
    const readOnlyReturn = root.DeleteSelection();
    const protectedText = root.SaveDocumentToString('text');
    root.Readonly = false;
    return { allReturnsUndefined, selectedText, selectedLength, deleteReturn, afterDeletingAll,
      unselectedDeleteReturn, afterDeletingAtCaret, clearExports, readOnlyReturn, protectedText };
  });
  assert.deepEqual(publicSelectionMethods, { allReturnsUndefined: true, selectedText: 'ABCDEFGHIJ', selectedLength: -12,
    deleteReturn: false, afterDeletingAll: '\n', unselectedDeleteReturn: false, afterDeletingAtCaret: 'BCDEFGHIJ\n',
    clearExports: { text: '', html: null, xmlHasField: false, jsonType: 'DCDocument2022', jsonHasField: false },
    readOnlyReturn: false, protectedText: 'ABCDEFGHIJ\n' });
  console.log('Direct selection API verified: select all, delete a range or caret character, respect read-only, and export empty selections.');

  const stylePoints = await loadSelectionExample();
  await selectionCanvas.scrollIntoViewIfNeeded();
  const styleBounds = await selectionCanvas.boundingBox();
  await page.mouse.move(styleBounds.x + stylePoints.styleEnd.x, styleBounds.y + stylePoints.styleEnd.y);
  await page.mouse.down();
  await page.mouse.move(styleBounds.x + stylePoints.start.x, styleBounds.y + stylePoints.start.y, { steps: 10 });
  await page.mouse.up();
  await page.keyboard.press('Control+b');
  await page.keyboard.press('Control+i');
  const readBodyStyles = () => page.evaluate(() => {
    const root = document.getElementById('print-range-test');
    const xml = new DOMParser().parseFromString(root.SaveDocumentToString('xml'), 'text/xml');
    const body = [...xml.getElementsByTagName('Element')].find(el => el.getAttribute('xsi:type') === 'XTextBody');
    const styles = new Map([...xml.querySelectorAll('ContentStyles Styles Style')].map(style => [style.getAttribute('Index'), style]));
    return {
      selection: root.SelectedText,
      runs: [...body.querySelector(':scope > XElements').children].filter(el => el.getAttribute('xsi:type') === 'XString').map(run => {
        const style = styles.get(run.getAttribute('StyleIndex')) ?? xml.querySelector('ContentStyles Default');
        return [run.querySelector('Text').textContent, ...['Bold', 'Italic', 'Underline'].map(key => style?.querySelector(key)?.textContent === 'true')];
      }),
    };
  });
  assert.deepEqual(await readBodyStyles(), {
    selection: 'pha beta g',
    runs: [['Al', false, false, false], ['pha b', true, true, false],
      ['eta g', true, true, true], ['amma', true, false, true], ['Tail beta', false, false, false]],
  });
  await page.keyboard.press('Control+z');
  const revertedItalic = await readBodyStyles();
  assert(revertedItalic.runs.every(run => run[2] === false));
  assert.equal(revertedItalic.runs[1][1], true);
  console.log('Inline formatting verified: reverse selection, bold and italic shortcuts, XML style boundaries, and undo.');

  const fullSelection = await loadSelectionExample();
  await selectionCanvas.click({ position: fullSelection.field });
  await page.keyboard.press('Control+a');
  assert.equal(await page.evaluate(() => document.getElementById('print-range-test').SelectedText), 'Alpha beta gamma\nField beta\nTail beta');
  await page.keyboard.press('Delete');
  assert.doesNotMatch(await page.evaluate(() => document.getElementById('print-range-test').SaveDocumentToString('xml')), /<ID>specimen<\/ID>/);
  console.log('Select-all verified: from a field, it selects and deletes the entire editable body.');

  const floatingImageRoundTrip = await page.evaluate(() => {
    const root = document.getElementById('print-range-test');
    const graphic = document.createElement('canvas');
    graphic.width = graphic.height = 8;
    const context = graphic.getContext('2d');
    context.fillStyle = '#d3173e';
    context.fillRect(0, 0, 8, 8);
    const base64 = graphic.toDataURL().split(',')[1];
    const loaded = root.LoadDocumentFromString(`<XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
      <XElements><Element xsi:type="XTextBody"><XElements>
        <Element xsi:type="XImage"><ID>native-preview-image</ID><Width>300</Width><Height>150</Height>
          <OffsetX>300</OffsetX><OffsetY>150</OffsetY><ZOrderStyle>InFrontOfText</ZOrderStyle>
          <Image><HorizontalResolution>96</HorizontalResolution><VerticalResolution>96</VerticalResolution>
            <ImageDataBase64String>${base64}</ImageDataBase64String></Image>
        </Element>
        <Element xsi:type="XString"><Text>after image</Text></Element><Element xsi:type="XParagraphFlag"/>
      </XElements></Element></XElements></XTextDocument>`, 'xml');
    const saved = root.SaveDocumentToString('xml');
    const reopened = root.LoadDocumentFromString(saved, 'xml');
    return { loaded, reopened, embeddedImage: saved.includes('<ImageDataBase64String>') && saved.includes('InFrontOfText') };
  });
  assert.deepEqual(floatingImageRoundTrip, { loaded: true, reopened: true, embeddedImage: true });
  await page.waitForFunction(() => {
    const canvas = document.querySelector('#print-range-test canvas[data-page-index="0"]');
    const layout = canvas?.__sunPageData;
    const item = layout?.commands.find(command => command.elementId === 'native-preview-image');
    if (!item) return false;
    const x = Math.floor((item.x + item.width / 2) * canvas.width / layout.width);
    const y = Math.floor((item.y + item.height / 2) * canvas.height / layout.height);
    const [red, green, blue] = canvas.getContext('2d').getImageData(x, y, 1, 1).data;
    return red === 211 && green === 23 && blue === 62;
  });
  console.log('Native floating image verified: nested PNG, XML round trip, and rendered canvas pixels.');

  const notes = await page.evaluate(() => {
    const root = document.getElementById('print-range-test');
    root.style.height = '540px';
    const loaded = root.LoadDocumentFromString(`<XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
      <ContentStyles><Default><FontName>Times New Roman</FontName><FontSize>12</FontSize></Default></ContentStyles>
      <XElements><Element xsi:type="XTextBody"><XElements>
        <Element xsi:type="XTextSubDocument"><ID>web-first-note</ID><XElements>
          <Element xsi:type="XInputField"><ID>web-first-field</ID><Text>Editable note</Text></Element>
          <Element xsi:type="XParagraphFlag"/>
        </XElements></Element>
        <Element xsi:type="XTextSubDocument"><ID>web-second-note</ID><NewPage>true</NewPage><ContentReadonly>true</ContentReadonly>
          <XElements><Element xsi:type="XInputField"><ID>web-locked-field</ID><Text>Locked note</Text>
            <FieldSettings><EditStyle>DropdownList</EditStyle><ListSource><Items>
              <Item><Text>Synthetic option</Text><Value>01</Value></Item>
            </Items></ListSource></FieldSettings>
          </Element><Element xsi:type="XParagraphFlag"/></XElements></Element>
      </XElements></Element></XElements></XTextDocument>`, 'xml');
    const initial = root.CurrentSubDoc();
    const selected = root.SelectSubDocumentByID('web-second-note');
    const missing = root.SelectSubDocumentByID('missing-note');
    const props = root.GetElementProperties('web-second-note');
    const lastChild = root.GetElementProperties(props.Elements.at(-1));
    return { loaded, initial, selected, missing, current: root.CurrentSubDoc(), pages: root.PageCount,
      focusedPage: root.FocusedPageIndexBase0, notePage: props.OwnerPageIndex, lastPage: lastChild.OwnerPageIndex,
      noteY: props.TopInOwnerPage, lastY: lastChild.TopInOwnerPage, readonly: props.Readonly };
  });
  assert.deepEqual({ ...notes, noteY: Math.round(notes.noteY), lastY: Math.round(notes.lastY) }, {
    loaded: true, initial: 'web-first-note', selected: true, missing: false, current: 'web-second-note', pages: 2,
    focusedPage: 1, notePage: 1, lastPage: 1, noteY: 303, lastY: 306, readonly: true,
  });
  await page.waitForFunction(() => document.getElementById('print-range-test').PageContainer.scrollTop > 700);
  const lockedPoint = await page.evaluate(() => {
    const canvas = document.querySelector('#print-range-test canvas[data-page-index="1"]');
    const layout = canvas.__sunPageData;
    const field = layout.hitBoxes.findLast(hit => hit.elementId === 'web-locked-field');
    return { x: (field.x + field.width / 2) * canvas.clientWidth / layout.width,
      y: (field.y + field.height / 2) * canvas.clientHeight / layout.height };
  });
  await page.locator('#print-range-test canvas[data-page-index="1"]').click({ position: lockedPoint });
  await page.keyboard.insertText('Must stay locked');
  assert.equal(await page.getByText('Synthetic option', { exact: true }).count(), 0);
  assert.equal(await page.evaluate(() => document.getElementById('print-range-test').GetElementProperties('web-locked-field').Text), 'Locked note');
  const editedNote = await page.evaluate(() => {
    const root = document.getElementById('print-range-test');
    root.SelectSubDocumentByID('web-first-note');
    root.querySelector('.chartquill-ime-proxy').focus({ preventScroll: true });
    return root.CurrentSubDoc();
  });
  assert.equal(editedNote, 'web-first-note');
  await page.keyboard.insertText('Rewritten note');
  const editedText = await page.evaluate(() => document.getElementById('print-range-test').SaveDocumentToString('text'));
  assert.match(editedText, /Rewritten note/);
  assert.match(editedText, /Locked note/);
  assert.doesNotMatch(editedText, /Editable note|Must stay locked/);
  console.log('Subdocument verified: forced page, real scroll anchors, scoped editing, and protected fields.');

  const revisionViews = await page.evaluate(async () => {
    const root = document.getElementById('print-range-test');
    const loaded = root.LoadDocumentFromString(`<XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
      <UserHistories><History><ID>reviewer</ID><Name>Synthetic Reviewer</Name></History></UserHistories>
      <ContentStyles><Styles><Style Index="0"><DeleterIndex>0</DeleterIndex></Style></Styles></ContentStyles>
      <XElements><Element xsi:type="XTextBody"><XElements>
        <Element xsi:type="XString"><Text>Retained</Text></Element>
        <Element xsi:type="XString" StyleIndex="0"><ID>revision-text</ID><Text>Removed text</Text></Element>
        <Element xsi:type="XParagraphFlag" StyleIndex="0"/>
        <Element xsi:type="XInputField" StyleIndex="0"><ID>revision-field</ID><Text>Removed field</Text></Element>
        <Element xsi:type="XInputField"><ID>retained-field</ID><XElements>
          <Element xsi:type="XString"><Text>Current</Text></Element>
          <Element xsi:type="XString" StyleIndex="0"><Text>Removed field suffix</Text></Element>
        </XElements></Element>
      </XElements></Element></XElements></XTextDocument>`, 'xml');
    function visibleRevision() {
      return root.querySelector('canvas[data-page-index="0"]')?.__sunPageData?.commands.some(command => command.elementId === 'revision-text');
    }
    const initial = { clean: root.InCleanViewMode(), visible: visibleRevision() };
    await root.CleanViewMode();
    const clean = { clean: root.InCleanViewMode(), visible: visibleRevision() };
    const xml = root.SaveDocumentToString('xml');
    const exported = new DOMParser().parseFromString(xml, 'application/xml');
    const reopened = root.LoadDocumentFromString(xml, 'xml');
    const reopenedClean = { clean: root.InCleanViewMode(), visible: visibleRevision() };
    await root.ComplexViewMode();
    const setField = root.SetElementInnerValueStringByID('retained-field', '02', 'Replacement');
    const finalXml = new DOMParser().parseFromString(root.SaveDocumentToString('xml'), 'application/xml');
    return { loaded, initial, clean, reopened, reopenedClean, restored: { clean: root.InCleanViewMode(), visible: visibleRevision() },
      body: exported.querySelector('BodyText')?.textContent,
      retainedRevision: [...exported.querySelectorAll('Text')].some(node => node.textContent === 'Removed text'),
      setField, finalBody: finalXml.querySelector('BodyText')?.textContent,
      retainedFieldRevision: [...finalXml.querySelectorAll('Text')].some(node => node.textContent === 'Removed field suffix') };
  });
  assert.deepEqual(revisionViews, { loaded: true, initial: { clean: false, visible: true }, clean: { clean: true, visible: false },
    reopened: true, reopenedClean: { clean: true, visible: false },
    restored: { clean: false, visible: true }, body: 'RetainedCurrent', retainedRevision: true,
    setField: true, finalBody: 'RetainedReplacement', retainedFieldRevision: true });
  console.log('Native revisions verified: direct view toggles, clean-mode reopen, and preserved XML after a field update.');

  const history = await page.evaluate(async () => {
    const root = document.getElementById('print-range-test');
    const read = () => root.GetElementProperties('retained-field').Text;
    root.SetElementInnerValueStringByID('retained-field', '02', 'Replacement');
    const undo = root.Undo();
    const restored = read();
    const redo = root.Redo();
    const reapplied = read();
    root.Undo();
    const clear = root.ClearUndo();
    root.Redo();
    root.Undo();
    const afterClear = read();
    root.SetElementInnerValueStringByID('retained-field', '03', 'Next');
    const commandUndo = await root.DCExecuteCommand('Undo', false, null);
    const afterCommandUndo = read();
    const commandRedo = await root.DCExecuteCommand('Redo', false, null);
    const afterCommandRedo = read();
    const commandClear = await root.DCExecuteCommand('ClearUndo', false, null);
    root.Undo();
    return { noResult: [undo, redo, clear].every(value => value === undefined), restored, reapplied, afterClear,
      commandResults: [commandUndo, commandRedo, commandClear], afterCommandUndo, afterCommandRedo, afterCommandClear: read() };
  });
  assert.deepEqual(history, { noResult: true, restored: 'Current', reapplied: 'Replacement', afterClear: 'Current',
    commandResults: [false, false, false], afterCommandUndo: 'Current', afterCommandRedo: 'Next', afterCommandClear: 'Next' });
  console.log('Direct history methods verified: repeated writes are skipped, and clear removes undo and redo.');

  const ime = await page.context().newCDPSession(page);
  const compose = text => ime.send('Input.imeSetComposition', { text, selectionStart: text.length, selectionEnd: text.length });
  const focusImeField = async locked => {
    const point = await page.evaluate(locked => {
      const root = document.getElementById('print-range-test');
      root.SetControlReadonly(false);
      const loaded = root.LoadDocumentFromString(`<XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
        <XElements><Element xsi:type="XTextBody"><XElements><Element xsi:type="XInputField">
          <ID>ime-sample</ID>${locked ? '<ContentReadonly>true</ContentReadonly>' : ''}
          <XElements><Element xsi:type="XString"><Text>ABC</Text></Element></XElements>
        </Element></XElements></Element></XElements></XTextDocument>`, 'xml');
      const canvas = root.querySelector('canvas[data-page-index="0"]');
      const data = canvas?.__sunPageData;
      const hit = data?.hitBoxes.find(box => box.elementId === 'ime-sample' && box.textSlice === 'ABC');
      if (!loaded || !hit) return null;
      window.imeTextChanges = 0;
      root.EventContentChanged = () => window.imeTextChanges++;
      return { x: (hit.x + hit.width / 2) * canvas.clientWidth / data.width,
        y: (hit.y + hit.height / 2) * canvas.clientHeight / data.height };
    }, locked);
    assert.ok(point, 'The IME sample field should have an editable canvas location');
    await page.locator('#print-range-test canvas[data-page-index="0"]').click({ position: point });
    await page.keyboard.press('End');
  };
  const imeState = () => page.evaluate(() => {
    const root = document.getElementById('print-range-test');
    return { text: root.GetElementProperties('ime-sample').Text, readonly: root.querySelector('.chartquill-ime-proxy').readOnly };
  });
  const lockImeControl = readonly => page.evaluate(readonly => document.getElementById('print-range-test').SetControlReadonly(readonly), readonly);
  const runImeCommand = command => page.evaluate(command => document.getElementById('print-range-test').DCExecuteCommand(command, false, null), command);
  const imeChanges = () => page.evaluate(() => window.imeTextChanges);

  await focusImeField(false);
  await compose('yi');
  assert.deepEqual(await imeState(), { text: 'ABC', readonly: false });
  await compose('');
  assert.deepEqual(await imeState(), { text: 'ABC', readonly: false });
  await compose('yi');
  await ime.send('Input.insertText', { text: '演示内容' });
  assert.deepEqual(await imeState(), { text: 'ABC演示内容', readonly: false });
  assert.equal(await imeChanges(), 1);
  await lockImeControl(true);
  await page.keyboard.press('Control+z');
  await runImeCommand('Undo');
  assert.deepEqual(await imeState(), { text: 'ABC演示内容', readonly: true });
  assert.equal(await imeChanges(), 1);
  await lockImeControl(false);
  await runImeCommand('Undo');
  assert.deepEqual(await imeState(), { text: 'ABC', readonly: false });
  await lockImeControl(true);
  await runImeCommand('Redo');
  assert.deepEqual(await imeState(), { text: 'ABC', readonly: true });
  await lockImeControl(false);
  await runImeCommand('Redo');
  assert.deepEqual(await imeState(), { text: 'ABC演示内容', readonly: false });

  await focusImeField(false);
  await compose('yi');
  await lockImeControl(true);
  await ime.send('Input.insertText', { text: '演示内容' });
  assert.deepEqual(await imeState(), { text: 'ABC', readonly: true });
  assert.equal(await imeChanges(), 0);
  await lockImeControl(false);
  await compose('yi');
  await ime.send('Input.insertText', { text: '恢复输入' });
  assert.deepEqual(await imeState(), { text: 'ABC恢复输入', readonly: false });

  await focusImeField(true);
  await compose('yi');
  await ime.send('Input.insertText', { text: '演示内容' });
  assert.deepEqual(await imeState(), { text: 'ABC', readonly: false });
  assert.equal(await imeChanges(), 0);
  await ime.detach();
  await page.evaluate(() => { delete document.getElementById('print-range-test').EventContentChanged; });
  console.log('Field IME verified: cancel, commit once, and preserve undo and redo across read-only transitions.');

  const fieldValues = await page.evaluate(() => {
    const root = document.getElementById('print-range-test');
    const loaded = root.LoadDocumentFromString(`<XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" EditorVersionString="1.0.0.0">
      <XElements><Element xsi:type="XTextBody"><XElements>
        <Element xsi:type="XInputField"><ID>without-code</ID><XElements><Element xsi:type="XString"><Text>Display only</Text></Element></XElements></Element>
        <Element xsi:type="XInputField"><ID>empty-code</ID><InnerValue/><XElements><Element xsi:type="XString"><Text>Empty code</Text></Element></XElements></Element>
        <Element xsi:type="XInputField"><ID>coded-field</ID><InnerValue>01</InnerValue><XElements><Element xsi:type="XString"><Text>Coded display</Text></Element></XElements></Element>
        <Element xsi:type="XInputField"><ID>space-code</ID><InnerValue> </InnerValue></Element>
      </XElements></Element></XElements></XTextDocument>`, 'xml');
    const read = (id) => {
      const field = root.GetElementProperties(id);
      return [field.Text, field.InnerValue];
    };
    const initial = root.GetAllInputFields().map(field => [field.Text, field.InnerValue]);
    root.SetElementInnerValueStringByID('without-code', null, 'Updated text');
    root.SetElementInnerValueStringByID('empty-code', '', 'Still empty');
    root.SetElementInnerValueStringByID('coded-field', '02');
    const ids = ['without-code', 'empty-code', 'coded-field'];
    const changed = ids.map(read);
    const reopened = root.LoadDocumentFromString(root.SaveDocumentToString('json'), 'json');
    return { loaded, initial, changed, reopened, afterReopen: ids.map(read) };
  });
  assert.deepEqual(fieldValues, { loaded: true,
    initial: [['Display only', null], ['Empty code', null], ['Coded display', '01'], ['', ' ']],
    changed: [['Updated text', null], ['Still empty', ''], ['', '02']],
    reopened: true, afterReopen: [['Updated text', null], ['Still empty', null], ['', '02']] });
  console.log('Field values verified: absent, empty, and coded values remain distinct from display text.');

  const attributeQueries = await page.evaluate(() => {
    const root = document.getElementById('print-range-test');
    root.LoadDocumentFromString(`<XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" EditorVersionString="1.0.0.0">
      <XElements><Element xsi:type="XTextBody"><XElements>
        <Element xsi:type="XInputField"><ID>purpose-field</ID><Attributes><Attribute><Name>Purpose</Name><Value>Exact</Value></Attribute></Attributes></Element>
        <Element xsi:type="XInputField"><ID>category-field</ID><Attributes><Attribute><Name>Category</Name><Value>Secondary</Value></Attribute></Attributes></Element>
        <Element xsi:type="XInputField"><ID>empty-attribute</ID><Attributes><Attribute><Name>Purpose</Name><Value/></Attribute></Attributes></Element>
        <Element xsi:type="XInputField"><ID>empty-field</ID></Element>
      </XElements></Element></XElements></XTextDocument>`, 'xml');
    const query = (attributes, fieldtype = 'inputfield') => root.getElementsByAttributes({ Attributes: attributes, fieldtype, returntype: 'elements' })
      .map(field => field.ID);
    let notifications = 0;
    root.EventContentChanged = () => notifications++;
    const failed = root.SetElementInnerValueStringByID('no-such-field', '02', 'Missing');
    return { combined: query({ Purpose: 'Exact', Category: 'Secondary' }), emptyValue: query({ Purpose: '' }),
      missingAttribute: query({ Missing: '' }), wrongCase: query({ purpose: 'Exact', Purpose: 'exact' }),
      emptyQuery: query({}), otherType: query({ Purpose: 'Exact' }, 'other'), nullQuery: root.getElementsByAttributes(null),
      missingField: root.GetElementProperties('no-such-field'), failed, notifications };
  });
  assert.deepEqual(attributeQueries, { combined: ['purpose-field', 'category-field'], emptyValue: ['empty-attribute'], missingAttribute: [],
    wrongCase: [], emptyQuery: [], otherType: [], nullQuery: null, missingField: null, failed: false, notifications: 0 });
  console.log('Field lookup verified: exact attribute matching, missing fields, and failed setter status.');

  const noteHandles = await page.evaluate(async () => {
    const root = document.getElementById('print-range-test');
    const documentXml = body => `<XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" EditorVersionString="1.0.0.0">
      <XElements><Element xsi:type="XTextBody"><XElements>${body}</XElements></Element></XElements></XTextDocument>`;
    const noteXml = (id, text) => `<Element xsi:type="XTextSubDocument"><ID>${id}</ID><NewPage>false</NewPage><XElements>
      <Element xsi:type="XInputField"><ID>duplicate-field</ID><XElements><Element xsi:type="XString"><Text>${text}</Text></Element></XElements></Element>
      <Element xsi:type="XParagraphFlag"/></XElements></Element>`;
    const xml = documentXml(noteXml('earlier-note', 'Earlier field') + noteXml('later-note', 'Later field'));
    const middle = documentXml('<Element xsi:type="XString"><Text>Inserted</Text></Element><Element xsi:type="XParagraphFlag"/>');
    const options = { Files: [middle], Options: [{ id: 'inserted-note', title: 'Synthetic Insert' }], Usebase64: 'false' };
    root.LoadDocumentFromString(xml, 'xml');
    const duplicates = root.GetElementsById('duplicate-field');
    const texts = duplicates.map(handle => root.GetElementProperties(handle)?.Text);
    const anchor = await root.GetElementByIdExt('later-note');
    const anchorId = root.GetElementProperties(anchor)?.ID;
    const inserted = await root.InsertSubDocuments(options, anchor, false);
    const beforeLater = root.GetAllSubDocumentIDs();
    const anchorUnchanged = root.GetElementProperties(anchor)?.ID === 'later-note';
    root.LoadDocumentFromString(xml, 'xml');
    const missing = await root.GetElementByIdExt('missing-note');
    const fallback = await root.InsertSubDocuments(options, missing, false);
    const afterCurrent = root.GetAllSubDocumentIDs();
    const emptyBatch = await root.InsertSubDocuments({ Files: [] }, missing);
    return { distinctNumbers: duplicates.length === 2 && duplicates.every(Number.isInteger) && duplicates[0] !== duplicates[1],
      texts, numericAnchor: Number.isInteger(anchor), anchorId, inserted, beforeLater, anchorUnchanged,
      missing, fallback, afterCurrent, emptyBatch };
  });
  assert.deepEqual(noteHandles, { distinctNumbers: true, texts: ['Earlier field', 'Later field'], numericAnchor: true,
    anchorId: 'later-note', inserted: true, beforeLater: ['earlier-note', 'inserted-note', 'later-note'], anchorUnchanged: true,
    missing: null, fallback: true, afterCurrent: ['earlier-note', 'inserted-note', 'later-note'], emptyBatch: false });
  console.log('Numeric references verified: duplicate field lookup, note insertion, and missing-anchor fallback.');

  const elementKinds = await page.evaluate(async () => {
    const root = document.getElementById('print-range-test');
    const graphic = document.createElement('canvas');
    graphic.width = graphic.height = 2;
    graphic.getContext('2d').fillRect(0, 0, 2, 2);
    const png = graphic.toDataURL().split(',')[1];
    const attributes = '<Attributes><Attribute><Name>Purpose</Name><Value>LookupCase</Value></Attribute></Attributes>';
    const loaded = root.LoadDocumentFromString(`<XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" EditorVersionString="1.0.0.0">
      <XElements><Element xsi:type="XTextBody"><XElements>
        <Element xsi:type="XTextLabelElement"><ID>lookup-label</ID>${attributes}<Text>Label Test</Text></Element>
        <Element xsi:type="XTextRadioBox"><ID>lookup-radio</ID>${attributes}<Caption>Radio Test</Caption><Checked>true</Checked></Element>
        <Element xsi:type="XTextCheckBox"><ID>lookup-check</ID>${attributes}<Caption>Check Test</Caption><Checked>true</Checked></Element>
        <Element xsi:type="XImage"><ID>lookup-image</ID>${attributes}<Width>300</Width><Height>150</Height>
          <Image><ImageDataBase64String>${png}</ImageDataBase64String></Image></Element>
        <Element xsi:type="XParagraphFlag"/>
        <Element xsi:type="XTextTable"><ID>lookup-table</ID><Columns>
          <Element xsi:type="XTextTableColumn"><ID>not-a-column-key</ID><Width>500</Width></Element>
          <Element xsi:type="XTextTableColumn"><Width>200</Width></Element></Columns><XElements>
          <Element xsi:type="XTextTableRow"><ID>lookup-row</ID><XElements>
            <Element xsi:type="XTextTableCell"><ID>lookup-cell</ID><XElements>
              <Element xsi:type="XString"><ID>not-a-run-key</ID><Text>A</Text></Element><Element xsi:type="XParagraphFlag"/>
            </XElements></Element>
            <Element xsi:type="XTextTableCell"><XElements><Element xsi:type="XString"><Text>B</Text></Element><Element xsi:type="XParagraphFlag"/></XElements></Element>
          </XElements></Element></XElements></Element>
      </XElements></Element></XElements></XTextDocument>`, 'xml');
    const table = root.GetElementProperties(await root.GetElementByIdExt('lookup-table'));
    const row = root.GetElementProperties(table.Rows[0]);
    const cells = table.Cells.map(handle => root.GetElementProperties(handle));
    const columns = table.Columns.map(handle => root.GetElementProperties(handle));
    const image = root.GetElementProperties('lookup-image');
    const byType = (fieldtype) => root.getElementsByAttributes({ Attributes: { Purpose: 'LookupCase' }, fieldtype }).map(element => element.ID);
    const radio = root.GetElementProperties('lookup-radio');
    return { loaded, table: [table.Text, Math.round(table.Width), row.ID], cells: cells.map(cell => [cell.ID, cell.Text, Math.round(cell.Width)]),
      columns: columns.map(column => [column.ID, Math.round(column.Width), root.GetElementProperties(column.Cells[0]).Text]),
      image: [image.Width, image.Height], radio: [radio.Checked, Math.round(radio.Width), Math.round(radio.Height)],
      all: byType(undefined), labels: byType('xtextlabel'), radios: byType('radio'), fields: byType('inputfield'),
      columnById: await root.GetElementByIdExt('not-a-column-key'), runById: await root.GetElementByIdExt('not-a-run-key') };
  });
  assert.deepEqual(elementKinds, { loaded: true, table: ['A B ', 700, 'lookup-row'], cells: [['lookup-cell', 'A', 500], [null, 'B', 200]],
    columns: [[null, 500, 'A'], [null, 200, 'B']], image: [300, 150], radio: [true, 332, 57],
    all: ['lookup-label', 'lookup-radio', 'lookup-check', 'lookup-image'], labels: ['lookup-label'], radios: ['lookup-radio'], fields: [],
    columnById: null, runById: null });
  console.log('Element lookup verified: table references, image dimensions, choice state, and attribute filters.');

  const anonymous = await page.evaluate(() => {
    const root = document.getElementById('print-range-test');
    const xml = `<XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" EditorVersionString="1.0.0.0">
      <XElements><Element xsi:type="XTextHeader"><XElements><Element xsi:type="XString"><Text>H</Text></Element></XElements></Element>
      <Element xsi:type="XTextBody"><XElements><Element xsi:type="XString"><Text>A中e\u0301😀\nZ</Text></Element>
        <Element xsi:type="XInputField"><StartBorderText>[</StartBorderText><EndBorderText>]</EndBorderText>
          <XElements><Element xsi:type="XString"><Text>XY</Text></Element></XElements></Element>
      </XElements></Element></XElements></XTextDocument>`;
    const loaded = root.LoadDocumentFromString(xml, 'xml');
    const handles = root.GetElementsById(null);
    const all = handles.map(handle => root.GetElementProperties(handle));
    const header = all[0];
    const body = all[3];
    const bodyChildren = body.Elements.map(handle => root.GetElementProperties(handle));
    const field = bodyChildren[7];
    const scalarCount = root.GetElementsById().length === handles.length && root.GetElementsById('').length === 0;
    const stable = root.GetElementsById(null).every((handle, index) => handle === handles[index]);
    const stale = handles[0];
    const reloaded = root.LoadDocumentFromString(root.SaveDocumentToString('xml'), 'xml');
    const stillAnonymous = root.GetElementsById(null).map(handle => root.GetElementProperties(handle))
      .some(element => element.ID === null && element.Text === 'XY' && element.Elements?.length === 2);
    return { loaded, header: [header.Text, header.OwnerPageIndex], body: body.Text,
      characters: bodyChildren.slice(0, 7).map(element => element.Text), positions: bodyChildren.slice(0, 7).map(element => element.LeftInOwnerPage),
      field: [field.ID, field.Text, field.Elements.length], scalarCount, stable, reloaded, stillAnonymous, replaced: root.GetElementProperties(stale) === null };
  });
  assert.deepEqual(anonymous, { loaded: true, header: ['H', -1], body: 'A中e\u0301😀\nZ[XY]',
    characters: ['A', '中', 'e', '\u0301', '😀', '\n', 'Z'], positions: [300, 325, 375, 400, 425, 475, 500],
    field: [null, 'XY', 2], scalarCount: true, stable: true, reloaded: true, stillAnonymous: true, replaced: true });
  console.log('Anonymous enumeration verified: section order, Unicode scalars, nullable IDs, positions, and reload invalidation.');

  const noPages = await page.evaluate(() => {
    const root = document.getElementById('print-range-test');
    const letter = text => `<Element xsi:type="XString"><Text>${text}</Text></Element>`;
    const section = (type, letters) => `<Element xsi:type="${type}"><XElements>
      ${[...letters].map(letter).join('<Element xsi:type="XParagraphFlag"/>')}
    </XElements></Element>`;
    const xml = `<XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" EditorVersionString="1.0.0.0">
      <PageSettings><PaperKind>Custom</PaperKind><PaperWidth>450</PaperWidth><PaperHeight>450</PaperHeight><BottomMargin>300</BottomMargin></PageSettings>
      <XElements>${section('XTextHeader', 'HIJM')}<Element xsi:type="XTextBody"><XElements>
        <Element xsi:type="XInputField"><ID>zero-page-field</ID><XElements>${letter('C')}</XElements></Element>
      </XElements></Element>${section('XTextFooter', 'FGKO')}</XElements>
    </XTextDocument>`;
    const snapshot = () => [root.GetDocumentPageNum(), root.PageCount,
      root.querySelectorAll('canvas[dctype="page"]').length, root.getVisiblePageNumbers(),
      root.GetElementProperties('zero-page-field')?.OwnerPageIndex];
    const loaded = root.LoadDocumentFromString(xml, 'xml');
    const before = snapshot();
    const saved = root.SaveDocumentToString('xml');
    const reopened = root.LoadDocumentFromString(saved, 'xml');
    const after = snapshot();
    const recovered = root.LoadDocumentFromString(saved.replace('<BottomMargin>300</BottomMargin>', '<BottomMargin>280</BottomMargin>'), 'xml');
    return { loaded, before, reopened, after, recovered, recoveredPages: root.GetDocumentPageNum(),
      field: root.GetElementProperties('zero-page-field')?.Text };
  });
  assert.deepEqual(noPages, { loaded: true, before: [0, 0, 0, [], -1], reopened: true, after: [0, 0, 0, [], -1],
    recovered: true, recoveredPages: 1, field: 'C' });
  console.log('No-page state verified: query and export retain content, and changing margins restores the canvas.');

  const tallLine = await page.evaluate(() => {
    const root = document.getElementById('print-range-test');
    const letter = (text, style) => `<Element xsi:type="XString"${style === undefined ? '' : ` StyleIndex="${style}"`}><Text>${text}</Text></Element>`;
    const section = (type, letters) => `<Element xsi:type="${type}"><XElements>
      ${[...letters].map(text => letter(text)).join('<Element xsi:type="XParagraphFlag"/>')}
    </XElements></Element>`;
    const xml = `<XTextDocument xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" EditorVersionString="1.0.0.0">
      <PageSettings><PaperKind>Custom</PaperKind><PaperWidth>450</PaperWidth><PaperHeight>450</PaperHeight><BottomMargin>295</BottomMargin></PageSettings>
      <ContentStyles><Default><FontName>宋体</FontName><FontSize>12</FontSize></Default>
        <Styles><Style Index="0"><FontSize>24</FontSize><Color>#D81332</Color></Style></Styles></ContentStyles>
      <XElements>${section('XTextHeader', 'HIJM')}<Element xsi:type="XTextBody"><XElements>${letter('A', 0)}</XElements></Element>
      ${section('XTextFooter', 'FGKOPQ')}</XElements>
    </XTextDocument>`;
    const loaded = root.LoadDocumentFromString(xml, 'xml');
    const canvases = [...root.querySelectorAll('canvas[dctype="page"]')];
    const slices = canvases.map(canvas => {
      const page = canvas.__sunPageData;
      const glyph = page.commands.find(command => command.text === 'A');
      const scale = canvas.height / page.height;
      const pixels = canvas.getContext('2d').getImageData(0, 0, canvas.width, canvas.height).data;
      let count = 0;
      let outside = 0;
      for (let y = 0; y < canvas.height; y++) {
        for (let x = 0; x < canvas.width; x++) {
          const index = (y * canvas.width + x) * 4;
          if (pixels[index + 3] === 0 || pixels[index] - pixels[index + 1] < 65 ||
              pixels[index] - pixels[index + 2] < 65) continue;
          count++;
          if (y < Math.floor(glyph.clipTop * scale) - 1 || y > Math.ceil(glyph.clipBottom * scale) + 1) outside++;
        }
      }
      return { count, outside, clipped: glyph.clipTop < glyph.clipBottom };
    });
    const saved = new DOMParser().parseFromString(root.SaveDocumentToString('xml'), 'application/xml');
    const body = [...saved.querySelectorAll('Element')].find(node =>
      node.getAttributeNS('http://www.w3.org/2001/XMLSchema-instance', 'type') === 'XTextBody');
    return { loaded, pages: root.GetDocumentPageNum(), slices, text: body?.querySelector('Text')?.textContent };
  });
  assert.equal(tallLine.loaded, true);
  assert.equal(tallLine.pages, 3);
  assert.equal(tallLine.slices.length, 3);
  assert(tallLine.slices.every(slice => slice.clipped && slice.outside === 0));
  assert(tallLine.slices.slice(0, 2).every(slice => slice.count > 0));
  assert.equal(tallLine.text, 'A');
  console.log('Oversized text verified: the canvas clips each slice to its page and XML contains a single source character.');
} catch (error) {
  console.error(logs.split(/\r?\n/).filter(line => /exception|exception was thrown|\bat ChartQuill/i.test(line)).slice(0, 12).join('\n'));
  throw error;
} finally {
  if (browser) await browser.close();
  server.kill();
  await stopped;
  await unlink(join(contentRoot, 'last-loaded-client.xml')).catch(error => { if (error.code !== 'ENOENT') throw error; });
  await rmdir(contentRoot);
}
