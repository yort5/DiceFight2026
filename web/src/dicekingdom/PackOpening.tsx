// Opening a pack. Until 2026-12-25 it played itself: a wobble, a fade, and
// six thumbnails turning over on a fixed beat, a Super Rare no differently
// from a Common ("still feels a little lackluster", user). Now you open it:
// tap to open the envelope, then the cards slide up out of it one at a time,
// face up and big enough to read, a tap apiece (2026-12-27, user: "instead of
// flipping the cards, could we have them come out of the envelope as they are
// revealed?"). The lucky one is last and the envelope shivers before it comes;
// a Rare or Super Rare comes slowly and lights the room. Then all six, laid out.
//
// Skip goes straight to the six; Quick open does that for every pack.
import { useCallback, useEffect, useMemo, useRef, useState, type CSSProperties } from "react";
import { EnvelopeBack, EnvelopeFront } from "./envelope";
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

// How the cards are laid out: one at a time with a beat before the last
// ("full"), all inside a second ("quick"), or together ("done").
type Pace = "full" | "quick" | "done";

export function OpenedPack({ pulled, cards, pace = "full", onDone }: {
  pulled: PulledCard[];
  cards: Map<string, CardDef>;
  pace?: Pace;
  onDone?: () => void;
}) {
  // A short beat, then laid down one at a time; a tap lays the rest.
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
    // Quick: one sound for the lot, and still the fanfare for a rare one.
    if (pace === "quick" && shown > 1 && rarity !== "SuperRare" && rarity !== "Rare") return;
    playSound("cardSlide");
    if (FANFARE[rarity]) playSound(FANFARE[rarity], 200);
  }, [shown, order, pace]);
  const allUp = shown >= order.length;
  useEffect(() => {
    if (allUp) onDone?.();
  }, [allUp, onDone]);

  return (
    <div
      className={`dk-pack-opened${pace === "done" ? " is-dealt" : ""}`}
      onClick={() => {
        setSealed(false);
        setShown(order.length);
      }}
    >
      {order.map((p, i) => {
        const card = cards.get(p.cardId);
        const up = i < shown;
        return (
          <div key={i} className={`dk-pack-card full dk-rarity-${p.rarity}${up ? " up" : ""}`} aria-hidden={!up}
            style={{ ["--i" as string]: i } as CSSProperties}>
            <FullArtCard card={card} rarity={p.rarity} foil={p.rarity === "Rare" || p.rarity === "SuperRare"}>
              <span className={`dk-pack-owned${p.new ? " new" : ""}`}>{p.new ? "New!" : `×${p.owned}`}</span>
            </FullArtCard>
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
  Uncommon: { colors: ["#5c9a72", "#d5e4c8"], count: 12, reach: 170 },
  Rare: { colors: ["#4f83b0", "#c7d9e8", "#f3e6c8"], count: 34, reach: 260 },
  SuperRare: { colors: ["#d9a02c", "#f3d98a", "#a8321f", "#f3e6c8"], count: 80, reach: 380 },
};

// How long a card takes to come out: a big one makes you wait for it.
const riseMs = (big: boolean) => (big ? 1000 : 460);
// A card shrinking into its square in the row (dkk-leave).
const AWAY_MS = 440;
// The lucky card's held breath - the same whatever it is, so it gives nothing away.
const HOLD_MS = 950;

/**
 * The envelope, and the cards coming out of it. Sealed until `live`; then it
 * drops to the foot of the stage and stays there, the caption and the pack
 * so far on its front, and each card rises from behind that front.
 * `onDone` once the last has been seen and tapped away.
 */
function Reveal({ order, cards, packSet, live, opening, asked, best, onOpen, onDone }: {
  /** null while the server is still dealing. */
  order: PulledCard[] | null;
  cards: Map<string, CardDef>;
  packSet: string;
  live: boolean;
  opening: boolean;
  asked: boolean;
  best: PulledCard["rarity"];
  onOpen: () => void;
  onDone: () => void;
}) {
  const [at, setAt] = useState(0);
  // Each card starts inside ("in"), the last one waits ("hold"), then it's out.
  const [face, setFace] = useState<"in" | "hold" | "up">("in");
  const sparkHost = useRef<HTMLDivElement>(null);
  // The card just put away: it shrinks into its own square in the row
  // (user, 2026-12-27: "a little weird that they just shoot out into nowhere
  // ... Could it shrink down to the smaller square at the bottom").
  const [away, setAway] = useState<{ index: number; to: CSSProperties } | null>(null);
  const cardRef = useRef<HTMLDivElement>(null);
  const trayRef = useRef<HTMLOListElement>(null);
  const finishing = useRef(false);
  // Before this, a tap is the tail of the last one, not a wish to move on.
  const readyAt = useRef(0);
  const pulled = live && order ? order[at] : null;
  const rarity = pulled?.rarity ?? best;
  const last = !!order && at === order.length - 1;
  const big = !!pulled && isBig(pulled.rarity);

  useEffect(() => {
    if (!live) return;
    if (face === "in") {
      // The first waits for the envelope to settle, the rest for the one before to be on its way.
      const timer = window.setTimeout(() => setFace(last ? "hold" : "up"), at === 0 ? 430 : 260);
      return () => window.clearTimeout(timer);
    }
    if (face === "hold") {
      playSound("riser");
      const timer = window.setTimeout(() => setFace("up"), HOLD_MS);
      return () => window.clearTimeout(timer);
    }
    playSound("cardSlide");
    const out = riseMs(big);
    // Lands as the card is all the way out.
    const fanfare = FANFARE[rarity];
    if (fanfare) playSound(fanfare, out * 0.75);
    readyAt.current = performance.now() + (big ? out + 500 : 330);
    const { colors, count, reach } = SPARKS[rarity];
    const timer = window.setTimeout(() => sparks(sparkHost.current, colors, count, reach), out * 0.75);
    return () => window.clearTimeout(timer);
  }, [live, face, at, last, big, rarity]);

  function putAway() {
    const from = cardRef.current?.getBoundingClientRect();
    const slot = trayRef.current?.children[at]?.getBoundingClientRect();
    if (!from || !slot) return;
    setAway({
      index: at,
      to: {
        ["--dx" as string]: `${slot.left + slot.width / 2 - (from.left + from.width / 2)}px`,
        ["--dy" as string]: `${slot.top + slot.height / 2 - (from.top + from.height / 2)}px`,
        ["--s" as string]: String(slot.height / from.height),
      },
    });
  }

  function tap() {
    if (!live) {
      // Not `disabled` meanwhile: that would drop the keyboard's focus.
      if (!asked) onOpen();
      return;
    }
    if (face !== "up" || performance.now() < readyAt.current) return;
    if (finishing.current) return;
    putAway();
    if (last) {
      finishing.current = true;
      window.setTimeout(onDone, AWAY_MS + 140);
    } else {
      setAt(at + 1);
      setFace("in");
    }
  }

  const up = live && face === "up";
  const state = !live ? `is-sealed${opening ? " is-tearing" : ""}${asked ? " is-asked" : ""}` : `is-live is-${face}`;
  const cardFace = (p: PulledCard) => <FullArtCard card={cards.get(p.cardId)} rarity={p.rarity} foil={isBig(p.rarity)} large />;
  return (
    <div className={`dkk-reveal is-${rarity} ${state}${big && up ? " is-big" : ""}`}>
      {big && up && <span className="dkk-flash" aria-hidden="true" />}
      <div className="dkk-reveal-card">
        <span className="dkk-rays" aria-hidden="true" />
        <EnvelopeBack><span className="dkk-beam" /></EnvelopeBack>
        {pulled && away?.index !== at && (
          <div key={at} ref={cardRef} className={`dkk-out is-reveal dk-rarity-${pulled.rarity}${up ? " up" : ""}`} aria-hidden={!up}>
            {cardFace(pulled)}
          </div>
        )}
        {away && order && (
          <div key={`away${away.index}`} className={`dkk-out is-reveal is-leaving dk-rarity-${order[away.index].rarity}`} style={away.to} aria-hidden="true">
            {cardFace(order[away.index])}
          </div>
        )}
        <EnvelopeFront label={packSet} />
        <div ref={sparkHost} className="dkk-sparks" aria-hidden="true" />
      </div>
      <p className={`dkk-caption dk-rarity-${rarity}`} aria-live="polite">
        {up && pulled && (
          <>
            <b>{rarityLabel(pulled.rarity)}{pulled.rarity === "SuperRare" ? "!" : ""}</b>
            <span className={pulled.new ? "is-new" : ""}>
              <span className="dkh-visually-hidden">{cards.get(pulled.cardId)?.name}. </span>
              {pulled.new ? "New to your collection!" : `You have ×${pulled.owned}`}
            </span>
          </>
        )}
      </p>
      <ol ref={trayRef} className="dkk-tray" aria-label="This pack so far" aria-hidden={!live}>
        {(live && order ? order : Array.from({ length: 6 }, () => null)).map((p, i) => {
          const seen = p && (i < at || i === away?.index);
          const Icon = p && CHARACTER_ICONS[p.cardId];
          return (
            <li key={i} className={`${p ? `dk-rarity-${p.rarity}` : ""}${seen ? " is-seen" : ""}${i === at ? " is-now" : ""}${i === away?.index ? " is-landing" : ""}`}>
              {seen ? (
                hasPainting(p.cardId) ? <Painting cardId={p.cardId} crop="icon" alt={cards.get(p.cardId)?.name ?? ""} /> : Icon ? <Icon size={22} /> : null
              ) : (
                <PawIcon size={16} />
              )}
            </li>
          );
        })}
      </ol>
      <button type="button" className="dkk-tap" autoFocus aria-disabled={!live && asked} onClick={tap}
        aria-label={!live ? "Open the envelope" : last ? "See the whole pack" : "Next card"}>
        <span className={up || (!live && !asked) ? "is-on" : ""}>
          {!live ? "Tap to open it" : last ? "Tap to see them all" : "Tap for the next card"}
        </span>
      </button>
    </div>
  );
}

// The string slips off, the flap goes over.
const TEAR_MS = 760;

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
  // Tapped - maybe before the server has answered; it opens once it has.
  const [asked, setAsked] = useState(quick);
  const [torn, setTorn] = useState(false);
  const [seenAll, setSeenAll] = useState(false);
  const [done, setDone] = useState(false);
  const markDone = useCallback(() => setDone(true), []);
  const order = useMemo(() => (pulled ? revealOrder(pulled) : null), [pulled]);
  const tearing = asked && !!pulled && !torn && !skipped;
  const best = pulled?.some((p) => p.rarity === "SuperRare") ? "SuperRare" : pulled?.some((p) => p.rarity === "Rare") ? "Rare" : "Common";

  useEffect(() => playSound("packShow"), []);
  useEffect(() => {
    if (!tearing) return;
    playSound("packTear");
    const timer = window.setTimeout(() => setTorn(true), TEAR_MS);
    return () => {
      window.clearTimeout(timer);
    };
  }, [tearing]);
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
        ) : (
          <Reveal order={order} cards={cards} packSet={packSet} live={stage === "reveal"} opening={tearing} asked={asked} best={best}
            onOpen={() => setAsked(true)} onDone={() => setSeenAll(true)} />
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
