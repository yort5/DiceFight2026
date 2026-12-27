// /dice-kingdom/account (2026-10-10): who you're playing as, your record,
// your games, and your devices. Every browser is a player already
// (player.ts); a name makes it an account, and a link code puts another
// device on it - no password, no email (yet).
import { useEffect, useState, type CSSProperties } from "react";
import { navigate } from "../router";
import { championLabel } from "./ChampionPicker";
import { CHAMPION_ICONS } from "./icons";
import { PawIcon } from "./kingdomArt";
import { adoptServerGames, playedGameLabel } from "./lobby";
import { KingdomPage, backPath } from "./PageShell";
import { players, type Me, type PlayedGame } from "./player";

/** The start screens' "Playing as ..." line, linking here. */
export function AccountLink({ from }: { from?: "mobile" }) {
  // undefined while loading (so a named player doesn't flash "guest"); null if it failed.
  const [me, setMe] = useState<Me | null | undefined>(undefined);
  useEffect(() => {
    players.me().then(setMe, () => setMe(null));
  }, []);
  const search = from ? `?from=${from}` : "";
  if (me === undefined) return <p className={`dk-account-link${from === "mobile" ? " dkm-account-link" : ""}`}>&nbsp;</p>;
  return (
    <p className={`dk-account-link${from === "mobile" ? " dkm-account-link" : ""}`}>
      {me?.name ? (
        <>
          Playing as <b>{me.name}</b> ·{" "}
        </>
      ) : (
        <>Playing as a guest · </>
      )}
      <a
        href={`/dice-kingdom/account${search}`}
        onClick={(e) => {
          e.preventDefault();
          navigate("/dice-kingdom/account", search);
        }}
      >
        {me?.name ? "Your account" : "Make an account"}
      </a>
      {me && (
        <>
          {" · "}
          <a
            href={`/dice-kingdom/packs${search}`}
            onClick={(e) => {
              e.preventDefault();
              navigate("/dice-kingdom/packs", search);
            }}
          >
            Packs
          </a>{" "}
          ({me.coins} coins{me.dailyCoins > 0 && <b className="dk-daily-coins"> +{me.dailyCoins} today</b>})
          {" · "}
          <a
            href={`/dice-kingdom/bosses${search}`}
            onClick={(e) => {
              e.preventDefault();
              navigate("/dice-kingdom/bosses", search);
            }}
          >
            Boss Ladder
          </a>
        </>
      )}
      {" · "}
      <a
        href={`/dice-kingdom/how-to-play${search}`}
        onClick={(e) => {
          e.preventDefault();
          navigate("/dice-kingdom/how-to-play", search);
        }}
      >
        How to play
      </a>
    </p>
  );
}

function when(iso: string): string {
  const d = new Date(iso);
  const days = (Date.now() - d.getTime()) / 86400000;
  if (d.toDateString() === new Date().toDateString()) return d.toLocaleTimeString([], { hour: "numeric", minute: "2-digit" });
  if (days < 6) return d.toLocaleDateString([], { weekday: "short" });
  return d.toLocaleDateString([], { month: "short", day: "numeric" });
}

function modeLabel(g: PlayedGame): string {
  if (g.mode === "computer") return "vs computer";
  if (g.mode === "boss") return "boss battle";
  if (g.mode === "puzzle") return "daily puzzle";
  if (g.mode === "tutorial") return "learning to play";
  if (g.mode === "online") return g.opponentName ? `vs ${g.opponentName}` : "online";
  return "pass-and-play";
}

/** Your Champion in a game - your one human seat, if you had one. */
function yourChampion(g: PlayedGame): string | null {
  const human = g.seats.filter((s) => s.token && !s.bot);
  return human.length === 1 ? human[0].championId : null;
}

function Record({ games }: { games: PlayedGame[] }) {
  const decided = games.filter((g) => g.result);
  if (decided.length === 0) return <p className="dk-acct-dim">No finished games yet - wins and losses show up here.</p>;
  const by = new Map<string, { w: number; l: number }>();
  for (const g of decided) {
    const c = yourChampion(g) ?? "?";
    const row = by.get(c) ?? { w: 0, l: 0 };
    if (g.result === "win") row.w++;
    else row.l++;
    by.set(c, row);
  }
  const wins = decided.filter((g) => g.result === "win").length;
  return (
    <>
      <p className="dka-stats">
        <span className="dka-stat is-win">
          <b>{wins}</b>Won
        </span>
        <span className="dka-stat is-loss">
          <b>{decided.length - wins}</b>Lost
        </span>
        <span className="dka-stat">
          <b>{Math.round((wins / decided.length) * 100)}%</b>Win rate
        </span>
      </p>
      <ul className="dka-champs">
        {[...by.entries()]
          .sort((a, b) => b[1].w + b[1].l - (a[1].w + a[1].l))
          .map(([champ, r]) => {
            const Icon = CHAMPION_ICONS[champ];
            return (
              <li key={champ}>
                <span className="dka-champ">
                  {Icon && <Icon size={20} />}
                  {championLabel(champ)}
                </span>
                {/* How much of this Champion's games were wins. */}
                <span className="dka-bar" style={{ ["--won" as string]: `${(r.w / (r.w + r.l)) * 100}%` } as CSSProperties} />
                <b>
                  {r.w}–{r.l}
                </b>
              </li>
            );
          })}
      </ul>
    </>
  );
}

function LinkDevices({ me, onChanged }: { me: Me; onChanged: (me: Me) => void }) {
  const [code, setCode] = useState<{ code: string; expiresUtc: string } | null>(null);
  const [entered, setEntered] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [linked, setLinked] = useState<string | null>(null);

  // Clear a shown code once it runs out.
  useEffect(() => {
    if (!code) return;
    const timer = window.setTimeout(() => setCode(null), new Date(code.expiresUtc).getTime() - Date.now());
    return () => window.clearTimeout(timer);
  }, [code]);

  async function run(work: () => Promise<void>) {
    setBusy(true);
    setError(null);
    try {
      await work();
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e));
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="panel">
      <h3>Play on another device</h3>
      {error && <p className="error">{error}</p>}
      {linked && <p className="dk-acct-ok">{linked}</p>}
      <div className="dk-acct-link-cols">
        <div>
          <p>
            <b>Add a device to this account.</b> Show a code here, then type it on the other device's account page.
          </p>
          {code ? (
            <p className="dk-acct-code" aria-label="Link code">
              {code.code.slice(0, 3)} {code.code.slice(3)}
              <small>Works once, for 10 minutes.</small>
            </p>
          ) : (
            <button
              type="button"
              className="btn is-blue"
              disabled={busy || !me.name}
              title={me.name ? undefined : "Pick a name first"}
              onClick={() => run(async () => setCode(await players.linkCode()))}
            >
              Show a code
            </button>
          )}
          {!me.name && <p className="dk-acct-dim">Pick a name above first.</p>}
        </div>
        <div>
          <p>
            <b>Got a code?</b> Enter it to make this device part of that account. Games played here move over too.
          </p>
          <form
            className="dk-acct-row"
            onSubmit={(e) => {
              e.preventDefault();
              void run(async () => {
                const next = await players.link(entered);
                adoptServerGames(next);
                setEntered("");
                setLinked(`This device is now signed in as ${next.name ?? "that account"}.`);
                onChanged(next);
              });
            }}
          >
            <input
              value={entered}
              onChange={(e) => setEntered(e.target.value.toUpperCase())}
              placeholder="ABC 123"
              autoCapitalize="characters"
              autoComplete="one-time-code"
              maxLength={8}
              aria-label="Code from your other device"
            />
            <button type="submit" className="btn is-blue" disabled={busy || entered.replace(/\W/g, "").length < 6}>
              Link
            </button>
          </form>
        </div>
      </div>
    </div>
  );
}

export function AccountPage() {
  const [me, setMe] = useState<Me | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [name, setName] = useState("");
  const [editing, setEditing] = useState(false);

  useEffect(() => {
    players.me().then(
      (m) => {
        setMe(m);
        setName(m.name ?? "");
        setEditing(!m.name);
      },
      (e) => setError(e instanceof Error ? e.message : String(e)),
    );
  }, []);

  async function act(work: () => Promise<Me | void>) {
    setError(null);
    try {
      const next = await work();
      if (next) setMe(next);
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e));
    }
  }

  const back = backPath();
  const live = me?.games.filter((g) => g.status !== "finished") ?? [];
  const finished = me?.games.filter((g) => g.status === "finished") ?? [];

  return (
    <KingdomPage
      className="dka"
      title={me?.name ?? "Your account"}
      dek={
        !me
          ? undefined
          : me.name
            ? "Your record, your games, and the devices you play on."
            : "You're playing as a guest. Pick a name to make it an account."
      }
      art={
        <span className="dka-avatar" aria-hidden="true">
          {me?.name ? me.name.trim().charAt(0).toUpperCase() : <PawIcon size={38} />}
        </span>
      }
    >
      {error && <p className="error">{error}</p>}
      {!me && !error && <p className="dkp-loading">Loading…</p>}
      {me && (
        <>
          <div className="panel">
            <h3>Name</h3>
            {!me.name && (
              <p>
                You're playing as a guest - this device already keeps your games. Pick a name to make it an account,
                then add your other devices below. No password needed.
              </p>
            )}
            {editing ? (
              <form
                className="dk-acct-row"
                onSubmit={(e) => {
                  e.preventDefault();
                  void act(async () => {
                    const next = await players.setName(name);
                    setEditing(false);
                    return next;
                  });
                }}
              >
                <input value={name} onChange={(e) => setName(e.target.value)} maxLength={24} placeholder="Your name" aria-label="Your name" />
                <button type="submit" className="btn is-go" disabled={!name.trim()}>
                  {me.name ? "Save" : "Make account"}
                </button>
                {me.name && (
                  <button type="button" className="btn dk-acct-quiet" onClick={() => setEditing(false)}>
                    Cancel
                  </button>
                )}
              </form>
            ) : (
              <p className="dk-acct-row">
                <span>
                  Other players see you as <b>{me.name}</b>.
                </span>
                <button type="button" className="btn dk-acct-quiet" onClick={() => setEditing(true)}>
                  Rename
                </button>
              </p>
            )}
          </div>

          <div className="panel">
            <h3>Record</h3>
            <Record games={finished} />
          </div>

          {live.length > 0 && (
            <div className="panel">
              <h3>In progress</h3>
              {live.map((g) => (
                <div key={g.gameId} className="dk-acct-game">
                  <span className="dk-acct-game-label">
                    {playedGameLabel(g)}
                    <small>
                      {" "}
                      · {modeLabel(g)} · {when(g.startedUtc)}
                    </small>
                  </span>
                  <button
                    type="button"
                    className="btn is-green"
                    onClick={() => {
                      adoptServerGames(me);
                      navigate(back, `?resume=${encodeURIComponent(g.gameId)}`);
                    }}
                  >
                    Resume
                  </button>
                </div>
              ))}
            </div>
          )}

          <div className="panel">
            <h3>Games</h3>
            {finished.length === 0 && <p className="dk-acct-dim">Nothing finished yet.</p>}
            {finished.map((g) => (
              <div key={g.gameId} className="dk-acct-game">
                <span className="dk-acct-game-label">
                  {playedGameLabel(g)}
                  <small>
                    {" "}
                    · {modeLabel(g)} · {when(g.endedUtc ?? g.startedUtc)}
                  </small>
                </span>
                {g.result ? (
                  <span className={`dk-acct-result dk-acct-${g.result}`}>{g.result === "win" ? "Won" : "Lost"}</span>
                ) : (
                  <span className="dk-acct-result">
                    {g.winnerSeatId
                      ? `${championLabel(g.seats.find((s) => s.seatId === g.winnerSeatId)?.championId ?? "") || "Custom team"} won`
                      : "Over"}
                  </span>
                )}
              </div>
            ))}
          </div>

          <LinkDevices
            me={me}
            onChanged={(next) => {
              setMe(next);
              setName(next.name ?? "");
              setEditing(!next.name);
            }}
          />

          <div className="panel">
            <h3>Devices</h3>
            {me.devices.map((d) => (
              <div key={d.id} className="dk-acct-game">
                <span className="dk-acct-game-label">
                  {d.label ?? "A browser"}
                  {d.thisDevice && <b> · this device</b>}
                  <small> · last used {when(d.lastSeenUtc)}</small>
                </span>
                {d.thisDevice ? (
                  me.name && (
                    <button
                      type="button"
                      className="btn dk-acct-quiet"
                      onClick={() => {
                        const only = me.devices.length === 1;
                        if (
                          !window.confirm(
                            only
                              ? `This is ${me.name}'s only device - signing out loses the account for good. Add another device first to keep it. Sign out anyway?`
                              : `Sign this device out of ${me.name}? It goes back to being a guest.`,
                          )
                        )
                          return;
                        void act(async () => {
                          await players.signOut(me);
                          const fresh = await players.me();
                          setName("");
                          setEditing(true);
                          return fresh;
                        });
                      }}
                    >
                      Sign out
                    </button>
                  )
                ) : (
                  <button
                    type="button"
                    className="btn dk-acct-quiet"
                    onClick={() => {
                      if (window.confirm(`Remove ${d.label ?? "that device"} from this account?`))
                        void act(() => players.removeDevice(d.id));
                    }}
                  >
                    Remove
                  </button>
                )}
              </div>
            ))}
          </div>
        </>
      )}
    </KingdomPage>
  );
}
