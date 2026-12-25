import { useCallback, useEffect, useRef, useState } from "react";
import type { CubeSpin, HeldFace, TumbleTrack } from "./DieCube";
import type { CubeFace } from "./dieFaces";
import { dice3d, preloadDice3d, thrownDice } from "./dice3dSetting";
import { playSound } from "./sound";

// The roll: real CSS keyframe tumbles, not transitions between computed
// poses. Motion refresh (2026-09-16), ported from design_handoff_dice_
// kingdom_mobile/ANIMATIONS.md - a spec Claude Design produced for this
// exact hook's roll/re-roll animation. Replaces the previous flight/
// settle two-transition fake (a real physics-free hack that worked but
// never looked like a genuine tumble) with the spec's four named CSS
// keyframe tracks (dicekingdom.css's dkTumbleA-D) - DieCube.tsx just
// picks one per die and lets the browser run it; this hook's whole job
// is choosing which track, how long, and how staggered, then clearing
// the spin once it's done (see DieCube.tsx/dieFaces.ts for why every
// track can be cleared without a "let it finish landing" dance: they all
// start and end at a whole multiple of 360°, so a die that's mid-flight
// when its `spin` entry disappears was already back at a flat, correct-
// looking rest pose at that exact moment).

const STAGGER_MS = 70;
const TUMBLE_MS = 900;
const TUMBLE_MS_REDUCED = 320;
const TUMBLE_TRACK_COUNT = 4;

// Direct feedback (2026-09-05): a die spinning down to a lower energy
// face after a partial spend "shouldn't look the same as an actual
// randomized roll" - no toss-up, no multi-360 tumble, no random tilt,
// just a single direct turn from its current face to the new one.
// ANIMATIONS.md doesn't cover this case (scoped to roll/re-roll and zone
// moves) - kept as its own, simpler mechanism; see DieCube.tsx's own
// remarks on why a transition (not a keyframe track) is safe here.
const SPIN_MS = 380;

function reducedMotionPreferred(): boolean {
  return window.matchMedia?.("(prefers-reduced-motion: reduce)").matches ?? false;
}

export interface RollTarget {
  dieId: string;
  /** Kept for caller compatibility (../DiceKingdomPage.tsx/DiceKingdomMobilePage.tsx
   *  both already compute this from facesFor() to detect a changed face) -
   *  unused by this hook itself now. The tumble tracks spin and land flat
   *  regardless of which face is landed on; see dieFaces.ts's remarks on
   *  why rotation no longer needs to target a specific face at all. */
  faceIndex: number;
  /** What the die showed before this roll - kept on screen until the
   *  tumble is well under way (see DieCube's HeldFace). */
  held?: HeldFace;
  /** For the 3D throw (dice3d/roll3d.ts): the die's six sides, [0] the
   *  rolled one (facesFor), its live energy, and whose it is. */
  faces?: CubeFace[];
  energy?: { type: string; amount: number };
  /** The die's own energy type (dieEnergyType). */
  type?: string;
  mine?: boolean;
}

// How far into the tumble the landed face appears: late enough that the
// die is visibly in the air, early enough to read while it settles.
const REVEAL_FRACTION = 0.3;

export function useDiceRoll() {
  const [spins, setSpins] = useState<Record<string, CubeSpin>>({});
  const [offsets, setOffsets] = useState<Record<string, number>>({});
  // Mirrors `offsets` synchronously so spinTo can read the CURRENT
  // accumulated angle without depending on React's functional-updater
  // timing (spinTo's own closure is stale - useCallback(..., []) - so it
  // can't just read the `offsets` state variable directly either).
  const offsetsRef = useRef<Record<string, number>>({});
  // Each die owns its animation timer. A face-turn must never cancel an
  // unrelated roll's cleanup (which previously left dice rolling forever).
  const timers = useRef<Map<string, number>>(new Map());
  // A monotonic counter, not Date.now() - guarantees every generation is
  // unique even if two rolls somehow land in the same millisecond, which
  // wall-clock time can't promise.
  const generationRef = useRef(0);

  useEffect(() => () => {
    for (const timer of timers.current.values()) clearTimeout(timer);
    timers.current.clear();
  }, []);

  // The 3D code loads in the background as soon as a board is up.
  useEffect(() => preloadDice3d(), []);

  const finishAfter = (dieId: string, spin: CubeSpin, delayMs: number) => {
    const previousTimer = timers.current.get(dieId);
    if (previousTimer !== undefined) clearTimeout(previousTimer);
    const timer = window.setTimeout(() => {
      timers.current.delete(dieId);
      setSpins((current) => {
        // A newer motion may have superseded this one.
        if (current[dieId] !== spin) return current;
        const next = { ...current };
        delete next[dieId];
        return next;
      });
    }, delayMs);
    timers.current.set(dieId, timer);
  };

  // The CSS tumble, in place on each tile.
  const tumble = useCallback((targets: RollTarget[]) => {
    const reduced = reducedMotionPreferred();
    const duration = reduced ? TUMBLE_MS_REDUCED : TUMBLE_MS;

    const next: Record<string, CubeSpin> = {};
    targets.forEach((target, i) => {
      generationRef.current += 1;
      next[target.dieId] = {
        kind: "tumble",
        track: Math.floor(Math.random() * TUMBLE_TRACK_COUNT) as TumbleTrack,
        durationMs: duration,
        delayMs: reduced ? 0 : i * STAGGER_MS,
        reduced,
        // Forces DieCube's .die-cube span to remount (React `key`) so
        // the CSS animation restarts cleanly even on a die that's rolled
        // again before its previous tumble finished - ANIMATIONS.md §3's
        // own retriggering note.
        generation: generationRef.current,
        held: target.held,
        revealAtMs: (reduced ? 0 : i * STAGGER_MS) + duration * REVEAL_FRACTION,
      };
    });

    setSpins((current) => ({ ...current, ...next }));
    targets.forEach((target, i) => {
      finishAfter(target.dieId, next[target.dieId], duration + (reduced ? 0 : i * STAGGER_MS));
    });
  }, []);

  const launch = useCallback((targets: RollTarget[]) => {
    if (targets.length === 0) return;
    playSound(targets.length > 1 ? "roll" : "reroll");
    const three = dice3d();
    if (!three || !targets.every((t) => t.faces)) {
      tumble(targets);
      return;
    }
    // Thrown across the screen in 3D; each tile waits empty ("away") until
    // its die lands on it.
    const away: Record<string, CubeSpin> = {};
    for (const target of targets) {
      away[target.dieId] = { kind: "away" };
      thrownDice.add(target.dieId);
      const timer = timers.current.get(target.dieId);
      if (timer !== undefined) clearTimeout(timer);
    }
    setSpins((current) => ({ ...current, ...away }));
    const home = (dieId: string) => {
      thrownDice.delete(dieId);
      setSpins((current) => {
        if (current[dieId] !== away[dieId]) return current;
        const next = { ...current };
        delete next[dieId];
        return next;
      });
    };
    three
      .roll3d(targets.map((t) => ({ id: t.dieId, faces: t.faces!, energy: t.energy, mine: t.mine ?? true, type: t.type })), home)
      .catch((error) => {
        // No WebGL after all, or a lost context: the tumble instead.
        console.warn("3D dice unavailable, using the 2D roll:", error);
        targets.forEach((t) => home(t.dieId));
        tumble(targets);
      });
  }, [tumble]);

  const spinTo = useCallback((targets: RollTarget[]) => {
    if (targets.length === 0) return;
    // Unlike launch(), this doesn't fall back to a shorter real spin in
    // reduced-motion mode - ANIMATIONS.md doesn't specify one for this
    // (spec-uncovered) case, and the twist is subtle enough already that
    // skipping it entirely (same as before this pass) is a reasonable
    // read of "reduce motion".
    if (reducedMotionPreferred()) return;

    const nextSpins: Record<string, CubeSpin> = {};
    const patch: Record<string, number> = {};
    for (const target of targets) {
      // Always a full +360 turn (never a bare 180) so it also always
      // lands back at a net-identical rotation, same "terminal" property
      // the tumble tracks have - see DieCube.tsx's own remarks.
      const toDeg = (offsetsRef.current[target.dieId] ?? 0) + 360;
      patch[target.dieId] = toDeg;
      nextSpins[target.dieId] = { kind: "flip", toDeg, durationMs: SPIN_MS };
    }
    offsetsRef.current = { ...offsetsRef.current, ...patch };
    setOffsets(offsetsRef.current);
    setSpins((current) => ({ ...current, ...nextSpins }));

    targets.forEach((target) => finishAfter(target.dieId, nextSpins[target.dieId], SPIN_MS));
  }, []);

  const rolling = Object.values(spins).some((spin) => spin.kind === "tumble" || spin.kind === "away");
  return { spins, offsets, rolling, launch, spinTo };
}
