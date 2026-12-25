using DiceFight.V2.Model;

namespace DiceFight.V2.Data;

// The Daily Puzzle (user, 2026-12-24): a board mid-game, your turn, Main
// step, your Reserve already rolled - "win this turn". Everything random has
// already happened, so it's a pure decision puzzle, played against the
// computer's blocks. Solving the day's puzzle shows an animal fact and pays
// 10 coins (once a day). Every puzzle here is checked by PuzzleSolver
// (tests/DailyPuzzleTests): it must be winnable against ANY blocks, and not
// by attacking with what's already on the board.
//
// You are teamA, the opponent teamB (the computer, played by the server).
// The game ends when your turn does (GameState.LastTurnNumber).
public sealed record PuzzleSide(string ChampionId, IReadOnlyList<string> Cards, int Life);

public sealed record PuzzleDef(
    string Id,
    string Title,
    // What you're told: always "win this turn", and what's in the way.
    string Goal,
    // The animal the fact is about, and the fact - shown once it's solved.
    string FactCardId,
    string Fact,
    PuzzleSide You,
    PuzzleSide Them,
    Action<PuzzleBoard> Setup,
    // Shown on request, for when you're stuck.
    string? Hint = null);

// Lays a puzzle's dice out on a freshly dealt game: each call takes a die of
// that card (or a Tardigrade) from wherever the deal left it.
public sealed class PuzzleBoard(GameState state)
{
    public const string You = "teamA";
    public const string Them = "teamB";

    public GameState State => state;

    public DieInstance Field(string side, string? cardId, int face) => Put(side, cardId, Zone.FieldZone, face);
    public DieInstance Reserve(string side, string? cardId, int face) => Put(side, cardId, Zone.ReservePool, face);
    public DieInstance UsedPile(string side, string? cardId) => Put(side, cardId, Zone.UsedPile, null);

    // Tardigrade faces: 0-1 two energy, 2 one energy, 3 and 5 level 1 (1/1,
    // with a Wild), 4 level 2 (2/1). Character dice: 0-2 levels 1-3, 3-4
    // two energy, 5 one energy. Action dice: 0-2 the action, then energy.
    public const int TwoEnergy = 0, OneEnergy = 2, TardigradeL1 = 3, TardigradeL2 = 4;
    public const int L1 = 0, L2 = 1, L3 = 2, CardTwoEnergy = 3, CardOneEnergy = 5, ActionFace = 0;

    public DieInstance Put(string side, string? cardId, Zone zone, int? face)
    {
        var die = state.Dice.FirstOrDefault(d => d.OwnerId == side && d.CardId == cardId && !_placed.Contains(d.Id))
            ?? throw new InvalidOperationException($"No {(cardId ?? "Tardigrade")} die left for {side}.");
        _placed.Add(die.Id);
        die.Zone = zone;
        die.CurrentFaceIndex = face;
        die.ControllerId = side;
        return die;
    }

    private readonly HashSet<string> _placed = [];
}

public static class DailyPuzzles
{
    // The puzzles' turn: late enough that Champion powers are unlocked
    // (ChampionPowers.FirstPowerTurn).
    public const int PuzzleTurn = 9;

    private const string You = PuzzleBoard.You, Them = PuzzleBoard.Them;
    private const int TwoEnergy = PuzzleBoard.TwoEnergy, OneEnergy = PuzzleBoard.OneEnergy;
    private const int TardigradeL2 = PuzzleBoard.TardigradeL2, TardigradeL1 = PuzzleBoard.TardigradeL1;
    private const int L1 = PuzzleBoard.L1, L2 = PuzzleBoard.L2, L3 = PuzzleBoard.L3, ActionFace = PuzzleBoard.ActionFace;

    public static readonly IReadOnlyList<PuzzleDef> All =
    [
        new("free-bird", "Free Bird",
            "Win this turn. Two Tardigrades stand in your way, and you have just 1 energy.",
            DiceKingdomConfig.PeregrineFalcon.Id,
            "The peregrine falcon is the fastest animal on Earth: diving after prey, it can pass 320 km/h (200 mph).",
            new("GoldenEagle", [DiceKingdomConfig.Osprey.Id, DiceKingdomConfig.PeregrineFalcon.Id], 9),
            new("Wolf", [], 7),
            b =>
            {
                b.Field(You, DiceKingdomConfig.Osprey.Id, L2);
                b.Field(You, null, TardigradeL2);
                b.Reserve(You, DiceKingdomConfig.PeregrineFalcon.Id, L2);
                b.Reserve(You, null, OneEnergy);
                b.Field(Them, null, TardigradeL2);
                b.Field(Them, null, TardigradeL2);
            },
            Hint: "Golden Eagle can field one creature free each turn - and two attackers in one lane have Overcrush."),

        new("thick-skin", "Thick Skin",
            "Win this turn. Their Rhinoceros soaks up anything you throw at it.",
            DiceKingdomConfig.GrizzlyBear.Id,
            "Grizzly bears may look lumbering, but they can run at about 55 km/h (35 mph) - faster than a horse over a short sprint.",
            new("Armadillo", [DiceKingdomConfig.GrizzlyBear.Id, DiceKingdomConfig.Archnemesis.Id], 9),
            new("GoldenEagle", [DiceKingdomConfig.Rhinoceros.Id], 4),
            b =>
            {
                b.Field(You, DiceKingdomConfig.GrizzlyBear.Id, L1);
                b.Field(You, null, TardigradeL2);
                b.Reserve(You, null, OneEnergy);
                b.Field(Them, DiceKingdomConfig.Rhinoceros.Id, L2);
            },
            Hint: "Grizzly Bear has Overcrush - and Archnemesis's Global sets a creature's D equal to its A, even after blocks."),

        new("forced-march", "Forced March",
            "Win this turn. Their Elephant is too big to get past.",
            DiceKingdomConfig.Rhinoceros.Id,
            "A rhino's horn is made of keratin - the same stuff as your hair and fingernails.",
            new("Armadillo", [DiceKingdomConfig.Rhinoceros.Id, DiceKingdomConfig.HermitCrab.Id], 9),
            new("Wolf", [DiceKingdomConfig.Elephant.Id], 6),
            b =>
            {
                b.Field(You, DiceKingdomConfig.Rhinoceros.Id, L2);
                b.Reserve(You, DiceKingdomConfig.HermitCrab.Id, L1);
                b.Field(Them, DiceKingdomConfig.Elephant.Id, L2);
                b.Field(Them, null, TardigradeL2);
            },
            Hint: "Rhinoceros hits back for every point of damage it takes."),

        new("pack-hunter", "Pack Hunter",
            "Win this turn. They have two blockers and 7 life.",
            DiceKingdomConfig.Wolverine.Id,
            "Wolverines are the largest land-dwelling members of the weasel family, and can take on prey many times their size.",
            new("Wolf", [DiceKingdomConfig.Wolverine.Id, DiceKingdomConfig.Greyhound.Id], 9),
            new("Armadillo", [], 7),
            b =>
            {
                b.Field(You, DiceKingdomConfig.Wolverine.Id, L2);
                b.Field(You, DiceKingdomConfig.Greyhound.Id, L1);
                b.Field(You, null, TardigradeL2);
                b.Field(Them, null, TardigradeL2);
                b.Field(Them, null, TardigradeL2);
            },
            Hint: "Wolf's power adds 3 ATK to one attacker after blocks are declared."),

        new("mutation", "Mutation",
            "Win this turn. Their Elephant walls off everything.",
            DiceKingdomConfig.Cuttlefish.Id,
            "Cuttlefish have three hearts and blue-green blood.",
            new("GreatHornedOwl", [DiceKingdomConfig.GrizzlyBear.Id, DiceKingdomConfig.Mutation.Id], 9),
            new("Wolf", [DiceKingdomConfig.Elephant.Id, DiceKingdomConfig.Cuttlefish.Id], 5),
            b =>
            {
                b.Field(You, DiceKingdomConfig.GrizzlyBear.Id, L1);
                b.Field(You, null, TardigradeL2);
                b.Field(You, null, TardigradeL2);
                b.Reserve(You, DiceKingdomConfig.Mutation.Id, ActionFace);
                b.Field(Them, DiceKingdomConfig.Elephant.Id, L2);
                b.UsedPile(Them, DiceKingdomConfig.Cuttlefish.Id);
            },
            Hint: "Mutation swaps any fielded creature - theirs too - with one from its owner's Used Pile."),

        new("silent-partner", "Silent Partner",
            "Win this turn. Their Hippopotamus and Tardigrade are ready to block.",
            DiceKingdomConfig.BarnOwl.Id,
            "A barn owl can catch a mouse in complete darkness, hunting by sound alone.",
            new("GoldenEagle", [DiceKingdomConfig.GrizzlyBear.Id, DiceKingdomConfig.BarnOwl.Id], 9),
            new("Wolf", [DiceKingdomConfig.Hippopotamus.Id], 5),
            b =>
            {
                b.Field(You, DiceKingdomConfig.GrizzlyBear.Id, L2);
                b.Field(You, null, TardigradeL2);
                b.Reserve(You, DiceKingdomConfig.BarnOwl.Id, L1);
                b.Reserve(You, null, OneEnergy);
                b.Field(Them, DiceKingdomConfig.Hippopotamus.Id, L2);
                b.Field(Them, null, TardigradeL2);
            },
            Hint: "Barn Owl's On Field keeps a weak creature from blocking - and two attackers in one lane have Overcrush."),

        new("hungry-hippo", "Hungry Hippo",
            "Win this turn. Their Elephant and Tardigrade stand guard over 7 life.",
            DiceKingdomConfig.Hippopotamus.Id,
            "Hippos can't really swim - they walk and bounce along the river bottom instead.",
            new("GreatHornedOwl", [DiceKingdomConfig.Greyhound.Id, DiceKingdomConfig.Hippopotamus.Id], 9),
            new("Armadillo", [DiceKingdomConfig.Elephant.Id], 7),
            b =>
            {
                b.Field(You, DiceKingdomConfig.Greyhound.Id, L2);
                b.Field(You, null, TardigradeL2);
                b.Reserve(You, DiceKingdomConfig.Hippopotamus.Id, L2);
                b.Reserve(You, null, OneEnergy);
                b.Field(Them, DiceKingdomConfig.Elephant.Id, L1);
                b.Field(Them, null, TardigradeL2);
            },
            Hint: "Hippopotamus's On Field knocks out any creature - pick the right one."),

        new("hard-shell", "Hard Shell",
            "Win this turn. Their Box Turtle will block whatever you send.",
            DiceKingdomConfig.BoxTurtle.Id,
            "A box turtle's lower shell has a hinge, so it can shut itself in completely - head, legs and tail.",
            new("Armadillo", [DiceKingdomConfig.Archnemesis.Id], 9),
            new("GoldenEagle", [DiceKingdomConfig.BoxTurtle.Id], 4),
            b =>
            {
                b.Field(You, null, TardigradeL2);
                b.Field(You, null, TardigradeL2);
                b.Reserve(You, null, OneEnergy);
                b.Field(Them, DiceKingdomConfig.BoxTurtle.Id, L1);
            },
            Hint: "Archnemesis's Global sets a creature's D equal to its A. What is a Box Turtle's A?"),
    ];

    public static PuzzleDef? Find(string? id) => All.FirstOrDefault(p => p.Id == id);

    // The puzzle's day turns over at 4 am US Central, summer and winter - the
    // middle of the night for US players - so before then it's still
    // yesterday's puzzle. Without time zone data, Central standard time.
    public static DateOnly DayAt(DateTimeOffset now)
    {
        var central = Central is { } zone ? TimeZoneInfo.ConvertTime(now, zone) : now.ToOffset(TimeSpan.FromHours(-6));
        return DateOnly.FromDateTime(central.DateTime.AddHours(-RolloverHour));
    }

    private const int RolloverHour = 4;
    private static readonly TimeZoneInfo? Central =
        TimeZoneInfo.TryFindSystemTimeZoneById("America/Chicago", out var zone) ? zone : null;

    // One a day (DayAt), the same for everyone, cycling through the list.
    public static PuzzleDef ForDate(DateOnly date)
    {
        if (All.Count == 0) throw new InvalidOperationException("No puzzles.");
        var day = date.DayNumber - new DateOnly(2026, 12, 24).DayNumber;
        return All[((day % All.Count) + All.Count) % All.Count];
    }

    public static GameState Build(PuzzleDef def) => Build(def, DiceKingdomConfig.Config, DiceKingdomConfig.Catalog);

    public static GameState Build(PuzzleDef def, GameConfig config, IReadOnlyDictionary<string, CardDef> catalog)
    {
        Player Side(string id, PuzzleSide side)
        {
            var champion = config.Champions.First(c => c.Id == side.ChampionId);
            var player = new Player { Id = id, Name = champion.Name, ChampionId = champion.Id };
            player.TeamCardIds.AddRange(side.Cards);
            return player;
        }
        var state = GameSetup.NewGame(config, catalog, Side(PuzzleBoard.You, def.You), Side(PuzzleBoard.Them, def.Them), PuzzleBoard.You);
        state.PlayerOne.Life = def.You.Life;
        state.PlayerTwo.Life = def.Them.Life;
        state.TurnNumber = PuzzleTurn;
        state.LastTurnNumber = PuzzleTurn;
        state.MoveToStep(StepIds.Main);
        def.Setup(new PuzzleBoard(state));
        // The opponent only blocks: no Champion power on your turn.
        state.ChampionPowerUsedThisTurn.Add(PuzzleBoard.Them);
        state.LogEvent(null, $"Daily Puzzle - {def.Title}: {def.Goal}");
        Priority.Sync(state);
        return state;
    }
}
