// Audio worklet for live transcription: turns microphone audio into 16 kHz, 16-bit mono PCM
// and posts it in ~100 ms chunks (ArrayBuffers of little-endian Int16 samples).
// Kept in step with PcmDownsampler in src/app/features/conversation/state/pcm-microphone.ts,
// which does the same on the main thread where AudioWorklet is missing.

class PcmCaptureProcessor extends AudioWorkletProcessor {
  constructor(options) {
    super();
    const { targetSampleRate, chunkSamples } = options.processorOptions;
    // `sampleRate` is the context's rate, a global in the worklet scope.
    this.ratio = sampleRate / targetSampleRate;
    this.chunkSamples = chunkSamples;
    this.chunk = new Int16Array(chunkSamples);
    this.filled = 0;
    this.position = 0;
    this.sum = 0;
    this.count = 0;
  }

  process(inputs) {
    const samples = inputs[0] && inputs[0][0];
    if (samples) {
      for (let i = 0; i < samples.length; i++) {
        // Averages each output sample's share of input samples: a simple low-pass that keeps
        // speech clear and stops higher frequencies folding back in.
        this.sum += samples[i];
        this.count++;
        this.position++;
        if (this.position >= this.ratio) {
          this.position -= this.ratio;
          const value = Math.max(-1, Math.min(1, this.sum / this.count));
          this.chunk[this.filled++] = value < 0 ? value * 0x8000 : value * 0x7fff;
          this.sum = 0;
          this.count = 0;

          if (this.filled === this.chunkSamples) {
            this.port.postMessage(this.chunk.buffer, [this.chunk.buffer]);
            this.chunk = new Int16Array(this.chunkSamples);
            this.filled = 0;
          }
        }
      }
    }

    // Keep running even while the input is silent or briefly missing.
    return true;
  }
}

registerProcessor('pcm-capture', PcmCaptureProcessor);
