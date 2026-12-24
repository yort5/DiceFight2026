using DiceFight.Api.Accounts;
using DiceFight.Api.Controllers;
using DiceFight.V2;
using DiceFight.V2.Bot;
using DiceFight.V2.Data;
using DiceFight.V2.Model;
using DiceFight.V2.Puzzles;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;

namespace DiceFight.Api.Tests;

// The Daily Puzzle through the server (2026-12-24): a game from today's
// board, the opponent played by the server, solving it pays 10 coins once
// a day, and running out of turns loses it.
public class DailyPuzzleApiTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = new(2026, 12, 26, 15, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    // 2026-12-26 is Forced March: field Hermit Crab on their Elephant, then
    // send the Rhinoceros in alone.
    private static readonly DateOnly ForcedMarchDay = new(2026, 12, 26);

    private static (V2GameStore Store, PlayerAccounts Accounts, PlayerAccount Player) Setup()
    {
        var accounts = new PlayerAccounts(null, NullLogger<PlayerAccounts>.Instance, new Clock());
        var store = new V2GameStore(null, accounts) { BossPace = TimeSpan.Zero, PuzzleToday = () => ForcedMarchDay };
        var (player, _) = accounts.Register(null);
        return (store, accounts, player);
    }

    private static T Ok<T>(ActionResult<T> result) => (T)((OkObjectResult)result.Result!).Value!;

    private static PuzzlesController Puzzles(V2GameStore store, PlayerAccount player)
    {
        var http = new DefaultHttpContext();
        http.SetPlayer(player);
        return new(store) { ControllerContext = new ControllerContext { HttpContext = http } };
    }

    private static V2GamesController Games(V2GameStore store, PlayerAccount player, string token, string method)
    {
        var http = new DefaultHttpContext();
        http.SetPlayer(player);
        http.Request.Method = method;
        http.Request.Headers["X-Seat-Token"] = token;
        return new(store) { ControllerContext = new ControllerContext { HttpContext = http } };
    }

    // Plays your seat: `script` first, in order, then passing and cleaning
    // up. The server makes the opponent's moves as the game is looked at.
    private static void Play(V2GameStore store, PlayerAccount player, string gameId, string token, IEnumerable<BotDecision> script)
    {
        var moves = new Queue<BotDecision>(script);
        var session = store.GetSession(gameId);
        for (var i = 0; i < 200 && !session.State.IsGameOver; i++)
        {
            Games(store, player, token, "GET").Get(gameId);
            var state = session.State;
            if (state.IsGameOver || BotDriver.DecisionOwner(state) != PuzzleBoard.You) continue;
            var d = moves.Count > 0 ? moves.Dequeue()
                : state.PendingChoice is { } pending ? new BotDecision(BotActionKind.ResolvePendingChoice, "") { DieIds = pending.CandidateIds.Take(Math.Max(1, pending.MinCount)).ToList() }
                : state.CurrentStepId == StepIds.ReturnToField ? new BotDecision(BotActionKind.CleanUp, "")
                : state.CurrentStepId == StepIds.SelectAttackers ? new BotDecision(BotActionKind.DeclareAttackers, "")
                : new BotDecision(BotActionKind.Pass, "");
            var games = Games(store, player, token, "POST");
            _ = d.Kind switch
            {
                BotActionKind.Field => games.Field(gameId, new V2FieldRequest(d.DieId!, d.EnergyDieIds, d.Free)).Result,
                BotActionKind.ResolvePendingChoice => games.ResolvePendingChoice(gameId, new V2ResolvePendingChoiceRequest(d.DieIds)).Result,
                BotActionKind.DeclareAttackers => games.DeclareAttackers(gameId, new V2DeclareAttackersRequest(
                    d.AttackerLanes.Select(kv => new V2AttackerDeclaration(kv.Key, kv.Value)).ToList())).Result,
                BotActionKind.UseGlobal => games.UseGlobal(gameId, new V2UseGlobalRequest(d.CardId!, d.AbilityIndex, d.EnergyDieIds)).Result,
                BotActionKind.UseAction => games.UseAction(gameId, new V2UseActionRequest(d.DieId!)).Result,
                BotActionKind.UseChampionPower => games.ChampionPower(gameId).Result,
                BotActionKind.CleanUp => games.CleanUp(gameId).Result,
                BotActionKind.Pass when d.SkipAttack => games.SkipAttackStep(gameId).Result,
                _ => games.Pass(gameId).Result,
            };
        }
    }

    [Fact]
    public void Solving_Todays_Puzzle_Pays_10_Coins_Once_A_Day()
    {
        var (store, accounts, player) = Setup();
        var today = Ok(Puzzles(store, player).GetToday());
        Assert.Equal("forced-march", today.Id);
        Assert.False(today.SolvedToday);
        var coinsBefore = accounts.Wallet(player).Collection.Coins;
        var line = PuzzleSolver.Solve(DailyPuzzles.Find("forced-march")!).Line
            .Where(m => m.PlayerId == PuzzleBoard.You).Select(m => m.Decision).ToList();

        for (var round = 0; round < 2; round++)
        {
            var created = Ok(Puzzles(store, player).Play());
            Assert.Equal("teamB", created.Game.ServerSeatId);
            Assert.Equal("forced-march", created.Game.Puzzle!.Id);
            var seat = Assert.Single(created.Seats); // the opponent's stays on the server
            Play(store, player, created.Game.GameId, seat.Token, line);

            var state = store.GetSession(created.Game.GameId).State;
            Assert.True(state.IsGameOver);
            Assert.Equal("teamA", state.WinnerId);
            var game = player.Games.Single(g => g.GameId == created.Game.GameId);
            Assert.Equal(("puzzle", "win"), (game.Mode, game.Result));
            Assert.Equal(round == 0 ? PlayerAccounts.PuzzleCoins : 0, game.CoinsEarned);
        }
        Assert.Equal(coinsBefore + PlayerAccounts.PuzzleCoins, player.Collection!.Coins);
        Assert.True(Ok(Puzzles(store, player).GetToday()).SolvedToday);
    }

    [Fact]
    public void Running_Out_Of_Turns_Loses_The_Puzzle()
    {
        var (store, _, player) = Setup();
        var created = Ok(Puzzles(store, player).Play());
        // Straight past Main without attacking, then end the turn.
        Play(store, player, created.Game.GameId, created.Seats[0].Token, [new BotDecision(BotActionKind.Pass, "") { SkipAttack = true }]);

        var state = store.GetSession(created.Game.GameId).State;
        Assert.True(state.IsGameOver);
        Assert.Equal("teamB", state.WinnerId);
        var game = player.Games.Single(g => g.GameId == created.Game.GameId);
        Assert.Equal(("puzzle", "loss", 0), (game.Mode, game.Result, game.CoinsEarned));
    }
}
