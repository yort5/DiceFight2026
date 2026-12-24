using System.Net.Http.Json;
using System.Text.Json;
using DiceFight.Api.Recording;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DiceFight.Api.Tests;

// Game recording (2026-10-04), end to end through the real HTTP pipeline -
// the recording hooks are an action filter, which only runs there. Both
// seats are played by the server's own bot, the way the web client plays
// its "vs computer" seat (GET bot-decision, then the matching endpoint).
public class GameRecordingTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "dk-records-" + Guid.NewGuid().ToString("N")[..8]);

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }

    private WebApplicationFactory<Program> Server() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?> { ["GameRecords:LocalPath"] = _folder, ["GameRecords:Bucket"] = "" })));

    // A custom team (Team Builder) has no Champion: its dice counts and
    // Tardigrade mix are recorded so the replay deals the same team.
    private static readonly object CustomTeam = new
    {
        cards = DiceFight.V2.Data.DiceKingdomConfig.CharactersByChampion["Wolf"].Select(id => new { cardId = id, diceCount = 2 }).ToArray(),
        tardigrades = new[] { new { energyType = "Claw", diceCount = 6 }, new { energyType = "Eye", diceCount = 4 } },
    };

    // ...and one that names a Champion (2026-10-19) keeps its power and its
    // custom dice through the replay.
    private static readonly object CustomWolfTeam = new
    {
        cards = DiceFight.V2.Data.DiceKingdomConfig.CharactersByChampion["Wolf"].Select(id => new { cardId = id, diceCount = 2 })
            .Append(new { cardId = DiceFight.V2.Data.DiceKingdomConfig.AngerIssues.Id, diceCount = 3 }).ToArray(),
        tardigrades = new[] { new { energyType = "Claw", diceCount = 6 }, new { energyType = "Eye", diceCount = 4 } },
        championId = "Wolf",
    };

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, false)]
    [InlineData(true, true, false)]
    [InlineData(false, false, true)] // teamB won the coin flip (2026-11-22)
    public async Task A_Played_Game_Is_Recorded_And_Replays_To_The_Same_State(bool customTeam, bool withChampion, bool playerTwoFirst)
    {
        string gameId;
        await using (var server = Server())
        {
            if (playerTwoFirst) server.Services.GetRequiredService<V2GameStore>().FirstPlayer = (_, b) => b.Id;
            var http = server.CreateClient();
            object body = customTeam
                ? new { playerOneCustomTeam = withChampion ? CustomWolfTeam : CustomTeam, playerTwoChampionId = "Armadillo" }
                : new { playerOneChampionId = "Wolf", playerTwoChampionId = "Armadillo" };
            var created = await (await http.PostAsJsonAsync("/api/v2/games", body))
                .Content.ReadFromJsonAsync<JsonElement>();
            gameId = created.GetProperty("game").GetProperty("gameId").GetString()!;
            var starter = playerTwoFirst ? "teamB" : "teamA";
            Assert.Equal(starter, created.GetProperty("game").GetProperty("activePlayerId").GetString());
            Assert.Equal(starter, created.GetProperty("game").GetProperty("firstPlayerId").GetString());
            Assert.Equal(0, created.GetProperty("game").GetProperty("turnNumber").GetInt32());
            var tokens = created.GetProperty("seats").EnumerateArray()
                .ToDictionary(s => s.GetProperty("playerId").GetString()!, s => s.GetProperty("token").GetString()!);

            // One illegal move - recorded with its error, and replayed as one.
            var bogus = await Send(http, gameId, tokens[playerTwoFirst ? "teamB" : "teamA"], "purchase", new { dieId = "no-such-die", energyDieIds = Array.Empty<string>() });
            Assert.False(bogus.IsSuccessStatusCode);

            // Six turns of bot-vs-bot (two turn-end writes at least).
            var turnsSeen = 0;
            string? lastActive = null;
            for (var guard = 0; guard < 3000 && turnsSeen < 6; guard++)
            {
                var moved = false;
                foreach (var (seat, token) in tokens)
                {
                    using var get = new HttpRequestMessage(HttpMethod.Get, $"/api/v2/games/{gameId}/bot-decision");
                    get.Headers.Add("X-Seat-Token", token);
                    var response = await http.SendAsync(get);
                    if (response.StatusCode == System.Net.HttpStatusCode.NoContent) continue;
                    var d = await response.Content.ReadFromJsonAsync<JsonElement>();
                    var result = await Act(http, gameId, token, d);
                    Assert.True(result.IsSuccessStatusCode, $"{d.GetProperty("kind")}: {await result.Content.ReadAsStringAsync()}");
                    var state = await result.Content.ReadFromJsonAsync<JsonElement>();
                    var active = state.GetProperty("activePlayerId").GetString();
                    if (active != lastActive) { turnsSeen++; lastActive = active; }
                    moved = true;
                    break;
                }
                Assert.True(moved, "Neither seat had a move.");
            }
        } // disposing the server flushes the write queue

        var file = Assert.Single(Directory.GetFiles(Path.Combine(_folder, "dice-kingdom", "games"), $"{gameId}.json", SearchOption.AllDirectories));
        var record = GameRecordJson.Deserialize(File.ReadAllText(file));

        Assert.Equal([customTeam && !withChampion ? null : "Wolf", "Armadillo"], record.Seats.Select(s => s.ChampionId));
        Assert.Equal(playerTwoFirst ? "teamB" : "teamA", record.FirstPlayerId);
        if (customTeam)
        {
            Assert.All(record.Seats[0].CardDiceCounts!.Where(kv => kv.Key != DiceFight.V2.Data.DiceKingdomConfig.AngerIssues.Id).Select(kv => kv.Value), n => Assert.Equal(2, n));
            Assert.Equal(new Dictionary<string, int> { ["Claw"] = 6, ["Eye"] = 4 }, record.Seats[0].Tardigrades);
        }
        Assert.All(record.Seats, s => Assert.True(s.Bot)); // both asked for the computer's move
        Assert.True(record.Turns >= 5);
        var first = record.Actions[0];
        Assert.Equal("Purchase", first.Action);
        Assert.NotNull(first.Error);
        Assert.Equal("no-such-die", first.Request!.Value.GetProperty("dieId").GetString());
        Assert.Contains(record.Actions, a => a.Action == "DeclareAttackers");
        Assert.NotEmpty(record.Log);

        var outcome = GameReplayer.Replay(record);
        Assert.Null(outcome.Divergence);
        Assert.Equal(record.Actions.Count, outcome.ActionsReplayed);
        Assert.Equal(record.Result!.Life["teamA"], outcome.State.PlayerOne.Life);
        Assert.Equal(record.FirstPlayerId, outcome.State.FirstPlayerId);
    }

    // A game the server has forgotten (a restart, a deploy, Cloud Run
    // stopping an idle instance) comes back from its record on the next
    // request - mid-turn, with the same seat tokens - and play carries on
    // (2026-11-14, user: "No V2 game with id" after half an hour away).
    [Fact]
    public async Task A_Forgotten_Game_Is_Restored_From_Its_Record_Mid_Turn()
    {
        string gameId;
        Dictionary<string, string> tokens;
        JsonElement before;
        await using (var server = Server())
        {
            var http = server.CreateClient();
            var created = await (await http.PostAsJsonAsync("/api/v2/games", new { playerOneChampionId = "Wolf", playerTwoChampionId = "Armadillo" }))
                .Content.ReadFromJsonAsync<JsonElement>();
            gameId = created.GetProperty("game").GetProperty("gameId").GetString()!;
            tokens = created.GetProperty("seats").EnumerateArray()
                .ToDictionary(s => s.GetProperty("playerId").GetString()!, s => s.GetProperty("token").GetString()!);
            // 45 bot moves: a few turns in, and (almost certainly) partway through one.
            for (var i = 0; i < 45; i++) Assert.True(await BotMove(http, gameId, tokens), "Neither seat had a move.");
            before = await Get(http, gameId, tokens["teamA"]);
        } // a new server below knows nothing of this game

        await using (var server = Server())
        {
            var http = server.CreateClient();
            var after = await Get(http, gameId, tokens["teamA"]);
            foreach (var field in new[] { "dice", "activePlayerId", "currentStepId", "playerOne", "playerTwo", "log" })
                Assert.Equal(before.GetProperty(field).GetRawText(), after.GetProperty(field).GetRawText());
            Assert.True(after.GetProperty("version").GetInt32() > before.GetProperty("version").GetInt32()); // open tabs reload
            for (var i = 0; i < 10; i++) Assert.True(await BotMove(http, gameId, tokens), "Neither seat had a move after the restore.");
        }
    }

    // A Daily Puzzle starts from its own board, not a fresh deal - so a
    // forgotten one has to be rebuilt from that board (the record names the
    // puzzle), or every move after would replay onto the wrong game.
    [Fact]
    public async Task A_Forgotten_Puzzle_Is_Restored_From_Its_Board()
    {
        string gameId;
        string token;
        JsonElement before;
        await using (var server = Server())
        {
            var http = server.CreateClient();
            var created = await (await http.PostAsync("/api/v2/puzzles/today/play", null)).Content.ReadFromJsonAsync<JsonElement>();
            gameId = created.GetProperty("game").GetProperty("gameId").GetString()!;
            token = created.GetProperty("seats")[0].GetProperty("token").GetString()!;
            // A move, so there's something to replay: straight on to attacking.
            using var pass = new HttpRequestMessage(HttpMethod.Post, $"/api/v2/games/{gameId}/pass");
            pass.Headers.Add("X-Seat-Token", token);
            Assert.True((await http.SendAsync(pass)).IsSuccessStatusCode);
            before = await Get(http, gameId, token);
        }

        await using (var server = Server())
        {
            var after = await Get(server.CreateClient(), gameId, token);
            foreach (var field in new[] { "dice", "activePlayerId", "currentStepId", "playerOne", "playerTwo" })
                Assert.Equal(before.GetProperty(field).GetRawText(), after.GetProperty(field).GetRawText());
            Assert.Equal(before.GetProperty("puzzle").GetProperty("id").GetString(), after.GetProperty("puzzle").GetProperty("id").GetString());
            Assert.Equal("teamB", after.GetProperty("serverSeatId").GetString());
        }
    }

    private static async Task<JsonElement> Get(HttpClient http, string gameId, string token)
    {
        using var get = new HttpRequestMessage(HttpMethod.Get, $"/api/v2/games/{gameId}");
        get.Headers.Add("X-Seat-Token", token);
        var response = await http.SendAsync(get);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    // One move by whichever seat has one, as the web client's computer seat makes it.
    private static async Task<bool> BotMove(HttpClient http, string gameId, Dictionary<string, string> tokens)
    {
        foreach (var token in tokens.Values)
        {
            using var get = new HttpRequestMessage(HttpMethod.Get, $"/api/v2/games/{gameId}/bot-decision");
            get.Headers.Add("X-Seat-Token", token);
            var response = await http.SendAsync(get);
            if (response.StatusCode == System.Net.HttpStatusCode.NoContent) continue;
            var d = await response.Content.ReadFromJsonAsync<JsonElement>();
            var result = await Act(http, gameId, token, d);
            Assert.True(result.IsSuccessStatusCode, $"{d.GetProperty("kind")}: {await result.Content.ReadAsStringAsync()}");
            return true;
        }
        return false;
    }

    // Boss battles (2026-10-31): the player only ever holds their own seat,
    // and the server plays the boss on the player's check-ins (BossTurns) -
    // through the same filter, lock and recorder as a browser's move, so the
    // record replays.
    [Fact]
    public async Task The_Server_Plays_A_Boss_Battle_And_It_Replays()
    {
        string gameId;
        string token;
        await using (var server = Server())
        {
            server.Services.GetRequiredService<V2GameStore>().BossPace = TimeSpan.Zero;
            var http = server.CreateClient();
            var player = (await (await http.PostAsync("/api/players", null)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;
            http.DefaultRequestHeaders.Add("X-Player-Token", player);
            var bossId = DiceFight.V2.Data.DiceKingdomBosses.Ladder[0].Id;
            var created = await (await http.PostAsJsonAsync("/api/v2/games", new { playerOneChampionId = "Wolf", bossId }))
                .Content.ReadFromJsonAsync<JsonElement>();
            gameId = created.GetProperty("game").GetProperty("gameId").GetString()!;
            Assert.Equal("teamB", created.GetProperty("game").GetProperty("serverSeatId").GetString());
            var seat = Assert.Single(created.GetProperty("seats").EnumerateArray()); // the boss's stays on the server
            Assert.Equal("teamA", seat.GetProperty("playerId").GetString());
            token = seat.GetProperty("token").GetString()!;

            // Ten of the boss's turns, or the end - a cautious boss can stall
            // a game for dozens of turns, and results are BossBattleTests' job.
            var bossMoves = 0;
            var bossTurns = 0;
            string? lastActive = null;
            var over = false;
            for (var guard = 0; guard < 6000 && !over && bossTurns < 10; guard++)
            {
                // The browser's check-in: the boss moves, if it's its move.
                using var poll = new HttpRequestMessage(HttpMethod.Get, $"/api/v2/games/{gameId}");
                poll.Headers.Add("X-Seat-Token", token);
                var state = await (await http.SendAsync(poll)).Content.ReadFromJsonAsync<JsonElement>();
                over = state.GetProperty("gameOver").GetBoolean();
                var active = state.GetProperty("activePlayerId").GetString();
                if (active != lastActive && (lastActive = active) == "teamB") bossTurns++;

                using var ask = new HttpRequestMessage(HttpMethod.Get, $"/api/v2/games/{gameId}/bot-decision");
                ask.Headers.Add("X-Seat-Token", token);
                var response = await http.SendAsync(ask);
                if (response.StatusCode == System.Net.HttpStatusCode.NoContent) { bossMoves++; continue; }
                var d = await response.Content.ReadFromJsonAsync<JsonElement>();
                await Act(http, gameId, token, d); // a refusal is fine - the bot asks again
            }
            Assert.True(over || bossTurns >= 10, "The boss stopped playing.");
            Assert.True(bossMoves > 0);

            var me = await http.GetFromJsonAsync<JsonElement>("/api/players/me");
            var game = me.GetProperty("games").EnumerateArray().Single(g => g.GetProperty("gameId").GetString() == gameId);
            Assert.Equal("boss", game.GetProperty("mode").GetString());
            if (over) Assert.NotEqual(JsonValueKind.Null, game.GetProperty("result").ValueKind);
            var bossSeat = game.GetProperty("seats").EnumerateArray().Single(s => s.GetProperty("seatId").GetString() == "teamB");
            Assert.Equal(JsonValueKind.Null, bossSeat.GetProperty("token").ValueKind);
            var ladder = await http.GetFromJsonAsync<JsonElement>("/api/players/me/bosses");
            if (over) Assert.Contains(ladder.GetProperty("results").EnumerateArray(), r => r.GetProperty("gameId").GetString() == gameId);
        }

        var file = Assert.Single(Directory.GetFiles(Path.Combine(_folder, "dice-kingdom", "games"), $"{gameId}.json", SearchOption.AllDirectories));
        var record = GameRecordJson.Deserialize(File.ReadAllText(file));
        Assert.Equal(DiceFight.V2.Data.DiceKingdomBosses.Ladder[0].Id, record.BossId);
        Assert.True(record.Seats[1].Bot);
        Assert.Contains(record.Actions, a => a.PlayerId == "teamB" && a.Action == "DeclareAttackers");
        var outcome = GameReplayer.Replay(record);
        Assert.Null(outcome.Divergence);
        Assert.Equal(record.Actions.Count, outcome.ActionsReplayed);

        // Rebuilt on a server that forgot it, the boss keeps its name (it came
        // back as "Custom Team", 2026-11-26).
        await using (var server = Server())
        {
            var after = await Get(server.CreateClient(), gameId, token);
            Assert.Equal(DiceFight.V2.Data.DiceKingdomBosses.Ladder[0].Name, after.GetProperty("playerTwo").GetProperty("name").GetString());
        }
    }

    [Fact]
    public void A_Replay_Says_Where_It_Drifted()
    {
        var record = new GameRecord
        {
            GameId = "drift", CreatedUtc = DateTime.UtcNow, Seed = 1,
            Seats =
            [
                new RecordedSeat { PlayerId = "teamA", ChampionId = "Wolf", TeamCardIds = [.. DiceFight.V2.Data.DiceKingdomConfig.CharactersByChampion["Wolf"]] },
                new RecordedSeat { PlayerId = "teamB", ChampionId = "Armadillo", TeamCardIds = [.. DiceFight.V2.Data.DiceKingdomConfig.CharactersByChampion["Armadillo"]] },
            ],
            Actions = [new RecordedAction { Seq = 1, AtUtc = DateTime.UtcNow, PlayerId = "teamA", Action = "ClearAndDraw", Turn = 1, Step = "start-of-turn", Check = "00000000" }],
        };

        var outcome = GameReplayer.Replay(record);

        Assert.Equal(0, outcome.ActionsReplayed);
        Assert.Contains("Action 1 (ClearAndDraw)", outcome.Divergence);
    }

    private static async Task<HttpResponseMessage> Send(HttpClient http, string gameId, string token, string path, object? body)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v2/games/{gameId}/{path}")
        {
            Content = body is null ? null : JsonContent.Create(body),
        };
        request.Headers.Add("X-Seat-Token", token);
        return await http.SendAsync(request);
    }

    // As web/src/dicekingdom/bot.ts's botDecisionCall maps a decision onto
    // its endpoint.
    private static Task<HttpResponseMessage> Act(HttpClient http, string gameId, string token, JsonElement d)
    {
        string? Str(string name) => d.GetProperty(name).ValueKind == JsonValueKind.Null ? null : d.GetProperty(name).GetString();
        var ids = (string name) => d.GetProperty(name).EnumerateArray().Select(x => x.GetString()).ToArray();
        return d.GetProperty("kind").GetString() switch
        {
            "clearAndDraw" => Send(http, gameId, token, "clear-and-draw", null),
            "roll" => Send(http, gameId, token, "roll", null),
            "reroll" => Send(http, gameId, token, "reroll", new { dieIds = ids("dieIds") }),
            "finishRoll" => Send(http, gameId, token, "finish-roll", null),
            "foresight" => Send(http, gameId, token, "foresight", new { dieId = Str("dieId") }),
            "field" => Send(http, gameId, token, "field", new { dieId = Str("dieId"), energyDieIds = ids("energyDieIds"), free = d.GetProperty("free").GetBoolean() }),
            "useChampionPower" => Send(http, gameId, token, "champion-power", null),
            "purchase" => Send(http, gameId, token, "purchase", new { dieId = Str("dieId"), energyDieIds = ids("energyDieIds") }),
            "useAction" => Send(http, gameId, token, "use-action", new { dieId = Str("dieId") }),
            "useGlobal" => Send(http, gameId, token, "use-global", new { cardId = Str("cardId"), abilityIndex = d.GetProperty("abilityIndex").GetInt32(), energyDieIds = ids("energyDieIds") }),
            "pass" => Send(http, gameId, token, d.GetProperty("skipAttack").GetBoolean() ? "skip-attack-step" : "pass", null),
            "declareAttackers" => Send(http, gameId, token, "declare-attackers", new { attackers = d.GetProperty("attackers") }),
            "declareBlockers" => Send(http, gameId, token, "declare-blockers", new { assignments = d.GetProperty("assignments") }),
            "resolvePendingChoice" => Send(http, gameId, token, "resolve-pending-choice", new { chosenDieIds = ids("dieIds") }),
            "cleanUp" => Send(http, gameId, token, "clean-up", null),
            var k => throw new InvalidOperationException($"Unknown bot decision {k}"),
        };
    }
}
