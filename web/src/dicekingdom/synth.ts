// Sounds made on the spot (2026-12-25, user: the sound effects feel "rather
// simplistic"). The clips in public/dice-kingdom/sounds are short and dry;
// these add what they lack - weight, air, a tail - and are the whole of the
// fanfares, where a clip's unknown key would clash with notes laid over it.
// sound.ts mixes the two and owns the room (reverb) and the limiter.
//
// Everything is scheduled on the context it's given, so a test can render a
// sound offline and measure it (~/.devtools/playwright/sound-render.js).

/** Plays into `out`, starting at `t` seconds on the context's clock. */
export type Recipe = (ctx: BaseAudioContext, out: AudioNode, t: number) => void;

const rand = (a: number, b: number) => a + Math.random() * (b - a);

const noiseBuffers = new WeakMap<BaseAudioContext, AudioBuffer>();
function noiseBuffer(ctx: BaseAudioContext): AudioBuffer {
  let buffer = noiseBuffers.get(ctx);
  if (!buffer) {
    buffer = ctx.createBuffer(1, ctx.sampleRate * 2, ctx.sampleRate);
    const data = buffer.getChannelData(0);
    for (let i = 0; i < data.length; i++) data[i] = Math.random() * 2 - 1;
    noiseBuffers.set(ctx, buffer);
  }
  return buffer;
}

// Up in `attack`, then away to nothing by `dur`.
function envelope(ctx: BaseAudioContext, t: number, attack: number, dur: number, peak: number): GainNode {
  const g = ctx.createGain();
  g.gain.setValueAtTime(0.0001, t);
  g.gain.exponentialRampToValueAtTime(peak, t + attack);
  g.gain.exponentialRampToValueAtTime(0.0001, t + dur);
  return g;
}

/** Filtered noise whose pitch slides from `f0` to `f1`: air, foil, cloth. */
function air(ctx: BaseAudioContext, out: AudioNode, t: number, o: {
  dur: number; f0: number; f1: number; gain: number; attack?: number; q?: number; type?: BiquadFilterType;
}) {
  const src = ctx.createBufferSource();
  src.buffer = noiseBuffer(ctx);
  src.loop = true;
  const filter = ctx.createBiquadFilter();
  filter.type = o.type ?? "bandpass";
  filter.Q.value = o.q ?? 0.9;
  filter.frequency.setValueAtTime(o.f0, t);
  filter.frequency.exponentialRampToValueAtTime(o.f1, t + o.dur);
  src.connect(filter).connect(envelope(ctx, t, o.attack ?? 0.008, o.dur, o.gain)).connect(out);
  src.start(t, rand(0, 1));
  src.stop(t + o.dur + 0.02);
}

function tone(ctx: BaseAudioContext, out: AudioNode, t: number, o: {
  f0: number; f1?: number; dur: number; gain: number; attack?: number; type?: OscillatorType;
}) {
  const osc = ctx.createOscillator();
  osc.type = o.type ?? "sine";
  osc.frequency.setValueAtTime(o.f0, t);
  if (o.f1) osc.frequency.exponentialRampToValueAtTime(o.f1, t + o.dur);
  osc.connect(envelope(ctx, t, o.attack ?? 0.005, o.dur, o.gain)).connect(out);
  osc.start(t);
  osc.stop(t + o.dur + 0.02);
}

/** A low knock you feel more than hear. */
const thump = (ctx: BaseAudioContext, out: AudioNode, t: number, gain: number, f0 = 150, dur = 0.28) =>
  tone(ctx, out, t, { f0, f1: 42, dur, gain, attack: 0.003 });

/** A struck bell: a few inharmonic partials, the high ones dying first. */
function bell(ctx: BaseAudioContext, out: AudioNode, t: number, freq: number, dur: number, gain: number) {
  for (const [ratio, level, life] of [[1, 1, 1], [2, 0.45, 0.7], [3.01, 0.2, 0.45], [5.43, 0.1, 0.22]]) {
    tone(ctx, out, t, { f0: freq * ratio, dur: dur * life, gain: gain * level, attack: 0.004 });
  }
}

/** A soft held chord under a fanfare. */
function pad(ctx: BaseAudioContext, out: AudioNode, t: number, freqs: number[], dur: number, gain: number) {
  const soft = ctx.createBiquadFilter();
  soft.type = "lowpass";
  soft.frequency.value = 1500;
  soft.connect(out);
  for (const f of freqs) {
    tone(ctx, soft, t, { f0: f * 0.997, dur, gain: gain / freqs.length, attack: 0.08, type: "sawtooth" });
    tone(ctx, soft, t, { f0: f * 1.003, dur, gain: gain / freqs.length, attack: 0.08, type: "sawtooth" });
  }
}

/** Foil crackle: many tiny snaps, thinning out. */
function crackle(ctx: BaseAudioContext, out: AudioNode, t: number, dur: number, snaps: number, gain: number) {
  for (let i = 0; i < snaps; i++) {
    const at = t + dur * Math.pow(Math.random(), 1.4);
    air(ctx, out, at, { dur: rand(0.012, 0.04), f0: rand(2500, 7500), f1: rand(2000, 6000), gain: gain * rand(0.3, 1), attack: 0.001, q: 2.5 });
  }
}

/** Glitter: quiet high bells scattered over the tail, on the chord. */
function glitter(ctx: BaseAudioContext, out: AudioNode, t: number, dur: number, count: number, gain: number) {
  const notes = [D6, FS6, A6, D7, FS7];
  for (let i = 0; i < count; i++) {
    bell(ctx, out, t + rand(0, dur), notes[Math.floor(Math.random() * notes.length)], rand(0.25, 0.6), gain * rand(0.4, 1));
  }
}

// Every tune is in D major, so any two that overlap agree.
const D2 = 73.42, D3 = 146.83, A3 = 220, D4 = 293.66, F4 = 349.23, FS4 = 369.99, A4 = 440, BB3 = 233.08, D5 = 587.33, E5 = 659.26,
  FS5 = 739.99, A5 = 880, D6 = 1174.66, FS6 = 1479.98, A6 = 1760, D7 = 2349.32, FS7 = 2959.96;

export const RECIPES = {
  // --- Packs
  packShow: (ctx, out, t) => {
    air(ctx, out, t, { dur: 0.45, f0: 400, f1: 2200, gain: 0.6, attack: 0.2 });
    crackle(ctx, out, t + 0.25, 0.3, 12, 0.6);
  },
  // The rip runs up in pitch as it crosses the foil, then the pack bursts.
  packTear: (ctx, out, t) => {
    crackle(ctx, out, t, 0.34, 26, 0.34);
    air(ctx, out, t, { dur: 0.34, f0: 1400, f1: 6500, gain: 0.4, attack: 0.06, q: 0.7 });
    thump(ctx, out, t + 0.3, 0.75, 170, 0.4);
    air(ctx, out, t + 0.3, { dur: 0.7, f0: 5000, f1: 350, gain: 0.3, attack: 0.01 });
    glitter(ctx, out, t + 0.36, 0.5, 5, 0.05);
  },
  cardFlip: (ctx, out, t) => air(ctx, out, t, { dur: 0.16, f0: 900, f1: 3200, gain: 0.3, attack: 0.05 }),
  cardSlide: (ctx, out, t) => air(ctx, out, t, { dur: 0.2, f0: 2600, f1: 700, gain: 0.6, attack: 0.03 }),
  uncommon: (ctx, out, t) => {
    bell(ctx, out, t, A5, 0.6, 0.26);
    bell(ctx, out, t + 0.09, D6, 0.9, 0.26);
  },
  // Held breath before the lucky card: climbs and swells, and stops short.
  riser: (ctx, out, t) => {
    air(ctx, out, t, { dur: 0.95, f0: 300, f1: 5000, gain: 0.26, attack: 0.88 });
    tone(ctx, out, t, { f0: D3, f1: D4, dur: 0.95, gain: 0.14, attack: 0.86, type: "triangle" });
    for (let i = 0; i < 9; i++) thump(ctx, out, t + 0.9 * Math.sqrt(i / 9), 0.07 + i * 0.02, 110, 0.1);
  },
  rare: (ctx, out, t) => {
    thump(ctx, out, t, 0.5);
    [D5, FS5, A5, D6].forEach((f, i) => bell(ctx, out, t + i * 0.075, f, 0.9, 0.17));
    pad(ctx, out, t, [D4, FS4, A4], 1.1, 0.16);
    glitter(ctx, out, t + 0.3, 0.6, 6, 0.04);
  },
  superRare: (ctx, out, t) => {
    thump(ctx, out, t, 0.95, 190, 0.6);
    tone(ctx, out, t, { f0: D2, dur: 1.4, gain: 0.3 });
    air(ctx, out, t, { dur: 1.3, f0: 7000, f1: 900, gain: 0.22, attack: 0.005, type: "highpass", q: 0.4 });
    [D5, FS5, A5, D6, FS6, A6].forEach((f, i) => bell(ctx, out, t + 0.05 + i * 0.085, f, 1.2, 0.16));
    [D5, A5, D6, FS6].forEach((f) => bell(ctx, out, t + 0.68, f, 1.9, 0.13));
    pad(ctx, out, t, [D3, A3, D4, FS4], 2.4, 0.24);
    glitter(ctx, out, t + 0.7, 1.3, 16, 0.045);
  },
  // --- The board: weight and air under the clips.
  roll: (ctx, out, t) => air(ctx, out, t, { dur: 0.3, f0: 300, f1: 900, gain: 0.1, attack: 0.05 }),
  buy: (ctx, out, t) => {
    bell(ctx, out, t + 0.03, FS6, 0.35, 0.06);
    bell(ctx, out, t + 0.1, A6, 0.45, 0.06);
  },
  field: (ctx, out, t) => thump(ctx, out, t, 0.42, 140, 0.2),
  attack: (ctx, out, t) => {
    air(ctx, out, t, { dur: 0.26, f0: 500, f1: 2800, gain: 0.24, attack: 0.12 });
    thump(ctx, out, t + 0.16, 0.35, 130, 0.22);
  },
  block: (ctx, out, t) => {
    thump(ctx, out, t, 0.4, 210, 0.16);
    tone(ctx, out, t, { f0: 520, f1: 470, dur: 0.22, gain: 0.06, type: "triangle" });
  },
  ko: (ctx, out, t) => {
    thump(ctx, out, t, 0.75, 180, 0.38);
    crackle(ctx, out, t + 0.02, 0.3, 12, 0.2);
    air(ctx, out, t + 0.03, { dur: 0.4, f0: 2600, f1: 260, gain: 0.2 });
  },
  hit: (ctx, out, t) => thump(ctx, out, t, 0.55, 150, 0.3),
  bigHit: (ctx, out, t) => {
    thump(ctx, out, t, 0.95, 200, 0.6);
    tone(ctx, out, t, { f0: 58, f1: 36, dur: 0.8, gain: 0.35 });
    air(ctx, out, t, { dur: 0.6, f0: 1800, f1: 160, gain: 0.32, attack: 0.004 });
  },
  win: (ctx, out, t) => {
    ([[D5, 0], [D5, 0.13], [D5, 0.26], [FS5, 0.39], [E5, 0.62], [FS5, 0.75], [A5, 0.9]] as const)
      .forEach(([f, at]) => bell(ctx, out, t + at, f, 0.7, 0.17));
    pad(ctx, out, t, [D4, FS4, A4], 0.62, 0.2);
    pad(ctx, out, t + 0.9, [D3, D4, FS4, A4], 2, 0.26);
    thump(ctx, out, t, 0.45);
    thump(ctx, out, t + 0.9, 0.8, 180, 0.5);
    glitter(ctx, out, t + 1, 1, 10, 0.045);
  },
  lose: (ctx, out, t) => {
    ([[A4, 0], [F4, 0.24], [D4, 0.48]] as const).forEach(([f, at]) => bell(ctx, out, t + at, f, 1.1, 0.17));
    pad(ctx, out, t + 0.48, [D3, F4 / 2, BB3], 1.5, 0.2);
    thump(ctx, out, t + 0.48, 0.5, 120, 0.5);
  },
} satisfies Record<string, Recipe>;

/** A small wooden room, as an impulse for a ConvolverNode. */
export function roomImpulse(ctx: BaseAudioContext, seconds = 1.3): AudioBuffer {
  const length = Math.floor(ctx.sampleRate * seconds);
  const impulse = ctx.createBuffer(2, length, ctx.sampleRate);
  for (let ch = 0; ch < 2; ch++) {
    const data = impulse.getChannelData(ch);
    let low = 0;
    for (let i = 0; i < length; i++) {
      const at = i / length;
      // Darker as it fades, the way a room is.
      low += (Math.random() * 2 - 1 - low) * (0.75 - 0.55 * at);
      data[i] = low * Math.pow(1 - at, 3.2);
    }
  }
  return impulse;
}

/** Room + limiter in front of `destination`; returns where sounds plug in. */
export function mixer(ctx: BaseAudioContext, destination: AudioNode): AudioNode {
  const input = ctx.createGain();
  const limiter = ctx.createDynamicsCompressor();
  // Only for pile-ups. Any lower or faster and it flattens the knock of a
  // die landing, which is over in 70ms (measured: 0.60 peak down to 0.12).
  limiter.threshold.value = -3;
  limiter.knee.value = 3;
  limiter.ratio.value = 14;
  limiter.attack.value = 0.012;
  limiter.release.value = 0.12;
  const room = ctx.createConvolver();
  room.buffer = roomImpulse(ctx);
  const send = ctx.createGain();
  send.gain.value = 0.22;
  const level = ctx.createGain();
  level.gain.value = 0.9;
  input.connect(limiter);
  input.connect(send).connect(room).connect(limiter);
  limiter.connect(level).connect(destination);
  return input;
}
