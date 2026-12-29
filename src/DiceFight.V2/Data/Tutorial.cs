using DiceFight.V2.Bot;
using DiceFight.V2.Model;

namespace DiceFight.V2.Data;

// The walk-through for someone who has never played (user, 2026-12-27: "they
// aren't going to read instructions, we need to walk them through a
// tutorial"). One short game, joined in the middle - "that way they can see
// that the die that they are buying won't actually be used right away" -
// told in what to do next, one thing at a time:
//
//   Turn one: draw the last four dice of the Bag, roll, reroll the dud,
//   field Honey Badger (On Field), buy Grizzly Bear with the rest (it goes
//   to the Used Pile), attack with Wolverine (On Attack) and a Tardigrade.
//   Their turn: block. Turn two: the Bag is empty, so the Used Pile refills
//   it and Grizzly Bear comes out of it. Field it, attack, win.
//
// Nothing is faked: the dice are the game's own, on a seed (Seed) whose draws
// and rolls tell that story, and the opponent is the usual computer. If a
// rule or the bot changes and the story breaks, TutorialTests says so and
// finds a new seed.
//
// What the player is told comes from here (Next), so a test can play the
// whole thing and the words can't drift from the board. The web page
// (TutorialCoach.tsx) only finds what to point at.
public sealed record TutorialStep(
    string Id,
    // One or two short sentences: why, then what to tap.
    string Say,
    // What is to be done, as the engine takes it. Null: watch, or read on.
    BotDecision? Do,
    // Something that just happened, explained before going on.
    TutorialAside? First = null);

// Look: what to ring - "pile:opp-prep", "die:<id>", "life:opp",
// "region:field-opp", or "" for nothing.
public sealed record TutorialAside(string Id, string Say, string Look);

public static class Tutorial
{
    // Goes where a puzzle's id does (V2GameSession.PuzzleId, GameRecord).
    public const string Id = "tutorial";
    public const int Seed = 1518050;
    private const int TheirLife = 9;

    private const string You = PuzzleBoard.You, Them = PuzzleBoard.Them;

    public static GameState Build()
    {
        Player Side(string id, string champion, params string[] cards)
        {
            var c = DiceKingdomConfig.Config.Champions.First(x => x.Id == champion);
            var player = new Player { Id = id, Name = c.Name, ChampionId = c.Id };
            player.TeamCardIds.AddRange(cards);
            return player;
        }
        var state = GameSetup.NewGame(DiceKingdomConfig.Config, DiceKingdomConfig.Catalog,
            Side(You, "Wolf", DiceKingdomConfig.HoneyBadger.Id, DiceKingdomConfig.Wolverine.Id, DiceKingdomConfig.GrizzlyBear.Id),
            Side(Them, "GoldenEagle", DiceKingdomConfig.Osprey.Id), You);
        state.PlayerOne.Life = 12;
        state.PlayerTwo.Life = TheirLife;
        // Joined in the middle: past the first turn's own rules and the coin
        // flip, before Champion powers matter.
        state.TurnNumber = 1;
        state.IsFirstTurn = false;
        var b = new PuzzleBoard(state);
        b.Field(You, DiceKingdomConfig.Wolverine.Id, PuzzleBoard.L1);
        b.Field(You, null, PuzzleBoard.TardigradeL2);
        b.Put(You, DiceKingdomConfig.HoneyBadger.Id, Zone.Bag, null);
        for (var i = 0; i < 3; i++) b.Put(You, null, Zone.Bag, null);
        for (var i = 0; i < 4; i++) b.UsedPile(You, null);
        b.Field(Them, DiceKingdomConfig.Osprey.Id, PuzzleBoard.L1);
        b.Field(Them, null, PuzzleBoard.TardigradeL1);
        state.LogEvent(null, "Learning to play: joined in the middle of a game.");
        Priority.Sync(state);
        return state;
    }

    // ---- The guide ----

    public static bool FirstTurn(GameState state) => state.TurnNumber <= 2;

    /// <summary>What the player does now, or (Do null) what they're watching.</summary>
    public static TutorialStep Next(GameState state)
    {
        var first = FirstTurn(state);
        if (state.IsGameOver)
            return new("over", state.WinnerId == You ? "You won!" : "They won this one.", null);

        if (state.PendingChoice is { } pending && pending.ControllerId == You)
        {
            var target = pending.CandidateIds.Select(id => state.Dice.FirstOrDefault(d => d.Id == id)).OfType<DieInstance>()
                .Where(d => d.ControllerId == Them).OrderBy(d => QueryEngine.GetDefense(state, d) - d.Damage).FirstOrDefault();
            var picks = target is not null ? [target.Id] : pending.CandidateIds.Take(Math.Max(1, pending.MinCount)).ToList();
            var kills = target is not null && QueryEngine.GetDefense(state, target) - target.Damage <= 1;
            return new("target", kills
                    ? $"On Field: a Honey Badger bites as it arrives, for 1 damage. Pick their {NameOf(state, target!)}. It only has 1 defense."
                    : "Honey Badger bites again as it arrives. Pick a creature of theirs.",
                new(BotActionKind.ResolvePendingChoice, "") { DieIds = picks });
        }

        if (BotDriver.DecisionOwner(state) != You)
            return state.ActivePlayerId == You
                ? new("they-block", "Now they choose who blocks.", null, Clawed(state))
                : new("their-turn", state.CurrentStepId switch
                {
                    StepIds.StartOfTurn or StepIds.RollAndReroll => "Their turn. They draw and roll, just like you.",
                    StepIds.Main => "Now they bring out creatures and buy new dice.",
                    StepIds.ActionGlobalWindow or StepIds.ReturnToField => "Now the damage lands.",
                    _ => "They might attack you.",
                }, null, TheirTurn(state));

        if (state.ActivePlayerId != You)
        {
            if (state.CurrentStepId == StepIds.AssignBlockers) return Block(state);
            return new("their-window", "You could answer with special abilities here. Nothing to do yet, so pass.", Pass);
        }

        switch (state.CurrentStepId)
        {
            case StepIds.StartOfTurn:
                return first
                    ? new("draw", "Every turn starts the same way: randomly draw 4 dice from your bag.", new(BotActionKind.ClearAndDraw, ""))
                    : new("draw-again", "Your bag is empty, so your Used pile goes back into it. Draw 4, and look who's in there.", new(BotActionKind.ClearAndDraw, ""), Held(state));
            case StepIds.RollAndReroll:
                return Rolling(state, first);
            case StepIds.Main:
                return Main(state, first);
            case StepIds.SelectAttackers:
                return Attack(state, first);
            case StepIds.ActionGlobalWindow:
                return new(first ? "damage" : "damage-again", DamageText(state), Pass);
            default:
                return new("end", first
                    ? EndText(state)
                    : "End your turn.", new(BotActionKind.CleanUp, ""));
        }
    }

    // Wolverine's On Attack, as the player sees the life drop.
    private static TutorialAside? Clawed(GameState state) =>
        FirstTurn(state) && state.GetPlayer(Them).Life < TheirLife
            ? new("clawed", $"There's Wolverine's On Attack: 1 damage, so they're down to {state.GetPlayer(Them).Life} life.", "life:opp")
            : null;

    // The stops on their turn: each waits to be read, so the player sets the pace.
    private static TutorialAside? TheirTurn(GameState state) => state.CurrentStepId switch
    {
        StepIds.RollAndReroll => BackFromPrep(state),
        StepIds.Main => new("their-main", "Now they spend their energy, just like you did: bringing out creatures and buying dice.", ""),
        StepIds.SelectAttackers => new("their-attack", $"They have {state.DiceIn(Them, Zone.FieldZone).Count()} creatures in play. Next, they choose who attacks you.", "region:field-opp"),
        StepIds.ActionGlobalWindow => Clash(state),
        _ => null,
    };

    // Your block, before its damage lands.
    private static TutorialAside? Clash(GameState state)
    {
        var attacker = state.DiceIn(Them, Zone.AttackZone).FirstOrDefault();
        var blocker = state.DiceIn(You, Zone.AttackZone).FirstOrDefault();
        if (attacker is null || blocker is null) return null;
        int Attack(DieInstance d) => QueryEngine.GetAttack(state, d);
        int Defense(DieInstance d) => QueryEngine.GetDefense(state, d);
        var fate = (Attack(attacker) >= Defense(blocker), Attack(blocker) >= Defense(attacker)) switch
        {
            (false, false) => $"{(Defense(attacker) == Defense(blocker) ? $"Both have {Defense(blocker)} defense, so both" : "Both")} will survive.",
            (false, true) => $"Only {NameOf(state, attacker)} will be knocked out.",
            (true, false) => $"Only {NameOf(state, blocker)} will be knocked out.",
            _ => "Both will be knocked out.",
        };
        return new("clash", $"Now they fight. {NameOf(state, attacker)} will do {Attack(attacker)} damage to your {NameOf(state, blocker)}, which will do {Attack(blocker)} back. {fate}", $"die:{blocker.Id}");
    }

    // After their attack: what the block did.
    private static TutorialAside? Held(GameState state)
    {
        var badger = state.DiceIn(You, Zone.FieldZone).FirstOrDefault(d => d.CardId == DiceKingdomConfig.HoneyBadger.Id);
        var osprey = state.DiceIn(Them, Zone.FieldZone).FirstOrDefault(d => d.CardId == DiceKingdomConfig.Osprey.Id);
        return badger is null || osprey is null ? null
            : new("held", "Your block held: nobody was knocked out, and none of it reached you. Damage on creatures heals when the turn ends.", $"die:{badger.Id}");
    }

    // Their draw, with the die the badger knocked out in it.
    private static TutorialAside? BackFromPrep(GameState state) =>
        state.DiceIn(Them, Zone.DiceFromPrep).FirstOrDefault() is { } back
            ? new("back", "They drew 4 dice too, but they roll 5. This one is the Tardigrade you knocked out, back from their Prep area.", $"die:{back.Id}")
            : null;

    private static readonly BotDecision Pass = new(BotActionKind.Pass, "");

    private static TutorialStep Rolling(GameState state, bool first)
    {
        if (state.DiceIn(You, Zone.DiceFromBag).Any() || state.DiceIn(You, Zone.DiceFromPrep).Any())
            return first
                ? new("roll", "In this draw, you pulled three Tardigrades, everyone's starting dice, and a Honey Badger you bought earlier. Roll them!", new(BotActionKind.Roll, ""))
                : new("roll-again", state.DiceIn(You, Zone.DiceFromPrep).Any()
                        ? "This time you pulled the Grizzly Bear you bought! Your knocked-out Tardigrade is back from Prep too, so you have 5 dice. Roll!"
                        : "There it is: the Grizzly Bear you bought last turn. Roll!", new(BotActionKind.Roll, ""));
        var dud = first ? state.DiceIn(You, Zone.ReservePool).FirstOrDefault(d => d.CardId is null && BotEnergy.Pips(state, d) == 1) : null;
        return dud is not null
            ? new("reroll", "Claw marks are energy, and energy pays for everything. One Tardigrade only rolled 1. You can reroll any dice once, so try that one again for 2.",
                new(BotActionKind.Reroll, "") { DieIds = [dud.Id] })
            : new("keep", KeepText(state), new(BotActionKind.FinishRoll, ""));
    }

    // Every creature can be paid for (TutorialTests), so there's nothing to reroll.
    private static string KeepText(GameState state)
    {
        var costly = state.DiceIn(You, Zone.ReservePool).Where(d => state.GetCurrentFace(d)?.Character is { FieldingCost: > 0 }).ToList();
        var names = string.Join(" and ", costly.OrderByDescending(d => d.CardId == DiceKingdomConfig.GrizzlyBear.Id).Select(d => NameOf(state, d)));
        return $"{names} came up as {(costly.Count == 1 ? "a creature" : "creatures")}, and you rolled enough energy to pay for {(costly.Count == 1 ? "it" : "both")}. Nothing to reroll, so keep them all.";
    }

    private static TutorialStep Main(GameState state, bool first)
    {
        var reserve = state.DiceIn(You, Zone.ReservePool).ToList();
        var energy = reserve.Where(d => state.GetCurrentFace(d)?.Character is null && BotEnergy.Pips(state, d) > 0).ToList();
        DieInstance? Creature(string id) => reserve.FirstOrDefault(d => d.CardId == id && state.GetCurrentFace(d)?.Character is not null);

        if (first)
        {
            if (Creature(DiceKingdomConfig.HoneyBadger.Id) is { } badger)
                return new("field", "Your Honey Badger came up as a creature: 2 attack (top) and 3 defense (bottom). Pay 1 energy to put it into play.", Field(state, badger, energy));
            var bear = state.Dice.FirstOrDefault(d => d.OwnerId == You && d.CardId == DiceKingdomConfig.GrizzlyBear.Id && d.Zone == Zone.Unpurchased);
            var bought = state.Dice.Any(d => d.OwnerId == You && d.CardId == DiceKingdomConfig.GrizzlyBear.Id && d.Zone != Zone.Unpurchased);
            if (!bought && bear is not null)
                return new("buy", "You have 5 energy left, just enough for a Grizzly Bear. Buy one.",
                    new(BotActionKind.Purchase, "") { DieId = bear.Id, EnergyDieIds = BotEnergy.Pick(state, energy, 5, "Claw") ?? [] },
                    state.DiceIn(Them, Zone.PrepArea).Any(d => d.CardId is null)
                        ? new("ko", "KO! Damage equal to its defense knocks a creature out. It isn't gone, though: it goes to their Prep area, and they get to roll it next turn.", "pile:opp-prep")
                        : null);
            return new("to-attack", "Your new bear isn't in play. It waits in your Used pile until your bag runs out. Time to attack!", Pass);
        }
        foreach (var id in new[] { DiceKingdomConfig.GrizzlyBear.Id, DiceKingdomConfig.Wolverine.Id, DiceKingdomConfig.HoneyBadger.Id })
            if (Creature(id) is { } die && Field(state, die, energy) is { } move)
                return new($"field-{die.Id}", id == DiceKingdomConfig.GrizzlyBear.Id
                    ? "Bring out the bear! This is why you buy dice: each turn's draw gets better."
                    : $"You can afford {NameOf(state, die)} too. Bring it out.", move);
        foreach (var die in reserve.Where(d => d.CardId is null && state.GetCurrentFace(d)?.Character is not null))
            return new($"field-{die.Id}", state.DiceIn(You, Zone.FieldZone).Any(d => d.CardId is null)
                    ? "This one's free too." : "Tardigrades are free to field. More attackers can't hurt.",
                new(BotActionKind.Field, "") { DieId = die.Id, EnergyDieIds = [] });
        return new("to-attack-again", $"They have {state.GetPlayer(Them).Life} life left. Go for it.", Pass);
    }

    // Fielding takes any energy; null if there isn't enough.
    private static BotDecision? Field(GameState state, DieInstance die, IReadOnlyList<DieInstance> energy) =>
        BotEnergy.Pick(state, energy, state.GetCurrentFace(die)!.Character!.FieldingCost, null) is { } pay
            ? new(BotActionKind.Field, "") { DieId = die.Id, EnergyDieIds = pay }
            : null;

    private static TutorialStep Attack(GameState state, bool first)
    {
        var field = state.DiceIn(You, Zone.FieldZone).ToList();
        var attackers = (first ? field.Where(d => d.CardId != DiceKingdomConfig.HoneyBadger.Id) : field)
            .OrderByDescending(d => QueryEngine.GetAttack(state, d)).Take(4).ToList();
        return new(first ? "attack" : "attack-again", first
                ? "Attack with Wolverine and your Tardigrade, each in its own lane. Leave Honey Badger home to defend."
                : "Send everyone in, a lane each. If this wins it, nobody has to stay home to defend.",
            new(BotActionKind.DeclareAttackers, "") { AttackerLanes = attackers.Select((d, i) => (d.Id, i)).ToDictionary(x => x.Id, x => x.i) },
            first && field.FirstOrDefault(d => d.CardId == DiceKingdomConfig.Wolverine.Id) is { } wolverine
                ? new("on-attack", "This is your Wolverine. It has On Attack: as soon as it attacks, it does 1 damage to your opponent, even if it gets blocked.", $"die:{wolverine.Id}")
                : null);
    }

    private static TutorialStep Block(GameState state)
    {
        var attacker = state.DiceIn(Them, Zone.AttackZone).OrderByDescending(d => QueryEngine.GetAttack(state, d)).First();
        var blocker = state.DiceIn(You, Zone.FieldZone).OrderByDescending(d => QueryEngine.GetDefense(state, d)).FirstOrDefault();
        if (blocker is null) return new("no-block", "Nobody home to block. It gets through this time.", new(BotActionKind.DeclareBlockers, "") { Blocks = [] });
        return new("block", $"{NameOf(state, attacker)} attacks for {QueryEngine.GetAttack(state, attacker)}. Your {NameOf(state, blocker)} has {QueryEngine.GetDefense(state, blocker)} defense, so it can block and survive.",
            new(BotActionKind.DeclareBlockers, "") { Blocks = [(attacker.Id, blocker.Id)] });
    }

    // Turn one's attackers, and where they are now.
    private static string EndText(GameState state)
    {
        var used = state.DiceIn(You, Zone.OutOfPlay).Concat(state.DiceIn(You, Zone.UsedPile)).FirstOrDefault(d => d.CardId == DiceKingdomConfig.Wolverine.Id);
        var prep = state.DiceIn(You, Zone.PrepArea).FirstOrDefault();
        return used is not null && prep is not null
            ? $"Wolverine got through, so it goes to your Used pile. Your {NameOf(state, prep)} was knocked out, so it goes to your Prep area: you'll roll it again next turn."
            : "That's your turn done.";
    }

    private static string DamageText(GameState state)
    {
        var attackers = state.DiceIn(You, Zone.AttackZone).ToList();
        var blocks = state.DeclaredBlocks;
        var blocked = attackers.Where(a => blocks?.BlockersOf(a.Id).Count > 0).ToList();
        var through = attackers.Except(blocked).ToList();
        var life = state.GetPlayer(Them).Life;
        var clear = through.Sum(a => QueryEngine.GetAttack(state, a));
        if (clear >= life) return "They can't stop enough of you. Finish it!";
        // The bear's Overcrush: what its blockers don't soak up goes through.
        var over = blocked.Where(a => a.CardId == DiceKingdomConfig.GrizzlyBear.Id).Sum(a => Math.Max(0,
            QueryEngine.GetAttack(state, a) - blocks!.BlockersOf(a.Id).Sum(b => state.Dice.First(d => d.Id == b) is var d ? Math.Max(0, QueryEngine.GetDefense(state, d) - d.Damage) : 0)));
        if (clear + over >= life)
            return "They blocked your bear, but it has Overcrush: any damage its blocker can't soak up will hit them anyway. Finish it!";
        var parts = new List<string>();
        if (through.Count > 0) parts.Add($"Nobody blocked your {string.Join(" or ", through.Select(a => NameOf(state, a)))}, so it will hit them for {clear}.");
        foreach (var a in blocked)
            parts.Add($"{NameOf(state, state.Dice.First(d => d.Id == blocks!.BlockersOf(a.Id)[0]))} is blocking your {NameOf(state, a)}, so those two will fight.");
        return string.Join(" ", parts);
    }

    private static string NameOf(GameState state, DieInstance die) =>
        die.CardId is { } id ? state.CardCatalog[id].Name : "Tardigrade";
}
