import { openVoiceCapture } from './scenario-voice.js';
import { bindEditorTools } from './scenario-tools.js';

const reviewPanel = document.getElementById('agentReview');
const reviewChanges = document.getElementById('agentReviewChanges');
const status = document.getElementById('scenarioStatus');
const reviewToken = new URLSearchParams(window.location.search).get('review');
let reviewPath = reviewToken ? 'review/' + encodeURIComponent(reviewToken) : null;
const chat = document.getElementById('agentChat');
const form = document.getElementById('agentForm');
const input = document.getElementById('agentInput');
const send = document.getElementById('agentSend');
const mic = document.getElementById('agentMic');
const readAloud = document.getElementById('agentReadAloud');
const voiceSettings = document.getElementById('agentVoiceSettings');
const speechVoice = document.getElementById('agentSpeechVoice');
const speechRate = document.getElementById('agentSpeechRate');
const speechPlayback = document.getElementById('agentSpeechPlayback');
const autoApply = document.getElementById('agentAutoApply');
const conversation = [];
let settings = { available: false, voiceAvailable: false };
let voiceSession;
let voiceTurn;
let replySpeech;
let queuedAudio;
let hearing = false;
let activeReview;
let savedDraft;
let busy = false;
let failedMessage;
const applyPrompt = '核对后，请点击“确认应用到草稿”。';
const speechPreferencesKey = 'chartquill-speech-preferences';
try {
  const preferences = JSON.parse(localStorage.getItem(speechPreferencesKey) ?? localStorage.getItem('sunemr-speech-preferences')) ?? {};
  for (const [select, value] of [[speechVoice, preferences.voice], [speechRate, preferences.rate]]) {
    if (Array.from(select.options).some(option => option.value === value)) select.value = value;
  }
} catch { /* 存储受限时，本页内仍可调整。 */ }

async function request(path, method = 'GET', body, mediaType = 'application/json', signal) {
  const response = await fetch('/api/demo/' + path, {
    method, cache: 'no-store', signal,
    headers: body === undefined ? undefined : { 'Content-Type': mediaType },
    body: body === undefined || mediaType !== 'application/json' ? body : JSON.stringify(body)
  });
  if (response.status === 204) return;
  const result = (response.headers.get('Content-Type') || '').includes('application/json') ? await response.json() : {};
  if (!response.ok) {
    const error = new Error(result.message || '工作台请求失败，当前操作未完成。');
    error.status = response.status;
    throw error;
  }
  return result;
}

function showSavedDraft(draft) {
  savedDraft = draft;
  document.getElementById('draftStatus').textContent = draft.savedAt
    ? '最近保存 ' + new Date(draft.savedAt).toLocaleString()
    : settings.publicDemo ? '草稿未保存' : '尚未保存到磁盘';
}

function showReview(preview, trialToken) {
  const cards = preview.changes.map(change => {
    const card = document.createElement('article');
    card.className = 'field-card';
    const title = document.createElement('h5');
    title.className = 'field-name';
    title.textContent = change.name;
    card.append(title);
    for (const [label, text] of [
      ['修改前', change.originalText], ['修改后', change.newText], ['修改说明', change.reason]
    ]) {
      const paragraph = document.createElement('p');
      paragraph.className = 'field-val';
      paragraph.style.whiteSpace = 'pre-wrap';
      const heading = document.createElement('strong');
      heading.textContent = label + ' ';
      paragraph.append(heading, text || '（空）');
      card.append(paragraph);
    }
    return card;
  });
  reviewChanges.replaceChildren(...cards);
  reviewPanel.hidden = false;
  activeReview = { ...preview, trialToken };
}

function closeReview() {
  reviewPanel.hidden = true;
  reviewChanges.replaceChildren();
  const url = new URL(window.location.href);
  url.searchParams.delete('review');
  history.replaceState(null, '', url);
  reviewPath = null;
  activeReview = null;
}

function addMessage(role, text) {
  const message = document.createElement('p');
  message.className = 'chat-message ' + role;
  message.textContent = text;
  chat.append(message);
  chat.scrollTop = chat.scrollHeight;
  return message;
}

function stopReply() {
  if (!replySpeech) return;
  replySpeech.abort();
  replySpeech = null;
  voiceSession?.setPlayback(false);
}

function speakReply(text, { trialToken, audition = false, reviewOutcome = false } = {}) {
  if (!audition && !readAloud.checked) return;
  stopReply();
  const controller = new AbortController();
  replySpeech = controller;
  void speak(text, controller.signal, { trialToken, audition, reviewOutcome }).catch(error => {
    if (audition && !controller.signal.aborted) showSpeechPlayback(error.message || '试听暂时失败，请重试。');
  }).finally(() => {
    if (replySpeech === controller) replySpeech = null;
  });
}

function showSpeechPlayback(text) {
  speechPlayback.textContent = text;
  speechPlayback.hidden = false;
}

async function speak(text, signal, { trialToken, audition, reviewOutcome }) {
  const capture = voiceSession;
  const rate = Number(speechRate.value);
  const voice = speechVoice.value;
  const voiceName = speechVoice.selectedOptions[0].textContent;
  let source = '系统朗读';
  const setPlayback = playing => {
    if (voiceSession === capture && replySpeech?.signal === signal) capture?.setPlayback(playing);
  };
  if (settings.speechAvailable && (trialToken || audition)) {
    try {
      const response = await fetch('/api/demo/agent/speech', {
        method: 'POST', signal, headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ text: text.slice(0, 160), voice, trialToken, reviewOutcome })
      });
      if (!response.ok) {
        const error = await response.json().catch(() => ({}));
        throw new Error(error.message || '暂时无法合成试听语音。');
      }
      const audio = await response.arrayBuffer();
      if (signal.aborted) return;
      setPlayback(true);
      try { await playReplyAudio(audio, rate, signal, () => showSpeechPlayback(`云端朗读 · ${voiceName} · ${rate}×`)); }
      finally { setPlayback(false); }
      return;
    } catch (error) {
      if (signal.aborted) return;
      if (audition) throw error;
      source = '云端朗读暂不可用，已切换到系统朗读';
    }
  }
  if (!window.speechSynthesis) {
    showSpeechPlayback('当前设备无法使用系统朗读。');
    return;
  }
  showSpeechPlayback(`${source} · ${rate}×`);
  setPlayback(true);
  try { await speakWithBrowser(text, rate, signal); }
  finally { setPlayback(false); }
}

async function playReplyAudio(bytes, rate, signal, onPlaying) {
  const source = URL.createObjectURL(new Blob([bytes], { type: 'audio/wav' }));
  const audio = new Audio(source);
  audio.defaultPlaybackRate = rate;
  audio.playbackRate = rate;
  audio.preservesPitch = true;
  let stop;
  try {
    await new Promise((resolve, reject) => {
      stop = () => { audio.pause(); resolve(); };
      signal.addEventListener('abort', stop, { once: true });
      audio.addEventListener('ended', resolve, { once: true });
      audio.addEventListener('error', reject, { once: true });
      audio.addEventListener('playing', onPlaying, { once: true });
      audio.play().catch(reject);
    });
  } finally {
    signal.removeEventListener('abort', stop);
    URL.revokeObjectURL(source);
  }
}

function speakWithBrowser(text, rate, signal) {
  if (!window.speechSynthesis || signal?.aborted) return Promise.resolve();
  const speech = new SpeechSynthesisUtterance(text.slice(0, 220));
  speech.lang = 'zh-CN';
  speech.rate = rate;
  const chinese = speechSynthesis.getVoices().filter(voice => /^zh(?:[-_]|$)/i.test(voice.lang));
  const preferred = chinese.find(voice => /晓晓|晓伊|慧慧|婷婷|小晓|Xiaoxiao|Xiaoyi|Huihui|Ting[- ]?Ting|Female/i.test(voice.name))
    ?? chinese.find(voice => voice.localService && /^zh[-_](?:CN|Hans)/i.test(voice.lang))
    ?? chinese.find(voice => voice.localService) ?? chinese[0];
  if (preferred) speech.voice = preferred;
  return new Promise(resolve => {
    const finish = () => {
      clearTimeout(timeout);
      signal?.removeEventListener('abort', stop);
      resolve();
    };
    const stop = () => { speechSynthesis.cancel(); finish(); };
    const timeout = setTimeout(stop, 16000);
    signal?.addEventListener('abort', stop, { once: true });
    speech.addEventListener('end', finish, { once: true });
    speech.addEventListener('error', finish, { once: true });
    speechSynthesis.speak(speech);
  });
}

function describeChanges(preview, previous) {
  const prior = new Map(previous?.changes.map(change => [change.nodeId, change.newText]));
  const updated = preview.changes.filter(change => prior.get(change.nodeId) !== change.newText);
  return updated.slice(0, 3).map(change =>
    change.name + '改为' + (change.newText.trim().slice(0, 35) || '空白')).join('，');
}

function describeUnchanged(preview) {
  if (!preview.unchanged?.length) return '';
  const fields = preview.unchanged.slice(0, 3)
    .map(field => field.name + '（' + (field.text.trim().slice(0, 35) || '空白') + '）');
  return fields.join('、') + '已符合要求，无需改动。';
}

function isApplyRequest(text) {
  const command = text.normalize('NFKC').replace(/[\s，,。.!！?？、]/gu, '')
    .replace(/^(?:okay|ok|好的|好|可以|嗯|那就|请|帮我|把)+/iu, '');
  return /^(?:确认应用(?:到草稿)?|确认修改|应用(?:到草稿)?|全部应用|都应用|应用(?:这|刚才的?)?(?:一|二|两|三|四|五|六|七|八|\d+)项(?:修改)?|(?:这|刚才的?)?(?:一|二|两|三|四|五|六|七|八|\d+)项(?:修改)?(?:都|一起|全部)?(?:确认)?应用)$/u.test(command);
}

function sameReview(previous, preview) {
  return Boolean(previous && previous.changes.length === preview.changes.length && preview.changes.every(change =>
    previous.changes.some(prior => prior.nodeId === change.nodeId && prior.newText === change.newText && prior.newValue === change.newValue)));
}

async function applyReview() {
  const state = await request(reviewPath + '/apply', 'POST');
  closeReview();
  updateUiFromState(state);
}

function remember(...messages) {
  conversation.push(...messages);
  if (conversation.length > 8) conversation.splice(0, conversation.length - 8);
}

async function askAgent(text, signal, trialToken) {
  if (!text || !settings.available) return;
  if (failedMessage?.text === text) failedMessage.element.remove();
  else addMessage('user', text);
  failedMessage = null;
  if (input.value.trim() === text) input.value = '';
  status.textContent = '正在处理';
  const command = text.trim().replace(/[。！!，,？?]+$/u, '');
  const confirmation = isApplyRequest(text);
  let recorded = false;
  try {
    if (confirmation) {
      const message = activeReview ? applyPrompt : '当前没有待复核的修改。';
      addMessage('assistant', message);
      status.textContent = '';
      speakReply(message, { trialToken });
      return;
    }
    if (command === '取消预览' && activeReview) {
      await actions.cancel();
      return;
    }
    const previous = activeReview;
    const asksForPreview = /(?:不要应用|不要修改|别写入|先看看)/u.test(text) ||
      (/(?:预览|\bpreview\b)/iu.test(text) && !/(?:不用|无需|不要|不必|跳过)\s*预览/u.test(text));
    const directlyApply = autoApply.checked && !previous &&
      !asksForPreview;
    const reply = await request('agent/plan', 'POST', {
      text, history: conversation.slice(-8), pendingReviewToken: previous?.previewToken, trialToken
    }, 'application/json', signal);
    let message = reply.message;
    if (reply.reviewUrl) {
      const url = new URL(reply.reviewUrl);
      const token = url.searchParams.get('review');
      if (url.origin !== window.location.origin || url.pathname !== '/scenario.html' || !/^[a-f0-9]{32}$/.test(token ?? ''))
        throw new Error('复核链接无效，请重新生成预览。');
      const nextPath = 'review/' + token;
      const preview = await request(nextPath, 'GET', undefined, 'application/json', signal);
      if (signal?.aborted) {
        await request(nextPath + '/cancel', 'POST');
        return;
      }
      const unchanged = describeUnchanged(preview);
      if (sameReview(previous, preview)) {
        if (reviewPath !== nextPath) await request(nextPath + '/cancel', 'POST');
        message = (unchanged || '待复核的修改保持原样。') + applyPrompt;
      } else {
        if (reviewPath && reviewPath !== nextPath) await request(reviewPath + '/cancel', 'POST');
        reviewPath = nextPath;
        history.replaceState(null, '', url);
        showReview(preview, reply.trialToken);
        const details = describeChanges(preview, previous);
        if (directlyApply && !signal?.aborted) {
          await applyReview();
          message = '已应用到草稿：' + details + '。' + unchanged + '可用撤销恢复。';
        } else {
          autoApply.checked = false;
          message = (details ? '已预览' + details + '。' : '已调整待复核项目。') + unchanged +
            '共 ' + preview.changes.length + ' 项待复核。' + applyPrompt;
        }
      }
    }
    addMessage('assistant', message);
    remember({ role: 'user', text }, { role: 'assistant', text: message });
    recorded = true;
    status.textContent = '';
    speakReply(message, { trialToken: reply.trialToken });
  } catch (error) {
    if (signal?.aborted) return;
    if (error.status === 409) closeReview();
    if (!input.value.trim()) input.value = text;
    failedMessage = { text, element: addMessage('error', error.message) };
    status.textContent = '';
    speakReply(error.message);
  } finally {
    if (!recorded && signal?.aborted && !confirmation && command !== '取消预览')
      remember({ role: 'user', text });
  }
}

const listeningMessage = '正在听，说完一句会自动发送';

function endVoice(message = '语音对话已结束') {
  stopReply();
  voiceTurn?.abort();
  queuedAudio = null;
  hearing = false;
  voiceSession?.close();
  voiceSession = null;
  status.textContent = message;
  updateControls();
}

async function startVoice() {
  if (!settings.voiceAvailable) return;
  const capture = await openVoiceCapture(audio => {
    if (voiceSession !== capture) return;
    hearing = false;
    queuedAudio = audio;
    drainVoice();
  }, () => {
    if (voiceSession !== capture) return;
    hearing = true;
    queuedAudio = null;
    stopReply();
    voiceTurn?.abort();
    status.textContent = '正在听这句';
  }, () => endVoice('麦克风已断开，请重新开启语音对话'));
  voiceSession = capture;
  capture.listen();
  readAloud.checked = settings.speechAvailable || 'speechSynthesis' in window;
}

function drainVoice() {
  if (busy || !voiceSession || !queuedAudio) return;
  const audio = queuedAudio;
  queuedAudio = null;
  void runVoiceTurn(async signal => {
    status.textContent = '正在转写你的语音';
    try {
      const result = await request('agent/transcribe', 'POST', audio, audio.type, signal);
      if (signal.aborted) return;
      const text = result.text.trim();
      if (!/[\p{L}\p{N}]/u.test(text) || /^(?:\[|【|（|\()?(?:静音|无语音|背景噪音|音乐)(?:\]|】|）|\))?[。.]?$/u.test(text)) return;
      if (/^(?:结束|关闭)语音(?:对话)?[。！!]?$/u.test(text)) endVoice();
      else await askAgent(text, signal, result.trialToken);
    } catch (error) {
      if (signal.aborted) return;
      addMessage('error', error.message);
      speakReply(error.message);
    }
  });
}

async function replaceDocument(action, message) {
  if ((currentState?.modified || activeReview) && !window.confirm('此操作会替换当前未保存的编辑和预览。是否继续？')) return;
  await action();
  if (reviewPath) await request(reviewPath + '/cancel', 'POST');
  closeReview();
  conversation.length = 0;
  failedMessage = null;
  const greeting = chat.firstElementChild;
  if (greeting) chat.replaceChildren(greeting);
  input.value = '';
  status.textContent = message;
}

const actions = {
  reset() { return replaceDocument(resetDemo, '已载入合成样例。'); },
  async save() {
    if (!savedDraft) throw new Error('保存状态尚未加载。');
    if (!reviewPanel.hidden) throw new Error('请先复核或取消当前预览。');
    const saved = await request('draft/save', 'POST', { expectedRevision: savedDraft.revision });
    showSavedDraft(saved);
    updateUiFromState(saved.state);
    status.textContent = settings.publicDemo ? '草稿已在本次会话保存。下载 XML 可保留副本。' : '已将 XML 和修订留痕保存到本机。';
  },
  async open() {
    if ((currentState?.modified || !reviewPanel.hidden) && !window.confirm('确定重开已保存的草稿并丢弃当前未保存的编辑吗？')) return;
    if (!reviewPanel.hidden) await request(reviewPath + '/cancel', 'POST');
    const saved = await request('draft/open', 'POST');
    showSavedDraft(saved);
    closeReview();
    updateUiFromState(saved.state);
    status.textContent = '已打开最近保存的草稿。';
  },
  async apply() {
    if (reviewPanel.hidden) return;
    const { changes, trialToken } = activeReview;
    await applyReview();
    status.textContent = '已应用整批修改。可用编辑器的撤销操作恢复整批。';
    if (readAloud.checked) {
      const message = '已把 ' + changes.length + ' 项修改应用到草稿。';
      addMessage('assistant', message);
      speakReply(message, { trialToken, reviewOutcome: true });
    }
  },
  async cancel() {
    if (reviewPanel.hidden) return;
    const { trialToken } = activeReview;
    await request(reviewPath + '/cancel', 'POST');
    closeReview();
    status.textContent = '已取消预览。';
    if (readAloud.checked) {
      const message = '已取消这批预览。';
      addMessage('assistant', message);
      speakReply(message, { trialToken, reviewOutcome: true });
    }
  },
  download() {
    const xml = currentState?.xmlPreview;
    if (!xml) throw new Error('病历尚未加载。');
    const url = URL.createObjectURL(new Blob([xml], { type: 'application/xml;charset=utf-8' }));
    const link = document.createElement('a');
    link.href = url;
    link.download = 'synthetic-demo.xml';
    link.click();
    setTimeout(() => URL.revokeObjectURL(url), 1000);
  }
};

async function run(action) {
  if (busy) return;
  stopReply();
  busy = true;
  updateControls();
  try { await action(); }
  catch (error) { status.textContent = error.message; }
  finally {
    busy = false;
    if (voiceSession) status.textContent = hearing ? '正在听这句' : listeningMessage;
    updateControls();
    drainVoice();
  }
}

function runVoiceTurn(action) {
  return run(async () => {
    const controller = new AbortController();
    voiceTurn = controller;
    try { await action(controller.signal); }
    finally { voiceTurn = null; }
  });
}

function updateControls() {
  for (const button of document.querySelectorAll('[data-scenario-action]')) button.disabled = busy;
  for (const button of document.querySelectorAll('[data-editor-tool], #paperSettings button[type="submit"]')) button.disabled = busy;
  input.disabled = busy || !settings.available;
  autoApply.disabled = input.disabled || !!activeReview;
  send.disabled = input.disabled;
  mic.disabled = !voiceSession && (busy || !settings.voiceAvailable);
  mic.textContent = voiceSession ? '结束语音对话' : '开启语音对话';
  mic.setAttribute('aria-pressed', String(!!voiceSession));
}

bindEditorTools({
  getState: () => currentState,
  updateState: updateUiFromState,
  setZoom: zoom => {
    currentZoom = zoom;
    if (currentState) updateUiFromState(currentState);
  },
  newDocument: () => replaceDocument(async () => updateUiFromState(await request('draft/new', 'POST')), '已新建空白文档。'),
  run
});

document.addEventListener('click', event => {
  const action = event.target.closest('[data-scenario-action]')?.dataset.scenarioAction;
  if (action) run(actions[action]);
});
form.addEventListener('submit', event => {
  event.preventDefault();
  if (voiceSession) runVoiceTurn(signal => askAgent(input.value.trim(), signal));
  else run(() => askAgent(input.value.trim()));
});
input.addEventListener('keydown', event => {
  if (event.key === 'Enter' && !event.shiftKey && !event.isComposing) {
    event.preventDefault();
    if (!send.disabled) form.requestSubmit();
  }
});
mic.addEventListener('click', () => {
  if (voiceSession) endVoice();
  else run(startVoice);
});
readAloud.addEventListener('change', () => { if (!readAloud.checked) stopReply(); });
for (const select of [speechVoice, speechRate]) select.addEventListener('change', () => {
  stopReply();
  speechPlayback.hidden = true;
  try { localStorage.setItem(speechPreferencesKey, JSON.stringify({ voice: speechVoice.value, rate: speechRate.value })); }
  catch { /* 存储受限时，本页内仍可调整。 */ }
});
document.getElementById('agentSpeechSample').addEventListener('click', () => {
  status.textContent = '';
  speakReply('预览已经生成。请核对修改内容，再确认应用到草稿。', { audition: true });
});
window.addEventListener('pagehide', () => endVoice());
window.addEventListener('beforeunload', event => {
  if (currentState?.modified) { event.preventDefault(); event.returnValue = ''; }
});
run(async () => {
  showSavedDraft(await request('draft'));
  if (reviewPath) {
    try { showReview(await request(reviewPath)); }
    catch (error) { closeReview(); status.textContent = error.message; }
  }
  try { settings = await request('agent/status'); }
  catch { /* 未启用 MCP 的编辑器仍可手动使用。 */ }
  if (settings.publicDemo && savedDraft) showSavedDraft(savedDraft);
  document.getElementById('agentReadAloudLabel').hidden = !settings.speechAvailable && !('speechSynthesis' in window);
  voiceSettings.hidden = document.getElementById('agentReadAloudLabel').hidden;
  document.getElementById('agentSpeechVoiceLabel').hidden = !settings.speechAvailable;
  document.getElementById('agentConnection').textContent = settings.available ? '服务端模型已配置' : '服务端模型待配置';
  document.getElementById('agentSetup').hidden = settings.voiceAvailable;
  document.getElementById('agentSetupMessage').textContent = settings.available
    ? settings.publicDemo && !window.isSecureContext ? '文字助手可用。请使用 HTTPS 地址开启麦克风。' : '文字助手可用。启用麦克风需要配置语音转写模型。'
    : settings.publicDemo ? '演示管理员配置模型后可使用 AI 助手。' : (settings.configurationIssue || '此工作台尚未加载模型 API 配置。');
  document.getElementById('agentSetupCommand').hidden = settings.available || settings.publicDemo;
  mic.title = settings.voiceAvailable ? '停顿后自动发送，回复时可以直接插话' : '需要在服务端配置语音模型';
});
