const notes = [880, 660, 880];
const noteSeconds = 0.25;
const loudness = 0.4;

export class Bell {
  private context: AudioContext | undefined;

  get isReady() {
    return this.context?.state === "running";
  }

  async prepare() {
    this.context ??= new AudioContext();
    await this.context.resume();
    return this.isReady;
  }

  ring() {
    if (!this.context || !this.isReady) {
      return false;
    }

    const { context } = this;
    const volume = context.createGain();
    volume.gain.value = loudness;
    volume.connect(context.destination);
    notes.forEach((note, index) => {
      const tone = context.createOscillator();
      const start = context.currentTime + index * noteSeconds;
      tone.frequency.value = note;
      tone.connect(volume);
      tone.start(start);
      tone.stop(start + noteSeconds);
    });
    return true;
  }
}

export const bell = new Bell();
