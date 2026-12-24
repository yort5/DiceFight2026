using DiceFight.V2.Bot;
using DiceFight.V2.Data;
using DiceFight.V2.Model;
using DiceFight.V2.Model.Effects;

namespace DiceFight.V2.Puzzles;

public sealed record PuzzleMove(string PlayerId, BotDecision Decision);

// Solvable: some line of yours wins whatever the opponent does. Line: one
// winning line (the opponent answering with its first option each time).
public sealed record PuzzleSolveResult(bool Solvable, IReadOnlyList<PuzzleMove> Line, long Nodes);

// Proves a Daily Puzzle (Data/DailyPuzzles.cs) is fair: searches every line
// of yours - what to field and with which energy, action dice, Globals, your
// Champion power, every way to declare attackers, answers to your own
// choices - against EVERY opponent answer: every way to block, every pick
// they're asked for. Their priority windows are a pass (a puzzle gives them
// no energy) or whatever the computer would do. Each position is rebuilt
// from the puzzle by replaying its moves through BotDriver, so it walks the
// real rules; a move the engine refuses is simply not an option.
//
// `tricks: false` takes away everything but attacking (and your choices):
// a puzzle must not be solvable that way.
public static class PuzzleSolver
{
    private const string You = PuzzleBoard.You;
    private const string Them = PuzzleBoard.Them;

    private enum Outcome { Win, Lose, Illegal }

    public static PuzzleSolveResult Solve(PuzzleDef def, bool tricks = true, long maxNodes = 3_000_000)
    {
        var search = new Search(def, tricks, maxNodes);
        var path = new List<PuzzleMove>();
        var won = search.Eval(path) == Outcome.Win;
        return new(won, won ? search.Line : [], search.Nodes);
    }

    private sealed class Search(PuzzleDef def, bool tricks, long maxNodes)
    {
        public long Nodes;
        public List<PuzzleMove> Line = [];

        // The position after `path`, or null if the last move was refused.
        private (GameState State, BotDriver Driver)? Replay(List<PuzzleMove> path)
        {
            var state = DailyPuzzles.Build(def);
            var driver = new BotDriver(state, new Random(1));
            foreach (var move in path)
            {
                try { driver.Apply(move.PlayerId, move.Decision); }
                catch (InvalidOperationException) { return null; }
                catch (ArgumentException) { return null; }
            }
            return (state, driver);
        }

        public Outcome Eval(List<PuzzleMove> path)
        {
            if (++Nodes > maxNodes) throw new InvalidOperationException($"Puzzle search passed {maxNodes} positions.");
            if (Replay(path) is not { } position) return Outcome.Illegal;
            var state = position.State;
            if (state.IsGameOver) return state.WinnerId == You ? Outcome.Win : Outcome.Lose;
            if (state.ActivePlayerId != You) return Outcome.Lose; // your turn is over

            var owner = BotDriver.DecisionOwner(state);
            var options = owner == You ? YourOptions(state) : TheirOptions(state);
            var anyLegal = false;
            foreach (var option in options)
            {
                path.Add(new(owner, option));
                var result = Eval(path);
                if (result != Outcome.Illegal) anyLegal = true;
                if (owner == You && result == Outcome.Win)
                {
                    if (Line.Count < path.Count || !Line.Take(path.Count).SequenceEqual(path)) Line = [.. path];
                    path.RemoveAt(path.Count - 1);
                    return Outcome.Win;
                }
                path.RemoveAt(path.Count - 1);
                if (owner == Them && result == Outcome.Lose) return Outcome.Lose;
            }
            if (!anyLegal) return Outcome.Lose; // stuck - shouldn't happen
            return owner == You ? Outcome.Lose : Outcome.Win;
        }

        // ---- Your options

        private IEnumerable<BotDecision> YourOptions(GameState state)
        {
            if (state.PendingChoice is { } pending)
            {
                foreach (var pick in Picks(pending)) yield return Answer(pick);
                yield break;
            }
            if (Priority.IsWindow(state))
            {
                if (tricks)
                {
                    if (state.CurrentStepId == StepIds.Main)
                        foreach (var field in FieldOptions(state)) yield return field;
                    foreach (var other in Tricks(state)) yield return other;
                }
                yield return new BotDecision(BotActionKind.Pass, "pass");
                yield break;
            }
            if (state.CurrentStepId == StepIds.SelectAttackers)
            {
                foreach (var lanes in Declarations(state))
                    yield return new BotDecision(BotActionKind.DeclareAttackers, "attack") { AttackerLanes = lanes };
                yield break;
            }
            if (DiceKingdomBot.Decide(state, You) is { } forced) yield return forced;
        }

        // Field each creature in your Reserve, paying each distinct way.
        private static IEnumerable<BotDecision> FieldOptions(GameState state)
        {
            var reserve = state.DiceIn(You, Zone.ReservePool).ToList();
            foreach (var die in reserve.Where(d => state.GetCurrentFace(d)?.Character is not null))
            {
                if (ChampionPowers.CanFieldFree(state, You))
                    yield return new BotDecision(BotActionKind.Field, "field free") { DieId = die.Id, Free = true };
                var cost = QueryEngine.GetFieldingCost(state, die);
                foreach (var pay in Payments(state, reserve.Where(d => d != die).ToList(), cost, null))
                    yield return new BotDecision(BotActionKind.Field, "field") { DieId = die.Id, EnergyDieIds = pay };
            }
        }

        // Action dice, Globals (each distinct payment) and your Champion power.
        private static IEnumerable<BotDecision> Tricks(GameState state)
        {
            var reserve = state.DiceIn(You, Zone.ReservePool).ToList();
            foreach (var die in reserve.Where(d => state.GetCurrentFace(d)?.Kind == FaceKind.ActionFace))
                yield return new BotDecision(BotActionKind.UseAction, "action") { DieId = die.Id };
            foreach (var cardId in state.Dice.Where(d => d.CardId is not null).Select(d => d.CardId!).Distinct())
            {
                var abilities = state.CardCatalog[cardId].Abilities;
                for (var i = 0; i < abilities.Count; i++)
                {
                    if (abilities[i].Trigger != TriggerKind.Global) continue;
                    var cost = abilities[i].EnergyCost ?? new EnergyCost(0);
                    foreach (var pay in Payments(state, reserve, cost.Amount, cost.RequiredSymbolId))
                        yield return new BotDecision(BotActionKind.UseGlobal, "global") { CardId = cardId, AbilityIndex = i, EnergyDieIds = pay };
                }
            }
            if (ChampionPowers.CanUse(state, You))
                yield return new BotDecision(BotActionKind.UseChampionPower, "power");
        }

        // Minimal sets of energy dice covering `cost` (with a `symbol` pip or
        // a Wild among them, when one is required), one per distinct mix.
        private static IEnumerable<IReadOnlyList<string>> Payments(GameState state, List<DieInstance> pool, int cost, string? symbol)
        {
            if (cost <= 0) { yield return []; yield break; }
            var energy = pool.Where(d => BotEnergy.Pips(state, d) > 0).ToList();
            var seen = new HashSet<string>();
            for (var mask = 1; mask < 1 << Math.Min(energy.Count, 12); mask++)
            {
                var set = energy.Where((_, i) => (mask & (1 << i)) != 0).ToList();
                var sum = set.Sum(d => BotEnergy.Pips(state, d));
                if (sum < cost || set.Any(d => sum - BotEnergy.Pips(state, d) >= cost)) continue;
                if (symbol is not null && !set.Any(d => BotEnergy.Pays(state, d, symbol) || BotEnergy.IsWild(state, d))) continue;
                var key = string.Join(",", set.Select(d => $"{state.GetCurrentFace(d)!.Symbols.FirstOrDefault()?.SymbolId}{BotEnergy.Pips(state, d)}").Order());
                if (seen.Add(key)) yield return set.Select(d => d.Id).ToList();
            }
        }

        // Every way to send your creatures in: each lane an ordered list,
        // lanes interchangeable (so each arrangement once), up to four lanes.
        private static IEnumerable<IReadOnlyDictionary<string, int>> Declarations(GameState state)
        {
            var attackers = state.DiceIn(You, Zone.FieldZone)
                .Where(d => state.GetCurrentFace(d)?.Character is not null && !d.CombatFlags.Contains(Model.Effects.CombatFlagKind.CantAttack))
                .ToList();
            var lanes = new List<List<string>>();
            IEnumerable<IReadOnlyDictionary<string, int>> Place(int i)
            {
                if (i == attackers.Count)
                {
                    var declared = new Dictionary<string, int>();
                    for (var l = 0; l < lanes.Count; l++)
                        foreach (var id in lanes[l]) declared[id] = l;
                    yield return declared;
                    yield break;
                }
                foreach (var d in Place(i + 1)) yield return d; // stays home
                for (var l = 0; l < lanes.Count; l++)
                {
                    for (var pos = 0; pos <= lanes[l].Count; pos++)
                    {
                        lanes[l].Insert(pos, attackers[i].Id);
                        foreach (var d in Place(i + 1)) yield return d;
                        lanes[l].RemoveAt(pos);
                    }
                }
                if (lanes.Count < CombatEngine.LaneCount)
                {
                    lanes.Add([attackers[i].Id]);
                    foreach (var d in Place(i + 1)) yield return d;
                    lanes.RemoveAt(lanes.Count - 1);
                }
            }
            return Place(0).Select(d => (IReadOnlyDictionary<string, int>)new Dictionary<string, int>(d)).ToList();
        }

        // ---- Their options

        private static IEnumerable<BotDecision> TheirOptions(GameState state)
        {
            if (state.PendingChoice is { } pending)
            {
                foreach (var pick in Picks(pending)) yield return Answer(pick);
                yield break;
            }
            if (state.CurrentStepId == StepIds.AssignBlockers && !Priority.IsWindow(state))
            {
                foreach (var blocks in Blocks(state))
                    yield return new BotDecision(BotActionKind.DeclareBlockers, "blocks") { Blocks = blocks };
                yield break;
            }
            yield return new BotDecision(BotActionKind.Pass, "pass");
            if (DiceKingdomBot.Decide(state, Them) is { Kind: not BotActionKind.Pass } other) yield return other;
        }

        // Every assignment of their creatures to your lanes (or not blocking).
        private static IEnumerable<IReadOnlyList<(string, string)>> Blocks(GameState state)
        {
            var lanes = state.DiceIn(You, Zone.AttackZone).GroupBy(d => d.Lane).Select(g => g.OrderBy(a => a.AttackOrder ?? 0).First().Id).ToList();
            var blockers = state.DiceIn(Them, Zone.FieldZone)
                .Where(d => state.GetCurrentFace(d)?.Character is not null && !d.CombatFlags.Contains(Model.Effects.CombatFlagKind.CantBlock))
                .ToList();
            var total = (int)Math.Pow(lanes.Count + 1, blockers.Count);
            for (var n = 0; n < total; n++)
            {
                var blocks = new List<(string, string)>();
                var k = n;
                for (var b = 0; b < blockers.Count; b++)
                {
                    var choice = k % (lanes.Count + 1) - 1;
                    k /= lanes.Count + 1;
                    if (choice >= 0) blocks.Add((lanes[choice], blockers[b].Id));
                }
                yield return blocks;
            }
        }

        // ---- Shared

        private static IEnumerable<IReadOnlyList<string>> Picks(PendingChoice pending)
        {
            var ids = pending.CandidateIds;
            var max = Math.Min(pending.MaxCount, ids.Count);
            for (var mask = 0; mask < 1 << Math.Min(ids.Count, 10); mask++)
            {
                var count = System.Numerics.BitOperations.PopCount((uint)mask);
                if (count < pending.MinCount || count > max) continue;
                yield return ids.Where((_, i) => (mask & (1 << i)) != 0).ToList();
            }
        }

        private static BotDecision Answer(IReadOnlyList<string> pick) =>
            new(BotActionKind.ResolvePendingChoice, "answer") { DieIds = pick };
    }

    // A line as text, for tests and the puzzle-check tool.
    public static string Describe(GameState state, PuzzleMove move)
    {
        string Name(string id)
        {
            var die = state.Dice.FirstOrDefault(d => d.Id == id);
            return die?.CardId is { } c ? state.CardCatalog[c].Name : die is null ? id : "Tardigrade";
        }
        var d = move.Decision;
        return d.Kind switch
        {
            BotActionKind.Field => $"field {Name(d.DieId!)}{(d.Free ? " free" : "")} paying [{string.Join(", ", d.EnergyDieIds.Select(Name))}]",
            BotActionKind.UseAction => $"use {Name(d.DieId!)}",
            BotActionKind.UseGlobal => $"{state.CardCatalog[d.CardId!].Name}'s Global paying [{string.Join(", ", d.EnergyDieIds.Select(Name))}]",
            BotActionKind.UseChampionPower => "Champion power",
            BotActionKind.DeclareAttackers => "attack: " + string.Join(" | ", d.AttackerLanes.GroupBy(kv => kv.Value).Select(g => string.Join(" + ", g.Select(kv => Name(kv.Key))))),
            BotActionKind.DeclareBlockers => "they block: " + (d.Blocks.Count == 0 ? "nothing" : string.Join(", ", d.Blocks.Select(b => $"{Name(b.BlockerId)} on {Name(b.AttackerId)}"))),
            BotActionKind.ResolvePendingChoice => $"{move.PlayerId} picks [{string.Join(", ", d.DieIds.Select(Name))}]",
            _ => $"{move.PlayerId}: {d.Kind}",
        };
    }
}
