// Opening a pack. Until 2026-12-25 it played itself: a wobble, a fade, and
// six thumbnails turning over on a fixed beat, a Super Rare no differently
// from a Common ("still feels a little lackluster", user). Now you open it:
// tap to tear the foil, then the cards come up one at a time, big enough to
// read, a tap apiece. The lucky one is last and holds its breath before it
// turns; a Rare or Super Rare lights the room. Then all six, laid out.
//
// Skip goes straight to the six; Quick open does that for every pack.
import { useCallback, useEffect, useMemo, useRef, useState, type CSSProperties } from "react";
import { Painting, hasPainting } from "./cardArt";
import { FullArtCard, rarityLabel } from "./FullArtCard";
import { CHARACTER_ICONS } from "./icons";
import { CoinIcon, PawIcon } from "./kingdomArt";
import type { PulledCard, Rarity } from "./player";
import { playSound, type SoundName } from "./sound";
import type { CardDef } from "./types";

const FANFARE: Partial<Record<PulledCard["rarity"], SoundName>> = { Uncommon: "uncommon", Rare: "rare", SuperRare: "superRare" };
const isBig = (rarity: PulledCard["rarity"]) => rarity === ("Rare" satisfies Rarity) || rarity === ("SuperRare" satisfies Rarity);

// The rare slot (5th from the server) turns over last, after the Basic Action.
function revealOrder(pulled: PulledCard[]): PulledCard[] {
  return pulled.length === 6 ? [...pulled.slice(0, 4), pulled[5], pulled[4]] : pulled;
}

const SEALED_MS = 450;

// How the cards turn over: one at a time with a beat before the last
// ("full"), all inside a second ("quick"), or already face up ("done").
type Pace = "full" | "quick" | "done";

export function OpenedPack({ pulled, cards, pace = "full", onDone }: {
  pulled: PulledCard[];
  cards: Map<string, CardDef>;
  pace?: Pace;
  onDone?: () => void;
}) {
  // A short sealed beat, then turned over one at a time; a tap turns the rest.
  const order = useMemo(() => revealOrder(pulled), [pulled]);
  const [shown, setShown] = useState(pace === "done" ? order.length : 0);
  const [sealed, setSealed] = useState(pace === "full" && order.length > 1);
  useEffect(() => {
    if (!sealed) return;
    const timer = window.setTimeout(() => setSealed(false), SEALED_MS);
    return () => window.clearTimeout(timer);
  }, [sealed]);
  useEffect(() => {
    if (sealed || shown >= order.length) return;
    const wait = pace === "quick" ? 80 : shown === order.length - 1 ? 700 : 350;
    const timer = window.setTimeout(() => setShown((n) => n + 1), wait);
    return () => window.clearTimeout(timer);
  }, [sealed, shown, order.length, pace]);
  useEffect(() => {
    if (shown === 0 || pace === "done") return;
    const rarity = order[shown - 1].rarity;
    // Quick: one flip for the lot, and still the fanfare for a rare one.
    if (pace === "quick" && shown > 1 && rarity !== "SuperRare" && rarity !== "Rare") return;
    playSound("cardFlip");
    if (FANFARE[rarity]) playSound(FANFARE[rarity], 200);
  }, [shown, order, pace]);
  const allUp = shown >= order.length;
  useEffect(() => {
    if (allUp) onDone?.();
  }, [allUp, onDone]);

  return (
    <div
      className={`dk-pack-opened${sealed ? " sealed" : ""}`}
      onClick={() => {
        setSealed(false);
        setShown(order.length);
      }}
    >
      {order.map((p, i) => {
        const card = cards.get(p.cardId);
        const up = i < shown;
        return (
          <div key={i} className={`dk-pack-card full dk-rarity-${p.rarity}${up ? " up" : ""}`} aria-hidden={!up}>
            <div className="dk-pack-card-inner">
              <div className="dk-pack-card-back"><PawIcon size={34} /></div>
              <div className="dk-pack-card-front">
                <FullArtCard card={card} rarity={p.rarity} foil={p.rarity === "Rare" || p.rarity === "SuperRare"}>
                  <span className={`dk-pack-owned${p.new ? " new" : ""}`}>{p.new ? "New!" : `×${p.owned}`}</span>
                </FullArtCard>
              </div>
            </div>
          </div>
        );
      })}
    </div>
  );
}

// "Quick open" is remembered on this device.
const QUICK_KEY = "dk-pack-quick";
export function storedQuick(): boolean {
  try {
    return localStorage.getItem(QUICK_KEY) === "1";
  } catch {
    return false;
  }
}

export function storeQuick(next: boolean) {
  try {
    localStorage.setItem(QUICK_KEY, next ? "1" : "0");
  } catch {
    // storage blocked - it lasts as long as the page
  }
}

export function QuickToggle({ quick, setQuick }: { quick: boolean; setQuick: (next: boolean) => void }) {
  return (
    <label className="dkk-quick">
      <input type="checkbox" checked={quick} onChange={(e) => setQuick(e.currentTarget.checked)} />
      <span>
        Quick open <small>- skip the show, about a second</small>
      </span>
    </label>
  );
}

const reduced = () => window.matchMedia("(prefers-reduced-motion: reduce)").matches;

// Sparks thrown out from the middle of `host`; each removes itself.
function sparks(host: HTMLElement | null, colors: string[], count: number, reach: number) {
  if (!host || reduced()) return;
  for (let i = 0; i < count; i++) {
    const spark = document.createElement("i");
    spark.className = "dkk-spark";
    const size = 4 + Math.random() * 7;
    spark.style.width = spark.style.height = `${size}px`;
    spark.style.background = colors[i % colors.length];
    host.appendChild(spark);
    const angle = Math.random() * Math.PI * 2;
    const far = reach * (0.45 + Math.random() * 0.55);
    const x = Math.cos(angle) * far;
    const y = Math.sin(angle) * far;
    const done = () => spark.remove();
    const flight = spark.animate(
      [
        { transform: "translate(-50%, -50%) scale(0.4)", opacity: 1 },
        { transform: `translate(calc(-50% + ${x * 0.85}px), calc(-50% + ${y * 0.85}px)) scale(1) rotate(180deg)`, opacity: 1, offset: 0.55 },
        { transform: `translate(calc(-50% + ${x}px), calc(-50% + ${y + 70}px)) scale(0.2) rotate(320deg)`, opacity: 0 },
      ],
      { duration: 750 + Math.random() * 650, easing: "cubic-bezier(.12,.7,.4,1)" },
    );
    flight.onfinish = done;
    flight.oncancel = done;
  }
}

const SPARKS: Record<PulledCard["rarity"], { colors: string[]; count: number; reach: number }> = {
  Common: { colors: [], count: 0, reach: 0 },
  Basic: { colors: [], count: 0, reach: 0 },
  Uncommon: { colors: ["#7fe0a4", "#d8ffe6"], count: 12, reach: 170 },
  Rare: { colors: ["#6fb6ff", "#d7ecff", "#ffffff"], count: 34, reach: 260 },
  SuperRare: { colors: ["#ffd45f", "#fff3c4", "#ff9d5c", "#ff8ad8", "#8ad0ff"], count: 80, reach: 380 },
};

const FLIP_MS = 420;
// The lucky card's held breath - the same whatever it is, so it gives nothing away.
const HOLD_MS = 950;

/** The cards one at a time. `onDone` once the last has been seen and tapped away. */
function Reveal({ order, cards, onDone }: { order: PulledCard[]; cards: Map<string, CardDef>; onDone: () => void }) {
  const [at, setAt] = useState(0);
  // Each card comes in face down ("in"), the last one waits ("hold"), then it's up.
  const [face, setFace] = useState<"in" | "hold" | "up">("in");
  const sparkHost = useRef<HTMLDivElement>(null);
  // Before this, a tap is the tail of the last one, not a wish to move on.
  const readyAt = useRef(0);
  const pulled = order[at];
  const card = cards.get(pulled.cardId);
  const last = at === order.length - 1;
  const big = isBig(pulled.rarity);

  useEffect(() => {
    if (face === "in") {
      const timer = window.setTimeout(() => setFace(last ? "hold" : "up"), at === 0 ? 380 : 230);
      return () => window.clearTimeout(timer);
    }
    if (face === "hold") {
      playSound("riser");
      const timer = window.setTimeout(() => setFace("up"), HOLD_MS);
      return () => window.clearTimeout(timer);
    }
    playSound("cardFlip");
    const fanfare = FANFARE[pulled.rarity];
    // Lands as the card's face comes round.
    if (fanfare) playSound(fanfare, FLIP_MS / 2);
    readyAt.current = performance.now() + (big ? 1100 : 280);
    const { colors, count, reach } = SPARKS[pulled.rarity];
    const timer = window.setTimeout(() => sparks(sparkHost.current, colors, count, reach), FLIP_MS / 2);
    return () => window.clearTimeout(timer);
  }, [face, at, last, big, pulled.rarity]);

  function next() {
    if (face !== "up" || performance.now() < readyAt.current) return;
    playSound("cardSlide");
    if (last) onDone();
    else {
      setAt(at + 1);
      setFace("in");
    }
  }

  const up = face === "up";
  return (
    <div className={`dkk-reveal is-${pulled.rarity} is-${face}${big && up ? " is-big" : ""}`}>
      {big && up && <span className="dkk-flash" aria-hidden="true" />}
      <div className="dkk-reveal-card">
        <span className="dkk-rays" aria-hidden="true" />
        <div ref={sparkHost} className="dkk-sparks" aria-hidden="true" />
        {/* What's still to come, under this one. */}
        {Array.from({ length: Math.min(3, order.length - 1 - at) }, (_, i) => (
          <span key={i} className="dkk-under" style={{ ["--n" as string]: i + 1 } as CSSProperties} aria-hidden="true" />
        ))}
        <div key={at} className={`dk-pack-card full is-reveal dk-rarity-${pulled.rarity}${up ? " up" : ""}`}>
          <div className="dk-pack-card-inner">
            <div className="dk-pack-card-back"><PawIcon size={84} /></div>
            <div className="dk-pack-card-front">
              <FullArtCard card={card} rarity={pulled.rarity} foil={big} large />
            </div>
          </div>
        </div>
      </div>
      <p className={`dkk-caption dk-rarity-${pulled.rarity}`} aria-live="polite">
        {up && (
          <>
            <b>{rarityLabel(pulled.rarity)}{pulled.rarity === "SuperRare" ? "!" : ""}</b>
            <span className={pulled.new ? "is-new" : ""}>
              <span className="dkh-visually-hidden">{card?.name}. </span>
              {pulled.new ? "New to your collection!" : `You have ×${pulled.owned}`}
            </span>
          </>
        )}
      </p>
      <ol className="dkk-tray" aria-label="This pack so far">
        {order.map((p, i) => {
          const seen = i < at || (i === at && up);
          const Icon = CHARACTER_ICONS[p.cardId];
          return (
            <li key={i} className={`dk-rarity-${p.rarity}${seen ? " is-seen" : ""}${i === at ? " is-now" : ""}`}>
              {seen ? (
                hasPainting(p.cardId) ? <Painting cardId={p.cardId} crop="icon" alt={cards.get(p.cardId)?.name ?? ""} /> : Icon ? <Icon size={22} /> : null
              ) : (
                <PawIcon size={16} />
              )}
            </li>
          );
        })}
      </ol>
      <button type="button" className="dkk-tap" autoFocus onClick={next} aria-label={last ? "See the whole pack" : "Next card"}>
        <span className={up ? "is-on" : ""}>{last ? "Tap to see them all" : "Tap for the next card"}</span>
      </button>
    </div>
  );
}

const TEAR_MS = 780;

// Over the whole screen (2026-11-12, user, on an iPhone SE: "I heard the
// sound effects, but I didn't see the pack being opened. Seems like it
// happened off screen").
export function PackOpening({ pulled, cards, packSet, coins, price, quick, setQuick, onAgain, onClose }: {
  /** null while the server is still dealing. */
  pulled: PulledCard[] | null;
  cards: Map<string, CardDef>;
  packSet: string;
  coins: number;
  price: number;
  quick: boolean;
  setQuick: (next: boolean) => void;
  onAgain: () => void;
  onClose: () => void;
}) {
  // Quick as it was when this pack was opened - ticking the box is for the next one.
  const [fast] = useState(quick);
  const [skipped, setSkipped] = useState(false);
  // Tapped - maybe before the server has answered; it tears once it has.
  const [asked, setAsked] = useState(quick);
  const [torn, setTorn] = useState(false);
  const [seenAll, setSeenAll] = useState(false);
  const [done, setDone] = useState(false);
  const markDone = useCallback(() => setDone(true), []);
  const sparkHost = useRef<HTMLDivElement>(null);
  const order = useMemo(() => (pulled ? revealOrder(pulled) : null), [pulled]);
  const tearing = asked && !!pulled && !torn && !skipped;
  const best = pulled?.some((p) => p.rarity === "SuperRare") ? "SuperRare" : pulled?.some((p) => p.rarity === "Rare") ? "Rare" : "Common";

  useEffect(() => playSound("packShow"), []);
  useEffect(() => {
    if (!tearing) return;
    playSound("packTear");
    const burst = window.setTimeout(() => sparks(sparkHost.current, ["#ffd45f", "#ff9ad0", "#fff8ec"], 30, 240), 300);
    const timer = window.setTimeout(() => setTorn(true), fast ? TEAR_MS * 0.6 : TEAR_MS);
    return () => {
      window.clearTimeout(burst);
      window.clearTimeout(timer);
    };
  }, [tearing, fast]);
  // The page behind stays put.
  useEffect(() => {
    const root = document.documentElement;
    const was = root.style.overflow;
    root.style.overflow = "hidden";
    return () => {
      root.style.overflow = was;
    };
  }, []);
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if (e.key !== "Escape") return;
      if (done) onClose();
      else setSkipped(true);
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [done, onClose]);

  const stage = !pulled || !order ? "pack" : skipped || seenAll || (fast && torn) ? "all" : torn ? "reveal" : "pack";

  return (
    <div className="dkk-opening" role="dialog" aria-modal="true" aria-label={`Opening a ${packSet} pack`}>
      <div className="dkk-opening-top">
        <h2>{packSet} pack</h2>
        <span className="dkp-chip" aria-label={`${coins} coins`}>
          <CoinIcon size={20} />
          {coins}
        </span>
      </div>
      <div className="dkk-opening-stage">
        {stage === "all" && pulled ? (
          <OpenedPack pulled={pulled} cards={cards} pace={skipped || seenAll ? "done" : "quick"} onDone={markDone} />
        ) : stage === "reveal" && order ? (
          <Reveal order={order} cards={cards} onDone={() => setSeenAll(true)} />
        ) : (
          <div className={`dkk-packstage is-${best}${tearing ? " is-tearing" : ""}${asked ? " is-asked" : ""}`}>
            <span className="dkk-beam" aria-hidden="true" />
            <div ref={sparkHost} className="dkk-sparks" aria-hidden="true" />
            <span className="dkk-bigpack" aria-hidden="true">
              <PawIcon size={64} />
              <b>{packSet}</b>
              <i className="dkk-strip" />
            </span>
            <button type="button" className="dkk-tap" autoFocus disabled={asked} onClick={() => setAsked(true)} aria-label="Tear the pack open">
              <span className={asked ? "" : "is-on"}>Tap to tear it open</span>
            </button>
          </div>
        )}
      </div>
      <div className="dkk-opening-foot">
        {done ? (
          <>
            <div className="dkk-opening-go">
              <button type="button" className="btn is-go is-big" autoFocus onClick={onClose}>
                Done
              </button>
              {coins >= price && (
                <button type="button" className="btn is-gold is-big" onClick={onAgain}>
                  Another
                  <span className="dkk-price">
                    <CoinIcon size={18} />
                    {price}
                  </span>
                </button>
              )}
            </div>
            <QuickToggle quick={quick} setQuick={setQuick} />
          </>
        ) : (
          <button type="button" className="btn ghost dkk-skip" disabled={!pulled} onClick={() => setSkipped(true)}>
            Skip
          </button>
        )}
      </div>
    </div>
  );
}
