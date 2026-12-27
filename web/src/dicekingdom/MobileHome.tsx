// The mobile launch page (2026-11-10, user: "the home page leaves much to
// be desired. Can we re-imagine the launch page to be more engaging,
// eye-catching?"). It used to be a form: a paragraph of instructions, a row
// of text links, a "Play vs Computer" checkbox and two columns of Champion
// buttons. Now it's a lobby in two steps:
//
//   MobileHome  - the title page of a naturalist's journal (2026-12-25,
//                 v3/DESIGN_NOTES.md; before that a dusk sky and jewel
//                 buttons): who you are and your coins, the big way to play,
//                 a game to continue, then the entries.
//   MobileSetup - the Champion pick for the way you chose, at ?play=<mode>
//                 so the phone's back button returns to the home.
//
// DiceKingdomMobilePage.tsx still owns the game; these two only decide
// what to start. The desktop page keeps the old shared pickers.
import { useEffect, useRef, useState, useSyncExternalStore, type ReactNode } from "react";
import { navigate, type Route } from "../router";
import { ScreenMenu } from "../ScreenMenu";
import { hasPainting, paintingSrc } from "./cardArt";
import { OPPONENT_PICKS, PLAYSTYLES, championLabel, usePowerText, type ChampionChoice } from "./ChampionPicker";
import { CUSTOM_TEAM_PICK, pendingCustomTeam, type CustomTeam } from "./customTeams";
import { ChampionArt, hasChampionArt } from "./championArt";
import { Envelope } from "./envelope";
import { EnergyBadge } from "./icons";
import { BOSS_FACES, BackIcon, BuilderIcon, CheckIcon, Line, tone } from "./kingdomArt";
import { ago, useResumeGames, type Resumed } from "./lobby";
import { knownHere, players, type BossLadder, type Collection, type Me } from "./player";
import { puzzles } from "./api";
import { describeSavedGame, rememberSeats } from "./seats";
import type { PuzzleToday } from "./types";
import octopus from "./assets/journal/octopus.webp";
import "./mobileHome.css";

const HOME: Route = "/dice-kingdom/mobile";
const FROM = "?from=mobile";

// ---- Which step: the home, or one way to play's setup ----

export type PlayMode = "computer" | "friend" | "local";

function readPlayMode(): PlayMode | null {
  const play = new URLSearchParams(window.location.search).get("play");
  return play === "computer" || play === "friend" || play === "local" ? play : null;
}

function subscribeToHistory(callback: () => void) {
  window.addEventListener("popstate", callback);
  return () => window.removeEventListener("popstate", callback);
}

function announce() {
  // pushState/replaceState fire no popstate themselves (see router.ts).
  window.dispatchEvent(new PopStateEvent("popstate"));
}

/** The setup step in the URL (?play=computer), or null on the home. */
export function usePlayMode(): PlayMode | null {
  return useSyncExternalStore(subscribeToHistory, readPlayMode);
}

export function openSetup(mode: PlayMode) {
  window.history.pushState({ dkSetup: true }, "", `${HOME}?play=${mode}`);
  announce();
}

/** Back to the home: the history entry under this one if we pushed it, else in place (a reload, or a link straight here). */
export function closeSetup() {
  if ((window.history.state as { dkSetup?: boolean } | null)?.dkSetup) {
    window.history.back();
    return;
  }
  window.history.replaceState(null, "", HOME);
  announce();
}

/** The match is starting: leave no ?play behind, so leaving the game lands on the home. */
export function clearPlayMode() {
  if (!readPlayMode()) return;
  window.history.replaceState(null, "", HOME);
  announce();
}

// ---- Small line icons (24 grid, currentColor; the shared ones are in kingdomArt.tsx) ----

const DieIcon = ({ size }: { size?: number }) => (
  <Line size={size}>
    <rect x="3.5" y="3.5" width="17" height="17" rx="4.5" />
    {[[8.4, 8.4], [15.6, 8.4], [12, 12], [8.4, 15.6], [15.6, 15.6]].map(([x, y]) => (
      <circle key={`${x}-${y}`} cx={x} cy={y} r="1.25" fill="currentColor" stroke="none" />
    ))}
  </Line>
);
const CloseIcon = () => <Line size={14}><path d="M6 6l12 12M18 6 6 18" /></Line>;
// ---- The title page ----

/** The name, set in old type: the plate's caption on the home, a line of its own elsewhere. */
function Wordmark({ small = false }: { small?: boolean }) {
  return (
    <h1 className={`dkh-logo${small ? " is-small" : ""}`}>
      <span>Dice</span> <b>Kingdom</b>
    </h1>
  );
}

/** The name alone, for the screens between the home and a game (waiting for an opponent, an invite's pick). */
export function MobileBrand() {
  return (
    <header className="dkh-brand">
      <Wordmark small />
    </header>
  );
}

// ---- The home ----

function Go({ to, search = FROM, className, children }: {
  to: Route;
  search?: string;
  className: string;
  children: ReactNode;
}) {
  return (
    <a
      href={to + search}
      className={className}
      onClick={(e) => {
        if (e.button !== 0 || e.metaKey || e.ctrlKey || e.shiftKey || e.altKey) return;
        e.preventDefault();
        navigate(to, search);
      }}
    >
      {children}
    </a>
  );
}

/** A line ruled by hand between the entries. */
const Rule = () => (
  <svg className="dkh-rule" viewBox="0 0 350 5" preserveAspectRatio="none" aria-hidden="true">
    <path d="M0 2.6Q60 1.4 130 2.7T260 2.2T350 2.9" fill="none" stroke="currentColor" strokeWidth="1.3" vectorEffect="non-scaling-stroke" />
  </svg>
);

/** The Champion who stands on the Quick Match block: whoever you played last. */
function frontChampion(): string {
  try {
    const id = localStorage.getItem(LAST_CHAMPION_KEY);
    return hasChampionArt(id) ? id! : "Wolf";
  } catch {
    return "Wolf";
  }
}

function teamSummary(team: CustomTeam): string {
  const dice = team.cards.reduce((n, c) => n + c.diceCount, 0);
  const tardigrades = team.tardigrades.reduce((n, d) => n + d.diceCount, 0);
  return `${team.championId ? championLabel(team.championId) : "No Champion"} · ${dice} card dice · ${tardigrades} Tardigrades`;
}

export function MobileHome({ error, onResume }: {
  error: string | null;
  onResume: (r: Resumed) => void;
}) {
  // undefined while loading (so a named player doesn't flash "Guest"); null if it failed.
  const [me, setMe] = useState<Me | null | undefined>(undefined);
  const [collection, setCollection] = useState<Collection | null>(null);
  const [ladder, setLadder] = useState<BossLadder | null>(null);
  const [puzzle, setPuzzle] = useState<PuzzleToday | null>(null);
  const [puzzleBusy, setPuzzleBusy] = useState(false);
  const [puzzleError, setPuzzleError] = useState<string | null>(null);
  const [showAll, setShowAll] = useState(false);
  const { games, note, resume, forget } = useResumeGames(onResume);
  const team = pendingCustomTeam();
  const [champion] = useState(frontChampion);
  const [known] = useState(knownHere);
  const [learnBusy, setLearnBusy] = useState(false);
  const [learnError, setLearnError] = useState<string | null>(null);

  useEffect(() => {
    let live = true;
    // The player first: whichever request arrives first is the one told
    // about today's coins, and the top bar is where they're shown.
    players
      .me()
      .then(
        (m) => live && setMe(m),
        () => live && setMe(null),
      )
      .then(() => {
        if (!live) return;
        players.collection().then((c) => live && setCollection(c), () => {});
        players.bosses().then((l) => live && setLadder(l), () => {});
        puzzles.today().then((p) => live && setPuzzle(p), () => {});
      });
    return () => {
      live = false;
    };
  }, []);

  const coins = collection?.coins ?? me?.coins;
  const daily = me?.dailyCoins ?? 0;
  const wins = me?.games.filter((g) => g.result === "win").length ?? 0;
  // Never played here: the way in is the tutorial (2026-12-27). A browser
  // that's never been here is taken as new before the server says so.
  const newPlayer = games.length === 0 && !team && (me ? me.games.length === 0 : me === undefined && !known);
  const packReady = !!collection && collection.coins >= collection.packPrice;
  const owned = collection ? Object.keys(collection.dice).length : 0;
  const beaten = ladder?.bosses.filter((b) => b.status === "beaten").length ?? 0;
  const nextBoss = ladder?.bosses.find((b) => b.status === "open");
  // The boss to show: the one to fight next, else the last one beaten.
  const faceBoss = nextBoss ?? ladder?.bosses.findLast((b) => b.status === "beaten");
  const bossCard = faceBoss ? (BOSS_FACES[faceBoss.id] ?? Object.keys(faceBoss.cards).find(hasPainting)) : undefined;
  const shown = showAll ? games : games.slice(0, 2);

  // The Daily Puzzle (2026-12-24): a fresh game of today's, straight in.
  async function playPuzzle() {
    setPuzzleBusy(true);
    setPuzzleError(null);
    try {
      const created = await puzzles.play();
      rememberSeats(created.game.gameId, created.seats, created.game.playerOne.id);
      describeSavedGame(created.game.gameId, `Puzzle: ${created.game.puzzle?.title ?? "Daily Puzzle"}`, true);
      onResume({ kind: "game", game: created.game, vsComputer: true });
    } catch (e) {
      setPuzzleError(e instanceof Error ? e.message : String(e));
      setPuzzleBusy(false);
    }
  }

  // The tutorial (2026-12-27): a short game with someone pointing (TutorialCoach.tsx).
  async function playTutorial() {
    setLearnBusy(true);
    setLearnError(null);
    try {
      const created = await puzzles.tutorial();
      rememberSeats(created.game.gameId, created.seats, created.game.playerOne.id);
      describeSavedGame(created.game.gameId, "Learning to play", true);
      onResume({ kind: "game", game: created.game, vsComputer: true });
    } catch (e) {
      setLearnError(e instanceof Error ? e.message : String(e));
      setLearnBusy(false);
    }
  }
  // Sent here to learn (How to Play's button): straight in, once.
  const sent = useRef(false);
  useEffect(() => {
    if (sent.current || !new URLSearchParams(window.location.search).has("learn")) return;
    sent.current = true;
    window.history.replaceState(null, "", HOME);
    void playTutorial();
  });

  return (
    <div className="dkh">
      <header className="dkh-title">
        <img className="dkh-plate" src={octopus} alt="" draggable={false} />
        <div className="dkh-top">
          <Go to="/dice-kingdom/account" className="dkh-player">
            <span>{me === undefined ? "\u00a0" : (me?.name ?? "Guest")}</span>
            {me?.name && <small>{wins} {wins === 1 ? "win" : "wins"}</small>}
          </Go>
          <span className="dkh-top-gap" />
          {coins !== undefined && (
            <Go to="/dice-kingdom/packs" className="dkh-coins">
              <span>{coins} coins</span>
              {daily > 0 && <b className="dkh-coins-plus">+{daily}</b>}
            </Go>
          )}
          <ScreenMenu screen="start" startRoute={HOME} />
        </div>
        {daily > 0 && <p className="dkh-toast" role="status">Daily bonus: +{daily} coins</p>}
        <Wordmark />
        <p className="dkh-tagline">Roll the dice.<br />Rally the wild.</p>
        <span className={`dkh-champ is-${champion}`}><ChampionArt id={champion} /></span>
      </header>

      {newPlayer ? (
        <>
          <button type="button" className="dkh-quick" disabled={learnBusy} onClick={playTutorial}>
            <b>Learn to play</b>
            <span>{learnBusy ? "Setting up the board..." : "A short game, one step at a time"}</span>
          </button>
          <button type="button" className="dkh-skip" onClick={() => openSetup("computer")}>
            I know Dice Masters. Start a match
          </button>
        </>
      ) : (
        <button type="button" className="dkh-quick" onClick={() => openSetup("computer")}>
          <b>Quick match</b>
          <span>You against the computer</span>
        </button>
      )}

      <main className="dkh-body">
        {(error ?? learnError) && <p className="dkm-error dkh-error">{error ?? learnError}</p>}
        {note && <p className="dkh-note">{note}</p>}

        {shown.map((g) => (
          <div key={g.gameId} className="dkh-continue">
            <button type="button" className="dkh-continue-main" onClick={() => resume(g)}>
              <span className="dkh-continue-text">
                <small>Continue</small>
                <b>{g.label ?? `Game ${g.gameId}`}</b>
                <span>
                  {g.vsComputer ? "vs computer · " : g.seats.length > 1 ? "both seats · " : ""}
                  {ago(g.savedAt)}
                </span>
              </span>
            </button>
            <button type="button" className="dkh-continue-forget" aria-label="Forget this game" title="Forget this game"
              onClick={() => forget(g)}>
              <CloseIcon />
            </button>
          </div>
        ))}
        {games.length > shown.length && (
          <button type="button" className="dkh-more" onClick={() => setShowAll(true)}>
            {games.length - shown.length} more unfinished {games.length - shown.length === 1 ? "game" : "games"}
          </button>
        )}

        {team && (
          <p className="dkh-team">
            <b>Custom team ready</b>
            <span>{teamSummary(team)}. Pick a way to play it.</span>
          </p>
        )}

        <button type="button" className="dkh-entry is-puzzle" disabled={puzzleBusy} onClick={playPuzzle}>
          <span className="dkh-entry-text">
            <small>Today's puzzle</small>
            <b>{puzzle?.title ?? "Win this turn"}</b>
            <span>
              {puzzleBusy ? "Setting up the board..."
                : puzzle?.solvedToday ? "Solved. Try it again any time."
                : `Win this turn, and it's worth ${puzzle?.coins ?? 10} coins.`}
            </span>
          </span>
          <span className="dkh-die" aria-hidden="true">{puzzle?.solvedToday ? <CheckIcon size={34} /> : "?"}</span>
        </button>
        {puzzleError && <p className="dkm-error dkh-error">{puzzleError}</p>}
        <Rule />

        <Go to="/dice-kingdom/bosses" className="dkh-entry is-boss">
          {bossCard && (
            <span className="dkh-print" aria-hidden="true"><img src={paintingSrc(bossCard)!} alt="" loading="lazy" /></span>
          )}
          <span className="dkh-entry-text">
            <small>Boss ladder{ladder && ladder.bosses.length > 0 ? `, ${beaten} of ${ladder.bosses.length} beaten` : ""}</small>
            <b>{nextBoss ? nextBoss.name : ladder && beaten === ladder.bosses.length ? "Every boss beaten" : "The bosses"}</b>
            <span>{nextBoss ? "Next up. Beat them, win their dice." : "Beat the bosses, win their dice."}</span>
          </span>
        </Go>
        <Rule />

        <Go to="/dice-kingdom/packs" className="dkh-entry">
          <span className="dkh-entry-text">
            <small>Card packs{collection ? `, ${owned} ${owned === 1 ? "card" : "cards"} collected` : ""}</small>
            <b>
              {!collection ? "Spend coins on new dice"
                : packReady ? "A pack is ready to open"
                : `${collection.packPrice - collection.coins} more ${collection.packPrice - collection.coins === 1 ? "coin" : "coins"} to a pack`}
            </b>
          </span>
          <span className={`dkh-packet${packReady ? " is-ready" : ""}`} aria-hidden="true"><Envelope label="Set 1" /></span>
        </Go>
        <Rule />

        <nav className="dkh-also">
          <button type="button" onClick={() => openSetup("friend")}>Play a friend<small>online, by invite link</small></button>
          <button type="button" onClick={() => openSetup("local")}>Pass &amp; play<small>two players, one device</small></button>
          <Go to="/teambuilder" search="" className="">Team builder<small>make your own team</small></Go>
          <Go to="/dice-kingdom/how-to-play" className="">How to play<small>the rules, or a lesson</small></Go>
        </nav>
      </main>
    </div>
  );
}

// ---- The setup step ----

/** The computer's "Surprise me": a Champion picked when the match starts. */
const RANDOM_PICK = "__random__";
const LAST_CHAMPION_KEY = "dicekingdom:lastChampion";

function lastChampion(champions: ChampionChoice[]): string | null {
  try {
    const id = localStorage.getItem(LAST_CHAMPION_KEY);
    return champions.some((c) => c.id === id) ? id : null;
  } catch {
    return null;
  }
}

const MODES: Record<PlayMode, { title: string; dek: string; start: string }> = {
  computer: { title: "Quick Match", dek: "You against the computer", start: "Start Match" },
  friend: { title: "Play a Friend", dek: "Online, each on your own device", start: "Create Invite Link" },
  local: { title: "Pass & Play", dek: "Two players, one device", start: "Start Match" },
};

function ChampionCards({ champions, value, onPick, compact = false, lead }: {
  champions: ChampionChoice[];
  value: string | null;
  onPick: (id: string) => void;
  /** Small tiles, no power text - the computer's Champion. */
  compact?: boolean;
  lead?: ReactNode;
}) {
  const powers = usePowerText();
  const picked = champions.find((c) => c.id === value);
  return (
    <>
      <div className={`dks-champs${compact ? " is-compact" : ""}`}>
        {lead}
        {champions.map((c) => {
          const on = value === c.id;
          return (
            <button key={c.id} type="button" className={`dks-champ${on ? " is-on" : ""}`} style={tone(c.energy)}
              aria-pressed={on} onClick={() => onPick(c.id)}>
              <span className="dks-champ-art"><ChampionArt id={c.id} /></span>
              <span className="dks-champ-name">{championLabel(c.id)}</span>
              {!compact && (
                <span className="dks-champ-meta">
                  <EnergyBadge type={c.energy} size={16} />
                  {PLAYSTYLES[c.id]?.split(":")[0] ?? c.energy}
                </span>
              )}
              {on && <span className="dks-check"><CheckIcon /></span>}
            </button>
          );
        })}
      </div>
      {picked && !compact && (
        <div className="dks-power" style={tone(picked.energy)}>
          <b>{championLabel(picked.id)}'s power</b>
          <p>{powers[picked.id] ?? " "}</p>
          {PLAYSTYLES[picked.id] && <p className="dks-style">{PLAYSTYLES[picked.id]}</p>}
        </div>
      )}
    </>
  );
}

export function MobileSetup({ mode, champions, busy, error, onBack, onStart }: {
  mode: PlayMode;
  champions: ChampionChoice[];
  busy: boolean;
  error: string | null;
  /** Leaving for the home by the page's own back arrow or menu (the URL is this component's to change). */
  onBack: () => void;
  /** `mine` may be CUSTOM_TEAM_PICK; `theirs` may be OPPONENT_PICKS. */
  onStart: (mine: string, theirs: string, vsComputer: boolean) => void;
}) {
  const team = pendingCustomTeam();
  const [mine, setMine] = useState<string | null>(() => (team ? CUSTOM_TEAM_PICK : lastChampion(champions)));
  const [theirs, setTheirs] = useState<string | null>(() => (mode === "computer" ? RANDOM_PICK : null));
  const { title, dek, start } = MODES[mode];
  const ready = !!mine && (mode === "friend" || !!theirs);
  const back = () => {
    onBack();
    closeSetup();
  };

  function begin() {
    if (!mine || busy) return;
    if (mine !== CUSTOM_TEAM_PICK) {
      try {
        localStorage.setItem(LAST_CHAMPION_KEY, mine);
      } catch {
        // Storage blocked - it just won't be remembered.
      }
    }
    if (mode === "friend") return onStart(mine, OPPONENT_PICKS, false);
    if (!theirs) return;
    // A surprise is anyone but your own Champion - a mirror match can still be picked on purpose.
    const others = champions.filter((c) => c.id !== mine);
    const rival = theirs === RANDOM_PICK ? others[Math.floor(Math.random() * others.length)].id : theirs;
    onStart(mine, rival, mode === "computer");
  }

  return (
    <div className="dks">
      <header className="dks-head">
        <button type="button" className="dks-back" aria-label="Back" onClick={back}><BackIcon /></button>
        <div className="dks-head-text">
          <h1>{title}</h1>
          <p>{dek}</p>
        </div>
        <ScreenMenu screen="start" startRoute={HOME} onStartGame={back} />
      </header>

      <main className="dks-body">
        {error && <p className="dkm-error dkh-error">{error}</p>}

        <h2 className="dkh-label">{mode === "local" ? "Player 1" : "Your Champion"}</h2>
        {team && (
          <button type="button" className={`dks-team${mine === CUSTOM_TEAM_PICK ? " is-on" : ""}`}
            aria-pressed={mine === CUSTOM_TEAM_PICK} onClick={() => setMine(CUSTOM_TEAM_PICK)}>
            <span className="dks-team-icon"><BuilderIcon /></span>
            <span className="dks-team-text">
              <b>Your custom team</b>
              <span>{teamSummary(team)}</span>
            </span>
            {mine === CUSTOM_TEAM_PICK && <span className="dks-check"><CheckIcon /></span>}
          </button>
        )}
        {team && <p className="dks-or">or play a Champion's own team</p>}
        <ChampionCards champions={champions} value={mine} onPick={setMine} />

        {mode === "computer" && (
          <>
            <h2 className="dkh-label">Opponent</h2>
            <ChampionCards
              compact
              champions={champions}
              value={theirs}
              onPick={setTheirs}
              lead={
                <button type="button" className={`dks-champ is-lead${theirs === RANDOM_PICK ? " is-on" : ""}`}
                  style={tone("Wild")} aria-pressed={theirs === RANDOM_PICK} onClick={() => setTheirs(RANDOM_PICK)}>
                  <span className="dks-champ-art"><DieIcon size={24} /></span>
                  <span className="dks-champ-name">Surprise me</span>
                  {theirs === RANDOM_PICK && <span className="dks-check"><CheckIcon /></span>}
                </button>
              }
            />
            <p className="dks-hint">
              The computer plays by simple rules - its strongest attacker attacks, it buys the best die it can afford. A
              sparring partner, not a mastermind.
            </p>
          </>
        )}

        {mode === "local" && (
          <>
            <h2 className="dkh-label">Player 2</h2>
            <ChampionCards champions={champions} value={theirs} onPick={setTheirs} />
          </>
        )}

        {mode === "friend" && (
          <ol className="dks-steps">
            <li><span><b>Pick your Champion</b> above.</span></li>
            <li><span><b>Send the invite link</b> - it's made, and copied, when you tap the button.</span></li>
            <li><span><b>Your friend picks theirs</b> and the match starts.</span></li>
          </ol>
        )}
      </main>

      <div className="dks-cta">
        <button type="button" className="dks-start" disabled={!ready || busy} onClick={begin}>
          {!mine ? "Pick your Champion" : !ready ? "Pick Player 2's Champion" : start}
        </button>
      </div>
    </div>
  );
}
