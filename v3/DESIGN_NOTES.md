# V3 — New Game Design Notes

Status: early brainstorming (started 2026-09-02). Nothing implemented yet —
this is a running record of decisions made during design conversations, kept
separate from v1/v2's Dice-Masters-fidelity engine. See `../ARCHITECTURE_REVIEW.md`
for how this relates architecturally: v2 was built along Direction B, and this
is Direction C (a new iteration of the game) made concrete.

## Premise

- Mobile app. Animal-kingdom theme instead of a licensed IP, to sidestep
  licensing issues.
- Takes the spirit of Dice Masters (dice-based team battler) but simplified
  and evolved, borrowing ideas from other games — Forest Shuffle's
  subcategory tagging (Butterflies, Pawed Animals, non-animal groups like
  Trees or Rocks), Dice Throne's Champion concept.
- v2's engine already treats dice/energy/rules as data, so this is
  mechanically buildable on the existing spine once the game design settles.

## Two axes, deliberately kept orthogonal

- **Energy** — small, closed, mechanical resource type. Named after animal
  *traits/instincts*, not species, specifically so it never collides with
  Affiliation naming.
- **Affiliation** — open-ended taxonomic/thematic tag (Mammal, Bird, Fish,
  Butterfly, Pawed, Tree, Rock, ...) used for deckbuilding synergy. Not
  designed in depth yet.

## Energy types (launch set, locked 2026-09-02)

| Energy | Icon idea | Archetype |
|---|---|---|
| Claw | claw-mark slash | Aggro / damage |
| Shell | still iterating | Defense / life |
| Wing | swept, notched feather | Tempo / evasion |
| Eye | almond + slit pupil | Control / trickery / info |

Bench (reserved for a later expansion, not in the launch set): **Fang**
(DoT/debuff — dropped for feeling too similar to Claw), **Horn**
(burst/charge), **Venom** (control/KO-condition).

Icon exploration artifact:
https://claude.ai/code/artifact/956bc357-50d0-4e80-b91d-ffe6ab6b18d8 —
Claw/Wing/Eye settled-ish; Shell still under review (the seamed-hexagon
concept read as "an empty box"; alternates being tried: domed tortoise
shell, spiral coil, banded/armadillo plates — pending a family vote).

Because a die only ever shows *its own* energy type plus Wild (never a
sampling of every type), the total energy-type count isn't constrained by
physical die face counts (d6/d8/etc.) and could grow well past 6 without any
die redesign. The one place this could resurface: if a shared "Basic
Action"-style die (drafted independent of any Champion, the real-DM
precedent) gets added later, since that die's whole point would be sampling
across colors.

## Terminology

- **Champion** — Dice-Throne-style hero unit, one per energy type to start.
- **Tardigrade** — the Sidekick-equivalent generic/basic die. Name locked in
  for now, cheap to rename later. Bonus: tardigrade biology (cryptobiosis,
  extremophile toughness) gives natural flavor hooks for the basic-creature
  line's mechanics (see the die spec below).
- Single flat rules-noun for the generic unit, no per-affiliation flavor
  synonyms — explicitly modeled on the lesson that Dice Masters' attempts at
  reskinned Sidekick names (NPC for a D&D-themed set, Superstar for a WWE
  one) never stuck; players always just said "Sidekick" regardless of theme.

## Face design: hybrid faces are allowed, not required

A single die face *can* carry both character stats and energy symbols at
once. Checked against the v2 engine and confirmed to be a non-issue:
`Face` already models `Symbols` and `Character` as independent fields;
`SpendEnergy` only reads symbols off dice still sitting, unspent, in the
Reserve Pool, and `Field()` only checks `Character != null` — the two
consumers never collide, so a hybrid face can't be double-dipped (spent for
energy *and* fielded as a body from the same roll).

Real physical Dice Masters keeps character and energy faces strictly
separate — verified against `../src/DiceFight.V2/Data/MigrationDice.cs`,
where every migrated character face has an empty `Symbols` list. So this is
a deliberate v3 departure, not something inherited from v1/v2. Reasoning:
it removes the "dead roll" feel-bad from the physical game, where landing on
a character face you can't or won't field that turn contributes nothing at
all that turn.

## Tardigrade die

Basic creature, bundled per-Champion (4 dice per Champion, matching its
energy type). d6, deliberately uneven distribution — 3 faces × 2 copies
"feels like a d3," so the top tier was split into two true extremes instead:

| Face | ATK/DEF | Energy | Copies |
|---|---|---|---|
| L1 | 0/1 | 2 of own type | 2 |
| L2 | 1/1 | 1 of own type | 2 |
| Bulwark | 1/3 | — | 1 |
| Surge | — (no character face) | 2 Wild | 1 |

- ATK/DEF axis was flipped from an initial 1/0 → 1/1 → 1/2 draft: 0 Defense
  reads as "dead on arrival" to Dice-Masters-literate players (the target
  early feedback audience, since early playtesting will lean on DM veterans
  first). 0 now sits on Attack instead, never on Defense.
- Deliberately flat across energy types: every Tardigrade line shares the
  exact same stat progression regardless of which energy it produces — all
  the differentiation lives in "which type," none in "is this type's filler
  better than another's."
- Surge's Wild pips (1-in-6) are the mechanism for guaranteeing every team
  some baseline access to energy types (and Global-style triggers) it didn't
  build around — chosen over literally cycling all energy types across one
  die, both because Wild is already fully supported by the engine's
  `SpendEnergy` logic (satisfies any purchase-type requirement) and because
  it doesn't need reworking as the energy-type count grows.
- Bulwark/Surge are two extremes, not a continuation of the L1→L2 level
  curve — worth naming them something other than "L3" if this sticks.

## Champion — corrected 2026-09-02: no die at all

**Superseded.** This doc previously described a Champion die (d6, 3
levels × 2 faces) mirroring a real Dice Masters character — that was an
unconfirmed assumption on the design-assistant's part, not something the
user had actually signed off on. Re-reading the original pitch: the
double-energy face was always described as living on the *Sidekick*
(now Tardigrade) die, never a separate Champion die.

**Corrected model: Champion has no die, is never fielded, and has no
cost of any kind.** It's a single passive, always-on team-wide effect —
the user's own example: "+1A/+1D to all your Claw dice." Nothing more.
This also resolves "Open / not yet decided"'s old anthem-vs-self-contained
question from earlier in this doc: it's the anthem/passive direction,
settled, not self-contained.

That reopens a real gap the old model quietly filled: something still
needs individual fielding/purchase costs for a team to be interesting
beyond flat Tardigrades. Filled with a new tier — **Character** — sitting
between Champion and Tardigrade:

| Tier | Die? | Cost | Ability |
|---|---|---|---|
| Champion | none | none — never fielded | one passive, team-wide, always on |
| Character | yes, own d6 | its own printed fielding + purchase cost, "if brought from DM" | none yet (deferred, same as everything else) |
| Tardigrade | yes, own d6 | **free to field** (corrected 2026-09-02, was 1) | none |

A team is Champion (flavor + passive) + some Characters (real individual
creatures, e.g. pulled from `CARD_INSPIRATION.md`) + Tardigrades (free
filler). Character roster size per team not decided — the prototype below
uses exactly one per side to keep scope small.

## Open / not yet decided

- Affiliation system specifics — how many groups, how team-building/drafting
  actually works with it.
- Character ability template pass — nothing sketched yet against the v2
  effect vocabulary (Champion doesn't need one — it's a single flat aura).
- Shell icon final pick (pending a family vote).
- How many Characters a team actually carries, and whether Champion +
  Character energy types must match (the prototype assumes yes).

## Real-engine build (2026-09-03)

Instinct Clash's throwaway `/alpha` prototype did its job (proved the
mechanics, surfaced the Champion-model mixup below) but doesn't run on
the real rules engine and doesn't look like a card game - both real
complaints. Plan: `~/.claude/plans/mellow-sparking-comet.md`. Status:
**Phases 1-3 done** - `TurnEngine.RerollOwn` (player-voluntary reroll,
a real gap: `Reroll` previously only existed as a card-triggered effect),
`ChampionDef`/`ChampionRegistry` (a Champion has no die at all -
`CardDef.Die` is non-nullable - so it's registered directly into
`GameState`'s existing modifier lists rather than through
`ContinuousRegistry`'s per-die gating), `Data/DiceKingdomConfig.cs`
(the whole game as one real `GameConfig`: 4 energy types, the locked
Tardigrade die spec, 4 Champions, 8 simple-ability Characters), and a
parallel `api/v2/games` controller mirroring `GamesController.cs`'s shape.
Verified with a real HTTP smoke test end to end (not just unit tests) and
908 passing tests. Deliberately skipped for this pass: win condition/
deck-out (user call - casual playtesting won't reach it).

**Phase 4 done (2026-09-03): the web client.** New `/instinct-clash`
route, `web/src/instinct/` - dedicated components rather than reusing
`App.tsx`'s (those are typed against v1's exact `GameState`/`Die`
shapes), same architectural patterns: seat-token invite links, 2s
polling, pending-choice resolution. Verified against a real
locally-running server via headless Chromium with two browser tabs each
holding one seat, clicking a full turn through to combat damage - caught
two real bugs (a hardcoded-instead-of-real Character fielding cost, and
a tautologically-false render guard that hid the Assign Blockers panel
entirely). Not yet done: deploy (Phase 5) - this is pushed to `main` but
not yet confirmed live.

## Renamed to "Dice Kingdom" (2026-09-03)

"Instinct Clash" is retired as the product name - not sold on it, and it
didn't lead with "dice" the way the reference points (Dice Masters, Dice
Throne, Dicero) all do. New name: **Dice Kingdom**. Renamed everywhere
user-facing: the route (`/instinct-clash` → `/dice-kingdom`), the page
component and its directory (`web/src/instinct/` →
`web/src/dicekingdom/`, `DiceKingdomPage.tsx` → `DiceKingdomPage.tsx`),
the CSS (`instinct.css` → `dicekingdom.css`, `.instinct` → `.dicekingdom`),
the seat-storage key and invite-link path, and all on-page text. Left
alone, deliberately: the C# engine's internal naming
(`Data/DiceKingdomConfig.cs`, the `DiceKingdomConfig` class, card IDs
like `DK-CLAW-01`, the `Set: "Instinct Clash"` field on each card) - none
of that is user-visible (the API's `CardDef` DTO doesn't even expose
`Set`), and renaming it is pure mechanical churn across ~30 call sites for
zero visible benefit. Same pattern as "DiceFight2026" itself being an
internal project name distinct from any game it hosts.

Other names considered and kept on hand to show other people later:
**Primal Dice**, **Dice Pack**, **Dice Reign** (also floated: Wild Dice,
Feral Dice, Alpha Dice, Dice Horde, Fang Dice, Dice Instinct).

Also fixed in this pass, both found by actually looking at the deployed
page rather than trusting the build:
- **The board was reading as "off"** because `instinct.css` had ported
  the `/alpha` prototype's own CSS almost verbatim (same class shapes,
  same tiny flat tiles) - so the "real engine" version looked like the
  throwaway prototype reskinned, which was the whole thing this build was
  supposed to fix. Redone with real hierarchy: Anton (bold condensed
  display face) for headings/names/stat numbers, larger card-shaped tiles
  with shadow and a per-player energy-color accent (each player's whole
  pool is one energy family, tied to their Champion), bigger icons.
- **Board order was backwards**: the active/"your" board was rendering
  on top, opponent below - opposite of every physical CCG and most
  mobile card games, where you sit at the bottom of your own view. Now
  the opponent's board renders first (top), yours last (bottom).

## Three more real bugs, found by actually playing it (2026-09-03)

After the rename/board-order fix went live, playing it surfaced three
more: dice were rolling in a section labelled "Prep Area" rather than
"Reserve Pool" (confusing - it's the same tray to the player the whole
turn, `PrepArea` is just v2's internal pre-`FinishRoll` staging zone, so
merged the two into one display), reroll only let you pick up and reroll
one die at a time instead of a batch (the physical rule: you shake
whichever of your own dice you want together; fixed to a select-then-
"Reroll Selected (N)" flow, one `api.reroll` call for the whole batch),
and the field/purchase/reroll/blockers panels all rendered at the very
top of the page, above the opponent's board - disconnected from the die
you'd just clicked on your own board at the bottom. Fixed by moving all
of them into one `.controlcenter` strip between the two boards, modeled
on where `/game`'s CombatLane sits between its two mats - a fixed,
predictable spot near whichever board is acting, rather than jumping to
the top. `/game`'s actual components (`PlayerBoard.tsx`, `ActionTray.tsx`)
were read directly for this - not reused (their `Selection`/`onGroupClick`
model is a bigger unification than these fixes needed), but the same
layout lesson was worth copying.

**Correction, same day**: that "bigger unification than needed" call was
wrong - playing it immediately surfaced the predictable result. The
reroll fix above kept its own separate clickable die list instead of
making the Reserve Pool tiles themselves the click targets, so the same
three dice rendered twice (once to look at, once to select) - exactly
the kind of bug a real shared selection model prevents by construction.
Rebuilt `DiceKingdomPage.tsx` on `/game`'s actual `Selection {primary,
secondary}` + `onGroupClick`-equivalent pattern for real this time: one
`toggleDie` feeding one `selection` state, board dice ARE the click
targets (Reserve Pool for reroll/field/purchase energy, Field Zone for
attackers), and one `selectionAction()` function computing the right
contextual button the way `ActionTray.tsx`'s `actions` array does,
instead of a separate ad-hoc widget per feature. `BlockPanel` was
adapted to read its attacker-pick off the same `selection` too. Kept
`/game`'s components themselves un-reused (still not type-compatible
without an adapter layer not worth building for v2's smaller shape), but
this time actually mirrored the architecture, not just the visual
layout. The "click through every sub-stage" feeling reported alongside
this wasn't literal auto-advance (checked - `/game` doesn't have that
either, every step is still its own explicit button); it was this same
duplication/instability making each step look unfamiliar. Watch whether
it still feels that way once the real fix is live.

**Second correction, same day**: still not far enough. Direct question
asked back: "is there a reason not to just start [from v1] and then
change things?" No - checked `Zone.cs` and there isn't one. v2 uses
essentially v1's exact zone set (`Bag`, `PrepArea`, `ReservePool`,
`FieldZone`, `AttackZone`, `UsedPile`, `OutOfPlay`, `Unpurchased` - by
the file's own comment, "same as v1"), and this page was only ever
rendering 3 of those 8. Spent energy and KO'd/unblocked-attacker dice go
to `UsedPile` same as always - the page just never showed that zone, so
they looked deleted. Added Attack Zone, Used Pile, Out of Play, and Bag
to the board (Bag in particular closes the loop on "will Prep Area
reappear" - no, it stays merged into Reserve Pool display since v2
doesn't route anything through the interrupt-window split v1 needed it
for, but Bag/UsedPile/OutOfPlay are real, always-shown zones now, so
nothing a die does is ever invisible). Pattern for next time: when in
doubt about whether v1 already solved something this page is
reinventing, check what v1 actually accounts for before shipping a
smaller version and finding the gap live.

**Third correction, same day** - this time the fix, not just the excuse,
came from actually porting v1's logic. Two more real bugs: (1) a
KO'd/spent Tardigrade still showed its last rolled face ("1/4 L3 FREE")
sitting in the Used Pile - `DieTile` was gating "show a face" on the
die's raw `effectiveAttack` field rather than on which zone it's
currently in, so a stale face value never got hidden. Ported v1's actual
`ROLLED_ZONES` set (`ReservePool`/`PrepArea`/`FieldZone`/`AttackZone`
only) from `PlayerBoard.tsx` - a tile now only shows a face at all when
its zone is one of those, regardless of what the DTO still carries. (2)
Used Pile/Out of Play/Bag were one merged row with no way to tell which
die was in which - split back into three real `.zone` sections. Also
ported `../dieHelpers.ts`'s `groupDice` (adapted for v2's Die shape,
same collapse-when-not-a-rolled-zone rule) so four identical unrolled
Tardigrades read as one "Tardigrade ×4" tile instead of four separate
identical-looking ones - v1 already had this, Dice Kingdom never did.

Separately, this pass also fixed a real numbers bug the zone work made
visible: `GameSetup.SeedTeamDice` (shared v2-engine code, correctly
mirroring v1's actual "every card's dice sit Unpurchased until bought")
put ALL 4 copies of both of a player's Characters in Unpurchased - zero
starting owned, contradicting this file's own locked-ish spec ("Character
die-limit 4 (1 starting + 3 purchasable)"). Fixed in
`V2GamesController.Create` (not the shared engine method, since that
"buy everything" behavior is correct for classic Dice Masters): one copy
per Character now starts moved into Bag. A starting Character die is
shuffled into the same Bag as the Tardigrades, not held in a separate
starting hand - can be drawn turn one same as anything else.

## Prior prototype notes (superseded by the above for anything that conflicts)

### Playable prototype (2026-09-02, corrected same day)

**Public, on the deployed site: `/alpha`.** Also mirrored as a Claude
artifact for a private shareable link:
https://claude.ai/code/artifact/bb400774-5a15-4dcd-a586-c4ba64cf04bf
("Instinct Clash"). Same content, two hosts — the artifact is easiest for
this-session sharing, `/alpha` is easiest for "send anyone the link."

**`/alpha` reported broken 2026-09-03** — it was serving the React app
instead. Real bug, not a deploy fluke: `Program.cs` called
`UseDefaultFiles()`/`UseStaticFiles()` *after* `MapControllers()`, and
without an explicit `UseRouting()`, ASP.NET Core auto-inserts routing at
the very start of the pipeline the instant any `Map*()` call exists
anywhere — so `MapFallbackToFile`'s endpoint matched every extension-less
path (`/alpha`, `/alpha/`) before static files ever got a turn, and static
file middleware deliberately defers to an already-matched endpoint. Only
extension-less nested paths broke; `/alpha/index.html` worked the whole
time, and the site root only ever looked fine by coincidence (root's
fallback and root's real default file are the same `index.html`). Fixed
by adding an explicit `UseRouting()` after `UseStaticFiles()` — confirmed
against a minimal repro before touching the real file, then against the
actual built `wwwroot` (root, `/alpha`, `/alpha/`, an API route, a missing
path, the exception-handling middleware) and the full test suite (580
Engine + 10 Api tests, unchanged). Pushed; give the Cloud Build trigger a
few minutes to roll out before checking `/alpha` again.

Self-contained pass-and-play two-player game implementing the core loop
end to end: draw/roll/reroll, field/purchase (spending energy dice),
attack/block combat, KO, deck-out and life-total loss. Deliberately **zero
per-creature abilities** — only the single flat Champion passive exists —
so playtesting stays on the system, not any one card's power level.

Built independent of the real `DiceFight.V2` engine (plain client-side JS
served as a static file, not a `GameConfig`) — fastest path to something
anyone can open with zero setup. If v3 solidifies, porting this into an
actual `GameConfig` on the v2 spine is the natural next step.

**Reflects the Champion correction above**: Champion is flavor + one flat
passive only, never a die. Each team carries one **Character** (own
fielding/purchase cost, stats pulled straight from `CARD_INSPIRATION.md`)
— Honey Badger (Claw), Hippopotamus (Shell), Osprey (Wing), Barn Owl
(Eye) — plus 4 Tardigrades, now correctly **free to field** (was 1).

**Numbers invented to make it playable, none locked:** draw 4/turn, 20
life, Character die-limit 4 (1 starting + 3 purchasable), and one flat
passive per Champion — Lion (Claw): +1 ATK to all your dice; Armadillo
(Shell): +1 DEF; Golden Eagle (Wing): fielding costs −1 (min 0); Great
Horned Owl (Eye): Character purchases cost −1 (min 1). Four different
mechanisms deliberately, to see which flavor of "always-on edge" people
actually notice turn to turn. Champion/Character/Tardigrade animals were
all picked distinct from each other and from the 45 `CARD_INSPIRATION.md`
picks, so nothing in the roster reads as a placeholder for something
already designed.

**Now actually verified**, not just traced: no `claude-in-chrome` in this
environment, but headless Chromium via Playwright works once its shared
libraries are supplied manually (`~/.cache/ms-playwright` and the .NET SDK
persist across sessions; the extracted `.deb` libraries don't — redo the
`apt-get download` + `dpkg-deb -x` step each session, recipe kept in the
`dicefight2026-dev-environment` memory). Ran a full click-through against
the actual deployed file (`web/public/alpha/index.html`, not just the
artifact copy) with screenshots at every step: champion picker, free
Tardigrade fielding (instant, no prompt), paid Character fielding (correct
cost, correct dice consumed), a purchase attempt with insufficient energy
(correctly detected and backed out instead of getting stuck), combat
resolution (correct damage math), and turn handoff (board state persists
correctly). Zero console errors. Earlier passes were manual code traces
only and caught two real bugs that way (payment-selection priority, a
stale block-selection reference) plus a third fix this pass (a
zero-energy die was selectable as "payment," silently wasting it) — this
verification ran *after* all three fixes, on the corrected code.

See `PARKED_IDEAS.md` for a separate list of unvetted brainstorm items —
mechanics ideas offered in passing, not yet weighed against any of the
above. See `CARD_INSPIRATION.md` for a sourcing pass through the DPS
catalog: ~50 buildable cards sorted into the four energy types, each
reskinned to an animal with a symbol idea, plus an Affiliation naming/tag
menu.

## Ported from /game: auto-skip a no-op combat (2026-09-04)

Same fix as `/game`'s (DESIGN_LOG.md, 2026-09-03): `CombatEngine.
DeclareAttackers`/`DeclareBlockers` unconditionally enter `AssignBlockers`/
`ActionGlobalWindow` regardless of attacker/blocker count (lines 56/89) -
on purpose, that window exists independent of whether anyone attacked -
so a new effect in `DiceKingdomPage.tsx` auto-submits the empty answer
client-side instead, via the same `runQuiet` pattern (swallows the
expected 403 from whichever seat's browser doesn't hold the token this
particular auto-skip needed).

**A real bug found while wiring this up, not introduced by it, and NOT
fixed here**: `AssignCombatDamage` requires the caller to resupply the
exact block assignment (`assignment.BlockersOf(attacker.Id)` - see
`CombatEngine.cs` line 180) because `CombatAssignment` is never stored
server-side (`V2GameSession` only carries `PendingQueue`, no equivalent
field - confirmed by reading the class, not guessed). The existing
"Resolve Combat" button already read this from purely local React state
(`blockAssignments`) populated only by the DEFENDER's own `BlockPanel`
clicks - in a real two-browser game, the ATTACKER's browser is a
separate React tree that never sees those clicks, so its own
`blockAssignments` stays empty regardless of what was actually blocked.
The auto-skip fix above only fires when that same local state is
*already* empty, so it doesn't make this worse - but a real block, in a
real two-browser game, would submit as if unblocked today, in both v1
and v2. Same shape as the fix v1's own multiplayer stage 3 (the Range
handshake) already solved once: hold the pending assignment in the API
session layer, not client state, so the second party's request is what
actually carries it forward. Flagged for the user rather than fixed in
this pass - it touches both engines' API layers and deserves its own
session, not a bolt-on to an already-long one.

## Ported from /game: the whose-turn color cue, plus a real bug it exposed (2026-09-04)

Same green (your move)/amber-grey (waiting, never red) cue as `/game`'s
(DESIGN_LOG.md, 2026-09-03), applied to the lifebox, the phasepill, and
the acting player's whole board (a bonus of the CSS shape - `.turn-mine`/
`.turn-waiting` as bare classes style whatever carries them, not just
the lifebox they were written for, so the outer board wrapper picks up
the same outline for free).

**Found while wiring it up**: the old inline lifebox highlight only ever
checked `game.activePlayerId === game.playerOne.id` - playerTwo's box
had no active-state styling at all, in either color. New `LifeBox`
component takes `activePlayerId` generically and is used for both, so
this can't recur by construction (one component, not two copies of the
same inline JSX to keep in sync).

908 tests pass - CSS/component changes only.

## Real structural layout fix: a rail, not just isolated CSS patches (2026-09-04)

Direct pushback, and fair: the last several rounds ported /game's CSS
fixes without ever adopting its actual STRUCTURE - Dice Kingdom stayed a
single narrow column, "Draw" sitting in the `.controlcenter` strip
between the two boards read as sitting in the middle of the board
itself, and Champion sat inline ahead of each board's Field Zone, which
(direct feedback) can't work anyway since Field Zone and the Attack Zone
need to line up directly across from each other.

Adopted /game's real two-column shape this time
(`.app-layout.game-layout`'s main-column + side-column), not just its
colors: new `.dk-layout` grid (`minmax(0,1fr) 280px`), `.dk-main`
holding just the two boards' die zones, `.dk-rail` holding both
`ChampBanner`s and everything that used to be `.controlcenter` -
pendingChoice, BlockPanel, Resolve Combat, and the whole turn-control
actionrow (Draw/Roll/Field/Purchase/Attack/End Turn). `ChampBanner`
extracted as its own component (was inline JSX inside `renderBoard`,
duplicated per board) and widened `.dicekingdom` to 1100px to give the
rail room - was 940px, sized for a single narrow column.

Verified with headless Chromium: `.dk-rail` holds both Champion banners
and zero live inside either `.playerboard`, `Draw`/`Roll` render inside
the rail rather than between the boards, zero console errors through
Draw. 908 tests pass - CSS/component-position only.

**Known follow-up, not done here**: the die zones themselves don't yet
use the wider main column - `.dierow` still wraps at its old narrow
width, leaving visible blank space to the right of each zone at 1100px.
Same category of gap as the sideboard/ribbon rounds on `/game` - the
structural piece (rail exists, holds the right things) is real and
verified; using the reclaimed width well is a separate pass.

## Mirrored mats + a real shared Attack Zone (2026-09-04)

Direct, blunt feedback after the rail move: "the rest still looks
nothing like Dice Fight. For one, the play areas are not mirrored...
They need to face each other. There is no attack zone. Used Pile and
Out of Play are taking up vertical spaces, when they should be on
either side of the Reserve Pool. Just. Make it. Like. Dice Fight." Every
one of those is a real gap this session's earlier rounds never actually
closed - the "mat" restructuring for /game (the round that fixed its own
`.mat`/`.mat.mirrored` grid) never got ported to Dice Kingdom at all;
`renderBoard` was still one linear stack of `<div className="zone">`s in
source order, `mirrored` wasn't even a parameter.

Ported /game's real `.mat`/`.mat.mirrored` CSS grid verbatim (App.css
lines ~932-994), sized down to Dice Kingdom's smaller zone set (no
Prep/Intimidated/staging columns): `grid-template-areas: "field field
field" / "used reserve outofplay" / "bag bag bag"`, with `.mat.mirrored`
reversing the row order so Field sits at whichever edge is closest to
the opposing mat. `renderBoard(playerId, mirrored)` now wraps its five
zones in `<div className="mat-slot mat-X">` cells instead of one flat
list. Pulled the old per-player "Attack Zone" block out entirely -
Dice Fight's Attack Zone was never a per-player thing, it's the shared
lane both players' attackers land in - and added a new
`renderAttackZone()` (reads `game.dice.filter(d => d.zone ===
"AttackZone")` across BOTH players, returns null when empty) rendered
once, between the two `renderBoard()` calls in `.dk-main`
(`renderBoard(opponentId, true)`, `renderAttackZone()`,
`renderBoard(you, false)`) - a real shared combat lane between the two
mats, not a slot glued to whichever board rendered it.

Verified with headless Chromium (two browser contexts): measured actual
`getBoundingClientRect()` positions, not just eyeballed a screenshot -
opponent's Field Zone sits directly above "your" Field Zone (adjacent,
facing each other, confirmed by comparing `.mat-field`'s top offset on
both mats), Used Pile/Out of Play sit left/right of Reserve Pool on both
mats (confirmed by `.mat-used`/`.mat-outofplay` left-offsets flanking
`.mat-reserve`'s), and `.attackzone` is absent on an empty turn 1
(correct - nothing to show yet) but renders with the attacker's tile
once a die is actually pushed into AttackZone via a real Draw -> Roll ->
Field -> Proceed to Attack -> Confirm Attackers sequence. 908 tests
pass - CSS/component-structure only, no engine or API changes.

## Real reuse of v1's combat lane and 3D die cube, not another re-derivation (2026-09-04)

Direct feedback on the mirrored-mats round, and the sharpest version yet
of a complaint that's recurred all session: "I didn't see a visual
divider in the attack zone... In Dice Fight we had one that was blue on
one side and orange on the other. And might as well use the same die
visualization (and animation, since we have it) here as well... Can we
also get some borders around the different zones? In fact, maybe just
tear down this whole thing, COPY THE ENTIRE DANG UI from Dice Fight, and
then make it work with the Dice Kingdom back end? Because we are still
just incrementing every time." Right diagnosis: the flat attacker list
`renderAttackZone()` shipped last round was a re-derivation of what
../CombatLane.tsx already solved (attacker/blocker columns either side of
a divider seam), and every rolled-zone die on the mat was a plain text
badge, never the real 3D cube ../DieCube.tsx already draws with a working
roll animation.

Literal byte-for-byte reuse of v1's components turned out not to be
possible without also changing the C# API - checked directly by diffing
v1's `Die`/`CardDef` (types.ts) against `dicekingdom/types.ts`'s V2
counterpart, and they're a real, deliberate difference (V2Dtos.cs's own
remarks), not just drift: v1's `Die` needs a `status` field
(Energy/Character/SidekickCharacter/Action) plus a per-level card lookup
to know what it's showing; V2's `Die` already carries the true,
modifier-inclusive `effectiveAttack`/`effectiveDefense` and
`energySymbolId` directly, and `isTardigrade` instead of a status
string. So the actual move, and the honest reading of "copy the whole
UI": port v1's real rendering components into `dicekingdom/` and adapt
their internals to V2's simpler shape, rather than either re-deriving a
third version from scratch again or rewriting the engine's DTOs to force
an exact match (out of scope, much bigger, not what was asked).

New files, each a direct port of its `../` counterpart:
- `dieFaces.ts` - the six-face table for the 3D cube. Genuinely simpler
  to build than v1's copy since V2 already resolves the true stats
  server-side; the one real content piece is Tardigrade's locked spec
  from `DiceKingdomConfig.cs`'s `TardigradeDie` (two L1 0A/1D, two L2
  1A/1D, one L3 "Bulwark" 1A/3D, one "Surge" - a pure Wild-energy face,
  no character stats at all), which isn't derived from a CardDef at all
  since Tardigrade dice have no cardId.
- `DieCube.tsx` - identical geometry/animation to v1's; the only real
  change is `faceIcon()` resolving one of Dice Kingdom's own SVG
  components (ClawIcon/ShellIcon/WingIcon/EyeIcon, plus a new WildIcon
  in `icons.tsx` for Surge) instead of v1's `<img src>` GameIcon.
- `dieHelpers.ts` - just `dieLabel`/`characterFaceInfo`, trimmed to what
  `CombatLane.tsx` needs (no per-level lookup - straight from the die).
- `CombatLane.tsx` - the real attacker/blocker lane with the blue-to-
  orange divider seam, ported near-verbatim. The one simplification: v3
  has no gang-blocking (`BlockPanel` assigns at most one blocker per
  attacker), so `assignments` is always zero or one blocker per
  engagement rather than v1's arbitrary-many.

`renderAttackZone()` now renders `<CombatLane>` (fed the same
`blockAssignments` state `BlockPanel` already builds) instead of a flat
die list. `DieTile` now renders a real `<DieCube>` for anything in a
rolled zone (Field/Reserve/Attack) instead of a flat stat badge -
piles (Bag/Used Pile/Out of Play) stay flat chips, matching v1's own
ROLLED_ZONES-gated distinction. Added zone-tint borders
(`.zone-field`/`.zone-reserve`/`.zone-used`/`.zone-bag`/`.zone-outofplay`)
recolored onto Dice Kingdom's own palette rather than reusing v1's
red/blue faction hues verbatim, plus the full `.combat-lane`/`.lane-*`/
`.die-cube*` CSS ported from App.css.

Verified with headless Chromium, two real browser contexts holding
opposite seats (not one tab pretending to be both - this session's
standing lesson about `DeclareBlockers`-shaped actions): A fielded and
attacked with a Tardigrade, B's browser showed `.combat-lane`/
`.lane-seam` with a real `<DieCube>` for the attacker, B confirmed an
empty block ("Confirm Blocks" with nothing assigned), and the unblocked
1 damage landed on B's life total (20 -> 19) after both browsers' polls
caught up - confirms the visualization isn't just decorative, it's
reading the same real combat state the engine resolved. One test-script
bug caught and fixed along the way, not an app bug: reloading a joined
browser loses its already-consumed one-time invite URL (the app has no
resume-from-sessionStorage-alone path), so the verification script polls
instead of reloading. 908 tests pass - CSS/component changes only.

**Deliberately left alone this round**: the rail's turn/action controls
(`TurnRail`-equivalent inline logic), `BlockPanel`, the pending-choice
chips - these already work and weren't part of the complaint. "Copy the
entire UI" was scoped to what was actually broken (the divider, the die
visualization, zone borders), not a wholesale rewrite of working,
already-verified control flow.

## Server-side fix: stat modifiers only apply in play, and a real screenshot-driven layout pass (2026-09-04)

Two things landed together, both from the same message. First, a real
correctness bug the user caught by reading a screenshot closely: a
Reserve Pool die was showing `effectiveAttack`/`effectiveDefense` with
Champion passives already baked in, before the die was ever fielded.
"We probably don't want the computed attack stats to show up on the die
when it's in the Reserve Pool... applied and static buffs are not a
guarantee - the Champion's ability could get turned off, or another
boost it may be getting from a character could disappear when that
character is KO'd. I should be making the choice to field or not based
on the die's _actual_ stats." Checked `V2Dtos.cs`'s `V2DieDto.From` and
confirmed it: `QueryEngine.GetAttack`/`GetDefense` (continuous modifiers
included) ran unconditionally for any die showing a character face,
regardless of zone - a real bug, not a documented design choice; nothing
in Phase 1's Champion plan called for modifiers to apply outside of
play. Fixed by gating on zone: `FieldZone`/`AttackZone` (in play) get
`QueryEngine.GetAttack`/`GetDefense` (modifiers included); every other
zone gets `QueryEngine.GetBaseAttack`/`GetBaseDefense` (the printed
face value plus only one-shot `AppliedModifiers`, no continuous team
auras). Verified directly against the wire data (not the DOM): a rolled
L2 Tardigrade sitting in the Reserve Pool now reports 1/1 (its true
printed stat) under a Lion (+1 ATK) Champion, and reports 2/1 only once
actually fielded into the Field Zone. 908 tests pass - this call site
had no existing test coverage asserting the old (wrong) behavior.

**Recorded, not built this round**: a hover/tap breakdown of WHERE a
buff or debuff on an in-play die's stat is coming from ("nothing more
frustrating than wondering why a die you thought had 8 attack suddenly
has only 3"). Real, worth doing, but `IDieStatModifier`/`StatAura` etc.
carry no source/label today (`AppliesTo`/`GetDelta` only) - needs a
modifier-breakdown API shape, not a client-side guess. Next session.

Second: the user pasted an actual screenshot of `/game` and said,
bluntly, "make it look like this" - the sharpest, most concrete version
yet of a complaint that ran through the whole session. Direct structural
gaps checked against the screenshot and fixed:
- No step ribbon at all -> ported `StepRibbon.tsx` (`dicekingdom/
  StepRibbon.tsx`), step ids grouped since V2's `currentStepId` is
  finer-grained than v1's `currentStep` (three real ids inside Attack).
- Title/description/How-to-play/a full-width life+phase topbar sat above
  the board, permanently - none of that exists once a v1 game is live
  (title/nav lives in a slim header outside the game view entirely, How
  to Play is a modal-opening button). Removed the title block from the
  live view; `.how` is now a small collapsed toggle in a `.dk-titlebar`
  row next to the ribbon, not a full-width panel.
- Life totals moved off the table into the rail: `.active-line` (Active
  + Invite, one line) then `.life-panels` (a real 2-column grid, ported
  from `TurnRail.tsx`), both above the `ChampBanner`s (kept - v3-only,
  v1 has no Champion concept so the screenshot has nothing to compare
  against here).
- The mat grid was still a scaled-down 5-zone version, not the real
  thing: Out of Play was flanking Reserve Pool as its own column
  (direct feedback: "Out of Play is on the Right side") when v1 actually
  stacks it in the LEFT column with Used Pile/Bag; Prep Area didn't
  exist as its own zone at all ("No Prep Area at all") because an
  earlier round had merged it into Reserve Pool display for being
  "confusing to show separately" - reverted per direct instruction, it's
  its own zone now, matching v1's real 9-zone grid (`field`/`used`/
  `reserve`/`prep`/`outofplay`/`bag`/`drawn`/`carried`, minus
  `intimidated` - v3 has no such rule, so that grid cell is just `.`,
  explicitly empty CSS grid syntax, not a fabricated zone).
- The combat lane only rendered when an attacker existed ("Still no
  Attack Zone" - it disappeared entirely most of the turn). Now always
  renders, matching v1: `CombatLane` itself draws three "no blocker"/
  "open slot" placeholder columns when nothing's declared.

Verified with headless Chromium: `.mat-used`/`.mat-outofplay` share a
left-edge x-offset (same column) rather than flanking `.mat-reserve`,
`.mat-prep` sits right of Reserve Pool, `.combat-lane` is present on a
fresh turn 1 with zero attackers, `.step-ribbon` and no `<h1>` in the
live view. 908 tests pass - CSS/component-structure only besides the
one C# fix above.

## Three real gaps in the previous round, fixed - plus a real V2 log (2026-09-04)

Same message, three more concrete things checked against the screenshot,
none of them excuses: "There's a big white space at the top... is that
where the character roster should be? The right pane only has a button,
not the full step description. There's no log."

1. **The white space was exactly that** - the Unpurchased roster/
   purchase panel only rendered `isYourTurn && playerId === you && step
   === "main"`, so it was blank for the opponent's board always and for
   your own board most of the turn. Ported v1's real behavior: `<details
   className="roster" open>` always renders for both boards (matching
   `../PlayerBoard.tsx`'s own roster exactly), showing every unpurchased
   card regardless of whose turn it is; only the Buy button's
   `clickable` state is still gated to "your board, your turn, Main
   step" - the list itself is always there to check.
2. **The bare button** - `controlcenter` went straight from the
   pendingChoice/BlockPanel ternary into plain actionrow buttons with no
   step context at all, unlike `../TurnRail.tsx`'s Now panel (title +
   one-line guidance). Added a `STEP_GUIDANCE` map (mirrors
   `TurnRail.tsx`'s own STEP_GUIDANCE/ATTACK_SUB_STEPS text, collapsed
   to V2's coarser step set) and a `.now-header` block that renders
   above whichever contextual panel is active, always, not tied to one
   ternary branch.
3. **No log** - a real, structural gap, not a display oversight: V2's
   `GameState` had no `Log` field at all, `TurnEngine.cs`/
   `CombatEngine.cs` never called anything like v1's `LogEvent`, and
   `V2Dtos.cs` had nothing to expose. Added the whole path, mirroring
   v1's shape exactly: `Model/GameLogEntry.cs` (V2's own copy - can't
   reuse v1's record, different namespace/type even though identical
   shape), `GameState.Log`/`LogEvent`/`NameOf` (same 200-entry cap), a
   `V2GameLogEntryDto`, and `Log` on `V2GameStateDto`. Call sites added
   at the real action boundaries - not v1's full per-die-roll
   granularity, but every player-visible thing: draw count, roll,
   reroll (or "takes no reroll"), purchase, field, declare attackers,
   declare blockers, unblocked damage landing on the player directly,
   KO, end turn. `dicekingdom/MatchLog.tsx` is a straight port of
   `../MatchLog.tsx`, wired into the rail below `.controlcenter`.

Verified end to end with headless Chromium, not just that each piece
renders: fielded a Tardigrade and read back `.roster[open]` (both
boards), `.now-title`/`.now-guidance` text, and the live log producing
real lines ("Lion draws 3 dice.", "Lion rolls.", "Lion fields a
Tardigrade.") - confirms the log is reading real engine events, not a
static string. 908 tests pass - the new `LogEvent` call sites had no
prior test coverage asserting their absence.

## Roster mirroring bug (again), compact roster chips, and a real theme override (2026-09-04)

"Oh for heaven's sake... The unpurchased roster for the opponent is now
in the middle of the dang play area between field zone and attack zone
again. Any why are they so big? ... Still the huge gap on the top. At
the very least can we go with the dark theme?" Diagnosed by measuring
the live page rather than guessing again (`.roster`'s `getBoundingClientRect()`
against `.mat`'s and `.combat-lane`'s): confirmed all three.

1. **Roster position** - the exact bug class this session already hit
   and fixed once for `/game`'s own roster (`DESIGN_LOG.md`): rendered
   as a fixed mat-then-roster JSX sequence regardless of `mirrored`, so
   it always landed BELOW the mat - which for the mirrored (opponent)
   board is the edge next to Field Zone and the shared Attack Zone
   (mirrored rows run the opposite order), not the outer edge away from
   it. `/game` fixed this with CSS `order` (its DOM order is fixed,
   flex `order` repositions per `mirrored`); Dice Kingdom's `renderBoard`
   fully controls its own JSX, so the actual fix is simpler - swap which
   literally renders first, `roster` then `mat` when `mirrored`, `mat`
   then `roster` otherwise.
2. **Size** - the roster reused the same `.dietile` component as an
   in-play die on the mat (94×166px stacked card), when it's reference
   content glanced at constantly, not the focal point a rolled die is.
   New `.roster-chip` - a single-row compact pill (icon, name, cost,
   ×left) - replaces it; confirmed via measurement, 166px tall down to
   28px.
3. **The gap at top** - not a separate bug, the same one: with the
   roster correctly repositioned to the outer edge AND shrunk to a
   compact row, the opponent's board now opens with a small roster row
   immediately below the ribbon instead of the mat's mostly-empty
   Bag/Drawn/Carried row filling that space alone.
4. **Theme** - a real accessibility complaint ("this light, faded stuff
   is horrible for people who don't do well with colors"), not a
   preference one, and the site had no way to get dark mode besides the
   OS setting. Added an explicit three-state theme (`system`/`light`/
   `dark`) to `index.css` and `dicekingdom.css`: every existing
   `@media (prefers-color-scheme: dark)` block gained a
   `:root:not([data-theme="light"])` guard (system dark still applies
   unless overridden to light) plus a parallel `:root[data-theme="dark"]`
   block (wins regardless of system preference). New `ThemeToggle.tsx`
   exports `useTheme()` (persists to `localStorage`, applies the
   `data-theme` attribute) and a toggle button. Real bug caught in this
   same pass: the toggle button only lived inside the live-game view, so
   applying dark then reloading straight back to the pre-game setup
   screen (where nothing was mounted to reapply the attribute) silently
   reverted to system - fixed by calling `useTheme()` unconditionally at
   the top of `DiceKingdomPage`, before either screen's early return,
   confirmed by reading `data-theme` back after an actual page reload
   (not just after the toggle click).

Verified with headless Chromium: `.roster`'s bottom edge sits above
`.mat`'s top edge for the opponent board (not between `.mat` and
`.combat-lane`), roster chips measure 28px tall, and `data-theme`
persists across a real `page.reload()` (the bug above would have shown
green right up until this specific check). 908 tests pass - frontend/
index.css only, no engine changes this round.

## Match-table redesign, round 2 (2026-09-04)

User didn't like the board's existing layout and handed over a Claude
Design mockup (`design_handoff_match_table/`, a variant of `/game`'s own
match-table redesign - same README/`.dc.html` shape, `signal`/`portrait`/
`ribbon` variants) as the target look. Two new v3 rules confirmed at the
same time, both already matched by the current engine/data
(`DiceKingdomConfig.cs`) with no code change needed: a Champion carries
no die and is never fielded (already true), and a Tardigrade die's faces
may mix a character stat with an energy symbol on the same face - not
actually exercised by any current face (every real Tardigrade/Character
face is purely one or the other), so `CubeFace` in `dieFaces.ts` was
deliberately left as a `character | energy` union rather than building
hybrid rendering nothing exists to show yet.

Rebuilt `DiceKingdomPage.tsx`'s layout + `dicekingdom.css` to match the
mockup, keeping all the real plumbing from the previous round (API calls,
selection model, seat/invite, auto-skip, block assignment) untouched:

- **Real 3-column grid** (`.dk-layout`, `grid-template-areas`): a
  sideboard, the board column, and the rail share the SAME three grid
  rows (opponent / combat lane / you) across all three columns. This is
  what puts the opponent's Champion box directly under the life panels
  and the local player's Champion box with its top edge on the combat
  divider (README's exact spec) with zero JS measurement - a CSS Grid
  row auto-sizes to the tallest content assigned to it in ANY column, so
  the row boundary between "lane" and "you" IS the divider position by
  construction. Arguably a cleaner solution than the mockup's own pixel-
  offset hack, which its README explicitly flags as fragile.
- **Sideboard** - Basic Actions/Global Abilities render as real, empty
  panels (Dice Kingdom has designed neither yet - user's call, "leave
  those sections blank for now") rather than being omitted from the
  grid, so adding real content later is a content change, not a layout
  one. A third panel, "Energy in your pool," shows the local player's
  Reserve Pool energy chips (not in the original Dice Fight mockup's
  sideboard, but present in the Dice Kingdom-specific screenshot the
  user attached mid-session as the real target).
- **Roster strip** - portrait cards (mockup's chosen variant) instead of
  the old collapsible-`<details>` pill list; always visible (real
  feedback logged in the previous round, kept). Short here by
  construction - Dice Kingdom's roster is a Champion + 2 Characters, not
  Dice Masters' 8.
- **Bag inspector popover** - was a plain expanded pile; now a button
  ("click to inspect") that reveals contents grouped by card, local
  player's opens upward via `.bag-popover.up/.down`.
- **Real roll animation** - the biggest functional gap. Ported
  `useDiceRoll.ts` and `animateRolledDice` verbatim from `../App.tsx`/
  `../useDiceRoll.ts` (flight + settle CSS transitions, no physics),
  wired into `run()` so every server call that might have rolled dice
  (Roll, Reroll, a future card effect) triggers it automatically by
  diffing before/after state - same mechanism v1 uses. Verified via
  screenshot mid-flight: dice genuinely tumble off the resting face
  before settling, not just popping to the rolled result.
- **Champion box** redesigned from a horizontal banner (`.champbanner`,
  sat inline above each board) into a rail panel (`.championbox`) with
  a role label, the champion's name, and its passive as a note.
- **Selected die panel** added to the rail (name + `L{n} · {a}A/{d}D`),
  layered on top of whichever contextual panel/action-row was already
  driving the real buttons below it.
- Dashed border on Out of Play, a short "yours/theirs · moves to Used at
  end of turn" note under it, matching the mockup's low-prominence
  treatment for a zone that's rules-important but low-traffic.

**Real bug found and fixed along the way**: `index.css`'s `#root` sets
`text-align: center` (an un-cleaned Vite template default); every other
page resets it via `.app`'s own `text-align: left`, but Dice Kingdom
renders standalone with no `.app` wrapper (`Root.tsx`), so the center
alignment leaked through uncontested. Mostly invisible before this round
because the existing components that cared (`.dietile`, `.roster-chip`,
`.champ-opt`) all set their own explicit `text-align: center` - only
became visible once `.roster-head` (this round's new left-aligned label)
rendered dead-center over a left-aligned row beneath it. Fixed with an
explicit `text-align: left` on `.dicekingdom` itself, same fix `.app`
already has.

Kept deliberately unbuilt this round: hybrid character+energy die faces
(no data exercises them yet, see above), Global Abilities' "Pay & use"
flow (no Globals exist yet), Spin up/down on a fielded die (v3 has no
such action - a die's level comes only from rolling, unlike v1's manual
spin, so the mockup's Spin buttons were dropped rather than faked
against a nonexistent endpoint).

Verified with headless Chromium against the real running API (not just
`tsc`/`vite build`, both clean): a full click-through (champion pick →
Draw → Roll → Bag popover → Continue to Main → select a rolled die) in
dark mode, screenshotted at each step, zero console errors. Confirmed
the roll animation actually tumbles mid-flight, the Bag popover opens
with real grouped contents, the Selected Die panel and Energy-in-pool
chips populate from real data, and the Champion-box/divider alignment
holds without any measured offset.

## Match-table redesign, round 2 fixes (2026-09-05)

Direct feedback on the deployed round-2 page, three issues:

**"Prep Area doesn't fill up the whole area" / "a big empty space" -
a real bug.** `.mat`'s grid-template-areas left a `.` (empty) cell below
Prep Area - v1's leftover Intimidated slot, which v3 has no equivalent
for - so Prep Area sat only one row tall next to Reserve Pool's two-row
span, with a dead gap underneath it. Fixed by having `prep` span the
same two rows `reserve` does; the two boxes now read as one even pair
instead of Prep looking short with unexplained empty space below.

**"Dull... like I have my brightness turned way down" - a real design
gap, not a bug.** The previous round layered Dice Kingdom's panels on
the site's shared `--bg`/`--code-bg`/`--border`/`--text` tokens (docs-
tuned, low-contrast: panel background sat ~3% lighter than the page
background in dark mode). Replaced with a fully self-contained palette
scoped to `.dicekingdom` - panels now sit meaningfully lighter than the
page (which gets its own radial-gradient background instead of showing
whatever the host page had), borders and text both bumped well past the
site's values, and zone tint alphas raised from the original 0.06-0.2
range to 0.15-0.26 so each zone reads as a real color, not a smudge.
Left four stray `var(--bg)`/`var(--code-bg)` references broken by the
token removal (`.btn`, `.ribbon-chip.current`, `.roster-chip.picked`,
`.dietile .chip-count`, `.chip`) - added a themed `--on-fill` token for
the "text on a solid accent fill" cases and pointed the rest at
`--panel-bg-strong`/`--tile-bg`.

**"Everything stretched vertically... the box around the dice seems a
bit too big"** - `.dietile` (94px) and its 40px `DieCube` were sized
close to the reference's own dice but with more padding around them;
trimmed to 78px/34px (roster chips 82px→72px, icons down to match), and
tightened `.mat`'s gap (8px→6px) and zone header margins to read more
like the reference's compact 1420px-wide table.

Verified with headless Chromium in both dark and light (color-scheme
emulated both ways, not just the toggle button): Prep Area's box now
measures the same height as Reserve Pool's, zero console errors on a
full click-through, `tsc -b`/`vite build` clean.

## Match-table redesign, round 2: the actual root cause (2026-09-05)

The round-2 fixes above (Prep Area grid, palette, tile sizing) all
landed and were confirmed real, but the user reported it "still looks
the same - dull and vertical" with "still a big whitespace at the top."
Every screenshot taken to verify the previous rounds was quietly wrong
in the same way, and it took checking `#root`'s own CSS to find it:

**`index.css`'s `#root` is a hardcoded `width: 1126px`.** `/game` and
`/teambuilder` opt out via `#root:has(.game-layout), #root:has(.team-
builder-layout) { width: min(1800px, 100%) }` in `App.css` - Dice
Kingdom was never added to that list, so its whole 1580px-wide 3-column
grid was being squeezed into 1126px this entire session, on both the
deployed page and every local screenshot taken to check it (confirmed:
`.dicekingdom` measured 1124px wide even in a screenshot taken at a
1600px viewport - the exact number was sitting in this file's own
debug output from round 2 and wasn't connected to the cause until now).
That's what "stretched vertically instead of horizontally" actually
was: the reserve pool column and other flexible zones were being
crushed sideways the whole time, no matter how the CSS Grid itself was
tuned - a content-and-layout problem masquerading as a color problem.

Fixed in two parts, both needed: (1) added `#root:has(.dicekingdom)` to
`App.css`'s existing override list, and (2) a second, subtler bug this
surfaced - `#root` is `display: flex; flex-direction: column`, and a
flex item with an AUTO cross-axis margin (`.dicekingdom`'s own `margin:
0 auto`, meant for ordinary block-level centering) opts OUT of the
container's default `align-items: stretch` and shrink-wraps to its
content's width instead, regardless of `max-width`. `.app` (used by
`/game`/`/teambuilder`) already works around this with an explicit
`width: 100%` once `#root` is widened; `.dicekingdom` got the same
treatment. Fixing only (1) was verified insufficient on its own -
`.dicekingdom` still measured ~1096px inside a genuinely-widened
1800px `#root` until (2) landed too.

Net effect, confirmed via `getBoundingClientRect()` before/after at a
1920px viewport: `.dicekingdom` went from 1124px → 1580px (its real
max-width), and the inner grid from ~1096px → 1548px. Screenshotted in
both light and dark after the fix - the reserve pool column and other
previously-crushed zones now have real width, reading as the wide,
horizontal table the reference always was rather than a tall, narrow
one. `/game`'s own landing page reloaded and screenshotted afterward to
confirm the shared `App.css` change didn't regress it (still renders at
its normal 1126px, untouched - the new rule is purely additive via
`:has()`).

**Lesson for next time a "does this match the reference" complaint
doesn't move after a plausible-looking fix**: check the actual rendered
width/DOM geometry via `getBoundingClientRect()` before iterating on
the CSS inside the suspect component again - two straight rounds of
real, verified color/spacing fixes couldn't have worked, because the
box they were all happening inside was never the size the CSS assumed
it was.

## Match-table redesign, round 2: the "dull" label text (2026-09-05)

With the width bug fixed, user confirmed "feels much more horizontal
than vertical" but "still looks dull." Widened the search past the
panel/border/background tokens (already bumped twice) to how secondary
text was being dimmed: 37 separate `opacity: 0.4-0.85` declarations
across the file, on every zone header, roster cost, life label,
champion role tag, log line, etc. Opacity doesn't just lower contrast,
it visually blends the text WITH the background behind it - on a dark,
fairly monochrome panel that reads as a hazy, washed-out film over
everything, on nearly every label on the board at once. That's
probably what "dull" was actually pointing at more than any single
color value.

Added a third text tier, `--text-dim` (solid color, not translucent -
`#9198b0` dark / `#6e7488` light, between `--text` and the panel
background), and converted 21 of the 37 to use it instead of opacity:
every zone box header (`.zone h4` - the single highest-traffic one,
appears on every zone on both mats), roster cost/count, life/champion-
role labels, the Now panel's eyebrow, rail panel headers, log line
numbers, bag popover text, lane labels/hints, and the selected-die
stat line. Left opacity alone where it's a genuine state fade rather
than permanent secondary emphasis: disabled buttons, past/upcoming
step-ribbon chips, the unblocked-attacker pulse animation, and the die
face's card-art texture placeholder.

Verified with headless Chromium (dark, 1700px viewport, mid-roll so
real die faces are showing): zone headers and secondary labels now
read as legible solid grey-blue rather than faded, `tsc -b`/`vite
build`/`oxlint` all clean, full click-through zero console errors.

**Same-day correction**: the `--text-dim` pass above overcorrected.
User sent an actual side-by-side (reference vs. deployed) and named the
exact tell: the sideboard's "Basic Actions"/"Global Abilities" headers
(promoted to full `--text-h` in the very first token rework) read as
bright and alive, while every OTHER section title - `.zone h4` (Field,
Bag, Used Pile, ...), `.roster-head`, `.life-label`, `.championbox-
role`, `.rail-panel h3` (Log), `.lane-label-mid`/`.lane-slot-hint` - had
just been moved onto the new `--text-dim` tier and read as "inactive"
by contrast. Checking the actual reference confirms it: zone/panel
TITLES are uniformly bright in the source design, same weight as
headers - only genuine fine print below a title (costs, counts, hints,
stat lines) is dimmer. `--text-dim` was the right tool but had been
applied to the wrong tier of text; promoted the 9 title-level cases
back to `--text-h`, left the ~12 true fine-print cases (rc-cost/rc-
left, zone h4's count, dietile counts, log-seq, bag-hint, selected-die-
stats, lane-die-stats, sideboard-sub, now-eyebrow, zone-note) on
`--text-dim`.

Screenshotted after the fix (dark, mid-roll): every section title on
the board now reads at the same brightness as the sideboard's, matching
the side-by-side the user sent. `tsc -b`/`vite build`/`oxlint` clean,
full click-through zero console errors.

## Match-table redesign, round 2: the actual "big blank space at top" (2026-09-05)

Confirmed real bug, found by grepping for `details.how` in the CSS: two
separate `.dicekingdom details.how { ... }` rule blocks existed (one
correct, near the title bar's own rules, scoping panel styling to
`[open]` only; a second, further down the file, unconditional -
`padding: 14px 18px; margin-bottom: 22px; border; box-shadow` applied
even while collapsed). Dead leftover from an earlier page structure
(before "How to Play" moved into a compact title-bar toggle) that never
got deleted when the rest of the block was rewritten - same-specificity
cascade meant the later, wrong rule won regardless of the correct one
still sitting earlier in the file. Deleted the stale block outright.
Measured before/after: `.dk-titlebar` height 78px → 26px, the board's
first row (`.dk-layout`) now starts at y=60 instead of y=112.

Also asked about (not yet touched): "Drawn This Turn" always reads
empty while newly-drawn dice show up under "Prep Area" instead - traced
to `TurnEngine.ClearAndDraw` (`state.MoveToStep`, then `die.Zone =
Zone.PrepArea` - comment at line 32 confirms this is deliberate, "same
as v1"). `Zone.DiceFromBag` ("Drawn This Turn" in the UI) is a
DIFFERENT, mostly-dormant zone only certain card abilities populate
(`DrawToZone` effects - none of the current 8 Characters use one), not
where an ordinary turn-start draw goes. So this isn't a routing bug -
Prep Area is correctly where drawn-and-about-to-roll dice belong per
the v1/v2 rules and per several cards' own ability text ("draw a die
into your Prep Area") - but it's a real, understandable point of UI
confusion given both zones sit on the board as separate boxes with the
newer one staying empty all game. Needs a product decision (rename,
merge back into one display the way an earlier round briefly did, or
just explain it) before touching code - see the next conversation turn.

## Real engine fix: draw routes through DiceFromBag/DiceFromPrep, not PrepArea (2026-09-05)

User's own call on the "Prep Area vs. Drawn This Turn" question above,
stated precisely: since steps stay separated (no auto-advance), a
Clear & Draw's fresh draw belongs in Drawn This Turn, anything already
in Prep Area should move to Carried From Prep at that same moment, and
Roll should land dice straight in the Reserve Pool, not Prep Area. That
description turned out to be exactly v1's real rule (`TurnEngine.
ClearAndDraw`/`Roll` in `DiceFight.Engine`, ported and confirmed line
by line) - v2 never actually implemented it. The `Zone` enum's own
comment already admitted this ("declared here per the frozen list but
not yet routed through... a real gap to close"), and `ConditionEvaluator.
TargetWasKOd`'s comment already asserted the correct behavior in prose
("a plain draw lands rolled dice in the Reserve Pool, not this") while
the actual `ClearAndDraw`/`Roll` code contradicted it. So this was a
confirmed, real engine bug, not just a UI relabeling.

Fixed in `src/DiceFight.V2/TurnEngine.cs`:
- `ClearAndDraw` now sweeps anything sitting in `PrepArea` (a KO'd die,
  or a card's own Prep effect) into `DiceFromPrep` *before* drawing,
  matching v1's exact ordering rationale (a card that Preps a die
  *later in the same step*, e.g. reacting to `DiceDrawn`, must land in
  a freshly-emptied Prep Area, not get swept by this same sweep). Fresh
  draws now land in `DiceFromBag` instead of `PrepArea`.
- `Roll` now reads from `DiceFromBag` + `DiceFromPrep` (was `PrepArea`),
  and - matching v1's Roll exactly - rolls all of them first, then
  moves all of them to `ReservePool` immediately (no separate "rolled
  but not yet placed" zone). `RerollOwn`'s own zone check moved from
  `PrepArea` to `ReservePool` to match.
- `FinishRoll` no longer moves any dice (Roll already did) - it's now
  just the client's explicit "done deciding, advance to Main" call,
  unchanged in every other respect (still fires `TurnStepEntered(Main)`,
  still what the Energize carve-out in `EventBus.Fire` keys off).

`PrepArea` itself keeps its real, narrower meaning: where a KO'd die
lands (`EffectInterpreter.KoDie`, rule 1.5.3.2) and where a card's own
Prep-style effect (`DrawToZone(..., Zone.PrepArea, ...)`) puts a die
mid-turn - never where an ordinary turn's draw goes, now correctly.

Verified: `TurnFactKind.PrepAreaEmpty` (used by Prep-conditional card
abilities like Albatross's "if your Prep Area is empty, draw a die into
it") is now MORE correct as a side effect - it no longer reads "not
empty" just because the active player is mid-Roll like it would have
before.

Updated 10 tests across 5 files that asserted the old (wrong) zone
routing directly: `TurnCycleTests`, `DiceFightClassicConfigTests`,
`DiceKingdomConfigTests`, `RerollOwnTests` (4, including one genuine
behavior-shape rewrite - "rejects a reroll after FinishRoll" now throws
via the `RequireStep` step-guard rather than a zone mismatch, since the
die is already sitting in the Reserve Pool the whole step now),
`EnergizeTests`/`EventBusTests` (manually-constructed test dice fixed
from `Zone.PrepArea` to `Zone.DiceFromBag` so `Roll` actually touches
them), and `V2GamesControllerTests` (the one integration test covering
the whole HTTP flow). Full solution suite: 908/908 passing (315 V2 +
580 Engine + 13 Api). Verified live end-to-end with headless Chromium
against the real rebuilt API: "Drawn This Turn" now shows the fresh
draw, Prep Area stays empty, and Roll moves everything straight into
"Reserve Pool" with real 3D cube faces, zero console errors.

## Round 3: ribbon alignment, a real layout bug, one-shot reroll, starter bag (2026-09-05)

Four items from one round of feedback:

**Step ribbon now shares `.dk-layout`'s own 3-column template** (sideboard/
board/rail) instead of spanning the full page width - it sat flush
against the far-left edge, under the sideboard, when it's really the
board's own status line. `.dk-titlebar` is now a grid with the same
`200px minmax(0,1fr) 300px` columns as the layout below it; the ribbon
sits in column 2, Dark mode/How to play in column 3, column 1 simply
empty. Falls back to a plain single column under the existing 1100px
breakpoint.

**Real layout bug: selecting a die during Roll & Reroll opened a dead
gap between the combat lane and Field Zone.** Root cause: `.dk-layout`'s
row 2 is shared by the combat lane AND the rail's Now/Selected Die
panel (the same row-sharing trick that aligns the Champion box with the
divider - see the earlier round's note on why). Selecting a die grows
the rail panel (adds the Selected Die block + Reroll/Continue buttons),
which grows the whole shared row past the combat lane's own natural
height - and since every cell defaults to `align-items: start`, the
lane's fixed-height box just sat at the top of the now-taller row,
leaving the extra space empty underneath it instead of anywhere
visible as "reserved for the rail." Fixed by stretching `.dk-row-lane`
to fill its grid cell and having `.combat-lane` itself fill + vertically
center its content - extra height now grows the lane box (more
breathing room around its contents) instead of leaving a floating void
below it.

**Reroll is a one-shot decision now, matching rule 2.4.3/2.4.4 - "one
reroll decision... taking it ends the step."** `TurnEngine.RerollOwn`
previously stayed in Roll and Reroll after rerolling, so a player could
call it again with an entirely different selection - a second reroll
wave the rule doesn't allow. `RerollOwn` now advances straight to Main
itself (factored into a shared `AdvanceToMain` with `FinishRoll`),
matching v1's own single `Reroll` call exactly. This makes a second
`RerollOwn` (or even a second `Roll`) in the same step self-rejecting
via the existing `RequireStep` guard - no separate bookkeeping needed.
Frontend needed no changes: it already re-renders off `currentStepId`,
so the "Roll & Reroll" panel (Reroll Selected / Continue to Main Phase
buttons) simply disappears once the server's response comes back
already on Main.

**Starter bag doubled to 8 Tardigrades (was 4), per Champion** - "in
keeping with traditional deck building," per the user - 8 covers a full
two turns of drawing `DrawCount(4)` each without an early Used-Pile
reshuffle. `DiceKingdomConfig.Champions`' `TardigradePool` `Count`
bumped from 4 to 8 for all four Champions.

Updated tests: `RerollOwnTests` (replaced the now-impossible "call Roll
twice in one step" test with one asserting RerollOwn's own advance-and-
lock behavior, plus a new test for the same-die-listed-twice-in-one-
call case the old "twice" test accidentally stopped covering precisely;
removed a test that became a literal duplicate of the new one),
`DiceKingdomConfigTests`/`V2GamesControllerTests` (Bag count 4 → 8).
Full solution suite: 908/908 passing. Verified live end-to-end with
headless Chromium: ribbon aligns with the board column, selecting a die
no longer opens a gap (the lane box grows instead), clicking "Reroll
Selected" jumps straight to the Main tab with no second click, and both
players' starting Bag reads 8.

## Round 4: flat panels instead of gradient bleed, active-mat highlight (2026-09-06)

Three items, one of them a real color-mixing bug:

**"Clean-line borders... instead of the overlapping gradients we
currently have."** Every zone tint (`.zone-field`/`.zone-reserve`/etc.)
was a translucent `oklch(... / alpha)` layered directly over
`.dicekingdom`'s own page-level radial gradient - fine for a narrow
box, but Field Zone spans nearly the whole mat width, so the page
gradient showed through differently at each edge and read as a
gradient smear rather than the reference's flat, single-tone panels.
Same issue on `.championbox`, which used an actual `linear-gradient`
for its fill. Fixed by compositing each tint as an opaque `color-mix()`
against `--panel-bg` instead of a translucent overlay - no dependency
on whatever renders behind it, still fully theme-adaptive since
`--panel-bg` itself flips per light/dark.

**Real bug found applying that fix**: the first pass used `color-mix
(in oklch, ...)`, and several zones rendered as garish, way-too-
saturated **purple/magenta** instead of their intended hue (amber
Reserve Pool/Prep Area looked identical to violet Out of
Play/staging). Cause: `oklch`-space mixing interpolates hue along the
circle's *shorter arc* between the two colors' hues - and the shorter
arc from `--panel-bg`'s own blue-violet hue (dark mode's `#2e3548`)
to an amber target (~75°) runs *through* magenta/pink (300-360°)
rather than the expected warm direction, so every partial mix landed
in the wrong part of the color wheel. Switched to `color-mix(in oklab,
...)` - a Cartesian, non-hue-based space that blends via straight-line
interpolation and can't take the "wrong way around" - and reduced the
mix percentages (28/24/20/16/26/22% → 18-25%) since oklab's blend
reads visibly stronger than the old alpha-transparency did at the same
number. Real lesson for next time a `color-mix(in oklch, ...)` tint
looks wrong: check whether the two colors are far apart in hue before
assuming the percentage is the problem.

**"Highlight the currently active playmat"** - `.playerboard` (roster +
mat together) had no box of its own at all: no border, no padding, no
radius. `.turn-mine`/`.turn-waiting`'s border-color override had
nothing to color, and the ring's box-shadow hugged flush against the
nested zone boxes with zero breathing room, easy to miss entirely. Gave
`.playerboard` a real card shape (padding, radius, a transparent base
border for the override to color) so the active board now reads as one
clearly outlined region, matching how `.championbox.turn-mine` already
worked.

**"The 'Active teamA' probably needs a highlight around it, it kind of
disappears in dark mode"** - was plain colored text with no background.
Replaced with a real solid pill using the same fill + `--on-fill`-text
pattern `.ribbon-chip.current` already uses (proven to hold contrast in
both themes, unlike a translucent tint whose contrast against its own
text shifts with the page's light/dark background).

Verified with headless Chromium in both light and dark: zone panels are
flat and color-coded with no gradient bleed, the active player's whole
board carries a clear green/amber outline, "Active: teamA" reads as a
solid pill. `tsc -b`/`vite build`/`oxlint` clean, full click-through
zero console errors.

## First real fan art: Lion renamed to Wolf (2026-09-06)

The user's kid drew a pixel-art wolf; swapped in as the Claw Champion's
avatar, and the Champion itself renamed from "Lion" to "Wolf" to match
(`DiceKingdomConfig.cs`'s `Champions` list - id and name both, plus
every `"Lion"` reference across the frontend `CHAMPIONS` array and both
test suites - `Player.Name` is set from `champion.Name`
(`V2GamesController.BuildPlayer`), so this also fixed the match log
reading "Lion draws 3 dice" etc. to say "Wolf" instead, free).

`icons.tsx`'s `CHAMPION_ICONS` map takes any `(size) => ReactElement`,
so the new `WolfIcon` is a real `<img>` (the JPEG, `web/src/
dicekingdom/assets/wolf-champion.jpg`) rather than a `currentColor` SVG
glyph like the other three Champions - same call signature, no special-
casing needed at either call site (the pre-game picker or the in-game
Champion box). More real art from the same source is expected to
replace the placeholder SVGs over time.

Verified live with headless Chromium: the art renders at both sizes
(picker and Champion box), `tsc -b`/`vite build`/`oxlint` clean, full
908-test solution suite passing.

**Roster expansion started, paused mid-work per the user** ("hold off...
finish it up later tonight") - 6 new Claw Characters (Grizzly Bear,
Orca, Peregrine Falcon, Tiger, Stoat, Cape Buffalo) are drafted in
`DiceKingdomConfig.cs`, sourced from `CARD_INSPIRATION.md`'s
remaining Claw picks (excluding "Wolf" itself, now the Champion's
name) and simplified to the same plain templates the original 8
Characters use. They are NOT yet wired into `Catalog` or
`CharactersByEnergyType` - compiles clean as inert unused
`CardDef`s, zero behavior change. Still needed to actually finish the
"8 different animals per team" ask: 6 more each for Shell/Wing/Eye
(picks scoped, not yet written - see this session's own notes for the
per-type template mapping), wiring all 24 into `Catalog`/
`CharactersByEnergyType`, `MaxTeamCards` 2→8 and `MaxTeamDice` 8→32 in
`Config.Rules`, and updating `DiceKingdomConfigTests`'
`Every_Energy_Type_Has_Exactly_Two_Characters` (→ Eight) plus both
`Unpurchased`-count assertions (8 → 32) in `DiceKingdomConfigTests`/
`V2GamesControllerTests`. No frontend changes expected to be needed -
the roster strip already renders however many Unpurchased cards exist.

## Champion box: bigger portrait, text moved left (2026-09-06)

Direct follow-up on the wolf art: it rendered small (24px, `WolfIcon`'s
own default) with a lot of dead space in the box next to it - two real
sizing bugs, not just "make it bigger". `.championbox-body svg` sized
every OTHER Champion's icon via CSS (30px), but that selector never
matched `WolfIcon`'s `<img>` tag at all, so it silently fell back to
its own unstyled default; same gap in `.champ-opt svg` on the pre-game
picker. Fixed by adding `img` to both selectors and bumping both to a
real portrait size (72px in the Champion box, 42px stays for the
picker) - same fix, same treatment for every Champion (not a Wolf-only
special case), so a plain SVG glyph now just reads as a bigger simple
icon too.

Restructured `.championbox-body` from icon-then-text to a text column
(flex: 1, vertically centered) + the portrait (flex: none, fills the
box's full height) - JSX reordered to match (text div first, `<Icon
size={72} />` last) so the portrait naturally fills whatever space the
(now-compact) text column doesn't need, matching the box's designed
height instead of floating at a small fixed size inside a lot of empty
padding.

Verified with headless Chromium: portrait fills the box edge-to-edge,
text sits in a clean left column, checked in both the Champion box and
the pre-game picker. `tsc -b`/`vite build`/`oxlint` clean, full
click-through zero console errors.

## Roster expansion finished: 8 Characters per energy type (2026-09-07)

Picked back up where the Claw-only pass paused. Wrote the remaining 18
Characters (6 each for Shell/Wing/Eye - see this file's own two entries
above for exactly which CARD_INSPIRATION.md picks and which template
each maps to; Shell needed one original pick, Box Turtle, since the
source list only had 5 usable non-Musk-Ox/Hippo entries), then wired
all 24 new + the original 8 in:

- `Catalog` - all 32 `CardDef`s.
- `CharactersByEnergyType` - 8 ids per energy type (was 2).
- `Config.Rules.MaxTeamCards` 2 → 8, `MaxTeamDice` 8 → 32 (8 Characters
  x DieLimit 4) - both have to move together or `GameSetup`/
  `V2GamesController.BuildPlayer` would silently seed more Unpurchased
  dice than the rules configuration claims a team can hold.

Test updates: `Every_Energy_Type_Has_Exactly_Two_Characters` →
`_Eight_`, and the `Unpurchased`-count assertions in both
`DiceKingdomConfigTests` and `V2GamesControllerTests` (8 → 32, since
8 Characters x DieLimit 4 replaces 2 x DieLimit 4). Full solution
suite: 908/908 passing, including `Config_And_Catalog_Are_Structurally_
Valid`, which schema-validates every new card's ability/target-filter
wiring the same way it already covered the original 8.

No frontend changes needed or made - confirmed live: `DiceKingdomPage.
tsx`'s roster strip already renders however many Unpurchased cards
exist (`unpurchasedByCard`, built from real zone data, never hardcoded
to a count), so both rosters simply grew from 2 chips to 8 the moment
the backend started seeding them. Verified with headless Chromium: 16
`.roster-chip` elements on the board (8 per player) after Start Match,
all names/costs/counts correct, chips wrap cleanly within the mat
width, zero console errors, `tsc -b`/`vite build`/`oxlint` clean.

## Real proof abilities fire, then a genuine die-layout change (2026-09-07)

Asked directly: "do the abilities actually work yet?" `Config_And_
Catalog_Are_Structurally_Valid` only schema-validates ability/target
wiring - it never resolves one. Added `DiceKingdomNewCharactersTests.
cs`, exercising the real firing path (`TurnEngine` action -> `EventBus`
-> `AbilityQueue` -> `EffectInterpreter.DrainQueue`, same discipline
`DpsCardsTests.cs` uses for v1's migrated pool) for the effect shapes
genuinely new to this catalog: Grizzly Bear's `Ko`, Stoat's direct
damage, Cape Buffalo's ATK aura. All passed on the first real run.
Real catch along the way: the aura test's first draft expected +1 ATK
and got +2 - not a bug, `ChampionRegistry.RegisterAll` (called from
`GameSetup.NewGame`) already stacks Wolf's own +1 ATK Champion passive
on every one of the player's dice, aura included.

Then a second, separate ask: whether Character dice should actually
change to match LATER Dice Masters sets - 3 stat faces (one per level,
not doubled) + 3 energy faces of the card's own type (two double, one
single) - replacing the classic-run layout (6 doubled stat faces, 0
energy) the original 8 cards shipped with. Explicitly a real engine/
balance change, not a display tweak (confirmed with the user before
touching anything, given 32 cards' worth of blast radius): every
Character now has genuine odds of rolling energy instead of a body,
same as a Tardigrade always did.

`CharacterDie` (`DiceKingdomConfig.cs`) took a new `energyType`
parameter and rewrote its face-building loop: one `CharacterFaceData`
face per level (was two), plus 2 double- and 1 single-`SymbolAmount`
energy face of that type (mirrors `TardigradeDie`'s own energy-face
shape, just without a hybrid stat+energy face - user's call was pure
energy faces, not hybrid ones). All 32 `CharacterDie(...)` call sites
updated via a scripted per-section pass (each of the four `// Claw`/
`// Shell`/`// Wing`/`// Eye` sections inserts its own energy type) -
verified by grep, not just build success, since a script silently
tagging the wrong section wrong would still compile.

Frontend needed one matching fix: `dieFaces.ts`'s `defaultFaces` (the
LOCAL reconstruction of "what an unrolled Character die's faces
probably look like", used only for the placeholder cube before a real
roll is known) was hardcoded to the old doubled-stat-faces/no-energy
assumption. Rewritten to build 3 stat faces + 3 energy faces (2 double,
1 single) of `card.energyTypes[0]`, matching the real die exactly -
otherwise the placeholder cube would show a die shape that no longer
exists.

Added a 4th test proving the actual point of the change - a Character
die's energy face is real, spendable energy, not a display artifact:
Honey Badger sitting on its own double-Claw-energy face pays Stoat's
fielding cost through the ordinary `TurnEngine.Field` path, same as any
Tardigrade or Reserve Pool energy die would. Full solution suite:
912/912 passing (319 V2 + 580 Engine + 13 Api).

## Roster card detail popover, icon-based costs, a Wolf glyph (2026-09-07)

Three smaller asks from the same round, all frontend:

**Click a roster card to see its ability and stats.** The card was a
`<button disabled={!clickable}>` where `clickable` only turned on
during your own Main step - meaning most of the game, the card
couldn't be clicked for anything at all, viewing included. Split the
two concerns: the visible chip now always toggles a detail popover
(`openCardId`, one page-level id so only one is ever open regardless of
which side's roster it's on), and the actual purchase action moved to
a real "Select to Purchase" button *inside* the popover, shown only
when `canPurchaseNow`. The popover shows the name, purchase cost, all
three levels' `ATK/DEF` + fielding cost, a line noting the other 3
faces (always 2 double + 1 single of the card's own type now - nothing
per-card to fetch, per the die-layout change above), and the ability
text.

Real layout bug found building it: the level rows were first an HTML
`<table>` with `display: flex` on the `<td>`s (to lay out the stat +
cost-icon pair inline) - setting `display: flex` on a table cell drops
it out of table layout entirely, so rows rendered in a scrambled stack
instead of aligned columns. Replaced the whole table with a plain flex
column of flex rows - no table semantics needed for 3 rows anyway.

**Icons instead of words for energy costs** - `PipBadge` (the sideboard's
"Energy in your pool" chips) and the roster chip's cost label both
spelled the type out ("2 Claw"). Both now render the type's own
`ENERGY_ICONS` glyph next to the number instead (a new small `CostIcon`
helper, reused by the popover's cost/level rows and energy-faces note
too).

**A vector Wolf glyph alongside the photo** - `WolfIcon` only ever
rendered the real JPEG, which can't pick up an accent tint the way the
other three Champions' `currentColor` SVGs can, and doesn't shrink to a
tiny badge as cleanly. Added `WolfGlyphIcon`, a plain path-based icon
in the same minimal style as `ArmadilloIcon`/`GoldenEagleIcon`/
`GreatHornedOwlIcon` - not wired into `CHAMPION_ICONS` (the photo stays
the champion box/picker's real icon, confirmed correct in the last
round), just available for whatever small/tinted context comes up next
that a flat raster image doesn't suit.

Verified live with headless Chromium: opened several cards' popovers
(Honey Badger, Grizzly Bear) in both a non-Main step (view-only, no
Purchase button) and Main step (Purchase button appears, clicking it
selects the die the same way the old direct click used to), ran a full
purchase through to completion (energy dice selected, Purchase button
enabled, die moved to Used Pile, log entry correct, roster count
decremented) - real proof the popover's button reaches the same
`toggleDie`/`selectionAction` path the rest of the board already uses,
not a parallel one. `tsc -b`/`vite build`/`oxlint` clean, full
click-through zero console errors.

## 2026-09-05 - Seven-item feedback pass on the popover/rail/board polish

Direct feedback on the previous batch, in order:

1. **Wolf champion box: icon AND photo.** "Eventually all Champions will
   have a cool animal avatar, but we still need to know at a glance
   which energy they are." Added the Claw glyph next to the "WOLF" name
   text (`.championbox-name-row`), alongside (not instead of) the real
   photo - every Champion gets this now, not just Wolf, since it's keyed
   off `player.champion.energySymbolId` generically.

2. **"The slashes for Claw get washed out in dark mode."** Root cause:
   `CostIcon` (roster/popover cost labels) inherited its color from
   context, and every caller sat inside `--text-dim` (a muted grey) -
   fine for the word "Claw", illegible for a thin 3-path glyph at 11px
   in dark mode. Fixed by coloring `CostIcon` to the energy's own accent
   variable directly, matching how `PipBadge`'s solid pill already reads
   fine.

3. **"Tardigrades should still have a 0 in the upper left for fielding
   cost."** `DieCube`'s `die-cube-cost` span was gated on `> 0`, so a
   free (0-cost) face printed nothing there at all - looked unfinished
   rather than "free". Now always prints, including 0.

4. **Purchase popover covering the Reserve Pool.** Real bug: the
   popover's up/down direction was keyed to `mirrored` in a way that
   pointed it AT this board's own mat instead of away from it - on your
   own board (mat-then-roster), "up" grew the popover right over the
   Reserve Pool exactly when a purchase asked you to click into it to
   pay energy. Inverted the ternary so it opens away from the mat on
   both boards instead.

5. **"We lost our lines between zones."** A real CSS specificity bug,
   not a design regression: `.mat-slot .zone { border: 1px solid
   transparent }` (3 classes deep counting `.dicekingdom`) was more
   specific than every per-zone tint rule (`.zone-used`, `.zone-field`,
   etc., 2 classes), so the transparent border always won regardless of
   source order - only the tinted backgrounds were ever actually
   visible. Fixed by adding `.zone` to each tint selector to tie
   specificity and let cascade order (they come later) decide. Borders
   are crisp and distinct again in both themes.

6. **Energy pool total.** Added a running total to the sideboard's
   "Energy in your pool" panel - the existing pip list plus a vertical
   divider plus a solid circle badge with the summed amount.

7. **Skip Attack Step was missing entirely**, and the story behind
   getting it back turned out bigger than a missing button: V2's
   `TurnEngine.SkipAttackStep` was already wired end-to-end (API route,
   client method) but its actual implementation just called
   `EnterAttackStep` - i.e. "skip" landed you IN Select Attackers, not
   past it, so it still cost a "Confirm Attackers (0)" click and never
   matched the name. v1's real `SkipAttackStep` (Engine project) jumps
   straight from Main to Clean Up in one shot. V2 has no single
   transition to jump to that way (`CleanUp` requires `TurnStep.Attack`,
   and every one of Select Attackers/Assign Blockers/Action-Global/
   Return-to-Field maps to that same coarse `TurnStep`), so the fix runs
   the real Combat pipeline once, synchronously, with nobody attacking,
   nothing blocked, and no damage assigned - `DeclareAttackers([])` ->
   `DeclareBlockers([])` -> `AssignCombatDamage([])` - landing on
   `ReturnToField` exactly like a real empty combat would, with every
   step's own events still firing along the way for any future ability
   that hooks one. No forced-attack keyword exists in this catalog yet,
   so there's nothing to reject the way v1's `MustAttackThisTurn` check
   does; `CombatEngine.DeclareAttackers`'s own check still applies if
   that ever changes. Verified live: click Skip Attack Step from Main ->
   log shows "declares no attackers" / "leaves every attacker unblocked"
   / "ends their turn" -> turn passes to the other player in one click.

8. **"The whole thing needs to be obviously active or inactive."** The
   thin `turn-mine`/`turn-waiting` ring wasn't enough on its own. Added
   a real three-state treatment to `.playerboard`: a tinted background
   wash for whichever board is actually live right now (on top of the
   existing ring), and a new `.turn-inactive` state - 0.66 opacity +
   `saturate(0.55)` - for whichever board ISN'T. Verified live via
   computed style after a real Skip Attack Step -> End Turn round trip:
   the board that was `turn-mine` at full opacity becomes
   `turn-inactive` at 0.66 opacity the instant the turn passes, and the
   other board picks up `turn-waiting` at full saturation - a real,
   visible swap, not just a border color change.

All eight verified live via headless Chromium in both themes (full
purchase-popover flow, a real Skip Attack Step -> Clean Up -> End Turn
turn-pass, zone border contrast, sideboard total) plus the full 912-test
C# suite and `tsc -b`/`oxlint`/`vite build`, all clean.

## 2026-09-05 (later) - Four bug reports: first-turn draw, popover lifetime, blocking UX, selection contrast

1. **First-turn draw was wrong twice over.** Direct feedback: "First
   player should 'draw four dice and then place one of them in Out of
   Play.' Currently it just draws three, leaving five in the bag." Real
   bug, and a real gap, found together:
   - `TurnEngine.ClearAndDraw`'s first-turn handling was `DrawCount - 1`
     - the 4th die was never drawn at all, just left sitting undrawn in
     the Bag. v1's real rule 2.3.3 draws the normal count, then draws
     ONE MORE and sets it straight to Out of Play - ported that exactly
     (`TurnEngine.cs` now draws `DrawCount`, then an extra 1 on
     `IsFirstTurn`, moved to `Zone.OutOfPlay`).
   - Along the way: **the Bag never refilled from the Used Pile when it
     ran short mid-draw** - a gap this file's own header comment had
     flagged as unported. Also ported from v1's `DrawFromBag`: a shared
     internal helper both draws use, reshuffling the Used Pile back into
     the Bag whenever it empties mid-loop, stopping short only once both
     are genuinely empty. New test:
     `ClearAndDraw_Refills_The_Bag_From_The_Used_Pile_When_It_Runs_Short`.
   - Six existing tests across `TurnCycleTests`, `DiceKingdomConfigTests`,
     `DiceFightClassicConfigTests`, and `V2GamesControllerTests` had their
     draw-count assertions updated to the new (correct) numbers.

2. **The roster card popover stuck around indefinitely.** Direct
   feedback: it should close once the die is purchased, or the moment
   the player clicks anything else. Two fixes together: `run()` (every
   server action) now clears `openCardId` on success, and a
   `pointerdown` listener on `document` closes it the instant a click
   lands outside `.roster-chip-wrap` (the trigger chip and its own
   popover both count as "inside," so clicking the Purchase button
   inside the popover doesn't self-close it).

3. **Blocking was a separate right-hand-pane picker.** Direct feedback:
   "it shouldn't be necessary to 'click an attacker, then a defender to
   block it'... I should be able to just click whichever dice I want and
   click the zone to add it to... not intuitive having to select
   blockers from the right hand pane." Real redesign, not just a wording
   change: the `BlockPanel` component (a chip-list picker) is gone.
   Instead:
   - The defender's own Field Zone dice become clickable during Assign
     Blockers (same shared `toggleDie`/`selection.primary` every other
     board interaction already uses - just a widened `clickable` gate).
   - `CombatLane`'s blocker slot - the actual empty/filled box drawn
     right across from each attacker - is now the real drop target:
     `canAssignBlockers`/`onSlotClick` props, an `onClickCapture` handler
     (capture phase, so a filled slot's own blocker-die button doesn't
     also fire its own toggle-select underneath), and a `.targeting`
     highlight state that only lights up once a candidate blocker is
     actually selected ("assign here").
   - `handleBlockerSlotClick` in `DiceKingdomPage.tsx` builds the same
     local `blockAssignments` record as before (still submitted via one
     "Confirm Blocks" call) - clicking a slot with a die selected moves
     that die there (clearing it from wherever it was previously
     assigned, so one physical die is never double-booked); clicking an
     already-filled slot with nothing selected clears it.
   - Verified live with a real two-seat scenario (Playwright driving one
     page, re-navigating via each seat's own invite-link token to flip
     `yourPlayerId` between clicks - the only way to genuinely exercise
     the DEFENDER's perspective, since a single unclaimed session is
     always seated as player one): fielded a creature each side, teamA
     declared an attacker, teamB clicked their own Field die then the
     lane's "assign here" slot, Confirm Blocks - server accepted it,
     log read "Armadillo assigns 1 blocker," and the die correctly
     stayed in the Field Zone list (not yet AttackZone) right up until
     that real Confirm Blocks call, only then moving - confirming the
     local/pending vs. confirmed staging is intact under the new UI.

4. **Selection highlight invisible in light mode.** Direct feedback:
   "when I select a die... it changes the background color... if that
   happens in light mode, I can't see it." Root cause: `--tile-bg` and
   `--panel-bg` are BOTH `#ffffff` in light mode, so the old `.picked`
   state (a background swap between those two tokens) was reading fine
   only in dark mode's much larger --tile-bg/--panel-bg gap. Fixed the
   same way `turn-mine`/`turn-waiting` already reads reliably in both
   themes: a real ring via `box-shadow`, colored from the tile's own
   `--cc` accent (already set inline per die/card) rather than a theme
   background token - never subtle regardless of theme.

All four verified live via headless Chromium (both themes where
relevant), plus the full 913-test C# suite and `tsc -b`/`oxlint`/
`vite build`, all clean.

## 2026-09-05 (correction) - The going-first die comes FROM the 4, not on top of it

Direct feedback caught a real misread of my own fix above: "the first
player should 'draw 4 and place one out of play', leaving 4 in the bag.
I.e., the one that goes to Out of Play is from the four that were drawn.
This preserves the standard deck-building trope of 'the first two hands
are all starter cards' - or in our case, dice."

What shipped a moment earlier drew `DrawCount` normally, then drew ONE
MORE on top and set that one Out of Play - `DrawCount + 1` total,
draining the Bag by 5 on an 8-die starting pool instead of 4. Fixed to
match exactly what was asked: draw `DrawCount` once, then set the LAST
of those SAME dice Out of Play (no second `DrawFromBag` call at all) -
so "drawn this turn" reads `DrawCount - 1`, Out of Play reads 1, and the
Bag ends the turn down by exactly `DrawCount`. Which of the `DrawCount`
dice gets set aside is arbitrary (`DrawFromBag`'s own random pick
already decided the whole draw's order), so simplest is fine.

Six test files' draw-count assertions (and two `ScriptedRoller` face
counts) went from the wrong DrawCount+1 numbers back down to the correct
DrawCount ones: `TurnCycleTests`, `DiceKingdomConfigTests`,
`DiceFightClassicConfigTests` (both its base and its DrawCount=6 variant
test), `V2GamesControllerTests`, and the dedicated bag-refill regression
test (which also needed its "sweep to Used Pile" step scoped to exclude
the die still legitimately sitting in the Bag, not yet drawn).

Verified live: Bag 8 -> 4, Drawn This Turn 3, Out of Play 1, log now a
single line - "Wolf draws 4 dice, setting 1 Out of Play for going
first." Full 913-test suite green.

## 2026-09-05 (later still) - Playtesting experiment: Surge to 1 Wild, real partial-spend

Direct feedback: "it feels a little too easy to spend energy... let's
change the Surge die to just be one wild and see how that feels... we
need to be able to partially spend energy - so if we spend half of the
double energy die, it should spin to the L2 side with single energy."
Explicitly framed as an experiment (before touching monochromatic
teams), not a rules-accuracy fix - unlike the last several passes.

1. **Surge: 2 Wild -> 1 Wild.** One line in `TardigradeDie` -
   `DiceKingdomConfig.cs`. A second copy of the same table exists on
   the frontend purely for the 3D cube's other 5 (currently-hidden)
   faces during a roll/reroll animation (`TARDIGRADE_FACES` in
   `dieFaces.ts`, explicitly commented as mirroring the backend) - found
   and fixed to match, or the badge would have kept reading "2" whenever
   a die happened to be resting on a different face mid-animation. At
   amount 1 the small in-cube amount badge doesn't render at all
   (`DieCube.tsx`'s own `amount > 1` gate) - correct, matching how a
   plain single-pip anywhere else never gets one either.

2. **Real partial-spend / spin-down** (rule 2.6.1.4), ported from v1's
   `TurnEngine.SpendEnergy` at last - this was an explicitly flagged gap
   in V2's own header comment ("an overspent die is simply consumed
   whole"), and now closed. Two behavior changes to V2's `SpendEnergy`,
   both real, not just the spin-down itself:
   - It now stops consuming dice the instant `amountNeeded` is met -
     anything offered beyond that is left completely untouched (still
     spendable later this turn), rather than every offered die being
     spent regardless of whether it was needed.
   - The one die that ends up only partially needed (always the last
     one included, by construction) spins to whichever OTHER face of
     that SAME physical die shows exactly the leftover amount of the
     same energy type (`TrySpinDown` - a straight search of
     `GetDieDefinition(die).Faces` for a single-symbol match), and stays
     right where it is instead of moving to `spentZone`. For a
     Tardigrade this means exactly what was asked: spend 1 of an L1
     die's 2 Claw, and it spins to the matching L2 face (1 Claw, and a
     real 1A/1D creature face too, not just a number change) still
     sitting in the Reserve Pool. No matching lower face (Bulwark, a
     Character's own single-energy face, the now-1-Wild Surge face) -
     or a face offering more than one symbol type at once, which
     nothing in this catalog does yet - just falls back to a full
     consume, same as before.
   - Deliberately NOT ported: v1's virtual-generic-energy banking for a
     Generic double with no single face to spin to (rule 2.6.1.6) - V2
     has no virtual-energy concept at all yet, and nothing in this
     catalog's faces are Generic, so there's nothing for that path to
     ever reach.

   One existing test's assertion flipped from "moves to Out of Play" to
   the new correct "stays in the Reserve Pool, now showing the single-
   energy face" outcome (it happened to spend a double-energy die for
   exactly half its value); rewritten against a fielding cost that
   fully matches the die's face instead, to keep its own original
   "fully spent" intent, plus a brand new dedicated test locking in the
   spin-down mechanic itself precisely (face index, symbol amount, and
   the resulting creature stats all asserted).

Verified: the full 914-test suite green, a live purchase (full-spend
path) still completing cleanly with zero console errors across several
random rolls, and the frontend's stale Surge-face mirror caught and
fixed by the live check itself (not by inspection).

## 2026-09-05 (yet later) - Die-face polish: identity, overlap, and a real spin animation

Direct feedback on the Surge/spin-down work above, from actually looking
at it:

1. **Spin-down looked exactly like a real roll.** The player asked for
   it explicitly: "probably need a different animation for spin-down/
   spin-up, it shouldn't look the same as an actual randomized roll."
   Root cause: `animateRolledDice`'s own "did this die's face change"
   fallback (there specifically so a reroll landing the SAME face still
   animates) doesn't distinguish WHY the face changed - a spin-down
   tripped the identical fallback a real roll's explicit `rolledDieIds`
   does, and got the same toss-and-tumble. Added `useDiceRoll.spinTo` -
   no flight phase, no multi-360 tumble, no random tilt, just one direct
   turn to the new face - and split `animateRolledDice`'s targets into
   `rolledTargets` (explicit -> `launchRoll`) vs. `spunTargets` (the
   implicit-only case -> `spinTo`). The "tray shakes on a roll"
   (`rolling` state) deliberately stays untouched by a spin - a partial
   spend isn't a dice-tray event.

2. **Energy icons were covering up the character die faces.** Real
   layout bug, not a taste call: the energy TYPE icon (Claw/Shell/etc.)
   was rendered dead-center at over half the die's size - exactly where
   a hybrid Tardigrade face's OWN avatar/identity would need to live,
   and visually competing with anything else in that space. Shrunk it
   (size 0.52 -> 0.3) and moved it into the same top-right corner slot
   a character face's own ATK number uses (the two kinds never share a
   face, so there's no real conflict reusing the position) - the amount
   badge stays where it always was, bottom-right.

3. **No way to tell which die is which.** "I don't really know which
   dice are Tardigrades and which one is a Pangolin, etc." Real gaps,
   not just a wish: an energy-only face (Surge, or a Character's own
   pure-energy face) carried NO identity at all - not even the old
   external avatar badge, which only ever showed on STAT faces
   (`die.effectiveAttack !== null` gated it out entirely for anything
   else). And the "Surge" text label itself was wrong for a non-
   Tardigrade: `effectiveAttack === null` is true for ANY pure-energy
   face, Tardigrade or not, so a Character's own energy face was
   mislabeled "Surge" too. Fixed both: added a generic `TardigradeIcon`
   glyph (icons.tsx) for the one die shape with no CardId/card avatar of
   its own, and every `CubeFace` (dieFaces.ts) now carries an optional
   `avatar` - the die's OWN identity icon, independent of which face is
   currently showing - which DieCube renders centered on every face,
   stat or energy alike. Real Character cards still only show an avatar
   for the 8 already-drawn icons (`CHARACTER_ICONS`) - the other 24 of
   the 32-card roster have no icon yet (a content gap, not a bug) and
   just show no avatar, same as before this pass. The now-redundant
   external avatar badge in `DieTile` is gone; the "Surge" label is now
   gated on `die.isTardigrade` specifically, falling back to the card's
   own name otherwise.

4. **"Character stat faces should definitely have that character's
   symbol in the center."** The same `avatar` field/rendering above
   covers this directly - it replaces the old generic diagonal-stripe
   `die-cube-art` placeholder texture that carried no identity at all.

`facesFor()`'s live/static merge (the static per-die table's printed
values overlaid with the DTO's real, modifier-inclusive numbers) now
also carries `avatar` across that merge - the freshly-built "showing"
face from the live DTO never has one of its own, so it has to come from
whichever static slot it landed in.

Verified live via headless Chromium across several purchases, including
one deliberately ordered to force a real overspend (an L2's 1 energy
plus an L1's 2, against a cost of 2): the L2 fully consumed to Out of
Play, the L1 correctly spun to its own L2 face (1 energy, a real 1A/1D
creature face) and stayed in the Reserve Pool - screenshotted mid- and
post-animation, zero console errors across every run. `tsc -b`/`oxlint`/
`vite build` clean; the full 914-test C# suite (untouched this pass)
still green.

## 2026-09-05 (final) - The other 24 character icons

Direct feedback: the user had already generated a full 45-mark avatar
sheet as its own Claude Artifact earlier in this project's life ("Forty-
five personal marks") - only the original 8 characters (from before the
roster expanded to 8-per-type) had ever actually been ported into
`icons.tsx`. Read that artifact back and ported the 24 remaining
matches by name: Grizzly Bear, Orca, Peregrine Falcon, Tiger, Stoat,
Cape Buffalo (Claw); Pangolin, Hermit Crab, Opossum, Queen Termite,
Snapping Turtle (Shell); Hummingbird, Mountain Goat, Monarch Butterfly,
Homing Pigeon, Greyhound, Albatross (Wing); Anglerfish, Cowbird, Magpie,
Raven, Elephant, Fox (Eye) - same conversion the original 8 already
used: `var(--seal-ink)` -> `currentColor`, `var(--seal-bg)` -> the
existing `CREAM` cutout constant.

One real gap: the sheet has 45 marks total (drawn before this roster's
final 32 names were locked in) and never covered Box Turtle at all -
Snapping Turtle already claimed its one turtle concept (a snapped twig,
for the bite). Drew a new one instead: a domed shell with hinge lines,
standing in for a box turtle's actual defining trait (a plastron hinge
that lets it seal shut completely, which a snapper's can't do) - same
plain-path style as everything else in the file, not an attempt to
match the sheet's own hand.

All 32 Characters across all four energy types now show a real per-card
icon, both in the roster strip and (via dieFaces.ts's `avatar` field
from the previous pass) centered on their own die's cube face. Verified
live across all four rosters (Claw/Shell/Wing/Eye, one full 8-card strip
each) - every roster chip renders an `<svg>`, zero console errors.
`tsc -b`/`oxlint`/`vite build` clean.

## 2026-09-08 - Reserve Pool compression, a side-profile Tardigrade, Champion energy size

Four small requests, one real bug found along the way:

1. **Compress the Reserve Pool tile.** Direct feedback: "the Level
   probably isn't need-to-know information, we could provide that on a
   click that would bring up the full character information (much like
   clicking on the character itself)." The die-cube face already prints
   the real attack/defense/fielding-cost numbers directly (a prior
   pass's own work), so the "L1"/"L2" text line underneath was pure
   repetition - dropped entirely for a stat face (kept only for an
   energy face, where "Surge"/the card's name is the one thing the face
   itself doesn't say), shrinking every rolled tile by a full text row.
   In its place: `DieTile` now opens its own info popover on click -
   name, per-level stat table (current level highlighted), the "plus 2
   faces of 2/1 faces of 1" energy note, and ability text, mirroring the
   roster's own card-popover almost exactly (a Tardigrade gets its fixed
   3-level spec instead, since it has no CardDef to read one from).
   Deliberately scoped to a die that ISN'T currently part of an active
   selection (`clickable`) - selecting a die (to pay energy, attack,
   block, ...) stays the one thing a click does there, unchanged; the
   popover only opens where a click would otherwise do nothing at all,
   which in practice is most of a Reserve Pool's on-screen lifetime
   (opponent's pool, your own outside Main, Field Zone outside Attack,
   ...). Own local open/closed state per tile (not lifted to page level
   like the roster's `openCardId`) - there is no reason only one die's
   info can be open at once - with the same outside-click-closes
   behavior, scoped to that one tile's own wrapper.

2. **Real bug, found while touching this area again:** a leftover
   `.dietile svg { width:26px; height:26px; }` rule - written for the
   external avatar badge this tile used to draw directly, removed two
   passes ago - was still a plain descendant selector, so it ALSO
   reached every svg inside the die-cube itself (DieCube.tsx's own
   avatar and per-face energy-type icon), forcing both to ~26px
   regardless of their real, deliberately different inline sizes. That
   silently undid the previous pass's "shrink the energy icon so it
   stops covering the stats" fix. Removed - DieCube's own icons are all
   explicitly sized already and need no blanket override.

3. **A side-profile Tardigrade.** Direct feedback: "I think that's more
   recognizable (acknowledging that we don't have a lot of space to work
   with)." Replaced the front-on blob-plus-four-dots glyph with a side
   silhouette - a rounded snout, a plump tapering body, four stubby legs
   trailing along the bottom - the classic "water bear" profile,
   simplified down to what still reads at 15-20px.

4. **Champion energy icon size.** "Pull the size... down just a tad...
   more on par with the size of the word." 15px -> 12px next to the
   Champion's name.

Also noted for later: the user may send in-house animal drawings to
match against or swap in for existing roster art (a bigger image
becomes a Champion portrait, a smaller one a Character's card art) -
store first if there's no obvious match rather than guessing, and don't
build/push a slotted image in unless asked to.

Verified live: Reserve Pool tiles visibly shorter with no console
errors; a Field Zone die's info popover opens with its Tardigrade spec
correctly highlighting L2 (the die's actual current level) and closes
on an outside click; the Champion box's energy glyph now reads closer
in weight to the name text beside it. `tsc -b`/`oxlint`/`vite build`
clean.

## 2026-09-08 (correction) - The Champion energy icon resize never actually took effect

Direct feedback: "It doesn't look like the champion energy changed at
all." It hadn't - same bug class as the die-cube one two entries above,
just a different rule: `.championbox-body svg { width:72px; height:72px;
... }` (written for the big Champion portrait/photo) is a plain
descendant selector, so it ALSO reached the small energy icon nested two
levels deeper inside `.championbox-name-row`, forcing it to 72px no
matter what the component's own `size` prop said. The earlier 15px ->
12px change was real in the JSX the whole time; it just never had any
visible effect. Fixed by scoping that rule to `.championbox-body >
svg`/`> img` (direct child only) - the portrait is a direct child of
`.championbox-body`, the energy icon isn't. Confirmed live: the icon's
own rendered `<svg>` now genuinely measures 12x12, not 72x72, and reads
right at a glance next to the name text.

## 2026-09-08 (later) - Variant A everywhere: a shared EnergyBadge

Direct feedback after comparing the two corner-badge color directions
live: "I like Variant A... Let's implement Variant A wherever we have
energy symbols and push to see how it looks live."

New shared component - `EnergyBadge({ type, size })` in `icons.tsx`: a
circle filled with the energy type's own color, its icon in white/cream
on top, sized however the call site needs. Replaces every ad-hoc energy
icon treatment in the app with the one look:

- **`PipBadge`** (a die's own rolled energy amount - DieTile below the
  cube, and the sideboard's "Energy in your pool" list): was a colored
  pill printing "N + icon"; now renders `amount` EnergyBadge circles in
  a row, overlapping when a die is worth two - the exact "no number,
  just symbols" idea the corner-badge mockup tested, now live wherever a
  die's energy actually shows, not just the exploration.
- **`CostIcon`** (roster chip costs, the roster/die-info popover's cost
  and per-level costs and its "plus 2 faces of..." note): was a bare
  colored icon with no backing shape - upgraded to the same badge,
  small, single circle, the printed number staying right next to it
  exactly as before (costs aren't capped at 2 the way a rolled face is,
  so these don't get the "repeat the icon" treatment - just the color
  treatment).
- **`ChampionBox`**'s energy glyph next to the Champion's name and
  **`DieCube`**'s own top-right energy-type corner icon (a pure-energy
  face like Surge) both switch to the same badge too - the die-cube
  corner one in particular had NO color coding at all before this
  (it inherited the die face's fixed cream text color, not its type).

Two more of the same "blanket CSS rule reaching through a new wrapper"
bugs this session has already hit twice, caught and fixed before they
shipped:
- `.rc-cost svg` / `.card-popover-cost svg` / etc. were forcing
  CostIcon's inner icon back to a fixed 11px regardless of the badge's
  own size prop, the same class of bug as the `.dietile svg`/
  `.championbox-body svg` ones from earlier passes - removed.
- `.championbox-name-row svg { color: var(--cc) }` would have won over
  EnergyBadge's own inherited cream color (inheritance loses to ANY
  matching rule regardless of specificity), turning the badge's white
  icon back to the accent hue - removed before it ever rendered wrong.

Verified live: champion box, roster chips, the roster/die-info popover,
Reserve Pool tiles, and the sideboard energy pool all show the new
circular badges consistently; a real purchase completes cleanly end to
end; a 4-energy sideboard pool (2 Wild singles + one 2-Claw pair)
renders as 4 correctly-grouped, correctly-overlapped circles matching
its own printed total. Zero console errors across every check.
`tsc -b`/`oxlint`/`vite build` clean.

## 2026-09-09 - Three real bugs in the last pass, fixed

Direct feedback on the just-shipped EnergyBadge work:

1. **The upper (opponent's) roster popover went off-screen entirely.**
   Real bug in the "open away from this board's own mat" rule from
   2026-09-05: for the opponent's board (roster-then-mat, sitting at the
   very TOP of the page), "away from the mat" meant opening upward -
   straight off the top of the screen, into nothing. Fixed to always
   open downward, per the correction: "that one is probably fine to show
   up underneath, since you won't be needing to click in the opponent's
   Reserve Pool while reading a character info." Your own roster
   (bottom of the page) has nothing below it either way, so this is safe
   there too - the mirrored ternary is gone entirely, just one direction
   now.

2. **The new EnergyBadge icon was too washed out.** "The white... needs
   to be BRIGHTER. It fades into the rest of the color." Two fixes: the
   icon's fill moved from the cream every other cutout/badge text on
   this page uses (`#fff8ec`) to pure white, and a 4-direction
   `drop-shadow` stack now outlines the icon's whole rendered silhouette
   - including its own internal cutout details, like Shell's spine line
   - without touching any icon's own stroke attributes (a plain CSS
   `stroke` override would have fought those, the same class of bug this
   session keeps finding in blanket selectors).

3. **The energy landed outside the die, on the wrong side.** "It's
   supposed to be in the lower left hand corner INSIDE the die itself."
   Two things were wrong at once: DieCube's own pre-existing top-right
   corner badge (for a pure-energy face like Surge) was never moved, and
   the NEW hybrid-face badge (added via an external wrapper span around
   DieCube) was pushed outside the die's own visible box entirely - a
   real bug, not just a wrong corner: `.die-cube-box` carries its own
   trailing `margin: 0 auto 3px`, so the wrapper's total height was 3px
   taller than the die itself, and every percentage-based position
   inside it landed on the WRONG box's edges. Fixed properly, not just
   patched: `DieCube` now takes an `energyCorner` prop and draws the
   badge itself, as a plain sibling of the rotating cube INSIDE
   `die-cube-box` - the same box the stat corners already position
   against - instead of a separate wrapper with its own sizing quirks.
   This also deleted the old, now-fully-redundant top-right badge/amount
   code for energy-kind faces, since the one true energy indicator now
   lives in one place for every face kind.

Verified live: the opponent's popover now renders fully on-screen
(positive y-coordinate, confirmed via bounding box, not just a
screenshot); a die's energy badge, zoomed to actual rendered size,
sits cleanly inside the die's own rounded corner with a crisp white
outlined icon; a full purchase still completes with zero console
errors across three separate rolls. `tsc -b`/`oxlint`/`vite build` clean.

## 2026-09-09 (later) - "Energy in your pool" moved to the rail

Direct feedback: "move the 'Energy in your Pool' to underneath the
Champion box, on top of the log." Moved from the left sideboard (where
it sat below the still-empty Basic Actions/Global Abilities panels) to
the right rail, between your own Champion box and the match log -
specifically YOUR energy, now sitting right above the log that already
tracks everything you've done with it, instead of grouped with two
panels that have no content in this game yet. Same panel/markup, just
relocated - `.sideboard-panel`'s styling (border/radius/background, no
fixed width) already adapts to whichever column width it sits in.

Verified live: sideboard now holds only Basic Actions and Global
Abilities; the rail reads Champion box -> Energy in your pool -> Log,
zero console errors.

(Separately, still open: comparing outline treatments for EnergyBadge's
icon after direct feedback that the shipped 4-direction drop-shadow
"just makes it muddy" - a quick side-by-side [no outline / the current
drop-shadow / a crisp SVG feMorphology outline / a soft centered glow]
was sent for a pick; the badge's own coloring is unchanged pending that.)

## 2026-09-09 (later still) - The muddy shadow becomes a real outline

Direct feedback: "I don't think the shadow makes it pop, I think it
just makes it muddy?" Rather than guess again, built a quick side-by-
side of the actual icon at its actual shipped sizes (12/14/16px, plus a
2x zoom for detail): plain white with no outline at all, the shipped
4-direction drop-shadow, a crisp SVG `feMorphology`-based outline, and a
soft centered glow. The zoomed comparison made the difference obvious -
the drop-shadow's blur reads as a soft, uneven halo, while
`feMorphology` (dilate the icon's own alpha mask into a hard-edged
shape, flood it solid, then merge the real icon on top) gives a
genuinely crisp line around the WHOLE silhouette, including internal
cutout details like Shell's spine line, without touching any icon's own
stroke attributes. User picked this one ("Let's go with D").

One filter def, not one per badge - SVG filters only need to exist once
per document; every `EnergyBadge` instance just references it via
`filter: url(#energy-badge-outline)`. Rendered once in
`DiceKingdomPage`'s own JSX (a hidden 0x0 svg, same pattern index-doc
symbol sheets use), since that's the branch every `EnergyBadge` call
site actually lives inside.

Also worth recording, since it's the reason none of this had to be
perfect: "the shield and the eye would have different color
backgrounds, right? So the color is the main differentiator when it's
really small, thus it's ok if the symbol isn't perfect." Confirmed -
each energy type's badge is colored to its own accent, so the outline's
job is just to keep the white symbol from visually fusing with that
color, not to make the symbol itself legible in isolation.

Verified live at real size (not just zoomed): the corner badge on a
Reserve Pool die, the Champion box's glyph, and the "Energy in your
pool" pips all show a crisp, non-muddy outline; a full purchase still
completes cleanly, zero console errors across two rolls. `tsc -b`/
`oxlint`/`vite build` clean.

## Die tile chrome removed, Bag rejoins Drawn This Turn, Used/Out of Play go icon-only (2026-09-10)

Three more compaction requests, all direct feedback in the same
message, now that every die's own face carries its full identity
(avatar, stats, energy corner):

1. **`.dietile`'s box was pure overhead.** It used to need a border,
   accent border-top, tinted background and shadow to read as a
   distinct object; now that the die-cube itself is the object, that
   chrome is gone by default (`border: 1.5px solid transparent`,
   `background: transparent`, no box-shadow) and reserved entirely for
   `.picked` - "we no longer need so much space in the box around the
   die... we can use it to help indicate selection." `.clickable:hover`
   also switched from a flat `var(--text-h)` border to `var(--cc,
   var(--text-h))`, so the hover cue uses the same accent color the
   selected ring does.
2. **Bag rejoins Drawn This Turn.** Direct feedback: "one thing we lost
   from the design was that 'Bag' was supposed to go underneath the
   Reserve Pool with 'Drawn this Turn'." Bag moved out of the left
   column (where it sat stacked under Used Pile/Out of Play) into a new
   `.mat-stash` grid cell in the middle column, alongside Drawn This
   Turn - the vacated left-column cell is now `.` (empty), matching the
   grid's own existing convention for a deliberately unused cell. Both
   zones inside `.mat-stash` get tighter padding and a `.dierow` that
   scrolls sideways instead of wrapping, so the whole cell reads as "one
   die row tall" rather than a full independent zone - "those areas...
   normally don't need their exact contents seen."
3. **Used Pile/Out of Play show just the symbol.** `DieTile`'s
   `!isRolled` branch now checks `zone === "UsedPile" || zone ===
   "OutOfPlay"` and renders only the card's `CHARACTER_ICONS` avatar (or
   `TardigradePhotoIcon` for a basic-pool die) - no name text, no stat
   placeholder, no energy. Bag/Drawn/Carried keep the existing
   name+stat text (they're either collapsed behind Bag's own button or
   rarely accumulate enough dice to need it).

Verified live: default reserve-pool tiles now show only the die cube
(no box), the selected-ring still reads clearly against that plain
background, both mats' Bag+Drawn cells sit correctly under Reserve
Pool with the bag popover still opening and overlaying correctly, and
an Out of Play die renders as just its Tardigrade sketch icon. Zero
console errors. `tsc -b`/`oxlint`/`vite build` clean.

## One more compaction pass: Bag/Drawn/Carried to a single line, real Tardigrade symbol, quieter selection (2026-09-10, later)

The previous round's Bag+Drawn cell still read as "way too much vertical
space." Four more pieces of direct feedback, same session:

1. **Bag, Drawn This Turn and Carried From Prep onto one line.** All
   three collapse into a single `.mat-tray` grid row spanning the mat's
   full width (previously Bag+Drawn were a two-zone cell in the middle
   column, Carried still separate on the right) - "the whole thing
   should be only as vertically high as one line of text." Each is now
   just `trayItem(label, count)` - plain text, no dice tiles, no "click
   to inspect" hint ("we'll let them figure that out"). Bag alone keeps
   its click-to-open inspector popover (contents are public info), now
   anchored off `.tray` itself rather than a `.zone-bag` wrapper that no
   longer exists. Found and fixed a real bug in the same pass: the
   button's own CSS used `font: inherit`, but a `<button>` doesn't
   reliably inherit font from its parent across browsers - "Bag" was
   rendering in the page's default button font while "Drawn This Turn"/
   "Carried From Prep" (plain `<span>`s) used the intended compact
   style. Fixed by giving `.tray-item`/`.tray-item-btn` the same
   explicit font declaration instead of leaning on inheritance.
2. **Out of Play/Used Pile's icon was the wrong icon.** The previous
   pass used `TardigradePhotoIcon` (the house-drawn sketch photo) for a
   basic-pool die's icon-only tile - direct feedback: "I was thinking
   just the same tardigrade symbol that is on the dice in the reserve
   pool," i.e. the vector `TardigradeIcon` `dieFaces.ts` already puts on
   every Tardigrade face's `avatar`. Swapped to that (the photo icon
   stays where it was for the bigger card-info popover header).
3. **"Surge" and "Selected" text dropped.** `DieTile`'s label fallback
   no longer prints "Surge" for a Tardigrade's energy face - the corner
   badge already says what it is. `rolledZone`'s Roll & Reroll label
   override no longer prints "Selected" either - "the bright... border
   should be plenty." Only "rerolled" survives as a labelOverride value.
4. **The tile itself shrank to match.** `.dietile`'s `width: 78px` (a
   leftover from when it held level text and a name label) is now
   `width: auto` with 3px padding - "that border can be a lot smaller,
   just slightly bigger than the die itself." The tile sizes to
   whatever it's actually showing (the 34px die, a 30px icon, or a
   label) instead of reserving fixed space no longer needed once
   Surge/Selected's text was removed. `.picked`'s ring dropped from 3px
   to 2px to match the smaller box.

Verified live: the tray reads as one line under Reserve Pool/Prep Area
on both mats (mat height dropped visibly in a full-page screenshot),
"Bag" now matches the other two labels' font after the fix, a picked
Reserve Pool die shows a tight ring with no "Selected" text and no
"Surge" label, and an Out of Play die shows the same vector Tardigrade
symbol as the die's own face. Zero console errors. `tsc -b`/`oxlint`/
`vite build` clean.

## Out of Play's icon needed a frame back, and the right rail no longer jumps on selection (2026-09-10, later still)

Two more pieces of the same compaction thread:

1. **Icon-only tiles got their "die" back.** Direct feedback: "we lost
   the 'die' part of the die in Out of Play - we probably want to keep
   that or things will get messy when there's multiple things in
   there." The bare icon (no frame at all) read as just a floating
   symbol once more than one sat in a pile. `.tile-icon` is now a flat
   34px tinted square (`color-mix` against the tile's own `--cc` accent,
   the same custom property `.dietile`'s style prop already sets) - a
   real "die-shaped" object again without bringing back the 3D cube
   (these never roll, so that would be misleading).
2. **The right rail no longer grows when a die is selected.** This was
   a known, previously-documented tradeoff (see `.dk-row-lane`'s own
   remarks above) - picking a die used to insert a whole "Selected die"
   panel above the action buttons, shifting them down and reading as
   jarring rather than informative. Direct feedback confirmed the panel
   itself is no longer load-bearing now that the die-cube shows its own
   stats and the selection ring is unambiguous: removed outright (along
   with `dieLabel`/`characterFaceInfo`, now unused in this file). The
   "Now" panel's eyebrow moved onto the same line as the step title
   (`<span>` inside the `<h3>` instead of its own line above it) -
   "the 'Now' box could at least combine the 'NOW' on the same line as
   ...the stage." And the rail's action-row buttons shrank
   (`.controlcenter button.btn` - scoped there, not global, so the
   pre-game "Start Match" button and card-popover buttons keep their
   normal size) plus three long two-button pairs got shorter labels so
   they'd actually fit the 300px rail on one line instead of wrapping:
   "Reroll Selected (n)" → "Reroll (n)", "Continue to Main Phase" →
   "Continue", "Proceed to Attack"/"Skip Attack Step" → "Attack"/"Skip
   Attack". Padding alone wasn't enough here - the button text itself
   was wider than the whole rail column, confirmed by measuring actual
   rendered button widths rather than guessing at a padding value.

Verified live: selecting a Reserve Pool die during Roll & Reroll no
longer changes `.controlcenter`'s measured height at all (127.6px
before and after, previously grew by 40px), "Reroll (1)"/"Continue"
and "Attack"/"Skip Attack" both render as one row instead of wrapping,
and an Out of Play die shows its Tardigrade icon inside a tinted
square frame. Zero console errors. `tsc -b`/`oxlint`/`vite build`
clean.

## Two small bugs from the icon-only piles: bad grouping, and a lopsided Wing badge (2026-09-10, later still)

1. **Out of Play wasn't grouping identical dice.** Direct feedback: "the
   spent tardigrade dice went to Out of Play, [and] grouped into
   separate piles. They're all the same die, so... they could be
   grouped all together... this does work properly when they go to the
   Used Pile." Real bug, not a display quirk: `groupDice`'s key included
   `level`/`effectiveAttack`/`effectiveDefense`/`energySymbolId`/
   `energyAmount` - fields describing whatever face a die was rolled to
   right before it left play, which differ die-to-die even for
   identical Tardigrades, and which the icon-only tile doesn't show
   anyway. Used Pile "worked" by coincidence (its dice more often
   happened to share a face); Out of Play just as often didn't. Added
   `ICON_ONLY_ZONES` (the same `UsedPile`/`OutOfPlay` set `DieTile`
   already checks for its icon-only rendering, now shared instead of
   duplicated) and grouped by card identity alone there, ignoring the
   rolled-face fields entirely.
2. **Wing's badge had a stray black sliver.** "Something a little off
   with the circle border for Wing energy. Didn't notice it with Claw."
   Measured it rather than guessing: every other energy glyph's
   farthest point from center sits around 25-26 units (well inside the
   64-unit viewBox's own 32-unit inscribed circle), but Wing's
   unscaled path reached about 34 - just far enough that the outline
   filter's dilate poked a sliver past the badge's circular edge,
   invisible at Claw's size but visible once dilated on a shape that
   already grazed the boundary. Wrapped `WingIcon`'s path in a
   `scale(0.75)` about center, bringing its own farthest point in line
   with the other three glyphs.

Verified live: Used Pile shows one grouped `×3` Tardigrade tile after
several were sent there across three turns (screenshot confirms real
in-game state, not a synthetic count), and Golden Eagle's champion box
energy badge renders as a clean circle with no black sliver outside
its edge, sitting alongside Wolf's Claw badge which was already clean.
Zero console errors (aside from an expected, pre-existing 403 from the
other seat's auto-skip attempt - unrelated to this change). `tsc -b`/
`oxlint`/`vite build` clean.

## First real mobile check: two responsive bugs, one of them long-standing (2026-09-07)

User checked the live site on an iPhone SE (375px CSS width) for the
first time this session and sent two screenshots.

1. **The step ribbon collapsed into a stack of near-circular blobs.**
   Measured rather than guessed (`.step-ribbon`'s own bounding box and
   computed styles at 375px): its width was 0px, and `.dk-titlebar`'s
   `grid-template-columns` computed to `200px 0px 300px` - the DESKTOP
   3-column template, not the `1fr` mobile override that was supposed
   to apply under 1100px. Root cause: that override (`@media
   (max-width: 1100px) { .dicekingdom .dk-titlebar { grid-template-
   columns: 1fr; } ... }`) sat near the TOP of the file, textually
   BEFORE `.dk-titlebar`'s own unconditional base rule further down
   (~line 357). Equal specificity, so cascade order decides - and a
   later unconditional rule beats an earlier media-conditional one
   regardless of whether the media query matches. That override had
   never actually applied at ANY viewport width since it was written;
   only `.dk-layout`'s neighboring override in the same block worked,
   because IT (unlike `.dk-titlebar`/`.step-ribbon`/`.dk-titlebar-
   right`) sits after its own base rule. With the middle column
   collapsed to 0px, `.step-ribbon` (a flex container with `flex-wrap:
   wrap`) had zero width to wrap chips into, so each chip's pill text
   wrapped onto 2-3 lines inside a barely-wider-than-tall blob instead.
   Fixed by moving the three misplaced overrides into a second `@media
   (max-width: 1100px)` block positioned right after their real base
   rules (next to `.step-ribbon`'s own definition), leaving only
   `.dk-layout`'s (correctly-placed) override in the original block.
2. **The mat's own 3-column layout fully reflowed on mobile instead of
   shrinking.** Not a bug exactly - a deliberate `@media (max-width:
   900px)` fallback that had never been checked on a real phone - but
   direct feedback rejected the design: "these should keep their
   position, just be smaller." The old fallback swapped
   `grid-template-areas` entirely, turning Used Pile/Out of Play
   (previously the left column) and Reserve Pool/Prep Area (previously
   middle-right) into one flat list of full-width rows in a different
   order - losing the whole left/middle-right relationship, not just
   shrinking it. Replaced with two narrower breakpoints (900px, then
   480px) that keep the EXACT SAME `grid-template-areas` as desktop and
   only shrink the two fixed side columns (196px → 130px → 88px) plus
   the grid gap - the shape survives, just smaller, matching what was
   asked.

Verified live at 375×667 (iPhone SE's real CSS viewport, not just
"under 900px" in the abstract): `.step-ribbon`'s bounding box is now
341px wide (full titlebar width, not 0), and `.dk-row-you .mat`'s
computed `grid-template-columns` reads `88px 139px 88px` - narrower,
same 3-column shape, not a single-column stack. Zero console errors.
`tsc -b`/`oxlint`/`vite build` clean.

## Mobile round 2: a fixed bottom action bar, and shrinking the empty Attack Zone (2026-09-08)

Confirmed CI/CD deploys automatically on push to `main` (corrects an
earlier assistant assumption this same round - the trigger lives
outside the repo, not as a `.github/workflows` file, so its absence
here isn't evidence there's no pipeline; saved to memory so this
doesn't get asserted wrong again). Two more pieces of direct feedback
from the live mobile check:

1. **The three page sections (sideboard, board, rail) stacking meant
   the turn controls sat far below the board itself.** "I have to click
   Roll then scroll up to see what happened, then scroll down to do the
   next action." The existing mobile order was opp/lane/you/railtop/
   railmid(turn controls)/railbottom/side - with a full board (both
   players' mats plus the combat lane) all stacked above it, `.dk-rail-
   mid`'s natural position could be several screens down. `position:
   sticky` wouldn't fix this - sticky only starts holding an element in
   place once the page has scrolled TO roughly its own natural resting
   position, which does nothing for someone reading content further up
   the page (e.g. still on the opponent's board, screens above where
   the controls naturally sit). Used `position: fixed` instead - pinned
   to the viewport's own bottom edge unconditionally, reachable from
   anywhere in the scroll - with `max-height: 42vh` + internal scroll
   for the rare tall state (a pending-choice chip list, block-
   assignment instructions) so it can never eat the whole screen, and
   220px of extra bottom padding added to the page so the fixed bar
   never permanently covers the sideboard's last panel.
2. **The Attack Zone's empty slots were much taller than their own
   content.** "Attack zone can probably be much smaller." `.lane-grid`'s
   two rows had a flat `minmax(84px, auto)` - a figure inherited from
   when a DieTile was a 166px (then 94px) card; today's tile is a
   ~40px auto-width die, so an empty "NO BLOCKER" slot was carrying
   nearly twice the height its own label needs. Dropped to `minmax(50px,
   auto)` (and the seam's middle row 34px → 26px to match), plus
   tightened `.combat-lane`'s own padding/margin. Also acted on the
   more general "there might be more space than necessary between
   [dice]" - `.dierow`'s gap dropped from 9px to 6px, sized for the old
   bigger tiles, now more than these ~40px auto-width ones need.

Verified live at 375×667: `.dk-rail-mid` computes `position: fixed;
bottom: 0px` regardless of scroll position - screenshotted at the very
top of the page (before any scrolling) and again after scrolling to
the opponent's board, both show the Now panel/action button still
pinned at the bottom without needing to scroll to it. The Attack Zone's
"NO BLOCKER" placeholders read visibly tighter. Zero console errors.
`tsc -b`/`oxlint`/`vite build` clean.

## Mobile round 3: one-line turn controls, collapsed Attack Zone/opponent roster, icon titlebar (2026-09-08)

Four more compression requests, all landing together:

1. **Turn controls collapsed to one line.** Direct feedback: "move the
   reminder text of what the turn is to an info icon... combine the
   turn name and the button on the same line, so that the whole turn
   control box is one thin line." The old `.now-header` (eyebrow+title,
   then a full guidance sentence on its own line, THEN a separate
   action-row block below) is gone. `STEP_GUIDANCE[step].text` moved
   behind a new `NowInfoButton` - a small icon that opens a popover with
   the reminder text, instead of always printing it. The whole render
   chain for "what does this step need from the player" was pulled out
   of JSX into a plain `stepContent`/`stepContentIsPanel` pair of values
   computed once, so it can be placed either inline next to the title
   (`.now-bar`, the common case: a button or two, or a short "waiting
   on..." note) or on its own line below (only for a REAL situational
   panel - a pending-choice picker, the Assign Blockers paragraph -
   which isn't the generic per-step reminder NowInfoButton now hides,
   and genuinely can't fit on one line). Verified the common case
   (Roll & Reroll, Main, even "Attack · Declare Attackers") all render
   as one row; the panel cases still show their real instructions below
   the one-line title bar.
2. **The opponent's roster collapses to icon-only.** "For now, I would
   make the whole thing one section, and tapping anywhere in there
   would expand to show the full details of all eight cards." Your own
   roster (what you're actually shopping from) is untouched;
   `renderBoard` now branches on `playerId !== you` to render a single
   full-width `.roster-collapse-toggle` button (icons only) in place of
   the detailed grid, toggled by one new `oppRosterOpen` state (not
   per-board - only the opponent's side ever needs it).
3. **"Dark mode"/"How to play" became icon buttons sharing the ribbon's
   row.** Two new small glyphs in `icons.tsx` - `HelpIcon` (a plain "?"
   circle) and `SettingsIcon` (a sliders glyph, not a literal gear - "a
   hand-drawn gear tooth shape is fussy at this size... reads as
   'settings' just as clearly"). `ThemeToggle.tsx` gained `SettingsMenu`
   (icon + popover holding the existing light/dark toggle); the old
   `<details className="how">` became `HowToPlayMenu`, same pattern.
   `.dk-titlebar`/`.step-ribbon`/`.dk-titlebar-right` all go `display:
   contents` on mobile so the ribbon chips and the two icon buttons
   become direct flex items of one shared row, wrapping together
   instead of each claiming its own full-width block. Real bug found
   measuring rather than guessing: the icon buttons' own popover was
   still anchored (`right: 0`) to their own tiny 26px wrap, which could
   land anywhere along the wrapped row - a 220px popover anchored to a
   button near the LEFT of the row ran off the left edge of the
   viewport. Fixed by making `.dk-titlebar` itself (a wide, stable box)
   the positioned ancestor instead, scoped narrowly (`.dk-titlebar
   .icon-menu-wrap { position: static }`) so NowInfoButton's own,
   differently-anchored popover elsewhere on the page is untouched.
4. **The Attack Zone collapses outside the three combat steps.** "Attack
   zone can also probably be collapsed until we get to those stages."
   Reverses an earlier decision (`renderAttackZone`'s own comment used
   to argue for "always visible, reads as a permanent part of the
   table") in favor of compression - collapses to a single-line
   `.combat-lane-collapsed` bar unless the current step is one of
   `select-attackers`/`assign-blockers`/`action-global-window`, OR a
   real attacker is still sitting in the zone (never hides actual game
   state, only the three-empty-placeholder-column view nobody's using
   yet).

Also fixed along the way: `.dk-rail-mid`'s `overflow-y: auto` (added
last round to cap a rare tall panel) would have clipped NowInfoButton's
popover, which has to open UPWARD out of that same fixed bar on mobile
(downward would run off the bottom of the screen). Moved the
scroll/max-height onto a new `.now-panel-scroll` wrapper around ONLY
the panel-case content, leaving `.dk-rail-mid` itself unclipped.

Verified live at 375×667: the titlebar renders as ribbon-chips-then-
icons all wrapping together; the opponent's roster toggle expands to
the full 8-card grid on tap; Roll & Reroll's title+button and even the
longer "Attack · Declare Attackers" + "Confirm Attackers (0)" both
render as one row; the Attack Zone shows a collapsed one-line bar
during Clear & Draw/Roll & Reroll/Main and the real lane once Attack is
reached; NowInfoButton's and the titlebar icons' popovers both measured
fully inside the 375px viewport (a real off-screen bug in the titlebar
case, caught by measuring bounding boxes rather than trusting the
screenshot). Zero console errors throughout. `tsc -b`/`oxlint`/`vite
build` clean.

## Mobile round 4: a possible tap-swallowing bug, the collapsed opponent mat, and a merged Champion+life panel (2026-09-08)

1. **"If I scroll at all, then trying to tap 'Draw' or 'Roll' resets
   the screen and does not actually Draw or Roll."** This is a known
   class of iOS Safari bug, not something reproducible in this sandbox
   (headless Chromium doesn't share WebKit's specific scroll/tap
   handling) - a `position: fixed` element can lag a repaint behind the
   page during/right after a scroll gesture, so the first tap right
   after scrolling can hit-test against a stale position instead of
   reaching the button, and gets swallowed by Safari settling its own
   scroll/chrome state. Applied the two standard mitigations: promoting
   `.dk-rail-mid` to its own GPU compositor layer (`transform:
   translateZ(0)` + `will-change: transform`, so it's genuinely pinned
   rather than repainted late) and `touch-action: manipulation` on its
   buttons (removes the ~300ms tap-vs-double-tap-zoom delay that makes
   a tap easy to misread as part of a scroll). Can't confirm from here
   whether this fully resolves it on a real device - worth a direct
   follow-up check.
2. **The user's own suggested fallback, implemented as a genuine
   improvement regardless of (1):** "can we default the focus to the
   active player's mat?" A new effect scrolls whichever board belongs
   to `game.activePlayerId` into view after every action (keyed on
   `game.version`, so it fires on Draw/Roll too, not just an actual
   turn change - the exact case (1) was about), using `block: "nearest"`
   so it's a no-op whenever that board is already adequately visible -
   only a genuinely bad scroll position gets corrected.
3. **The opponent's mat compresses to Field Zone + one-row Reserve Pool
   when it isn't their turn.** "The main thing I would want to know
   about my opponent's mat on my turn, aside from the characters in
   their field zone, is if they have any energy in their Reserve Pool
   to spend on globals." `renderBoard` now builds a `collapsedMat`
   alongside the full `mat` (sharing the same `fieldZone` JSX so Field
   Zone's own clickable/picked behavior - needed for Assign Blockers
   too - isn't duplicated) and picks between them via `collapsedOpponent
   = isOpponentBoard && !isActivePlayer`. Used Pile/Out of Play/Prep
   Area/the Bag tray/all drop out entirely rather than shrinking further
   - none of them inform a decision on your own turn. Uses the same
   `activePlayerId`-based definition of "active" the rest of the page
   already uses for turn-mine/turn-waiting styling, so it stays
   collapsed through Assign Blockers (activePlayerId is the attacker
   for the whole turn, not the momentary defender) - Field Zone (what
   blocking actually needs) is still fully visible and clickable there
   either way, so this doesn't block play.
4. **ChampionBox merged with the life total it used to sit next to.**
   "Since we've moved the turn controls, [the Champion panel] would
   just be the score and the champion details - can we try to squeeze
   that into a thin panel?" Dropped the standalone `LifeBox`/
   `.life-panels` grid and the old role-label-then-72px-portrait layout
   entirely; `ChampionBox` is now one row (a 30px icon, role, name,
   energy badge, and the life total at the far end) with the passive
   text as a second, smaller line underneath - measured at 45px tall
   total, down from well over 100px.

Verified live at 375×667: the merged Champion box renders as one
45px-tall row per player; the opponent's mat collapses to Roster (icon
bar, from last round) + Field 0 + Reserve Pool 0 while it's the user's
own turn, and your own mat stays fully expanded (Used Pile/Out of
Play/Prep Area/roster all present) at the same time; ending the turn
and reaching Assign Blockers keeps the opponent's mat collapsed
(matches the existing `activePlayerId` semantics the rest of the page
already uses) while Field Zone stays clickable. Zero console errors
(aside from the expected, pre-existing 403 from the other seat's
auto-skip attempt). `tsc -b`/`oxlint`/`vite build` clean.

## The Champion panel, round 2: a real miscommunication, sorted out with a preview question (2026-09-08)

The merged Champion+life "thin panel" from last round wasn't what was
meant: "I said 'panel' and you translated that to 'row.' I meant
column, like we had it previously." Asked a clarifying question with
two ASCII mockups rather than guess a third time (this was already a
second miss on the same feature) - the user couldn't pick from
description alone, and gave the actual requirement instead: "we'd
always want the life totals to be visible somewhere, I don't want to
have to scroll to see if I'm winning or losing... the 'energy in your
pool' is only helpful if it's visible when I'm purchasing a character."
Two genuinely separate asks, not one:

1. **Life totals need to be scroll-proof, not just "compact."** New
   `Scoreboard` component - a real `position: fixed` bar pinned to the
   TOP edge on the narrow layout (same technique `.dk-rail-mid` already
   uses for the bottom, mirrored), showing just both players' life
   totals. Nothing else lives here on purpose: champion name/ability is
   reference material worth looking up occasionally, not something
   that earns a permanent pin the way "am I winning" does. `.dicekingdom`
   gained matching `padding-top` so the fixed bar doesn't cover the
   ribbon, same as the bottom bar's own `padding-bottom`; the CSS block
   sits after `.scoreboard`'s base rule, not up with `.dk-layout`'s
   override - the ordering bug from `.dk-titlebar`'s fix two rounds ago
   would have silently repeated here otherwise.
2. **"Column, like we had it previously" was about ChampionBox's own
   text, not a request to keep life inside it.** With life now living
   in Scoreboard, ChampionBox went back to a real stacked column - role
   label, then name+badge, then the passive note, each its own line -
   instead of the squeezed single row from last round. No life line in
   here at all any more.
3. **"Energy in your pool" gated to the Main step**, where spending it
   is actually on the table, instead of a permanent sideboard panel -
   direct feedback confirmed it's only useful during purchasing.

Verified live at 375×667: `.scoreboard` computes `position: fixed; top:
0px` and measures 55px tall regardless of scroll position (screenshot
at the initial view and again after scrolling past several boards'
worth of content both show it pinned); ChampionBox reads as three
stacked lines (ROLE, then NAME+badge, then the ability note) with no
life number in it; "Energy in your pool" is absent outside Main and
present with the right total once there. Zero console errors. `tsc
-b`/`oxlint`/`vite build` clean.

## Scoreboard, round 3: from a top bar to a right-edge column (2026-09-09)

Direct feedback on the fixed top bar from the previous round: "That
could work... but vertical space will be at a premium. I'd like to try
it with that information in a thin column on the right side." Right -
a full-width top bar spends the one resource this page is shortest on
(height, with everything already stacked into one long scroll);
`.scoreboard` turns sideways instead on the narrow layout, same fixed
technique, different edge: `position: fixed; top: 0; right: 0; bottom:
0;`, 54px wide, both life totals stacked vertically instead of side by
side. "Opponent" shortened to "Opp" in the JSX (matches "You"'s own
length) - it doesn't fit a 54px column at any reasonable size.
`.dk-rail-mid` (the bottom action bar) now stops at `right: 54px`
instead of running the full width, so the two fixed elements sit flush
in the corner instead of overlapping; `.dicekingdom` swapped its
`padding-top` (needed for the old top-bar version) for a matching
`padding-right`. Real bug caught before it shipped, by measuring
rather than eyeballing: `.scoreboard`'s `width: 54px` didn't include
its own padding (default `box-sizing: content-box`), so the rendered
column was actually 62px wide while the page had only reserved 58px
and the bottom bar only backed off 54px - an 8px sliver where the two
fixed elements genuinely overlapped. Added `box-sizing: border-box`,
confirmed via bounding boxes: column now spans exactly 321-375px,
bottom bar exactly 0-321px, no gap and no overlap, and
`document.documentElement.scrollWidth` stays at the true 375px (no
horizontal scrollbar introduced).

Verified live at 375×667: screenshotted at the top of the page and
again after scrolling well past the roster/mat/attack-zone content -
both life totals stay pinned to the right edge throughout, spending no
vertical space at all. Zero console errors. `tsc -b`/`oxlint`/`vite
build` clean.

## Everything moves into the column, and a two-column champion picker (2026-09-09)

Direct feedback: "move the other stuff from that panel into that
column as well - the active team text and the champions. We may not be
able to fit the Champion name on there, but we should be able to fit
the Avatar, the symbol, and the energy vertically. 'Invite' and 'Copy
link' can stay on the bottom for now." Plus, separately: "can we do the
two column approach with the 'select Champion' screen as well, so I
don't have to scroll?"

1. **ChampionBox and "Active: X" both folded into Scoreboard.** The
   two standalone ChampionBox panels (dk-rail-top/-bottom) and the
   `.active-line` "Active: X" text are gone. Each `ScoreboardSide` is
   now a tappable summary - label (You/Opp), avatar, energy badge, life
   - with a popover for the one thing that doesn't fit a 54px column:
   name and ability text (same "always-visible summary, full detail on
   tap" split this session already used for NowInfoButton and How to
   Play). "Active" is a highlight on the live side now
   (`.scoreboard-side.turn-mine`/`.turn-waiting`, the same green/amber-
   grey the rest of the page already uses for this) instead of separate
   text - the column's own You/Opp labels already say which side is
   which. The popover opens LEFTWARD on the narrow layout (`right:
   calc(100% + 6px)`, vertically centered on its own trigger rather
   than anchored to a top/bottom edge) - the column is pinned at the
   viewport's own right edge, so a normal downward-right popover would
   run off-screen, and a segment can sit anywhere along the column's
   full height (unlike the titlebar/turn-controls popovers, which
   always open from a predictable edge).
2. **The pre-game champion picker went two columns too** (Player 1 |
   Player 2, side by side) - also collapsed the two players' near-
   identical JSX blocks into one `.map()` over `[{label, value,
   setValue}, ...]` along the way, since they'd only ever differed by
   which setup state they wrote to. Real bug caught by measuring, not
   assuming the restructure alone was enough: `document.body.
   scrollHeight` was still 824px against a 667px viewport after the
   two-column change. Root cause wasn't the picker at all - `.dicekingdom
   { padding-bottom: 220px }` and `{ padding-right: 58px }` (reserved
   for the in-game fixed action bar and Scoreboard column) apply to
   BOTH screens, since the pre-game screen shares the exact same
   `.dicekingdom` wrapper class, but the pre-game screen has neither
   fixed element - that padding was pure dead space there. Fixed with
   `:has()`: `.dicekingdom:has(.dk-rail-mid)` and `.dicekingdom:has(.scoreboard)`
   scope each padding to instances that actually contain the element
   it's clearing space for, no JSX changes needed. Also trimmed the
   intro text (h1/dek) and `.panel` padding at the same breakpoint,
   and `.champ-opt`'s own icon/padding/font, since even the narrower
   per-column champ-pick grid was taller than it needed to be.

Verified live at 375×667: the pre-game screen's `document.body.
scrollHeight` now reads exactly 667px (was 824px) - the picker fits
with zero scrolling, confirmed against a real measurement rather than a
screenshot alone. In-game, both `.scoreboard-side`s show label/avatar/
badge/life stacked correctly, the "You" side (active) shows the green
turn-mine glow, tapping it opens a popover with the champion's real
name and ability text fully inside the viewport, and `.championbox`
count is 0 (confirms the old panels are actually gone, not just
hidden). Zero console errors. `tsc -b`/`oxlint`/`vite build` clean.

## Scoreboard polish: a divider, a mirrored column, and another blanket-selector bug (2026-09-09)

Three quick pieces of direct feedback on the last round's work:

1. **A vertical divider between Player 1 and Player 2** on the pre-game
   picker - "let's put a vertical bar or some visual distinction
   between them." `.champ-pick-column:first-child { border-right: 1px
   solid var(--border); }` - two side-by-side 4-option grids with the
   same options read as one continuous block without it.
2. **The scoreboard column mirrored so both life totals sit adjacent.**
   "Mirror the life, energy, etc on the bottom, so that both life
   totals are directly next to each other." Opponent (top of the
   column) still reads label→avatar→badge→life top-to-bottom, so its
   life lands at the bottom of its own segment; `.scoreboard-side.mine
   .scoreboard-tap { flex-direction: column-reverse; }` flips only
   "mine" (the bottom segment) to life→badge→avatar→label, so ITS life
   lands at the TOP of its segment - the two numbers now sit right next
   to each other across the gap, with both labels pushed out to the
   column's outer top/bottom edges instead.
3. **The Claw energy badge was bleeding outside its circle.** Same
   recurring bug class as `.championbox-body`'s own fix earlier this
   session, caught on sight this time rather than needing a side-by-
   side comparison: `.scoreboard-tap svg` (written for the champion
   avatar, a DIRECT child) was a descendant selector, so it also
   reached EnergyBadge's own inner icon svg two levels deeper inside
   `.energy-badge`, forcing it to 26px regardless of EnergyBadge's own
   14px sizing and ballooning it past its own circle's edge. Scoped to
   `.scoreboard-tap > svg`/`> img` (direct children only) - the same
   fix shape as every other instance of this bug pattern this session.

Verified live at 375×667, deviceScaleFactor 4 for a close look at the
badge specifically: the picker shows a visible rule between the two
columns; the scoreboard screenshot shows both "20"s adjacent across the
gap with OPP/YOU pushed to the outer edges; a cropped screenshot of
just `.energy-badge` shows a clean circle with the Claw icon fully
contained, no bleed. Zero console errors. `tsc -b`/`oxlint`/`vite
build` clean.

## Champion packs mix energies now, not monochrome (2026-09-12)

Direct feedback: "mix up the energies a bit. So for the champion packs
of eight characters, I'd like to keep four of them the same energy type
as the champion, two of them be a 'symbiotic' energy type, and then one
of each of the others," plus a cost-curve rule for the four own-type
picks ("at least one 2-cost and one 3-cost... a mid-range and a higher
cost power card" - the other four "can be more or less random"). Every
Champion's pack had been all 8 of its own energy type since the
2026-09-06/07 roster expansion - this was the first real break from
that.

**Symbiotic pairing, confirmed with the user**: Claw<->Wing (aggro +
tempo - hit fast) and Shell<->Eye (defense + control - grind it out).
Chosen partly for archetype fit, partly because it makes the
redistribution math come out exactly even: each energy pool has 8
cards, and 4 (own) + 2 (partner) + 1 + 1 (the other two) = 8 - a clean
partition with nothing left over, if every pool has exactly 8.

**The real cost data didn't support that on its own**, checked before
touching anything: Claw's 8 costs were 2/4/4/5/5/6/6/6 (no 3-cost),
Wing's were 3/3/4/4/4/4/4/5 (no 2-cost), Eye's were 3/3/4/4/5/6/6/7 (no
2-cost) - only Shell already had a full curve. Direct instruction on
how to close the gap: "I'd rather find cards in the catalog to fill out
the decks that [than] change the numbers on existing cards. Shouldn't
be too hard to find another 2 or 3 cost to port to our engine" - so
three new Characters were mined from the wider 145-card migrated DPS
pool (`DpsCards.cs`, the same "already buildable against the closed
vocabulary" source CARD_INSPIRATION.md's original 45 picks came from),
not from renumbering any of the existing eight:

| New Character | Energy | Cost | Ability | Source |
|---|---|---|---|---|
| Mongoose | Claw | 3 | Whenever this levels up: deal 2 damage to a target creature. | Toad, "Secondary Mutation" (DPS054) - dropped its affiliation-gated "Teamwatch" second clause |
| Swift | Wing | 2 | On attack: draw a die into your Prep Area. | Beast, "Combat Ready" (DPS098) - dropped its one-time meta-cost "Founder" clause; printed cost was already 2 |
| Cuttlefish | Eye | 2 | On attack: spin a target opposing level 1 creature to an energy face. | Iceman, "Icy Interference" (DPS034) - cost discounted from its printed 4 (no closer-fitting Eye pick prints at 2; same "cost is a starting point, not balanced" latitude CARD_INSPIRATION.md's Method section already claims) |

That grows Claw/Wing/Eye to 9 cards each (Shell stays at 8), so each of
those three pools has exactly one card left over after the 4+2+1+1
split - Orca, Monarch Butterfly, and Anglerfish are still real,
findable `Catalog` entries, just not on any Champion's team yet.

**`DiceKingdomConfig.CharactersByEnergyType` (per-energy-type) was
replaced outright with `CharactersByChampion` (per-champion)** - the
old shape had no way to express "borrow 2 from another pool." Only one
real call site needed updating (`V2GamesController.BuildPlayer`, keyed
on `champion.Id` now instead of `champion.EnergySymbolId`) -
`GameSetup.SeedTeamDice` was already fully generic (just seeds
`DieLimit` copies of whatever's in `TeamCardIds`, no energy-matching
assumption), so no engine change was needed at all, confirmed by
reading it before assuming otherwise.

Final packs (own 4 first, then the 2 symbiotic, then 1 + 1):

- **Wolf (Claw)**: Honey Badger(2)/Mongoose(3)/Wolverine(4)/Tiger(6),
  Mountain Goat(3)/Greyhound(4) [Wing], Hippopotamus(4) [Shell],
  Elephant(6) [Eye].
- **Armadillo (Shell)**: Hermit Crab(2)/Pangolin(3)/Musk Ox(4)/Snapping
  Turtle(5), Fox(5)/Cowbird(3) [Eye], Cape Buffalo(6) [Claw],
  Hummingbird(4) [Wing].
- **Golden Eagle (Wing)**: Swift(2)/Barn Swallow(3)/Osprey(4)/
  Albatross(5), Grizzly Bear(5)/Peregrine Falcon(6) [Claw], Box
  Turtle(3) [Shell], Barn Owl(4) [Eye].
- **Great Horned Owl (Eye)**: Cuttlefish(2)/Magpie(3)/Hyena(4)/Raven(7),
  Opossum(3)/Queen Termite(4) [Shell], Stoat(4) [Claw], Homing
  Pigeon(4) [Wing].

Bonus, not a design goal going in: this gives the Tardigrade Surge
face's Wild pip - previously just a rare bonus, since every card in a
team was the same type anyway - a real reason to matter. It's now the
one guaranteed way to pay an off-type splash card's purchase cost.

**Two new tests, not just updated old ones**: `Every_Champion_Has_
Exactly_Eight_Characters_With_No_Duplicates` (each pack is 8, no
repeats within one, no card shared across two Champions) and
`Every_Champions_Own_Energy_Characters_Cover_A_Real_Cost_Curve`
(asserts the RULE - a 2, a 3, and a 5+ present in each Champion's own-
energy subset - not today's specific picks, so a future roster edit
that breaks the curve fails loudly instead of silently). Also fixed
`V2GamesControllerTests`' now-wrong `Create_Builds_Each_Team_From_Its_
Champions_Energy_Type` (asserted every card `StartsWith("DK-CLAW-")`,
the exact invariant this change intentionally breaks) to check "matches
`CharactersByChampion` exactly" instead. 322 V2 + 580 Engine + 13 Api
tests pass.

Verified against the real running API, not just the test suite: a
`POST /api/v2/games` for Wolf vs. Great Horned Owl returned exactly the
8+8 card ids listed above (not the old all-Claw/all-Eye lists), and a
headless-Chromium screenshot of Wolf's actual roster strip shows all
four energies' icons side by side on one team.

## Basic computer opponent (2026-09-15)

Desktop `/dice-kingdom` only - added a "Play vs Computer" checkbox on
the setup screen that makes Player Two a rule-based bot instead of a
second human seat, so the game is playable solo. Deliberately not
smart: no lookahead, no combo/keyword awareness, just per-step
heuristics (`web/src/dicekingdom/bot.ts`, pure decision functions taking
`GameState` + `CardDef` lookup and returning what to do next) - field
the best affordable character or buy the priciest affordable card,
attack with every fielded die that has nonzero attack, block using a
kills-then-survives greedy match, satisfy a pending choice's minimum
count. `DiceKingdomPage.tsx` drives it: a `setInterval` heartbeat
(`BOT_MOVE_DELAY_MS` = 700ms, deliberately a heartbeat and not a one-
shot re-schedule off `game`'s own version - see below) calls
`performBotAction` whenever `bot.ts`'s `decisionOwner()` says it's the
computer's move.

**Two real "stuck forever" bugs found only by an actual multi-turn
Playwright playthrough** (`~/.devtools/playwright/vs-computer.js`, not
kept in the repo - ad hoc), neither caught by `tsc`/`oxlint`/a quick
click-through:

1. The first scheduler design rescheduled itself by reacting to
   `game.version` changing - seemed right (every real move changes the
   version) until the very first `runBot` failure, which by definition
   changes nothing, so nothing ever re-triggered the effect and the
   computer's turn just stopped. Fixed by switching to a `setInterval`
   heartbeat that re-checks and retries every tick regardless of
   whether the previous attempt did anything, rather than a `setTimeout`
   chained off state changes.
2. Bigger one: this app's pass-and-play was never actually "one browser,
   both seats, freely" - `seats.ts`'s `tokenFor()` is ONE stored
   "who am I" flag per browser tab (real two-human pass-and-play here
   means a second browser CONTEXT via the invite link, not sharing a
   tab), so the shared `api` client could only ever act as Player One.
   Every computer action 403'd with "It is not your turn" until `api.ts`
   grew `apiAs(gameId, playerId)` - the same client shape bound to one
   specific seat's own remembered token (both tokens are already saved
   locally for a vs-computer game, same `rememberSeats` call ordinary
   pass-and-play already made) - and `performBotAction` switched to it.
   The pre-existing generic "auto-submit an empty Assign Blockers/
   Action-Global-Window" effect had the exact same bug (it also used the
   shared `api`) and got the same fix, resolving correctly identifies
   the required actor via `decisionOwner()` now instead of assuming
   "whoever this tab is" is always right - true in ordinary pass-and-
   play, false here. Both fixes are provably no-ops for ordinary two-tab
   play (verified with a normal-hotseat Playwright run): `apiAs` finds
   the same single token `tokenFor` would have, or finds nothing and
   fails exactly as silently as before.

Also worth knowing about the response DTO: `yourPlayerId` reflects
whichever seat token the REQUEST carried (`V2GamesController.Result`),
so a bot action submitted via `apiAs` flips it to Player Two for that
one response. Patched back to Player One (always the human, by this
mode's own construction) inside `runBot`/`runQuiet` rather than left to
self-correct on the next poll - otherwise the You/Opp boards visibly
swap for up to `POLL_INTERVAL_MS` after every computer move.

Known gap, not a bug: the bot only ever buys/fields dice it directly
owns or controls - it can't purchase a shared/community Basic Action die
even though the rules allow it, because `CardDef` (the client's card
shape) doesn't carry a card-type/community flag to tell those apart.
DiceKingdomConfig doesn't have any Basic Actions among the launch
Characters yet, so this doesn't currently cost the bot anything real;
revisit if that changes. Verified end-to-end via
`vs-computer.js`: a ~150-action scripted playthrough (computer fully
autonomous, a human side that only ever skips/blocks nothing) ran many
full turns with real purchases, fields, attacks, and damage (life went
to -25) with zero stuck steps and zero uncaught errors.

## Bug: KO'd dice never left the Attack Zone on mobile (2026-09-19)

Root cause was client-side, not the engine: `run()` cleared `blockAssignments`
whenever the step wasn't `assign-blockers`, and `declareBlockers` lands on
`action-global-window`, so "Resolve Damage" sent `[]` and the server (which
doesn't persist pairings) treated every attacker as unblocked - no combat
damage to blockers, no KOs. Now cleared only outside assign-blockers /
action-global-window (mobile and desktop pages both had the line).

Follow-up (2026-09-19): with pairings now surviving, the bot's heartbeat effect
(deps `[vsComputer, gameId]`) still saw its first-render `blockAssignments`
(`{}`), so it never resolved damage after the human blocked -> stuck on
"Waiting…". Bot now reads pairings via `blockAssignmentsRef` (both pages).

## Gang-block hang, Used/Prep styling, Bag contents (2026-09-19)
- Stuck "Waiting… Armadillo is acting" after Wolf put 2 blockers on one attacker:
  `V2GamesController.AssignCombatDamage` threw "more than one blocker" (bot
  swallowed it). It now auto-splits: lethal (remaining Defense) to each blocker
  in order, remainder on the last. Not yet a player choice.
- Mobile mat: Used = dimmed/dashed tiles with ✕; Prep = lit panel with ↻.
- Mobile mat: Bag count is a button that lists the bag's contents by card.

## Piles as tappable panels, bot pacing/purchasing/blocking (2026-09-19)
- Mobile: Used/Prep/Out/Bag (yours AND opponent's, incl. the collapsed
  "N used / N prep…" row) open a `PileDetail` panel of glyph+name+count chips.
- Bot heartbeat 700ms -> 2000ms; the "no blockers -> auto Resolve Damage" also
  waits 2s so the player can see what happened.
- Bot never bought: it fielded first (Tardigrades cost 0, so always) and passed
  energy in arbitrary order. Now buys first ~2/3 of the time when affordable,
  with a type-matching cheapest-energy picker (`pickEnergy` in bot.ts).
- Bot blocking was intentional-but-dumb (blocked only if it killed or
  survived, so 0A/2D vs a 2+ attack never blocked). Now chump-blocks any
  attacker with Attack > 0 as a fallback (KO'd dice just go to Prep).

## Pile sheets + a broken deploy (2026-09-19)
- The previous commit ("tappable pile contents") had a leftover JSX fragment and
  did NOT build (`vite build` failed) - its deploy would have failed, so the user
  kept seeing the old UI. **`tsc --noEmit -p .` checks nothing in this repo; use
  `npx tsc --noEmit -p tsconfig.app.json` and `npx vite build`.**
- Used/Prep/Out/Bag on either mat now open a bottom `PileSheet` of real die
  tiles (FacedownTile for unrolled dice) with names; state lifted to the page.
  Verified headless: `~/.devtools/playwright/pile-sheet-check.js`.

## Pile strip + smarter energy spend (2026-09-19)
- Pile view is now an inline `PileStrip` inside the owning mat (36px tiles, no
  overlay) - the full-screen sheet blacked out the game.
- `pickEnergy` (bot.ts, shared by the human Buy/Field auto-select and the bot)
  now searches subsets and orders the offered dice so the LAST (partially spent)
  die is the one that spins down usefully: Tardigrade double -> its 1A/1D single
  face (best), Character double -> bare single energy, else the pip is lost.
  Engine spends in offered order (TurnEngine.SpendEnergy/TrySpinDown).

## Attack Zone combat preview - defence meters (2026-09-19)
Design option 6a (Claude Design handoff, "Defence meters") implemented on the
mobile Attack Zone: under every die with a blocker relationship, a bar of its
own Defense (grey = damage already marked, red = damage this combat would add)
plus "-N" and a KO tag when lethal. `combatPreview()` mirrors the server's
split (attacker's Attack goes to its blockers IN ORDER, lethal to each, rest on
the last; each blocker hits the attacker for its full Attack), so re-ordering
blockers changes who is KO'd. New `V2DieDto.Damage` carries marked damage.
Approximation: ignores Fast's two-wave ordering and on-damage abilities.
Verified headless (gang-block playthrough). Blocker-side "damage dealt" is the
attacker's own meter; option 6b's threads were NOT used (clutter).

## Motion pass: flying dice + resizing phase card (2026-09-19)
Direct feedback: Roll -> Main was a hard cut; dice blipped between zones.
- `web/src/dicekingdom/dieFlights.ts`. `useDieFlights` snapshots every
  `[data-fly-id]` element (dice `die:<id>`, Buy tiles `card:<cardId>`) after each
  commit and, next commit, launches a fixed-position ghost clone from the old
  spot to the new one when a die's zone/lane/region changed. Ghosts track the
  destination live each frame; the real destination die stays hidden until
  landing. No element any more (spent/KO'd/bought) -> flies into
  `[data-pile="mine|opp-used|prep|out|bag|reserve"]`; a KO first shakes + flashes
  red (~420ms, `dkKoShake`) then flies to Prep. A fresh draw flies out of its pile.
- `usePhaseHeight` animates the persistent `.dkm-phase-shell` height when the
  phase card changes (Tray -> Buy "expands"); the keyed card inside still fades in.
- Cosmetic only; disabled under prefers-reduced-motion. KO flight path is the
  same code as the purchase/spent-energy path but was not exercised end-to-end
  headless (needs a real combat KO) - watch for it in play.
- Gotcha: hooks must sit ABOVE the page's `if (!game) return` early return.

## Motion pass follow-ups (2026-09-20)
- Draw-to-Tray: a die leaving a small pile now starts as a full-size die at ~0.35
  scale centred on the pile (was a pile-sized box holding a full-size clone ->
  ballooned then snapped). Ghosts now scale about their centre.
- Declare Attackers replayed the flight: `run()` committed the cleared local
  state (pending attackers) urgently and `setGame` in a transition, so for one
  frame the dice were back in Field (lane->Field->lane). All of that state now
  updates inside the same `startTransition`. Also only a real change of region
  (field/lane N) or the phase card swapping under a stage die triggers a flight
  - a zone change alone no longer does.
- Spent energy dice (Reserve -> Used) now use a distinct quick shrink-and-fade
  "spend" flight so they don't read as a second die being fielded.
- Opponent purchases fly from their Roster button into their Used pile.
- Debug: `window.__dkFlights = []` in the console logs why each flight launched.
- NOT verified: an opponent die's KO shake-and-fly. Code path is the same as my
  own dice's (vanish -> `opp-prep` target); the headless harness never produced a
  bot-die KO (bot dice leave play when unblocked; harness blocking loop stalled).

## Opponent Reserve row + Prep styling (2026-09-20)
- Opp mat now shows a "Their reserve" row of their rolled Reserve dice (was only
  the energy total in the header, so fielded creatures appeared from nowhere).
  Fielding/spending now flies out of/into that row via the existing flight layer;
  flight regions are now `data-region` named (field-mine/field-opp/opp-reserve)
  so reserve -> field inside one mat still counts as a move.
- Prep looked odd because only that cell had padding/box; all pile cells now share
  the same box and only Prep is tinted.
- Observed, not fixed: during the opponent's Roll step the phase stage still
  shows MY "Tray - tap to select for reroll" card.


## Lane combat, log, fielding payment (2026-09-21)

Direct feedback from playing a vs-Computer match:

- **A lane is one fight.** Attackers declared into the same lane pool their
  Attack against the lane's blockers, and the lane's blockers pool their
  Attack back across its attackers (both lethal-first in lane order,
  remainder on the last - automatic, not yet a player choice). The UI only
  ever attached a lane's blocker to the FIRST attacker, which left the
  second one "unblocked"; `CombatEngine.AssignCombatDamage` now groups by
  `Lane` and ignores which attacker a blocker was assigned to. Overcrush
  is per lane: 2+ attackers, or any attacker with the keyword, and the
  leftover (combined Attack minus blockers' Defense) hits the player once
  every blocker is gone. Deadly engagement, Unblockable and MinBlockers are
  lane-aware too. Mobile lane chip/breakdown/preview mirror it.
  Desktop still declares `i % 4` lanes, so 5+ attackers would share one.
- **Ability effects are logged** (damage, KO, life, draw, combat flags,
  moves, spins) via `LogAbility` in `EffectInterpreter`; each turn opens
  with a `IsTurnStart` log entry (rendered as a divider); the cap is 5000
  and mobile's Log header expands to the whole game.
- **Computer opponent only attacks with 2+ Attack** (`BOT_MIN_ATTACK`).
- **Fielding asks which energy dice to spend** (`PaymentSheet`): dice are
  spent in tap order, the last can be partly spent. Skipped when free or
  when every energy die is needed anyway. Purchases still auto-pay.
- **The opponent's Roll & Reroll now shows THEIR tray** (it used to show
  the viewer's own leftover dice).

## Mobile quick-buy strip: most expensive affordable first (2026-09-24)

- The three-tile Buy strip used to show the first three roster cards in
  roster order, so with 6 energy it suggested the 2- and 3-cost cards.
  Now it shows the affordable cards by cost, highest first. If fewer than
  three are affordable, the remaining slots go to the cheapest cards you
  can't afford yet, i.e. the ones closest to buyable. The Full Roster sheet is
  unchanged.
- (2026-09-25) The Buy strip is hidden on the opponent's Main phase too.
  It only showed YOUR roster, which you can't act on during their turn, and their
  Reserve row in the opponent mat already shows what they have to spend.

## Lane order, phantom blocker log line, per-level cost on dice (2026-09-25)

- **Lane damage goes outward from the middle.** Within a lane, combat
  damage goes to each side's first die first. The side drawn above the
  middle is now stacked in reverse, so that first die sits next to the
  middle line where the teams meet. Before, the top side took damage
  from the outer edge in.
- **Attackers keep their declared order.** New `DieInstance.AttackOrder`
  (set in `DeclareAttackers`, cleared on return to the field, on the DTO
  as `attackOrder`). `CombatEngine` walks each lane in that order, and
  mobile stacks by it. Before, confirming the declaration re-sorted a
  lane into internal die order (Mongoose-then-Tardigrade came back as
  Tardigrade-then-Mongoose), and the damage order followed that too.
- **No "leaves every attacker unblocked" after "declares no attackers".**
  The step is still entered and auto-passed by the client (see the
  2026-09-15 notes). It just doesn't log when there was nothing to block.
- **Die tiles show the rolled level's fielding cost.** `facesFor` copied
  slot 0's (level 1) cost onto whatever face was showing, so a level-3
  Mongoose read 0 while fielding it asked for payment. This was missed
  when costs became per-level.
- **Mobile can answer pending choices now (real bug, game-breaking).**
  Mobile had no UI for `pendingChoice`; only the bot's code path could
  answer one. Fielding Honey Badger ("On Field: deal 1 damage to a
  target creature") with more than one legal target left the server
  waiting on a choice the player couldn't see. Every later action then
  failed with "Resolve the pending choice before taking another
  action", so the game was stuck. New `ChoiceSheet`: a bottom sheet
  with the candidate dice split into Theirs/Yours, min/max-aware, and
  no cancel (the ability has already triggered). Checked by fielding a
  Honey Badger through the UI: the sheet appeared, confirming dealt
  the damage, and play continued.
- **Targets are picked on the board, not in a sheet** (same day, direct
  feedback: "There will be times when placement is important, such as
  when dice are attacking or blocking, so we'll want to be consistent").
  While a pending choice is yours and every candidate is a Field or
  Attack Zone die, the page goes into targeting mode (`.dkm-targeting`).
  Legal targets pulse where they sit, in either field or in the lanes.
  Everything else, including the Buy strip, dims and ignores taps, and
  the bottom bar becomes "Confirm target" with the card's prompt. The
  engine prompt now names its source ("Honey Badger: choose 1
  target."). `ChoiceSheet` is kept only as the fallback for candidates
  that aren't dice on the board (e.g. a player). Desktop still uses its
  own `PendingChoiceChips` panel.

## Basic Actions + Globals: one shared action per Champion (2026-09-26)

User call: finish the prototype's base phase by exercising Globals and
Basic Actions. Instead of each team drafting two Basic Actions, each
**Champion brings one**. Both are community dice (either player can buy
either set), and each doubles as that game's Global, usable by either
player for **1 energy of its Champion's type**. Texts are the real Dice
Masters cards the user named, trimmed to the closed vocabulary:

| Champion | Action | Action die use | Global (1 energy) |
|---|---|---|---|
| Wolf (Claw) | Anger Issues | target creature +3A and Overcrush this turn | target creature +1A this turn |
| Armadillo (Shell) | Distraction | opponent picks 2 of their creatures; they can't block this turn | move one attacker from the Attack Zone back to its field |
| Golden Eagle (Wing) | Resurrection | choose a die in your Used Pile, roll it into Reserve | once per turn: draw a die from your bag into Prep |
| Great Horned Owl (Eye) | Mutation | swap one of your fielded creatures with a non-Tardigrade creature from your Used Pile, at level 1 (no On Field) | spin one of your creatures down a level to spin another up one |

Decisions made along the way (placeholders, easy to change):
- **Die:** same layout as a Character die: 3 action faces plus energy faces
  of the Champion's type (2, 2, 1). So buying the opponent's action die is
  also a way to get their energy, which is what their Global costs.
- **Purchase:** 3 energy of any type, 3 dice per card. (Changed
  2026-09-27 to the real Dice Masters costs, 4/4/4/3; see below.)
- **Timing:** the active player can use action dice and Globals in Main or
  the Attack Step's action window. The other player can use Globals only
  in that window, paid from Reserve energy left over from their own
  turn. Enforced in `V2GamesController`; the engine alone allowed any
  Attack sub-step.
- **Resurrection's Global** is once per turn per player. The real card's
  "on your turn" part isn't modelled.
- **No burst faces.**

Engine/API changes:
- `DiceKingdomConfig.ActionByChampion` adds each Champion's card to its
  team.
- `TurnEngine.UseAction` now requires an action face. It never checked
  before, so a die that rolled energy could be "used".
- Both `UseAction` and `UseGlobal` now log.
- A Global's effects name their card in prompts ("Anger Issues: choose 1
  target.") via `QueuedAbility.SourceName`, since a Global has no source
  die.
- New endpoints `use-action` and `use-global`. `use-global` rejects cards
  not in this game, because `UseGlobal` accepts anything in the catalog.
- The card DTO has `isAction`/`actionText`/`global`/`dieEnergyType`; the
  die DTO has `isActionFace`.

Mobile UI:
- **Plant art:** thistle (Anger Issues), flower (Distraction), seedling
  (Resurrection), mushroom (Mutation). On a die it's a larger, leaf-green
  emblem with no stats.
- **Global rail:** the old empty "Global" rail now lists this game's
  Globals (name, cost badge, Use button with a reason when disabled; tap
  the name for the text), plus "Your actions": your action dice showing an
  action face, each with Use. It's always on screen, so it works in the
  attack window too. Tapping an action die in Reserve also offers "Use".
- **Buy:** the Buy strip and roster include the opponent's action dice.
- **Attack window:** it no longer auto-resolves when nothing was blocked
  if anyone could still act (an action die on the active side, or a
  payable Global for either player).
- **Targets:** they're picked on the board as before. Used Pile targets
  (Resurrection, Mutation) use the fallback sheet.

Checked in a headless browser (Wolf vs Owl):
- The Anger Issues Global, paid with Claw, gave +1A to a creature picked
  on the board.
- A rolled Anger Issues action face appeared under "Your actions" and
  gave +3A.
- On two devices, the attack window waited for Resolve Damage, and the
  defender's rail allowed Globals there.
- API tests cover seeding, buying the opponent's action, action-face-only
  use, Global cost/timing/this-game-only, and the defender's
  window Global.

Not done:
- The computer opponent never uses actions or Globals. It can buy its own
  action dice as a purchase, but it just spends their energy.
- When the computer attacks, it resolves damage on its normal delay, so
  the human defender's window is short.
- Desktop has no Actions/Globals UI.
- No "pass" button for the defender: the attacker ends the window with
  Resolve Damage whenever they choose.

## Priority, as in Dice Masters (2026-09-26)

User call: use the real Dice Masters priority rules in Main and the Attack
Step's Action/Global window. This replaces yesterday's looser rule ("the
opponent may use Globals only in the attack window"). Rules 2.6.5.7, 2.6.6
and 2.7.3.4 of the comprehensive rules; new `src/DiceFight.V2/Priority.cs`:

- The **active player** holds priority first and may do as many things as
  they like: buy, field, use action dice, use Globals. Then they pass.
- The **inactive player** may then do ONE thing (use a Global), which
  hands priority straight back to the active player. Or they pass.
- The **inactive player passing right after the active player** ends the
  window. Rule 2.6.6.6 gives the active player one more chance first, but
  nothing has changed since they passed, so it's the same thing.
  Ending Main goes to the attack step, or skips it if that's what the
  active player chose when they passed. Ending the attack window resolves
  damage from the declared blocks.
- **Auto-pass:** an inactive player who can't pay for any Global passes
  automatically, so nobody waits on a choice that doesn't exist.

Implementation notes:
- `GameState.PriorityPlayerId` is exposed as `priorityPlayerId`.
- `Priority.Sync` opens a window with the active player holding priority,
  and runs after every API action.
- `enter-attack-step`, `skip-attack-step` and `assign-combat-damage` are
  now the active player's pass, carrying what should happen when the
  window ends. So the desktop page and the computer opponent needed no
  flow changes. New `pass` endpoint.
- Purchase, field, use-action and use-global all require holding
  priority.

Checked the rules while doing this: leftover energy DOES stay in your
Reserve through the opponent's turn (rule 2.8.4, cleared at your own
Clear and Draw, 2.3.1). That's what pays for the inactive player's
Globals, and the engine already did it. A stale code comment said
otherwise. One real gap fixed: Clean Up swept every action die out of the
Reserve, but rule 2.8.3 only sweeps those on an action face. One that
rolled energy is energy, and stays.

UI:
- **Mobile:** the player handed priority gets a "Pass" button ("Wolf
  passed - use one Global, or pass") and a live Globals rail. The other
  player sees "Waiting… Owl may use a Global".
- **Desktop:** gets the Pass button and waiting note (no Globals UI
  there).
- **Computer opponent:** passes whenever it's handed priority, since it
  never uses Globals.

Checked on two browser devices, Wolf vs Owl with Owl holding Wild energy:
1. Wolf pressed "Done buying" and Owl got priority.
2. Owl used Mutation's Global, and priority returned to Wolf.
3. Wolf passed again, Owl (out of energy) auto-passed, and the attack step
   began.

An API test walks the full sequence in Main and the attack window,
including the one-thing limit and the auto-pass.

(The Dice Masters comprehensive rules, as text, now live at
`~/.devtools/poppler/dm-comprehensive-rules.txt`.)

- **Follow-up (same day):** the user read the two-device run as "Owl's
  Global counted as its pass". It didn't. Owl's second turn was an
  automatic pass (its only energy went on Mutation), and automatic passes
  weren't logged. Now logged ("Owl passes (no energy left for a
  Global).") whenever the inactive player already acted in that window.
  Not logged every turn, to keep the log readable. The rule itself
  stands: the window ends only on two passes in a row with no action
  between them. An API test replays the exact scenario.

## Auto-pay keeps Wilds for last (2026-09-26)

Direct feedback: with 3 Claw and 2 Wild in Reserve, auto-buying a 4-cost
Wolverine spent BOTH Wilds, leaving nothing to pay for the opponent's
Global. `pickEnergy` (bot.ts) scored options only on leftover pips and dice
count, so "Claw 2 + Claw 1 + Wild" and "Claw 2 + Wild + Wild" tied and it
took the first found. Now it spends the fewest Wild pips first, then goes
by leftover and dice count. A Wild can pay for anything, so it's the
last to go. The greedy fallback (15+ dice) does the same. This applies
everywhere auto-pay is used: purchases, fielding, Globals, and the
computer opponent. The manual payment sheet is unchanged. Checked the
reported case plus three others against the real function.

## Playtest fixes: Resurrection, discounted costs, copy link (2026-09-27)

- **Resurrection's Global "did not work".** It draws from your bag, and
  with an empty bag it drew nothing. Rule 2.3.2 refills the bag from the
  Used Pile whenever you need to draw and it's empty; the turn's own draw
  did that, ability draws didn't. `DrawToZone` from the Bag now uses the
  same refilling `TurnEngine.DrawFromBag`, and logs "has no dice left to
  draw" if both are empty. (It did work with dice in the bag, checked
  against the live API.)
- **"Paid 1 to field, the double-energy Tardigrade didn't spin down."**
  The engine charges Owl correctly (new test). The likely cause is Golden
  Eagle's -1 fielding discount: the client showed and asked for the
  PRINTED cost, while the server charged the discounted one, 0, so
  nothing was spent. Owl's -1 purchase discount was invisible the same
  way.
  - The server now sends real costs: `V2DieDto.FieldingCost` and
    `V2GameStateDto.PurchaseCosts` (per card, for the viewing player).
  - Both pages and the computer opponent use them.
  - A discounted fielding cost shows in green on the die. A discounted
    price shows the printed one struck through (Buy strip, roster).
  - Checked: an Eagle creature printed at 1 shows a green 0 and fields
    without touching energy; Owl's roster shows 2→1, 3→2...
- **Copy link** now reads "Copied ✓" for two seconds, or "Couldn't copy".
- **KO'd die "did not go to Prep":** not reproduced. Every KO in a probe
  game went to its owner's Prep (Out of Play only for unblocked
  attackers, which is correct). Asked the user for specifics.
- **KO'd blocker "went back to his field" (follow-up with details):** 2A +
  1A in one lane vs a 3D Tardigrade, and the preview said KO. The engine
  resolves that exact case correctly (new API test, through the new
  priority flow). The likely cause was **Distraction's Global**. Its
  target was "any creature in the Attack Zone", and blockers stand there
  too, so an Armadillo player could pull their own doomed blocker back to
  the field. New `TargetFilter.AttackersOnly` (the active player's Attack
  Zone dice; documented in V2_VOCABULARY.md) restricts it to attackers,
  as the card says. Test: its choice now offers only the attackers.

## Action costs and clearer picks (2026-09-27)

- **Costs:** Basic Actions now cost what the real cards do: Anger Issues 4,
  Distraction 4, Resurrection 4, Mutation 3. Any energy; Owl's discount
  still applies. They were a flat placeholder 3.
- **Prompts:** every pick an action makes now says what it's for, via the
  new `TargetFilter.Prompt` (V2_VOCABULARY.md). The trigger was Mutation's
  Global: "it wasn't clear which die I was supposed to be selecting
  when".
  - Mutation's Global now asks "first, choose one of YOUR creatures to spin
    DOWN a level" (level 2+ only), then "now choose a creature to spin UP a
    level" (level 1-2 only).
  - The other actions and Globals got prompts too ("choose a creature to
    get +3A and Overcrush this turn", "choose an attacker to send back to
    its Field Zone", ...).

## Great Horned Owl: Foresight replaces the purchase discount (2026-09-27)

Playtest: "characters cost 1 less" was "probably too much". User picked
**Foresight**: once per turn, in your Main Step (with priority), reroll one
die in your Reserve Pool. Fits Eye (control/insight).

- New `ChampionPassiveKind.Foresight`. It's an action, not a modifier, so
  ChampionRegistry registers nothing.
- `TurnEngine.UseForesight` handles it, tracked in
  `GameState.ForesightUsedThisTurn` (cleared at Clear and Draw).
- New `foresight` endpoint; `V2PlayerDto.ForesightAvailable`.
- Mobile: while it's available, every Reserve die is tappable and offers
  "Foresight: reroll this die". Desktop has no UI for it yet; the
  computer opponent doesn't use it.
- `PurchaseCostDiscount` stays in the engine, just unused by any Champion.

## Roster ATK/DEF rebalanced - the split, not the Homash formula (2026-09-27)

Playtest feedback: "the vast majority of the characters seem to have only
1 or 2 attack, while it seems most of them have 4D or higher... the
elephant has a 12D, which doesn't exist in Dice Masters."

Checked against the ~3,200 three-level Characters in the bulk card
catalog: real Dice Masters averages 3.7 ATK / 4.0 DEF per level (ratio
1.07, max DEF 10 anywhere in the catalog). The 2026-09-21 Homash
recalibration (115b2dd) had pushed Dice Kingdom to 1.8 ATK / 5.8 DEF
(ratio 3.3) - half the roster at 1 ATK or less, Elephant's L3 at 12 DEF.
**The formula was fine; the ATK/DEF split inside each level's fixed total
was the bug** - Homash only ever reads `sum(ATK + DEF)` per level, never
how it's divided, so nothing about the totals, the purchase costs, the
fielding costs, or the bands in COST_MODEL.md needed to change.

Fix, applied to all 35 Characters in `DiceKingdomConfig.cs`: for each
level, keep the exact same ATK+DEF total and re-split it roughly evenly,
then nudge 1 point toward the Champion pairing's own lean (the
"symbiotic pairing" from the roster-mixing note: Claw+Wing lean 1 point
toward ATK, Shell+Eye lean 1 point toward DEF), stopping short of ATK
going negative or DEF hitting 0. Elephant's L3 is now 7A/10D (was
5A/12D); Honey Badger's L1 is now 1A/1D (was 0A/2D).

Because only the split changed: `DiceKingdomCostModelTests` (Homash
bands) passed unchanged, no new test needed there. `COST_MODEL.md`'s
roster table regenerated from the new data (same Homash column, new
field/ATK/DEF column) with a note on the fix. One existing test broke
for a real reason - `CapeBuffalo_Aura_Boosts_Its_Teams_Attack_While_Active`
hardcoded Honey Badger's base ATK (was 0, now 1) - updated its expected
total accordingly. Checked live: `/api/v2/games/cards` and the mobile
roster sheet both show the new numbers (confirmed Elephant, Honey Badger,
Hippopotamus, and the whole Owl roster against the regenerated table).
336 V2 + 29 Api tests pass; `tsc -b`/`vite build` clean (no frontend
change needed - stats are never hardcoded client-side, always read live
from the card DTO).

## Champion round-robin simulator, powers off (2026-09-28)

The headless simulator (previously only in a session scratchpad, never
on disk in the repo) now lives at `tools/Simulator` - a console app
project-referencing DiceFight.V2, like `tools/CardCatalogDocs`. It plays
every Champion pairing (all six), 200 games each, seats alternated, same
bot policy on both sides. Env switches are documented in its header
(`SIM_POWERS`, `SIM_BUY`, `SIM_ORDER`). Seeding now uses a stable string
hash - it used `string.GetHashCode()`, which .NET randomizes per process,
so two runs of identical code gave different numbers.

**Caveat: teams got Characters only - no Basic Actions, no Globals, no
rerolls, random answers to pending choices.**

Powers-off win rates (1,200 games per policy) flip with the bot's
buy policy alone:

| Bot policy | Wolf | Armadillo | Owl | Eagle |
|---|---|---|---|---|
| Field everything, then buy cheapest (original) | 38.5 | 42.5 | 46.3 | 62.7 |
| Field everything, then buy most expensive | 44.8 | 44.0 | 46.8 | 56.5 |
| Buy most expensive first, then field | 62.8 | 39.2 | 64.7 | 31.5 |

So balance conclusions are currently dominated by the bot. Root cause:
Tardigrade faces carry energy AND free stats, and a field-first bot
fields ~55 Tardigrades/game, burning the energy it'd need to buy - under
the original policy Silverback/Rhinoceros/Phoenix/Basilisk were fielded
in 0% of games. Buy-first overcorrects (buys all 4 copies of every cheap
card, diluting the bag).

Findings that held across all three policies (worth revisiting once the
bot is better):
- Off-type splash cards (Hippopotamus, Cape Buffalo, Stoat, Cowbird, Box
  Turtle, Barn Owl, Mountain Goat, Peregrine Falcon) are fielded in
  0-6% of games. User's own play didn't have much trouble buying off-type,
  so likely a bot problem (no reroll toward Wild faces, never buys the
  opponent's Basic Action for its energy) rather than a design one.
- Games run 35-48 turns for 20 life (~0.5 damage/turn); 1-5% hit the
  50-turn cap.
- Finishers win big when they land (win% in games where fielded:
  Basilisk 84-85, Rhinoceros 66-84, Silverback 68-81, Phoenix 53-81) -
  partly selection bias (they only land in long games). Basilisk is the
  one to watch: ~2.2 unblockable end-of-turn damage/game.
- Armadillo's cards never cleared 45% without its passive.
- First seat wins ~53-54% under every policy.
- The old powers-ON pass (original bot) had Wolf at 99.5% vs Owl and
  Eagle - its +1 ATK turns every 0-ATK Tardigrade into an attacker.

Next (user direction): one shared bot policy for the web opponent and
the simulator (they had drifted into two different policies), with
rerolls (prefer stat faces for non-Tardigrade Characters, some
preference for Wild), and buying the opponent's Basic Action for
off-type energy. Per-Champion "personas" (e.g. aggressive Wolf) later -
not urgent while testing with powers off.

## One shared bot: web opponent = simulator (2026-09-28)

User call: the web "vs computer" opponent and the simulator must be the
same bot (per-Champion "personas" - e.g. an aggressive Wolf - wanted
later, not urgent while testing powers-off). Done by moving the policy
server-side:

- `src/DiceFight.V2/Bot/` - `DiceKingdomBot.Decide(state, playerId)`
  returns the single next move (one engine call's worth), `BotDriver`
  applies it locally exactly as the matching controller endpoint does
  (priority, draining, the pending-choice queue), `BotEnergy` is the
  payment picker (bot.ts's pickEnergy port: Wilds last, and prefers
  spending bare energy faces over Tardigrades it could still field).
  `BotPersona` holds the taste knobs (only `Default` exists).
- `GET /api/v2/games/{id}/bot-decision[?skip=...]` (204 when it isn't
  that seat's decision). `bot.ts` lost its own TypeScript policy; both
  pages' `performBotAction` now fetch the decision and carry it out via
  `botDecisionCall`. The auto-skip effect no longer answers for the
  computer's seat - auto-passing its Attack window took away its best
  play (pumping an unblocked attacker).
- `tools/Simulator` now drives both seats through BotDriver, teams include
  the Champion's Basic Action (as the API builds them), and the
  SIM_BUY/SIM_ORDER switches are gone (that policy lives in the bot).
  New switch: `SIM_NO_GLOBALS=cardId,...` strips a card's Globals.
- `PendingChoice.Intent` (Harmful/Beneficial/Unknown), set per effect in
  EffectInterpreter, so the bot aims damage/KO/can't-block at the
  opponent and pumps at itself - the old simulator answered with random
  candidates.

Bot behavior (details in DiceKingdomBot's header): rerolls Characters
that rolled energy; fishes for Wild with 1-pip Tardigrades when an
off-type card is wanted; fields real Characters, then buys the best-value
plan (up to 3 buys; repeat copies worth less; an opponent's Basic Action
worth more when its energy pays for an off-type card), then fields
leftover Tardigrades; uses Basic Actions/Globals; attacks only where no
blocker kills it for free, keeps enough home to survive the crack-back,
all-in on lethal (an unblocked attacker leaves play, rule 2.7.4.3.1 -
bot.ts's old "no defensive cost to attacking" comment was wrong); blocks
by trade value, chumps only to survive or at low life.

Powers-off round-robin with the shared bot (1,200 games):

| | Wolf | Armadillo | Owl | Eagle |
|---|---|---|---|---|
| Win rate | 52.7 | 25.3 | 49.0 | 72.2 |

Worst pairing: Armadillo vs Eagle 10/90. Games are 15-30 turns (was
35-48), first seat wins 56%, ~4% hit the 50-turn cap. Off-type splash
cards are now bought (Cowbird 41%, Box Turtle 41%, Opossum 55%, Queen
Termite 51% of games fielded - were 0-15%), matching the user's own
experience; Hippopotamus, Elephant, Cape Buffalo, Peregrine Falcon still
rare. Finishers still land in only 4-23% of games (Silverback 4%) -
7-cost is hard to reach with 4 dice in a 15-25-turn race.

Eagle's edge is NOT mainly Resurrection's Global (1 Wing: draw a die,
used ~2x/game): stripping it (SIM_NO_GLOBALS=DK-ACT-03) only moved Eagle
72.2 -> 69.8. It's the cheap draw engines (Swift / Barn Swallow) in what
is now a racing game. Armadillo's walls (Hermit Crab 1 ATK) are weak in a
race.

Found along the way:
- Honey Badger's mandatory "deal 1 damage to a target creature" hits
  itself (or another own creature) when the opponent's board is empty -
  it's the only legal target. Card-design question for the user.
- Real stalls happen: a player with every die on the Field draws 0 each
  turn (no deck-out rule), and at low life neither side attacks. The bot
  test caps turns rather than requiring a winner.
- Both pages auto-pass the Active player's Attack window when nothing was
  blocked (mobile only if they can't pay any Global), which also means a
  human can't use Anger Issues on an unblocked attacker on desktop. Left
  as-is for humans; flagged.

## Deck-out, generic Virtual energy, no auto-pass while a Global is usable (2026-09-28)

User answers to the previous entry's open items:

1. Honey Badger hitting itself on an empty board is intended - the
   tradeoff for a cheap Character with that ability. No change.
2. **Deck-out rule** (was missing): in Clear and Draw, for each die a
   player can't draw, they take 1 damage and gain 1 generic "Virtual"
   energy - not a die, can't spin, just a count, gone after that Main
   Step. So fielding everything eventually kills you, which gives a
   reason to keep dice in the bag. Implemented as
   `GameState.VirtualEnergy` (granted in `TurnEngine.ClearAndDraw`,
   expired in `EnterAttackStep`), spent automatically and first by
   `SpendEnergy` (it can't be saved past Main, so there's no reason to
   hold it). Being generic, it counts toward an amount but never toward a
   type, so a typed purchase still needs one matching pip from a die;
   `SpendEnergy` picks the amount of Virtual that keeps the payment legal
   with the least overspend, so a client offering dice for the full cost
   still works (surplus dice are left untouched).
   `Priority.CanUseAnyGlobal` counts it too. DTO: `PlayerDto.virtualEnergy`.
   UI (mobile): shown as a plain "N generic" chip in the reserve summary -
   user call: no separate Virtual styling, it's spent first and can't
   spin anyway; affordability checks and the field payment sheet account
   for it. Bot: plans purchases/fielding/Globals with it, and won't field
   a die that would leave fewer than a full draw circulating (leftover
   Tardigrades need a 2-die margin). Tests: `DeckOutTests`.
3. **No auto-pass while the Active player can act**: both pages' auto-
   skip of an unblocked Attack window now uses the shared
   `activeCouldAct` (moved to bot.ts) - desktop used to pass regardless,
   so a human could never Anger Issues an unblocked attacker there.

Simulator after the deck-out rule: win rates essentially unchanged (Wolf
51 / Armadillo 24 / Owl 52 / Eagle 72); turn-cap games 44 -> 25 per
1,200; deck-out damage ~0.05 life/game - the bot's circulation guard
means it almost never decks itself (user: "a real player would avoid
that situation").

### Bot: deck-out burn as a budget, not a wall (2026-09-28)

User: "a real player would strategically take burn damage from not having
enough dice to draw, especially in the early game. But they would almost
never allow themselves to actually die from it." The bot's first version
refused any burn; now `BurnBudget` allows being up to 2 dice short (life
after the opponent's whole board swings >= 14), 1 (>= 8), 0 below that,
and at 3 life or less keeps a spare die (-1). Leftover Tardigrades get
one point less budget than real Characters.

The simulator's new "lost to deck-out burn" counter found 12/1,200
games lost that way at first. Two real bot bugs, not the budget:
- `Circulating` counted Prep Area dice, but Prep dice come back ON TOP
  of the 4-die Bag draw and never cover a shortfall.
- On Attack draws (Mountain Goat/Swift) and Resurrection's draw Global
  move a die Bag -> Prep AFTER the fielding check. Both are now
  counted: pending on-attack draws come off circulation before fielding,
  a drawing attacker is held back if its draw would exceed the budget,
  and draw Globals pass the same check.
Result: 0/1,200 games lost to deck-out, win rates unchanged. Burn itself
stays rare (~0.01/game) - purchases keep the bag well above a full draw,
so the situation seldom comes up at all.

### Rule 3.1.10: no initiating a Global/Action for no result (2026-09-28)

User correction: only the Clear and Draw step's draw burns / grants
Virtual energy (already the case - `TurnEngine.ClearAndDraw` only); an
ability's draw does as much as it can and stops. And per rule 3.1.10
("Energy cannot be spent, or an ability initiated, ... [if] there would be
no result or potential result that changes the game state; or there are
no legal targets") and 2.6.4.6 (same for Action dice), a Global or Action
die with nothing to act on can't be used at all - e.g. Resurrection's
draw Global with an empty Bag and Used Pile. A TRIGGERED ability
(Mountain Goat's On Attack draw) isn't gated: the die attacks normally and
the draw fizzles, which the interpreter already did.

New `AbilityPreview.CouldHaveResult` (deliberately permissive - only
rules out an empty draw or a target filter that matches nothing; a card
with no modelled use ability isn't judged), checked by `UseGlobal`,
`UseAction`, `Priority.CanUseAnyGlobal` (so no priority stop is offered
for a Global that can't do anything - e.g. Distraction's Global in Main,
with no attackers yet), and the bot. Tests: `NoResultAbilityTests`; one
API test updated for the dropped priority stop.
Known gap: the mobile Global rail can still show "Use" enabled for such a
Global - the server rejects it with a rule-3.1.10 message.

### Why Armadillo loses (powers off) - roster swap experiments (2026-09-28)

New simulator switch `SIM_SWAP=Champ:oldId=newId;...`. Armadillo's
average ATK (2.50) is no lower than Owl's (2.46), and Owl wins ~50%, so
"low ATK" alone isn't it. One-card swaps, 1,200 games each:

| Armadillo swap | Armadillo win % |
|---|---|
| baseline | 24.3 |
| Rhinoceros -> Basilisk (stronger finisher) | 28.3 |
| Musk Ox (+1 DEF aura) -> Queen Termite (+1 ATK aura, identical cost/stats) | 36.3 |
| Hermit Crab (1/3 wall) -> Opossum (Deadly) | 48.5 |

The finisher barely matters (finishers land in only ~15% of games). What
matters is the cheap end: Hermit Crab is Armadillo's most-bought card
(2.8/game, fielded in ~97% of games) and its 1 ATK means it never KOs
anything - blocks prevent damage but never punish, so opponents attack
into it for free and the board never tips Armadillo's way. Its only
removal is Hummingbird (off-type Wing), and two of its eight slots are
+DEF auras, which only buy survival in a game where blocked damage
clears every turn anyway. (Opossum is 3-cost vs Crab's 2, so part of
that jump is cost.)

### Lockout Pangolin prototype, and the real Armadillo problem (2026-09-29)

User direction: Deadly's big swing is probably partly the bot (a real
player lets a weak Deadly die through or chump-blocks with a doomed
Tardigrade); Hummingbird stays off-type (strong for a 4-drop); try a
same-type Blob/Drax-style lockout for a defense-oriented team.

Prototyped simulator-only (`Prototypes` in tools/Simulator, reached via
SIM_SWAP - NOT in the live catalog): Pangolin's slot/die/stats with "On
Field: name an opposing character; while Pangolin is active your
opponent can't field [or purchase] it" (existing `RememberCard` +
`Lockout` vocabulary). Engine/bot support added: `ChoiceIntent.NameCard`
(RememberCard's choice names a card, not a die), and the bot scores it
by the copies the opponent already owns and has circulating - weighting
by cost alone named unbought finishers (Basilisk/Silverback/Phoenix)
almost every time, which dropped Armadillo to 19.8%.

Armadillo win %, 1,200 games each, powers off:

| Change | Armadillo |
|---|---|
| baseline | 24.3 |
| Pangolin -> lockout (can't field), naming workhorses | 23.0 |
| Pangolin -> lockout (can't field or buy) | 22.2 |
| Pangolin -> Box Turtle (On Block: 1 dmg) | 24.2 |
| Hermit Crab -> Box Turtle | 41.7 |
| Hermit Crab -> Opossum (Deadly) | 48.5 |
| Hermit Crab -> Hippopotamus (vanilla 4-cost) | 55.0 |

The lockout is roughly neutral: with 8 Characters plus Tardigrades per
team, shutting off one card leaves plenty to field (and a locked die
still pays as energy). The ability swaps in Pangolin's slot do nothing;
every Hermit Crab replacement - even a vanilla one - is a big gain. The
problem is Hermit Crab itself: the only vanilla 2-drop, never above 1
ATK, and the most-bought, most-fielded card on the team. Other teams'
2-drops (Honey Badger, Swift, Cuttlefish) all do something. (Caveat:
the bot buys 2-drops heavily, which amplifies whatever the 2-drop is.)

### Armadillo: roster changes, a Rhino-racing persona, and the Rhino stalemate (2026-09-29)

User calls: keep the lockout on Pangolin (now live - "can't purchase or
field", Blob/Drax-style); give Hermit Crab Pangolin's old "On Field: gain
1 life" and lower its DEF (now 1/2 · 1/3 · 1/3, Homash 2.00 -> 1.57);
tune an Armadillo persona to race to Rhinoceros; and - question - does the
bot ever save Shell for Distraction against a big attacker? (No: it only
ever used Distraction's Global with incidental leftovers, ~0.2/game.)

- `BotPersona` is now per Champion (`BotPersona.ForChampion`, used by both
  the web opponent and the simulator; `SIM_PERSONAS=off` to compare).
  Armadillo: RushCardId = Rhinoceros (+5 value on its first copy, bought
  before fielding when affordable, rerolls favor energy until owned) and
  HoldForGlobalCardId = Distraction (keeps one Shell energy-face die or
  Wild back through the opponent's turn when they have a 4+ ATK
  attacker - only energy faces can be held; any creature-faced die, which
  is every Tardigrade Shell pip, is swept to the Used Pile when Main ends).
- The pick for the lockout is card-scoped: `V2PendingChoiceDto.Intent`
  now reaches the client, and both pages show one labeled option per card
  (name, cost, owned/unbought) instead of every die of it (mobile showed
  32 unlabeled stat tiles; checked in headless Chromium).
- The bot never actually played Rhinoceros: it swung it in, the opponent
  let a 1-3 ATK attacker through, and it left play. Now (generic, read off
  "DieDamaged -> DealDamage to the opposing player", not the name) a
  retaliator stays home to block, blocks score the reflected damage, the
  opponent won't block it with big hitters, and only swings wide into it
  when more gets through than comes back.

Armadillo win %, 1,200 games, powers off (Champion win% also includes
games decided by the 50-turn-cap life tiebreak):

| | Armadillo total | ...by turn-cap tiebreak | outright |
|---|---|---|---|
| old roster | 24.3 | - | - |
| new roster, no persona | 36.5 | 7.0 | 29.5 |
| new roster, Rhino-racing persona | 54.8 | 27.7 | 27.1 |

With the persona Rhinoceros lands in ~80% of Armadillo games (was ~19%)
and turn-cap games jump to ~270/1,200: nobody can attack profitably into
a Rhino plus high-DEF walls, Armadillo won't swing its low-ATK board, and
the game stalls with Armadillo usually ahead on life. The roster change
is a real improvement; the persona mostly converts games into stalemates
rather than wins. Open design question for the user: Rhinoceros as a
near-unkillable (up to 3/9) blocker that punishes every attack may make
stalemates structural - e.g. reflect only when blocking, a cap on
reflected damage, or lower DEF. `DiceKingdomBotTests`' pairing test now
only requires 1 of 5 seeds to finish (Armadillo vs Owl walls up in some).

### Energy faces survive Main; Hermit Crab forces a block; Archnemesis replaces Distraction (2026-09-29)

User calls, all engine-level:
- **End-of-Main sweep keeps any face with energy.** Sweeping every
  creature-faced die was a side effect of Dice Kingdom's hybrid
  stat+energy Tardigrade faces: such a die is still energy (spendable on a
  Global during the opponent's turn). Only a stats-only face is swept now
  (`TurnEngine.EnterAttackStep`).
- **Hermit Crab:** "On Field: target character die must block this turn"
  (replacing the same-day "gain 1 life"; stats unchanged, Homash 1.57).
  The engine's MustBlock check is now "if able" - it no longer rejects an
  empty block declaration when nothing is attacking. Bot: forced blockers
  are placed in the least-bad lane; with a forced blocker on their side
  and a retaliator on ours, Rhinoceros swings alone, so the forced block
  has to land on it.
- **Archnemesis replaces Distraction** as Armadillo's Basic Action (user:
  Distraction's Global - send an attacker back - worked against the
  Rhinoceros plan). Distraction stays in the catalog, on no team. The real
  card, finally built in full (DPS001 only ever modelled its Global): the
  action binds both fighters first, then deals each one's bind-time ATK to
  the other (simultaneous - a die KO'd by the first hit still hits back);
  Global: 1 Shell, a creature's D becomes its A this turn. Web icon: a
  Venus flytrap (DK-ACT-05). `PendingChoice.Effect` lets the bot judge
  picks the intent can't (a "set D to A" helps or hurts depending on the
  die); it uses the fight only when a pairing comes out ahead and the
  Global when it moves a combatant's D 2+ the right way. The Armadillo
  persona no longer holds Shell (nothing to hold it for).

Armadillo, 1,200 games, powers off:

| | total win % | by turn-cap tiebreak | outright | turn-cap games |
|---|---|---|---|---|
| lifegain Crab + Distraction, persona (previous entry) | 54.8 | 27.7 | 27.1 | 272 |
| must-block Crab + Archnemesis, no persona | 25.7 | 3.0 | 22.7 | 62 |
| must-block Crab + Archnemesis, persona | 58.3 | 7.7 | **50.6** | 91 |

With the persona Rhinoceros lands in ~76% of Armadillo's games and wins
~75% of them - and this time mostly outright: the forced block turns the
stalemate into a way to hit the opponent. Other Champions: Wolf 38.8,
Owl 43.3, Eagle 58.2. Without the persona, Armadillo is back at ~26% -
the roster now depends on playing toward Rhinoceros.
Tests: `ArmadilloRosterTests` (sweep, forced block if able, simultaneous fight).

## Open online games: pick only your own Champion (2026-09-30)

User request: starting an online game took picking BOTH Champions, Start
Match, then copying the invite link from inside the match. Now Player 2's
column has an "Opponent picks" option (not shown for vs Computer):
- Server: `POST /api/v2/games/open {championId}` makes a pending game (a
  `V2Lobby` in `V2GameStore`) holding the host's Champion and both seat
  tokens; `GET .../{id}/lobby` says waiting/started (either seat);
  `POST .../{id}/join {championId}` (invited seat only, once) builds the
  real game under the SAME id and tokens, so the link stays valid.
- Web (`lobby.tsx`, shared by both pages): the host gets a waiting screen
  with the link + Copy button (mobile also copies it on Start), polling
  until the guest joins; opening an invite to a pending game shows the
  host's pick and a Champion grid (`resolveInvite` replaces the old
  claim-then-GET join). Pass-and-play and vs Computer are unchanged.
Checked with two real browser contexts on both pages: both land in the
same match. Tests: `V2OpenGameTests`.

## Watching the opponent roll (2026-09-30)

User request: "when watching your opponent roll and re-roll, it'd be nice
to see the animations instead of the dice just changing." A polled update
(the other player's move) used to be adopted with no animation at all,
and the computer's moves only got the quick face spin. Both pages now
compute `remoteRolledIds` - dice newly rolled into the active player's
Reserve Pool, or a face change there during Roll & Reroll - and give those
the full tumble. Mobile's `adoptRemote` also holds the Roll & Reroll step
on screen through a reroll's tumble (the reroll ends the step, which would
otherwise unmount the tray mid-tumble) - the same trick `runWithReveal`
already used for your own reroll; the computer's moves go through it too.
Checked with two browsers: the watcher's tray tumbles 3 dice on the roll
and the rerolled die on the reroll, then moves on to Buy & field.

## Playtest UI fixes: forced blocks, panel buttons, reflect, priority, damage (2026-09-30)

All from direct feedback, each checked in headless Chromium against real
game states (driven through the API by the shared bot until the situation
came up - `~/.devtools/playwright/block-panel-check.js` and friends):
- **Must block:** the engine's rejection named an internal die id
  ("teamA-TardigradeClaw-1 must block this turn"). Now it names the card,
  dice carry a `mustBlock` flag, both pages badge the die, and mobile's
  "Blockers set" is disabled with the reason until it's assigned.
- **Bottom-panel buttons (mobile):** a blocker's panel action was a
  do-nothing "tap an attacker" label - now "Block lane N" per attacked
  lane, or "Pull back" once assigned. "Declare into lane" now deselects
  after declaring (it used to flip into "Pull back" under your finger, so
  it read as not working), same as tapping the lane.
- **Rhinoceros's reflect** gets its own "↩ N reflect" lane chip and a
  breakdown line naming who takes it, apart from "N to face" (card DTO:
  `reflectsDamage`, read off the ability).
- **"Pass Priority" vs "Resolve Damage":** the state DTO's
  `passGivesPriority` (Priority.CanUseAnyGlobal for the other player) picks
  the Active player's label in the attack window, on both pages.
- **Damage marked on a die** (Honey Badger's ping, a survived block) had no
  visual; both pages now show a red "−N" badge that pops when it lands and
  clears at Clean Up. (The cube's own damage slot shares the lower-left
  corner with the energy marker, so it's a badge outside the face.)
Noted, not changed: the desktop page's side panels still say "no Basic
Actions / no Globals yet" - desktop never got the Globals UI mobile has.

## The game ends: rule 2.9 win condition (2026-09-30)

A playtest screenshot showed Wolf at -5 life with the game still going -
there was no win condition at all (deliberately deferred back in early
September as not mattering for short casual games; now games run to the
end). Rule 2.9.1: "As soon as a player's Life total reaches 0 or below the
game ends immediately and the player with Life remaining wins. Even when
an ability causing one player to reach 0 Life trigger other abilities...
those other abilities would not occur"; 2.9.3: both at once is a tie.
- `GameState.IsGameOver`/`WinnerId`, set by `CheckGameOver()`, called
  after every life change: unblocked combat hits (once, after all lanes -
  they're simultaneous), Overcrush, ability damage to a player, Reroll's
  damage-per-moved, deck-out burn. Logs "<name> wins!" (or the tie).
- Once over, `EffectInterpreter.DrainQueue` resolves nothing more (so a
  Rhinoceros reflect queued by the same combat never happens), the API
  refuses every POST ("The game is over."), the bot decides nothing, and
  BotDriver refuses to apply.
- DTO `gameOver`/`winnerId`; both pages show a Game Over overlay (winner -
  "You win!" from your own seat - both Life totals, "New game" back to the
  setup screen) over the dimmed board; mobile's action button reads "Game
  over". Checked with games played to the end through the API on both pages.
Tests: `GameOverTests` (lethal combat stops a queued reflect, deck-out can
end it, nothing plays on after).

### What-if: Bulwark Tardigrade at 1/2 instead of 1/3 (2026-09-30)

User question: would a weaker Bulwark (the Tardigrade's stats-only L3
face) reduce stalemates? New simulator switch `SIM_BULWARK_DEF=N`
(verified to reach the live dice). 1,200 games each, current roster,
personas on: turn-cap games 91 (1/3) vs 93 (1/2); every Champion's win
rate within ~1 point (Wolf 38.8/39.2, Armadillo 58.3/59.2, Owl 43.3/42.5,
Eagle 58.3/58.8). No effect. The Bulwark is one face in six on a die the
bot mostly spends as energy; the remaining stalls are the Rhinoceros
walls (Armadillo wins ~8% of games on the turn-cap tiebreak; Armadillo vs
Owl averages 36 turns, every other pairing 15-24).

## Intimidate and Infiltrate, on two new animals (2026-10-03)

User request: "implement a few more keywords, like Intimidate or
Infiltrate." Design calls, asked up front:

- **Intimidate: Dice Masters rule, as-is.** When fielded, remove a target
  opposing creature from the Field until end of turn. Chosen over a
  simpler "target can't block" version, which would just have been an
  unrestricted Barn Owl. New `Zone.Intimidated` (appended last). While
  there the die isn't active, so it can't block, can't be targeted, and
  its "while active" text is off (tested with Musk Ox's aura). It keeps
  its face, and `TurnEngine.CleanUp` puts it back on the Field without
  "fielding" it (no On Field, no cost). It loses damage and this turn's
  modifiers on the way out.
- **Infiltrate: Dice Masters rule, as-is** (user: keep the DM ability; it
  isn't really "safe" from post-block effects, it just moves from the
  Attack Zone to the Field Zone). When an attacker's lane has no blockers,
  its controller may return it to the Field and deal the opponent 1 damage
  instead of its full ATK. In Dice Kingdom the payoff is the body: an
  unblocked attacker otherwise leaves play. Queued in
  `CombatEngine.DeclareBlockers` behind the On Block abilities, so it
  resolves before the Action/Global window, guarded by a new
  `InZone(AttackZone)` condition in case an On Block ping already KO'd it.
- **Both are engine keywords** (`src/DiceFight.V2/KeywordAbilities.cs`):
  the card lists just the keyword, like Deadly. Intimidate's ability comes
  in through `QueryEngine.AbilitiesOf`, so a granted Intimidate works, and
  blanking turns it off.
- **New animals, kept off the current teams** (user: "leave the current
  teams for now - maybe a fifth Champion once we get enough new
  abilities"). **Frilled Lizard** (Eye, buy 4, 1/2/4 · 1/3/4 · 2/4/5,
  Homash 1.38, Intimidate: the threat display) and **Flying Squirrel**
  (Wing, buy 3, 0/2/2 · 1/3/3 · 1/5/3, Homash 1.64, Infiltrate: glides in,
  glides back out). Both appear in a new "Not on a team yet" section of the
  card reference (`tools/CardCatalogDocs`), which never listed benched
  cards before.
- Two other evasion ideas from the same talk went to `PARKED_IDEAS.md`
  (#8 "unblocked bonus", #9 "can't be blocked by anything bigger").

Smaller changes along the way:
- `MayPay` gained an optional `Prompt`. Infiltrate's offer used to read a
  bare "You may.", and now says what it's for.
- The desktop choice panel could not decline a "you may": Confirm stayed
  disabled until something was picked. That was a real, older bug for
  every optional choice, not just Infiltrate. It now has a Decline button
  when `minCount` is 0. Mobile already had Skip.
- `MoveToZone` clears `Lane`/`AttackOrder` when a die leaves the Attack
  Zone by any route.
- Readable log lines: "Frilled Lizard intimidates Box Turtle off the Field
  until end of turn.", "Flying Squirrel slips back to the Field."
- Bot: takes Infiltrate when the full hit is 2 or less and not lethal (or
  when 1 damage is itself lethal). Intimidate uses the existing
  harmful-target scoring.
- UI: Intimidated dice show dimmed under each Field ("Intimidated · back
  at end of turn") on both pages. New SVG icons for both animals.

Simulator (300 games/matchup, powers off), like-for-like what-if swaps:

| Swap | Champion win% before -> after |
|---|---|
| Eagle: Barn Swallow -> Flying Squirrel | 57.3 -> 62.3 (vs Wolf 61 -> 72.5) |
| Owl: Hyena -> Frilled Lizard | 43.1 -> 45.1 |

Flying Squirrel looks a little strong for its slot. Coming home keeps the
body every time the lane goes unblocked, and the Homash model doesn't
price that. Worth a stat trim (e.g. L3 5/3 -> 4/3) before it joins a
team. Frilled Lizard sits about where Hyena did. Verified in the browser
by having both seats play bot-vs-bot through the real API until each
keyword came up (`~/.devtools/playwright/keyword-check.js`, with the
cards swapped into packs locally for the run only), then screenshotting
mobile and desktop.

### Flying Squirrel trimmed: L3 5/3 -> 4/2 (2026-10-03)

User call, after the simulator showed the first pass lifting Golden Eagle
about 5 points: lower the ATK, "might lower D by one as well, as that
makes attacking and trying to get the Infiltrate more of a risk tradeoff
as the die is also easier to KO." Read as the L3 face only (taking a point
off every level would land it at Homash 1.27, strong-ability pricing for a
keyword-only card). Now 0/2/2 · 1/3/3 · 1/4/2, Homash 1.45.

Same what-if swap (Eagle: Barn Swallow -> Flying Squirrel, 300 games per
matchup, powers off): Eagle 57.3% baseline -> 62.3% first pass -> 60.0%
now. vs Wolf: 61.2 -> 72.5 -> 67.7. Still a modest upgrade over Barn
Swallow, inside the range where a fifth Champion's own pack would decide
whether it needs more.

## Attune (N) and Obscure, on two more new animals (2026-10-03)

User request: "Let's do Attune next, since we have action dice now."
Decisions:

- **Action dice only.** "A Keyword that fires off Globals would be a
  different, distinct keyword." The DieUsed event only fires from
  `TurnEngine.UseAction`, so Globals never count. "Action die" is the
  broad category, so any action die qualifies, Basic or not.
- **Attune keeps the Dice Masters effect, with a parameter.** While
  active, each time you use an action die, deal 1 damage to the opponent
  or a target character die. "Attune N" deals N (user: "Boom Boom is
  effectively Attune 2"). New `TargetKind.CharacterDieOrOpponent`, because
  `DieOrPlayer` would have offered your own face as a target. Each Attune
  keyword on a die fires separately, so a granted Attune 2 on an Attune
  die deals 1 + 2.
- **Obscure, built alongside it.** User: Dice Masters started with
  open-ended "when you use an action die, ..." abilities (Yuan-Ti's
  unblockable) and later turned that one into the Obscure keyword, so keep
  each payoff its own keyword rather than an open "Attune: <anything>"
  trigger. While active, each time you use an action die, this creature
  can't be blocked this turn (`CombatFlag Unblockable` on itself).
- **Don't judge them from the simulator's action usage.** Today's ~0.5-0.85
  action uses per player per game reflect four expensive Basic Actions,
  not the cheap ping/ramp/churn actions real decks buy. A payoff on the
  team also makes buying any action more attractive. Priced in the
  weak-ability band (~1.55) for now.
- **New animals, still off the teams:** **Electric Eel** (Claw, buy 3,
  0/2/1 · 1/3/3 · 1/4/4, Attune) and **Chameleon** (Eye, buy 4,
  1/2/4 · 1/3/5 · 2/5/6, Obscure).

Both are engine keywords in `KeywordAbilities`, like Intimidate. Bot:
- values action dice +1.5 when its team has an Attune/Obscure creature;
- uses an action in Main, before declaring attackers, when an Obscure
  creature could attack;
- aims Attune at the best opposing creature the damage actually KOs,
  otherwise at the opponent's face.

**A bug the simulator caught:** the first Chameleon run threw in 20 of
~1,200 games. A lane holding an unblockable attacker can't be blocked at
all (`CombatEngine.ValidateUnblockable` - a lane is the unit of combat),
but the bot only dropped the unblockable attacker itself and still tried
to block its lane-mate. Nothing in Dice Kingdom granted Unblockable
before, so this never came up. The bot now skips the whole lane; there's
a regression test.

**Open question for the user:** under that same lane rule, Obscure makes
every attacker sharing its lane unblockable too. The bot doesn't exploit
this on purpose (attackers get their own lanes until there are 5+), but a
human player can: put the Chameleon in a lane with the biggest attacker.
That is either a nice combo or a rules hole. The alternative is "a lane
can still be blocked; the blocker just can't engage the unblockable die."

UI:
- New `Unblockable` flag on the die DTO, shown as a badge like "Must
  block" on both pages. A blocker's only clue before was the server's
  rejection, which named an internal die id; that message now uses the
  card name and says the lane can't be blocked.
- The desktop choice chips can now show a player as a target. Before, a
  player candidate rendered as "Tardigrade undefined/undefined"; mobile
  already showed a name button.
- New icons for both animals.
- Cleaned up a stale "no creature has Infiltrate" comment in the mobile
  attack-chain code.
- Verified in the browser the same way as Intimidate/Infiltrate: the
  bot-driven API run until an Attune choice and an Obscure trigger came
  up (`keyword-check.js`, now with `WANT`/`CHAMPS` env vars), then
  mobile + desktop screenshots.

## Seven more keywords: Energize, Energy Drain, Tag Out, Sacrifice, Range, Aftershock, Breath Weapon (2026-10-03)

User's list, with the instruction to use the Dice Masters rules
throughout. Two calls asked up front:
- **Breath Weapon's payment: pick the dice.** You tap Reserve dice, or
  pick none to decline. Paid like a Global.
- **Open-ended effects: DM-style defaults.** Aftershock deals 2 to a target
  character die; Energize deals 2 to a target character die or the
  opponent; Sacrifice is On Field, sacrifice one of your creatures to deal
  its ATK to a target creature.

All seven are on new animals, still off the teams: Firefly (Energize,
Wing), Leech (Energy Drain, Shell), Meerkat (Tag Out, Shell), Army Ant
(Sacrifice, Claw), Archerfish (Range, Wing), Bombardier Beetle
(Aftershock, Shell), Komodo Dragon (Breath Weapon, Claw). Stats and Homash
are in COST_MODEL.md. Keywords with an X read "Range" as X = 1 and
"Range 2" as 2 (`KeywordAbilities.ParamOf`/`MaxParam`; Attune now uses it
too).

How each is built:
- **Energize**: `KeywordAbilities.Energize(effect)` (moved from
  DpsCards). **A real bug fixed along the way:** a Roll-and-Reroll reroll
  onto a double face fired it twice, once for the reroll and once at the
  start of Main, because the helper dates from before rerolls were
  interactive. New `EventFilter.ExcludeStep` fixes it for the 15 DPS
  Energize cards too. A test proves the old shape dealt 4 instead of 2.
- **Energy Drain X**: in `CombatEngine.DeclareBlockers`, lane-wide like
  Deadly. Every spin is worked out first, then applied together. New
  shared `EffectInterpreter.SpinLevel`.
- **Tag Out**: queued after Infiltrate for every Field Zone die with it,
  the Active player's first. `MayPay` -> Prep itself -> +2A/+2D to a
  target. The Meerkat recycles a lot: it costs 0 at L1/L2, so it's
  refielded about 7 times a game in the simulator. That is the DM design.
- **Sacrifice**: new `Sacrifice` effect node, used as `MayPay.Cost`. Out
  of Play on the owner's turn, the Used Pile otherwise, never a KO.
- **Range X**: new `RangeShot` / `ResolveRangeShots` nodes. Each Range die
  records its target (Active player first), then one step deals every
  shot, so the defender's Range die fires even if the attacker's Range KO'd
  it (rule 1). Only when a Range creature attacks.
- **Aftershock**: new `TriggerKind.DieRemovedByOpponent`. A `causedBy` now
  runs through `ApplyDamage`/`TryResolveKO`/`KoDie`/`MoveDie`: combat and
  Deadly KOs are the opponent's, and ability effects belong to the
  ability's controller. Your own Sacrifice or Tag Out never triggers it;
  their Intimidate does.
- **Breath Weapon X**: new `MayPayEnergy` node, queued once per unique
  attacking creature, and skipped when the pool can't cover it. A short
  pick re-asks with a note rather than throwing (the choice is already
  cleared by then). New `TurnEngine.PayAbilityEnergy` spends like a
  Global: partial spend, Out of Play on your turn.

Bot:
- Range aims at a kill, counting the shots already called on a target.
- Breath Weapon fires for lethal or at least one KO, paying with
  BotEnergy's usual pick.
- Tag Out only when one of its dice is in a fight, and boosts that die.
- Sacrifice only for a clearly better KO. In simulator games the Army
  Ant was fielded 34 times and never found one, which is by design; unit
  tests cover both branches. Energize reuses the Attune targeting.
- New `PendingChoice.DamageHint` lets it see "damage equal to its ATK".

UI:
- The desktop choice chips label Reserve dice by their energy
  ("Tardigrade · 1 Wild").
- The mobile sheet says "Pay energy" instead of "Choose a target" when
  every option is your own Reserve die.
- Seven new icons.
- Browser-checked by bot-driven API runs (`keyword-check.js`, which gains
  `FORCE=1` to steer seat one into a Komodo or Archerfish attack, since
  the bot rarely lines those up), with the cards swapped into packs
  locally for the run only. A 900-game simulator run with all seven
  swapped in: 0 errors. Every keyword except Sacrifice and Breath Weapon
  fired in bot play; those two were covered by the steered run and unit
  tests.

## Reroll showed the landed face before tumbling (2026-10-04)

User report: "you can sometimes see the new die face on a reroll before
the animation kicks in." Two causes:
- The cube switched to the new face as soon as its tumble was scheduled,
  so each die after the first sat flat on its landed face through its
  70ms-per-die stagger delay.
- On a fast machine the state update also rendered a frame before the
  tumble started (the rAF split from the 2026-09-16 choppiness fix).

The tumble now carries a `HeldFace` (the pre-roll face and energy pips).
`DieCube` shows it until the die's delay plus 30% of the tumble, then
switches mid-air. Rerolls also start the tumble before committing the new
state. Measured with a per-frame probe
(`~/.devtools/playwright/reroll-flash-probe.js`): old code, 6 of 9
changed dice showed the landed face for 2-6 frames before moving; new
code, 0 of 7. That only reproduced once the probe compared against each
die's own landing frame; comparing against the final screen measured
different tiles after the step changed.

## Die status cues: Claude Design's "face frame" (2026-10-04)

The design pass that `v3/STATUS_CUES_BRIEF.md` set up. Claude Design
explored three systems and the user picked **1b, "face frame"**: every
cue becomes part of the die itself, so nothing hangs wider than the tile.
The handoff (README spec, the HTML mockups, cue metadata) is in
`v3/design_handoff_die_status_cues/`; open `Die Status Cues.dc.html`
through a local web server. Built in three commits.

**1. Server data.** One `statuses` list per die (`DieStatuses`): kind,
source, duration ("turn" / "cleanup" / "whileActive") and keyword. The
tile and its explainer both read it, so they can't disagree. To name
sources, the engine now records:
- who applied each combat flag (`CombatFlagSources`);
- `GrantedTag.Source` and `IntimidatedBy`;
- a per-die `LastSpin`, with which drainer it was for Energy Drain;
- a lockout's `SourceName`.

The game DTO adds `UnblockableLanes` and `LockedCards`.

**2. The frame**, drawn in `DieCube`:
- Combat rules are an amber border on the cube's front face (solid =
  must, dashed = can't, double = unblockable), so the frame tumbles with
  the die. A glyph tab sits on the lane edge: below for yours, above for
  theirs. Can't block beats Must block.
- Text blanked: faded, struck-through art. A granted keyword: a cream
  "+OC" tab. Deadly-engaged: a red bottom-left dog-ear. Changed ATK/DEF:
  cream (up) or red (down) number chips. Intimidated: a grey dashed frame
  and greyscale.
- Pangolin's lockout hatches the card in the mobile buy strip and the
  desktop roster.
- An unblockable lane gets a double amber border, a "»" tag and a
  "can't be blocked" note.
- Tap to explain: any cued die is tappable. Mobile's inspect bar adds a
  "Your die · Attack · Lane 2" line and one row per cue ("From {source}.
  {rule}", with a duration). Desktop shows the top cue's word under the
  tile, and the die's popover gets the same rows (`CueRows`). The old
  "Must block"/"Unblockable" pills are gone.

**3. Motion and legend.**
- The spin flash (`SpinFlash`) is the one cue that moves: a fading white
  ring plus a chip such as "▼ L2 · Energy Drain". The page remembers which
  spins it has shown per *die*, not per tile. A drained attacker usually
  changes tiles (lane back to Field) before a polling page sees it;
  per-tile memory caught 1 of 4 spins in a bot-played check, per-die caught
  5 of 5. The chip names only the effect: with the card name too, it ran
  off-screen for a die at the edge.
- The "Reading a die's frame" legend (`DieFramesLegend`) uses real
  DieCubes. It opens the first time any cue appears (a localStorage flag)
  and can be reopened from desktop's Help (?) and mobile's step pop-out,
  since mobile has no Help menu.

Deviations from the design, both deliberate:
- **Stat chips ignore the Champion passive.** Wolf's +1 ATK and
  Armadillo's +1 DEF apply to every die all game, so following the spec
  literally chipped every die (seen on a real board) and buried the
  changes that matter. The tap breakdown still lists the passive.
- **Desktop tiles stay 34px.** The mockup assumed 64px. The frame values
  work at 34, and resizing desktop tiles is a separate layout change.

Verified on bot-played boards with the steered capture scripts
(`keyword-check.js` gained `status:<kind>`, which taps the die so its
explainer shows; `spin-flash-check.js` keeps both seats' pages open while
the bots play). Sources came through right for Hermit Crab, Opossum,
Chameleon, Frilled Lizard, Anger Issues and Pangolin.

## Champion powers: once per turn instead of always on (2026-10-04)

User direction: replace the always-on passives with once-per-turn powers
("instead of Wolf giving everyone +1A, it could grant +3A to one die once
per your turn"). Baseline first (simulator, 200 games per matchup, same
bot both sides):

| Champion | No powers | Old passives | Effect of the old one |
|---|---|---|---|
| Wolf (+1 ATK to all) | 38.8 | 68.3 | +29.5 |
| Armadillo (+1 DEF to all) | 58.3 | 50.5 | -7.8 |
| Golden Eagle (-1 fielding) | 58.3 | 52.5 | -5.8 |
| Great Horned Owl (Foresight) | 43.3 | 27.3 | -16.0 |

The user picked one power per Champion (`ChampionPowers`, new
`ChampionPassiveKind`s):
- **Wolf**: once per your turn, one of your creatures gets +N ATK.
- **Armadillo**: once per turn (either turn), after blocks, prevent all
  combat damage to one of its creatures that's in a fight (new
  `CombatFlagKind.PreventCombatDamage`; ability damage and Deadly still
  apply).
- **Golden Eagle**: once per your turn, field one creature free
  (`TurnEngine.Field(free: true)`).
- **Great Horned Owl**: once per your turn, spin one creature a level -
  yours up, theirs down (new `SpinByOwner` effect). Replaces Foresight.

Wolf, Armadillo and Owl are used like a free, owner-only Global: a new
`champion-power` endpoint queues the effect, and its target is an
ordinary pending choice (the pick UI and bot already handle it). The
Inactive player gets priority for Armadillo's shield only when it could
matter (after blocks, with one of its dice actually fighting), so an
Armadillo player isn't asked to pass every window.

**Tuning: Wolf's +3 became +1.** As proposed, +3 won 84% (+2: 76%, +1:
60%). An unblocked attacker turns it straight into face damage, and this
game's combat is low-damage (~0.5 damage a turn). Making it Main-only, so
the opponent can block around the pumped die, didn't help (84% at +3). Owl
spinning 2 levels gave about the same overall rate but made matchups
lopsided (Owl beat Armadillo 81%, lost to Wolf 75%), so it stays at 1.
The simulator has knobs for all of this: `SIM_LEGACY_POWERS`,
`SIM_WOLF_PUMP`, `SIM_WOLF_MAIN_ONLY`, `SIM_OWL_LEVELS`.

The bot uses every power:
- Wolf pumps an unblocked attacker in the window, else a blocked one.
- Armadillo shields a die combat would KO, and plans one "free wall"
  block around its shield.
- Owl spins the opponent's best L2+ creature down, else its own up.
- Eagle fields its costliest creature free.

**Result (300 games per matchup, defaults):**

| | Old passives | New powers |
|---|---|---|
| Wolf | 68.3 | 61.0 |
| Eagle | 52.5 | 57.0 |
| Armadillo | 50.5 | 40.7 |
| Owl | 27.3 | 40.4 |

The spread is tighter, but matchups are still lopsided: Wolf beats Owl 81%,
Eagle beats Owl 76% (both existed before), and Owl now beats Armadillo 79%
by spinning down its walls. Armadillo's shield only comes up about once a
game. All of this is bot-measured, so treat it as direction, not truth.

UI: a "Pump" / "Shield" / "Spin" button next to your Champion's name
(mobile mat head; desktop scoreboard) while the power is usable, and
"Field free (Golden Eagle)" on the field action. A shielded die shows a
cream "SH" tab and explains itself ("Shielded"). **A bug found in the
browser:** the client auto-passes the action window when nothing was
blocked and the active player "couldn't act" (`activeCouldAct`). It
didn't know about Champion powers, so Wolf's best play - pumping an
unblocked attacker - got skipped on the web. Fixed, and verified that the
window now waits with the button showing.

### Where Wolf's wins come from; shield vs Overcrush (2026-10-04)

User questions:
- Does Wolf win through the "2+ attackers in a lane get Overcrush" rule,
  or by going wide for chip damage?
- Does Armadillo's shield correctly stop Overcrush (it should: Overcrush
  only carries through once every blocker is gone)?

The simulator now breaks combat damage down from the match log (300
games per matchup, current powers):

| | Unblocked / game | Overcrush carry / game | Lanes with 2+ attackers / game |
|---|---|---|---|
| Wolf | 17.5 | 0.04 | 0.06 |
| Armadillo | 7.5 | 1.5 | 1.6 |
| Owl | 14.1 | 1.1 | 0.8 |
| Eagle | 16.7 | 0.3 | 0.3 |

**Wolf doesn't use the lane rule at all.** It's chip damage: 1.8
attackers per attack, almost all unblocked. Its pump lands on an
unblocked attacker 4.6 times a game (0.1 on a blocked one), about 4.6
face damage, roughly a quarter of its total. The defending bot doesn't
account for a pump arriving after it declines to block. Armadillo is the
one that stacks lanes.

**The shield does stop Overcrush**, both kinds (keyword and 2+
attackers): a shielded blocker takes no combat damage and stays in the
lane, so carry-through never triggers. Pinned by two tests in
`ChampionPowersTests` - the unshielded case deals the expected 4, the
shielded one 0.

### The bot learns the bag: chump value, un-culling, expected threats (2026-10-04)

User input, from Dice Masters: letting a weak sidekick through un-culls it
into the attacker's bag (it clogs their draws), and a chump block is often
good because the KO'd die is rolled again next turn. Also: "keep enough
blockers so that I can block the higher attack characters I expect my
opponent to have next turn" - all zones are public, so the odds are known.

**Blocking** (`BlockScore`):
- A dying blocker isn't a full loss: `PrepBonus`, since a KO'd die goes to
  Prep and is rolled on top of next turn's draw. That's worth more for a
  Tardigrade, whose faces nearly all carry energy (one way the Tardigrade
  redesign shifted this math from DM's sidekicks).
- KO'ing an attacker hands its owner that same extra die.
- Blocking a Tardigrade that survives forfeits un-culling it (`UncullBonus`,
  once its owner has bought Characters).
- Wolf's unused pump is assumed to be coming.

**Measured: almost no effect**, because Wolf's attacks met NO available
blocker 95% of the time. The real issue was the attack side: the bot's
crack-back check read only the opponent's current Field, which right after
their own swing is usually empty. So every game was a mutual all-in race:
unblocked attackers leave play, which empties the Field again.

**Attacking** (`DecideAttackers`): the crack-back now uses
`ExpectedThreats`: their Field creatures plus every die likely to come up
next turn (Prep certain, Bag at draw odds, Used/Out of Play for whatever
the Bag can't cover), each weighted by its creature-face odds and average
ATK, plus their Wolf pump. Each creature swings only if its ATK, as a share
of the opponent's life, beats the threat it would block next turn, as a
share of its own life (tilted by persona Aggression).

**Results (300 games per matchup, current powers):**

| | Race bot | Expected-threat bot |
|---|---|---|
| Wolf | 61 | 19 |
| Armadillo | 41 | 56 |
| Owl | 40 | 67 |
| Eagle | 57 | 57 |
| Turn-cap games | ~7% | 14% |

Defenders now have blockers when Wolf attacks: no blocker available 43% of
the time, down from 95%. Wolf's +1 was tuned against the race bot.
(Earlier, a blunt "never swing a 1-ATK Tardigrade" experiment landed in a
similar place - Wolf 17, Armadillo 67 - and was replaced by this.) Balance
numbers are dominated by bot policy; the next tuning pass should be done
on this bot.

**Follow-up, same day: Wolf back to +3.** Re-tuned on the expected-threat
bot (200 games per matchup):

| Wolf pump | Wolf | Armadillo | Owl | Eagle |
|---|---|---|---|---|
| +1 | 19 | 56 | 67 | 57 |
| +2 | 37 | 53 | 62 | 47 |
| +3 | 47 | 49 | 60 | 44 |

+3, the user's original number, is the most even setting yet. The +1 had
been fit to the race bot, where every pump was free face damage. **Owl
(~60%) is now the outlier**; its spin is used ~11 times a game under this
bot, the next thing to look at. Turn-cap games are up to ~15%, since
boards that keep blockers stall more.

## 2026-10-04 - Tardigrade face layouts (simulator only, die unchanged)

User ask: try a 1/2 Bulwark, and fewer faces you can field - Dice Masters'
sidekick had 1 fieldable face in 6, ours has 5 ("might have been too much").
New simulator knob `SIM_TARDIGRADE` rebuilds the die from a face spec
(`energy[:level/atk/def]`). Champion powers on, expected-threat bot,
600 games per matchup (shortlist from a 200-game pass of 10 layouts):

| Layout | Wolf | Arm | Owl | Eagle | Spread | Turn cap | Turns | Tardigrades fielded/g |
|---|---|---|---|---|---|---|---|---|
| Today: 0/1 ×2 (2E), 1/1 ×2 (1E), Bulwark 1/3, Wild | 47 | 47 | 57 | 47 | 9.9 | 17% | 29.0 | 8.5 |
| Bulwark 1/2 | 48 | 48 | 55 | 48 | 7.3 | 18% | 29.2 | 8.4 |
| Only Bulwark 1/2 + Wild (L2 1/1) have stats | 50 | 46 | 53 | 48 | 6.9 | 14% | 27.6 | 7.3 |
| Only Bulwark 1/2 has stats | 54 | 49 | 49 | 47 | 6.6 | 13% | 26.7 | 6.3 |
| Only Bulwark 1/3 has stats | 53 | 53 | 48 | 45 | 8.6 | 12% | 26.8 | 6.5 |

| 1-energy faces lose stats (L1 0/1 ×2, Bulwark 1/3) | 52 | 49 | 53 | 45 | 8.6 | 13% | 27.0 | 7.1 |
| Every face has stats (Bulwark 1/2, Wild L2 1/1) | 45 | 48 | 57 | 49 | 12.3 | 19% | 29.9 | 9.1 |

200-game-only: 2-energy faces losing stats (Bulwark 1/3) gave 47/49/57/44,
14% cap - about today's.

The last two rows first errored out: two engine assumptions about dice
shape, not Owl's power. `SpinLevel` assumed contiguous levels (an L1+L3
die threw spinning L1 up), and `SpinToEnergy` (Cuttlefish's On Attack)
threw on a die with no pure energy face. Now a spin steps to the next
level the die has, and a spin-to-energy on such a die does nothing.

Reading: fewer fieldable faces mostly takes Owl down (its spin has fewer
Tardigrade bodies to work on) and cuts stalls; every 1/2-Bulwark layout
lands at a ~7 point spread. The 200-game pass had "Bulwark only, 1/2" at
3.9 - that was noise. Choice between the last three rows is a feel call
(the Wild-with-stats row keeps a field-or-spend decision on the Wild).

**Follow-up: two Wilds.** User layout - Bulwark 1/2, two Wilds (L2 1/1),
two single, one double (`2,1,1,0:3/1/2,W:2/1/1,W:2/1/1`). 600 games/matchup:

| Layout | Wolf | Arm | Owl | Eagle | Spread | Turn cap |
|---|---|---|---|---|---|---|
| User's two-Wild layout (6 pips/die) | 60 | 28 | 57 | 53 | 32.0 | 24% |
| ...second Wild without stats | 61 | 29 | 58 | 49 | 32.4 | 22% |
| ...two doubles + one single instead (7 pips/die, as today) | 49 | 46 | 58 | 45 | 13.0 | 18% |
| Two-Wild layout, every seat on the Default persona | 67 | 13 | 58 | 62 | 53.7 | 18% |
| Bulwark + Wild layout, Default persona (control) | 62 | 23 | 53 | 60 | 39.3 | 9% |

Armadillo's collapse is the pip count, not the Wilds or the extra body:
the layout has 6 energy per die against today's 7, and Armadillo - a ramp
team whose bot races to Rhinoceros (BotPersona.Armadillo) - is the team
most starved by it. Even with 7 pips back, two Wilds with stats keep Owl
high (more bodies to spin) and stall more than the one-Wild layout.
Armadillo is weak under the Default persona in every layout, so its
numbers lean on the Rhinoceros rush.

**Adopted (user call): 2 double, 1 single, two Wild + L2 1/1, Bulwark L3 1/2.**
"That gives you a 1/6 chance of a crappy roll, everything else should be
useful." Still 7 energy per die; 3 faces in 6 can be fielded (was 5).
Tardigrade levels now run 2-3 only, which broke the old "every die has
levels 1-3" assumption in two places: Mutation's Global offered an L2
Tardigrade to spin down, and the bot's Owl spin aimed at dice that
couldn't move. Both now use new StatKinds LevelsBelow / LevelsAbove ("is
there a level on this die to spin to"). Side effects: a Tardigrade is
never a level 1 creature now (Cuttlefish's spin-to-energy can't hit one;
Basilisk already excluded them).

Live result (600 games/matchup, powers on): Wolf 48, Armadillo 43, Owl 57,
Eagle 50 - spread 13.4, turn cap 19%. Armadillo vs Owl is 20/80, the worst
single matchup; the other five are within 43-59. Armadillo next: a cheap
ramp Character or a ramp Global (user, same day).

## 2026-10-04 - Musk Ox gets Kree Captain's Global (Armadillo ramp)

User call: Armadillo needs ramp. Musk Ox (4-cost Shell, +1 DEF aura) adds
Dice Masters' Kree Captain Global: "Pay 2 Shell. Once per turn, the next
creature you purchase this turn costs 3 less (minimum 1)." Built from the
existing PurchaseModifier; buy costs shown to a player now include it
(QueryEngine.GetPurchaseCostNow), and it's only usable by the player who
can still buy this turn (AbilityPreview). The bot pays for it when the
purchase plan it enables beats the plan without it (ties go to keeping the
energy). Like every Global it's usable by either player once the card is
in the game - opponents use it ~0.6 times a game, paying with Wilds.

| | Wolf | Arm | Owl | Eagle | Turn cap |
|---|---|---|---|---|---|
| Before (new Tardigrade die) | 48 | 43 | 57 | 50 | 19% |
| With Musk Ox's Global | 42 | 54 | 56 | 47 | 13% |

Armadillo uses it 5.3 times a game; Rhinoceros buys 1.1 -> 1.65 a game.
Matchups: Armadillo beats Wolf 75/25 (was 57) and Eagle 65/35 (was 55),
but still loses to Owl 23/77 - the ramp doesn't fix that one.

Web: the mobile Global rail listed Basic Actions only; it now lists any
card in the game with a Global. (Desktop has no Global rail at all yet.)

## 2026-10-04 - Bot: Hermit Crab + Rhinoceros combo fixed

User question: does Armadillo force a block into Rhinoceros, using the
forced blocker to (a) take reflected damage and (b) give the lane Overcrush?
Owl-matchup logs (200 games): the bot did swing Rhinoceros alone into a
forced blocker, but then used Armadillo's own shield on Rhinoceros 174
times - preventing the very damage it reflects, so the combo did nothing.
Fixes: the shield never goes on a retaliator (and the blocking planner no
longer counts reflection on one it shields); with a forced blocker out,
Rhinoceros leads ONE lane and everything else attacking stacks behind it
(declared first, it soaks the blockers' lethal-first damage; 2+ attackers
have Overcrush).

| 600 games/matchup | Wolf | Arm | Owl | Eagle | Turn cap |
|---|---|---|---|---|---|
| Musk Ox Global only | 42 | 54 | 56 | 47 | 13% |
| + combo fix | 42 | 61 | 50 | 46 | 9% |

Armadillo vs Owl 23 -> 44. Armadillo now beats Wolf 75/25 and Eagle 68/32,
so it's the strongest team - the Musk Ox ramp was partly making up for the
bot throwing away its main combo, and may now be too much.

**Same day: discount taken back off Musk Ox** (user: "take the discount off
for now and see how some humans play"). Kept as DiceKingdomConfig.
KreeCaptainGlobal / WithKreeCaptainGlobal for the simulator
(SIM_MUSKOX_GLOBAL=on) and its tests. Live roster, combo-fixed bot, no
discount (600 games/matchup):

| Wolf | Arm | Owl | Eagle | Spread | Turn cap |
|---|---|---|---|---|---|
| 48 | 54 | 48 | 49 | 5.6 | 15% |

Most even spread so far. Matchups: Arm-Wolf 58/42, Arm-Owl 48/52, Arm-Eagle
58/42, Wolf-Owl 48/52, Wolf-Eagle 54/46, Owl-Eagle 41/59. Next: real human
games.

## 2026-10-04 - Game recording (for tuning on human play)

User call: record human games, cheaply, to tune teams and teach the bot;
Cloud Storage chosen (one JSON file per game). Built and tested locally,
waiting on the one-time Cloud Console setup - see v3/GAME_RECORDS.md.
Every game now draws all its randomness from one seeded generator, so a
recorded game replays exactly; tools/GameRecords replays records and
compares every human move with the bot's choice in the same spot.

## 2026-10-08 - Seats survive a closed tab; game links folded away

User lost one side of a game: seat tokens lived only in the tab's
sessionStorage, so closing the host's tab made that seat unplayable. Now
every game's seats are also kept in localStorage (web seats.ts) and the
start screen lists them under "Resume a game" (lobby.tsx ResumeGames) -
games the server has since forgotten are dropped with a note. The tab's
current game stays in sessionStorage, so a normal and a private window
can still play the two sides. In-game, "Invite" and a new "Your seat"
link (back into your own side) sit behind one small "Game links" toggle
(user: rarely used, so it can take a click). Also: stat changes are now
logged ("Wolf: Wolverine gets +3 ATK this turn.").

## 2026-10-08 - Bot bag dilution (knob only, default unchanged)

User, on not buying Honey Badger early: "you don't want too many dice in
your bag, or it will take forever to get around to the dice you just
bought." The bot's purchase plan sums value across every die it can
afford, so two cheap dice beat one big one. New BotPersona.DilutionPerDie
charges each purchased die; default stays 0 until there's more human data
(user: "wait for more than one partial game's worth of data").
Simulator (SIM_DILUTION, 400 games/matchup):

| Per-die cost | Wolf | Arm | Owl | Eagle | Spread | Turn cap | Turns | Buys/game |
|---|---|---|---|---|---|---|---|---|
| 0 (live) | 48 | 55 | 46 | 50 | 8.3 | 15% | 28.2 | 11.5 |
| 1 | 45 | 52 | 51 | 50 | 6.6 | 12% | 26.3 | 10.6 |
| 1.5 | 46 | 53 | 48 | 51 | 7.0 | 10% | 24.9 | 9.8 |
| 2 | 46 | 52 | 48 | 53 | 6.3 | 11% | 24.7 | 9.5 |
| 3 | 51 | 35 | 50 | 63 | 27.7 | 17% | 26.2 | 8.0 |

1-2 gives shorter games and fewer stalls; 3 starves Armadillo's Rhinoceros
plan. In the one human game recorded (5607496d), only ~4 matched the
human's buys (Wolverine over Honey Badger + Mongoose, which tie at 2).
tools/GameRecords --dilution N compares human buys against a given value.

## 2026-10-10 - Players: anonymous by default, accounts without passwords

User: work without logging in, using an identifier from the device. Anyone
who wants a record of their games, or the same account on several devices,
can make an account with no password, using a code instead. The user's picks:
no email yet (link devices with a short code instead), store players in the
game-records bucket, and keep a games list plus W/L.

- **Every browser is a player.** It registers on first use (`POST
  /api/players`) and keeps the token `<playerId>.<secret>` in localStorage
  (`web/src/dicekingdom/player.ts`). Every Dice Kingdom request sends it as
  `X-Player-Token`. The server keeps only a SHA-256 of the secret.
- **A name makes an account.** `/dice-kingdom/account` (AccountPage.tsx)
  is a real route, linked from both start screens ("Playing as ...").
- **Linking devices.** A named account shows a 6-character code (10 minutes,
  single use, in memory). Typing it on another device merges that device's
  player into the account: devices, games, and seats in live games. The old
  player is left as a `MergedInto` tombstone, so the second device's token
  keeps working unchanged. Ten wrong codes locks out linking for ten
  minutes. Email sign-in can come later as one more way to add a Device.
- **Game history.** `PlayerAccounts` keeps each owner's `PlayedGame` in
  step with the game: Create gives both seats to the creator, Open/Join make
  it an online game, and a seat played from another player's device changes
  hands (invite links). A `bot-decision` call marks the computer's seat, and
  the result is recorded at game over. W/L counts only when the player held
  exactly one human seat, so pass-and-play shows the winner without counting
  it. Seat tokens are kept so unfinished games show under "Resume a game" on
  every device (lobby.tsx `adoptServerGames`; `?resume=<id>` resumes one
  directly). Unfinished games the server has forgotten are pruned.
- **Storage.** `dice-kingdom/players/<id>.json`, with background writes
  like GameRecorder's. An anonymous player isn't written until it has a game
  or a name. Production keeps players in memory only until
  `GameRecords__Bucket` is set (see GAME_RECORDS.md).
- UI check: `~/.devtools/playwright/account-check.js` (a fixture player
  file, laptop shows code, fresh phone links, resumes the laptop's game).

## 2026-10-10 - Keyword reference

The card reference (`tools/CardCatalogDocs`, live at
`/dice-kingdom/cards.html`) now ends with a Keywords table: every keyword
in `DiceKingdomConfig.Keywords`, WizKids' Dice Masters wording (copied once
from wizkids.com/dicemasters/keywords as a fixed baseline - user: "we might
change how they work down the line"), what Dice Kingdom does differently,
and which cards carry it. `KeywordDef` gained `Original` and
`WrittenOnCard` (a label like On Field or Awaken, where each card writes
its own ability, vs. an engine-backed keyword a card only has to list).
A test now checks every keyword on a Dice Kingdom card is declared and
described - nothing checked Dice Kingdom's catalog against its own list
before. Of the 11 engine-backed keywords, only Fast, Overcrush and Deadly
are on a team today; the other 8 sit on benched cards.

## 2026-10-11 - Custom teams (PR #4) and the follow-ups

Stormy's PR #4 merged: `/teambuilder` is now the Dice Kingdom builder
(user: fine to retire the Dice Masters builder; it can come back later),
with a Tardigrade mix and "Play with this team", which creates a game with
`playerOneCustomTeam` (exact dice per card, Tardigrades per energy type, no
Champion - Champions in custom teams come later). Online invites with a
custom team aren't supported yet. Follow-ups on top:
- **Server ceiling, not format rules.** The builder enforces the format
  (house formats change them, e.g. 12 Tardigrades / 30 dice / 3 Basic
  Actions), so the server only refuses more than 100 character dice or 100
  Tardigrades (`V2GamesController.MaxCustomDice`) - without that, one
  request could ask for billions of dice and take the server down.
- **Records.** `RecordedSeat.ChampionId` is null for a custom team, and
  the seat carries `CardDiceCounts` and `Tardigrades` so GameReplayer
  deals the same team; the replay test now also plays a custom team.
- The staged team survives blocked `sessionStorage` (kept in memory).

## 2026-10-11 - First look at real games: purchases and rerolls

48 live games from the `dice_kingdom_playlog` bucket (Oct 7-11; some are
Stormy's quick tests, still real decisions), downloaded with a read-only
key (`~/.devtools/gcs.py`) into `game-records/prod/`. All 48 replay
exactly. 21 finished, all human vs bot: humans won 15-6. New
`tools/GameRecords --dump FILE` writes every human decision as a JSON line
in card/face names with the board around it.

**Purchases.** When both bought, the human bought the pricier card in 99
of the 124 disagreements - the bot's plan sums cost+1 per die, so two
2-cost dice beat one 4 (Wolverine vs Honey Badger, Musk Ox vs Hermit
Crab, Hyena vs Cuttlefish...). Against `DilutionPerDie`:

| Per-die cost | Human buys matched | Same card when both buy | Human pricier / cheaper |
|---|---|---|---|
| 0 (live) | 20% | 55/179 | 99 / 13 |
| 1 | 25% | 69 | 69 / 23 |
| 2 | 31% | 84 | 43 / 30 |
| 2.5 | - | 86 | 28 / 33 |
| 3 | 22% | - | - |

**Set as the default (DilutionPerDie = 2) the same day, user call.** 2 is where human choices balance out, and it's also the best of the
2026-10-08 simulator runs (spread 6.3, fewer turn-cap stalls, shorter
games). Much of what's left is order (people field first, then buy).

**Rerolls.** Humans reroll weak Tardigrade creature faces the bot always
keeps (L2 1/1: 28% vs 0%; L3: 39% vs 16%), and keep card-die energy more
often (68-79% rerolled vs the bot's 88-94%). 26 of 211 human rerolls threw
back a 2-energy Tardigrade face, spread over 12 games - unclear whether
deliberate or UI confusion.

## 2026-10-11 - Spun to energy leaves the Field

User bug: "Spinning a die to energy leaves it in the field. It can be
selected as a blocker (though it won't let you finish assigning it), it
can't be spent, and it doesn't clear." Cuttlefish's On Attack spin (and any
reroll to energy without a stated destination) only changed the face.
Rules 2.5.1-2.5.2: an energy face can't be in the Field Zone, so the die
goes to its controller's Reserve Pool - spendable on Globals during the
attacker's turn, cleared at that player's Clear & Draw - dropping damage
and modifiers (2.5.7), not a KO (2.5.3). EffectInterpreter
`LeaveFieldIfEnergy`. It happened in 5 of the 48 live games; those
records now drift at that move (expected - they recorded the old rule).

## 2026-10-12 - Random packs and collections (first pass)

User brief: the Champion teams stay as free "starter rosters"; custom-team
builders collect through random packs. As in Dice Masters, rarity must not
equal power ("decently competitive with just a common/uncommon team"), but
collecting should still pay - later ideas: trade-ins (5 C -> U, 4 U -> R,
3 R -> SR) and cosmetic badges/outfits for full sets. Starting numbers
(user's): 100 coins for a new player, packs 10 coins, 5 coins a day.

- Rarities: one table, `V2/Data/DiceKingdomPacks.cs` - 46 Characters, 18
  Common / 14 Uncommon / 10 Rare / 4 Super Rare. Basic Actions aren't in
  packs (they come with Champions). Strong cards at every tier on purpose:
  Hummingbird (4-cost On Field KO) is Common while Orca (same text, 5) is
  Rare. Super Rares are the showpieces: Silverback, Phoenix, Basilisk,
  Komodo Dragon. Every starter roster is C/U apart from its power card
  (Armadillo: Pangolin and Rhinoceros, both Rare) - a test holds it there.
  My first pass, for the user to adjust.
- What you collect is dice: each pulled card is one die of that character.
  A team plays up to DieLimit (4); extras are kept for trade-ins.
- A pack is 5 dice: 3 different Commons, 1 Uncommon, and a slot that's
  Uncommon 55% / Rare 40% / Super Rare 5%. Per card: each Common ~1 pack in
  6, Uncommon 1 in 9, Rare 1 in 25, Super Rare 1 in 80; ~40% of players
  see a Super Rare in their first 10 packs.
- Server-side and atomic: `PlayerAccounts.OpenPack` takes the coins and
  adds the dice under the players lock, with a cryptographic roll. The
  collection lives on the player file (`PlayerAccount.Collection`).
- Daily coins: the first `/me` or `/me/collection` of each UTC day (so the
  reset is 7-8pm US time). The start screen's "Playing as" line shows the
  coins and "+5 today".
- Linking a device merges collections but keeps only one starting grant
  (coins = mine + theirs - 100, floor 0); otherwise every throwaway browser
  linked in would bring 100 more. A brand-new anonymous browser still gets
  its own 100 - harmless while collections gate nothing.
- Page: `/dice-kingdom/packs` (cards flip over one by one; the collection
  grid by rarity with die pips). Not yet: the Team Builder doesn't limit a
  custom team to owned dice, and starter rosters don't add to the
  collection - both open questions for the user.

## 2026-10-12 - Trade-ins and starter rosters in the collection

User: "No limits yet. Starter roster is added to your collection. Let's do
trade ins next." So custom teams still use any card.

- Starter rosters: the first time a player finishes a game (win or lose)
  with a Champion, its 8 cards join the collection at DieLimit (4 each -
  the dice that team plays with); `PlayerCollection.Starters` keeps it to
  once. At the end, not the start, because which seat the computer plays
  is only known once it has asked for a move (`BotSeat`) - at creation
  both seats look like the creator's. Pass-and-play games add both
  Champions. Players from before packs get the starters of the finished
  games in their history when their collection is first made.
- Trade-ins (user's rates): 5 Commons -> 1 Uncommon, 4 Uncommons -> 1 Rare,
  3 Rares -> 1 Super Rare. The die you get is random (no picking a Super
  Rare outright) but only from that rarity's cards you don't have 4 of
  yet, so a trade always fills a gap; once all are full, any. Server takes
  any owned dice (`POST /api/players/me/trade-in`, one card id per die);
  the Packs page offers spares only - dice past 4 of a card, most
  duplicated first - so a trade never breaks up a playable set.

Found on the way: `PlayerAccountsTests.Players_Survive_A_Restart...` failed
on and off (every time when run alone). At shutdown the background writer
cancelled the write it was in the middle of, and that write was already
off the queue StopAsync drains - so a player file (or game record, same
code in GameRecorder) saved just before a redeploy could be lost. The
in-flight write now finishes; only waiting for the next one is cancelled.

## 2026-10-14 - Card sweep: a screen for overpowered imports

User call: a programmatic check for cards that are too strong, used "as
input and not as a rule" - the bot plays simply, and the real danger is
two or more cards together, which a one-card test can't see.

`SIM_SWEEP=all` (tools/Simulator) puts each Catalog card that's on no
starter roster into the roster of its energy's Champion, replacing the
own-energy card nearest in cost, and plays that team 200 games against
each of the four starter rosters (Champion powers on, same seeds as the
unmodified roster). A Basic Action replaces each Champion's Basic Action
in turn. Reports the win-rate change; one standard error is about 2.5
points, so +/-5 is noise and +10 is worth a look.

First run, 52 cards (34 imports, the off-roster natives, 4 Basic Actions):
- Above +10: Fire Ant +20 (2-cost Claw, 2/1 free at L1 up to 4/3, plus
  1 damage whenever you field a Claw creature - Wolf's team is mostly
  Claw), Frigatebird +14 (Gladiator's printed dice: 5/5 for 0 to field
  at L1, 7/7 for 0 at L3, plus Intimidate), Electric Ray +13 (free 2/3 at
  L1, blanks opposing On Field), Deathstalker Scorpion +12 (2-cost, 3/4
  at L3, Deadly). Saiga (+6) has the same Gladiator dice as Frigatebird.
- No engine errors in about 51,000 games.
- Basic Actions: nothing outside the noise (best Thorn Shot on Wolf +8;
  their dice are shared, so the opponent can buy them too).
- Big negatives mostly describe the slot, not the card: Bison -33
  (4/1 glass cannon in for Armadillo's 1/5-3/9 Rhinoceros wall), Meerkat
  and Planarian -16/-17 (both in for Hermit Crab).

## 2026-10-16 - Lane stacking rule

User call (from a suggestion, then simplified for intuitiveness): **a lane
takes another attacker only if some other lane already has as many.** A
second attacker needs another lane with one, a third another lane with
two; an empty lane is always open. Whatever order they're added in, that
comes to: the fullest lane is at most one ahead of the next-fullest. The
point: pairing two big attackers costs at least one more sent alone,
which gets through unblocked (or soaks a blocker) and cycles back into
the bag. Considered first: "every other lane as full" - with four lanes
that kept stacking out of anything under 5 attackers (13 of 156 real
declarations), so lane fights and 2+ Overcrush would all but vanish.

- Engine: `CombatEngine.CanAddToLane` / `LanesAllowed`; `DeclareAttackers`
  refuses a declaration that breaks it.
- Bot: spreads one per lane first anyway; only Armadillo's Rhinoceros +
  forced-blocker stack changed - an attacker joins Rhinoceros's lane only
  when the rule allows, else the emptiest lane.
- Mobile: with one of your creatures selected, lanes it can't join grey
  out (dashed, tapping does nothing) and the Attack Zone hint says why;
  "Declare into lane N" picks an open lane (was always the targeted
  lane - lane 1 by default); Declare Attackers is disabled with
  a note if pulling one back leaves a stack with no lane as full.
  `web/src/dicekingdom/laneRule.ts` mirrors the engine check. Desktop
  already declares round-robin (`i % 4`), which always satisfies it.
- Found on the way: since 2026-10-08 tapping a lane didn't work at all on
  mobile - the root's tap-outside-to-close handler (onClickCapture)
  cleared the selected die before the lane's own handler could use it, so
  "Declare into lane 1" was the only way to attack (and blocking had to
  go through the die tiles). `.dkm-lane` now counts as inside.
- Real games before the rule: 24 of 156 human declarations (17 games)
  would have been refused - all of them every attacker in one lane, up to
  11. Given the bug above, most of that was likely the lane 1 default, not
  a choice. Replaying those records now disagrees at that step, as
  expected.
- Simulator (1,200 games per Champion, powers on, same seeds before and
  after): Armadillo 52.6% -> 47.3% (its Overcrush carry-through drops
  3.8 -> 3.0 a game), Eagle 52.2 -> 55.2, Wolf 46.2 -> 48.2, Owl 48.1
  unchanged. Armadillo is the one that stacks; worth watching.
- Belongs in the upcoming Help/Instructions screen.

## 2026-10-16 - How to Play page

`/dice-kingdom/how-to-play` (`web/src/dicekingdom/HowToPlayPage.tsx`): the
basic rules on one page - its own route, so it works for a first game, a
table game with physical dice, or a link sent to someone. Sections: goal,
team, dice (incl. the Tardigrade's faces), a turn step by step, attacking
and blocking (lanes, the stacking rule, Overcrush, where dice go after a
fight), the four Champion powers, the zones, keywords, packs.

- The keyword list is every `KEYWORD_RULES` entry that some card in
  `/cards` actually carries, so it grows with the catalog.
- Linked from the start screens' "Playing as ..." line and the screen
  menu; mid-game the menu opens it in a new tab so the game stays put.
  `?from=mobile` sends "← Dice Kingdom" back to the mobile page.
- Written against the engine as of today. A rule change in TurnEngine,
  CombatEngine, ChampionPowers or laneRule.ts needs this page updated too.

## 2026-10-17 - How to Play pictures

Six figures on the How to Play page (`web/src/dicekingdom/HowToPlayFigures.tsx`): a labelled creature face plus an energy and an action face, a card's and a Tardigrade's six faces, the turn steps, four stacking-rule examples, a worked lane fight, and a map of where dice go. The dice are real DieCubes drawn from `cardDieFaces`/`tardigradeFacesOf` (now exported from dieFaces.ts), so they follow the board's look and the printed faces. The example creature is picked from the live catalog (the first card with an icon and a face with a cost and unequal ATK/DEF - Honey Badger today). The lane fight's numbers are fixed and worked by hand against CombatEngine (pooled ATK, lethal-first onto the first-declared attacker, Overcrush leftover); recheck it if lane combat changes.

## 2026-10-19 - Champions in custom teams, custom teams online

User: build a team from a Champion, and start an online game with a custom team. "For now, we can let them build any champion they want, except that the Basic Action they pick must be the same energy as the Champion."

- `CustomV2TeamRequest.ChampionId` (optional). The engine already handled a Champion with custom dice (GameSetup reads CustomCardDiceCounts/CustomBasicDicePool before the Champion's own pool), so the server change is validation: an unknown Champion, or a Basic Action whose die energy (`V2GamesController.BasicActionEnergy`, the same reading as the DTO's DieEnergyType) isn't the Champion's, is a 400. No other limits - any cards, any Tardigrade mix.
- Online: `POST open` and `POST {id}/join` take `{championId}` or `{customTeam}`. The lobby keeps the host's team and a `HostLabel` ("Wolf", "Wolf - custom team", "a custom team") for the waiting and invite screens. A bad team on Join is refused and the lobby stays open. The invited player can use the custom team they staged from the Team Builder.
- Team Builder: a Champion row (None + the four) above the Tardigrades, saved and in the share link (`&champion=`). With a Champion, off-energy Basic Actions can't be added, and one already on the team is flagged and blocks Play. Picking a Champion moves an all-one-type Tardigrade mix to its energy; a hand-made mix is left alone.
- Records/replay: a seat with CardDiceCounts is a custom team whether or not it has a ChampionId.
- Starter rosters: finishing a game with a Champion custom team still adds that Champion's starter cards (the seat has the Champion). Left as is - it's no different from playing the preset once.

## 2026-10-19 - Installable as an app (PWA)

User: make a true mobile version - start with a PWA, so it can at least be installed on their own iPhone and tested from there (the App Store's $99/year can wait).

- `web/public/manifest.webmanifest`: "Dice Kingdom", opens `/dice-kingdom/mobile` full-screen (standalone, portrait), scope `/` so the Team Builder, How to Play and Account pages stay inside the app. `index.html` links it and adds the iOS bits (apple-touch-icon, apple-mobile-web-app-title) and a light/dark theme-color.
- Icon: `web/icons/app-icon.svg` (a die under a crown on Claw orange, full-bleed so it doubles as Android's maskable icon); `web/icons/render-icons.cjs` renders the three PNGs in `web/public`. Re-run it after editing the SVG.
- No service worker on purpose: every launch loads the live site, so a deploy is never stuck behind a cached copy, and nothing works offline anyway (every move is an API call). iOS doesn't need one to install, and Chrome reports the manifest installable without one.
- The invite screen gets a Share button wherever the browser has `navigator.share` (phones) - the installed app has no address bar to copy from.
- An installed iOS app has its own storage, separate from Safari: it starts as a new anonymous player. Use a link code from the Account page to move it onto your account. Invite links tapped in Messages open in Safari, not the app (iOS doesn't hand links to installed web apps).

## 2026-10-19 - How to Play: a bar that stays put

User, from the installed app: on How to Play "it's easy to get lost. You have to scroll all the way to the top for any navigations or to get back to the main menu." The app has no browser back button, so the page's own top line was the only way out.

- The top line is now a sticky bar: "← Dice Kingdom" (same `backPath()`), a Contents select (Top + every section; a native picker on phones) and the theme toggle. Sections have `scroll-margin-top` so a jump lands below the bar. The chip contents list at the top stays.

## 2026-10-20 - Dice Masters imports, batch 1: 22 cards

User: "make our way through the Dice Masters cards and pull in the ones that can most easily be implemented. That doesn't mean they have to match exactly ... if we simplify many of them, they can likely fit within the existing engine." Must-haves, "probably at higher rarities because my family thinks they are cooler": Koala, Platypus, Manatee, Red Panda, Pistol Shrimp, Snow Leopard, Bearded Dragon. One printing per Dice Masters character for now.

Where we were: 132 cards in the builder, 88 playable (51 native, 37 imports) and 44 imports registered but not finished (mostly DPS). Now 154 / 110.

- `scripts/dk_import_candidates.py` ranks every Dice Masters character not yet used (697 of 741) by its easiest printing: no text, keywords the engine runs, short common patterns; mechanics Dice Kingdom has no equivalent for (affiliations, other named characters, counters, tokens, Regenerate/Swarm/Call Out/Corrupt/Retaliation...) push it down. A screen for choosing, not a decision. Roughly 250 vanilla and 30 keyword-only printings are left - plenty, but vanilla is dull, so batches should mix in short abilities.
- `V2/Data/KingdomImports.cs`, one file per batch's worth of cards, registered in `TeamBuilderCatalog`. Stats, costs and die limits are the printing's; rarity is the printed one except the user's seven.
- The seven (energy from what the ability does, as with the natives):
  - Pistol Shrimp (Claw, Rare) - Banshee XFC003: On Field, 1 damage to each opposing creature. The snap's shockwave, Banshee's scream.
  - Snow Leopard (Claw, Super Rare) - Frost Giant BFF033: can only be blocked by two or more (CombatRule MinBlockers, already lane-aware).
  - Red Panda (Eye, Rare) - Namorita CW054: On Block, an attacker gets -2 ATK (rearing up to look bigger). Dropped "non-Shield".
  - Koala (Shell, Rare) - Captain America AI013: your Tardigrades get +2 DEF (the joeys).
  - Manatee (Shell, Rare) - Power Girl HQ019: On Field, gain 1 life per opposing non-Tardigrade creature.
  - Platypus (Eye, Super Rare) - Negative Man DOOM017: Deadly and Fast. The printing's Fast is burst-only and the sheet doesn't say which faces burst, so it's always on - watch it.
  - Bearded Dragon (Wing, Rare) - Superman SWW020: +1/+1 for each different energy type in your Reserve Pool (basking). New `CountUnit.EnergyTypes`; Wild doesn't count.
- The other fifteen: Box Jellyfish (Deadly), Raccoon (Infiltrate), Praying Mantis (Fast), Polar Bear (Overcrush), Cassowary (Intimidate), Skunk (Range), Emperor Penguin (Tag Out - the huddle), Raven (Attune), Chipmunk (draw to Prep), Hare (draw and roll), Swordfish (On Attack -2 ATK to an opposing creature, +2 to itself; source could target any creature), Cone Snail (On Field KO cost 4 or less), Crocodile (On Field KO a level 1), Bull Shark (On Attack +2 ATK; dropped "must attack each turn" - no continuous must-attack rule exists), Bottlenose Dolphin (On Attack other attackers +1 ATK).
- Pistol Shrimp was already the name on DPS116 (Jubilee "Fireworks", unfinished). It's Firefly Squid now - glowing spots for fireworks.
- Icons: 22 new silhouettes. `silhouette()` takes an optional second path cut out through a mask, for shapes whose parts overlap (Praying Mantis, Cassowary) - even-odd punched holes where they crossed.
- Card sweep (100 games a matchup, one standard error ~3.5 points): nothing overpowered. Top: Polar Bear +7.4 (replacing Silverback), Raccoon +4.0; Platypus -1.8. Bottom, mostly the slot: Swordfish -22.9 and Bearded Dragon -17.6 (both in for Phoenix), Crocodile -13.5 (for Wolverine) - worth a look if they feel weak in play.
- The sweep found Snow Leopard games erroring (116): neither the bot nor the must-block rule knew about MinBlockers, which no Dice Kingdom card had used. `CombatEngine.MinBlockers(die)` now says how many a lane needs; the bot sends that many of its best blockers or leaves the lane alone; a forced blocker (Hermit Crab) is excused from a lane it can't legally join by itself; and the refusal names the card ("Snow Leopard can only be blocked by 2 or more creatures - put more in its lane, or none.") instead of a die id. Re-sweep: 0 errors.

## 2026-10-20 - Thirteen more Basic Actions

User: "Can we add another bunch of Basic Action cards?" Before: the four Champions' own plus Thorn Shot (Claw), Spring Emergence and Foraging (Wing), and Distraction (Shell, no longer a Champion's) - Eye had only Mutation. Now three or four more per energy, so a Champion custom team has a real choice. Same rules as the character imports: a Dice Masters Basic Action name not used yet, text the engine already runs, simplified where noted (errata notes on the card, the other contributor's convention). Shared dice, so not in packs (since changed: one per pack, below). Named for an animal behaviour; plant icons like the other Basic Actions.

| Energy | Name | From | Does |
|---|---|---|---|
| Claw | Pounce | Surprise Attack IG014 | 1 damage to a creature; 2 on a burst face |
| Claw | Gore | Excessive Force JUS067 | 6 damage to a creature. Global: Claw, +1 ATK |
| Claw | Frenzy | Hulk Out AOU029 | A creature gains Overcrush; burst: +1 ATK too |
| Shell | Circle Up | Tactical Cover TMNT057 | Your creatures +2 DEF; burst: one gets +3 more. Global: Shell, +1 DEF |
| Shell | Grooming | Blessing BFF129 | Your creatures +1/+1; double burst: two get another +1/+1 |
| Shell | Hibernation | Released from the Ice THOR009 | Prep a die from your Used Pile |
| Wing | Nest Egg | Nasty Plot AOU031 | Draw 2 dice into your Prep Area |
| Wing | Take Flight | Dimension Door SWW025 | One of your creatures can't be blocked this turn |
| Wing | Dive | Upgrade - Unibeam IMW034 | One of yours +2 ATK; a Wing creature also gains Fast |
| Eye | Snare | Too Big to Fly SKC014 | KO a creature with 5+ ATK. Global: Eye, +1 ATK |
| Eye | Stare Down | Kryptonite Threat WF029 | An opposing creature can't block; burst: draw a die into Prep |
| Eye | Dazzle | The Beyonder MSW012 | Reroll up to 2 opposing creatures, gain 1 life (source: any two) |
| Eye | Scatter | Banishment FUS025 | Move a die from their Prep Area to their Used Pile |

Also: errata notes on the simplified character imports (Red Panda, Platypus, Swordfish, Bull Shark), and the card reference has an "Other Basic Actions" table - the ones no Champion brings weren't listed anywhere.

Sweep (100 games per matchup, SE ~3.5; each card swapped in for one host Champion's own Basic Action): 0 errors, nothing at +10. Best: Frenzy +8.4, Pounce +8.0, Gore +6.9 (all replacing Wolf's Anger Issues - cheap Claw removal/pump on an aggro team), Gore +5.9 on Armadillo. Worst: Gore on Owl -11.9, and most cards replacing Eagle's Resurrection lose 6-10 (Resurrection is strong there). The 4-cost cards (Snare, Take Flight, Stare Down, Dazzle, Nest Egg) get bought rarely by the bot (~0.2/game) and land within +-7; that is the bot under-valuing them as much as weakness. No changes.

## 2026-10-20 - A Basic Action in every pack

User: "We should include a Basic Action in each pack. They won't have any rarities, they'd just be more like Energy cards in Pokemon."

- Packs are now six dice: the five rarity slots as before, then one Basic Action picked uniformly from every playable one (`DiceKingdomPacks.BasicActions`, 21 today - the Champions' own included). Price unchanged at 10 coins. Basic Actions stay out of `Rarities`, so they can't be traded in; the API labels them `"Basic"` (`DiceKingdomPacks.RarityLabel`).
- Packs page: the sixth card reads "Basic Action" in a bark-brown frame (the plant icons), the pack row is six wide on desktop (two rows of three on a phone), and the collection has a "Basic Action" tier with pips up to its 3-die limit.
- Owning Basic Actions doesn't gate anything yet, same as Characters - team building still allows any card. A starter roster still adds only its Characters, not the Champion's Basic Action; easy to add if wanted (would need a backfill for existing starters).

## 2026-10-25 - Set 1

User: "Maybe this is a good spot to group these all together as 'Set 1'?" Chose a **locked** set named plainly "Set 1".

- `V2/Data/DiceKingdomSets.cs`: Set 1 is the 123 cards playable today - 101 Characters (the four starter rosters included), Abundant Waters, 21 Basic Actions - listed by id, not derived, so a new card can't drift in. `SetOf(id)` is null for Champions, Tardigrades and unfinished cards.
- New cards go in the next set. `DiceKingdomSetsTests` fails on any collectible card (in `Rarities` or a Basic Action) that's in no set, with a message saying to add it to the next set, not Set 1 - so the first new import after today is the moment to add "Set 2" there.
- Packs open from `DiceKingdomSets.Current` (Set 1): every slot, Basic Action included, draws only from that set. Trade-ins still draw from every set - revisit once Set 2 exists (likely: trade within a set).
- API: cards carry `KingdomSet` (not `Set`, which is the Dice Masters source set); the collection carries `PackSet`. Packs page: "Open a Set 1 pack", and the collection is grouped by set, each with its rarity tiers and an owned count.

## 2026-10-26 - Sound, and a packs polish pass

User asked how to give the game more of a "game" feel; agreed plan: sound first, card frames/foil, then an art-style test, 3D dice later. On sound: "I typically play muted, but it's good to have the option - as long as it can be readily muted."

- `web/src/dicekingdom/sound.ts`: Web Audio, files in `public/dice-kingdom/sounds` (Kenney CC0 packs, 33 small MP3s, ~216 KB; CREDITS.txt). Events: roll / single re-roll (played by `useDiceRoll.launch`, with the tumble), and from state diffs (`gameSounds`, both boards via `useGameSounds`): buy, spend, field, attack, block, KO, life loss, your turn (online seat only), win/lose. Each sound at most once per change; variants picked at random. Picked by name and length without listening - swap files in the `SOUNDS` table if any sound wrong.
- Mute: a "Sound" switch in the ☰ menu (both boards) and a Sound on/off pill on the Packs page; remembered per device (`localStorage dk-sound`). On by default; nothing plays before a first tap anyway.
- Packs: open sound, a short sealed wobble, card-flip per card, a jingle for a Rare or Super Rare; the rare slot now turns over last (after the Basic Action). Art sits on an energy-coloured plate (pack cards and collection), Rares get a light foil sweep, Super Rares a rainbow one (also on owned Super Rares in the collection). Pack cards a touch taller so two-line names fit.

## 2026-10-26 - Art test (/dice-kingdom/art-test)

The second step of the "game feel" plan: candidate art styles side by side, shown in the real pack card, a full-art card mock, the collection tile and the die tile, for Koala, Hummingbird and Snow Leopard. Unlinked page; delete it (ArtTestPage.tsx, its CSS block, public/dice-kingdom/art-test) once a style is picked.

- Styles: today's silhouettes; photo cutout (CC0 photo, background removed, sticker outline); auto-stylized (the cutout flattened to a few colours); vintage naturalist painting (public-domain plates: Lewin's koala, Haeckel's hummingbirds, a Meyers engraving), cut out. Plus the family drawings already in the game (Barn Swallow duck, Wolf Champion).
- `tools/art/stylize.py` makes the cutouts (rembg + Pillow, in ~/.devtools/imgtools): `-cut`, `-flat`, `-tint`. Sources and licences in public/dice-kingdom/art-test/CREDITS.txt.
- Findings while making it: (1) automatic flattening looks blotchy and loses faces - not a route to 125 good cards; (2) cutouts depend heavily on the source photo (busy backgrounds, feeders and branches confuse the cutout), so each animal needs a hand-picked clean photo; (3) at today's pack-card and die sizes any detailed art barely reads - real art wants a full-art card layout, and dice probably keep simple silhouettes whatever the cards use; (4) public-domain naturalist plates are a genuinely nice direction for the family favourites but don't cover every animal in one consistent hand.
- Not in the test: AI illustrations in one fixed style (needs the user to generate them; the page takes any image per animal).

## 2026-10-27 - Art test, round 2: whole pictures

User on round 1: "I'm not sure about any of the art options yet... the stylized photos could work if we didn't crop and kept the whole picture, but I think it would also need to be a bit more colorful. The vintage painting could also work if we either didn't crop or did something more interesting with the background."

- Round 2 sits at the top of /dice-kingdom/art-test, above round 1: painted photo (whole picture), vintage painting (whole picture), vintage painting cut out on a sunburst in the energy colour, and the same on a watercolour wash. The full-art card shows the whole picture; the round plates and dice use a tighter crop of the same art (`-icon`), filling the plate edge to edge.
- `tools/art/scene.py` (OpenCV added to ~/.devtools/imgtools): `paint` (edge-preserving stylization, vibrance, a gentle warm/cool grade), `plate` (as is; `--hand-colour` washes colour into a black-and-white engraving), `backdrop` (rembg cut-out, `--erase` polygons for neighbouring animals, specks dropped, on `rays` or `wash`). Writes WebP (the 24 images are ~1 MB).
- Notes: the hummingbird photo is the weakest source (motion blur, a feeder), so its painted version is mostly orange wood; the Meyers snow leopard is a black-and-white engraving, so it stays grey on the coloured backgrounds; Haeckel's plate crowds birds together, so its cut-out lost part of a wing to the clean-up.

## 2026-10-27 - Card paintings (vintage style chosen)

User: "Let's go with the vintage painting for now, but for the die icon I think the silhouette still works best. Anywhere we expand to see the bigger picture we can use the vintage painting, but the dice on the field and attack zones and such should just get the outline."

- `web/src/dicekingdom/cardArt.tsx`: card id -> painting (`public/dice-kingdom/art/<slug>.webp`, the whole picture at 480x544, plus `<slug>-icon.webp`, a 256 square crop). `Painting` renders it, or nothing when a card has none yet; every spot falls back to the silhouette.
- Paintings show in the bigger views: the desktop card inspector (a banner across the top), the mobile inspect panel (a 58px thumbnail instead of the glyph), the mobile Full Roster sheet (40px thumbnails), and the Packs page (pack reveal plates, collection plates, and the picked card's detail). Dice, roster chips, the buy row, piles, lanes and the team builder lists keep the silhouettes (CHARACTER_ICONS).
- Sourcing: `tools/art/find_paintings.py` searches Wikimedia Commons for public-domain/CC0 illustrations of an animal and writes a numbered contact sheet to pick from; `tools/art/scene.py plate` frames the pick. Credits in `public/dice-kingdom/art/CREDITS.txt`. Commons' free-text search is noisy (it found tanks for "Wolverine"), so searching by Latin name and by artist (Audubon, Gould, Wolf, Keulemans, Haeckel, Brehm) works better.
- Same day: 66 more paintings, so 69 of the 101 characters have one (`cardArt.tsx`'s map; credits per file in `public/dice-kingdom/art/CREDITS.txt`, mostly the University of Amsterdam's Iconographia Zoologica, Buffon/Martinet plates, Audubon, Gould, Allen & Ginter cards, Haeckel). Picked by eye from `find_paintings.py` contact sheets; `scene.py plate` now frames a plate by itself when `--frame` is left out (the cut-out model finds the biggest animal) and has `--contain` for long animals. Barn Swallow keeps the family duck drawing on purpose.
- Still silhouette-only (no usable public-domain painting found by search): Orca, Silverback, Army Ant, Queen Termite, Bombardier Beetle, Meerkat, Phoenix, Firefly, Magpie, Elephant, Chameleon, Kangaroo Rat, Saiga, Planarian, Hercules Beetle, Fire Ant, Velvet Worm, Orchid Mantis, Bowerbird, Pistol Shrimp, Manatee, Bearded Dragon, Raccoon, Skunk, Raven, Hare, Swordfish, Crocodile, Bull Shark, Bottlenose Dolphin, Leech, Barn Swallow (drawing). Some stand-ins to know about: Komodo Dragon is a monitor-lizard plate, Monarch is a plate of Danaus butterflies, Pufferfish is a boxfish, Harris's Hawk a generic hawk plate, Emperor Penguin a king penguin, Giant Centipede a Japanese woodblock print of the legendary centipede, and Frilled Lizard Haeckel's whole lizard plate.
- Second pass, after the user suggested swapping the silhouette-only animals out of Set 1 for ones with paintings ("Then we can find a different aesthetic for Set 2"): hand-written Commons queries (artist + name, e.g. "raccoon Audubon quadrupeds", "phoenix Aberdeen bestiary") found 12 of them, so 81 of 101 now have a painting - Raven (Naumann-style plate), Magpie (Audubon), Elephant (Kuhnert), Silverback (Handbook to the Primates), Hare, Raccoon, Skunk and Kangaroo Rat (Audubon's Viviparous Quadrupeds; cropped above the scanner's colour bar), Meerkat (Iconographia Zoologica watercolour), Phoenix (Aberdeen Bestiary), Hercules Beetle (Drury 1777), Bull Shark (Rijksmuseum print). The starter-roster cards are all covered now except Queen Termite.
- Still silhouette-only (20): Orca, Crocodile, Bottlenose Dolphin, Swordfish, Manatee, Chameleon, Bearded Dragon, Pistol Shrimp, Bowerbird, Saiga, Firefly, Army Ant, Fire Ant, Queen Termite, Bombardier Beetle, Velvet Worm, Planarian, Orchid Mantis, Leech, plus Barn Swallow (drawing). Weak black-and-white candidates exist for Manatee, Swordfish, Dolphin, Velvet Worm and Chameleon (usable with `--hand-colour`); the rest found nothing. The swap is waiting on the user (three of these are family favourites and Queen Termite is in the Great Horned Owl starter roster).
- Family photos (user: "it's quite possible I have a bearded dragon, plenty of animals from our honeymoon in australia, and we're going to Florida in a couple of months and will definitely take a picture of a manatee"): `tools/art/find_animal_photos.py PHOTOS_DIR OUT_DIR [--only ...] [--copy]` scores every photo with OpenCLIP (ViT-B-32, zero-shot, CPU) against ~330 animal names (every Dice Kingdom animal, Australian and Florida wildlife, pets and farm animals) and ~25 not-an-animal scenes (people, landscapes, screenshots, toys, statues, paintings), and writes animals.csv plus a contact sheet per animal; image and label vectors are cached so re-runs are quick. Tested here on Pets.zip plus CC0 photos and screenshots: all 63 pet photos found (60 corgi, and 2 cats in the zip that really are cats), every koala, hummingbird and snow leopard photo found, screenshots and the old paintings correctly left out. Decision with the user: Manatee, Pistol Shrimp and Bearded Dragon stay in Set 1 for family photos or drawings; Queen Termite stays (starter roster) on its silhouette; the other silhouette-only animals move to Set 2 and get painted replacements.

## 2026-10-27 - Painted swaps: twelve Set 1 animals out, twelve painted ones in

User: "Perhaps for those 31, we could source other animals that we can find paintings for, find a card to build for them, and swap them into Set 1? Then we can find a different aesthetic for Set 2." A second sourcing pass found paintings for 12 of the 31 first, and the user agreed to keep Manatee, Pistol Shrimp and Bearded Dragon (family favourites - family photos or drawings later) and Queen Termite (Great Horned Owl starter) in Set 1, and to hold Crocodile, Bottlenose Dolphin and Bowerbird for the user's own photos (`tools/art/find_animal_photos.py`). The other twelve swapped:

| Out (now Set 2) | In | Energy, rarity | Card (source, simplified) |
|---|---|---|---|
| Orca | Tasmanian Devil | Claw, Rare | DPS027 Dark Phoenix: On Field, KO target creature |
| Army Ant | Lionfish | Claw, Rare | DPS086 Phoenix: On Attack, 3 damage to target creature |
| Fire Ant | Wasp | Claw, Common | DPS139 Corsair: Deadly |
| Swordfish | Caracal | Wing, Rare | DPS056 Wolverine: Fast (source: free to field) |
| Firefly | Nutcracker | Wing, Common | DPS047 Professor X: On Field, Prep a die |
| Chameleon | Cuckoo | Eye, Rare | DPS072 Gambit: On Field, reroll every opposing creature, energy results to the Used Pile |
| Velvet Worm | King Cobra | Eye, Uncommon | DPS095 Vulcan: ignore the abilities of creatures blocking or blocked by it |
| Orchid Mantis | Peacock | Eye, Common | CW056 Punisher (new import): Intimidate |
| Saiga | Giant Tortoise | Shell, Rare | DPS063 Colossus: damage to your creatures is 1 less |
| Bombardier Beetle | Horseshoe Crab | Shell, Uncommon | DPS019 Bishop: can't be targeted by opposing action dice or Globals |
| Planarian | Starfish | Shell, Uncommon | DPS152 Wolverine: Global, Pay Shell once per turn, Prep a die |
| Leech | Beaver | Shell, Rare | AOU136 Groot (new import): your other creatures get +3D |

- Ten of the twelve were already named Dice Kingdom animals on unbuilt DPS cards (with silhouettes drawn), so "find a card to build" meant finishing those: each is simplified to what the engine runs, with the dropped clauses in its ErrataNotes. Peacock and Beaver are fresh imports (KingdomImports.cs, new silhouettes in icons.tsx).
- Each takes the energy and rarity of the card it replaced, so Set 1 stays 101 Characters with the same per-energy and per-rarity counts; DiceKingdomPacks.Rarities is now 48 C / 29 U / 29 R / 8 SR because the twelve outgoing cards keep theirs in Set 2.
- `DiceKingdomSets`: Set 2 exists, holding the twelve. Packs still open from Set 1 only; anyone who owns an outgoing die keeps it. Catalog: 135 playable, 34 incomplete.
- Two first drafts didn't survive the tests: Caracal as "free to field" (a card's own CostModifier only applies once it's active, so it never fired - Fast instead) and Horseshoe Crab as untargetable by any opposing ability (TargetingProtection covers action dice and Global Abilities only - the text now says so). PaintedSwapCardsTests runs each card through the real firing paths.
- Paintings: Allen & Ginter card (Tasmanian Devil), FMIB sepia plate (Lionfish), Saunders' Hymenoptera (Wasp), Catton's Persian Lynx 1788 (Caracal), Gould (Nutcracker), a coloured Cuculus plate (Cuckoo), Iconographia Zoologica (King Cobra, hand-coloured; Horseshoe Crab), Rijksmuseum art nouveau "Pauw met kippen" (Peacock), Lydekker's Galápagos engraving (Giant Tortoise, hand-coloured), Haeckel's Asteridea (Starfish), Audubon (Beaver). 93 of the 101 Set 1 characters now have a painting; the rest are Manatee, Pistol Shrimp, Bearded Dragon, Queen Termite, Crocodile, Bottlenose Dolphin, Bowerbird and Barn Swallow (drawing).
- Power screen (`SIM_GAMES=60 SIM_SWEEP=<the twelve>`, one standard error ~4.6 points): nothing past the +10 worth-a-look line. Highest King Cobra +6.8 and Cuckoo +2.7 (Owl, for Hyena); lowest Starfish -5.7 and Nutcracker -9.4 (a 5-cost 1-ATK die whose only job is the Prep - weak, not broken; a candidate for a cost cut later).

## 2026-10-28 - Full-art cards

User: "Can we make the cards on the collection page 'full size' so that you
can actually see the art? And when you tap on a card in the roster? And in
the pack opening screen. Basically, those cards should be like the bigger
ones in your original examples, where the full art is there."

- `FullArtCard.tsx`: the art test's full-art card made real - name and cost
  on top, the whole painting in the art window, rarity and a footer slot
  (pips, "New!") below. No painting yet: the silhouette on its energy plate.
- Pack reveal: the flip's front is now a full-art card, 3 across (2 on a
  phone) instead of 6 small tiles; Rares and Super Rares keep the foil.
- Collection: a grid of full-art cards (about 130px wide; 2 across on a
  phone). Missing cards are faded and grey. A tap opens a close-up over the
  page (large card with ability text and levels; Esc, backdrop or Close),
  replacing the detail panel that used to land below the whole collection.
- In game: a roster card's desktop popover shows the whole painting
  uncropped (and opens upward from your own roster so it stays on screen);
  on the phone, a roster card or pile die shows the whole painting across
  the top of the inspect panel. Dice in play keep the small crop and the
  silhouettes, per the 2026-10-27 rule.
- Checked in headless Chromium (~/.devtools/playwright/full-art-check.js,
  full-art-mobile.js): desktop and Pixel 7 Packs page, close-up, desktop
  roster popover, phone roster tap; no page errors.
- Same day, user: "let's try it with smaller cards and see if the art still
  comes through. Also, I'd make a bigger distinction between owned cards and
  unowned cards ... may just use the outline for cards you don't have yet."
  Collection cards now about 96px (3 across on a phone, about 6 on a
  computer) with tighter type; a long single-word name (Hippopotamus,
  Deathstalker) gets smaller type instead of splitting mid-word. A card you
  don't own shows its outline (greyed, dashed border) in the grid and its
  close-up; owned cards show the painting. The pack reveal stays at 3 across.

## 2026-10-28 - 3D dice

The last step of the 2026-10-26 game-feel plan ("make the dice the star"),
picked up once the card look was settled. User: "let's move on to the 3D
dice rolling".

- A roll is thrown across the whole screen as real 3D dice (three.js), which
  bounce off the screen edges, settle, and then fly into their tiles (tray,
  Reserve Pool). Each tile waits empty (DieCube's new "away" spin) until its
  die lands on it showing the same face. A tap anywhere skips straight to
  the fly-in. Your dice come from the bottom edge, the opponent's from the top.
- The server has already rolled, so the throw is staged: `dice3d/simulate.ts`
  (cannon-es physics, pure, Node-testable) runs the whole throw to rest
  first (about 1.1s typical, capped at 1.8s), then `dice3d/roll3d.ts` paints
  the rolled face on whichever side ended up on top and plays the recording
  back. Every side shows its real face (`dice3d/faces.ts` draws them like
  DieCube's front: silhouette, cost/attack/defense, energy pips), since you
  watch them tumble past - the CSS cube's other sides were blank filler.
- Loaded on demand (`dice3dSetting.ts`): three.js + physics are a separate
  ~160 KB gzipped chunk fetched in the background when a board opens, so
  the first page load is unchanged. Until it has loaded, or with "3D dice"
  switched off in the ☰ menu (per device, on by default), under
  prefers-reduced-motion, or without WebGL, rolls keep the CSS tumble.
- dieFlights.ts leaves thrown dice alone (`thrownDice`), so the 2D
  Prep-to-Reserve flight doesn't also play.
- Checked: tests/dice3dSimulate.test.cjs (settles on screen within the cap,
  the reported top face is the one facing up, deterministic per seed);
  ~/.devtools/playwright/dice3d-check.js films a roll on the phone and
  desktop boards on Playwright's fake clock (software WebGL is too slow to
  film in real time) - the dice land showing the same faces as their tiles.

## 2026-10-31 - Boss battles (infrastructure, sample bosses)

User: "teams that I would provide, configure a specific bot style for, and
then the player could progress through increasingly difficult teams,
gaining points for defeating them as well as possible rare cards. I'm
thinking I would just provide some Team Builder links for each team." The
real teams come later; this is the plumbing, with three SAMPLE bosses on
the starter rosters so it can be played end to end.

- **Data: `V2/Data/DiceKingdomBosses.cs`.** `Ladder` is in order. A boss
  is a Team Builder share link pasted as is (`ParseTeamLink` reads only the
  query: `cards=`, `tardigrades=` - default 8 Claw, as in the builder -
  and `champion=`), a `Style` (a `BotPersona`; `BotStyles.Balanced`,
  `Aggressive` (Aggression 2, chumps only big hits), `Cautious`
  (Aggression 0, blocks early), each open to `with { RushCardId = ... }`
  and the other knobs), and rewards: `FirstWin`, and `Rematch` (null =
  nothing). A reward is Points, Coins and Drops; a drop is a chance at one
  die of a named card or of a random card of a rarity (current set,
  preferring cards the player has fewer than 4 of, like trade-ins).
  `BossBattleTests` builds every boss's team, so a bad link fails the build.
- **Ladder rule:** the first boss is open; beating one opens the next. The
  server refuses a locked boss.
- **Game:** `POST /api/v2/games` with `bossId` (and player one's Champion
  or custom team). The boss is teamB under its own name, the computer's
  seat from creation (`V2GameSession.BossId`, `BotSeats`); bot-decision
  plays it with the boss's Style. In a boss battle nothing else becomes a
  bot seat, so asking the bot about your own seat doesn't void the result.
  Records carry `BossId`.
- **Progress:** `PlayerAccount.Bosses` (points, per-boss wins/losses). A
  finished boss battle is settled once (`PlayedGame.BossResult`: what it
  paid) when the result is recorded; `PlayedGame.Mode` is "boss". Linking
  devices adds both ladders but keeps one first-win payout per boss.
- **Pages:** `/dice-kingdom/bosses` (BossesPage.tsx; linked from the
  "Playing as" line on both start screens): points, each boss with its
  team, style, status and reward, Challenge -> pick a Champion (or the
  custom team staged from the Team Builder) -> the ordinary game screen
  via `?resume=`. The game-over box shows what the battle paid and a way
  back to the ladder. The opponent's badge reads "Wolf Cub · Wolf".
- **The server plays the boss** (same day, user: "I'd feel better with
  the full server version") - see the next entry.
- UI check: `~/.devtools/playwright/boss-check.js`.

### The server plays the boss (2026-10-31)

At first the browser held both seats, as in any vs-computer game, so a
player could have played the boss badly for its reward. Now:

- **The boss's seat token never leaves the server.** Create returns only
  the player's seat, and the account's game list has no token for it.
- **`BossTurns.Step`** makes one boss move per GET of the game - the
  browser's 2-second check-in - and only once `V2GameStore.BossPace` (1 s)
  has passed since the last move, so the turn plays out at a pace the
  player can follow and the page animates it like an online opponent's.
  No background timer: Cloud Run only gives the server CPU while it's
  answering a request, and nobody needs a boss to move in a closed tab
  (it waits until the game is opened again).
- Each move is carried out by calling the **same V2GamesController
  method** a browser's request would (as GameReplayer does), with the
  boss's token, then recorded - so the rules, accounts and recording are
  identical, and a boss game replays exactly (GameRecordingTests plays a
  whole one over HTTP and replays it). A refused move rules that die out
  for the turn, as the browser did, else falls back to an empty
  declaration or a pass; a refused boss move never fails the player's GET.
- **One action at a time per game:** `V2GameSession.Gate`, taken in the
  controller's action filter around every action on a game. It hadn't
  been needed while one browser made every move in turn.
- `V2GameStateDto.ServerSeatId` tells the page which seat the server
  plays; both pages' computer-turn loops leave that seat alone.
- UI check: `~/.devtools/playwright/boss-server-check.js` - the page open
  is the only thing stepping the boss (the script never GETs the game).

## 2026-10-31 - Family photos as "full art" (decision, nothing built yet)

User: "I'll probably just find interesting pictures from our photos, post
them in here, and then we can swap animals if necessary. Probably make all
these super rare, it'll be our version of 'full art'." Asked whether that
meant a second, Super Rare printing of the same card (the usual card-game
meaning) or the card itself becoming Super Rare with the photo: **the card
itself** (user's pick). So when a family photo is slotted in:

- The photo becomes that card's art (the painting's place, same
  `tools/art/scene.py` treatment and `cardArt.tsx` line), and the card's
  rarity becomes **Super Rare** in `DiceKingdomPacks.Rarities`.
- If a photo shows an animal with no card, a card may be swapped to that
  animal (same energy/slot), as with the painted swaps.
- Applies to Set 1 too, although Set 1 is locked: a rarity change shifts
  that set's pack odds (one more Super Rare thins the 5% slot across more
  cards; the card leaves its old rarity's pool). Known and accepted.
- Likely first candidates: the six Set 1 animals waiting on family photos
  (Manatee, Pistol Shrimp, Bearded Dragon, Crocodile, Bottlenose Dolphin,
  Bowerbird). Rarity-isn't-power still holds: a Super Rare photo card
  keeps its ability.
- Not until the user posts a photo and okays the swap (matching a picture
  isn't a green light to ship).

## 2026-10-31 - Set 1's Super Rares are its family-photo cards

User: "For Set 1, let's have 8 total Super Rares. These will be the ones
with photos instead of vintage art. If we already have a Super Rare with
vintage art, swap it for a lower rarity one that is missing it. Keeping
the existing animals isn't important - we aren't going to get a family
photo of a pistol shrimp. For Set 1, the special family connection will be
because it will come from our photos. We can save other more exotic
favorites for future set Super Rares."

Set 1 had exactly 8 unpainted cards and 8 (painted) Super Rares, so the
rarities traded places (counts unchanged: 48 C / 29 U / 29 R / 8 SR):

- **Super Rare - photo slots:** Manatee, Pistol Shrimp, Bearded Dragon,
  Crocodile, Bottlenose Dolphin, Bowerbird, Queen Termite, Barn Swallow.
  These are slots for whatever the photos show: a card's animal is
  expected to change to match its photo (its ability stays).
- **Down from Super Rare** (user approved the split): Rare - Platypus,
  Snow Leopard, Komodo Dragon; Uncommon - Silverback, Phoenix, Basilisk
  (the Wolf, Golden Eagle and Owl starter power cards, so every starter
  is now Common/Uncommon/Rare only); Common - Bison, Wombat.
- **Starter rosters:** a Super Rare on a starter would be given away (4
  dice to anyone finishing one game with that Champion), so the two photo
  slots that were starter cards left their rosters (user's pick):
  Golden Eagle Barn Swallow -> **Chipmunk** (Wing 3, On Field: draw a die
  into Prep - Barn Swallow's Awaken draw, nearly), Owl Queen Termite ->
  **Horseshoe Crab** (Shell 4, near-identical stats; nothing else has
  Queen Termite's +1 ATK, and its DieLimit is 3, so the Owl starter is 31
  dice). Simulator, powers on, 400 games a matchup (SE ~2.5): Owl moves
  under a point except vs Golden Eagle (32.8 -> 28.6 with both swaps);
  Golden Eagle +4 vs Wolf and vs Armadillo. Prairie Dog for Queen Termite
  was worse for Owl (-5 vs Eagle). The sample Owl boss follows its roster.
- Players who already collected the Owl or Golden Eagle starter keep
  their 4 Queen Termite / Barn Swallow dice (now Super Rares) and don't
  get Horseshoe Crab or Chipmunk - a starter is granted once.
- `GameRecordingTests`' boss replay now stops after ten boss turns: the
  cautious sample boss can stall a game for 50+ turns.

## 2026-11-01 - The eight family-photo Super Rares

The user sent 20 family photos ("see what we can do with these") and
approved this mapping: each Set 1 photo slot keeps its card (energy, cost,
ability); six change animal to fit a photo.

| Card id | Was | Now (photo) | Why it fits |
|---|---|---|---|
| HQ019 | Manatee | Manatee | same animal (see below) |
| SWW020 | Bearded Dragon | Bearded Dragon | same animal |
| TOA086 | Crocodile | Alligator | ambush predator, KO a level 1 |
| XFC003 | Pistol Shrimp | Kangaroo | a boxer: 1 damage to each opposing character |
| DK-SHELL-06 | Queen Termite | Alpaca | herd guardian: your creatures +1 ATK |
| CW042 | Bottlenose Dolphin | Quokka | "happiest animal" cheering: other attackers +1 ATK |
| XFO016 | Bowerbird | Dragonfly | a flier (Wing), Energize |
| DK-WING-02 | Barn Swallow | Sloth | Awaken, for an animal that sleeps all day |

- **Art:** real photos, not painted (`tools/art/scene.py photo`, new):
  crop, levels and a little colour; `--strength`/`--balance` for the
  aquarium shot's blue cast. People cropped out (user: "at least faces");
  hands stay (the bearded dragon and alligator are being held). Credits in
  `art/CREDITS.txt`. The family duck drawing (Barn Swallow's icon) is no
  longer used; its file stays in `assets/`.
- **Dice silhouettes:** Kangaroo, Alpaca, Quokka and Sloth hand-drawn side
  profiles; Dragonfly traced from its photo (`scene.py trace`, new - mask
  outlines of animals facing the camera came out as blobs, so tracing only
  suits side-on/flat subjects). Alligator keeps the crocodile outline.
- **Probably a seal:** the aquarium "manatee" has a seal's splayed hind
  flippers, not a manatee's paddle tail. User: "probably a seal, but we'll
  keep it for now" - the card stays Manatee with this photo until they
  find a real manatee picture (a straight art swap: manatee.webp/-icon).
- The other photos are kept for later: Koala, Wombat, Komodo Dragon,
  Monarch, Bison, Snow Leopard (animals with painted cards - "in our back
  pocket for actual full art rarities"), Echidna, Leopard Gecko, a day
  gecko, Slug; Emu and Cassowary are only 240x180.
- UI checks: `~/.devtools/playwright/photo-sr-check.js` (collection +
  close-ups, desktop and phone), `photo-sr-dice.js` (a game's roster).

## 2026-11-01 - The user's three Dice Masters teams as the boss ladder

User sent three rollinthunder Teambuilder links ("Sidekicks", "X-Men
Colossus", "Tag-Jubilee Bolt"): "We will likely need to create new cards
for these. They won't have to be in Set 1 (i.e., they aren't attainable),
and they may have to be modified in order to work with the Game engine."
Replaced the three sample bosses (user's call); styles as proposed.

- **Existing cards first** (user: "check abilities - Colossus, for
  example, I thought we'd already created a card with that ability"):
  Colossus = Basilisk (word for word), Blob = Pangolin (Drax's lockout),
  Big Entrance = Spring Emergence, Eddie Guerrero = Meerkat (Tag Out at 2),
  Counterstrike = Hibernation; and the cards already imported (Planarian,
  Abundant Waters, Tasmanian Devil, Hercules Beetle, Marmoset, Foraging,
  Velvet Worm, Leaf Insect, Electric Ray, Fire Ant).
- **13 boss-only cards** (`V2/Data/BossCards.cs`): Moose (Mr. Fixit),
  Tiger (Superwoman), Stinging Nettle (Magic Missile), Lyrebird (Hope
  Summers), Octopus (Mimic), Orangutan (Professor X), Echolocation
  (Cerebro), The Den (Xavier's School), Arctic Fox (Iceman), Slug
  (Intellect Devourer), Tsetse Fly (Typhoid Mary), Watering Hole (Yawning
  Portal), Venus Flytrap (Target Lock). Each card's ErrataNotes says what
  was simplified. Mimic Octopus and Mosquito were taken (unfinished DPS
  cards), hence Octopus and Tsetse Fly.
- **Boss-only:** in the catalog (games show them) but no set, rarity or
  pack (`DiceKingdomPacks.BasicActions` skips them), refused in a
  player's custom team, `bossOnly` on /cards so the Team Builder hides
  them; the card reference lists them under "Boss cards". Basic Actions
  are still shared in play - a player may buy the boss's Venus Flytrap
  during the battle.
- **Engine additions:** `UseRememberedOnField` (Lyrebird runs a
  remembered card's unfiltered On Field abilities as its own);
  `PaymentFilter.MinSymbols` (Tiger: at least 3 Claw - any Claw card
  needs one Claw, so "spent Claw" alone was always true); a granted
  ability with `OncePerTurn` now drops after firing (it was only enforced
  for Globals - Echolocation KO'd on every fielding).
- **Two traps found:** Typhoid Mary's "while active, ignore that card's
  text" as a continuous lockout would recurse (is Tsetse Fly active? -
  asks whether its own text is ignored - asks Tsetse Fly...), so Tsetse
  Fly ignores the card until your next turn (the existing BlankCardText).
  And targets are chosen against a snapshot taken when an ability
  starts, so two "pick a Tardigrade from your bag" in one ability offer
  the same die twice - Orangutan has two one-Tardigrade abilities.
- **Ladder order** from `tools/Simulator SIM_BOSSES=1` (new; each boss in
  its style, 200 games against each starter roster, powers on): Fire Ant
  Colony (Tag-Jubilee) 19.5% won, Basilisk's Lair (X-Men Colossus) 26.5%,
  Tardigrade Swarm (Sidekicks) 34.7% - so that order, rewards rising.
  Every boss is weaker than a starter roster against the same bot (and
  humans beat the bot 15-6 in real games), so they'll likely be easy.
  The bot rarely uses Echolocation or The Den after buying them.
- **Art:** paintings (Commons, public domain - CREDITS.txt) for Moose,
  Tiger, Lyrebird, Octopus (Haeckel), Orangutan, Arctic Fox; the family's
  slug photo; none found for the tsetse fly (the 1909 Austen plates are
  *other* biting flies). Silhouettes: six new (Moose, Orangutan, Slug,
  Stinging Nettle, The Den, Watering Hole) plus distinct Arctic Fox,
  Tiger and Flytrap ones (the existing Fox/Tiger/Venus Flytrap icons are
  player cards'); Lyrebird, Octopus, Tsetse Fly and Echolocation reuse
  Mockingbird, Mimic Octopus, Mosquito and Fruit Bat designs.
- A team with no Champion (every boss) now shows its name on the board
  (it showed nothing).
- UI checks: `~/.devtools/playwright/boss-teams-check.js`,
  `boss-roster-check.js`.

## 2026-11-10 - A launch page for the mobile app

User: "the home page leaves much to be desired. Can we re-imagine the
launch page to be more engaging, eye-catching?" The mobile start screen
was the desktop setup form squeezed down: an eyebrow ("DiceFight v3 ·
mobile"), four text links, two Champion columns, a "play the computer"
checkbox and a Start button - a form, and nothing of the game on it.

- **Home** (`MobileHome.tsx`, `mobileHome.css`): a dusk hero that is the
  same in both themes - a fan of five real card paintings (dealt in,
  one flips to a new card every few seconds; tap one to flip it), two
  3D energy dice (each rolls once on arrival; tap to roll), the
  wordmark, the four energy badges. Then what a player came for, in order: Continue
  cards for unfinished games (two, the rest behind "N more"), a big
  Quick Match button, tiles for Boss Ladder (next boss, progress pips),
  Play a Friend, Pass & Play and Card Packs (says when a pack is
  affordable), and Team Builder / How to Play (tagged "Start here" for
  a player with no games yet). Top bar: player chip -> account, coins
  -> packs, the menu. All motion stops under prefers-reduced-motion.
- **Setup is a step, not the page** (`MobileSetup`): `?play=computer`,
  `friend` or `local` on the same route, pushed onto history so the
  phone's Back returns home. The mode decides the rest, so the checkbox
  and the second column are gone: Quick Match = your Champion + a
  compact opponent row that defaults to "Surprise me" (a random other
  Champion); Play a Friend = your Champion only, then the invite link
  (always the open-game flow - the host no longer picks for the
  friend on mobile); Pass & Play = both. Picking shows the Champion's
  power. The last Champion you started with is preselected
  (`dicekingdom:lastChampion`). A staged custom team leads the list.
- The waiting and invite-pick screens get the compact hero
  (`MobileBrand`) instead of the old eyebrow/title.
- **Shared code:** `useResumeGames` (lobby.tsx) is the list behind both
  `ResumeGames` and the Continue cards; `players.me()` dedupes
  in-flight calls (the home asks from three places); `PLAYSTYLES` and
  `usePowerText` exported from ChampionPicker. `startMatch(mine,
  theirs, vsComputer)` takes its picks as arguments now.
- Desktop `/dice-kingdom` is unchanged.
- The personal UI checks in `~/.devtools/playwright/` that start a
  mobile game through the old form (`.champ-pick-column`, "Start
  Match") no longer match; start one with
  `/dice-kingdom/mobile?play=computer`, `.dks-champ`, `.dks-start`.

## 2026-11-11 - The launch page's logo and buttons

User, on the new launch page: "I like most of the new look - I'd like to
try something different/better for the words 'Dice Kingdom' though. I'd
like to give the other buttons a bit more pizzaz then as well, instead
of just being a bunch of boxes with text in them." The wordmark was one
line of gradient type over a row of energy badges; the tiles were tinted
cards with a small icon chip. The hero's sky, card fan, 3D dice, top bar
and the page's order are unchanged.

- **Logo** (`Wordmark` in `MobileHome.tsx`): DICE is spelled on four
  dice, one per energy (Claw, Shell, Wing, Eye - four letters, four
  energies), which drop in and hop in a wave now and then. KINGDOM sits
  under them, large, on an arch, in gold with a dark outline and a
  dropped edge, a crown on the K, and a sheen that crosses it every few
  seconds. Each letter is three layers (edge, outline, face); the
  outline is a ring of text shadows, since a text stroke spikes at the
  corners of K and M. The energy-badge row is gone - the dice carry the
  colours. The `h1` still reads "Dice Kingdom" to a screen reader.
  `MobileBrand` (waiting / invite screens) gets the same pieces on one
  line, no arch.
- **Buttons**: each is a face in its own jewel colour over a darker lip
  that the press sinks into (the same colours in light and dark), with
  its own art instead of an icon chip:
  - Quick Match keeps its orange, gains the lip and a passing glint.
  - Boss Ladder is a full-width banner: the boss's card, crowned, and a
    row of crowns for progress (gold = beaten, white = next, dim =
    locked). The card is `BOSS_FACES[boss.id]` - a hand-picked card
    from that boss's team - else its first painted card. Add a line
    there when a boss is added to `DiceKingdomBosses.cs`.
  - Play a Friend: a paper plane and its dashed loop. Pass & Play: a
    chip each for players 1 and 2.
  - Card Packs is a full-width gold banner: a foil pack with two cards
    coming out of it, and a meter of coins saved towards the next pack
    (the pack wiggles when one is affordable).
  - Team Builder / How to Play stay quiet (theme-coloured) but get the
    lip and coloured icon chips.
- New motion follows the rule already there: it all stops under
  prefers-reduced-motion (the rule now covers ::before / ::after too).

## 2026-11-11 - The side pages get the launch page's look

User, on the launch page: "I like the dice cubes for the dice. The rest
is definitely better, it looks more like a real game now. Can we give
the other screens (packs, boss ladder, etc) a similar glow up?" Boss
Ladder, Card Packs, How to Play and Account were plain panels under a
text back link; they now share one frame and the launch page's pieces.
The DICE cubes are untouched. The Team Builder is its own, larger tool
page and was left as it is.

- **Frame** (`PageShell.tsx`, `kingdomPages.css`): `KingdomPage` draws a
  dusk bar that stays on screen (round back button, the page's own
  switches, light/dark) over the launch page's sky with the page's name
  in the logo's outlined gold. The name joins the bar once the big one
  scrolls away (scroll-driven, where the browser has it). `backPath()`
  moved here from `AccountPage.tsx`.
- **Shared art** (`kingdomArt.tsx`): the sky, crown, coin, foil pack and
  small icons moved out of `MobileHome.tsx`; their rules in
  `mobileHome.css` now match `:is(.dk-mobile, .dkp)`.
- **Buttons**: `.btn` on these pages has the launch page's lip that
  sinks on a press, coloured by what it does (`is-go` orange, `is-boss`
  purple, `is-gold`, `is-blue`, `is-green`; plain is paper); Cancel,
  Rename and Sign out stay flat. Champion tiles press the same way.
- **Boss Ladder**: the hero carries the points and a crown per boss.
  Each boss is a card with a jewel banner (purple open, gold beaten,
  grey locked), its own painting tilted and crowned, rewards as chips,
  and its team folded into a row of faces that opens to the full list -
  ten cards and eight Tardigrades made every boss very tall.
- **Card Packs**: the foil pack and your coins sit on the hero; the shop
  shows the six slots in their rarity colours, a gold "Open a pack"
  button with the price, and a meter when you're short. Trade-ins show
  rarity gems; the collection has stat tiles and a bar per set. The
  sound switch moved into the bar.
- **How to Play**: the Contents jump is in the bar; the contents and
  each section carry their number on a die, the four energies in turn.
- **Account**: your initial on a tile in the hero; the record is
  won / lost / win-rate tiles with a bar per Champion.
- **Lobby** (waiting for an opponent, joining an invite, on mobile): the
  same buttons.

Checked in headless Chromium at 402, 320 and 1280 wide, dark and light,
with the ladder mid-way, a team pick open, a pack opened, too few coins,
and a named account: no sideways scroll, no console errors.

## 2026-11-12 - A pack opens over the whole screen

User, on an iPhone SE: "I clicked on the 'Open pack' button and I heard
the sound effects, but I didn't see the pack being opened. Seems like it
happened off screen - when I scrolled down, I could see the cards. ...
There should probably be a full-screen animation overlaid or something,
but with an option to skip the full animation and just get a quick
1-second one." The cards used to turn over at the bottom of the shop
panel, below the fold on a small phone.

- **`PackOpening`** (`PacksPage.tsx`, styles under `.dkk-opening` in
  `kingdomPages.css`): pressing the button puts a full-screen layer over
  the page. The foil pack shakes while the server deals, bursts, and the
  six cards turn over one at a time, three across and two down, sized to
  fit the screen (checked at 375x667 and 320x568 with nothing to scroll).
  Then **Done**, and **Another** when you can afford it.
- **Skip** during the show turns everything face up at once (Escape does
  the same). **Quick open** - a tick box under the shop's button and
  after each pack, remembered on the device (`dk-pack-quick`) - skips the
  pack and turns all six in about half a second, a second or so in all
  with the server's reply; one flip sound, plus the fanfare for a Rare
  or Super Rare.
- The pack just opened stays in the shop as "Your last pack", already
  face up. `OpenedPack` takes a `pace` ("full", "quick", "done") for the
  three uses; a trade-in's single card is unchanged.
- Fixed while here: the side pages' reduced-motion rule for the packs
  page never matched (`.dkp .dkk *` for a class on the same element).

## 2026-11-12 - The play screen gets the launch page's look

User: "implement v3/PLAY_SCREEN_GLOWUP_PLAN.md" - the follow-on to the
side pages' glow-up: the in-game mobile screen (`/dice-kingdom/mobile`)
still had the older flat look. Done in the plan's six steps, one commit
each. New rules live in `mobilePlay.css` (selectors start
`.dicekingdom.dk-mobile`, one class above the old `.dk-mobile .dkm-*`
rules in `dicekingdom.css`, which stay). Checked each step in headless
Chromium at 402x874, 375x667 and 320x568, dark and light, at the draw,
a rolled tray, the buy step, an attack with dice fielded and the
opponent's turn (`~/.devtools/playwright/glowup-check.js`).

- **Bottom bar**: the main button is the launch page's orange jewel
  (54px, sinks on a press) with a slow ring while it is yours to press;
  "Waiting..." is a flat grey slab with the same footprint, so the bar
  never moves. Skip attack stays flat (the quiet choice). Buy / Field /
  Use in the inspect card are small green jewels (40px, up from 38).
- **Nameplates** (`MatCard`): each side's panel opens with a nameplate -
  the Champion on a coloured tile (a paw for a team without one),
  "You" / "Opponent" over the name (long boss names ellipsize; checked
  at 320px), and life as a heart badge. Power, energy, Roster and the
  piles sit on a second row; Power is a small orange jewel. The ring
  round a panel now means whose turn it is ("· playing" on the label),
  not "this one is yours" - the old always-on orange border on your
  own panel is gone. Roster and the pile counters are 32px chips.
- **Buy row** (`BuyCard`): the three options are small cards - the
  painting (or the line icon on the card's energy colour for Basic
  Actions and Tardigrades), the price in a dark pill on the corner, the
  name under it in up to two lines so the three line up. A card you
  can't afford is dimmed and its art greyed, the name still readable.
  "Full Roster" is a chip like Roster.
- **Field** (`MatCard`, `BuyCard`, `TrayCard`): every place dice sit -
  each side's Field, the Reserve and the tray - is a sunken strip
  (`.dkm-fieldmat`), tinted by side for the Fields and neutral for the
  other two. An empty Field shows three dashed slots instead of
  "Nothing fielded."; the opponent's label is just "Their field". The
  plan's stripe strength (7%) looked busy in the screenshots, so the
  stripes are at 4%; the inner shadow is lighter on the light theme. A
  die fielded from the Reserve still flies into the strip (checked frame
  by frame).
- **Header** (`PhaseRail`, `StepLine`): a dusk bar, dark in both
  themes like the side pages' bar. The five phases sit on a track -
  upcoming ones dim circles, done ones filled, the current one the
  orange pill with its name (still not pressable). Step title in cream
  at 26px; the step chip and the menu button (now the side pages' round
  one) are translucent cream. A new flag beside the title says whose
  turn it is - orange "Your turn", purple "Golden Eagle's turn". At
  320px a long opponent name left the title as one letter, so on
  screens 360px and narrower the purple flag says "Their turn".
- **Moments** (`MatCard`, `GameOverOverlay.tsx`): display only - they
  watch the game and never change it. A life change floats off the
  heart badge for about a second (orange for a loss, green for a gain)
  and a loss shakes the badge; losing 5 or more also flashes the panel's
  ring red-orange once. Game over on mobile is a popping card: a win
  gets a nodding gold crown, a gold "You win!" and a purple dusk behind
  it (the win card is dusk-dark in both themes - the gold title washed
  out on the light theme's white card); a loss is plain. Both life
  totals are pills, the winner's ringed in gold; New game is the orange
  jewel and Boss Ladder the purple one, stacked; a boss reward sits on a
  gold-tinted panel. The crown uses its own small nod - the launch
  page's `dkh-nod` swings around the logo's 21-degree tilt. The overlay
  is shared with desktop: its new markup is plain spans and a crown
  hidden there by default, and the desktop dialog screenshots
  pixel-identical before and after. Checked with the game state patched
  in Playwright (`~/.devtools/playwright/glowup-moments.js`), animations
  stepped to exact times.

## 2026-11-13 - Play screen glow-up: the eye pass

User, after the six steps shipped: "It doesn't look drastically
different, but better. Maybe take a quick look and then finish your
part." - the plan had marked the field and the moments as needing an
eye. Looked at the live screen in headless Chromium and fixed what the
screenshots showed:

- **The step title was the thing getting cut** ("ASSIGN BL..." at
  402px, "REROLL & PLA..." at 375) because the turn flag and step chip
  sat beside it. `StepLine` now shrinks the title (26px down to 15px)
  until it fits; the flag always reads "Your turn" / "Their turn" (the
  opponent's name is on the purple nameplate just below); the chip is
  "2/3" without the word "step" (the button's label still says it).
  Every title fits at 402 and 375; at 320 all but "Reroll & place in
  Reserve" do.
- **Phase track on narrow phones**: smaller circles up to 390px wide so
  the current phase keeps its whole name at 375; at 340px and under the
  pill is the icon alone instead of "RO...".
- **Tray**: the title is just "Tray"; how to use it ("Tap dice to
  reroll them · long press for die info") is a small line under it,
  not two lines of orange capitals.
- **Phase cards** (tray, buy, lanes, clean up) take the nameplate
  panels' shell - 18px corners, same padding and ring.
- **Life changes were too quiet.** The number is now a chip beside the
  heart badge (orange for a loss, green for a gain) that pops in and
  drifts off, rather than small text above the badge where the header
  covered the opponent's; the heart beats once. Your own nameplate is
  often under the bottom bar when the hit lands (375x667), so a loss of
  yours also flashes the screen's edges once (`.dkm-hit-vignette`,
  fixed inside the mat). Still over in about a second; all of it is off
  under reduced motion.
- The field stripes (4%) and the game-over card were left as they are.

## 2026-11-13 - Play screen glow-up: the field and game over, redone

User: "I also meant the steps that you recommended keeping for Fable" -
steps 4 (the field) and 6 (the moments), which had been built to the
plan's letter along with the rest. Second look at both:

- **Field**: the diagonal stripes are gone - in use they read as
  decoration, not as a place. Each Field is now a row of dashed slots at
  the dice's own pitch (`.dkm-fieldmat-slots`, `--slot` set from the die
  size in `MatCard`): a fielded die lands exactly on a slot and covers
  it, the open ones stay visible beside it, and a full Field wraps to a
  second row of slots. Drawn as a mask over the side's colour, snapped
  to whole slots with CSS `round()`. This replaces the three fixed ghost
  slots, which vanished the moment one die was fielded. The Reserve and
  the tray stay plain sunken strips. Checked with 7 dice on the Field at
  320px (state patched: `FIELD_CLONE=7` in `glowup-check.js`).
- **Winning**: gold rays fan out behind the card once; the crown is
  bigger (96px) and sits half out of the card's top edge; crown, title
  (56px), totals, reward and buttons arrive in turn over about a
  second. A loss keeps the plain card, its title at 38px so
  "<Champion> wins" mostly stays on one line.
- Seen for the first time (patched `/me/bosses`, `BOSS=1` in
  `glowup-moments.js`): a boss win's reward panel and the purple Boss
  Ladder button under New game.

## 2026-11-13 - The buy options show what the card does

User: "Can we get the ability on the card for the three 'quick buy'
options when you're buying? The ability is going to be important in
deciding what to purchase." Card text runs to a median of about 84
characters (up to ~300), which three 100px columns can't hold, so the
three options are now one per row: the painting on the left, the name
and the ability beside it (up to four lines; a tap still opens the
inspect card with the whole text), the price in the top-right corner.
Keywords are bold but not tappable here - the option is itself a
button - the inspect card keeps the tappable ones. A card you can't
afford greys its art, price and edge, but its words stay readable.
Cost: the Buy card is about 110px taller, so on a 375x667 phone only
the first option shows above the bottom bar before scrolling.

## 2026-11-13 - Buy options: back to three across, with the ability's start

User, on the one-per-row version: "I think that takes up too much space
overall... if we go back to the three in a row for the quick buy and
just put the first line of the ability on the card, that might be
enough to remind me what the full ability is. If not, I can always tap
for the full roster." And: "Don't worry too much about catering to my
small phone." The three options are small cards across again; under
the one-line name each shows the start of its ability - three short
lines at 10px (a column is only ~20 characters wide), keywords bold,
fixed height so the cards line up. The unaffordable treatment from the
row version stays (art, price and edge grey; words readable).

Parked, from the same message: a whole overlay for the Main step that
highlights what you can pay for and what you might field, while
keeping the rest in reach (your bag, what the opponent has bought and
fielded). "It's a lot of information!" - needs a design before any
code.

## 2026-11-13 - Buy options: the words lie on the painting

User, after the three-across cards grew to 150px with the ability
under the art: "Would there be a way to overlay the text on the graphic
and still be readable?... I'd like to use this to reduce the size
rather than getting a bigger picture," then "What if we moved the
name? The image is usually centered," and, from a mock-up of frosted
bands and dark fades at two heights: "I think I prefer F... if the name
is too long, we can cut it off. It should be enough to identify. In the
rare instances it isn't, we can click on the full roster."

Each option is now 112px tall (from 150). The whole painting fills it
(the full picture, not the icon crop); the name and price lie on a dark
fade along the top edge, three lines of ability on one along the
bottom, and the middle - where the animal is - shows clear. The words
are white in both themes. A long name is cut ("Honey Bad..."), by
choice. A card without a painting keeps its line icon on the energy
colour under the same fades. Unaffordable: picture greyed and darkened,
grey edge, words dimmed but readable.

## 2026-11-13 - Buy options: the die's three levels as glass dice

User: "now that I can easily see the ability, I am aware that I am
missing the stats. Can we squeeze a die in there with stats on it?"
Mocked up: one die by the price (one level only), three small dice, a
line of numbers ("just a series of numbers doesn't feel right in what
is supposed to be a dice-based game"), a column beside the ability
(too little text), then see-through versions of the three dice and a
small die turning through the levels. Picked: "Q1" - three glass dice.

Each quick-buy card now carries a row of three 25px dice above the
ability, one per level, read like a die face: fielding cost top-left,
attack top-right, defense bottom-right (a burst, on the 3 cards that
have one, bottom-left). The dice are a dark see-through tint with the
painting blurred behind them and a light rim. The card is 136px tall
(from 112); an action card has no levels and no dice but keeps the
height so the three line up. "In the context of playing the game,
while having the image is nice, it's not the crucial thing."

## 2026-11-14 - The opponent's dice in one place while they roll

User: "when the opponent is rolling their dice, the dice image stays in
the reserve pool. So you've got dice in two places during that rolling
animation." On the mobile page the opponent's freshly rolled dice showed
twice: in their tray (the roll) and, at rest, in the "Their reserve" row
on their mat. Worse, the opponent's tray tiles had no `data-fly-id`, so
the 3D throw aimed at the reserve-row tiles, which never hid.

Now, while the opponent's tray is up with rolled dice (`reserveInTray`
on MatCard), the reserve row is left out, and the tray tiles are the
dice's home for the throw and for flights. When the step ends the
existing flight carries them from the tray down into the row. The row's
tiles also take the roll's spin, so a 3D throw that outlasts the step
hold (1.9s) keeps each tile hidden until its die lands. Check:
`~/.devtools/playwright/opp-roll-dup-check.js` (old code: the reserve
row showed in 48 samples over two opponent rolls; now 0).

## 2026-11-14 - Playtest fixes: KO on a lowered D, auras don't stack, games survive restarts

From one session's notes (user):

- **A die whose D drops to its damage is KO'd then.** Archnemesis's
  Global set a creature's D to its A (1) after Honey Badger had dealt it
  1, and it lived, through Resolve Damage too. The engine only checked
  for a KO when damage landed. `EffectInterpreter.DrainQueue` now ends
  with a sweep: once an action's abilities have resolved (and no choice is
  waiting), every creature on the Field or attacking whose damage meets
  its D is KO'd, logged "X is knocked out." The same covers an aura
  holding a D up leaving play.
- **While Active abilities don't stack.** Two Foxes gave +2 DEF. v1 had
  rule 3.4.5.3 ("regardless of how many copies of that die are fielded,
  this ability occurs only one time"); the v2 registry summed every copy.
  `ContinuousRegistry` now applies a card's StatAura and CostModifier once
  however many of its dice qualify (the strongest, if copies resolve to
  different amounts). Different cards still add up. The Gibbon test that
  expected two Gibbons to give +2 now expects +1.
- **Resume survives the server forgetting a game.** Games live in memory,
  and Cloud Run stops idle instances (and starts new ones on deploys), so
  "No V2 game with id" could happen after half an hour with no deploy.
  Now the game record is written after every move (it was every turn's
  end), with a small `LiveGame` file beside it under
  `dice-kingdom/live/<id>.json` holding what the record can't (seat
  tokens, seat owners, bot seats, boss, version). A request for a game
  the server doesn't have rebuilds it by replaying the record under the
  same tokens (`GameReplayer.Restore`), then carries on as normal. If the
  engine changed since (a deploy), a checksum drift is logged and the
  replay carries on; it stops only where a move no longer goes through.
  Writes of the same file coalesce (Cloud Storage takes about one write a
  second per object). Not covered: an invite nobody has joined yet (still
  memory only), and two Cloud Run instances serving one game at once would
  each have their own copy.
- **The die's symbol is back on the buy options and the roster.** Since
  the paintings (2026-11-12), a painted card showed no symbol, so a die
  that rolled an energy face (symbol + energy only) couldn't be matched
  to its card. A painted card now wears the symbol as a small disc on its
  energy colour: under the name on a buy option, on the thumbnail's
  corner in the roster.
- **The damage pill moved to a die's lower right**, by the D it counts
  against (it sat by the fielding cost).

Checks: `~/.devtools/playwright/symbol-damage-check.js` (symbols, pill),
`~/.devtools/playwright/resume-restart-check.js` (start a game, restart
the API, `after`: resume and play on); API test
`A_Forgotten_Game_Is_Restored_From_Its_Record_Mid_Turn`.

## 2026-11-15 - No Champion power on the first turns; shield previews; tap their dice; "Done buying"

From a playtest (user):

- **No Champion power during either player's first turn.** "Wolf has a
  pretty big advantage, especially if it goes first, if it can field an
  early Tardigrade and pump it +3." `GameState.TurnNumber` counts turns
  (each Clear and Draw); `ChampionPowers.FirstPowerTurn = 3` locks all
  four once-per-turn powers (Wolf, Armadillo, Owl, Golden Eagle's free
  field) for game turns 1-2. The power text says so. The user floated
  "first turn (or two?)"; bump the constant to lock longer.
- **A shielded blocker's lane no longer predicts a KO or Overcrush.** The
  lane preview (mobile `combatPreview` / `laneFaceDamage`) mirrors
  CombatEngine but didn't know Armadillo's shield: it showed the shielded
  Tardigrade KO'd and "7 to face". The engine was right - a shielded die
  takes no combat damage, and Overcrush only carries through once every
  blocker is gone. The preview now gives a shielded die no incoming damage
  and a lane with a shielded blocker no Overcrush.
- **Tap any of the opponent's dice for its details** (Field, the reserve
  row, their tray) - before, only their lane dice and ones with a status
  badge opened the inspect panel.
- **"Done buying" -> "Done buying & fielding".** "I was done buying, but
  not done fielding!" With a creature in your Reserve you could still
  field (affordable, or Golden Eagle's free field unused), the first tap
  (on it or Skip Attack) only turns it into "Done anyway? N creature(s)
  still fieldable"; a second tap leaves Main. Any move in between resets
  it.

Checks: `~/.devtools/playwright/shield-tap-check.js` (SHIELD=0 for the
unshielded lane), `~/.devtools/playwright/leave-main-check.js`.
- **Blockers drawn as attackers.** User: "after declaring blockers
  Armadillo got copies of Wolf's blockers as attackers?!" An unblocked
  attacker went to Out of Play keeping its lane number (CombatEngine set
  the zone directly; only MoveToZone and Return to Field cleared lanes),
  and the lane followed the die back to the Field. When it later blocked,
  the mobile lanes - which took every Attack Zone die with a lane as an
  attacker - drew it on both sides, and the KO / "to face" preview counted
  it too. The engine's own combat math only ever reads the active
  player's dice, so damage was right. Fixed both ends: the unblocked
  attacker drops its lane, and the lanes (mobile and desktop) only take
  the attacking player's dice / never a declared blocker. Dice in games
  already under way may still carry an old lane; the display filter
  covers them.
- **The bot adds Rhinoceros to a lane it already blocks.** User: "Wolf
  attacked with a Wolverine, and Armadillo did not block with Rhino?!? It
  had 8D." From the game record (05f15108, turn 11): Wolverine 2/3 alone;
  the bot walled it with Fox 5/9, which KOs it, over Rhinoceros 2/8,
  which can't - a fair pick, but it never sent both, since it only ever
  put one blocker in a lane (more only for Snow Leopard's minimum). Now a
  leftover retaliator that survives a lane's full attack (plus Wolf's
  unused pump) joins the strongest lane already blocked, declared first,
  so it takes the damage lethal-first and reflects it while the other
  blocker does its job. Not into a Deadly lane or one with a retaliating
  attacker.
- **A locked card says so.** User: "I try to buy a Wolverine, but
  clicking Purchase does nothing." The game record (05f15108) shows
  thirteen refused Purchases: "'Wolverine' cannot be purchased right
  now" - Armadillo's Pangolin had named Wolverine. The rule worked, but
  nothing said so: the naming wasn't logged, the Purchase button looked
  live, and the refusal showed at the top of the scroll area, out of
  sight. Now Pangolin's pick is logged ("Pangolin names Wolverine."), a
  locked card's picture in the details panel is hatched with "Locked by
  Pangolin - you can't buy or field it while that's active" over it (user
  asked for it on the picture), its button reads "Locked by Pangolin" and
  is disabled, and in-game error messages stay pinned in view while you
  scroll. The button's "(4)" is now "Purchase for 4" - next to the
  purchased/unpurchased counts it read as a number of dice.
- **Tokens on locked cards.** User: in the physical game "we 3-D printed
  tokens for things like 'blanked' or 'blob'd' ... and we'd put the token
  on the card." A locked card now carries a token (`CardToken`): a coin
  on the locking card's energy colour with its die symbol and a small
  padlock - on the buy option (right edge, under the price), the Full
  Roster thumbnail (top left; either player's roster) and the details
  picture (lower right, with the text above). The explicit text stays on
  the button and the picture. Also fixed: the buy option's hatch was
  drawn under the painting, so a locked buy option never looked locked.
- **Locked fielding gets the same treatment.** A die of a Pangolin-locked
  card showing a creature face carries the lock token (top edge of the
  tile) in your Reserve and in the tray - so a reroll can be aimed at it -
  and in the details panel (corner of its small picture), where the Field
  button reads "Locked by Pangolin", disabled (Golden Eagle's free field
  is withheld too). An energy face gets no token: it can still be spent.
- **"Resolve Damage" is "Pass Priority".** User: the attacker's button in
  the action window "should say Pass Priority", and after pumping with
  Wolf's power, pressing it ended the step. The record (05f15108) shows
  the engine did treat the power like a Global: Armadillo had already
  used its own power and had no energy for a Global, so it passed
  automatically ("Armadillo passes (no energy left for a Global)") and
  damage resolved. The label hid that. It now always reads "Pass
  Priority", with a note: "Armadillo may respond, then damage resolves"
  or "Armadillo can't respond - damage resolves". The flag behind the
  note (`PassGivesPriority`) now counts the opponent's Champion power as
  well as Globals, the same test `Priority.Pass` makes.
- **The "still fieldable" reminder skips locked cards.** User: "it tries
  to remind me that I still have a fieldable character, but it's
  Wolverine" - locked by Pangolin. A die of a locked card no longer
  counts toward "Done anyway? N creatures still fieldable".
- **Armadillo shields the right blocker.** User: "Why did Armadillo
  shield the lane that wasn't going to do any damage?" Replaying game
  05f15108: the bot's shield logic (`ShieldTarget`) picked the Fox -
  doomed, with 2 Overcrush behind it - but its answer never got used. The
  shield's target choice was marked *harmful* (as Hermit Crab's forced
  block is) and carried no effect, so the bot's "Shield it" case never
  matched and the generic fallback, harming itself as little as it could,
  picked its least valuable die: a Tardigrade in a lane sending nothing
  through. `ExecuteCombatFlag` now marks the shield beneficial and names
  its effect. `ShieldTarget` also weighs the Overcrush a surviving blocker
  stops (only once every blocker is gone does it go through), more as
  life runs low. (Armadillo was at 2 life facing 5 to face, so it lost
  either way this time.)
- **The mobile win screen: "Play again" and "Home".** The old "New game"
  button already went to the home page - under the wrong name. Now "Home"
  does that, and against the computer "Play again" opens its new-match
  screen. (Boss battles keep "Boss Ladder"; a friend game only gets Home,
  since the friend has to be invited again.)
- **Coins for finishing a game: never built.** Coins come only from the
  100 starting, 5 a day, and boss wins. Asked the user for numbers.
- **Coins for finishing a game.** User: "10 coins for now, but only for
  completing the game. We'll do 50 coins max a day from playing games. No
  coins for pass-and-play for now." Each player with a human seat gets
  `DiceKingdomPacks.GameCoins` (10) when a game ends, win or lose - vs the
  computer, online, and boss battles (on top of a boss's reward) - up to
  `GameCoinsPerDay` (50) a UTC day (`PlayerCollection.GameCoinsDate/
  Today`). Pass-and-play ("local") pays 0. Paid once, as the game ends
  (`PlayedGame.CoinsEarned`), never for an old game merely reopened. The
  win/lose screen says "+10 coins for finishing the game." or that the
  day's 50 are already in.
- **The pass button says what passing does.** User: "If clicking the
  button would result in the stage being over, it should have the 'done'
  message. If clicking it would pass priority, eventually giving me
  another chance to do something, then it should say 'Pass Priority.'
  This applies to Main Step and the globals section in the Attack Step."
  Keyed on `passGivesPriority` (now counting Champion powers too): Main
  reads "Pass Priority" ("Armadillo may use a Global, then the Attack
  Step") or "Done buying & fielding"; the action window "Pass Priority"
  or "Resolve Damage" ("Armadillo can't respond"). Reverses the earlier
  same-day "always Pass Priority".
- **The last win stands (rule 2.9.1).** User asked whether Armadillo's
  Rhinoceros reflect should have landed at the same time, making it a
  both-at-0 game. Rule 2.9.1: "As soon as a player's Life total reaches 0
  or below the game ends immediately ... Even when an ability causing one
  player to reach 0 Life trigger[s] other abilities that would
  subsequently put another player at 0 Life, those other abilities would
  not occur." The reflect is a triggered ability on Rhinoceros taking
  combat damage - subsequent, not simultaneous - so it never resolves.
  2.9.3 (one ability hitting both players: a tie) and 2.9.4 (several
  simultaneous abilities: the Active player orders them) don't apply. The
  engine already did this (DrainQueue stops at game over). Armadillo at
  -10 is real: all of a combat's damage, Overcrush included, lands
  together.

## 2026-11-16 - Bot: holding Tardigrades home (tested, not turned on)

User, after a game: the bot "had a 3/9 character and a 1/2 Tardigrade,
I had no field. They chose to attack with the Tardigrade. That's
usually not the best choice. You only get one point of damage, and that
die goes back in your rotation. It's better to keep that die out of the
bag so that you can churn through to your better dice faster... rarely
is attacking with a Tardigrade for 1 the best move unless it's going to
end the game."

Built as `BotPersona.HoldWeakTardigrades`: a Tardigrade with 1 ATK or
less stays home unless the swing is lethal, it has been pumped, or the
rotation is too thin to fill a draw. **Off by default** - the simulator
(1,200 games a run, powers on, one seat holding against one not;
`SIM_TARDIGRADE_HOLD=p1|p2|both`) says the bot gets weaker against
itself. Seat one wins 56.2% with nobody holding; the holder's change
from that baseline:

| Version | Holder goes first | Holder goes second |
|---|---|---|
| Always hold | -8.3 | +0.4 |
| Hold once 2 bought Character dice are in the rotation (`SIM_HOLD_AT=2`) | -5.8 | +0.5 |
| ...once 4 | -1.5 | -1.1 |
| Always hold + chump-block with them (`SIM_CHUMP=0.3`) | -5.5 | +3.5 |
| Hold at 2 + chump | -3.0 | +1.8 |
| Hold at 3 + chump | -2.8 | +1.8 |

(About 1.4 points either way is noise.) With both seats holding, games
ran 2-5 turns longer, deck-out burn losses went from 2 to 17 in 1,200,
and Wolf fell from 43.8% to 32.2% wins.

What the numbers showed:
- The swings given up are only about 2.5 damage a game (Wolf's
  unblocked damage 15.0 -> 12.4).
- **The held dice were wasted.** Defenders had twice the blockers on
  hand (2.0 -> 4.1 against Wolf) and still used under one per attack:
  `BlockScore` prices a Tardigrade body by its stats (2.8, less 1 for
  the Prep roll), so at full life it takes 3 damage rather than lose a
  1/2 that goes to Prep anyway. Pricing a Tardigrade chump at 0.3
  (`BotPersona.TardigradeChumpCost`, only with holding on) recovers
  most of the loss and makes holding a gain for the second player.
- Going first still loses with every version: the first player's edge
  is the race, and holding gives up its early points.
- All runs include the 2026-11-15 lock on Champion powers during each
  player's first turn, so that change isn't what separates the rows.

User's call: ship nothing for now, look further. Next to try: the cheap
Tardigrade chump on its own (it is tied to the hold switch here), and
why seat one wins 56% at all.

## 2026-11-17 - Plan: the play screen in table order

User: "when I fielded characters - they moved down from the screen, and
it felt like they should move up," and a dedicated buy view was ruled
out because buying needs the opponent's Field and both sets of piles in
sight. Mocked up in four rounds and written as a handoff:
`v3/PLAY_SCREEN_TABLE_ORDER_PLAN.md`, with the mock-up in
`v3/mockups/play-screen-table-order/`. Not built yet.

The order becomes their panel, the attack zones, your Field, your
Reserve and the buy cards, the Globals, your nameplate. Decisions from
the rounds: the attack zone is a thin seam outside the Attack step;
each player has their own attack zone, the front of their own Field
("my attack zone is part of my field, but my opponent's attack zone is
part of their field ... The two attack zones meet during combat, but
still belong to their owners"); and a lane keeps one box round attacker
and blocker ("the attack and field blend together a bit too much"). The
plan keeps today's one-box-per-lane structure and styles the strip as
two joined halves, instead of splitting the lanes into two components.

## 2026-11-18 - Play screen in table order, step 1: the column reordered

Building `v3/PLAY_SCREEN_TABLE_ORDER_PLAN.md` (user: "Let's get to
work!"). The scroll column now reads their panel, the phase card when
it's their turn (their tray), the attack zones, your Field, the phase
card when it's yours (tray, Buy with your Reserve), the Global
abilities, then your piles and nameplate. `MatCard` takes
`part="field" | "plate"` to draw your side as two panels; the
opponent's is unchanged. Outside the Attack step the attack zones are a
dashed "Attack zone" seam between the two Fields; the Attack Zone card
itself is unchanged until step 2.

Fielding a die now flies it up from the Reserve onto your Field
(checked frame by frame at 402x1500). As the plan warned, your
nameplate - and so your life - often sits under the bottom bar until
you scroll; the edge flash on a hit still fires. Checked at 402x874,
375x667 and 320x568, dark and light, at the draw, roll, buy, both
players' attacks and the opponent's turn.

## 2026-11-18 - Play screen in table order, step 2: the attack strip

The Attack Zone card is now two attack zones that meet
(`.dkm-attack-strip`): the opponent's half on top, tinted purple and
joined to their panel; yours below, tinted orange and joined to your
Field; a dashed line where they meet. The panels square off the corners
that face it (`MatCard joined`), and the attacker's colour runs down the
strip's edges. Each lane is still one tappable box across both halves -
same handlers, same dice order - and once it has an attacker it gets the
fight box: a solid ink outline round attacker and blocker together
(user: "we still need a box around the lane highlighting attackers and
blockers, even though they are in their owner's zones"). Ink rather
than a side's colour, so it reads as the fight's, white on dark and
near-black on light. The "to face" and reflect chips sit on the meeting
line.

Also: the targeted-lane outline and "tap a lane" hint only show while
you're declaring attackers (they showed on the opponent's turn too).
An empty lane's attacker placeholder takes the attacker's colour.

Found while checking: the lanes' own stacking layer (to sit above the
meeting line) painted the lane dice over the sticky bottom bar at
320x568. `isolation: isolate` on the strip keeps it inside; checked by
probing the bar's area with the strip scrolled under it (six lane
elements on top without it, none with it).

Checked with a new `FIGHT=1` mode in `glowup-check.js` (declares up to
three attackers on your turn, blocks with one on theirs): two attackers
declared, their two attackers with one blocked (KO meter showing), and
the action window after blocks, at all three sizes in both themes.
`FIELD_CLONE` can't be used for this - its dice are display-only and
the server rejects them as attackers.

Step 3 of the plan needed nothing more: the Main step's height matches
the mock (your nameplate under the bar until you scroll), and the
opponent's tray sits above the seam on their turn. On a 375x667 phone
your Field is below the fold during your Attack step, so declaring
means a scroll down first; at 402x874 it is in view.

## 2026-11-20 - Mutation's Global spins ANOTHER creature up

User, after a game: "I was trying to buy Mutation but ended up using the
global. It also let me use it on a Tardigrade, but didn't actually spin
it down." Their record (9d918104) replayed: three Tardigrades on 1/2
(level 3), nothing else on the board. The spin-down asked which one;
the spin-up then offered every creature able to go up - only the die
just spun down to 1/1 - and with one candidate it was picked
automatically and spun straight back. Paid, and nothing changed.

The card says "spin one of your creatures down a level to spin ANOTHER
creature up a level" (user: "The target to spin up can be any die,
yours or your opponent's"). Now:
- `TargetFilter.ExcludeBound` (new): a pick that excludes the die an
  earlier step bound. Mutation's spin-down binds `down`, the spin-up
  excludes it; the prompt says "ANOTHER".
- `AbilityPreview` treats such a pair as one requirement: the Global can
  be used only if some die of yours can go down and some OTHER die can
  go up. On the board above it's refused. Before, it was usable with
  nothing of your own to spin down at all (four API tests relied on
  that; their setups now give the user a creature to spin down).
- Spins are logged ("Mutation spins its own Tardigrade down to level
  2.", "...spins Two's Tardigrade up to level 3."); before, Mutation's
  left no line.

Also from the same game: the user read "Great Horned Owl spins
Tardigrade down a level" as Mutation spinning down THEIR die ("That's
not allowed"). It was the Owl's Champion power, which does spin an
opponent's creature down. The Champion and its player share a name, so
powers now go by "<Champion>'s power", and a spin names whose die it is:
"Great Horned Owl's power spins Golden Eagle's Tardigrade down a level."

Known gap: if the only die that could go up is also one you can spin
down, picking it for the spin-down leaves the spin-up nothing (it needs
a three-level creature on level 2 and nothing else able to go up).

Recorded games: 53 of the bucket's records drift on replay now, from 50
before; the three new ones use Mutation's Global or a Champion power.
9d918104 itself is refused at that Global, so if it's restored after
the deploy it stops just before it.

## 2026-11-20 - The play screen follows the action; Use asks first

Two more from the same message.

**Off-screen on a small phone.** User, on an iPhone SE: "by default
things often happen off-screen. Like when I first start and I 'Draw 4,'
they get drawn off the bottom of the screen." At 375x667 the page itself
scrolls, and with the table order your tray / Buy card starts at about
y=460, behind the bottom bar from y=582 - 85px of it showed. At 402x874
it fits. Now `useFollowAction` (DiceKingdomMobilePage.tsx) scrolls just
enough, when a step's card appears, that it sits whole between the
header and the bar: your tray or Buy card on your turn, the attack strip
in either player's attack. It only scrolls toward the card, never past
its top, and again if the card grows within the step (the tray gains a
line once the dice roll - it was 12px short at that moment). Smooth
unless reduced motion. Checked at 375x667 from the first Draw: drawn
dice, rolled tray and the Buy card each end fully above the bar.

**Use asks first.** "There's no way to cancel a global if I accidentally
clicked 'use'. I was trying to buy Mutation but ended up using the
global." One tap on Use paid and fired. On mobile a Use now opens what
the ability does with Cancel and a green "Use for 1" (action dice: "Use
<name>"); nothing is spent until the second tap. Desktop is unchanged.
The Mutation buy card and Mutation's Global row are separate places on
the screen, but sit close together since the table-order change.

## 2026-11-22 - Tardigrades relevel to L1/L2

A real game: Owl's Cuttlefish attacked and nothing happened - its On
Attack spins a *level 1* creature to energy, and since 2026-10-04
("Tardigrade face layouts") a Tardigrade had only L2 and L3 faces, so a
board of Tardigrades gave it no target (Owl's power "spinning down" an L2
Tardigrade did nothing either). User: Tardigrades should run L1-L2, and
the L3 1/2 "Bulwark" was throwing off the 1-damage pings (Banshee, Honey
Badger, Box Turtle, Quokka) that in Dice Masters clear sidekicks - the
1/1s died and the 1/2s piled up. Raising pings to 2 was the other option;
rejected because it would also kill most cheap animals.

Simulator, `SIM_TARDIGRADE`, powers on, 400 games/matchup (energy faces
2, 2, 1 in every row):

| Creature faces | Wolf | Arm | Owl | Eagle | Spread | Turn cap |
|---|---|---|---|---|---|---|
| Old: L2 1/1 + Wild ×2, L3 1/2 | 37 | 49 | 49 | 63 | 26 | 355 |
| Relevel only: L1 1/1 + Wild ×2, L2 1/2 | 37 | 49 | 50 | 63 | 25 | 348 |
| L1 0/1 + Wild ×2, L2 1/1 | 32 | 52 | 52 | 61 | 29 | 322 |
| L1 1/1 + Wild ×2, L2 1/1 | 37 | 48 | 51 | 62 | 25 | 350 |
| **L1 1/1 + Wild ×2, L2 2/1** | 39 | 46 | 53 | 62 | 23 | 300 |

The level numbers alone barely matter (few cards check level). A 0-ATK
face costs Wolf, the aggro team, ~5 points. L2 1/1 would make spinning
up a downgrade (it loses the Wild).

**Adopted (user call): L1 1/1 + Wild ×2, L2 2/1, no energy.** Every
Tardigrade face has 1 DEF, so any ping kills one; spinning up is a real
upgrade; turn-cap games drop ~15%. Cost: Owl gains ~4 (Cuttlefish and its
power reach Tardigrades again) and Armadillo loses ~4 - Armadillo vs Owl
is 28/72, the worst matchup. Also visible: Eagle 62 vs Wolf 39 was
already a 26-point gap before this change (it was 13 on 2026-10-04), so
the four rosters want a balance look of their own.

## 2026-11-22 - Owl's power spins only its own creatures

User: Great Horned Owl's power ("spin one creature a level - yours up,
theirs down") should only touch its own creatures, like the other
Champions' powers. Now "Once per your turn: spin one of your creatures up
a level"; it offers only creatures with a level above them, and can't be
used without one. The bot spins its most valuable such creature. User
kept 1 level (not 2) - it works better with Awaken.

Simulator, new Tardigrades, powers on, 400 games/matchup:

| Owl's power | Wolf | Arm | Owl | Eagle | Spread | Arm v Owl | Owl v Eagle |
|---|---|---|---|---|---|---|---|
| Yours up / theirs down | 39 | 46 | 53 | 62 | 23 | 28/72 | 31/69 |
| **Yours only, up 1** | 39 | 47 | 50 | 62 | 22 | 33/67 | 30/70 |
| Yours only, up 2 | 39 | 47 | 53 | 60 | 22 | 32/68 | 35/65 |

The power was a small part of Owl's strength (-2 points without the
spin-down). It undoes most of what the Tardigrade relevel did to
Armadillo vs Owl. Eagle (62) vs Wolf (39) is still the open balance gap.

## 2026-11-22 - A coin flip decides who goes first

User: "I notice I always go first... We should randomize that, ideally
with an animation." Every game used to start with player one (the host,
or the human against the computer). Now the server flips a coin when the
game is made (V2GamesController.CoinFlip - Random.Shared, not the game's
seeded generator, so the rolls after it don't shift) and the record keeps
the result (`firstPlayerId`); a replay of an older record starts with
teamA as before. The state DTO carries `firstPlayerId` and `turnNumber`.

Both play pages show FirstPlayerFlip before the first turn's draw: a coin
with each Champion on a face spins ~2 s and lands on the starter ("You go
first!" / "<Champion> goes first"), then closes itself, or on a tap. Once
per game (localStorage), so a reload doesn't flip again. The computer
opponent waits while it's up; a boss (server-driven) doesn't, but the
overlay sits above its dice. Tests keep player one first
(tests/DiceFight.Api.Tests/TestSetup.cs); one recording test plays and
replays a game teamB started.

## 2026-11-22 - Refill and draw animations between piles

User: using Resurrection's Global when the Bag is empty (the Used Pile
refills the Bag, then a die is drawn into Prep) needed a better animation -
the counts just changed. The flights in web/src/dicekingdom/dieFlights.ts
only moved dice that have an element on screen; pile-to-pile moves had
none. Now a small token in the owner's Champion colour flies pile to pile:
the refill wave (Used -> Bag, staggered, the Bag pulses as the last one
lands), then whatever was drawn out of the refilled Bag flies on from the
Bag after the wave - as a token, or as the die itself where the page shows
Prep's dice (desktop), held hidden until it arrives. A normal turn's
Clear and Draw that refills the Bag gets the same order. Browser check:
~/.devtools/playwright/resurrection-refill-check.js (+ -desktop).

## 2026-11-22 - Hippopotamus takes Orca's KO (Wolf roster)

User: "I'm not sure I would ever choose a Hippo over a Greyhound - the
stats are very similar, and Greyhound has Fast." Vanilla Hippopotamus
(Shell, 4: 3/5, 4/6, 5/7) was Wolf's least-fielded card - a wall on the
aggro team. Simulator, powers on, 400 games/matchup, each card in Hippo's
slot:

| Card | Wolf | Arm | Owl | Eagle | Fielded |
|---|---|---|---|---|---|
| Hippopotamus (vanilla) | 39 | 47 | 50 | 62 | 29% |
| Bull Shark (4, On Attack +2 ATK) | 40 | 45 | 51 | 62 | 42% |
| Army Ant (4, Sacrifice) | 39 | 46 | 51 | 62 | 42% |
| Komodo Dragon (5, Breath Weapon) | 39 | 46 | 52 | 63 | 64% |
| Orca (5, On Field: KO a creature) | 51 | 41 | 47 | 60 | 64% |
| Tasmanian Devil (7, same KO) | 41 | 45 | 51 | 62 | 6% |

Orca is in Set 2 (no painting); its Set 1 stand-in, Tasmanian Devil, is too
expensive to matter on Wolf. **Adopted (user, option 2): Hippopotamus gets
Orca's cost, die and ability** - 5, 2/3, 4/4, 5/5, "On Field: KO a target
creature" - keeping its Shell energy and painting. User also noted set
changes are fine ("a hobby project ... nothing keeping us from breaking
changes between sets").

Live roster with the new Hippopotamus (Shell, not Orca's Claw): Wolf 49,
Armadillo 42, Owl 47, Eagle 60 - turn cap 294. Hippopotamus is fielded in
57% of Wolf's games (was 29%).

Also from the user's first game after this round: Wolf beat the computer's
Eagle 20 to -4 in 9 turns. The Eagle bot never attacked, and twice left a
lone small attacker unblocked that Wolf then pumped +3 after blocks - its
blocking doesn't account for the attacker's Champion pump. Bot-vs-bot
simulator numbers can't see that, so Eagle's 62% leans on bot play.

## 2026-11-22 - Two log fixes: the win line last, and abilities with no target

- "X wins!" now always reads last. Damage to a player ends the game the
  moment it's marked, and a lethal Overcrush (or unblocked hit) logged its
  own line after that, so the user's game read "Wolf wins!" above the
  Overcrush that won it. GameState.LogEvent now slots anything logged after
  the game ends in ahead of the win line.
- A single-target ability with no legal target logs "<card> has no target,
  so it does nothing." (EffectInterpreter.ResolveTarget) - the user's
  Cuttlefish "didn't fire" with only L2/L3 Tardigrades to aim at. "Each"
  effects and a die's effects on itself say nothing. In 240 simulated
  games it fired 80 times: Cuttlefish 62, Osprey 17, Barn Owl 1 -
  Cuttlefish whiffs a lot even with L1 Tardigrades.

## 2026-11-22 - The computer chumps a pumpable lone attacker

The user's Wolf beat the computer's Eagle 20 to -4. Replayed with the new
`tools/GameRecords --bot-reasons` (every bot move with its reason and both
Fields): Eagle "never attacking" was a result, not the cause - by the time
it had creatures it was far behind, and holding blockers was sound. The
cause was turn 5: at 14 life, with a 2/1 Tardigrade on the Field, it let a
lone Wolverine through and Wolf pumped it +3 for 6. Two reasons:
- the block's score counted the attacker's 3, not the pump that a lone
  unblocked attacker will get (DecideBlockers now adds it when there's one
  lane and nothing unblockable elsewhere), and
- a Tardigrade blocker was valued by its stats (a 2/1 "worth" 2.2 after
  the Prep bonus, against 6 life weighted at 0.21 a point). Losing one now
  costs a flat BotPersona.TardigradeChumpCost of 1.0 for every persona -
  the knob existed, used only by the HoldWeakTardigrades experiment.

Simulator (powers on, 400/matchup): Wolf 49 -> 46, Armadillo 42 -> 43, Owl
47 -> 49, Eagle 60 -> 60; turn cap 294 -> 278. Bot-vs-bot can't show the
human-vs-bot gap this closes; the next real games will.

## 2026-11-23 - An online host's view flipped to the guest's after an auto-move

User, playing their son on two phones: "I fielded three Tardigrades and
clicked Done buying and fielding and all of a sudden it switched around
and showed my opponent having the Tardigrades I just fielded." The record
(020022e6) was consistent - the user was the host (Owl, teamA), and it was
their turn. The host's phone keeps BOTH seat tokens (the guest's becomes
the invite link). Declaring no attackers left an empty assign-blockers
step for the guest, and the page's auto-skip answers an empty step with
the owner's token (apiAs) - the host's phone won the race, sent it as the
guest (seq 39, auto), and setGame'd the server's reply, which is addressed
to whoever sent it. The screen became the guest's and showed "waiting for
Great Horned Owl" - itself. Not caused by the coin flip (older than it).

Fix: runQuiet (both pages) keeps yourPlayerId as it was, as vs-computer
already did. Browser check: ~/.devtools/playwright/host-both-seats-check.js.
A stuck game recovers on a reload of the host's page.

Same bug, server side: every request with a seat token records the
caller's account as that seat's owner (PlayerAccounts.SeatUsed), and the
host's auto-move with the guest's token moved the guest's seat - and the
game - onto the host's account (the record showed one account owning both
seats; the son's iPad was a guest). Automatic moves (X-Auto-Move) no longer
claim a seat. The guest's next real move takes it back for this game.

## 2026-11-24 - Auto-pay keeps the energy for your next purchase

User, game 18d54e04 turn 9: 5 energy - Hummingbird [2 Wing], Shell
Tardigrade [2], Shell Tardigrade [1] - bought a 3-Shell Pangolin. Auto-pay
(bot.ts pickEnergy) spent both Shells (exact, no Wild, so it scored best),
leaving 2 Wing that couldn't buy the 2-Shell Hermit Crab. Wing + Shell [1]
pays the same 3 and keeps the Hermit Crab.

Fix: pickEnergy takes an optional list of what else the payer could still
spend energy on (`wants`), and ranks payments first by the most
expensive want the leftover can still afford, then by how many Globals it
keeps payable, then by the old rules (fewest Wilds, best spun-down
leftover, fewest dice). Correction from the user the same day: unspent
energy is NOT lost at end of turn - it stays in the Reserve and can pay for
Globals during the opponent's turn - hence the separate Global count. The mobile Purchase button passes the rest of the unpurchased
roster (minus locked cards), Field costs of rolled creatures in the
Reserve, and Globals. Only for pools of 10 dice or fewer (it re-searches
each candidate's leftover). Desktop pays with dice you pick, so unchanged;
the computer's own payment (BotEnergy) is unchanged too.
Tests: web/tests/pickEnergy.test.cjs.

## 2026-11-24 - Opponent rolls showed extra dice; a bigger KO; Skip Attack's confirm

**"The opponent's dice rolling animation shows way too many dice,
especially if I'm scrolled down"** (user). Three causes, all fixed, found
with `~/.devtools/playwright/opp-roll-scrolled-check.js` (phone viewport,
scrolled to the bottom, counts 3D throws and 2D flights per opponent roll):
- **The same roll thrown twice.** The 2-second poll's fetch could be in
  flight while the computer's move (runBot -> adoptRemote) was adopted;
  it then adopted the same state again, from a stale `gameRef`, and
  threw the same dice a second time - one frame showed 4 dice in the tray
  and ~8 in the air. The poll now drops a result if something else is
  busy or has already shown that version, and adoptRemote sets `gameRef`
  at once instead of after the commit.
- **2D copies of thrown dice.** A remote roll committed the new state and
  started the 3D throw a frame later (rAF), so the commit's flight pass
  (dieFlights.ts) didn't yet know those dice were being thrown and flew
  copies of them from the tray to the Reserve row. It now starts the
  tumble first, as your own rolls already did (both pages).
- **Flights from the wrong place after scrolling.** The flight layer
  corrected remembered positions for `.dkm-scroll`'s scroll, but the page
  scrolls the window, so after any scroll every ghost set off from an
  empty spot. It now counts `window.scrollY` too.
After: never more than one 3D throw at once and no 2D copies of thrown dice.

**KO animation** (user: "could use a more significant animation"). A
KO'd die now takes a hit where it stood (~0.95 s, `dkKoHit`): white
flash and punch outwards, a hard red shake, then it sags, drained -
with a shockwave ring, red shards and a "KO!" stamp (`koBurst`, fixed at
the die's spot), then tumbles off to Prep. Several KOs hit one after
another. The old 0.4 s red shake was in fact never seen: a delayed
flight hid its ghost until it set off, and the KO shake was that delay.
Check: `~/.devtools/playwright/ko-anim-check.js` (fields a creature, then
rewrites the next polled state so it's KO'd; `FREEZE_MS` picks the frame).

**"Skip Attack" then "Done anyway?" entered the Attack Step** (user). The
"creature still fieldable" confirm was shared by both buttons and its
big button always entered the Attack Step. It now remembers which was
tapped: after Skip Attack the big button reads "Skip Attack anyway?" and
the small one "Attack anyway".

## 2026-11-24 - Computer blocks a Rhinoceros smarter; a pause before "You win"

Game 18d54e04 (user: the computer "tried to KO Rhino by blocking with
multiple, but against Rhino that just meant more damage reflected back").
Rhinoceros reflects ALL damage it takes, so each blocker's full ATK comes
back. Replay with `tools/GameRecords --bot-reasons`:
- Turn 19 (Owl 17 life): Hermit Crab forced Hyena (8 ATK) to block Rhino;
  the computer ALSO added Opossum (2 ATK, Deadly) to KO it - 8 + 2 back,
  down to 7. Cause: forced blockers were placed last, so the voluntary
  pass credited Opossum with stopping Rhino's damage that Hyena stopped
  anyway. Now forced blockers go first, their lanes count as covered (no
  voluntary second blocker), and a voluntary blocker whose ATK is lethal
  as reflection is never put in front of a retaliator.
- Turn 21 (7 life): forced Hyena now 10 ATK - lethal on its own, nothing
  could save it. It also spent two Archnemesis Globals for nothing: on the
  Rhino (already being KO'd) and its own Hyena (in no danger). The Global
  (D becomes A) only reduces nothing about reflection - it changes who
  survives. Now used only when it flips a fight: saves one of ours, or
  KOs one of theirs that would otherwise survive (SetDefenseGain).
Tests: DiceKingdomBotTests A_Forced_Blocker_Covers_A_Retaliator_Alone,
Archnemesis_Global_Only_When_It_Changes_A_Fight (both fail on the old code).

**Pause before the game-over screen** (user: "a second or two pause at the
end when damage resolves"). GameOverOverlay waits 2.2 s when the game ends
during play (the last KO takes ~1.5 s); a game already over when the page
opens shows it at once. Check: `~/.devtools/playwright/gameover-pause-check.js`.

## 2026-11-25 - The computer's chump expected a KO the damage split never gives

Game e1df2399 turn 7 (user screenshot: "why did [it] block like this?").
The computer (Wolf, 16 life) had one 2/1 Tardigrade; Eagle attacked with
Chipmunk 3/4 + Tardigrade 2/1 in one lane and Phoenix 4/5 + Tardigrade
1/1 in another. It chumped the Phoenix lane: two attackers = Overcrush,
so it stopped 1 damage and lost the Tardigrade. Its BlockScore assumed
the blocker could KO any attacker it was strong enough to (the 1/1), but
a blocker's damage goes down the lane in declaration order, lethal-first
(CombatEngine.AutoSplit) - all 2 went into Phoenix. BlockScore now uses
the same split (KilledByBlocker); replayed, it declines that block.
Test: A_Chump_Does_Not_Count_On_A_KO_The_Damage_Split_Wont_Give_It.
Settled (user, same day): the automatic split is deliberate - in Dice
Masters the player decides where damage goes; Dice Kingdom splits it
automatically to simplify the interaction. Keep it.
A Deadly blocker KOs EVERY attacker in its lane (engagement is per lane,
CombatEngine), so KilledByBlocker returns all of them for Deadly and
BlockScore counts each - the old scorer only credited the single most
valuable one (and the first version of this fix wrongly limited Deadly to
the attackers its damage reached).

## 2026-11-25 - The computer blocks to survive

Game e1df2399 turn 9 (user screenshot: "another questionable blocking
strategy, because it meant death"). The computer's Wolf at 7 life; Eagle
attacked with two Overcrush lanes - Phoenix 4/5 + Tardigrade 1/1 (5) and
Chipmunk 2/4 + Tardigrade 2/1 (4). It chumped each with a 1-DEF Tardigrade
(4 + 3 through = 7, dead) and left Wolverine 2/3 and a 1/1 home. The
planner picks at most one blocker per lane and never checked the whole
plan against its life. Now, when the plan lets lethal damage through,
SurvivingBlocks tries every assignment of its blockers to lanes (ganging
up included; forced blockers always block; MinBlockers lanes get none or
enough) and takes the one that survives losing the least, then taking the
least damage (BlocksLetThrough: unblocked lanes, Overcrush past the
blockers' D, reflection from a retaliator, Wolf's pump on the worst lane).
Replayed: "Block 3 - all it takes to survive." Test:
Blocks_To_Survive_Two_Overcrush_Lanes (runs the real combat; the old
code ends at 0 life).

## 2026-11-25 - No style swings into a free kill

Game 7e9ce89c turn 12 (user: "I have two that can block with no
consequence, why KO your Tardigrades for no reason?"). The boss (The Fire
Ant Colony) plays BotStyles.Aggressive, and Aggression 2 skipped
WorthSwinging's free-kill check (a blocker that KOs the attacker and
survives) - so two 2/1 Tardigrades swung into 1/4 Cuttlefish. Aggression
now only governs trades; no persona swings into a free kill (lethal
alpha strikes are decided before that check). Test:
Even_An_Aggressive_Bot_Does_Not_Swing_Into_A_Free_Kill.
tools/GameRecords now replays a boss seat with its boss's Style (found by
its team - records don't name the boss); it used the default style, which
hid this.

## 2026-11-25 - Rosters keep cards whose dice are all bought

User: a Tasmanian Devil on the board "does not show up on my opponent's
roster". It's the Fire Ant Colony boss's DPS027 (one copy). Both pages
built the roster from Unpurchased dice only, so a card dropped off once
its last die was bought - a boss's one-copy cards right away, and anyone's
card bought out. Rosters now list every card the owner has, sold-out ones
last at 0 left (dimmed on mobile; desktop already drew a card with no
dice for Pangolin's naming). Check: ~/.devtools/playwright/roster-soldout-check.js.

## 2026-11-25 - A die's card text shows wherever you tap it

User: tapping an opponent's die showed its name and stats "but not the
ability"; their own dice did. The mobile inspect panel only showed card
text for dice on the Field, in a pile/buy panel, or a Reserve die showing
a body - dice attacking or blocking (Attack Zone), where you usually look
at the opponent's, were left out, as was a Reserve die on an energy face.
It now shows for any die with a card; the level-faces strip also covers
the Attack Zone. Check: ~/.devtools/playwright/opp-ability-check.js
(wait for the first-player coin flip before tapping - it covers the board).

## 2026-11-26 - A rebuilt boss battle keeps the boss's name

User: mid-game, The Fire Ant Colony "turned into Custom Team". A game the
server forgot (restart/deploy/idle instance) is rebuilt from its record
(GameReplayer.Restore); the record has the boss id (so its style and
rewards came back), but the rebuild named every Champion-less seat
"Custom Team". PlayersOf now gives teamB the boss's name when the record
names a boss. Test: The_Server_Plays_A_Boss_Battle_And_It_Replays now
also restores on a fresh server and checks the name.

## 2026-11-27 - The computer swings an On Attack remover, and targets lockouts

Game 6243b9b2 turn 8 (user: with "my L1 Pangolin blocking my opponent
from buying their win condition, seems like they perhaps should have
attacked with Cuttlefish?"). Yes: Cuttlefish's On Attack spins a level-1
opposing creature to energy - it would have removed the Pangolin and
freed the Basilisk. The attack decision only weighed an attacker's ATK
(1 into 20 life) against keeping it home to block, so it held. Now:
- OnAttackRemovalValue: an attacker whose On Attack spins to energy or
  KOs an opposing creature swings (if it's otherwise safe) when the best
  target is worth at least the attacker itself.
- LockoutValue: a die locking its opponent out of a card (Pangolin) is
  worth the locked card's cost + 2 extra as a target - so the spin takes
  the Pangolin over a Musk Ox worth more on stats.
Replayed: "Attack with 2" (Magpie + Cuttlefish). Test:
Swings_An_On_Attack_Remover_At_A_Pangolin_Lockout. Simulator win rates
unchanged within ~1 point.

## 2026-11-27 - A die spun to energy doesn't tumble like a roll

User: the computer's Cuttlefish now swings (the fix above worked), but the
spun Pangolin "had a rolling effect... that implies randomness".
SpinToEnergy moves a fielded die to the Reserve (LeaveFieldIfEnergy), and
remoteRolledIds counted every arrival in the Reserve as a roll. It now
skips a die whose spin record (lastSpin.seq) is new in that update - it
was spun, not rolled - so it just flies to the Reserve. Test in
web/tests/dieMotion.test.cjs.

## 2026-11-27 - Archnemesis reads the real Attack

User: "Archnemesis action seems to be using printed attack instead of
actual attack, should be the latter." StatOf deliberately reads the BASE
stat (printed + applied modifiers, no ongoing auras - the 2026-08-24
ruling for ported Dice Masters cards), so Hyena's "+1 per weak creature"
and Cape Buffalo's aura were left out. New StatKind.CurrentAttack
(continuous-inclusive, captured at bind like the others) - Archnemesis's
fight and its Global's "D equal to its A" use it; every other card keeps
the base reading. Test: Archnemesis_Fights_With_The_Real_Attack.

## 2026-11-27 - Damage flies to the player it hits

User: "Might be nice to have some kind of animation showing the damage to
each player." The life badges already flashed and floated "-N" (MatCard),
but in combat you're scrolled to the Attack Zone with one or both badges
off screen. damageFlights.ts (mobile): when a player's life drops, each
lane chip that read "N to face" for them in the previous commit sends a
"-N" flying from the lane to their life badge, or to the screen's edge
toward it when the badge isn't fully in view; then a callout at that edge
("You -5", "Golden Eagle -3", green "+N" for a gain) when the badge is out
of view. Chips carry data-face-damage/data-face-side, badges
data-life-side. Check: ~/.devtools/playwright/damage-fly-check.js
(FREEZE_MS freezes the page that long after the first hit; H=600 TOP=1
for the off-screen callout).

## 2026-11-27 - Mutation back to the original wording

User: "I wonder if we simplified Mutation in the beginning? The original
does not specify 'your.'" We did: the 2026-09-26 Champion actions were
"trimmed to the closed vocabulary", and the original - "Swap target
character die in the Field Zone with target non-sidekick character dice in
that player's Used Pile" - needed a target relative to an earlier pick.
Now: "Swap a fielded creature with a non-Tardigrade creature die in its
owner's Used Pile. It comes in at level 1 (no On Field)." Either player's.
- TargetFilter.SameOwnerAs (dice owned by the bound die's owner) and
  TargetFilter.RequiresMatch (a pick only offered if a partner pick
  exists - no swap-out without a swap-in, else it's a free removal).
- AbilityPreview's paired-pick check now binds each candidate first pick
  before testing the second (it reported "would have no effect").
- MoveDie choices now carry their effect (PendingChoice.Effect).
- Computer: BestSwap weighs every legal pair on both sides - its own die
  for a better level-1 swap-in, or one of yours (a Rhinoceros; a Pangolin
  locking it out counts extra) for the weakest die in your Used Pile - and
  plays Mutation when the best gains 2+.
Tests: Mutation_Swaps_An_Opposing_Creature_With_One_From_Their_Used_Pile,
Mutation_Swaps_Out_An_Opposing_Rhinoceros_For_Their_Weakest. Simulator:
Owl +~1.5 points; Mutation 0.3-0.8 uses a game. (DPS009, the ported Dice
Masters card, still has the cut-down version - not on any Dice Kingdom team.)

## 2026-12-06 - Target pickers say what the tapped die is; Osprey says "Used Pile"

User: Osprey's On Attack pick from the Used Pile showed only symbols -
"it would be nice when I click on the die if it would tell me which die
it is and the ability"; and its text said "discard", which isn't a dice
word. The mobile ChoiceSheet now shows the last-tapped die's name, cost,
level faces and ability under the tiles (every target picker, not just
Osprey's). Osprey: "On Attack: move a die from your Used Pile to your Prep
Area.", with a pick prompt saying the same. Check:
~/.devtools/playwright/choice-detail-check.js.

## 2026-12-06 - The computer doesn't KO a die back into its On Field

User: the computer's Hummingbird ("On Field: KO a target creature") KO'd
the user's Phoenix - highest stats - but a KO'd die goes to its owner's
Prep Area, is rolled next turn and can be fielded again, firing its On
Field again; Phoenix's ("1 damage per energy symbol in your Reserve") was
the user's win condition, so it should have been "trapped" on the Field.
Target value for a choice that KOs (a Ko, or damage at least the die's
remaining D) now subtracts OnFieldRecycleCost: per On Field ability, 1 +
2x its player damage (4 assumed when variable), 4 for a KO, 2 otherwise.
Archnemesis fights (BestFight) count it too. Ko picks now carry their
effect (PendingChoice.Effect). Game 2461d07a ran Nov 28 - Dec 6 across
deploys and drifts on replay at move 44, so the test rebuilds the spot:
A_KO_Does_Not_Recycle_An_On_Field_Win_Condition (Osprey over Phoenix).

## 2026-12-24 - Daily Puzzle

User: a "daily challenge" - maybe "a game already in progress where you
have to figure out how to win". Built as a win-this-turn puzzle, plus an
animal fact and 10 coins for solving it (user: "We could also give them
10 coins after the animal fact").
- **Puzzles** (`src/DiceFight.V2/Data/DailyPuzzles.cs`): a board mid-game -
  your turn, Main, your Reserve already rolled - built on a normal deal by
  `PuzzleBoard` (Field/Reserve/UsedPile one die at a time). One a day by
  UTC date, cycling (`ForDate`). Each has a title, a goal line, a hint, and
  an animal fact. The opponent gets no energy and no Champion power on
  your turn, so it only blocks (and answers its own choices).
- **Engine**: `GameState.LastTurnNumber` - the turn after it never starts:
  ClearAndDraw ends the game for the player whose turn it would be ("Out of
  turns"). At turn start, not Clean Up, so end-of-turn abilities (Basilisk)
  still count. `GameState.EndGame(winner, message)`.
- **Fairness, proven** (`src/DiceFight.V2/Puzzles/PuzzleSolver.cs`): searches
  every line of yours - fields (each distinct way to pay), action dice,
  Globals, your Champion power, every attack arrangement (lanes as ordered
  lists), your own picks - against EVERY block and every pick the opponent
  is asked for, replaying each position from the puzzle through BotDriver.
  A puzzle must be solvable, and NOT solvable with `tricks: false` (just
  attacking). `tests/DiceFight.V2.Tests/DailyPuzzleTests.cs` checks all;
  `tools/PuzzleCheck` prints each one's winning line (`dotnet run -c
  Release [id]`) - use it when writing new puzzles. Each solves in < 1 s.
- **The first seven**: Free Bird (Eagle's free field + Peregrine Falcon's
  KO + a stacked Overcrush lane), Thick Skin (Archnemesis's Global drops a
  blocking Rhinoceros's D to its A under an Overcrush Grizzly), Forced
  March (Hermit Crab forces their Elephant to block a lone Rhinoceros),
  Pack Hunter (stacked lane + Wolf's pump after blocks), Mutation (swap
  their Elephant for their Cuttlefish), Silent Partner (Barn Owl stops a
  blocker + stacked lane), Hungry Hippo (Hippopotamus KOs the right
  blocker). Ruled the same day (user): "a 0 defense should KO a creature on
  its own" - KoDiceOutOfDefense no longer needs damage > 0 (no printed face
  has 0 D; it's for effects that bring one there). That made the eighth
  puzzle work: Hard Shell (Archnemesis's Global on a 0-ATK Box Turtle KOs
  it). Test: A_Creature_At_0_Defense_Is_KOd_Without_Damage.
- **Server**: `api/v2/puzzles/today` (the tile: title, goal, solved today)
  and `today/play` (a new game, the server plays teamB like a boss -
  `V2GameSession.PuzzleId`/`ServerPlaysTwo`). Records carry `PuzzleId`, and
  a forgotten puzzle game is rebuilt from the puzzle's board
  (GameReplayer.InitialState). Mode "puzzle"; solving pays
  `PlayerAccounts.PuzzleCoins` (10) once per UTC day
  (`PlayerCollection.PuzzleSolvedDate`), and no regular game coins.
- **Page (mobile)**: a teal Daily Puzzle tile on the home screen; an intro
  sheet with the goal when a puzzle opens (the follow-the-action scroll
  hides the top banner), a banner with the goal and a "Show a hint"
  button; game over reads "Solved!" with the animal's painting and fact
  and "+10 coins" (or "already yours today"), or "Not this time" with Try
  again. Check: `~/.devtools/playwright/daily-puzzle-check.js` (plays the
  day's line through the API as the page's seat; GIVE_UP=1 for a miss).

## 2026-12-24 - The page tells browsers to check for updates

User (iPhone, the site installed to the Home Screen): no Daily Puzzle tile
after the deploy - the app still showed the page from before. The HTML was
served with no Cache-Control, so the browser guessed how long its copy
stayed fresh, and the installed app kept the old page (and the old bundle
it names). Program.cs now sends `Cache-Control: no-cache` for HTML (and the
manifest) - revalidated every load, a 304 when unchanged - and `public,
max-age=31536000, immutable` for Vite's content-hashed /assets/ files.
A phone already holding the old page may need one manual refresh (close
the app fully, or clear the site's data) to pick up the first copy with
the new header; every update after that arrives on its own.

## 2026-12-25 - Packs you open yourself, fuller sound, a way home from Team Builder

User: no obvious way home from Team Builder; the pack reveal "still feels a
little lackluster and the sound effects rather simplistic".
- **Pack opening** (`PackOpening.tsx`, out of PacksPage). It used to play
  itself: six thumbnails on a fixed beat, a Super Rare no differently from a
  Common. Now: tap to tear the foil (the light that spills out is the colour
  of the best card inside), then one big readable card at a time, a tap
  apiece; the lucky one is last and holds its breath (the same 0.95 s
  whatever it is). Rares and Super Rares get rays, sparks and a flash, a
  Super Rare a shake; then all six as before. Taps during a big reveal are
  ignored for 1.1 s so it can't be skipped by accident. Skip and Quick open
  stay. New card backs (gold paw on dusk purple). The card frame's right and
  bottom edges are no longer cut off.
- **Sound** (`synth.ts`, `sound.ts`): everything goes through a small room
  (reverb) and a limiter; clips vary slightly in pitch; recipes made in the
  browser add weight and air under them, and are the whole of the fanfares
  (rare, super rare, win, lose - all D major), whose old clips are gone.
  New: big hit (5+ life at once), tear, riser, slide, uncommon. The first
  tap of a visit wakes audio and preloads the clips; iOS's "interrupted"
  state is woken too. Tuned by measurement, not by ear.
- **Home**: Team Builder has a Home button in a bar that stays in view, back
  to whichever home screen you came from (`router.lastHome`); the menu's
  "Start a Game" reads "Home" in Dice Kingdom.
- Checks in ~/.devtools/playwright: pack-film.js (contact sheet),
  pack-flow-check.js (every way through), sound-render.js (loudness table),
  nav-home-check.js (every side page has a way back in view).
- **Burst marks** (same day): seven cards printed them raw (Thorn Shot,
  Pounce, Frenzy, Circle Up, Stare Down, The Den, and Grooming's lone
  "**"). `splitKeywordText` now shows "*/**" as "✦ Burst:" and "**" as
  "✦✦ Double burst:", as the dice mark their faces, with a tap for what it
  means - everywhere card text appears, the older game included. The data
  is unchanged, and a lone "*" stays (some source cards use it as a
  bullet). Check: burst-text-check.js.
- Noticed, not done: Basic
  Actions have plain silhouettes for art; Daily Puzzle isn't on desktop.

**2026-12-25: the Daily Puzzle changes at 4 am US Central** (user: "middle
of the night US time, like 4am central"). `DailyPuzzles.DayAt` gives the
puzzle's day, following daylight saving; both the puzzle and its 10 coins
use it. The daily coins and the per-day game coins still reset at midnight
UTC.

**2026-12-25: solid corners on the home page's dice.** The user saw the
background through them: the rounded faces leave a gap where three meet.
`.dkh-die-core`, a square-cornered cube 1.5px inside the faces, fills it.
Check: home-dice-check.js (in ~/.devtools/playwright).

**2026-12-25: the cards themselves** (user: "The pack opening is improved,
but I think we can do better. The cards themselves look kind of plain").
`FullArtCard` was a dark box with a coloured line. Its styles are now their
own file, `fullCard.css` (sized in cqw, so one design from 80px to 340px
wide; the per-page small-type overrides are gone):
- a bevelled metal rim by rarity (pewter, emerald, sapphire, gold; bronze
  for Basic Actions) round a body in the card's energy colour;
- the cost on a die, the ability on parchment, each level on a die face;
- a Super Rare's picture fills the whole card;
- foil is a band of light passing over, not a rainbow laid on the art;
- no painting: the animal in cream on a burst of its energy, not black.
It's used by the pack reveal, the final six, the collection and its
close-up. Checks: pack-faces.js, collection-cards-shot.js, pack-flow-check.js.

## 2026-12-25: the field journal - a new look for the mobile game

The user's son: the app "looks like AI slop". Fair: dusk gradients, sun
rays, gold bubble letters, a differently coloured jewel for every tile, and
a match screen of thin outlines on dark grey. A mock-up of a naturalist's
journal got "big thumbs up from two boys, so let's go with it".

**The idea.** What only this game has is the family's drawing and photos and
the 200-year-old plates; everything else is made to suit them. Paper, ink,
walnut, felt, bone. A match is played in a specimen drawer: sheets of paper
on a table, dice in felt-lined compartments, notes in red pencil.

**Rules for anything new on these screens**
- No gradients as decoration, no gloss, no rays, no glow (a Rare's light on
  the table is the one exception), no round corners on paper (dice: yes).
- Colour is ink: Claw red, Shell green, Wing blue, Eye purple, on paper.
  Red is also "press this". One filled button to a screen where possible.
- Faces: `--display` (IM Fell Double Pica, a real 17th-century type) for
  names and buttons, `--body` (Libre Caslon Text) for sentences, `--typed`
  (Special Elite) for labels. Sentence case, no letter-spacing.
- Digits come from Old Standard TT Bold ("Journal Digits", a cut-down file
  in assets/journal): the old type's 1 reads as an I.
- Both themes are paper: the dark one is the same page by lamplight.

**Where it lives.** Tokens for `.dk-mobile` and `.dkp` in dicekingdom.css;
mobilePlay.css (the match), mobileHome.css (home, setup), kingdomPages.css
(packs, bosses, rules, account), fullCard.css. Textures and Champions in
assets/journal (CREDITS.txt). `DieCube` takes its material from `--die-*`
and the 3D dice from `--bone`, so the desktop's dice are unchanged - as is
the desktop start page and match, and the Team Builder.

**Stand-ins until there's family art** (`championArt.tsx`): the Armadillo,
Eagle and Owl are cut from old plates. Drop a cut-out .webp over the old
file to replace one. Also wanted: a hand-lettered name, energy symbols.

**Dice symbols.** 44 of the hand-made glyphs (the Grizzly was an M, the
Rhinoceros a bent line) are now outlines traced from the card paintings
(`tracedOutlines.ts`); the ones that already read as their animal stay.

The home lost the fan of cards and the two dice to roll; the Champion you
last played stands on the Quick Match block instead.

Checks in ~/.devtools/playwright: match-tour.js (every match state),
home-shot.js, side-tour.js, pack-faces.js, throw3d-shot.js, desk-shot.js
(THEME=dark, W=320).

**2026-12-26, first notes on the journal look** (user, on their phone):
- *Globals "take up too much space.... especially once we might have more of
  them"*: on mobile each is now its name and cost in a line that wraps
  (dark = usable now), and tapping one opens a single panel under them with
  its text, why it can't be used, or Cancel / Use. About 145px became 50;
  six fit in 94. The desktop rail is as it was. Check: globals-slip.js.
- *"chipmunk icon looks like a monkey"*: redrawn from its painting.
- *"Does the KO animation need a stylistic upgrade?"* It did (white flash,
  neon glow, outlined Anton): now a red rubber stamp comes down on the die,
  with ink spatter and chips of bone. Same timing. Check: ko-look.js.
- *"It seems like it might be going twice? I see it slanted and then also
  horizontal"*: the stamp's animation didn't hold its last frame, so after
  fading it showed again, untilted, until the burst was removed. Check:
  ko-after.js.

## 2026-12-26 - The computer traps an On Field win condition

User (game 9d918104): they attacked with Phoenix (On Field damage, their
win condition); "the bot would block to knock it out, which meant I could
field it again next turn. It should want to block without KOing it,
trapping it in the field". The 2026-12-06 change taught only targeted KOs
about OnFieldRecycleCost; blocks still counted a KO at full value.
- `TrapValue` in BlockScore: KO'ing an On Field attacker costs its whole
  recycle cost; blocking it and leaving it alive earns 0.2 of it, if the
  blocker lives. Staying alive still comes first.
- A Rhinoceros won't join a lane if its damage would free what's trapped,
  and Archnemesis's Global (SetDefenseGain) counts the recycle cost.
- On that game's two blocks: Hyena 6/6 -> Cuttlefish 1/4 (turn 15) and
  -> Magpie 3/6 (turn 17). In self-play it's even with the old bot (50%,
  4,800 games at each of four strengths): bots don't build around Phoenix.
- GameRecords: --all-seats also lists what today's bot would do differently
  from the bot that played, and disagreements say who blocks whom.

**2026-12-27** (user: "Giant centipede art looked like a Chinese dragon.
Also, with the new look let's make the packs look like manila envelopes"):
- Giant Centipede's art was a face from a Japanese print of a centipede
  monster; now Scolopendra heros from an 1865 American plate (CREDITS.txt).
- `Envelope` (kingdomArt.tsx) draws a pack everywhere: the home, the Card
  Packs page, the opening. Opening one: the string slips off, the flap goes
  over, the cards come up, the envelope drops away (1.15 s, was 0.78).
- The light out of the pack in its best card's colour had never shown - a
  closest-side gradient centred on its own edge has no size. It does now.
- The sparks are in the journal's colours. Check: envelope.js.
- **The envelope again, and cards that come out of it** (user, same day:
  "it could be more like the style around it - still looks a little
  cartoonish. And instead of flipping the cards, could we have them come out
  of the envelope as they are revealed?"). It's rendered paper now
  (tools/art/envelope.py: fibres, folds, shadows, twisted string), in layers
  that `envelope.tsx` stacks. Opened, it drops to the foot of the screen and
  stays: each card rises between its back and its front, face up; the
  caption and the pack so far are written on the front. A Rare or Super Rare
  comes slowly - its rim first, a pause - and the glow, its name and its
  picture in the row wait until it's out. Nothing flips any more: Quick
  open, Skip and trades slide their cards into place too.
- **A seen card goes into its square** (user, same day: "a little weird that
  they just shoot out into nowhere when you tap for the next card. Could it
  shrink down to the smaller square at the bottom keeping track?"): on the
  tap the card shrinks to its own square in the row, which stays empty till
  it lands and gives a small bump. The last one too, then all six. Check:
  putaway.js.

## 2026-12-27 - Learn to play

User: "this game will make no sense to most people. And they aren't going to
read instructions, we need to walk them through a tutorial", and then: "I'd
start in the middle of a game where dice have already been purchased. That
way they can see that the die that they are buying won't actually be used
right away... a lot like the daily puzzle."

- **One short game, joined in the middle** (`Data/Tutorial.cs`), about two
  minutes. Turn one: draw, roll, reroll a dud, field Honey Badger (On Field
  KOs a Tardigrade), buy Grizzly Bear, attack with Wolverine (On Attack) and
  a Tardigrade. Their turn: block. Turn two: the Used Pile refills the Bag,
  the bear comes out, and its Overcrush wins it.
- **Nothing is faked.** A normal game on a chosen seed (`Tutorial.Seed`)
  against the usual computer. `Tutorial.Next` says what to do and why at
  each point. TutorialTests plays it as told and checks every beat; if a
  rule, a card or the bot changes the story it searches for a seed that
  still tells it and names it in the failure.
- **The guide** (`TutorialCoach.tsx`): a slip of paper with a sentence or
  two, and a red pencil ring round the one thing to tap. Other taps only
  nudge the slip (the menu and keyword meanings still work). Globals, the
  Champion's power, rosters and Skip Attack are hidden.
- **The way in**: a browser with no games gets "Learn to play" as the home's
  big button, with "I know Dice Masters. Start a match" under it. Anyone
  can take it from How to Play ("Learn by playing").
- Winning pays the price of a pack, once per player. The Champion is lent:
  no starter dice for it.
- **Bot fix found on the way**: it planned its blocks around Champion powers
  even on the first turns, when they're locked, so it wouldn't block Wolf
  early for fear of a pump that couldn't come (`ChampionPowers.Unused`).
- An unfinished puzzle keeps its name in the home's Continue list.
- Checks: tutorial-walk.js (taps only what's ringed, home to first pack; at
  320, 375 and 390 wide, both themes), tutorial-edges.js.
- Not taught yet: Globals, Champion powers, Basic Actions, stacking lanes,
  energy types. Next: watch someone new play it without helping.
- **After the first look** (user, 2026-12-27):
  - Players never see the name of the game this one grew out of ("just to be
    safe"): gone from the home, the rules pop-up, the alpha page, and the
    public card reference (its source column and original keyword wording
    are stripped by `ForSite` in tools/CardCatalogDocs, which refuses to
    write the page if a mention is left; the repo's copy keeps them).
  - The tutorial's reroll is a plain one-energy face, "so as not to confuse
    with the one die face that has stats and energy". (The seed is in Tutorial.cs.)
  - **The turn lives in the bottom bar** ("the big red button seems like I
    should click it, so I end up doing that when I shouldn't"): the five
    phases moved down from the header, over the button that moves through
    them. Red now only means "do this" (Draw four, Roll, Reroll, Confirm
    target). A button that ends something - Keep these dice (was To
    Reserve), Done buying & fielding, Attack with 2 / Don't attack, Block
    with 1 / Don't block, Resolve Damage, Pass - is an outline with an
    arrow, at the right, the same height so the bar never moves. Skip Attack
    is an underlined word. The header is one line, which
    makes up for the taller bar (about 10px more board on an SE).
  - "Phase" for Draw / Roll / Main / Attack / End in everything a player
    reads; "step" is left for the parts inside one (attackers, blockers,
    actions). Checks: turnbar-check.js (320 and 375).
- **Second look** (user, same day: "I like the green better than the red for
  buttons - generally red means something is wrong to me", "compact that area
  as much as possible"):
  - Every press-this button is green now (match, setup, side pages, end
    screen), and so is the "Your turn" flag. Red is left for damage, Claw
    energy and the pencil.
  - The bottom bar is as short as a 44px touch target allows: phases 28px,
    button 44px.
  - The tutorial says "randomly draw 4 dice". It also stops twice to explain,
    with a "Got it" (`TutorialStep.First`): the KO'd Tardigrade goes to
    their Prep area, and on their turn it's ringed as the fifth die they
    roll. The opponent waits while that's up. Your own Tardigrade back from
    Prep is pointed out too.
  - The opponent's turn said "Reroll" before they had rolled. Fixed.
- **The tutorial goes at the reader's pace** (user, same day: "moves a little
  fast for someone trying to follow what's going on"): the note waits 1.1 s
  after each change, 2.2 s after a roll, KO or damage. More "Got it" stops:
  what Wolverine's On Attack does before it attacks (its damage popped up
  unexplained), the damage when it lands, three on their turn, and what your
  block did. About 40 s longer for the script that plays it.
- What's about to happen is said in the future ("it will hit them for 2").
- The page's own scroll could leave the attackers under the note on a real
  phone; the guide checks again after scrolling.
- Open: a more animal word for the Prep Area.
- **"Keep them all" has to be good advice** (user, 2026-12-28: two creatures
  costing 2 each and only 3 energy, "you might as well re-roll one of
  them"). TutorialTests now requires turn two's energy to pay for every
  creature rolled. The seed search runs in parallel, over 3 million seeds.
- **Damage before its explanation** (user, 2026-12-29: "it shows two damage
  notifications before showing the explanation text"):
  - A bug in every match: any life lost while the lanes were showing "2 to
    face" sent each lane's number flying, so Wolverine's On Attack looked
    like two hits of 2. They fly only as the fight resolves now
    (damageFlights.ts).
  - After your block the lesson stops to say who will do what to whom, and
    who survives, before the damage lands.
  - Check: tutorial-damage.js lists every damage notice and note in order.

## 2026-12-30 - Refusals you can see, and fewer of them

User: an error on the Mutation puzzle "was off-screen so they didn't see it.
Also, it's hard to read."

- It was `position: sticky` inside `.dkm-scroll`, which doesn't scroll (the
  window does), so it never stuck; and it kept the old dark box under the
  journal's dark red ink. A refusal is now a red strip along the top of the
  bottom bar, pale text, with an x; the next move clears it too.
- **An action die or Global that would do nothing isn't offered.** The state
  carries `DoesNothing` (id -> why) for whoever has priority; Use is greyed
  with the reason beside it. Same check the engine refuses by
  (`TurnEngine.ActionDoesNothing` / `GlobalDoesNothing`).
- The reason is in a player's words, no rule numbers.
- **And the refusal was wrong** (user, same day: Mutation "should also be able
  to be used in the Global/Action step after attackers and blockers are
  declared"). The Attack Zone is part of the Field Zone (1.5.6.1), its dice
  are legal targets for "Field Zone" (3.3.5), and a die swapped in for an
  attacker or blocker takes its place (3.11.2). Mutation only looked at the
  Field. Now it reaches both, and `MoveDie.SwapFor` hands over the lane, the
  attack order and the blocks (`CombatAssignment.Replace`).
- Check: error-bar.js.
- The Mutation puzzle has a second answer now: attack first, then swap
  whatever Elephant is blocking with. Still no win without Mutation
  (tools/PuzzleCheck). Check: mutation-after-blocks.js.
