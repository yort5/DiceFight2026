using DiceFight.V2.Data;
using DiceFight.V2.Model;

namespace DiceFight.V2.Tests;

// An action die that would do nothing is refused in words that say why, and
// the page can ask first (user, 2026-12-30).
public class DoesNothingTests
{
    private static (GameState State, DieInstance Mutation) Puzzle()
    {
        var state = DailyPuzzles.Build(DailyPuzzles.Find("mutation")!);
        return (state, state.Dice.First(d => d.CardId == DiceKingdomConfig.Mutation.Id && d.Zone == Zone.ReservePool));
    }

    [Fact]
    public void Mutation_Can_Be_Used_While_Their_Elephant_Is_In_The_Field()
    {
        var (state, mutation) = Puzzle();
        Assert.Null(TurnEngine.ActionDoesNothing(state, mutation));
    }

    [Fact]
    public void With_Nothing_To_Swap_In_It_Says_So_And_Is_Refused()
    {
        var (state, mutation) = Puzzle();
        state.Dice.RemoveAll(d => d.CardId == DiceKingdomConfig.Cuttlefish.Id && d.Zone == Zone.UsedPile);
        var why = TurnEngine.ActionDoesNothing(state, mutation);
        Assert.Equal("Mutation would do nothing right now.", why);
        var refused = Assert.Throws<InvalidOperationException>(() => TurnEngine.UseAction(state, new AbilityQueue(), mutation.Id));
        Assert.Equal(why, refused.Message);
    }

    private static void Drain(GameState state, AbilityQueue queue) =>
        EffectInterpreter.DrainQueue(state, queue, new RandomDiceRoller(new Random(1)), new Random(1));

    private static void Swap(GameState state, AbilityQueue queue, DieInstance mutation, params DieInstance[] picks)
    {
        TurnEngine.UseAction(state, queue, mutation.Id);
        Drain(state, queue);
        // A pick with only one candidate answers itself.
        while (state.PendingChoice is { } choice)
        {
            EffectInterpreter.AnswerPendingChoice(state, [picks.First(p => choice.CandidateIds.Contains(p.Id)).Id]);
            Drain(state, queue);
        }
    }

    // After blocks (user, 2026-12-30; rules 1.5.6.1, 3.3.5, 3.11.2).
    [Fact]
    public void Swapped_For_A_Blocker_The_New_Creature_Blocks_In_Its_Place()
    {
        var (state, mutation) = Puzzle();
        var queue = new AbilityQueue();
        var bear = state.Dice.First(d => d.CardId == DiceKingdomConfig.GrizzlyBear.Id && d.Zone == Zone.FieldZone);
        var elephant = state.Dice.First(d => d.CardId == DiceKingdomConfig.Elephant.Id && d.Zone == Zone.FieldZone);
        var cuttlefish = state.Dice.First(d => d.CardId == DiceKingdomConfig.Cuttlefish.Id && d.Zone == Zone.UsedPile);
        state.MoveToStep(StepIds.SelectAttackers);
        CombatEngine.DeclareAttackers(state, queue, [bear.Id]);
        var blocks = new CombatAssignment();
        blocks.AssignBlocker(bear.Id, elephant.Id);
        CombatEngine.DeclareBlockers(state, queue, blocks, [elephant.Id]);
        var lane = elephant.Lane;

        Swap(state, queue, mutation, elephant, cuttlefish);

        Assert.Equal(Zone.UsedPile, elephant.Zone);
        Assert.Equal(Zone.AttackZone, cuttlefish.Zone);
        Assert.Equal(lane, cuttlefish.Lane);
        Assert.Equal(1, state.GetCurrentFace(cuttlefish)!.Character!.Level);
        Assert.Equal([(bear.Id, cuttlefish.Id)], state.DeclaredBlocks!.Pairs);
        Assert.Contains(cuttlefish.Id, state.DeclaredBlocks.OpponentsOf(state, bear.Id));
        Assert.Contains(bear.Id, state.DeclaredBlocks.OpponentsOf(state, cuttlefish.Id));
    }

    [Fact]
    public void Swapped_For_An_Attacker_The_New_Creature_Attacks_Still_Blocked()
    {
        var (state, mutation) = Puzzle();
        var queue = new AbilityQueue();
        var bear = state.Dice.First(d => d.CardId == DiceKingdomConfig.GrizzlyBear.Id && d.Zone == Zone.FieldZone);
        var spare = state.Dice.First(d => d.CardId == DiceKingdomConfig.GrizzlyBear.Id && d.Id != bear.Id && d.OwnerId == bear.OwnerId);
        var elephant = state.Dice.First(d => d.CardId == DiceKingdomConfig.Elephant.Id && d.Zone == Zone.FieldZone);
        spare.Zone = Zone.UsedPile;
        state.MoveToStep(StepIds.SelectAttackers);
        CombatEngine.DeclareAttackers(state, queue, [bear.Id]);
        var blocks = new CombatAssignment();
        blocks.AssignBlocker(bear.Id, elephant.Id);
        CombatEngine.DeclareBlockers(state, queue, blocks, [elephant.Id]);
        var (lane, order) = (bear.Lane, bear.AttackOrder);

        Swap(state, queue, mutation, bear, spare);

        Assert.Equal((Zone.AttackZone, lane, order), (spare.Zone, spare.Lane, spare.AttackOrder));
        Assert.Null(bear.Lane);
        Assert.Equal([(spare.Id, elephant.Id)], state.DeclaredBlocks!.Pairs);
    }
}
