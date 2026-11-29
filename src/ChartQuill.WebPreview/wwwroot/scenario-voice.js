function wavAudio(samples, sampleRate) {
  const bytes = new ArrayBuffer(44 + samples.byteLength);
  const view = new DataView(bytes);
  const tag = (offset, text) => {
    for (let i = 0; i < text.length; i++) view.setUint8(offset + i, text.charCodeAt(i));
  };
  tag(0, 'RIFF');
  view.setUint32(4, bytes.byteLength - 8, true);
  tag(8, 'WAVE');
  tag(12, 'fmt ');
  view.setUint32(16, 16, true);
  view.setUint16(20, 1, true);
  view.setUint16(22, 1, true);
  view.setUint32(24, sampleRate, true);
  view.setUint32(28, sampleRate * 2, true);
  view.setUint16(32, 2, true);
  view.setUint16(34, 16, true);
  tag(36, 'data');
  view.setUint32(40, samples.byteLength, true);
  for (let i = 0; i < samples.length; i++) view.setInt16(44 + i * 2, samples[i], true);
  return new Blob([bytes], { type: 'audio/wav' });
}

export async function openVoiceCapture(onUtterance, onActivity, onEnded) {
  if (!navigator.mediaDevices?.getUserMedia || !window.AudioContext || !window.AudioWorkletNode)
    throw new Error('当前浏览器无法开启连续语音，请用 Chrome 或 Edge 打开本机工作台。');
  const context = new AudioContext({ sampleRate: 16000 });
  let stream;
  try {
    await context.resume();
    try {
      stream = await navigator.mediaDevices.getUserMedia({
        audio: { echoCancellation: true, noiseSuppression: true, channelCount: 1 }
      });
    } catch {
      throw new Error('无法访问麦克风，请检查浏览器权限和录音设备。');
    }
    await context.audioWorklet.addModule('./scenario-voice-worklet.js');
    const processor = new AudioWorkletNode(context, 'scenario-voice', { channelCount: 1, channelCountMode: 'explicit' });
    const abort = new AbortController();
    const source = context.createMediaStreamSource(stream);
    source.connect(processor).connect(context.destination);
    processor.port.onmessage = ({ data }) => {
      if (abort.signal.aborted) return;
      if (data.type === 'utterance') onUtterance(wavAudio(data.samples, data.sampleRate));
      else onActivity(data.type === 'speaking');
    };
    for (const track of stream.getAudioTracks())
      track.addEventListener('ended', onEnded, { once: true, signal: abort.signal });

    return {
      listen() { processor.port.postMessage('listen'); },
      setPlayback(playing) { processor.port.postMessage(playing ? 'playback' : 'quiet'); },
      close() {
        abort.abort();
        processor.port.close();
        source.disconnect();
        processor.disconnect();
        stream.getTracks().forEach(track => track.stop());
        void context.close();
      }
    };
  } catch (error) {
    stream?.getTracks().forEach(track => track.stop());
    void context.close();
    throw error;
  }
}
