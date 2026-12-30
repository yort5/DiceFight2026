using DiceFight.V2.Data;
using DiceFight.V2.Model;

namespace DiceFight.V2.Tests;

// An action die that would do nothing is refused in words that say why, and
// the page can ask first (user, 2026-12-30: Mutation tapped after blocks in
// the Mutation puzzle).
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
    public void Once_The_Elephant_Is_Blocking_It_Says_Why_Not()
    {
        var (state, mutation) = Puzzle();
        state.MoveToStep(StepIds.ActionGlobalWindow);
        state.Dice.First(d => d.CardId == DiceKingdomConfig.Elephant.Id && d.Zone == Zone.FieldZone).Zone = Zone.AttackZone;
        var why = TurnEngine.ActionDoesNothing(state, mutation);
        Assert.Equal("Mutation would do nothing right now. It only reaches creatures in the Field, not ones attacking or blocking.", why);
        var refused = Assert.Throws<InvalidOperationException>(() => TurnEngine.UseAction(state, new AbilityQueue(), mutation.Id));
        Assert.Equal(why, refused.Message);
    }
}
