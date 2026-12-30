using DiceFight.V2.Model;
using DiceFight.V2.Model.Effects;

namespace DiceFight.V2;

// The turn step machine (V2_PLAN.md Phase 2 task 3, event-wired in Phase
// 4) - ClearAndDraw -> Roll -> FinishRoll -> Main (Purchase/Field/
// UseGlobal/UseAction) -> Attack (skippable) -> CleanUp. Ported from v1's
// TurnEngine.cs at the STRUCTURAL level only, per the plan's own
// instruction - v1's version is 1,769 lines almost entirely because of
// ability hooks (discounts, surcharges, keyword checks) this rewrite
// replaced with the query/event pipeline instead of re-porting one by one.
//
// Deliberate simplifications, all real gaps to close in later phases, not
// oversights:
//  - Purchase/Field route their cost lookups through QueryEngine (Phase
//    3), so discounts/surcharges apply automatically once Phase 6 starts
//    registering continuous modifiers - none do yet.
//  - Every action that has a real event now fires it and enqueues matches
//    (Phase 4) - Field/Purchase/ClearAndDraw/Roll/EnterAttackStep/CleanUp,
//    plus UseGlobal's own paid activation. Nothing DRAINS the queue here
//    (see AbilityQueue's own remarks on why that stays the caller's job),
//    and nothing can yet - Phase 5 is the effect interpreter that gives
//    `resolve` something real to do. DieKOd/DieDamaged/DieAttacks/
//    DieBlocks/DieUsed have no emission site yet because no KO/damage/
//    combat/Action-die mechanic exists to emit them from - they'll be
//    wired at the same time those mechanics are built (Phase 5 KO
//    effects, Phase 7 combat), not fabricated early.
public static class TurnEngine
{
    // Rule 2.3.3 - the very first turn of the game draws normally, then
    // draws ONE more die and sets it straight to Out of Play (the going-
    // first penalty). Takes its own Random (draw order) separately from
    // IDiceRoller (face results at the Roll step) - the caller controls
    // both independently for deterministic tests.
    // Opens the turn. The TURN SUMMARY's first entry is "any abilities
    // that take place at the start of your turn" - a peer window BEFORE
    // Clear and Draw, which Spike C models as its own step rather than as
    // a before/at modifier. So this begins on `start-of-turn`, fires that
    // window (nothing occupies it yet, but a Pepper-Potts-shaped card
    // addresses it by naming the id), then moves into `clear-and-draw`
    // proper. A dedicated step-machine `Advance` that walks these
    // automatically is Phase 9 API-shape work; until then the turn's
    // first two steps are entered by this one call.
    public static void ClearAndDraw(GameState state, AbilityQueue queue, Random random)
    {
        RequireStep(state, TurnStep.StartOfTurn);

        // A puzzle's last turn is over (GameState.LastTurnNumber). Here, not
        // at Clean Up: "at the end of your turn" abilities (Basilisk) only
        // resolve after Clean Up returns, and still count.
        if (state.LastTurnNumber is { } last && state.TurnNumber >= last)
        {
            state.EndGame(state.ActivePlayerId, $"Out of turns - {state.NameOf(state.ActivePlayerId)} wins.");
            return;
        }

        // Turn-scoped trackers reset as the new turn begins rather than
        // as the old one ends - see CleanUp's own remarks for the card
        // that forced this (an end-of-turn ability resolves after CleanUp
        // has returned, and must still be able to read the turn it is
        // ending).
        state.LogEvent(state.ActivePlayerId, $"{state.NameOf(state.ActivePlayerId)}'s turn", isTurnStart: true);
        state.GlobalsUsedThisTurn.Clear();
        state.ForesightUsedThisTurn.Clear();
        state.ChampionPowerUsedThisTurn.Clear();
        state.TurnNumber++;
        state.PurchasedThisTurn.Clear();
        state.PurchasedCharacterThisTurn.Clear();
        state.FieldedCharacterThisTurn.Clear();
        state.CharacterDiceKOdThisTurn.Clear();

        EventBus.Fire(state, queue, new GameEvent(TriggerKind.TurnStepEntered, null, state.ActivePlayerId, StepIds.StartOfTurn));

        state.MoveToStep(StepIds.ClearAndDraw);
        EventBus.Fire(state, queue, new GameEvent(TriggerKind.TurnStepEntered, null, state.ActivePlayerId, StepIds.ClearAndDraw));

        // Rule 2.3.1 - "At the start of this step, the Active player will
        // CLEAR all dice in their Reserve Pool to the Used Pile."
        // Deliberately the ACTIVE player only, and deliberately here
        // rather than at Clean Up: a player's leftover energy survives
        // their opponent's whole turn, which is exactly what lets the
        // INACTIVE player pay for Globals (rule 2.6.5.2). v2 previously
        // swept both players' pools at Clean Up, which silently left the
        // inactive player with nothing to spend.
        foreach (var die in state.DiceIn(state.ActivePlayerId, Zone.ReservePool).ToList())
        {
            die.Zone = Zone.UsedPile;
            die.CurrentFaceIndex = null;
        }

        // Rule 1.5.3.2/2.3 - carry over anything a KO (EffectInterpreter.
        // KoDie) or a card's own Prep effect left sitting in the Prep Area
        // since this player's last Roll & Reroll. Kept in its own zone
        // (DiceFromPrep) rather than merged into the same PrepArea the
        // fresh draw below uses, so that a die a card Preps *later in this
        // same Clear and Draw step* (e.g. a WhenDrawn reaction to the
        // DiceDrawn event fired below) is left alone: it lands in a now-
        // empty PrepArea after this sweep already ran, so it won't be
        // picked up until this same sweep runs again next turn. Ported
        // from v1's TurnEngine.ClearAndDraw - v2 never wired this up (see
        // the Zone enum's own remarks), which is what silently routed
        // every ordinary turn's draw through Prep Area instead of Drawn
        // This Turn/Carried From Prep (direct feedback, 2026-09-05).
        foreach (var die in state.DiceIn(state.ActivePlayerId, Zone.PrepArea).ToList())
            die.Zone = Zone.DiceFromPrep;

        var drawn = DrawFromBag(state, state.ActivePlayerId, state.Config.Rules.DrawCount, random);

        if (drawn.Count > 0)
        {
            EventBus.Fire(state, queue, new GameEvent(TriggerKind.DiceDrawn, null, state.ActivePlayerId, state.CurrentStepId));
        }

        // Rule 2.3.3 - the very first turn draws the normal count, then
        // sets ONE of those SAME drawn dice straight to Out of Play - not
        // an extra 5th draw on top (direct feedback, 2026-09-05: "the one
        // that goes to Out of Play is from the four that were drawn...
        // this preserves the standard deck-building trope of the first
        // hand being all starter cards/dice" - the Bag should end the
        // turn down by exactly DrawCount, not DrawCount + 1). Which one
        // is arbitrary (DrawFromBag's own random picks already decided
        // draw order), so the last one drawn is as good as any.
        if (state.IsFirstTurn && drawn.Count > 0)
        {
            drawn[^1].Zone = Zone.OutOfPlay;
            state.LogEvent(state.ActivePlayerId,
                $"{state.NameOf(state.ActivePlayerId)} draws {drawn.Count} dice, setting 1 Out of Play for going first.");
        }
        else
        {
            state.LogEvent(state.ActivePlayerId, $"{state.NameOf(state.ActivePlayerId)} draws {drawn.Count} {(drawn.Count == 1 ? "die" : "dice")}.");
        }

        // Deck-out (user-supplied rule, 2026-09-28): each die short of the
        // draw count - Bag and Used Pile both empty, i.e. too many dice
        // fielded or out of play - costs 1 life and grants 1 generic
        // Virtual energy for this Main Step (GameState.VirtualEnergy). A
        // player who fields everything will eventually lose this way,
        // which is the point: there's a reason to keep dice in the bag.
        var shortfall = state.Config.Rules.DrawCount - drawn.Count;
        state.VirtualEnergy.Remove(state.ActivePlayerId);
        if (shortfall > 0)
        {
            var player = state.GetPlayer(state.ActivePlayerId);
            player.Life -= shortfall;
            state.VirtualEnergy[state.ActivePlayerId] = shortfall;
            state.LogEvent(state.ActivePlayerId,
                $"{state.NameOf(state.ActivePlayerId)} can't draw {shortfall} {(shortfall == 1 ? "die" : "dice")}: " +
                $"takes {shortfall} damage and gains {shortfall} Virtual energy.");
            state.CheckGameOver();
        }

        state.IsFirstTurn = false;
        state.MoveToStep(StepIds.RollAndReroll);
    }

    // Rule 2.3.2/2.3.5-2.3.9 - draw randomly from the Bag, refilling from
    // the Used Pile (shuffled back in) whenever the Bag runs dry mid-draw,
    // stopping short (rather than throwing) only once both are truly
    // empty. Ported from v1's identical TurnEngine.DrawFromBag (Engine
    // project) - previously unported here (direct feedback, 2026-09-05:
    // drawing with only 1 die left in the Bag drew just that 1, instead
    // of refilling from the Used Pile and continuing to the real count).
    // Internal so ability draws (EffectInterpreter's DrawToZone) refill the
    // same way - Resurrection's Global drew nothing from an empty Bag
    // (direct feedback, 2026-09-27).
    internal static List<DieInstance> DrawFromBag(GameState state, string playerId, int count, Random random)
    {
        var drawn = new List<DieInstance>();
        for (var i = 0; i < count; i++)
        {
            var bag = state.DiceIn(playerId, Zone.Bag).ToList();
            if (bag.Count == 0)
            {
                var usedPile = state.DiceIn(playerId, Zone.UsedPile).ToList();
                if (usedPile.Count == 0) break;
                foreach (var die in usedPile) die.Zone = Zone.Bag;
                bag = state.DiceIn(playerId, Zone.Bag).ToList();
            }

            var picked = bag[random.Next(bag.Count)];
            picked.Zone = Zone.DiceFromBag; // out of the Bag immediately, so it isn't drawn twice this loop
            drawn.Add(picked);
        }

        return drawn;
    }

    // Rule 2.4.1/2.4.2 - rolls this turn's fresh draw (DiceFromBag) plus
    // whatever Clear and Draw carried over from the Prep Area
    // (DiceFromPrep), then lands every one of them straight in the
    // Reserve Pool - same two-phase move v1's own Roll uses (roll all,
    // then move all), and the same reason: rolling first keeps a die's
    // PRIOR face available for Awaken's own comparison a moment before it
    // would otherwise be overwritten. There is no separate "rolled but
    // not yet placed" holding zone (rule 2.4.2 itself, and v1's TurnEngine.
    // Roll remarks) - a die is either not yet rolled (DiceFromBag/
    // DiceFromPrep) or it's a real Reserve Pool die a player can already
    // choose to reroll (RerollOwn) or spend, immediately. v2 previously
    // routed this whole step through Prep Area instead and needed a
    // separate FinishRoll call to "commit" dice to the Reserve Pool -
    // that never matched what the two staging zones were declared for
    // (see the Zone enum's own remarks) and read as dice being "drawn
    // into Prep Area" rather than Drawn This Turn/Carried From Prep
    // (direct feedback, 2026-09-05). FinishRoll (below) still exists as
    // its own call - the client's explicit "done deciding, advance to
    // Main" action - it just no longer has any zone to move.
    //
    // Fires DieFaceChanged for every die rolled - this is the one face-
    // mutation site that exists so far; Reroll/Spin/SpinToEnergy (Phase 5)
    // and any future site MUST fire it too (Part 1's own warning: a
    // skipped site is the silently-never-fires bug class v1's Awaken/
    // Energize gate bug already taught this project).
    public static void Roll(GameState state, AbilityQueue queue, IDiceRoller roller)
    {
        RequireStep(state, TurnStep.RollAndReroll);

        state.RerolledThisStep.Clear();

        var dice = state.DiceIn(state.ActivePlayerId, Zone.DiceFromBag)
            .Concat(state.DiceIn(state.ActivePlayerId, Zone.DiceFromPrep))
            .ToList();

        foreach (var die in dice)
        {
            var definition = state.GetDieDefinition(die);
            var priorFace = state.GetCurrentFace(die); // null pre-roll - a dormant die has no "prior" face
            var newIndex = roller.Roll(definition);
            die.CurrentFaceIndex = newIndex;
            var newFace = definition.Faces[newIndex];

            // Always fires, prior face or not (Part 30) - a die rolling
            // for the first time (priorFace null, e.g. fresh off a card)
            // has nothing for Awaken's LevelIncreased to compare, which
            // EventBus's own null-conditional check already handles
            // correctly, but Energize's Stat-threshold check only cares
            // about NewFace and needs no comparison at all - skipping
            // emission here silently broke Energize for exactly that case.
            var payload = new DieFaceChangedPayload(priorFace, newFace, FaceChangeCause.Roll);
            EventBus.Fire(state, queue, new GameEvent(TriggerKind.DieFaceChanged, die, die.ControllerId, state.CurrentStepId, payload));
        }

        foreach (var die in dice)
            die.Zone = Zone.ReservePool;

        state.LogEvent(state.ActivePlayerId, $"{state.NameOf(state.ActivePlayerId)} rolls.");
    }

    // Rule 2.6.1 - the active player may reroll any of their own Reserve
    // Pool dice from this roll, once each, now that they can see the
    // results Roll produced. Mirrors ExecuteReroll's face-reassignment
    // shape (EffectInterpreter.cs) exactly, as a genuine player action
    // rather than something only a card can trigger.
    public static void RerollOwn(GameState state, AbilityQueue queue, IDiceRoller roller, IReadOnlyList<string> dieIds)
    {
        RequireStep(state, TurnStep.RollAndReroll);

        foreach (var dieId in dieIds)
        {
            var die = FindDie(state, dieId);
            if (die.ControllerId != state.ActivePlayerId || die.Zone != Zone.ReservePool)
                throw new InvalidOperationException($"Die '{dieId}' is not one of your own Reserve Pool dice.");
            if (!state.RerolledThisStep.Add(dieId))
                throw new InvalidOperationException($"Die '{dieId}' has already been rerolled this step.");

            var definition = state.GetDieDefinition(die);
            var priorFace = state.GetCurrentFace(die);
            var newIndex = roller.Roll(definition);
            die.CurrentFaceIndex = newIndex;
            var newFace = definition.Faces[newIndex];

            var payload = new DieFaceChangedPayload(priorFace, newFace, FaceChangeCause.Reroll);
            EventBus.Fire(state, queue, new GameEvent(TriggerKind.DieFaceChanged, die, die.ControllerId, state.CurrentStepId, payload));
        }
        if (dieIds.Count > 0) state.LogEvent(state.ActivePlayerId, $"{state.NameOf(state.ActivePlayerId)} rerolls {dieIds.Count} {(dieIds.Count == 1 ? "die" : "dice")}.");
        else state.LogEvent(state.ActivePlayerId, $"{state.NameOf(state.ActivePlayerId)} takes no reroll.");

        // Rule 2.4.3/2.4.4 - the reroll decision (any/some/none of the
        // rolled dice) is made ONCE; there is no second wave of picking
        // more dice to reroll after this. Advancing straight to Main here
        // - direct feedback, 2026-09-05, after RerollOwn stayed in Roll
        // and Reroll and let a player call it again with a different
        // selection - is what actually enforces that: RequireStep's guard
        // at the top of this method rejects any further RerollOwn call
        // once the step has moved on, the same way v1's own single Reroll
        // call (which also always advances the step) does.
        AdvanceToMain(state, queue);
    }

    // The active player's explicit "I'm not rerolling anything, advance
    // to Main" - the zero-dice-selected path through rule 2.4.3/2.4.4,
    // kept as its own call (rather than requiring RerollOwn(..., [])) to
    // match the two distinct buttons the client shows.
    // Great Horned Owl's Foresight: once per turn, during your Main Step,
    // reroll one die in your Reserve Pool.
    public static bool HasForesight(GameState state, string playerId) =>
        state.GetPlayer(playerId).ChampionId is { } championId
        && state.Config.Champions.FirstOrDefault(c => c.Id == championId)?.PassiveKind == ChampionPassiveKind.Foresight;

    public static void UseForesight(GameState state, AbilityQueue queue, IDiceRoller roller, string playerId, string dieId)
    {
        RequireStep(state, TurnStep.Main);
        if (playerId != state.ActivePlayerId)
            throw new InvalidOperationException("Foresight can only be used on your own turn.");
        if (!HasForesight(state, playerId))
            throw new InvalidOperationException("Your Champion doesn't have Foresight.");
        if (state.ForesightUsedThisTurn.Contains(playerId))
            throw new InvalidOperationException("Foresight has already been used this turn.");
        var die = FindDie(state, dieId);
        if (die.ControllerId != playerId || die.Zone != Zone.ReservePool || state.GetCurrentFace(die) is not { } priorFace)
            throw new InvalidOperationException("Foresight rerolls one of your own rolled Reserve Pool dice.");

        var definition = state.GetDieDefinition(die);
        die.CurrentFaceIndex = roller.Roll(definition);
        var newFace = definition.Faces[die.CurrentFaceIndex.Value];
        state.ForesightUsedThisTurn.Add(playerId);
        state.LogEvent(playerId, $"{state.NameOf(playerId)} uses Foresight to reroll {(die.CardId is { } c ? state.CardCatalog[c].Name : "a Tardigrade")}.");
        EventBus.Fire(state, queue, new GameEvent(TriggerKind.DieFaceChanged, die, die.ControllerId, state.CurrentStepId,
            new DieFaceChangedPayload(priorFace, newFace, FaceChangeCause.Reroll)));
    }

    public static void FinishRoll(GameState state, AbilityQueue queue)
    {
        RequireStep(state, TurnStep.RollAndReroll);
        state.LogEvent(state.ActivePlayerId, $"{state.NameOf(state.ActivePlayerId)} takes no reroll.");
        AdvanceToMain(state, queue);
    }

    // Shared by RerollOwn and FinishRoll - fires TurnStepEntered(Main), a
    // real gap until 2026-09-01: this is "the end of the Roll and Reroll
    // Step" the Energize keyword's own rule text names ("only check at
    // the end of the Step"), and nothing emitted it. EventBus.Fire's own
    // Energize carve-out (see its remarks) is what lets a listener
    // sitting in the Reserve Pool - where Roll already placed every
    // rolled die - actually hear it. No zone to move here (Roll already
    // did it - see Roll's own remarks for why).
    private static void AdvanceToMain(GameState state, AbilityQueue queue)
    {
        state.MoveToStep(StepIds.Main);
        EventBus.Fire(state, queue, new GameEvent(TriggerKind.TurnStepEntered, null, state.ActivePlayerId, StepIds.Main));
    }

    // Rule 2.6.2 - Purchase Dice. Energy must type-match the card's own
    // EnergySymbolId (2.6.2.3); a wild symbol satisfies any requirement.
    // Default destination is the Used Pile (2.6.2.6) - no support yet for
    // an ability overriding that (e.g. v1's "goes to your bag instead").
    public static void Purchase(GameState state, AbilityQueue queue, string dieId, IReadOnlyList<string> energyDieIdsToSpend)
    {
        RequireStep(state, TurnStep.Main);

        var die = FindDie(state, dieId);
        if (die.Zone != Zone.Unpurchased)
            throw new InvalidOperationException($"Die '{dieId}' is not available to purchase.");

        var card = state.CardCatalog[die.CardId!];

        // Rule 2.6.2.1/2.1.2 - Basic Action cards are community property.
        var isCommunity = card.CardType.IsCommunity();
        if (!isCommunity && die.OwnerId != state.ActivePlayerId)
            throw new InvalidOperationException($"Die '{dieId}' belongs to your opponent's team and isn't a Basic Action.");

        // Blob / Drax (V2_VOCABULARY_HISTORY.md Part 20). Card-scoped and
        // per-player: the same card stays purchasable by its other owner.
        if (!QueryEngine.CanPurchase(state, state.ActivePlayerId, card.Id))
            throw new InvalidOperationException($"'{card.Name}' cannot be purchased right now.");

        var energyDice = ResolveOwnReservePoolEnergy(state, energyDieIdsToSpend);

        // Phase 5's PurchaseModifier effect (Appendix A: GrantNextPurchase
        // Discount/GrantNextPurchaseGoesToBag) - a one-shot, per-controller
        // offer consumed by the first purchase matching its own CardKind
        // (null = matches any), on top of whatever QueryEngine's own
        // continuous registry already applies.
        var pending = QueryEngine.NextPurchaseModifier(state, card, state.ActivePlayerId);
        var destinationRules = state.PendingPurchaseModifiers.Where(m => m.PlayerId == state.ActivePlayerId
            && card.CardType.Matches(m.CardKind) && m.GoesToZone is not null && (m.EveryPurchase || m == pending)).ToList();
        var cost = QueryEngine.GetPurchaseCostNow(state, card, state.ActivePlayerId);
        var payment = SpendEnergy(state, energyDice, cost, card.EnergySymbolIds, payerId: state.ActivePlayerId);

        die.ControllerId = state.ActivePlayerId; // rule 1.1.4 - purchaser becomes controller
        die.Zone = destinationRules.LastOrDefault(m => !m.OptionalDestination)?.GoesToZone ?? Zone.UsedPile;
        if (pending is { EveryPurchase: false }) state.PendingPurchaseModifiers.Remove(pending);

        state.PurchasedThisTurn.Add(state.ActivePlayerId);
        if (card.CardType == CardType.Character) state.PurchasedCharacterThisTurn.Add(state.ActivePlayerId);
        state.LogEvent(state.ActivePlayerId, pending is { Delta: < 0 }
            ? $"{state.NameOf(state.ActivePlayerId)} purchases {card.Name} for {cost} (discounted)."
            : $"{state.NameOf(state.ActivePlayerId)} purchases {card.Name}.");
        EventBus.Fire(state, queue, new GameEvent(TriggerKind.PurchaseMade, die, state.ActivePlayerId, state.CurrentStepId,
            new PaymentPayload(PaymentPurpose.Purchase, die.Id, payment)));
        foreach (var route in destinationRules.Where(m => m.OptionalDestination))
            queue.Enqueue(null, state.ActivePlayerId, TriggerKind.PurchaseMade,
                new Conditional(new InZone(Zone.UsedPile, "event"),
                    new MayPay(null, new MoveDie(new TargetFilter(Bound: "event"), route.GoesToZone!.Value),
                        Prompt: $"put {card.Name} directly into your {route.GoesToZone}?")),
                die.Id, sourceName: route.SourceName, isGranted: true);
    }

    // Rule 2.6.3 - Field Character Dice. Fielding cost may be paid with
    // any energy type (2.6.3.2) - no type-matching requirement, unlike
    // Purchase. Sources only from the Reserve Pool, showing a character
    // face (a die must be rolled to be fielded).
    // `free`: Golden Eagle's once-per-turn Champion power - no fielding cost
    // (ChampionPowers.CanFieldFree).
    public static void Field(GameState state, AbilityQueue queue, string dieId, IReadOnlyList<string> energyDieIdsToSpend, bool free = false)
    {
        RequireStep(state, TurnStep.Main);

        var die = FindDie(state, dieId);
        if (die.ControllerId != state.ActivePlayerId || die.Zone != Zone.ReservePool)
            throw new InvalidOperationException($"Die '{dieId}' cannot be fielded from its current state.");

        var face = state.GetCurrentFace(die);
        if (face?.Character is null)
            throw new InvalidOperationException($"Die '{dieId}' is not on a character face.");

        // Blob / Drax / Magneto AOU139's "Professor X can't be fielded".
        // Sidekicks have no card and so can never be locked out.
        if (die.CardId is { } fieldCardId && !QueryEngine.CanField(state, die.ControllerId, fieldCardId))
            throw new InvalidOperationException($"'{state.CardCatalog[fieldCardId].Name}' cannot be fielded right now.");

        var payment = new EnergyPayment([], 0);
        if (free)
        {
            if (!ChampionPowers.CanFieldFree(state, die.ControllerId))
                throw new InvalidOperationException("Your Champion can't field a die for free right now.");
            state.ChampionPowerUsedThisTurn.Add(die.ControllerId);
        }
        else
        {
            var energyDice = ResolveOwnReservePoolEnergy(state, energyDieIdsToSpend);
            var cost = QueryEngine.GetFieldingCost(state, die);
            payment = SpendEnergy(state, energyDice, cost, requiredSymbolIds: [], payerId: state.ActivePlayerId);
        }

        die.Zone = Zone.FieldZone;
        state.FieldedCharacterThisTurn.Add(die.ControllerId);
        var fieldedName = die.CardId is { } fieldedCardId ? state.CardCatalog[fieldedCardId].Name : "a Tardigrade";
        state.LogEvent(die.ControllerId, free
            ? $"{state.NameOf(die.ControllerId)} fields {fieldedName} for free ({ChampionPowers.Of(state, die.ControllerId)?.Name})."
            : $"{state.NameOf(die.ControllerId)} fields {fieldedName}.");

        // Rule 2.6.3.6 - "when fielded" fires immediately upon entering
        // the Field Zone, which is why this die is already eligible to
        // react to its OWN fielding (Fire scans active dice, and it's
        // active as of the line above).
        EventBus.Fire(state, queue, new GameEvent(TriggerKind.DieFielded, die, die.ControllerId, state.CurrentStepId,
            new PaymentPayload(PaymentPurpose.Fielding, die.Id, payment)));
        foreach (var spentId in payment.Spent.Select(p => p.DieId).Distinct())
            EventBus.Fire(state, queue, new GameEvent(TriggerKind.EnergySpent, FindDie(state, spentId),
                die.ControllerId, state.CurrentStepId, new PaymentPayload(PaymentPurpose.Fielding, die.Id, payment)));
    }

    // Rule 2.6.5.2/2.6.5.4 - a paid Global ability. Addressed by CARD,
    // not by a die: a Global is usable by card ownership alone, with no
    // die of that card active anywhere (v1's UseGlobalAbility keys on
    // (cardId, playerId) for exactly this reason). And per the TURN
    // SUMMARY's Main Step - "Both players can use Global Abilities
    // (Inactive player after priority passes)" - `playerId` is whoever
    // is using it, NOT necessarily the active player.
    //
    // Corrected 2026-08-24: Phase 4 built this die-scoped, which made a
    // Global printed on a Basic Action card unusable (no such die is
    // ever fielded - Archnemesis DPS001) and locked the inactive player
    // out of every Global.
    //
    // abilityIndex selects among a card's own Global entries (a card
    // could print more than one); the caller is expected to know which
    // it is invoking.
    public static void UseGlobal(GameState state, AbilityQueue queue, string cardId, string playerId, int abilityIndex, IReadOnlyList<string> energyDieIdsToSpend)
    {
        if (state.CurrentStep is not (TurnStep.Main or TurnStep.Attack))
            throw new InvalidOperationException("Global abilities are usable during the Main phase or the Attack phase's action window.");

        // Catalog membership is the "is this card in this game" test,
        // matching v1, which checks the same thing and no more. The
        // stricter reading - the card must be on one of the two team
        // rosters - belongs at the API layer (Phase 9), where rosters
        // are authoritative and a catalog may legitimately be broader.
        if (!state.CardCatalog.TryGetValue(cardId, out var card))
            throw new InvalidOperationException($"Unknown card '{cardId}'.");
        // The one place that still indexes card.Abilities directly, and
        // deliberately so: a Global's ADDRESS is (cardId, abilityIndex),
        // with no die involved (Globals are card-scoped - rule 2.6.5.2).
        // Routing this through QueryEngine.AbilitiesOf would shift every
        // Global's index the moment a card gained PermanentAbilities, so
        // permanent text must never be spliced into this list
        // (V2_VOCABULARY_HISTORY.md Part 21). None of the 34 immune clauses is a
        // Global, so nothing needs that today.
        //
        // Blanking a Global is card-scoped too, and lands with the
        // card-scoped suppression store in the next increment - it
        // belongs here, not in AbilitiesOf.
        if (abilityIndex < 0 || abilityIndex >= card.Abilities.Count || card.Abilities[abilityIndex].Trigger != TriggerKind.Global)
            throw new InvalidOperationException($"Card '{cardId}' has no Global ability at index {abilityIndex}.");

        // Four of the blanking cards say "including Global Abilities"
        // explicitly, and this is the check that honours them. It is
        // card-scoped because a Global is: no die is involved, so
        // AbilitiesActive could never have covered this.
        if (!QueryEngine.CardTextActive(state, playerId, cardId))
            throw new InvalidOperationException($"'{card.Name}''s text is being ignored, so its Global cannot be used.");

        var ability = card.Abilities[abilityIndex];

        if (ability.OncePerTurn && state.GlobalsUsedThisTurn.Contains((playerId, cardId)))
            throw new InvalidOperationException($"'{card.Name}''s Global has already been used this turn.");
        if (GlobalDoesNothing(state, playerId, card, abilityIndex) is { } pointless)
            throw new InvalidOperationException(pointless);

        var energyDice = ResolveReservePoolEnergy(state, playerId, energyDieIdsToSpend);
        var cost = QueryEngine.GetGlobalEnergyCost(state, card, ability, playerId);
        // Rule 1.5.8.5 - the INACTIVE player's spent energy goes to the
        // Used Pile rather than Out of Play, since Out of Play is an
        // active-player-turn concept. Only reachable now that the
        // inactive player can use Globals at all.
        SpendEnergy(state, energyDice, cost,
            ability.EnergyCost?.RequiredSymbolId is { } required ? [required] : [],
            playerId == state.ActivePlayerId ? Zone.OutOfPlay : Zone.UsedPile,
            payerId: playerId);

        if (ability.OncePerTurn) state.GlobalsUsedThisTurn.Add((playerId, cardId));
        state.LogEvent(playerId, $"{state.NameOf(playerId)} uses {card.Name}'s Global.");

        // Rule 3.1.16 - Globals enqueue like any other triggered ability;
        // using one IS the trigger, so there's no event to fire. Source
        // die id is null: the ability belongs to the card, not to any
        // die, so there is no "self" to bind (see MayPay's own remarks on
        // its stand-in candidate for the card-scoped case).
        queue.Enqueue(null, playerId, TriggerKind.Global, ability.Effect, sourceName: card.Name);
    }

    // Rule 2.6.4.1 (Phase 8 - the first Basic Action cards migrated needed
    // a real way to be "used" at all). Default destination for a used die
    // is Out of Play; a card's own WhenUsed ability can move it elsewhere
    // afterward once the queue drains (Shocking Grasp's own "you may Prep
    // this die," V2_VOCABULARY.md's own MayPay motivating example - its
    // MoveDie(Self, PrepArea) runs after this returns and overrides the
    // default). Epic/Continuous Basic Action mechanics (rule 1.2.3,
    // 2.6.4.2 - a once-per-turn limiter, returning to the card instead of
    // Out of Play, a Continuous die fielded instead of resolved
    // immediately) are NOT modeled - CardType has no Epic/Continuous
    // distinction in the closed vocabulary; not exercised by anything
    // migrated so far (Cosmic Cube "Switch life totals," the one curated-
    // team Epic card, is already tailed for its own SwapLife gap).
    public static void UseAction(GameState state, AbilityQueue queue, string dieId)
    {
        if (state.CurrentStep is not (TurnStep.Main or TurnStep.Attack))
            throw new InvalidOperationException("Action dice are usable during the Main phase or the Attack phase's action window.");

        var die = FindDie(state, dieId);
        if (die.ControllerId != state.ActivePlayerId || die.Zone != Zone.ReservePool)
            throw new InvalidOperationException($"Die '{dieId}' must be your own Reserve Pool die to use as an Action die.");

        var cardId = die.CardId ?? throw new InvalidOperationException($"Die '{dieId}' has no card - only card dice can be used as Action dice.");
        var card = state.CardCatalog[cardId];
        if (!card.CardType.IsActionDie())
            throw new InvalidOperationException($"Card '{cardId}' is not an Action card.");
        // Only a die showing an action face can be used - one that rolled
        // energy is just energy (the DPS migration never needed this check:
        // nothing reached UseAction except through tests handing it the
        // right face).
        if (state.GetCurrentFace(die)?.Kind != FaceKind.ActionFace)
            throw new InvalidOperationException($"'{card.Name}' rolled energy, not its action face - it can only be spent as energy.");
        if (ActionDoesNothing(state, die) is { } pointless)
            throw new InvalidOperationException(pointless);

        state.LogEvent(die.ControllerId, $"{state.NameOf(die.ControllerId)} uses {card.Name}.");
        die.Zone = Zone.OutOfPlay;
        EventBus.Fire(state, queue, new GameEvent(TriggerKind.DieUsed, die, die.ControllerId, state.CurrentStepId));
    }

    // Rule 2.6.4.6 / 3.1.10 - no using an Action die (or a Global) for no
    // result. Why not, in words for the player, or null if it could do
    // something. The page asks before offering the button (V2Dtos), so
    // nobody has to press it to find out (2026-12-30). A card with no
    // modelled use ability at all isn't judged (nothing to judge -
    // AbilityPreview's own "permissive" stance).
    public static string? ActionDoesNothing(GameState state, DieInstance die)
    {
        if (die.CardId is not { } id || !state.CardCatalog.TryGetValue(id, out var card)) return null;
        var useAbilities = card.Abilities.Where(a => a.Trigger == TriggerKind.DieUsed).ToList();
        if (useAbilities.Count == 0
            || useAbilities.Any(a => AbilityPreview.CouldHaveResult(state, die.ControllerId, a.Effect, ProtectionFrom.Action))) return null;
        // The usual surprise: once the fight is on, most of the creatures
        // have left the Field, and "a fielded creature" can't reach them.
        var fighting = card.RawText.Contains("fielded creature", StringComparison.OrdinalIgnoreCase)
            && state.Dice.Any(d => d.Zone == Zone.AttackZone);
        return $"{card.Name} would do nothing right now."
            + (fighting ? " It only reaches creatures in the Field, not ones attacking or blocking." : "");
    }

    public static string? GlobalDoesNothing(GameState state, string playerId, CardDef card, int abilityIndex) =>
        AbilityPreview.CouldHaveResult(state, playerId, card.Abilities[abilityIndex].Effect, ProtectionFrom.Global)
            ? null : $"{card.Name}'s Global would do nothing right now.";

    public static void EnterAttackStep(GameState state, AbilityQueue queue)
    {
        RequireStep(state, TurnStep.Main);

        // TURN SUMMARY, Main Step: "At the end of this step, move any
        // unfielded Superstar dice to the Used Pile" ("Superstar" is the
        // WWE set's word for Character). Only character-FACED dice go -
        // energy stays in the Reserve Pool until the owner's next Clear
        // and Draw, and unused Action dice go at Clean Up instead.
        state.MoveToStep(StepIds.MainEnd);
        state.VirtualEnergy.Remove(state.ActivePlayerId); // lasts only through Main (ClearAndDraw)
        // A face carrying energy stays, even if it also carries stats
        // (Dice Kingdom's hybrid Tardigrade faces - user call, 2026-09-29):
        // it's still energy, spendable on a Global during the opponent's
        // turn. Only a stats-only face is swept.
        foreach (var die in state.DiceIn(state.ActivePlayerId, Zone.ReservePool).ToList())
        {
            if (state.GetCurrentFace(die) is not { Character: not null } face || face.SymbolCount > 0) continue;
            die.Zone = Zone.UsedPile;
            die.CurrentFaceIndex = null;
        }

        state.MoveToStep(StepIds.SelectAttackers); // Spike C - the Attack phase's first step
        EventBus.Fire(state, queue, new GameEvent(TriggerKind.TurnStepEntered, null, state.ActivePlayerId, StepIds.SelectAttackers));
    }

    // A player may decline to attack at all. Ported from v1's identical
    // TurnEngine.SkipAttackStep (Engine project), which jumps straight
    // from Main to Clean Up - V2 has no single transition to jump to
    // that way (CleanUp requires TurnStep.Attack, and there's no "empty
    // combat" shortcut into it), so this runs the real Combat pipeline
    // with nobody attacking, nothing blocked, and no damage assigned,
    // landing on the same ReturnToField step a real (empty) combat ends
    // on - one call, same as v1's one call, just via the granular V2
    // steps instead of a direct step assignment. Every step's real
    // events still fire along the way (DieAttacks/DieBlocks would if
    // there were any, TurnStepEntered for each sub-step), so a future
    // ability hooked to one of them still sees it. No forced-attack
    // keyword exists in this catalog yet (V2_PLAN.md ground rule 2), so
    // there's nothing here to reject the way v1's MustAttackThisTurn
    // check does - CombatEngine.DeclareAttackers's own MustAttack check
    // still applies if that ever changes.
    public static void SkipAttackStep(GameState state, AbilityQueue queue)
    {
        RequireStep(state, TurnStep.Main);
        EnterAttackStep(state, queue);
        CombatEngine.DeclareAttackers(state, queue, new Dictionary<string, int>());
        CombatEngine.DeclareBlockers(state, queue, new CombatAssignment(), []);
        CombatEngine.AssignCombatDamage(state, queue, new CombatAssignment(), new Dictionary<string, IReadOnlyDictionary<string, int>>());
    }

    // Unused action-face dice and Out of Play dice (spent energy) sweep to
    // the Used Pile; leftover energy stays in the Reserve Pool (rule
    // 2.8.4); Field/Attack Zone dice remain in play.
    // AppliedModifiers expire per their Duration (Phase 3 - port of v1's
    // "AppliedModifiers cleared at Clean Up" fix, a real bug once when it
    // was missing). Then pass the turn and fire TurnStepEntered(ClearAndDraw)
    // for whoever's turn it now is.
    public static void CleanUp(GameState state, AbilityQueue queue)
    {
        RequireStep(state, TurnStep.Attack);

        var endingPlayerId = state.ActivePlayerId;

        // "At the end of your turn" abilities (Colossus "Piotr", DPS103).
        // Now addressable: Spike C gave EventFilter a Step discriminator,
        // so a listener can name `cleanup` specifically instead of
        // matching every TurnStepEntered. Fired FIRST, before any sweep
        // or expiry below, and attributed to the ENDING player so an
        // EventFilter{Ownership: Own, Step: cleanup} reads as "my turn is
        // ending".
        //
        // Caveat, documented rather than papered over: nothing drains the
        // queue here (AbilityQueue's enqueue/drain split - the caller
        // drains), so an end-of-turn ability actually RESOLVES after this
        // method has swept and passed the turn. Harmless for Colossus
        // (Field Zone dice, which its PerMatch counts, survive the sweep,
        // and "your opponent" resolves against the ability's own
        // controller). A future end-of-turn card reading Reserve Pool or
        // active-player state would NOT be safe - that needs an explicit
        // drain point here, which is a Phase 9 API-shape decision.
        state.MoveToStep(StepIds.CleanUp);
        state.PriorityPlayerId = null; // next turn's windows open fresh (Priority.Sync)
        state.PriorityWindowStepId = null;
        EventBus.Fire(state, queue, new GameEvent(TriggerKind.TurnStepEntered, null, endingPlayerId, StepIds.CleanUp));

        // Keyword Deadly - a persistent ability, so it resolves here: every
        // die still on the Field that was engaged with a Deadly die is KO'd
        // (a die already KO'd in combat is simply not in the Field Zone).
        foreach (var id in state.DeadlyEngagedDieIds.Keys.ToList())
        {
            var engaged = state.Dice.First(d => d.Id == id);
            if (engaged.Zone == Zone.FieldZone)
            {
                state.LogEvent(engaged.ControllerId, "A Deadly die's engagement knocks out " + (engaged.CardId is { } cid ? state.CardCatalog[cid].Name : "a Tardigrade") + ".");
                EffectInterpreter.KoDie(state, queue, engaged, triggersKOAbilities: true, causedBy: state.OpponentOf(engaged.ControllerId));
            }
        }
        state.DeadlyEngagedDieIds.Clear();

        // Keyword Intimidate - "until end of turn": every Intimidated die,
        // whoever's, comes back on the face it left on. Not "fielded" (no
        // On Field trigger, no cost), and it lost its damage and this
        // turn's modifiers on the way out (EffectInterpreter.MoveToZone).
        foreach (var die in state.Dice.Where(d => d.Zone == Zone.Intimidated).ToList())
        {
            die.Zone = Zone.FieldZone;
            die.IntimidatedBy = null;
            state.LogEvent(die.ControllerId, (die.CardId is { } cid ? state.CardCatalog[cid].Name : "A Tardigrade") + " returns to the Field.");
        }

        // TURN SUMMARY, Cleanup Step: "Move any unused Action Dice to the
        // Used Pile" and "End turn. Move dice from Out of Play to the
        // Used Pile." NOT the whole Reserve Pool - leftover energy
        // survives until its owner's own next Clear and Draw (rule
        // 2.3.1), which is what funds the inactive player's Globals.
        foreach (var player in new[] { state.PlayerOne, state.PlayerTwo })
        {
            // Rule 2.8.3 - only those on their ACTION face: an action die
            // that rolled energy is just energy, and stays (2.8.4).
            var unusedActionDice = state.DiceIn(player.Id, Zone.ReservePool)
                .Where(d => d.CardId is { } cardId && state.CardCatalog[cardId].CardType.IsActionDie()
                    && state.GetCurrentFace(d)?.Kind == FaceKind.ActionFace);
            foreach (var die in unusedActionDice.Concat(state.DiceIn(player.Id, Zone.OutOfPlay)).ToList())
            {
                die.Zone = Zone.UsedPile;
                die.CurrentFaceIndex = null;
                // Leaving active play (rule 3.4.5.4's own reasoning,
                // applied here same as EffectInterpreter.MoveToZone) - an
                // unblocked attacker sitting in Out of Play since combat
                // still needs this reset once it actually leaves for good.
                die.Damage = 0;
                die.GrantedTags.Clear();
                die.GrantedAbilities.Clear();
                die.Suppressions.Clear();
                die.CombatFlags.Clear();
                die.CombatFlagSources.Clear();
            }
        }

        // Rule 2.8.1 - clear damage on Character dice that were NOT KO'd
        // (a KO'd die already had its Damage reset when it left the Field/
        // Attack Zone - see EffectInterpreter.MoveToZone/Ko). Every
        // survivor still sitting in the Field Zone keeps its face/stats
        // but loses whatever damage combat marked on it this turn,
        // regardless of controller.
        foreach (var die in state.DiceIn(state.PlayerOne.Id, Zone.FieldZone).Concat(state.DiceIn(state.PlayerTwo.Id, Zone.FieldZone)))
            die.Damage = 0;

        foreach (var die in state.Dice)
        {
            // EndOfTurn always expires here. UntilYourNextTurn survives one
            // MORE Clean Up (the granter's opponent's turn) and expires at
            // the Clean Up that hands control back to the granter - i.e.
            // exactly "gone by the start of your next turn" (see
            // V2_VOCABULARY_HISTORY.md Part 1's Duration note). Permanent never
            // expires on its own.
            die.AppliedModifiers.RemoveAll(m =>
                m.Duration == Duration.EndOfTurn ||
                (m.Duration == Duration.UntilYourNextTurn && m.GrantedDuringPlayerId != endingPlayerId));

            // Phase 5's GrantedTag follows AppliedModifier's own Duration
            // expiry rule exactly (same three-value enum, same
            // GrantedDuringPlayerId convention). CombatFlags have no
            // Duration of their own - every real use is "(this turn)," so
            // they always clear here, unconditionally.
            die.GrantedTags.RemoveAll(t =>
                t.Duration == Duration.EndOfTurn ||
                (t.Duration == Duration.UntilYourNextTurn && t.GrantedDuringPlayerId != endingPlayerId));
            die.GrantedAbilities.RemoveAll(a =>
                a.Duration == Duration.EndOfTurn ||
                (a.Duration == Duration.UntilYourNextTurn && a.GrantedDuringPlayerId != endingPlayerId));
            die.Suppressions.RemoveAll(s =>
                s.Duration == Duration.EndOfTurn ||
                (s.Duration == Duration.UntilYourNextTurn && s.GrantedDuringPlayerId != endingPlayerId));
            die.CombatFlags.Clear();
            die.CombatFlagSources.Clear();
        }

        // Card-scoped suppression expires on the same rules. It lives on
        // GameState rather than a die, so it is swept once here rather
        // than per die - and unlike the die-scoped kind it survives its
        // target leaving play, because the card is still on the team.
        state.CardSuppressions.RemoveAll(s =>
            s.Duration == Duration.EndOfTurn ||
            (s.Duration == Duration.UntilYourNextTurn && s.GrantedDuringPlayerId != endingPlayerId));

        state.GrantedTargetingProtections.RemoveAll(protection =>
            protection.Duration == Duration.EndOfTurn ||
            (protection.Duration == Duration.UntilYourNextTurn && protection.ControllerId != endingPlayerId));

        // Turn-scoped TRACKERS are deliberately NOT reset here - they are
        // reset at the start of the next turn instead (ClearAndDraw).
        // Found via Jean Grey "Peaceful Coexistence" (DPS035), whose
        // "if no character dice were KO'd that turn" condition reads
        // exactly this state: an end-of-turn ability only RESOLVES after
        // CleanUp returns (the caller drains the queue), so clearing here
        // meant she always saw an empty KO set and always scored her
        // Loyalty Counter. Resetting at turn start instead leaves the
        // just-ended turn's facts readable for precisely as long as
        // end-of-turn abilities need them, and is equivalent for every
        // within-turn reader.
        //
        // Grants still expire HERE, not at turn start - the rulebook's
        // Cleanup Step is "end all effects", and a "this turn" grant must
        // not survive into the opponent's turn.
        state.PendingPurchaseModifiers.RemoveAll(m => (m.GrantedDuringPlayerId ?? m.PlayerId) == endingPlayerId);
        state.GrantedTriggeredAbilities.RemoveAll(g => g.Duration == Duration.EndOfTurn ||
            (g.Duration == Duration.UntilYourNextTurn && g.GrantedDuringPlayerId != endingPlayerId));
        state.LogEvent(endingPlayerId, $"{state.NameOf(endingPlayerId)} ends their turn.");
        state.ActivePlayerId = state.OpponentOf(state.ActivePlayerId);
        state.MoveToStep(StepIds.StartOfTurn);

        EventBus.Fire(state, queue, new GameEvent(TriggerKind.TurnStepEntered, null, state.ActivePlayerId, StepIds.StartOfTurn));
    }

    // Rule 2.6.2.3 - the amount may be paid with any energy, but "if the
    // card has one or more energy types then at least one of the energy
    // you spend must match EACH of the energy type(s)". Crossover
    // characters carry two or more (some carry all four), which is why
    // this takes a list rather than the single symbol it took until
    // 2026-08-24. Wild satisfies any requirement.
    //
    // `payerId`'s Virtual energy (deck-out, GameState.VirtualEnergy) is
    // generic and spent automatically, before any die: it can't be kept
    // past this Main Step, so there's never a reason to hold it. It can't
    // satisfy a type requirement (it's generic), so the amount used is the
    // most that still leaves the offered dice covering every required type,
    // preferring whichever amount wastes the fewest pips - a client that
    // doesn't know about Virtual energy and offers dice for the full cost
    // still works, the surplus dice are simply left untouched.
    private static EnergyPayment SpendEnergy(
        GameState state, IReadOnlyList<DieInstance> energyDice, int amountNeeded,
        IReadOnlyList<string> requiredSymbolIds, Zone spentZone = Zone.OutOfPlay, string? payerId = null)
    {
        var virtualAvailable = payerId is null ? 0 : Math.Min(state.VirtualEnergyOf(payerId), amountNeeded);
        Exception? lastError = null;
        (int Virtual, int Overspend)? best = null;
        for (var v = virtualAvailable; v >= 0; v--)
        {
            try
            {
                var overspend = SpendDice(state, energyDice, amountNeeded - v, amountNeeded > 0, requiredSymbolIds, spentZone, dryRun: true);
                if (best is null || overspend < best.Value.Overspend) best = (v, overspend);
                if (overspend == 0) break;
            }
            catch (InvalidOperationException ex) { lastError ??= ex; }
        }
        if (best is not { } pick) throw lastError!;
        var spent = new List<SpentEnergy>();
        SpendDice(state, energyDice, amountNeeded - pick.Virtual, amountNeeded > 0, requiredSymbolIds, spentZone, dryRun: false, spent);
        if (pick.Virtual > 0) state.VirtualEnergy[payerId!] = state.VirtualEnergyOf(payerId!) - pick.Virtual;
        return new EnergyPayment(spent.AsReadOnly(), pick.Virtual);
    }

    // Paying an energy cost in the middle of an ability (MayPayEnergy -
    // Breath Weapon), with the same rules as a Global: the payer's own
    // Reserve Pool dice, partial spend, Out of Play on their own turn and
    // the Used Pile otherwise. Throws if the dice don't cover it.
    public static void PayAbilityEnergy(GameState state, string payerId, IReadOnlyList<string> dieIds, int amount)
    {
        var dice = dieIds.Select(id => FindDie(state, id)).ToList();
        if (dice.Any(d => d.ControllerId != payerId || d.Zone != Zone.ReservePool))
            throw new InvalidOperationException("Pay with your own Reserve Pool energy.");
        SpendEnergy(state, dice, amount, [], payerId == state.ActivePlayerId ? Zone.OutOfPlay : Zone.UsedPile, payerId);
    }

    // The die half of SpendEnergy; returns the overspent pip count.
    // `dryRun` validates without moving anything.
    private static int SpendDice(
        GameState state, IReadOnlyList<DieInstance> energyDice, int amountNeeded, bool typesApply,
        IReadOnlyList<string> requiredSymbolIds, Zone spentZone, bool dryRun, List<SpentEnergy>? spent = null)
    {
        var wildIds = new HashSet<string>(state.Config.EnergySymbols.Where(s => s.IsWild).Select(s => s.Id));
        var genericIds = new HashSet<string>(state.Config.EnergySymbols.Where(s => s.IsGeneric).Select(s => s.Id));

        // A cost of 0 bypasses the type requirement too - a free
        // purchase/field has nothing for the type check to apply to.
        // Caught while designing the Phase 2 test, but a real latent bug
        // regardless (a discount can legitimately bring a cost to 0).
        // `typesApply` is about the ORIGINAL cost, not the dice's share of
        // it: Virtual energy is generic, so it can shrink what the dice
        // owe to 0 but never excuse them from covering the type.
        var unmatched = !typesApply ? [] : new HashSet<string>(requiredSymbolIds);
        var wildPips = 0;

        // Rule 2.6.1.4 - stop consuming dice the instant the amount is
        // met; anything offered beyond that stays completely untouched
        // (still spendable later this turn) rather than being spent for
        // no reason. At most one die - the last one needed - can ever be
        // partially spent, by construction: every die included before it
        // was required in full to reach amountNeeded. Direct feedback
        // (2026-09-05): "we need to be able to partially spend energy" -
        // previously every OFFERED die was spent in full regardless of
        // how much was actually needed.
        var included = new List<DieInstance>();
        var total = 0;
        foreach (var die in energyDice)
        {
            if (total >= amountNeeded) break;
            var face = state.GetCurrentFace(die) ?? throw new InvalidOperationException($"Die '{die.Id}' is not showing a face.");
            included.Add(die);
            // Generic counts here and ONLY here - rule 1.4.3: it "can be
            // spent on purchasing/fielding/abilities but is not considered
            // to be any type of energy".
            total += face.Symbols.Sum(s => s.Count);

            foreach (var symbol in face.Symbols)
            {
                // Generic never satisfies a type requirement (rule 1.4.3).
                //
                // To be precise about what this is and is not saying:
                // requiredSymbolIds is the card's PURCHASE COST - the
                // symbols in its top-left corner - and no card prints
                // generic there. Plenty of cards print generic on a
                // FACE: every Crossover's single energy face is generic
                // (Cosmic Treadmill GAF009 shows one), and every Basic
                // Action die's three energy faces are. Those arrive here
                // as symbols on the offered dice, which is exactly what
                // this line has to ignore for the type check while
                // `total` above still counts them.
                if (genericIds.Contains(symbol.SymbolId)) continue;
                if (wildIds.Contains(symbol.SymbolId)) wildPips += symbol.Count;
                else unmatched.Remove(symbol.SymbolId);
            }
        }

        // Each wild PIP stands in for one outstanding type, not all of
        // them: rule 1.4.3 says a wildcard represents "any of the four
        // energy types" - one energy, one type. Applied after the real
        // symbols so a wild is never spent covering a type that a printed
        // symbol already covered.
        while (wildPips > 0 && unmatched.Count > 0)
        {
            unmatched.Remove(unmatched.First());
            wildPips--;
        }

        if (total < amountNeeded)
            throw new InvalidOperationException($"Not enough energy offered (needs {amountNeeded}, offered {total}).");
        if (unmatched.Count > 0)
            throw new InvalidOperationException($"Offered energy doesn't include the required symbol(s) {string.Join(", ", unmatched)}.");

        var overspend = total - amountNeeded;
        if (dryRun) return overspend;
        for (var i = 0; i < included.Count; i++)
        {
            var die = included[i];
            var isPartial = i == included.Count - 1 && overspend > 0;
            var symbols = state.GetCurrentFace(die)!.Symbols;
            var keptPartial = isPartial && TrySpinDown(state, die, overspend);
            // Retained pips were not spent. If no lower face exists, the whole die is consumed.
            var retained = keptPartial ? overspend : 0;
            foreach (var symbol in symbols)
            {
                var count = symbol.Count - Math.Min(retained, symbol.Count);
                retained -= symbol.Count - count;
                if (count > 0) spent?.Add(new SpentEnergy(die.Id, die.CardId, symbol.SymbolId, count));
            }
            if (keptPartial) continue; // stays in place, showing the reduced face
            die.Zone = spentZone;
        }
        return overspend;
    }

    // Rule 2.6.1.4 - a die spent for less than its printed face value
    // spins to whichever OTHER face of the SAME physical die shows
    // exactly the leftover amount of the same energy type, staying right
    // where it is (still spendable later this turn) instead of being
    // fully consumed. Only ever tried on a face offering exactly one
    // symbol type - true of every hybrid Character/Tardigrade energy
    // face in this catalog; anything else (or a die with no matching
    // lower face at all - the no-energy L2 face, a Tardigrade's single-Wild faces, a
    // Character's own single-energy face) just falls back to a full
    // consume via the caller's own `spentZone` assignment.
    private static bool TrySpinDown(GameState state, DieInstance die, int leftover)
    {
        var face = state.GetCurrentFace(die)!;
        if (face.Symbols.Count != 1) return false;
        var symbolId = face.Symbols[0].SymbolId;

        var faces = state.GetDieDefinition(die).Faces;
        for (var i = 0; i < faces.Count; i++)
        {
            var candidate = faces[i].Symbols;
            if (candidate.Count == 1 && candidate[0].SymbolId == symbolId && candidate[0].Count == leftover)
            {
                die.CurrentFaceIndex = i;
                return true;
            }
        }
        return false;
    }

    private static List<DieInstance> ResolveOwnReservePoolEnergy(GameState state, IReadOnlyList<string> dieIds) =>
        ResolveReservePoolEnergy(state, state.ActivePlayerId, dieIds);

    // Player-parameterised because Globals can be paid for by either
    // player (rule 2.6.5.2), unlike purchasing/fielding/Action dice,
    // which are active-player-only.
    private static List<DieInstance> ResolveReservePoolEnergy(GameState state, string playerId, IReadOnlyList<string> dieIds)
    {
        var dice = new List<DieInstance>();
        foreach (var id in dieIds)
        {
            var die = FindDie(state, id);
            if (die.ControllerId != playerId || die.Zone != Zone.ReservePool)
                throw new InvalidOperationException($"Die '{id}' is not {playerId}'s own Reserve Pool energy.");
            dice.Add(die);
        }
        return dice;
    }

    private static DieInstance FindDie(GameState state, string dieId) =>
        state.Dice.FirstOrDefault(d => d.Id == dieId)
        ?? throw new InvalidOperationException($"No die with id '{dieId}'.");

    private static void RequireStep(GameState state, TurnStep expected)
    {
        if (state.CurrentStep != expected)
            throw new InvalidOperationException($"This action requires the {expected} step (currently {state.CurrentStep}).");
    }

}
