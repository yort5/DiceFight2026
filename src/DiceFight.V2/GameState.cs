using DiceFight.V2.Model;
using DiceFight.V2.Model.Effects;

namespace DiceFight.V2;

// Root mutable game state. Config is the GameConfig this game is running
// under (games-as-data - nothing in TurnEngine should read a constant that
// isn't reachable from here); CardCatalog is the card database, same
// "shared, not per-player" shape v1 used.
public sealed class GameState
{
    public required GameConfig Config { get; init; }
    public required IReadOnlyDictionary<string, CardDef> CardCatalog { get; init; }
    public required Player PlayerOne { get; init; }
    public required Player PlayerTwo { get; init; }
    public List<DieInstance> Dice { get; } = [];

    public string ActivePlayerId { get; set; } = string.Empty;
    // Who took the first turn (GameSetup.NewGame's pick).
    public string FirstPlayerId { get; set; } = string.Empty;

    // A running account of what happened, oldest first, for the match
    // log - mirrors v1's GameState.cs LogEvent exactly (same cap, same
    // "the engine writes it, not the client" reasoning: an action that
    // resolves several abilities is still one line, and both players see
    // the same story).
    private const int MaxLogEntries = 5000; // effectively the whole game - the client offers full scroll-back

    public List<GameLogEntry> Log { get; } = [];

    private int _logSeq;
    private GameLogEntry? _gameOverEntry;

    /// <summary>Records one line. `playerId` null means the game itself did it.</summary>
    public void LogEvent(string? playerId, string text, bool isTurnStart = false)
    {
        // "X wins!" stays the last line (2026-11-22: a lethal Overcrush or
        // unblocked hit marks its damage - which ends the game - before
        // its own line is written, so "Wolf wins!" read above the hit that
        // won it). Anything logged after the game ends goes in ahead of it.
        if (_gameOverEntry is { } end && Log.Remove(end))
        {
            Log.Add(new GameLogEntry(++_logSeq, playerId, text, isTurnStart));
            Log.Add(_gameOverEntry = end with { Seq = ++_logSeq });
            return;
        }
        Log.Add(new GameLogEntry(++_logSeq, playerId, text, isTurnStart));
        if (Log.Count > MaxLogEntries) Log.RemoveRange(0, Log.Count - MaxLogEntries);
    }

    /// <summary>The player's display name, for log text.</summary>
    public string NameOf(string playerId) =>
        playerId == PlayerOne.Id ? PlayerOne.Name : playerId == PlayerTwo.Id ? PlayerTwo.Name : playerId;

    // Spike C - the engine's position is a cursor into Config.Steps (one
    // flat ordered list), not a pair of enums. CurrentStep stays readable
    // and settable as a PHASE for the many callers that only care about
    // containment ("Main or Attack"); setting it parks the cursor on that
    // phase's first step, which is what every "jump straight to the Main
    // Step" caller means.
    public int CurrentStepIndex { get; set; }

    public TurnStepDef CurrentStepDef => Config.Steps[CurrentStepIndex];
    public string CurrentStepId => CurrentStepDef.Id;

    public TurnStep CurrentStep
    {
        get => CurrentStepDef.Phase;
        set
        {
            var index = -1;
            for (var i = 0; i < Config.Steps.Count; i++)
            {
                if (Config.Steps[i].Phase != value) continue;
                index = i;
                break;
            }
            CurrentStepIndex = index >= 0
                ? index
                : throw new ArgumentException($"This game's step list declares no step in phase '{value}'.", nameof(value));
        }
    }

    // Moves the cursor to a specific step by id (engine use - the step
    // machine advances one entry at a time rather than jumping phases).
    public void MoveToStep(string stepId)
    {
        for (var i = 0; i < Config.Steps.Count; i++)
        {
            if (Config.Steps[i].Id != stepId) continue;
            CurrentStepIndex = i;
            return;
        }
        throw new ArgumentException($"This game's step list declares no step '{stepId}'.", nameof(stepId));
    }

    // Rule 2.3.3 - the very first turn of the game draws one fewer die.
    // A whole-GAME flag (only ever true before the first ClearAndDraw),
    // not a per-player-turn one - ported from v1.
    public bool IsFirstTurn { get; set; } = true;

    // Finding 13 - the only card-scoped-not-die-scoped state in the model.
    // Keyed by (player, cardId, counterName) since counters belong to a
    // controller's copy of a card, not a specific die of it (v1's own
    // LoyaltyCounters/ExperienceTokens precedent, generalized to a name
    // instead of one dictionary per counter kind).
    public Dictionary<(string PlayerId, string CardId, string CounterName), int> Counters { get; } = [];

    // CARD-SCOPED suppression (V2_VOCABULARY_HISTORY.md Parts 20-21), keyed the
    // same way Counters is. Three independent things one card can have
    // turned off for one player:
    //
    //   TextIgnored  - Mister Sinister, Scarlet Witch, both Shrieks,
    //                  Prismatic Spray, Typhoid Mary, Kryptonite,
    //                  Wolverine "No More Distractions", Scarlet Spider x2
    //   CantPurchase - Blob, Drax
    //   CantField    - Blob, Drax, Magneto AOU139's Professor X clause
    //
    // Card-scoped rather than die-scoped for two reasons the text itself
    // gives: it has to cover copies NOT YET IN PLAY ("ignore all text on
    // opposing character cards"), and Globals are card-scoped (rule
    // 2.6.5.2) so a die-scoped blank could never turn one off - which
    // four of these cards explicitly say they do.
    public List<CardSuppression> CardSuppressions { get; } = [];

    // "Choose an opposing card, replacing all previous choices" - the
    // memory RememberCard writes and Lockout/AbilityBlank read back.
    // Keyed like Counters, which is what makes "replacing" automatic.
    public Dictionary<(string PlayerId, string CardId, string MemoryName), string> Memories { get; } = [];

    // The continuous-modifier registries QueryEngine reads (V2_PLAN.md
    // Phase 3 task 1) - empty until Phase 6's continuous templates start
    // registering into them. Per-game-instance (not static) so concurrent
    // games never share modifier state. Five separate lists rather than
    // one, since IDieStatModifier/ICardCostModifier genuinely check
    // different things (a die vs. a card+payer) - see QueryEngine's own
    // remarks.
    public List<IDieStatModifier> AttackModifiers { get; } = [];
    public List<IDieStatModifier> DefenseModifiers { get; } = [];
    public List<IDieStatModifier> FieldingCostModifiers { get; } = [];
    public List<ICardCostModifier> PurchaseCostModifiers { get; } = [];
    public List<ICardCostModifier> GlobalEnergyCostModifiers { get; } = [];
    public List<ITargetingInterceptor> TargetingInterceptors { get; } = [];
    public List<GrantedTargetingProtection> GrantedTargetingProtections { get; } = [];

    // Phase 6 additions - the remaining three continuous-template
    // registries (StatAura/CostModifier/TargetingProtection already had a
    // home above via Phase 3's own five). ActionDieUseCostModifiers and
    // CombatRules have no query consumer yet (Action-die mechanics and
    // Combat are both still unbuilt), same "register the full closed
    // vocabulary now, wire the consumer when its phase arrives" pattern
    // Phase 4 already used for DieKOd/DieDamaged. Populated once by
    // ContinuousRegistry.RegisterAll (GameSetup.NewGame's own call).
    public List<ITagAuraModifier> TagAuras { get; } = [];
    public List<IAbilityBlankModifier> AbilityBlanks { get; } = [];
    public List<ILockoutModifier> Lockouts { get; } = [];
    public List<IDieStatModifier> ActionDieUseCostModifiers { get; } = [];
    public List<ICombatRuleModifier> CombatRules { get; } = [];
    public List<IDamageInterceptor> DamageInterceptors { get; } = [];

    // Card-text-driven once-per-turn Global limiters (V2_PLAN.md Phase 4
    // task 4, e.g. v1's Falcon "Once during your turn") - keyed by
    // (player, cardId) since the limit is per-controller-per-card, not
    // global across both players. Reset in TurnEngine.CleanUp, same
    // turn-scoped lifetime as every other "ThisTurn" tracker in v1.
    public HashSet<(string PlayerId, string CardId)> GlobalsUsedThisTurn { get; } = [];

    // Phase 5 additions.
    //
    // Non-null = the game is paused waiting for a player answer (see
    // Model/PendingChoice.cs) - the only legal next action is answering
    // it (EffectInterpreter.AnswerPendingChoice); nothing else should
    // drain the AbilityQueue further while this is set.
    public PendingChoice? PendingChoice { get; set; }

    // PurchaseModifier's one-shot "your next purchase (matching CardKind,
    // if set) gets Delta off and/or goes to GoesToZone instead of the Used
    // Pile" grant (V2_PLAN.md Appendix A: GrantNextPurchaseDiscount /
    // GrantNextPurchaseGoesToBag). Unlike AppliedModifier/GrantedTag this
    // isn't a per-die stat - it's a per-controller standing offer consumed
    // by the next matching TurnEngine.Purchase call, or discarded unused
    // at CleanUp (rule text is always "this turn"; nothing in the closed
    // vocabulary asks for a longer-lived version).
    public List<PendingPurchaseModifier> PendingPurchaseModifiers { get; } = [];
    public List<GrantedTriggeredAbility> GrantedTriggeredAbilities { get; } = [];

    // Turn-scoped trackers TurnFact/NoKOsThisTurn read (Phase 5) - reset
    // in CleanUp alongside GlobalsUsedThisTurn, same "ThisTurn" lifetime.
    // FieldedCharacterThisTurn deliberately doesn't exclude the ability's
    // own just-fielded die from its own "no OTHER character" check - a
    // known simplification (not exercised by Phase 5's own test coverage,
    // which only needs one TurnFact case); revisit once a real migrated
    // card (Phase 8) actually needs the precise "other than itself" reading.
    public HashSet<string> PurchasedThisTurn { get; } = [];
    public HashSet<string> PurchasedCharacterThisTurn { get; } = [];
    public HashSet<string> FieldedCharacterThisTurn { get; } = [];
    public HashSet<string> CharacterDiceKOdThisTurn { get; } = [];

    // Keyword Deadly - "any die engaged with a Deadly die is KO'd at Clean
    // Up". Engaged die id -> the Deadly die id(s) it was blocked by or
    // blocking, recorded by CombatEngine.DeclareBlockers at the moment of
    // engagement (so it still happens if either die leaves combat first)
    // and resolved and cleared by TurnEngine.CleanUp.
    public Dictionary<string, HashSet<string>> DeadlyEngagedDieIds { get; } = [];

    // Keyword Range - shots picked but not yet dealt (RangeShot), all
    // dealt together by ResolveRangeShots, which clears this.
    public List<(string SourceId, string TargetId, int Amount)> RangeShots { get; } = [];

    // Monotonic counter for DieInstance.LastSpin, so a client can tell a
    // new spin from one it has already flashed.
    public int SpinSeq { get; set; }

    // The blocks the Inactive player declared this combat, recorded by
    // CombatEngine.DeclareBlockers and cleared when the Attack Zone
    // empties. The server's copy is authoritative: damage resolves from
    // it, and both players see it. Real bug (2026-09-25): these only
    // lived in the defender's client, so in two-device play the attacker
    // saw no blockers and resolved damage as if every lane were unblocked.
    public CombatAssignment? DeclaredBlocks { get; set; }

    // Rule 2.6.1 - each die may be voluntarily rerolled at most once
    // during its own Roll and Reroll Step. Keyed by die id, not player,
    // since TurnEngine.RerollOwn checks a specific die; cleared at the
    // top of TurnEngine.Roll (once per turn, before that turn's window
    // opens) rather than at ClearAndDraw/CleanUp - unlike the other
    // trackers above, nothing needs to read this after the step ends.
    public HashSet<string> RerolledThisStep { get; } = [];

    // Deck-out (user-supplied rule, 2026-09-28): for each die a player
    // can't draw in Clear and Draw, they take 1 damage and gain 1 generic
    // "Virtual" energy - not a die, can't spin, just a count - which lasts
    // until the end of that Main Step (TurnEngine.ClearAndDraw grants it,
    // EnterAttackStep expires it, SpendEnergy spends it automatically).
    public Dictionary<string, int> VirtualEnergy { get; } = [];

    // Rule 2.9 - "As soon as a player's Life total reaches 0 or below the
    // game ends immediately and the player with Life remaining wins"; both
    // at once (2.9.3) is a tie (IsGameOver with a null WinnerId). Every
    // life change calls CheckGameOver; once over, the ability queue stops
    // draining (2.9.1: abilities that would follow "would not occur") and
    // no action is accepted. Missing until 2026-09-30 - a playtest game
    // ran on at -5 life.
    public bool IsGameOver { get; private set; }
    public string? WinnerId { get; private set; }

    // A puzzle (Data/DailyPuzzles.cs) is played out within its turns: the
    // turn after LastTurnNumber never starts - ClearAndDraw ends the game
    // instead, won by the player whose turn it would have been.
    public int? LastTurnNumber { get; set; }

    // Ends the game other than on life (a puzzle running out of turns).
    public void EndGame(string? winnerId, string message)
    {
        if (IsGameOver) return;
        IsGameOver = true;
        WinnerId = winnerId;
        LogEvent(winnerId, message);
        _gameOverEntry = Log[^1];
    }

    public void CheckGameOver()
    {
        if (IsGameOver) return;
        var oneOut = PlayerOne.Life <= 0;
        var twoOut = PlayerTwo.Life <= 0;
        if (!oneOut && !twoOut) return;
        IsGameOver = true;
        WinnerId = oneOut && twoOut ? null : oneOut ? PlayerTwo.Id : PlayerOne.Id;
        LogEvent(WinnerId, WinnerId is null ? "Both players are out of Life - the game is a tie." : $"{NameOf(WinnerId)} wins!");
        _gameOverEntry = Log[^1];
    }
    public int VirtualEnergyOf(string playerId) => VirtualEnergy.GetValueOrDefault(playerId);

    // Priority (rules 2.6.6 / 2.7.3.4) - see Priority.cs. Who may act in
    // the current Main Step or Attack Step action window; null outside
    // those two windows. PriorityWindowStepId is which window it was
    // opened for, so re-entering a window step starts it fresh.
    // SkipAttackWhenMainEnds carries the active player's attack/no-attack
    // choice (rule 2.6.7.1(3)) from their pass to the moment Main ends.
    public string? PriorityPlayerId { get; set; }
    // Players who've used their Champion's Foresight this turn
    // (TurnEngine.UseForesight); cleared at Clear and Draw.
    public HashSet<string> ForesightUsedThisTurn { get; } = [];

    // Players who've used their Champion's once-per-turn power this turn
    // (ChampionPowers); cleared at each Clear and Draw, so Armadillo's -
    // usable on either turn - comes back for the opponent's turn too.
    public HashSet<string> ChampionPowerUsedThisTurn { get; } = [];

    // Turns started so far (each Clear and Draw counts one): 1 is the first
    // player's first turn, 2 the second player's first.
    public int TurnNumber { get; set; }
    public string? PriorityWindowStepId { get; set; }
    public bool SkipAttackWhenMainEnds { get; set; }
    // Whether the Inactive player has used a Global in this window - an
    // automatic pass after that gets logged, so the log never reads as if
    // their Global had counted as their pass.
    public bool InactiveActedThisWindow { get; set; }

    public bool IsPlayerId(string id) => id == PlayerOne.Id || id == PlayerTwo.Id;

    public Player GetPlayer(string playerId) =>
        playerId == PlayerOne.Id ? PlayerOne
        : playerId == PlayerTwo.Id ? PlayerTwo
        : throw new ArgumentException($"Unknown player id '{playerId}'.", nameof(playerId));

    public string OpponentOf(string playerId) =>
        playerId == PlayerOne.Id ? PlayerTwo.Id
        : playerId == PlayerTwo.Id ? PlayerOne.Id
        : throw new ArgumentException($"Unknown player id '{playerId}'.", nameof(playerId));

    public IEnumerable<DieInstance> DiceFor(string playerId) => Dice.Where(d => d.ControllerId == playerId);

    public IEnumerable<DieInstance> DiceIn(string playerId, Zone zone) => DiceFor(playerId).Where(d => d.Zone == zone);

    // Resolves a die's own DieDefinition - CardCatalog[CardId].Die for a
    // card-owned die, or the matching BasicDicePool entry for a pool die.
    // The one non-obvious lookup DieInstance's slimmer shape (see its own
    // remarks) depends on; every face-dependent computation goes through
    // this rather than storing derived face facts on the die itself.
    public DieDefinition GetDieDefinition(DieInstance die)
    {
        if (die.CardId is { } cardId)
            return CardCatalog[cardId].Die;

        if (die.PoolDieId is { } poolDieId)
        {
            // Custom teams have their own starting pool, independent of Champions.
            foreach (var player in new[] { PlayerOne, PlayerTwo })
            {
                if (player.CustomBasicDicePool is null) continue;
                foreach (var entry in player.CustomBasicDicePool)
                    if (entry.Die.Id == poolDieId) return entry.Die;
            }
            foreach (var entry in Config.BasicDicePool)
            {
                if (entry.Die.Id == poolDieId) return entry.Die;
            }
            // A per-Champion TardigradePool entry (SeedBasicDicePool's own
            // preference over the shared Config.BasicDicePool) isn't in
            // that shared list - check every declared Champion's pool too.
            // Never hit by the classic config, which declares no Champions.
            foreach (var champion in Config.Champions)
            {
                foreach (var entry in champion.TardigradePool)
                {
                    if (entry.Die.Id == poolDieId) return entry.Die;
                }
            }
            throw new InvalidOperationException($"Die '{die.Id}' references unknown pool die '{poolDieId}'.");
        }

        throw new InvalidOperationException($"Die '{die.Id}' has neither CardId nor PoolDieId set.");
    }

    // The face currently showing, or null if the die is unrolled/dormant.
    public Face? GetCurrentFace(DieInstance die) =>
        die.CurrentFaceIndex is { } index ? GetDieDefinition(die).Faces[index] : null;
}

public sealed record PendingPurchaseModifier(string PlayerId, int Delta, CardType? CardKind, Zone? GoesToZone,
    bool EveryPurchase = false, bool OptionalDestination = false, string? SourceCardId = null, string? SourceName = null, string? GrantedDuringPlayerId = null);

public sealed record GrantedTriggeredAbility(string ControllerId, string? SourceDieId, string SourceName,
    TriggeredAbility Ability, Duration Duration, string GrantedDuringPlayerId);

public sealed record GrantedTargetingProtection(
    TargetingProtection Protection, string ControllerId,
    IReadOnlyDictionary<string, string> Bindings, Duration Duration,
    string Source) : ITargetingInterceptor
{
    public bool AppliesTo(GameState state, DieInstance die) =>
        (Protection.ActiveWhen is null || ConditionEvaluator.Evaluate(state, ControllerId,
            Protection.ActiveWhen, Bindings, includeContinuous: false)) &&
        TargetResolver.Query(state, ControllerId, Protection.Target, Bindings,
            includeContinuous: false).Contains(die.Id);

    public bool CanBeTargeted(GameState state, DieInstance die, string byPlayerId, ProtectionFrom triggerKind) =>
        (Protection.From != ProtectionFrom.Both && Protection.From != triggerKind) ||
        (Protection.OpponentsOnly && byPlayerId == ControllerId) || !AppliesTo(state, die);

    public string Description => $"Can't be targeted by {(Protection.OpponentsOnly ? "opposing" : "either player's")} " +
        (Protection.From switch
        {
            ProtectionFrom.Action => "action dice.",
            ProtectionFrom.Global => "Global abilities.",
            _ => "action dice or Global abilities.",
        });
}

/// <summary>
/// One card's text/purchase/field turned off for one player, until
/// <paramref name="Duration"/> expires. The continuous half of blanking
/// does not live here - a conditional blank is recomputed on read (see
/// QueryEngine.CardTextActive), because storing it would mean re-flipping
/// a flag on every field, KO, spin or cost change.
/// </summary>
public sealed record CardSuppression(
    string PlayerId, string CardId, SuppressionKind Kind, Duration Duration, string? GrantedDuringPlayerId = null);

public enum SuppressionKind
{
    /// <summary>The card's text box is ignored, Globals included.</summary>
    TextIgnored,
    CantPurchase,
    CantField,
}
