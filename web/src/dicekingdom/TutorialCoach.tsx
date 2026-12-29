// The tutorial's guide (2026-12-27): a note in red pencil that says one thing
// at a time and rings what to tap. What to say and do comes with the game
// from the server (src/DiceFight.V2/Data/Tutorial.cs); this turns "field this
// die" into the taps that do it on this page - pick the die, press Field,
// pay - and points at each in turn. Taps anywhere else are ignored, with a
// nudge of the note, so there's no wandering off the path.
import { useEffect, useLayoutEffect, useRef, useState, type RefObject } from "react";
import type { GameState, TutorialStep } from "./types";

interface Aim {
  el: HTMLElement;
  /** The tap itself, in a few words. */
  tap: string;
}

const q = (sel: string) => document.querySelector<HTMLElement>(sel);
const enabled = (el: HTMLElement | null): el is HTMLElement => !!el && !(el as HTMLButtonElement).disabled && el.getClientRects().length > 0;

// The next tap towards what the step wants, read off the page as it is.
function aimAt(step: TutorialStep, game: GameState): Aim | null {
  const die = (id: string) => q(`.dkm-tile[data-fly-id="die:${id}"]`);
  const card = (id: string) => game.dice.find((d) => d.id === id)?.cardId;
  const inStrip = (el: HTMLElement | null) => !!el?.closest(".dkm-attack-strip");
  const button = (tap?: string): Aim | null => {
    const el = q(".dkm-bottom-bar .dkm-primary-btn");
    return enabled(el) ? { el, tap: tap ?? `Tap “${el.querySelector("span")?.textContent}”.` } : null;
  };
  const pay = (): Aim | null => {
    const confirm = q(".dkm-pay-confirm");
    if (enabled(confirm)) return { el: confirm, tap: "Tap to pay." };
    const energy = q(".dkm-pay-sheet .dkm-tile:not(.picked)");
    return enabled(energy) ? { el: energy, tap: "Tap a die to pay with." } : null;
  };
  switch (step.action) {
    case "ClearAndDraw":
    case "Roll":
    case "FinishRoll":
    case "Pass":
    case "CleanUp":
      return button();
    case "Reroll": {
      const el = die(step.dieIds[0]);
      if (el?.classList.contains("picked")) return button();
      return enabled(el) ? { el, tap: "Tap the die." } : null;
    }
    case "Field": {
      if (q(".dkm-pay-sheet")) return pay();
      const el = die(step.dieIds[0]);
      const go = q(".dkm-inspect-action");
      if (el?.classList.contains("picked") && enabled(go)) return { el: go, tap: "Now field it." };
      return enabled(el) ? { el, tap: "Tap the die." } : null;
    }
    case "Purchase": {
      if (q(".dkm-pay-sheet")) return pay();
      const el = q(`.dkm-buy-tile[data-fly-id="card:${card(step.dieIds[0])}"]`);
      const go = q(".dkm-inspect-action");
      if (el?.classList.contains("picked") && enabled(go)) return { el: go, tap: "Now buy it." };
      return enabled(el) ? { el, tap: "Tap the card." } : null;
    }
    case "ResolvePendingChoice": {
      const el = die(step.dieIds[0]);
      if (el?.classList.contains("picked")) return button();
      return enabled(el) ? { el, tap: "Tap it." } : null;
    }
    case "DeclareAttackers": {
      for (const [id, lane] of Object.entries(step.lanes)) {
        const el = die(id);
        if (inStrip(el)) continue;
        if (el?.classList.contains("picked")) {
          const to = q(`[data-lane="${lane}"]`);
          return enabled(to) ? { el: to, tap: "Now tap a lane for it." } : null;
        }
        return enabled(el) ? { el, tap: "Tap an attacker." } : null;
      }
      return button();
    }
    case "DeclareBlockers": {
      for (const { attackerDieId, blockerDieId } of step.blocks) {
        const el = die(blockerDieId);
        if (inStrip(el)) continue;
        if (el?.classList.contains("picked")) {
          const to = die(attackerDieId);
          return enabled(to) ? { el: to, tap: "Now tap the attacker to block it." } : null;
        }
        return enabled(el) ? { el, tap: "Tap your blocker." } : null;
      }
      return button();
    }
    default:
      return null;
  }
}

// What a button's step is about, to be kept in view above the note.
function subjectOf(step: TutorialStep): HTMLElement | null {
  switch (step.action) {
    case "ClearAndDraw":
    case "Roll":
    case "Reroll":
    case "FinishRoll":
      return q(".dkm-fieldmat-plain");
    case "Pass":
    case "DeclareBlockers":
    case "DeclareAttackers":
      return q(".dkm-attack-strip");
    default:
      return null;
  }
}

interface Box { left: number; top: number; width: number; height: number }
const same = (a: Box | null, b: Box | null) =>
  a === b || (!!a && !!b && Math.abs(a.left - b.left) < 1 && Math.abs(a.top - b.top) < 1 && Math.abs(a.width - b.width) < 1 && Math.abs(a.height - b.height) < 1);

// A loop drawn round it by hand: starts and ends past each other at the top.
// Kept on the screen when the thing runs to its edges.
function ringPath(b: Box, pad: number): string {
  const l = Math.max(3, b.left - pad), r = Math.min(window.innerWidth - 3, b.left + b.width + pad);
  const t = b.top - pad, e = Math.min(window.innerHeight - 3, b.top + b.height + pad);
  const c = Math.min(26, (e - t) / 2, (r - l) / 2);
  const m = l + (r - l) * 0.6;
  return `M${m} ${t + 1}L${l + c} ${t + 2}Q${l} ${t + 1} ${l + 1} ${t + c}L${l} ${e - c}Q${l + 1} ${e} ${l + c} ${e - 1}`
    + `L${r - c} ${e}Q${r + 1} ${e - 1} ${r} ${e - c}L${r - 1} ${t + c}Q${r} ${t - 1} ${r - c} ${t - 2}L${l + (r - l) * 0.42} ${t - 4}`;
}

/** The fight a die is in, which the note about it shouldn't cover. */
function surroundings(look: string): HTMLElement | null {
  return lookedAt(look)?.closest<HTMLElement>(".dkm-attack-strip") ?? null;
}

/** Taps the guide always lets through: its own, the menu, a keyword's meaning, the end. */
const ALWAYS = ".dkt-note, .dkt-intro, .screen-menu, .rules-keyword, .keyword-preview, .dk-gameover-backdrop";
const NOTE_ROOM = 150;

// How long the board is left alone after something happens before the note
// speaks up (user, 2026-12-27: "moves a little fast for someone trying to
// follow what's going on"). Longer after a knock-out, damage or a roll.
const SETTLE_MS = 1100;
const LONG_SETTLE_MS = 2200;
const LONG_SETTLE = new Set(["ko", "clawed", "damage", "damage-again", "end", "held", "reroll", "keep", "field"]);

function lookedAt(look: string): HTMLElement | null {
  const [kind, id] = [look.slice(0, look.indexOf(":")), look.slice(look.indexOf(":") + 1)];
  switch (kind) {
    case "die": return q(`.dkm-tile[data-fly-id="die:${id}"]`);
    case "pile": return q(`[data-pile="${id}"]`);
    case "life": return q(`[data-life-side="${id}"]`);
    case "region": return q(`[data-region="${id}"]`);
    default: return null;
  }
}

export function TutorialCoach({ game, busy, holdRef }: {
  game: GameState;
  busy: boolean;
  /** Set while something is being explained, so the opponent waits. */
  holdRef: RefObject<boolean>;
}) {
  const step = game.tutorial;
  const [begun, setBegun] = useState(game.turnNumber !== 1);
  const [aim, setAim] = useState<{ box: Box; tap: string; key: string } | null>(null);
  const [nudge, setNudge] = useState(0);
  const [quiet, setQuiet] = useState(false);
  const el = useRef<HTMLElement | null>(null);
  const tapped = useRef<{ key: string; el: HTMLElement; at: number } | null>(null);
  const aimKey = useRef<string | null>(null);
  aimKey.current = aim?.key ?? null;
  const noteRef = useRef<HTMLDivElement>(null);
  const [noteTop, setNoteTop] = useState<number | null>(null);
  const live = !!step && begun && !game.gameOver;
  // An explanation to read before the step itself.
  const [read, setRead] = useState<string[]>([]);
  const aside = step?.first && !read.includes(step.first.id) ? step.first : null;
  // What's being said now, and when it may be. Going from an explanation to
  // its own step, and the opponent's moves (nothing to do), don't wait.
  const now = aside ? aside.id : (step?.id ?? "");
  const [ready, setReady] = useState<string | null>(null);
  const since = useRef<{ id: string; at: number; wait: number } | null>(null);
  if (since.current?.id !== now || busy) {
    const same = since.current?.id === now;
    const wait = same ? since.current!.wait
      : now === "draw" || (!aside && (!step?.action || read.includes(step.first?.id ?? ""))) ? 0
      : LONG_SETTLE.has(now) ? LONG_SETTLE_MS : SETTLE_MS;
    // The clock starts once the page is done moving things (busy).
    if (!same || ready !== now) since.current = { id: now, at: Date.now(), wait };
  }
  useLayoutEffect(() => {
    holdRef.current = !!aside && live;
    return () => {
      holdRef.current = false;
    };
  }, [aside, live, holdRef]);

  // The page moves under the note (dice fly, cards settle, it scrolls), so
  // look again a few times a second rather than on any one event.
  useEffect(() => {
    if (!live || !step) return;
    let scrolledFor: HTMLElement | null = null;
    let scrolledAt = 0;
    let scrolls = 0;
    const look = () => {
      if (ready !== now && since.current && Date.now() - since.current.at < since.current.wait) {
        el.current = null;
        setAim(null);
        return;
      }
      setReady(now);
      const shown = aside ? lookedAt(aside.look) : null;
      const next = aside ? (shown ? { el: shown, tap: aside.id } : null) : busy ? null : aimAt(step, game);
      // Just tapped: put the pencil away while it happens.
      if (next && tapped.current?.key === `${step.id}|${next.tap}` && tapped.current.el === next.el && Date.now() - tapped.current.at < (step.action === "Roll" || step.action === "Reroll" ? 6000 : 2500)) {
        el.current = null;
        setAim(null);
        setQuiet(true);
        return;
      }
      setQuiet(false);
      el.current = aside ? null : next?.el ?? null;
      if (!next) {
        setAim(null);
        return;
      }
      const r = next.el.getBoundingClientRect();
      const box = { left: r.left, top: r.top, width: r.width, height: r.height };
      const key = `${step.id}|${next.tap}`;
      setAim((old) => (old && old.key === key && same(old.box, box) ? old : { box, tap: next.tap, key }));
      if (scrolledFor !== next.el && next.el.closest(".dkm-bottom-bar")) {
        const subject = subjectOf(step)?.getBoundingClientRect();
        const h = noteRef.current?.offsetHeight ?? 0;
        if (h > 0 && Date.now() - scrolledAt > 900) {
          // Look again after a scroll: the page follows the action on its
          // own too, and one can undo the other. Then leave it be.
          scrolledAt = Date.now();
          if (++scrolls > 3) scrolledFor = next.el;
          if (!subject) return;
          const top = q(".dkm-header")?.getBoundingClientRect().bottom ?? 0;
          const bar = q(".dkm-bottom-bar")?.getBoundingClientRect().top ?? r.top;
          const off = Math.min(subject.bottom - (Math.min(r.top - 30, bar - 8) - h - 10), subject.top - top - 24);
          if (off > 2) window.scrollBy({ top: off, behavior: "smooth" });
        }
      } else if (scrolledFor !== next.el && !next.el.closest(".dkm-sheet")) {
        scrolledFor = next.el;
        const top = q(".dkm-header")?.getBoundingClientRect().bottom ?? 0;
        const bottom = q(".dkm-bottom-bar")?.getBoundingClientRect().top ?? window.innerHeight;
        // Down against the bottom bar, so the note fits above it.
        const fight = aside && surroundings(aside.look)?.getBoundingClientRect();
        const h = noteRef.current?.offsetHeight ?? 0;
        const off = fight ? Math.min(fight.bottom - (bottom - 8 - h - 8), fight.top - top - 6) : r.bottom > bottom - 12 || r.top < top + 12 || (r.top - top < NOTE_ROOM && bottom - r.bottom < NOTE_ROOM)
          ? r.bottom - (bottom - 16) : 0;
        if (Math.abs(off) > 2) window.scrollBy({ top: off, behavior: "smooth" });
      }
    };
    const first = window.setTimeout(look, 250);
    const timer = window.setInterval(look, 160);
    window.addEventListener("scroll", look, { passive: true });
    return () => {
      window.clearTimeout(first);
      window.clearInterval(timer);
      window.removeEventListener("scroll", look);
    };
  }, [live, step, game, busy, aside, now, ready]);

  // Only the ringed thing can be tapped.
  useEffect(() => {
    if (!step || game.gameOver) return;
    const guard = (e: MouseEvent) => {
      const t = e.target;
      if (!(t instanceof Element) || t.closest(ALWAYS)) return;
      if (el.current?.contains(t)) {
        if (aimKey.current) tapped.current = { key: aimKey.current, el: el.current, at: Date.now() };
        return;
      }
      e.preventDefault();
      e.stopPropagation();
      setNudge((n) => n + 1);
    };
    document.addEventListener("click", guard, true);
    document.addEventListener("contextmenu", guard, true);
    return () => {
      document.removeEventListener("click", guard, true);
      document.removeEventListener("contextmenu", guard, true);
    };
  }, [step, game.gameOver]);

  // The note goes above what it points at, or below if there's no room.
  useLayoutEffect(() => {
    const h = noteRef.current?.offsetHeight ?? 0;
    const top = (q(".dkm-header")?.getBoundingClientRect().bottom ?? 0) + 8;
    const bottom = (q(".dkm-bottom-bar")?.getBoundingClientRect().top ?? window.innerHeight) - 8;
    if (!aim) {
      setNoteTop(Math.max(top, bottom - h));
      return;
    }
    // For the button in the bar: clear of the phases above it too.
    const inBar = aim.box.top > (q(".dkm-bottom-bar .dkm-phase-rail")?.getBoundingClientRect().top ?? Infinity);
    // A die among others: clear of the whole tray it's in.
    const tray = (aside && (surroundings(aside.look) ?? q(".dkm-phase-shell .dkm-fieldmat-plain")))?.getBoundingClientRect();
    if (aside?.look.startsWith("die:") && tray && tray.bottom + 6 + h <= bottom) {
      setNoteTop(Math.min(tray.bottom + 14, bottom - h));
      return;
    }
    const above = Math.min(aim.box.top - h - 30, inBar ? bottom - h : Infinity);
    const below = aim.box.top + aim.box.height + 30;
    // No room for the arrow either side: whichever end hides less of it.
    const hidden = (at: number) => Math.max(0, Math.min(at + h, aim.box.top + aim.box.height) - Math.max(at, aim.box.top));
    const low = Math.max(top, bottom - h);
    setNoteTop(above >= top ? above : below + h <= bottom ? below : hidden(top) <= hidden(low) ? top : low);
  }, [aim, step?.say, aside, live, ready]);

  if (!step || game.gameOver) return null;
  if (!begun) {
    return (
      <div className="dkm-overlay-backdrop">
        <div className="dkm-sheet dkt-intro">
          <h2>Learn by playing</h2>
          <p>You're halfway through a game. Your creatures are dice, and they're the ones nearest you. Your opponent's are across the table.</p>
          <p>They have <b>{(game.yourPlayerId === game.playerTwo.id ? game.playerOne : game.playerTwo).life} life</b> left. Bring it to 0 and you win.</p>
          <p className="dkt-hand">I'll point. You play.</p>
          <button type="button" className="dkm-primary-btn" onClick={() => setBegun(true)}><span>Start</span></button>
        </div>
      </div>
    );
  }

  const h = noteRef.current?.offsetHeight ?? 0;
  const pointsDown = !!aim && noteTop !== null && noteTop + h <= aim.box.top;
  const pointsUp = !!aim && noteTop !== null && noteTop >= aim.box.top + aim.box.height;
  const tipX = aim ? aim.box.left + aim.box.width / 2 : 0;
  // In the bar the phases sit right on top: a tight ring, and no arrow across them.
  const inBar = !!aim && aim.box.top > (q(".dkm-bottom-bar .dkm-phase-rail")?.getBoundingClientRect().top ?? Infinity);
  const pad = inBar ? 2 : 7;
  return (
    <div className="dkt" aria-live="polite">
      {aim && (
        <svg className="dkt-marks" aria-hidden="true" key={aim.key}>
          <path className="dkt-ring-under" d={ringPath(aim.box, pad)} />
          <path className="dkt-ring" pathLength={100} d={ringPath(aim.box, pad)} />
          {!inBar && !aside?.look.startsWith("die:") && (pointsDown || pointsUp) && noteTop !== null && (() => {
            const from = pointsDown ? noteTop + h - 2 : noteTop + 2;
            const to = pointsDown ? aim.box.top - pad - 3 : aim.box.top + aim.box.height + pad + 3;
            const s = pointsDown ? 1 : -1;
            const x0 = Math.min(Math.max(tipX + 26, 40), window.innerWidth - 40);
            return (
              <path className="dkt-arrow" d={`M${x0} ${from}Q${x0 - 2} ${(from + to) / 2} ${tipX} ${to}M${tipX - 3} ${to - 11 * s}L${tipX} ${to}L${tipX + 11} ${to - 5 * s}`} />
            );
          })()}
        </svg>
      )}
      <div ref={noteRef} className="dkt-note" style={noteTop === null || (quiet && !aim) || ready !== now ? { visibility: "hidden" } : { top: noteTop }}>
        <div key={nudge} className={nudge ? "dkt-nudge" : undefined}>
          <p>{(aside ?? step).say}</p>
          {aside
            ? <button type="button" className="dkt-ok" onClick={() => setRead((r) => [...r, aside.id])}>Got it</button>
            : aim && <b>{aim.tap}</b>}
        </div>
      </div>
    </div>
  );
}
