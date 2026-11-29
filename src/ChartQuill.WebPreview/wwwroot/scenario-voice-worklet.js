class ScenarioVoiceProcessor extends AudioWorkletProcessor {
  constructor() {
    super();
    this.listening = false;
    this.noise = 0.004;
    this.calibrating = Math.ceil(sampleRate * 0.24);
    this.playback = false;
    this.reset();
    this.port.onmessage = event => {
      if (event.data === 'listen') this.listening = true;
      else this.playback = event.data === 'playback';
    };
  }

  reset() {
    this.lead = [];
    this.leadSamples = 0;
    this.utterance = null;
    this.samples = 0;
    this.voiced = 0;
    this.silence = 0;
    this.reported = false;
  }

  process(inputs) {
    const audio = inputs[0]?.[0];
    if (!this.listening || !audio?.length) return true;

    let energy = 0;
    const pcm = new Int16Array(audio.length);
    for (let i = 0; i < audio.length; i++) {
      const value = Math.max(-1, Math.min(1, audio[i]));
      energy += value * value;
      pcm[i] = value * (value < 0 ? 32768 : 32767);
    }
    const rms = Math.sqrt(energy / audio.length);
    if (this.calibrating > 0) {
      this.noise = this.noise * 0.9 + Math.min(rms, 0.03) * 0.1;
      this.calibrating -= pcm.length;
      return true;
    }
    const voiced = rms >= Math.max(this.playback ? 0.025 : 0.012, this.noise * (this.playback ? 5 : 3));

    if (!this.utterance && !voiced) {
      if (!this.playback) this.noise = this.noise * 0.98 + rms * 0.02;
      this.lead.push(pcm);
      this.leadSamples += pcm.length;
      while (this.leadSamples > sampleRate * 0.24)
        this.leadSamples -= this.lead.shift().length;
      return true;
    }
    if (!this.utterance) {
      this.utterance = this.lead;
      this.samples = this.leadSamples;
    }
    this.utterance.push(pcm);
    this.samples += pcm.length;
    if (voiced) {
      this.voiced += pcm.length;
      this.silence = 0;
    } else this.silence += pcm.length;

    if (!this.reported && this.voiced >= sampleRate * 0.16) {
      this.reported = true;
      this.port.postMessage({ type: 'speaking' });
    }
    const trailingSilence = this.reported ? 0.78 : 0.25;
    if (this.silence < sampleRate * trailingSilence && this.samples < sampleRate * 30) return true;
    if (this.reported) {
      const samples = new Int16Array(this.samples);
      let offset = 0;
      for (const frame of this.utterance) {
        samples.set(frame, offset);
        offset += frame.length;
      }
      this.port.postMessage({ type: 'utterance', samples, sampleRate }, [samples.buffer]);
    }
    this.reset();
    return true;
  }
}

registerProcessor('scenario-voice', ScenarioVoiceProcessor);
