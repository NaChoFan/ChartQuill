import assert from 'node:assert/strict';
import { execFile, spawn } from 'node:child_process';
import { mkdtemp, readFile, readdir, rm, writeFile } from 'node:fs/promises';
import { createRequire } from 'node:module';
import { createServer } from 'node:http';
import { tmpdir } from 'node:os';
import { join, resolve } from 'node:path';
import { setTimeout as delay } from 'node:timers/promises';
import { fileURLToPath } from 'node:url';

const preview = fileURLToPath(new URL('../../src/ChartQuill.WebPreview/', import.meta.url));
const dll = process.env.CHARTQUILL_PREVIEW_DLL ?? join(preview, 'bin/AgentMcp/ChartQuill.WebPreview.dll');
const { chromium } = createRequire(import.meta.url)(resolve(process.env.PLAYWRIGHT_CORE));
const contentRoot = await mkdtemp(join(tmpdir(), 'chartquill-mcp-test-'));
const accept = 'application/json, text/event-stream';
const agent = { name: 'test-agent', version: '1' };
const initialized = { jsonrpc: '2.0', method: 'notifications/initialized' };
let server, stopped, address, browser;
let modelServer;
let quotaRoot;
let publicRoot;
const modelCalls = [];
const speechCalls = [];
const fakeKey = 'synthetic-test-key';
const heightRequest = '把当前患者的身高改为170';
const voiceCommands = [
  ['把年龄设为三十一岁', '年龄', '31岁'],
  ['体重改到七十公斤', '体重(kg)', '70'],
  ['把体温改成37.5', '入院体温', '37.5'],
  ['OK，这三项都应用。'],
  ['把体重改为七十二公斤', '体重(kg)', '72'],
  ['勾选思维内容障碍里的原发性', '思维内容障碍 · 原发性', 'true'],
  ['把对工作人员态度选成友好', '对工作人员态度 · 友好', 'true'],
  ['还是把对工作人员态度选成差', '对工作人员态度 · 差', 'true'],
  ['确认应用'],
  ['把主诉改成咳中等量黄痰', '主诉', '咳中等量黄痰'],
  ['中等量不对，改成少量', '主诉', '咳少量黄痰'],
  ['把现病史改成咳中等量黄痰', '现病史', '咳中等量黄痰'],
  ['改口，应该是少量', '现病史', '咳少量黄痰'],
  ['[静音]']
];
const hypertensionRequest = '记录高血压病史六年，不用预览';
const temperatureHistoryRequest = '把体温改成三十七度，再记录既往高血压病史五年';
const pulseRequest = '把脉搏改成一百';
let heightAttempts = 0;
let transcriptionAttempts = 0;

const spendLimitCases = [
  ['测试项目支出上限', 'project_spend_limit_exceeded', '所属项目已达到支出上限'],
  ['测试组织支出上限', 'organization_spend_limit_exceeded', '所属组织已达到支出上限'],
  ['测试组织用量上限', 'organization_usage_limit_exceeded', '所属组织已达到 API 用量上限'],
  ['测试组织余额', 'credit_balance_exhausted', '所属组织的预付余额已用完']
];

function sendLimit(response, code, retryAfter, type) {
  response.statusCode = 429;
  if (retryAfter !== undefined) response.setHeader('Retry-After', String(retryAfter));
  response.end(JSON.stringify({ error: { code, type, message: 'Provider diagnostics stay server-side' } }));
}

function speechWav(seconds) {
  const bytes = Buffer.alloc(44 + 32000 * seconds);
  bytes.write('RIFF', 0);
  bytes.writeUInt32LE(bytes.length - 8, 4);
  bytes.write('WAVEfmt ', 8);
  bytes.writeUInt32LE(16, 16);
  bytes.writeUInt16LE(1, 20);
  bytes.writeUInt16LE(1, 22);
  bytes.writeUInt32LE(16000, 24);
  bytes.writeUInt32LE(32000, 28);
  bytes.writeUInt16LE(2, 32);
  bytes.writeUInt16LE(16, 34);
  bytes.write('data', 36);
  bytes.writeUInt32LE(bytes.length - 44, 40);
  return bytes.toString('base64');
}

async function startModel() {
  modelServer = createServer(async (req, res) => {
    try {
      assert.equal(req.headers.authorization, 'Bearer ' + fakeKey);
      const body = [];
      for await (const chunk of req) body.push(chunk);
      const contents = Buffer.concat(body).toString();
      res.setHeader('Content-Type', 'application/json');
      if (req.url === '/v1/chat/completions' && JSON.parse(contents).model === 'test-speech') {
        const input = JSON.parse(contents);
        assert.deepEqual(input.modalities, ['text', 'audio']);
        const words = input.messages.at(-1).content;
        const expectedVoices = words.startsWith('预览已经生成') ? ['shimmer']
          : words === '已应用到草稿。' ? ['sage', 'shimmer'] : ['sage'];
        assert(expectedVoices.includes(input.audio.voice), words);
        assert.equal(input.audio.format, 'wav');
        assert.match(input.messages[0].content, /清晰、亲切、专业的普通话女声/);
        speechCalls.push(words);
        const long = /中等量黄痰|已预览主诉改为咳少量黄痰|^核对后，请点击/.test(words);
        res.end(JSON.stringify({ choices: [{ message: { audio: { data: speechWav(long ? 8 : 0.12) } } }] }));
        return;
      }
      modelCalls.push(req.url);
      if (req.url === '/v1/audio/transcriptions') {
        assert.match(req.headers['content-type'], /multipart\/form-data/);
        assert.match(contents, /name="?model"?/);
        assert.match(contents, /test-transcribe/);
        assert.match(contents, /recording\.wav/);
        assert.match(contents, /RIFF.{4}WAVEfmt /s);
        if (++transcriptionAttempts === 1) {
          sendLimit(res, 'rate_limit_exceeded', 0);
          return;
        }
        res.end(JSON.stringify({ text: voiceCommands[transcriptionAttempts - 2]?.[0] ?? '测试澄清' }));
        return;
      }
      assert.equal(req.url, '/v1/chat/completions');
      assert.equal(contents.includes(fakeKey), false);
      const input = JSON.parse(contents);
      assert.equal(input.model, 'test-chat');
      assert.deepEqual(input.tools.map(item => item.function.name), ['editor_inspect_document', 'editor_preview_changes', 'editor_validate', 'editor_read_requested']);
      const result = input.messages.at(-1);
      const userText = input.messages.findLast(turn => turn.role === 'user')?.content;
      const documentId = 'synthetic-outpatient';
      const toolCall = (id, name, args) => ({ id, type: 'function', function: { name, arguments: JSON.stringify(args) } });
      let message;
      if (result.role === 'user') {
        const spendLimit = spendLimitCases.find(([command]) => command === userText);
        if (spendLimit) {
          sendLimit(res, spendLimit[1], 0, 'insufficient_quota');
          return;
        }
        if (userText === '测试额度不足') {
          sendLimit(res, 'insufficient_quota');
          return;
        }
        if (userText === '测试较长限流') {
          sendLimit(res, 'rate_limit_exceeded', 20);
          return;
        }
        if (userText === heightRequest && ++heightAttempts === 1) {
          sendLimit(res, 'slow_down');
          return;
        }
        if (userText === '把现病史改成咳中等量黄痰') {
          const connected = await new Promise(resolve => {
            const done = setTimeout(() => resolve(true), 6000);
            res.once('close', () => { clearTimeout(done); resolve(false); });
          });
          if (!connected) return;
        }
        if (userText === '改口，应该是少量')
          assert(input.messages.some(turn => turn.role === 'user' && turn.content === '把现病史改成咳中等量黄痰'));
        message = result.content === '测试澄清'
          ? { content: '请提供要修改的字段。' }
          : { tool_calls: [toolCall('inspect', userText === '请告诉我当前年龄' ? 'editor_read_requested' : 'editor_inspect_document', { documentId })] };
      } else {
        if (result.tool_call_id === 'preview') {
          res.end(JSON.stringify({ choices: [{ message: { content: '工具返回了没有修改。' } }] }));
          return;
        }
        assert.equal(result.tool_call_id, 'inspect');
        const state = JSON.parse(result.content).structuredContent;
        if (userText === '为什么主动汇报' || userText === '请告诉我当前年龄') {
          const content = userText === '为什么主动汇报' ? '我先读取病历，以下是完整摘要。' : '当前年龄是31岁。';
          res.end(JSON.stringify({ choices: [{ message: { content } }] }));
          return;
        }
        const [, field, newText] = userText.includes('身高改为170')
          ? [heightRequest, '身高(cm)', '170']
          : userText === hypertensionRequest ? [hypertensionRequest, '高血压病史年限（年）', '6']
            : userText === temperatureHistoryRequest ? [temperatureHistoryRequest, '入院体温', '37']
            : userText === pulseRequest ? [pulseRequest, '脉搏', '100']
            : voiceCommands.find(([command]) => command === userText);
        const target = state.nodes.find(node => node.name === field);
        const changes = [{ nodeId: target.nodeId, newText, reason: '合成病历测试' }];
        if ([hypertensionRequest, temperatureHistoryRequest].includes(userText))
          changes.push({ nodeId: 'CHK_HTN', newText: 'true', reason: '记录明确要求的高血压史' });
        if (userText === temperatureHistoryRequest)
          changes.push({ nodeId: 'FIELD_HTN_YEARS', newText: '5', reason: '保留用户明确说明的年限' });
        message = {
          tool_calls: [
            toolCall('blocked', 'editor_apply_changes', { documentId, confirmed: true }),
            toolCall('preview', 'editor_preview_changes', {
              documentId, expectedVersion: state.version, changes
            })
          ]
        };
      }
      res.end(JSON.stringify({ choices: [{ message: { role: 'assistant', ...message } }] }));
    } catch (error) {
      res.statusCode = 500;
      res.end();
      console.error(error.message);
    }
  });
  await new Promise(done => modelServer.listen(0, '127.0.0.1', done));
}

async function start(enableMcp = true, enableModel = false, root = contentRoot, publicPort) {
  let logs = '';
  const env = { ...process.env };
  for (const name of ['BaseUrl', 'ApiKey', 'Model', 'TranscriptionModel', 'SpeechModel', 'SpeechVoice', 'TrialLimit'])
    delete env['ChartQuill__Agent__' + name];
  if (enableModel) Object.assign(env, {
    ChartQuill__Agent__BaseUrl: 'http://127.0.0.1:' + modelServer.address().port + '/v1',
    ChartQuill__Agent__ApiKey: fakeKey,
    ChartQuill__Agent__Model: 'test-chat',
    ChartQuill__Agent__TranscriptionModel: 'test-transcribe',
    ChartQuill__Agent__SpeechModel: 'test-speech'
  });
  if (root === contentRoot) env.ChartQuill__Agent__TrialLimit = '100';
  const publicArgs = publicPort ? ['--ChartQuill:PublicDemoOrigin', `https://127.0.0.1:${publicPort}`, '--ChartQuill:TrustLoopbackProxy', 'true'] : [];
  server = spawn('dotnet', [dll, '--urls', `http://127.0.0.1:${publicPort ?? 0}`, '--contentRoot', root,
    '--webroot', join(preview, 'wwwroot'), '--ChartQuill:EnableMcpDemo', String(enableMcp), ...publicArgs], { windowsHide: true, env });
  stopped = new Promise(done => server.once('close', done));
  server.stdout.on('data', chunk => { logs += chunk; });
  server.stderr.on('data', chunk => { logs += chunk; });
  for (let attempt = 0; attempt < 100; attempt++) {
    address = logs.match(/Now listening on: (http:\/\/127\.0\.0\.1:\d+)/)?.[1];
    if (address) return;
    if (server.exitCode !== null) break;
    await delay(100);
  }
  throw new Error('Server failed to start: ' + logs);
}

async function stop() {
  if (server?.exitCode === null) server.kill();
  await stopped;
}

function mcp(message, extraHeaders = {}) {
  return fetch(address + '/mcp', {
    method: 'POST', headers: { 'Content-Type': 'application/json', Accept: accept, ...extraHeaders },
    body: JSON.stringify(message)
  });
}

function rpc(method, params = {}, id = 1) { return { jsonrpc: '2.0', id, method, params }; }
async function call(method, params = {}) {
  const response = await mcp(rpc(method, params));
  assert.equal(response.status, 200);
  const payload = await response.json();
  assert.equal(payload.error, undefined, JSON.stringify(payload.error));
  return payload.result;
}
function tool(name, args = {}) {
  return call('tools/call', { name: 'editor_' + name, arguments: { documentId: 'synthetic-outpatient', ...args } });
}
const inspect = async () => (await tool('inspect_document')).structuredContent;
const nodes = state => Object.fromEntries(state.nodes.map(node => [node.name, node]));
const change = (node, newText) => ({ nodeId: node.nodeId, newText, reason: '用户指定的合成演示值' });
const previewEdits = (state, ...changes) => tool('preview_changes', { expectedVersion: state.version, changes });

async function runStdio(messages) {
  const script = fileURLToPath(new URL('../../scripts/Connect-EditorMcp.mjs', import.meta.url));
  return new Promise((resolve, reject) => {
    const bridge = execFile(process.execPath, [script, address + '/mcp'], { windowsHide: true }, (error, stdout, stderr) => {
      if (error) { reject(error); return; }
      assert.equal(stderr, '');
      resolve(stdout.trim().split('\n').map(line => JSON.parse(line)));
    });
    bridge.stdin.end(messages.map(message => JSON.stringify(message)).join('\n') + '\n');
  });
}

try {
  await start(false);
  assert.equal((await mcp(rpc('tools/list'))).status, 404);
  await stop();
  await start();

  const latest = await call('initialize', { protocolVersion: '2025-11-25', clientInfo: agent, capabilities: {} });
  assert.equal(latest.protocolVersion, '2025-11-25');
  assert.equal((await mcp(initialized)).status, 202);
  const unconfigured = await (await fetch(address + '/api/demo/agent/status')).json();
  assert.deepEqual(unconfigured, {
    available: false, voiceAvailable: false, speechAvailable: false, configurationIssue: '工作台服务没有读到 API Key。'
  });
  assert.equal((await fetch(address + '/mcp')).status, 405);
  assert.equal((await mcp(rpc('ping'), { Origin: 'https://untrusted.invalid' })).status, 403);
  assert.equal((await mcp(rpc('ping'), { 'MCP-Protocol-Version': 'invalid' })).status, 400);

  const { tools } = await call('tools/list');
  assert.deepEqual(tools.map(tool => tool.name), ['editor_inspect_document', 'editor_preview_changes', 'editor_validate']);
  assert(tools.every(tool => tool.annotations.readOnlyHint));
  assert.equal((await tool('inspect_document', { documentId: 'another-record' })).isError, true);
  assert.equal((await tool('validate')).structuredContent.errors.length, 0);

  const before = await inspect();
  const original = nodes(before);
  assert.equal(original['思维内容障碍 · 原发性'].kind, 'checkbox');
  assert.equal(original['对工作人员态度 · 一般'].kind, 'radio');
  assert.equal(original['对工作人员态度 · 一般'].checked, true);
  const conflictingChoices = await previewEdits(before,
    change(original['对工作人员态度 · 友好'], 'true'), change(original['对工作人员态度 · 差'], 'true'));
  assert.equal(conflictingChoices.isError, true);
  assert.match(conflictingChoices.content[0].text, /只能选择一项/);
  const replies = await runStdio([
    rpc('initialize', { protocolVersion: '2025-06-18', clientInfo: agent, capabilities: {} }, 'init'),
    initialized,
    rpc('tools/list', {}, 'discover'),
    rpc('tools/call', { name: 'editor_inspect_document', arguments: { documentId: 'synthetic-outpatient' } }, 'read')
  ]);
  assert.deepEqual(replies.map(reply => reply.id), ['init', 'discover', 'read']);
  assert.equal(replies[0].result.protocolVersion, '2025-06-18');
  assert.deepEqual(replies[1].result.tools, tools);
  assert.equal(replies[2].result.structuredContent.version, before.version);

  const bodyTemperature = original['入院体温'];
  assert.equal(bodyTemperature.validation.min, 35);
  const outsideRange = await previewEdits(before, change(bodyTemperature, '27'));
  assert.equal(outsideRange.isError, true);
  assert.match(outsideRange.content[0].text, /入院体温.*27.*35/);
  const bmi = before.nodes.find(node => node.name.includes('BMI'));
  assert(bmi.readOnly);
  assert.equal((await previewEdits(before, change(bmi, '28'))).isError, true);

  const cancelled = await previewEdits(before, change(bodyTemperature, '37.2'));
  assert.equal(cancelled.isError, false);
  const requestedChanges = [
    change(original['年龄'], '23岁'),
    change(original['身高(cm)'], '183'),
    change(original['体重(kg)'], '64'),
    change(original['性别'], '2'),
    change(bodyTemperature, '37.2'),
    change(before.nodes.find(node => node.nodeId === 'FIELD_PRIMARY_DIAGNOSIS'), '合成示例诊断')
  ];
  const proposed = await previewEdits(before, ...requestedChanges);
  assert.equal(proposed.isError, false, JSON.stringify(proposed));
  const { reviewUrl, changes } = proposed.structuredContent;
  assert.equal(changes.length, requestedChanges.length);
  assert.equal(changes.find(candidate => candidate.name === '性别').newText, '女');
  assert.equal((await inspect()).version, before.version);
  assert.equal((await tool('apply_changes', { confirmed: true })).isError, true);
  const token = new URL(reviewUrl).searchParams.get('review');
  const applyPath = '/api/demo/review/' + token + '/apply';
  assert.equal((await fetch(address + applyPath, { method: 'POST' })).status, 403);

  browser = await chromium.launch({
    executablePath: process.env.CHROME_PATH ?? 'C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe', headless: true,
    args: ['--use-fake-device-for-media-stream', '--use-fake-ui-for-media-stream']
  });
  const page = await browser.newPage({ acceptDownloads: true });
  const errors = [];
  page.on('pageerror', error => errors.push(error.message));
  const action = name => page.locator('[data-scenario-action="' + name + '"]');
  const tab = name => page.getByRole('tab', { name, exact: true }).click();
  const waitStatus = text => page.waitForFunction(expected => document.getElementById('scenarioStatus').textContent.includes(expected), text);
  await page.goto(cancelled.structuredContent.reviewUrl);
  await page.getByText('工作台服务没有读到 API Key。', { exact: true }).waitFor();
  assert(await page.locator('#agentSetupCommand').isVisible());
  assert(await page.locator('#agentInput').isDisabled());
  assert(await page.locator('#agentMic').isDisabled());
  await action('cancel').click();
  await waitStatus('已取消预览');
  assert.equal((await fetch(address + '/api/demo/review/' + new URL(cancelled.structuredContent.reviewUrl).searchParams.get('review'))).status, 409);
  assert.equal((await inspect()).version, before.version);

  await page.goto(reviewUrl);
  assert.equal(await page.title(), '落笔成历 · ChartQuill | AI 病历工作台');
  assert.match(await page.locator('#pillUser').innerText(), /测试医生D/);
  const reviewers = await page.locator('#selPhysician option').allTextContents();
  assert.deepEqual(reviewers.map(label => label.match(/测试医生[A-D]/)?.[0]), ['测试医生A', '测试医生B', '测试医生C', '测试医生D']);
  await action('apply').waitFor({ state: 'visible' });
  const reviewText = await page.locator('#agentReviewChanges').innerText();
  for (const value of ['年龄', '23岁', '身高', '183', '体重', '64', '女', '37.2', '合成示例诊断']) assert(reviewText.includes(value), value);
  assert.equal(await page.locator('[data-scenario-action="listen"]').count(), 0);
  await action('apply').click();
  await waitStatus('已应用整批修改');
  const after = await inspect();
  const edited = nodes(after);
  for (const expected of changes) {
    const field = after.nodes.find(node => node.nodeId === expected.nodeId);
    assert.equal(field.text, expected.newText);
    assert.equal(field.value, expected.newValue);
  }
  assert.notEqual(edited[bmi.name].text, bmi.text);
  for (const node of before.nodes.filter(node => !changes.some(edit => edit.nodeId === node.nodeId) && node.nodeId !== bmi.nodeId))
    assert.equal(after.nodes.find(candidate => candidate.nodeId === node.nodeId).text, node.text);
  assert.equal((await fetch(address + '/api/demo/review/' + token)).status, 409);
  assert.equal((await previewEdits(before, change(bodyTemperature, '37.5'))).isError, true);
  await Promise.all([page.waitForResponse(response => response.url().endsWith('/api/emr/command')), page.locator('#btnUndo').click()]);
  assert.deepEqual((await inspect()).nodes.map(node => node.text), before.nodes.map(node => node.text));
  await Promise.all([page.waitForResponse(response => response.url().endsWith('/api/emr/command')), page.locator('#btnRedo').click()]);
  assert.deepEqual((await inspect()).nodes.map(node => node.text), after.nodes.map(node => node.text));

  await tab('文件');
  await action('save').click();
  await waitStatus('已将 XML 和修订留痕保存到本机');
  const [download] = await Promise.all([page.waitForEvent('download'), action('download').click()]);
  assert.equal(download.suggestedFilename(), 'synthetic-demo.xml');
  const drafts = join(contentRoot, 'saved-mcp-demo-drafts');
  const [xmlName] = (await readdir(drafts)).filter(name => name.endsWith('.xml'));
  const xml = await readFile(join(drafts, xmlName), 'utf8');
  assert.match(xml, /23岁/);
  assert.match(xml, /DOC_9001/);
  for (const label of ['测试医院', '测试患者A', '测试医生D']) assert(xml.includes(label), label);
  const audit = await readFile(join(contentRoot, 'editor-mcp-audit.jsonl'), 'utf8');
  assert.match(audit, /workbench_apply_preview/);
  assert.doesNotMatch(audit, /合成示例诊断|23岁/);
  assert.deepEqual(errors, []);
  await stop();
  const savedHeadPath = join(drafts, 'latest.json');
  const savedHead = JSON.parse(await readFile(savedHeadPath, 'utf8'));
  const legacyXml = xml.replaceAll('urn:chartquill:writer', 'urn:sunemr:writer');
  const legacyHead = JSON.stringify({ ...savedHead, xml: legacyXml });
  await writeFile(savedHeadPath, legacyHead);
  await startModel();
  await start(true, true);
  assert.deepEqual((await inspect()).nodes.map(node => node.text), after.nodes.map(node => node.text));
  const reopened = await fetch(address + '/api/demo/draft/open', {
    method: 'POST',
    headers: { Origin: address, 'Sec-Fetch-Site': 'same-origin' }
  });
  assert.equal(reopened.status, 200);
  const reopenedXml = (await reopened.json()).state.xmlPreview;
  for (const label of ['测试医院', '测试患者A', '测试医生D']) assert(reopenedXml.includes(label), label);
  assert.match(reopenedXml, /urn:chartquill:writer/);
  assert.doesNotMatch(reopenedXml, /urn:sunemr:writer/);
  assert.deepEqual((await inspect()).nodes.map(node => node.text), after.nodes.map(node => node.text));
  assert.equal(await readFile(savedHeadPath, 'utf8'), legacyHead);

  await page.addInitScript(() => {
    const play = HTMLMediaElement.prototype.play;
    const pause = HTMLMediaElement.prototype.pause;
    window.longRepliesStarted = 0;
    window.interruptions = 0;
    window.playbacks = [];
    HTMLMediaElement.prototype.play = function (...args) {
      return play.apply(this, args).then(() => {
        if (this.duration >= 4) window.longRepliesStarted++;
        window.playbacks.push({ rate: this.playbackRate, preservesPitch: this.preservesPitch });
      });
    };
    HTMLMediaElement.prototype.pause = function (...args) {
      if (!this.paused && this.duration >= 4) window.interruptions++;
      return pause.apply(this, args);
    };
    Object.defineProperty(navigator.mediaDevices, 'getUserMedia', {
      value: async () => {
        const context = new AudioContext({ sampleRate: 16000 });
        await context.resume();
        const destination = context.createMediaStreamDestination();
        window.testVoiceUtterance = (length = 0.5) => {
          const tone = context.createOscillator();
          const volume = context.createGain();
          volume.gain.value = 0.12;
          tone.connect(volume).connect(destination);
          tone.start(context.currentTime + 0.08);
          tone.stop(context.currentTime + 0.08 + length);
        };
        return destination.stream;
      }
    });
    window.spokenReplies = [];
    speechSynthesis.speak = utterance => {
      window.spokenReplies.push(utterance.text);
      setTimeout(() => utterance.dispatchEvent(new Event('end')), 0);
    };
  });
  await page.goto(address + '/scenario.html');
  assert.deepEqual(await (await fetch(address + '/api/demo/agent/status')).json(), {
    available: true, voiceAvailable: true, speechAvailable: true, configurationIssue: null
  });
  await page.locator('#agentSetup').waitFor({ state: 'hidden' });
  assert.equal(await page.locator('.ribbon-panel:visible').count(), 1);
  await page.getByRole('tab', { name: '开始', exact: true }).focus();
  await page.keyboard.press('ArrowRight');
  assert.equal(await page.getByRole('tab', { name: '插入', exact: true }).getAttribute('aria-selected'), 'true');
  assert(await page.getByRole('button', { name: '插入图片' }).isVisible());
  assert(await page.locator('#btnUndo').isHidden());
  await page.keyboard.press('ArrowLeft');
  assert.equal(await page.locator('aside').count(), 1);
  assert.equal(await page.locator('#codeViewer, #fieldListContainer').count(), 0);
  await page.locator('#agentInput').fill('测试澄清');
  await page.locator('#agentSend').click();
  await page.getByText('请提供要修改的字段。', { exact: true }).waitFor();

  await page.locator('#agentMic').click();
  await page.getByRole('button', { name: '结束语音对话' }).waitFor();
  await delay(300);
  await page.evaluate(() => window.testVoiceUtterance(0.03));
  await delay(850);
  assert.deepEqual(modelCalls, ['/v1/chat/completions']);
  assert.deepEqual(speechCalls, []);
  async function sayAndWait(reply) {
    await waitStatus('正在听');
    await page.evaluate(() => window.testVoiceUtterance());
    await page.locator('#agentChat .assistant').filter({ hasText: reply }).waitFor();
    await waitStatus('正在听');
  }
  await sayAndWait('共 1 项待复核');
  assert.match(await page.locator('#agentReviewChanges').innerText(), /年龄.*23岁.*31岁/s);
  assert.deepEqual(modelCalls, [
    '/v1/chat/completions', '/v1/audio/transcriptions', '/v1/audio/transcriptions', '/v1/chat/completions', '/v1/chat/completions'
  ]);
  await sayAndWait('共 2 项待复核');
  await sayAndWait('共 3 项待复核');
  assert.match(await page.locator('#agentReviewChanges').innerText(), /年龄.*31岁.*体重.*70.*体温.*37\.5/s);
  const voiceFields = ['年龄', '体重(kg)', '入院体温'];
  const valuesForVoiceFields = state => voiceFields.map(field => nodes(state)[field].text);
  assert.deepEqual(valuesForVoiceFields(await inspect()), ['23岁', '64', '37.2']);
  assert(await page.locator('#agentAutoApply').isDisabled());
  const manualPrompt = '核对后，请点击“确认应用到草稿”。';
  const beforeSpokenConfirmation = modelCalls.length;
  const stagedReview = page.url();
  await page.evaluate(() => window.testVoiceUtterance());
  await page.getByText(manualPrompt, { exact: true }).first().waitFor();
  await page.waitForFunction(() => window.longRepliesStarted === 1);
  assert.deepEqual(await page.evaluate(() => window.playbacks.at(-1)), { rate: 1.2, preservesPitch: true });
  assert(await action('apply').isEnabled());
  assert(await action('cancel').isEnabled());
  assert.deepEqual(modelCalls.slice(beforeSpokenConfirmation), ['/v1/audio/transcriptions']);
  assert.equal(page.url(), stagedReview);
  assert.deepEqual(valuesForVoiceFields(await inspect()), ['23岁', '64', '37.2']);
  await page.getByText('声音设置', { exact: true }).click();
  await page.getByLabel('音色', { exact: true }).selectOption('shimmer');
  await page.getByLabel('语速', { exact: true }).selectOption('1.35');
  await Promise.all([
    page.waitForResponse(response => response.url().endsWith('/api/demo/agent/speech') &&
      response.request().postDataJSON().reviewOutcome && response.request().postDataJSON().voice === 'shimmer'),
    action('apply').click()
  ]);
  await page.waitForFunction(() => window.interruptions === 1);
  await page.getByText('云端朗读 · Shimmer · 1.35×', { exact: true }).waitFor();
  assert.deepEqual(await page.evaluate(() => window.playbacks.at(-1)), { rate: 1.35, preservesPitch: true });
  await page.getByLabel('音色', { exact: true }).selectOption('');
  await page.getByLabel('语速', { exact: true }).selectOption('1.2');
  await page.getByText('声音设置', { exact: true }).click();
  await page.getByText('已把 3 项修改应用到草稿。', { exact: true }).first().waitFor();
  assert.deepEqual(valuesForVoiceFields(await inspect()), ['31岁', '70', '37.5']);
  await page.locator('#agentAutoApply').check();
  await Promise.all([
    page.waitForResponse(response => response.url().endsWith('/api/demo/agent/speech') &&
      response.request().postDataJSON().text.startsWith('已应用到草稿')),
    sayAndWait('已应用到草稿')
  ]);
  assert.deepEqual(valuesForVoiceFields(await inspect()), ['31岁', '72', '37.5']);
  assert(await action('apply').isHidden());
  assert.match(speechCalls.join(' '), /共 3 项待复核.*已应用到草稿/);
  assert(speechCalls.includes('已应用到草稿。'));
  assert.doesNotMatch(speechCalls.join(' '), /收到，正在处理/);
  await page.locator('#agentAutoApply').uncheck();
  await sayAndWait('原发性改为已选中');
  await sayAndWait('友好改为已选中');
  assert.match(await page.locator('#agentReviewChanges').innerText(), /一般.*已选中.*未选中/s);
  await sayAndWait('差改为已选中');
  assert.doesNotMatch(await page.locator('#agentReviewChanges').innerText(), /友好/);
  assert.equal(nodes(await inspect())['对工作人员态度 · 一般'].checked, true);
  await page.evaluate(() => window.testVoiceUtterance());
  await page.getByText(manualPrompt, { exact: true }).nth(1).waitFor();
  await page.waitForFunction(() => window.longRepliesStarted === 2);
  await action('apply').click();
  await page.getByText('已把 3 项修改应用到草稿。', { exact: true }).nth(1).waitFor();
  await page.waitForFunction(() => !document.getElementById('agentInput').disabled);
  const checkedNodes = nodes(await inspect());
  assert.equal(checkedNodes['思维内容障碍 · 原发性'].checked, true);
  assert.equal(checkedNodes['对工作人员态度 · 一般'].checked, false);
  assert.equal(checkedNodes['对工作人员态度 · 差'].checked, true);
  await page.evaluate(() => window.testVoiceUtterance());
  await page.waitForFunction(() => window.longRepliesStarted === 3);
  await page.evaluate(() => window.testVoiceUtterance());
  await page.waitForFunction(() => window.interruptions === 3);
  await page.getByText(/已预览主诉改为咳少量黄痰/).waitFor();
  await waitStatus('正在听');
  assert.doesNotMatch(await page.locator('#agentReviewChanges').innerText(), /中等量/);
  await page.waitForFunction(() => window.longRepliesStarted === 4);
  assert(await action('cancel').isEnabled());
  await action('cancel').click();
  await page.waitForFunction(() => window.interruptions === 4);
  await page.waitForFunction(() => !document.getElementById('agentInput').disabled);
  await page.evaluate(() => window.testVoiceUtterance());
  await page.getByText('把现病史改成咳中等量黄痰', { exact: true }).waitFor();
  await page.evaluate(() => window.testVoiceUtterance());
  await page.getByText(/已预览现病史改为咳少量黄痰/).waitFor();
  await waitStatus('正在听');
  await Promise.all([
    page.waitForResponse(response => response.url().endsWith('/api/demo/agent/speech') &&
      response.request().postDataJSON().reviewOutcome && response.request().postDataJSON().text === '已取消这批预览。'),
    action('cancel').click()
  ]);
  await page.waitForFunction(() => !document.getElementById('agentInput').disabled);
  const beforeSilent = modelCalls.length;
  const speechBeforeSilent = speechCalls.length;
  await page.evaluate(() => window.testVoiceUtterance());
  await page.waitForResponse(item => item.url().endsWith('/api/demo/agent/transcribe'));
  await waitStatus('正在听');
  assert.deepEqual(modelCalls.slice(beforeSilent), ['/v1/audio/transcriptions']);
  assert.equal(speechCalls.length, speechBeforeSilent);
  await page.locator('#agentMic').click();
  await waitStatus('语音对话已结束');

  const [choicePage, choiceBox] = (await (await fetch(address + '/api/emr/init')).json()).layout.pages
    .flatMap(item => item.hitBoxes.map(box => [item.pageIndex, box]))
    .find(([, box]) => box.elementId === 'CHK_THOUGHT_SECONDARY');
  const choiceCanvas = page.locator(`canvas[data-page-index="${choicePage}"]`);
  await choiceCanvas.scrollIntoViewIfNeeded();
  const choiceBounds = await choiceCanvas.boundingBox();
  await Promise.all([
    page.waitForResponse(response => response.url().endsWith('/api/emr/hittest')),
    page.mouse.click(choiceBounds.x + choiceBox.x + 3, choiceBounds.y + choiceBox.y + 3)
  ]);
  assert.equal(nodes(await inspect())['思维内容障碍 · 继发性'].checked, true);

  const planResponse = item => item.url().endsWith('/api/demo/agent/plan');
  async function sendText(value) {
    await page.locator('#agentInput').fill(value);
    const [response] = await Promise.all([page.waitForResponse(planResponse), page.locator('#agentSend').click()]);
    return response;
  }

  const currentHeight = nodes(await inspect())['身高(cm)'].text;
  let callCount = modelCalls.length;
  for (let submission = 0; submission < 2; submission++) {
    const response = await sendText('测试额度不足');
    assert.equal(response.status(), 429);
    assert.match((await response.json()).message, /额度不足/);
    await page.getByText(/模型 API 额度不足/).waitFor();
    assert.equal(await page.locator('#agentInput').inputValue(), '测试额度不足');
  }
  assert.equal(modelCalls.length - callCount, 2);
  assert.equal(await page.locator('#agentChat .user').filter({ hasText: '测试额度不足' }).count(), 1);
  assert.doesNotMatch(await page.locator('#agentChat').innerText(), /Provider diagnostics/);
  for (const [command, , explanation] of spendLimitCases) {
    const beforeCall = modelCalls.length;
    const response = await sendText(command);
    assert.equal(response.status(), 429);
    assert.equal(response.headers()['retry-after'], undefined);
    assert((await response.json()).message.includes(explanation));
    assert.equal(modelCalls.length - beforeCall, 1);
  }
  callCount = modelCalls.length;
  const rateLimited = await sendText('测试较长限流');
  assert.equal(rateLimited.status(), 429);
  assert.equal(rateLimited.headers()['retry-after'], '20');
  await page.getByText(/至少 20 秒/).waitFor();
  assert.equal(modelCalls.length - callCount, 1);
  assert.equal(nodes(await inspect())['身高(cm)'].text, currentHeight);
  const retried = await sendText(heightRequest);
  assert.equal(retried.status(), 200);
  await action('apply').waitFor({ state: 'visible' });
  assert.match(await page.locator('#agentReviewChanges').innerText(), /身高.*183.*170/s);
  assert.equal(heightAttempts, 2);
  assert.equal(nodes(await inspect())['身高(cm)'].text, currentHeight);
  await action('apply').click();
  await waitStatus('已应用整批修改');
  assert.equal(nodes(await inspect())['身高(cm)'].text, '170');
  assert.equal(nodes(await inspect())['年龄'].text, '31岁');

  await sendText('为什么主动汇报');
  await page.getByText('请告诉我具体要改哪一项，以及改成什么。', { exact: true }).waitFor();
  assert.doesNotMatch(await page.locator('#agentChat').innerText(), /以下是完整摘要/);
  await Promise.all([
    page.waitForResponse(response => response.url().endsWith('/api/demo/agent/speech') &&
      response.request().postDataJSON().text === '当前年龄是31岁。'),
    sendText('请告诉我当前年龄')
  ]);
  await page.getByText('当前年龄是31岁。', { exact: true }).waitFor();
  await sendText(temperatureHistoryRequest);
  await page.getByText(/已预览入院体温改为37.*高血压史.*5.*无需改动/).waitFor();
  await sendText(pulseRequest);
  await page.getByText(/已预览脉搏改为100.*2 项待复核/).waitFor();
  const twoItemReview = page.url();
  await sendText(pulseRequest);
  await page.getByText('待复核的修改保持原样。' + manualPrompt, { exact: true }).waitFor();
  assert.equal(page.url(), twoItemReview);
  const beforeTypedConfirmation = modelCalls.length;
  await page.locator('#agentInput').fill('OK，这两项都应用。');
  await page.locator('#agentSend').click();
  await page.getByText(manualPrompt, { exact: true }).nth(2).waitFor();
  assert.equal(modelCalls.length, beforeTypedConfirmation);
  assert.equal(page.url(), twoItemReview);
  assert.equal(nodes(await inspect())['脉搏'].text, '98');
  await action('apply').click();
  await waitStatus('已应用整批修改');
  assert.equal(nodes(await inspect())['脉搏'].text, '100');
  await page.locator('#agentAutoApply').check();
  await sendText(hypertensionRequest);
  await page.getByText(/已应用到草稿：高血压病史年限/).waitFor();
  assert.equal(nodes(await inspect())['高血压病史年限（年）'].text, '6');
  assert(await action('apply').isHidden());
  await sendText(hypertensionRequest);
  await page.getByText('草稿已经是这个值，无需改动。', { exact: true }).waitFor();

  const canvas = page.locator('canvas[data-page-index]').first();
  const state = await (await fetch(address + '/api/emr/init')).json();
  const runs = state.layout.pages[0].commands;
  const heading = runs.find(cmd => cmd.kind === 4 && cmd.text === '入 院 记 录') ??
    runs.find(cmd => cmd.kind === 4 && cmd.text?.includes('病历'));
  const run = heading ?? runs.find(cmd => cmd.kind === 4 && cmd.text?.length >= 3);
  assert(run);
  const bounds = await canvas.boundingBox();
  const request = page.waitForResponse(response => response.url().endsWith('/api/emr/select'));
  await page.mouse.move(bounds.x + run.x + 1, bounds.y + run.y + run.height / 2);
  await page.mouse.down();
  await page.mouse.move(bounds.x + run.x + run.width - 1, bounds.y + run.y + run.height / 2, { steps: 5 });
  await page.mouse.up();
  const selected = await (await request).json();
  assert(selected.selectedText);
  for (const [button, cssTag] of [['下划线', 'Underline'], ['删除线', 'Strikeout']]) {
    const [response] = await Promise.all([
      page.waitForResponse(item => item.url().endsWith('/api/emr/command')),
      page.getByRole('button', { name: button, exact: true }).click()
    ]);
    const payload = await response.json();
    assert.equal(payload.commandApplied, true);
    assert.match(payload.xmlPreview, new RegExp('<' + cssTag + '>true</' + cssTag + '>'));
  }
  const [font] = await Promise.all([
    page.waitForResponse(item => item.url().endsWith('/api/emr/command')),
    page.getByLabel('字号').selectOption('18')
  ]);
  assert.match((await font.json()).xmlPreview, /<FontSize>18<\/FontSize>/);

  for (const [label, value, xmlTag] of [
    ['字体', '微软雅黑', 'FontName'], ['文字颜色', '#b91c1c', 'Color'],
    ['背景颜色', '#fef08a', 'BackgroundColor'], ['段落对齐', 'AlignCenter', 'Align']
  ]) {
    const [response] = await Promise.all([
      page.waitForResponse(item => item.url().endsWith('/api/emr/command')),
      page.getByLabel(label, { exact: true }).selectOption(value)
    ]);
    const payload = await response.json();
    assert.equal(payload.commandApplied, true, label);
    assert(payload.xmlPreview.includes(`<${xmlTag}>${value === 'AlignCenter' ? 'Center' : value}</${xmlTag}>`), label);
  }

  await page.getByRole('button', { name: '查找替换', exact: true }).click();
  await page.getByLabel('查找病历').fill('合成示例诊断');
  await page.getByRole('button', { name: '查找下一处' }).click();
  await page.locator('#findResult').getByText(/第 1 处/).waitFor();
  await page.getByLabel('替换为').fill('校验示例诊断');
  await page.getByRole('button', { name: '替换当前', exact: true }).click();
  await page.locator('#findResult').getByText('已替换 1 处', { exact: true }).waitFor();
  await page.getByRole('button', { name: '关闭查找' }).click();

  await tab('插入');
  for (const [label, xmlType] of [['插入表格', 'XTextTable'], ['插入分页符', 'XTextPageBreakElement']]) {
    const [response] = await Promise.all([
      page.waitForResponse(item => item.url().endsWith('/api/emr/command')),
      page.getByRole('button', { name: label, exact: true }).click()
    ]);
    const payload = await response.json();
    assert.equal(payload.commandApplied, true, label);
    assert(payload.xmlPreview.includes(`xsi:type="${xmlType}"`), label);
  }

  const imageData = await page.evaluate(() => {
    const image = document.createElement('canvas');
    image.width = 30;
    image.height = 30;
    const context = image.getContext('2d');
    context.fillStyle = '#ff0000';
    context.fillRect(0, 0, 30, 30);
    return image.toDataURL().split(',')[1];
  });
  const [inserted] = await Promise.all([
    page.waitForResponse(item => item.url().endsWith('/api/emr/insert-image')),
    page.locator('#imagePicker').setInputFiles({
      name: 'synthetic.png', mimeType: 'image/png', buffer: Buffer.from(imageData, 'base64')
    })
  ]);
  const finalState = await inserted.json();
  const imagePage = finalState.layout.pages.find(item => item.commands.some(command => command.kind === 15));
  const image = imagePage.commands.find(command => command.kind === 15);
  await page.waitForFunction(({ pageIndex, x, y }) => {
    const canvas = document.querySelector(`canvas[data-page-index="${pageIndex}"]`);
    const pixel = canvas?.getContext('2d').getImageData((x + 4) * devicePixelRatio, (y + 4) * devicePixelRatio, 1, 1).data;
    return pixel?.[0] === 255 && pixel[1] === 0 && pixel[2] === 0;
  }, image);

  await tab('版式与打印');
  await page.getByRole('button', { name: '打印预览', exact: true }).click();
  await page.getByRole('button', { name: '退出打印预览' }).waitFor();
  await page.getByRole('button', { name: '退出打印预览' }).click();
  await page.getByRole('button', { name: '打印预览', exact: true }).waitFor();
  await page.evaluate(() => { window.print = () => { window.printedPages = document.querySelectorAll('#printPages canvas').length; }; });
  await page.getByRole('button', { name: '打印', exact: true }).click();
  await page.waitForFunction(count => window.printedPages === count, finalState.pageCount);
  assert(await page.locator('#printPages').isHidden());

  await page.getByLabel('横向', { exact: true }).check();
  const [layout] = await Promise.all([
    page.waitForResponse(item => item.url().endsWith('/api/emr/page-settings')),
    page.getByRole('button', { name: '应用纸型和边距' }).click()
  ]);
  assert.equal((await layout.json()).pageSettings.landscape, true);

  for (const [name, pattern] of [
    ['下载 PDF', /^%PDF-1\.4/], ['下载 JSON', /^\{"Type":"DCDocument2022"/], ['下载 RTF 文本', /^\{\\rtf1/]
  ]) {
    await tab('文件');
    const [download] = await Promise.all([page.waitForEvent('download'), page.getByRole('button', { name, exact: true }).click()]);
    const exported = await readFile(await download.path(), 'utf8');
    assert.match(exported.slice(0, 80), pattern, name);
    if (name === '下载 JSON') assert.equal(JSON.parse(exported).PageSettings.Landscape, true);
    if (name === '下载 RTF 文本') assert.match(exported.slice(0, 120), /\\u22995\?/);
  }
  await tab('审阅');
  await page.getByRole('button', { name: '校验病历字段' }).click();
  assert((await page.locator('#editorValidation').innerText()).length > 0);
  await tab('表格');
  await page.getByLabel('操作表格', { exact: true }).selectOption('TABLE_VITAL_SIGNS');
  const [addedRow] = await Promise.all([
    page.waitForResponse(item => item.url().endsWith('/api/emr/table-op')),
    page.getByRole('button', { name: '在表格末尾添加一行' }).click()
  ]);
  assert.match((await addedRow.json()).xmlPreview, /新单元格/);
  await tab('文件');
  page.once('dialog', dialog => dialog.accept());
  await page.getByRole('button', { name: '新建空白文档' }).click();
  await waitStatus('已新建空白文档');
  assert.equal((await inspect()).nodes.length, 0);

  await tab('演示');
  page.once('dialog', dialog => dialog.accept());
  await action('reset').click();
  await waitStatus('已载入合成样例');
  assert.equal(nodes(await inspect())['思维内容障碍 · 原发性'].checked, false);
  assert.equal(nodes(await inspect())['对工作人员态度 · 一般'].checked, true);
  assert.equal(await page.locator('#agentChat .chat-message').count(), 1);
  assert.equal(await readFile(join(drafts, xmlName), 'utf8'), xml);

  await page.getByText('声音设置', { exact: true }).click();
  await page.getByLabel('音色', { exact: true }).selectOption('shimmer');
  await page.getByLabel('语速', { exact: true }).selectOption('1.35');
  await page.getByRole('button', { name: '试听', exact: true }).click();
  await page.waitForFunction(() => window.playbacks.at(-1)?.rate === 1.35);
  assert.equal(await page.evaluate(() => window.playbacks.at(-1).preservesPitch), true);
  await page.reload();
  await page.locator('#agentVoiceSettings').waitFor({ state: 'visible' });
  assert.equal(await page.locator('#agentSpeechVoice').inputValue(), 'shimmer');
  assert.equal(await page.locator('#agentSpeechRate').inputValue(), '1.35');

  assert.deepEqual(errors, []);
  await stop();
  quotaRoot = await mkdtemp(join(tmpdir(), 'chartquill-trial-test-'));
  await start(true, true, quotaRoot);

  function trialCall(path, body, headers = {}) {
    const audio = body instanceof Uint8Array;
    return fetch(address + '/api/demo/agent/' + path, {
      method: 'POST',
      headers: { Origin: address, 'Sec-Fetch-Site': 'same-origin', 'Content-Type': audio ? 'audio/wav' : 'application/json', ...headers },
      body: audio ? body : JSON.stringify(body)
    });
  }
  const testPlan = { text: '测试澄清' };
  for (let turn = 0; turn < 8; turn++) assert.equal((await trialCall('plan', testPlan)).status, 200);
  assert.equal((await trialCall('speech', { text: '单独试听。' })).status, 200);
  const voiceAudio = Buffer.from(speechWav(0.15), 'base64');
  const transcribed = await trialCall('transcribe', voiceAudio);
  assert.equal(transcribed.status, 200);
  const { trialToken } = await transcribed.json();
  const planned = await trialCall('plan', { text: pulseRequest, trialToken });
  assert.equal(planned.status, 200);
  const plannedReview = await planned.json();
  assert.equal(plannedReview.trialToken, trialToken);
  const reviewId = new URL(plannedReview.reviewUrl).searchParams.get('review');
  assert.equal((await trialCall('plan', { text: pulseRequest, trialToken })).status, 409);
  assert.equal((await trialCall('speech', { text: '同一轮朗读。', trialToken })).status, 200);
  assert.equal((await trialCall('speech', { text: '再次朗读。', trialToken })).status, 409);
  const outcome = { text: '已应用到草稿。', trialToken, reviewOutcome: true };
  assert.equal((await trialCall('speech', outcome)).status, 409);
  assert.equal((await trialCall(`../review/${reviewId}/apply`, {})).status, 200);
  assert.equal((await trialCall('speech', outcome)).status, 200);
  assert.equal((await trialCall('speech', outcome)).status, 409);
  const callsAtLimit = [modelCalls.length, speechCalls.length];
  for (const [path, body] of [['plan', testPlan], ['transcribe', voiceAudio], ['speech', { text: '单独试听。' }]]) {
    const denied = await trialCall(path, body, { 'X-Forwarded-For': '203.0.113.23' });
    assert.equal(denied.status, 429);
    assert.deepEqual(await denied.json(), { message: '您的试用次数已达上限。', code: 'trial_limit_reached' });
  }
  assert.deepEqual([modelCalls.length, speechCalls.length], callsAtLimit);
  await stop();
  await start(true, true, quotaRoot);
  assert.equal((await trialCall('plan', testPlan)).status, 429);
  await page.goto(address + '/scenario.html');
  await page.locator('#agentInput').fill(testPlan.text);
  await page.locator('#agentSend').click();
  await page.getByText('您的试用次数已达上限。', { exact: true }).waitFor();
  assert.deepEqual([modelCalls.length, speechCalls.length], callsAtLimit);

  await stop();
  publicRoot = await mkdtemp(join(tmpdir(), 'chartquill-public-demo-test-'));
  const portReservation = createServer();
  await new Promise(done => portReservation.listen(0, '127.0.0.1', done));
  const publicPort = portReservation.address().port;
  await new Promise(done => portReservation.close(done));
  await start(true, true, publicRoot, publicPort);

  function guestRequest(path, { guest, ip = '192.0.2.10', body, origin = `https://127.0.0.1:${publicPort}` } = {}) {
    const headers = { 'X-Forwarded-Proto': 'https', 'X-Forwarded-For': ip };
    if (guest) headers.Cookie = guest;
    if (body) Object.assign(headers, { Origin: origin, 'Sec-Fetch-Site': 'same-origin', 'Content-Type': 'application/json' });
    return fetch(address + path, { headers, method: body ? 'POST' : 'GET', body: body ? JSON.stringify(body) : undefined });
  }

  const visitA = await guestRequest('/scenario.html');
  const visitB = await guestRequest('/');
  assert.equal(visitA.status, 200);
  assert.equal(visitB.status, 200);
  assert.match(visitA.headers.get('set-cookie'), /secure.*httponly|httponly.*secure/i);
  const guestA = visitA.headers.get('set-cookie').split(';')[0];
  const guestB = visitB.headers.get('set-cookie').split(';')[0];
  assert.notEqual(guestA, guestB);
  assert.equal((await guestRequest('/api/emr/init')).status, 409);
  assert.equal((await guestRequest('/mcp', { guest: guestA })).status, 404);
  const plan = await guestRequest('/api/demo/agent/plan', { guest: guestA, body: { text: heightRequest } });
  assert.equal(plan.status, 200);
  const publicReview = new URL((await plan.json()).reviewUrl);
  assert.equal(publicReview.protocol, 'https:');
  const publicReviewPath = '/api/demo/review/' + publicReview.searchParams.get('review');
  assert.equal((await guestRequest(publicReviewPath, { guest: guestB })).status, 409);
  assert.equal((await guestRequest(publicReviewPath + '/apply', { guest: guestA, body: {}, origin: 'https://untrusted.invalid' })).status, 403);
  assert.equal((await guestRequest(publicReviewPath + '/apply', { guest: guestA, body: {} })).status, 200);
  assert.equal((await guestRequest('/api/demo/draft/save', { guest: guestA, body: {} })).status, 200);
  assert.equal((await (await guestRequest('/api/demo/draft', { guest: guestB })).json()).saved, false);
  const otherLayout = await (await guestRequest('/api/emr/init', { guest: guestB })).json();
  assert.equal(otherLayout.inputFields.find(field => field.id === 'FIELD_HEIGHT').text, '172');
  for (let turn = 1; turn < 10; turn++)
    assert.equal((await guestRequest('/api/demo/agent/plan', { guest: guestB, body: testPlan })).status, 200);
  assert.equal((await guestRequest('/api/demo/agent/plan', { guest: guestA, body: testPlan })).status, 429);
  assert.equal((await guestRequest('/api/demo/agent/plan', { guest: guestB, ip: '192.0.2.11', body: testPlan })).status, 200);
  console.log('Verified public visitor isolation, session-only saves, trusted HTTPS proxy, private MCP, and per-IP quota.');
  console.log('Verified voice preferences, interruption, preview/apply, editing, exports, desktop MCP, and persistent ten-turn IP quota.');
} finally {
  await browser?.close();
  await stop();
  if (modelServer) await new Promise(done => modelServer.close(done));
  await rm(contentRoot, { recursive: true, force: true });
  if (quotaRoot) await rm(quotaRoot, { recursive: true, force: true });
  if (publicRoot) await rm(publicRoot, { recursive: true, force: true });
}
