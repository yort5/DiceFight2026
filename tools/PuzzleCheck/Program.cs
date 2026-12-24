using System.Diagnostics;
using DiceFight.V2.Data;
using DiceFight.V2.Puzzles;

// Checks the Daily Puzzles - see PuzzleCheck.csproj.
var only = args.FirstOrDefault();
foreach (var puzzle in DailyPuzzles.All.Where(p => only is null || p.Id == only))
{
    Console.WriteLine($"== {puzzle.Id}: {puzzle.Title} - {puzzle.Goal}");
    var watch = Stopwatch.StartNew();
    var full = PuzzleSolver.Solve(puzzle);
    Console.WriteLine($"   solvable: {full.Solvable} ({full.Nodes} positions, {watch.ElapsedMilliseconds} ms)");
    if (full.Solvable)
    {
        var state = DailyPuzzles.Build(puzzle);
        foreach (var move in full.Line) Console.WriteLine("     " + PuzzleSolver.Describe(state, move));
    }
    watch.Restart();
    var plain = PuzzleSolver.Solve(puzzle, tricks: false);
    Console.WriteLine($"   without tricks: {(plain.Solvable ? "SOLVABLE - too easy" : "no")} ({plain.Nodes} positions, {watch.ElapsedMilliseconds} ms)");
    if (plain.Solvable)
    {
        var state = DailyPuzzles.Build(puzzle);
        foreach (var move in plain.Line) Console.WriteLine("     " + PuzzleSolver.Describe(state, move));
    }
}
