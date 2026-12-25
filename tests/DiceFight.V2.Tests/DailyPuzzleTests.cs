using DiceFight.V2.Data;
using DiceFight.V2.Model;
using DiceFight.V2.Puzzles;

namespace DiceFight.V2.Tests;

// The Daily Puzzles (Data/DailyPuzzles.cs, 2026-12-24) must be fair: each
// has a line that wins against ANY blocks (PuzzleSolver searches them all),
// and none is won by just attacking with what's already on the board.
public class DailyPuzzleTests
{
    public static TheoryData<string> Ids() => [.. DailyPuzzles.All.Select(p => p.Id)];

    [Theory]
    [MemberData(nameof(Ids))]
    public void Every_Puzzle_Has_A_Forced_Win(string id)
    {
        var result = PuzzleSolver.Solve(DailyPuzzles.Find(id)!);
        Assert.True(result.Solvable, $"{id} has no line that wins against every block.");
    }

    [Theory]
    [MemberData(nameof(Ids))]
    public void No_Puzzle_Is_Won_Just_By_Attacking(string id)
    {
        var result = PuzzleSolver.Solve(DailyPuzzles.Find(id)!, tricks: false);
        Assert.False(result.Solvable, $"{id} is won without any trick - too easy.");
    }

    [Fact]
    public void Each_Puzzle_Has_Its_Animal_And_Fact()
    {
        Assert.Equal(DailyPuzzles.All.Count, DailyPuzzles.All.Select(p => p.Id).Distinct().Count());
        foreach (var puzzle in DailyPuzzles.All)
        {
            Assert.True(DiceKingdomConfig.Catalog.ContainsKey(puzzle.FactCardId), puzzle.Id);
            Assert.False(string.IsNullOrWhiteSpace(puzzle.Fact), puzzle.Id);
            var state = DailyPuzzles.Build(puzzle);
            Assert.Equal(PuzzleBoard.You, state.ActivePlayerId);
            Assert.Equal(StepIds.Main, state.CurrentStepId);
            Assert.Equal(state.TurnNumber, state.LastTurnNumber);
        }
    }

    [Fact]
    public void One_Puzzle_A_Day_Cycling_Through_The_List()
    {
        var start = new DateOnly(2026, 12, 24);
        var days = Enumerable.Range(0, DailyPuzzles.All.Count).Select(i => DailyPuzzles.ForDate(start.AddDays(i)).Id).ToList();
        Assert.Equal(DailyPuzzles.All.Select(p => p.Id), days);
        Assert.Equal(DailyPuzzles.ForDate(start).Id, DailyPuzzles.ForDate(start.AddDays(DailyPuzzles.All.Count)).Id);
        Assert.Equal(DailyPuzzles.ForDate(start.AddDays(-1)).Id, DailyPuzzles.All[^1].Id);
    }

    [Theory]
    [InlineData("2026-12-26T09:59:59Z", "2026-12-25")] // 3:59 am CST
    [InlineData("2026-12-26T10:00:00Z", "2026-12-26")] // 4 am CST
    [InlineData("2027-07-04T08:59:59Z", "2027-07-03")] // 3:59 am CDT
    [InlineData("2027-07-04T09:00:00Z", "2027-07-04")] // 4 am CDT
    public void The_Day_Turns_Over_At_4_Am_Central(string now, string day) =>
        Assert.Equal(DateOnly.Parse(day), DailyPuzzles.DayAt(DateTimeOffset.Parse(now)));
}
