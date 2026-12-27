using DiceFight.Api.Accounts;
using DiceFight.Api.Controllers;
using DiceFight.V2.Data;
using DiceFight.V2.Bot;
using DiceFight.V2.Model;
using DiceFight.Api.Recording;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;

namespace DiceFight.Api.Tests;

// The tutorial through the server (2026-12-27): doing what each response
// says, and nothing else, wins it; that pays for a first pack, once, and
// lends the Champion without giving its starter dice.
public class TutorialApiTests
{
    private static T Ok<T>(ActionResult<T> result) => (T)((OkObjectResult)result.Result!).Value!;

    private static DefaultHttpContext Http(PlayerAccount player, string? token = null, string method = "GET")
    {
        var http = new DefaultHttpContext();
        http.SetPlayer(player);
        http.Request.Method = method;
        if (token is not null) http.Request.Headers["X-Seat-Token"] = token;
        return http;
    }

    private static V2GameSession Play(V2GameStore store, PlayerAccount player)
    {
        var created = Ok(new PuzzlesController(store) { ControllerContext = new() { HttpContext = Http(player) } }.PlayTutorial());
        var id = created.Game.GameId;
        var token = Assert.Single(created.Seats).Token;
        Assert.Equal("draw", created.Game.Tutorial!.Id);
        V2GamesController Games(string method) => new(store) { ControllerContext = new() { HttpContext = Http(player, token, method) } };
        var session = store.GetSession(id);
        for (var i = 0; i < 200 && !session.State.IsGameOver; i++)
        {
            var step = Ok(Games("GET").Get(id)).Tutorial!;
            if (step.Action is null) continue;
            // The words the page is given are the engine's for this moment.
            var d = Tutorial.Next(session.State).Do!;
            var post = Games("POST");
            var result = d.Kind switch
            {
                BotActionKind.ClearAndDraw => post.ClearAndDraw(id).Result,
                BotActionKind.Roll => post.Roll(id).Result,
                BotActionKind.Reroll => post.Reroll(id, new V2RerollRequest(step.DieIds)).Result,
                BotActionKind.FinishRoll => post.FinishRoll(id).Result,
                BotActionKind.Field => post.Field(id, new V2FieldRequest(step.DieIds[0], d.EnergyDieIds, false)).Result,
                BotActionKind.Purchase => post.Purchase(id, new V2PurchaseRequest(step.DieIds[0], d.EnergyDieIds)).Result,
                BotActionKind.ResolvePendingChoice => post.ResolvePendingChoice(id, new V2ResolvePendingChoiceRequest(step.DieIds)).Result,
                BotActionKind.DeclareAttackers => post.DeclareAttackers(id, new V2DeclareAttackersRequest(
                    step.Lanes.Select(kv => new V2AttackerDeclaration(kv.Key, kv.Value)).ToList())).Result,
                BotActionKind.DeclareBlockers => post.DeclareBlockers(id, new V2DeclareBlockersRequest(step.Blocks)).Result,
                BotActionKind.CleanUp => post.CleanUp(id).Result,
                _ => post.Pass(id).Result,
            };
            Assert.IsType<OkObjectResult>(result);
        }
        Games("GET").Get(id);
        Assert.True(session.State.IsGameOver);
        Assert.Equal(PuzzleBoard.You, session.State.WinnerId);
        return session;
    }

    [Fact]
    public void Doing_What_It_Says_Wins_And_Pays_For_One_Pack_Once()
    {
        var accounts = new PlayerAccounts(null, NullLogger<PlayerAccounts>.Instance, TimeProvider.System);
        var store = new V2GameStore(null, accounts) { BossPace = TimeSpan.Zero };
        var (player, _) = accounts.Register(null);

        Play(store, player);
        var after = player.Games.Single();
        Assert.Equal("tutorial", after.Mode);
        Assert.Equal(DiceKingdomPacks.PackPrice, after.CoinsEarned);
        Assert.True(player.Collection!.TutorialDone);
        Assert.Empty(player.Collection.Starters);

        Play(store, player);
        Assert.Equal(0, player.Games.Last().CoinsEarned);
    }
}
