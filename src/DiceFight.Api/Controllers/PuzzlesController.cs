using DiceFight.Api.Accounts;
using DiceFight.V2.Data;
using Microsoft.AspNetCore.Mvc;

namespace DiceFight.Api.Controllers;

// The Daily Puzzle (2026-12-24, DailyPuzzles): today's, the same for
// everyone, changing at 4 am US Central (DailyPuzzles.DayAt). Playing it starts a game from its board with the
// server playing the opponent, as for a boss (BossTurns); solving it pays
// PlayerAccounts.PuzzleCoins once a day (PlayerAccounts.Touch).
[ApiController]
[Route("api/v2/puzzles")]
public sealed class PuzzlesController(V2GameStore store) : ControllerBase
{
    private DateOnly Today => store.PuzzleToday?.Invoke() ?? DailyPuzzles.DayAt(DateTimeOffset.UtcNow);

    // What the home page shows: the puzzle (without its fact - that's the
    // reward) and whether this player has had today's coins for it.
    [HttpGet("today")]
    public ActionResult<V2PuzzleTodayDto> GetToday()
    {
        var puzzle = DailyPuzzles.ForDate(Today);
        var solved = HttpContext.Player() is { } player && store.Accounts is { } accounts && accounts.SolvedPuzzleToday(player);
        return Ok(new V2PuzzleTodayDto(puzzle.Id, puzzle.Title, puzzle.Goal, Today.ToString("yyyy-MM-dd"), solved, PlayerAccounts.PuzzleCoins));
    }

    // A new game of today's puzzle - as many tries as it takes. Only your
    // seat comes back: the opponent's stays on the server.
    [HttpPost("today/play")]
    public ActionResult<V2CreatedGameDto> Play()
    {
        var puzzle = DailyPuzzles.ForDate(Today);
        var state = DailyPuzzles.Build(puzzle);
        var session = store.Create(state, puzzleId: puzzle.Id);
        store.Accounts?.GameCreated(session, HttpContext.Player());
        return Ok(new V2CreatedGameDto(
            V2GameStateDto.From(session.Id, state, state.PlayerOne.Id) with
            {
                ServerSeatId = state.PlayerTwo.Id,
                Puzzle = V2PuzzleDto.From(puzzle),
            },
            session.Seats.Where(seat => seat.PlayerId == state.PlayerOne.Id)
                .Select(seat => new SeatDto(seat.PlayerId, seat.Token)).ToList()));
    }

    // The walk-through for a new player (2026-12-27, Data/Tutorial.cs): the
    // same start and the same dice every time.
    [HttpPost("tutorial/play")]
    public ActionResult<V2CreatedGameDto> PlayTutorial()
    {
        var state = Tutorial.Build();
        var session = store.Create(state, seed: Tutorial.Seed, puzzleId: Tutorial.Id);
        store.Accounts?.GameCreated(session, HttpContext.Player());
        return Ok(new V2CreatedGameDto(
            V2GameStateDto.From(session.Id, state, state.PlayerOne.Id) with
            {
                ServerSeatId = state.PlayerTwo.Id,
                Tutorial = V2TutorialStepDto.From(Tutorial.Next(state)),
            },
            session.Seats.Where(seat => seat.PlayerId == state.PlayerOne.Id)
                .Select(seat => new SeatDto(seat.PlayerId, seat.Token)).ToList()));
    }
}

// What the tutorial says now and what it wants done: the web page points at it.
public sealed record V2TutorialStepDto(string Id, string Say, string? Action, IReadOnlyList<string> DieIds,
    IReadOnlyDictionary<string, int> Lanes, IReadOnlyList<V2BlockAssignment> Blocks, TutorialAside? First)
{
    public static V2TutorialStepDto From(TutorialStep step) => new(step.Id, step.Say, step.Do?.Kind.ToString(),
        step.Do is not { } d ? [] : d.DieId is { } one ? [one] : [.. d.DieIds],
        step.Do?.AttackerLanes ?? new Dictionary<string, int>(),
        step.Do?.Blocks.Select(b => new V2BlockAssignment(b.AttackerId, b.BlockerId)).ToList() ?? [], step.First);
}

public sealed record V2PuzzleTodayDto(string Id, string Title, string Goal, string Date, bool SolvedToday, int Coins);
