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
}

public sealed record V2PuzzleTodayDto(string Id, string Title, string Goal, string Date, bool SolvedToday, int Coins);
