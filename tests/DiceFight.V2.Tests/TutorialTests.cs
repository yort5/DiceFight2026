using DiceFight.V2.Bot;
using DiceFight.V2.Data;
using DiceFight.V2.Model;

namespace DiceFight.V2.Tests;

// The tutorial (Data/Tutorial.cs) is a real game on a seed whose dice tell
// the story it teaches. This plays it as a beginner doing exactly what
// they're told would, against the real computer opponent, and checks every
// beat happened. If a rule, a card or the bot changed the story, the message
// says what went missing and which seed tells it now (put it in Tutorial.Seed).
public class TutorialTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private const string You = PuzzleBoard.You, Them = PuzzleBoard.Them;

    private sealed record Told(string Id, string Say);

    // Null: the story holds. Else the first beat that didn't.
    private static string? Play(int seed, List<Told>? told = null)
    {
        var state = Tutorial.Build();
        var driver = new BotDriver(state, new Random(seed));
        DieInstance Mine(string id) => state.Dice.First(d => d.OwnerId == You && d.CardId == id && d.Zone != Zone.Unpurchased);
        var blocked = false;
        for (var i = 0; i < 120 && !state.IsGameOver; i++)
        {
            var owner = BotDriver.DecisionOwner(state);
            if (owner == Them)
            {
                if (Tutorial.Next(state).First is { } seen && told?.Any(t => t.Id == seen.Id) == false)
                {
                    told.Add(new(seen.Id, seen.Say));
                    if (seen.Id == "back" && (state.DiceIn(Them, Zone.DiceFromBag).Count() != 4 || state.DiceIn(Them, Zone.DiceFromPrep).Count() != 1)) return "they roll 4 dice and the one back from Prep";
                }
                if (DiceKingdomBot.Decide(state, Them) is not { } theirs) return "the computer had no move";
                try { driver.Apply(Them, theirs); } catch (InvalidOperationException e) { return $"the computer was refused: {e.Message}"; }
                if (theirs.Kind == BotActionKind.DeclareBlockers && Tutorial.FirstTurn(state) && theirs.Blocks.Count != 1) return "turn one: they block exactly one of two";
                if (theirs.Kind == BotActionKind.DeclareAttackers && theirs.AttackerLanes.Count != 1) return "their turn: exactly one attacker";
                continue;
            }
            var step = Tutorial.Next(state);
            if (step.Do is null) return $"'{step.Id}' gives the player nothing to do";
            if (step.First is { } first) told?.Add(new(first.Id, first.Say));
            told?.Add(new(step.Id, step.Say));

            // What has to be true for the words to be.
            var reserve = state.DiceIn(You, Zone.ReservePool).ToList();
            int Energy() => reserve.Where(d => state.GetCurrentFace(d)?.Character is null).Sum(d => BotEnergy.Pips(state, d));
            switch (step.Id)
            {
                case "reroll":
                    if (Mine(DiceKingdomConfig.HoneyBadger.Id).CurrentFaceIndex != PuzzleBoard.L3) return "Honey Badger rolls its level 3";
                    // The dud is a plain one-energy face, not one with stats on it too.
                    if (state.GetCurrentFace(state.Dice.First(d => d.Id == step.Do.DieIds[0]))?.Character is not null) return "the dud is only energy";
                    if (Energy() != 5) return "5 energy before the reroll";
                    break;
                case "keep" when Tutorial.FirstTurn(state): return "turn one: a Tardigrade to reroll";
                case "field" when Energy() != 6: return "6 energy after the reroll";
                case "target":
                    if (Tutorial.FirstTurn(state) && !step.Say.Contains("Tardigrade")) return "the bite is on their Tardigrade";
                    break;
                case "buy" when Energy() != 5: return "5 energy left for the bear";
                case "their-window": return "no pass to explain on their turn";
                case "block":
                    blocked = true;
                    var attack = state.DiceIn(Them, Zone.AttackZone).Sum(d => QueryEngine.GetAttack(state, d));
                    var with = state.Dice.First(d => d.Id == step.Do.Blocks[0].Item2);
                    if (with.CardId != DiceKingdomConfig.HoneyBadger.Id || QueryEngine.GetDefense(state, with) <= attack) return "Honey Badger blocks and lives";
                    break;
                case "no-block": return "someone home to block";
                case "roll-again":
                    if (Mine(DiceKingdomConfig.GrizzlyBear.Id).Zone != Zone.DiceFromBag) return "the bear is drawn on turn two";
                    if (Mine(DiceKingdomConfig.Wolverine.Id).Zone != Zone.DiceFromBag) return "Wolverine is drawn again too";
                    break;
                case "keep":
                    if (state.GetCurrentFace(Mine(DiceKingdomConfig.GrizzlyBear.Id))?.Character is not { } bear) return "the bear rolls a creature";
                    if (Energy() < bear.FieldingCost) return "energy to field the bear";
                    // Else rerolling something would be the better move (user, 2026-12-28).
                    if (Energy() < reserve.Sum(d => state.GetCurrentFace(d)?.Character?.FieldingCost ?? 0)) return "energy to field everything kept";
                    break;
                case "end" when Tutorial.FirstTurn(state) && !step.Say.Contains("knocked out"): return "one attacker gets through, the other is knocked out";
                case "damage-again" when !step.Say.EndsWith("Finish it!"): return "a clean finish";
                case "attack-again" when Mine(DiceKingdomConfig.GrizzlyBear.Id).Zone != Zone.FieldZone: return "the bear joins the last attack";
            }
            try { driver.Apply(You, step.Do); }
            catch (InvalidOperationException e) { return $"'{step.Id}' was refused: {e.Message}"; }
            if (state.ActivePlayerId == You && state.TurnNumber > 4) return "won on turn two";
        }
        if (!state.IsGameOver || state.WinnerId != You) return "won on turn two";
        if (state.TurnNumber != 4) return "won on turn two";
        return blocked ? null : "their attack is blocked";
    }

    [Fact]
    public void Doing_As_You_Are_Told_Plays_Out_The_Whole_Story()
    {
        var told = new List<Told>();
        var missing = Play(Tutorial.Seed, told);
        if (missing is not null)
        {
            var reasons = new System.Collections.Concurrent.ConcurrentDictionary<string, int>();
            var found = 0;
            Parallel.For(1, 3_000_000, (seed, loop) =>
            {
                if (Play(seed) is { } why) reasons.AddOrUpdate(why, 1, (_, n) => n + 1);
                else { Interlocked.CompareExchange(ref found, seed, 0); loop.Stop(); }
            });
            if (found != 0) Assert.Fail($"The tutorial's story broke: {missing}. Seed {found} tells it now - set Tutorial.Seed.");
            Assert.Fail($"The tutorial's story broke: {missing}. No seed tells it: {string.Join("; ", reasons.OrderByDescending(r => r.Value).Select(r => $"{r.Key} x{r.Value}"))}");
        }
        output.WriteLine(string.Join("\n", told.Select(t => $"{t.Id}: {t.Say}")));
        // Every beat, once, in order.
        Assert.Equal(["draw", "roll", "reroll", "field", "target", "ko", "buy", "to-attack", "on-attack", "attack", "clawed", "damage", "end", "back", "their-main", "their-attack", "block", "clash", "held", "draw-again", "roll-again", "keep"],
            told.Select(t => t.Id).Take(22));
        Assert.All(told, t => Assert.True(t.Say.Length <= 170, $"'{t.Id}' says too much for one note: {t.Say}"));
    }
}
