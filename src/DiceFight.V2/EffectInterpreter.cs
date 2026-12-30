using DiceFight.V2.Model;
using DiceFight.V2.Model.Effects;

namespace DiceFight.V2;

// Executes the 18 closed-vocabulary effect templates (V2_PLAN.md Phase 5,
// V2_VOCABULARY_HISTORY.md Part 1) against a GameState. Written continuation-
// passing style (`Action onComplete` threaded through every private
// Execute* helper) rather than v1's flat switch, because Phase 5 - unlike
// v1's own targeting seam (EffectContext.ResolveTargets, a caller-
// supplied function) - commits to routing EVERY real player decision
// through one mechanism: PendingChoice (Model/PendingChoice.cs). A choice
// pauses resolution (GameState.PendingChoice becomes non-null and the
// node's own Execute call returns without calling onComplete);
// AnswerPendingChoice's call into the captured Resolve closure is what
// finishes the rest of the tree. Sequence/Conditional/MayPay/
// DrawAndChooseOne/Distribute all fall out of this same continuation
// shape for free, rather than needing their own separate pause/resume
// bookkeeping.
//
// Rule 3.2.5 - "an ability reacts to the game state as it existed when
// it entered the queue" - is modeled as a PER-ABILITY snapshot (user
// decision, 2026-08-24, replacing Phase 5's documented resolve-live
// simplification once Casket of Ancient Winters' migration actually hit
// it): when one ability's resolution begins, the zone/face of every die
// is snapshotted, and every TargetFilter CANDIDATE POOL inside that one
// ability's tree resolves against the snapshot - so Casket's own Ko
// clause's KO'd dice (landing in the Prep Area, rule 1.5.3.2) never
// become candidates for its own later Prep-Area-targeting clause. The
// snapshot dissolves the moment that ability finishes: the next ability
// in the queue resolves completely against LIVE state, including
// everything the previous ability changed (its KO'd dice really are in
// the Prep Area now, a die it KO'd really is gone, and - once the
// ability-blanking spike lands - text it blanked really is blank even
// for an already-queued trigger, which still fires but does nothing).
//
// Deliberately snapshot-scoped to target ELIGIBILITY only:
// - Conditions always read live state - TargetWasKOd exists precisely to
//   observe what an earlier clause of the same ability just did.
// - PerMatch amounts count live matches at resolution (Part 1's own
//   wording: "a live count ... at resolution time").
// - Continuous templates (ContinuousRegistry) never see a snapshot at
//   all - they're query-time state, not queued abilities.
public static class EffectInterpreter
{
    // Entry point for a caller that already has an EffectContext built
    // (mostly tests exercising one template in isolation - Phase 5's own
    // acceptance bar, "one happy path + one no-legal-target case per
    // template"). Real ability resolution goes through DrainQueue below.
    // Captures the rule-3.2.5 snapshot here, unconditionally - a resumed
    // PendingChoice continuation never re-enters this method (it resumes
    // via its captured closure), so the snapshot taken here lives exactly
    // as long as one ability's own resolution, pauses included.
    public static void Execute(EffectNode node, EffectContext ctx)
    {
        ctx.Snapshot = ctx.State.Dice.ToDictionary(d => d.Id, d => new DieSnapshot(d.Zone, d.CurrentFaceIndex));
        Execute(node, ctx, () => { });
    }

    // Drains an AbilityQueue for real (V2_PLAN.md ground rule 6 - the
    // path Phase 4's own triggers-through-real-actions tests feed into).
    // Stops the instant a PendingChoice appears (AbilityQueue.Drain's own
    // shouldStop param), leaving whatever's still queued untouched;
    // AnswerPendingChoice resumes the interrupted ability, and the
    // caller is expected to call DrainQueue again afterward to pick up
    // anything left in the queue.
    // Rule 2.9.1: once the game is over, nothing further resolves - not even
    // an ability queued before it ended (combat damage that ends the game
    // can queue a Rhinoceros reflect first). Drain's own stop check runs
    // only AFTER each ability, hence the up-front check too.
    public static void DrainQueue(GameState state, AbilityQueue queue, IDiceRoller roller, Random random)
    {
        if (state.IsGameOver) return;
        while (true)
        {
            queue.Drain(qa => ResolveQueued(qa, state, queue, roller, random), () => state.PendingChoice is not null || state.IsGameOver);
            if (state.PendingChoice is not null || state.IsGameOver) return;
            // A KO's own abilities queue up; resolve them, then look again.
            if (!KoDiceOutOfDefense(state, queue)) return;
        }
    }

    // Damage stays on a die until Clean Up, so a die can be done in without
    // being hit again: its D lowered to the damage already on it (user,
    // 2026-11-14: Archnemesis set a creature's D to its A of 1 after Honey
    // Badger dealt it 1, and nothing happened, not even at Resolve Damage),
    // or the aura holding its D up leaving play. TryResolveKO only ran when
    // damage landed, so this sweep catches the rest: once an action's
    // abilities have all resolved, every active creature whose damage meets
    // its D is KO'd. Combat's own waves KO before it gets here. That
    // includes 0 D with no damage at all (user, 2026-12-24: "a 0 defense
    // should KO a creature on its own") - Archnemesis's Global on a 0-ATK
    // creature, say.
    private static bool KoDiceOutOfDefense(GameState state, AbilityQueue queue)
    {
        var doomed = state.Dice
            .Where(d => d.Zone is Zone.FieldZone or Zone.AttackZone && state.GetCurrentFace(d)?.Character is not null
                && QueryEngine.GetDefense(state, d) <= d.Damage)
            .ToList();
        foreach (var die in doomed)
        {
            state.LogEvent(die.ControllerId, $"{DieName(state, die)} is knocked out.");
            KoDie(state, queue, die, triggersKOAbilities: true);
        }
        return doomed.Count > 0;
    }

    private static void ResolveQueued(QueuedAbility ability, GameState state, AbilityQueue queue, IDiceRoller roller, Random random)
    {
        // Blanked between enqueue and resolution: the ability still fires,
        // it just has no text to do anything with (the Dwarf Wizard /
        // Shriek behaviour). This falls out of rule 3.2.5's per-ability
        // snapshots dissolving between queue entries, so it needs no
        // mechanism of its own - but it needs saying, or the check is the
        // one that gets missed (V2_VOCABULARY_HISTORY.md Part 19).
        //
        // A granted ability is exempt: it did not come from the blanked
        // card, so nothing severs it (Part 16).
        if (!ability.IsGranted && ability.SourceDieId is { } blankCheckId
            && state.Dice.FirstOrDefault(d => d.Id == blankCheckId) is { } source
            && (!QueryEngine.AbilitiesActive(state, source) || !QueryEngine.TriggerActive(state, source, ability.Trigger))
            && !source.GrantedAbilities.Any(g => g.Ability.Effect == ability.Effect)
            && !(source.CardId is { } permanentCard && state.CardCatalog[permanentCard].PermanentAbilities?.Any(
                a => a.Trigger == ability.Trigger && a.Effect == ability.Effect) == true))
        {
            return;
        }

        var ctx = new EffectContext
        {
            State = state,
            Queue = queue,
            ControllerId = ability.ControllerId,
            Trigger = ability.Trigger,
            Roller = roller,
            Random = random,
            EventValue = ability.EventValue,
            SourceCardName = ability.SourceName,
        };
        // "self"/"event" are the two reserved binding names (V2_VOCABULARY.md
        // Part 1) - seeded here, before the tree runs, from the queue
        // entry EventBus.Fire/TurnEngine.UseGlobal already populated.
        // Bound through Bind (not a raw dictionary write) so their stats
        // are captured too - Rogue "Mrs. X" swaps against `self`, which
        // must read its PRE-swap attack.
        if (ability.SourceDieId is { } sourceId) ctx.Bind("self", sourceId);
        if (ability.EventSubjectDieId is { } eventId) ctx.Bind("event", eventId);

        // The public Execute, not the private overload - it's what captures
        // this ability's own rule-3.2.5 snapshot (see the class remarks).
        Execute(ability.Effect, ctx);
    }

    // The only legal next action while GameState.PendingChoice is set.
    // Validates the answer against the choice's own Min/MaxCount and
    // candidate set, then hands off to its Resolve closure - which may
    // itself raise a brand new PendingChoice (Distribute's repeated
    // picks, a MayPay cost that itself needs a target) before this call
    // returns; that's fine, GameState.PendingChoice is cleared first.
    public static void AnswerPendingChoice(GameState state, IReadOnlyList<string> chosenIds)
    {
        var pending = state.PendingChoice ?? throw new InvalidOperationException("There is no pending choice to answer.");
        if (chosenIds.Count < pending.MinCount || chosenIds.Count > pending.MaxCount)
            throw new InvalidOperationException($"Expected between {pending.MinCount} and {pending.MaxCount} choices, got {chosenIds.Count}.");
        if (chosenIds.Any(id => !pending.CandidateIds.Contains(id)))
            throw new InvalidOperationException("A chosen id is not one of this choice's candidates.");

        state.PendingChoice = null;
        pending.Resolve(chosenIds);
    }

    private static void Execute(EffectNode node, EffectContext ctx, Action onComplete)
    {
        switch (node)
        {
            case Sequence n: ExecuteSequence(n.Steps, 0, ctx, onComplete); break;
            case DealDamage n: ExecuteDealDamage(n, ctx, onComplete); break;
            case Ko n: ExecuteKo(n, ctx, onComplete); break;
            case MoveDie n: ExecuteMoveDie(n, ctx, onComplete); break;
            case Sacrifice n: ExecuteSacrifice(n, ctx, onComplete); break;
            case SpinByOwner n: ExecuteSpinByOwner(n, ctx, onComplete); break;
            case MayPayEnergy n: ExecuteMayPayEnergy(n, ctx, onComplete); break;
            case RangeShot n: ExecuteRangeShot(n, ctx, onComplete); break;
            case ResolveRangeShots: ExecuteResolveRangeShots(ctx, onComplete); break;
            case DrawToZone n: ExecuteDrawToZone(n, ctx, onComplete); break;
            case GrantTargetingProtection n:
                ctx.State.GrantedTargetingProtections.Add(new GrantedTargetingProtection(
                    n.Protection, ctx.ControllerId, new Dictionary<string, string>(ctx.Bindings),
                    n.Duration, SourceName(ctx)));
                LogAbility(ctx, $"{SourceName(ctx)} grants targeting protection to {ctx.State.NameOf(ctx.ControllerId)}'s creatures.");
                onComplete();
                break;
            case FieldDie n: ExecuteFieldDie(n, ctx, onComplete); break;
            case Reroll n: ExecuteReroll(n, ctx, onComplete); break;
            case Spin n: ExecuteSpin(n, ctx, onComplete); break;
            case SpinToEnergy n: ExecuteSpinToEnergy(n, ctx, onComplete); break;
            case ModifyStat n: ExecuteModifyStat(n, ctx, onComplete); break;
            case GrantTag n: ExecuteGrantTag(n, ctx, onComplete); break;
            case GrantAbility n: ExecuteGrantAbility(n, ctx, onComplete); break;
            case BlankText n: ExecuteBlankText(n, ctx, onComplete); break;
            case BlankCardText n: ExecuteBlankCardText(n, ctx, onComplete); break;
            case RememberCard n: ExecuteRememberCard(n, ctx, onComplete); break;
            case UseRememberedOnField n: ExecuteUseRememberedOnField(n, ctx, onComplete); break;
            case LifeChange n: ExecuteLifeChange(n, ctx, onComplete); break;
            case PurchaseModifier n: ExecutePurchaseModifier(n, ctx, onComplete); break;
            case GrantTriggeredAbility n:
                ctx.State.GrantedTriggeredAbilities.Add(new GrantedTriggeredAbility(ctx.ControllerId,
                    ctx.Bindings.GetValueOrDefault("self"), SourceName(ctx), n.Ability, n.Duration, ctx.State.ActivePlayerId));
                onComplete(); break;
            case CombatFlag n: ExecuteCombatFlag(n, ctx, onComplete); break;
            case MayPay n: ExecuteMayPay(n, ctx, onComplete); break;
            case Conditional n: ExecuteConditional(n, ctx, onComplete); break;
            case EmitEvent n:
                var subject = ctx.Bindings.TryGetValue(n.SubjectBinding, out var subjectId)
                    ? FindDie(ctx.State, subjectId) : null;
                EventBus.Fire(ctx.State, ctx.Queue, new GameEvent(n.Kind, subject,
                    subject?.ControllerId ?? ctx.ControllerId, ctx.State.CurrentStepId));
                onComplete();
                break;
            case DrawAndChooseOne n: ExecuteDrawAndChooseOne(n, ctx, onComplete); break;
            case GrantCounter n: ExecuteGrantCounter(n, ctx, onComplete); break;
            default: throw new NotSupportedException($"Unknown effect node type '{node.GetType().Name}'.");
        }
    }

    // --- Sequence / Conditional / MayPay - the control-flow templates ---

    private static void ExecuteSequence(IReadOnlyList<EffectNode> steps, int index, EffectContext ctx, Action onComplete)
    {
        if (index >= steps.Count) { onComplete(); return; }
        Execute(steps[index], ctx, () => ExecuteSequence(steps, index + 1, ctx, onComplete));
    }

    private static void ExecuteConditional(Conditional n, EffectContext ctx, Action onComplete)
    {
        if (ConditionEvaluator.Evaluate(ctx.State, ctx.ControllerId, n.When, ctx.Bindings))
            Execute(n.Then, ctx, onComplete);
        else if (n.Else is not null)
            Execute(n.Else, ctx, onComplete);
        else
            onComplete();
    }

    // Ground rule 8 - EVERY "you may" routes through here, cost or not.
    // The stand-in-candidate trick (a PendingChoice whose sole candidate
    // is the ability's own source die, answered with 0 or 1 picks) is
    // ported directly from v1's MayPayLife - see its own remarks for why
    // this reuses the target-choice pipeline instead of a bespoke bool.
    private static void ExecuteMayPay(MayPay n, EffectContext ctx, Action onComplete)
    {
        var answeredBy = n.AnsweredBy == TargetOwnership.Own ? ctx.ControllerId : ctx.State.OpponentOf(ctx.ControllerId);
        // The stand-in is just a token for a yes/no answer, not a real
        // target - the ability's own source die where there is one, and
        // otherwise the answering player's id. The fallback matters for
        // card-scoped Globals (rule 2.6.5.2), which belong to a card
        // rather than to any die and so have no "self" binding at all.
        var standInId = ctx.Bindings.GetValueOrDefault("self") ?? answeredBy;

        ctx.State.PendingChoice = new PendingChoice
        {
            ControllerId = answeredBy,
            Description = n.Prompt is { } prompt ? $"{SourceName(ctx)}: {prompt}" : "You may.",
            CandidateIds = [standInId],
            IsConfirmation = true,
            Intent = ChoiceIntent.Beneficial,
            Effect = n,
            MinCount = 0,
            MaxCount = 1,
            Resolve = chosen =>
            {
                if (chosen.Count == 0) { onComplete(); return; } // declined
                if (n.Cost is not null)
                    Execute(n.Cost, ctx, () => Execute(n.Then, ctx, onComplete));
                else
                    Execute(n.Then, ctx, onComplete);
            },
        };
    }

    // --- Match-log helpers: abilities narrate what they did, so a
    // triggered effect (Tiger's direct damage, a KO on field) is never
    // silent in the log. ---

    private static string DieName(GameState state, DieInstance die) =>
        die.CardId is { } cardId ? state.CardCatalog[cardId].Name : "Tardigrade";

    private static string SourceName(EffectContext ctx) =>
        ctx.Bindings.GetValueOrDefault("self") is { } id && ctx.State.Dice.FirstOrDefault(d => d.Id == id) is { } die
            ? DieName(ctx.State, die)
            : ctx.SourceCardName ?? "An ability";

    private static string TargetName(GameState state, string id) =>
        state.IsPlayerId(id) ? state.NameOf(id) : DieName(state, FindDie(state, id));

    private static void LogAbility(EffectContext ctx, string text) => ctx.State.LogEvent(ctx.ControllerId, text);

    // "your Tardigrade" / "Golden Eagle's Tardigrade" - whose die it is,
    // from the ability user's side (2026-11-20: "Great Horned Owl spins
    // Tardigrade down a level" read as Owl spinning one of its own, and
    // the user took it for Mutation spinning down an opponent's die).
    private static string OwnedName(EffectContext ctx, DieInstance die) =>
        die.ControllerId == ctx.ControllerId ? $"its own {DieName(ctx.State, die)}" : $"{ctx.State.NameOf(die.ControllerId)}'s {DieName(ctx.State, die)}";

    // --- Damage / KO ---

    private static void ExecuteDealDamage(DealDamage n, EffectContext ctx, Action onComplete)
    {
        int? hint = n.Amount switch
        {
            Fixed f => f.Value,
            StatOf so when ctx.CapturedStats.TryGetValue(so.Binding, out var captured) && captured.TryGetValue(so.Stat, out var v) => v,
            _ => null,
        };
        ResolveTarget(ctx, n.Target, ProtectionFor(ctx.Trigger), ChoiceIntent.Harmful, n, hint, targets =>
        {
            if (targets.Count == 0) { onComplete(); return; } // rule 3.1.10

            var amount = ResolveAmount(ctx, n.Amount);
            if (amount <= 0) { onComplete(); return; }

            if (n.Distribute && targets.Count > 1)
            {
                DistributeDamage(ctx, targets, amount, onComplete);
            }
            else
            {
                var recipients = new List<DieInstance>();
                foreach (var id in targets)
                {
                    LogAbility(ctx, $"{SourceName(ctx)} deals {amount} damage to {TargetName(ctx.State, id)}.");
                    if (MarkDamage(ctx.State, ctx.Queue, DamageSource.Ability, id, amount) is { } recipient)
                        recipients.Add(recipient);
                }
                // One multi-target hit is simultaneous: an aura KO'd by this hit
                // still applies while the other recipients' damage is marked.
                foreach (var recipient in recipients.Distinct())
                    TryResolveKO(ctx.State, ctx.Queue, recipient, ctx.ControllerId);
                onComplete();
            }
        });
    }

    // Finding 11 - N repeated 1-point PendingChoice picks instead of one
    // lump application; the same die may be chosen more than once. Stops
    // early if every remaining candidate has left play (a KO'd die is no
    // longer a legal damage recipient) even if points remain unspent.
    private static void DistributeDamage(EffectContext ctx, IReadOnlyList<string> targets, int remainingAmount, Action onComplete)
    {
        var alive = targets.Where(id => ctx.State.IsPlayerId(id) ||
            (ctx.State.Dice.FirstOrDefault(d => d.Id == id) is { } d && d.Zone is Zone.FieldZone or Zone.AttackZone)).ToList();

        if (remainingAmount <= 0 || alive.Count == 0) { onComplete(); return; }

        ctx.State.PendingChoice = new PendingChoice
        {
            ControllerId = ctx.ControllerId,
            Description = $"Assign 1 damage ({remainingAmount} remaining).",
            CandidateIds = alive,
            Intent = ChoiceIntent.Harmful,
            MinCount = 1,
            MaxCount = 1,
            Resolve = chosen =>
            {
                ApplyDamage(ctx.State, ctx.Queue, DamageSource.Ability, chosen[0], 1, ctx.ControllerId);
                DistributeDamage(ctx, targets, remainingAmount - 1, onComplete);
            },
        };
    }

    // Marks damage (interception + DieDamaged) WITHOUT resolving KO -
    // split out from ApplyDamage in Phase 7 because combat damage is
    // simultaneous within a wave (rule 2.7.6.1: "simultaneous KO of
    // anything at/over its defense among whoever just took damage this
    // wave") while ability damage resolves one instance at a time (rule
    // 3.2.2). CombatEngine calls this directly for BOTH directions of an
    // engagement before resolving either side's KO, so a lethal hit in
    // one direction can't stop the other die from still landing its own
    // damage back first - exactly the rulebook's own Fast worked example
    // (see CombatEngineTests) needs, and exactly what a single "mark AND
    // immediately KO" call would get wrong. Returns the actual recipient
    // (post-redirect) for the caller to run TryResolveKO against - null
    // if nothing was actually marked (player target, prevented, or the
    // amount reduced to 0).
    //
    // Walks GameState.DamageInterceptors (DamageModifier's registry):
    // PreventNonCombat blocks the instance outright (unless `source`
    // itself is Combat - it's a NON-combat preventer), multipliers apply
    // before flat reductions (V2_VOCABULARY_HISTORY.md Part 1/11's fixed
    // ordering rule), RedirectToSelf changes who actually takes the
    // (already-modified) hit and who DieDamaged/KO fire against.
    public static DieInstance? MarkDamage(GameState state, AbilityQueue queue, DamageSource source, string id, int amount)
    {
        if (amount <= 0) return null;
        if (state.IsPlayerId(id))
        {
            state.GetPlayer(id).Life -= amount;
            EventBus.Fire(state, queue, new GameEvent(TriggerKind.PlayerDamaged, null, id, state.CurrentStepId, new DamageDealtPayload(amount)));
            state.CheckGameOver(); return null;
        }

        var die = FindDie(state, id);
        // Armadillo's Champion power.
        if (source == DamageSource.Combat && die.CombatFlags.Contains(CombatFlagKind.PreventCombatDamage)) return null;
        var interceptors = state.DamageInterceptors.Where(m => m.AppliesTo(state, die, source)).ToList();

        if (interceptors.Any(m => m.Mode == DamageModifierMode.PreventNonCombat && source != DamageSource.Combat))
            return null;

        foreach (var m in interceptors.Where(m => m.Mode == DamageModifierMode.Double)) amount *= 2;
        foreach (var m in interceptors.Where(m => m.Mode == DamageModifierMode.Amplify)) amount += m.GetAmount(state, die);
        foreach (var m in interceptors.Where(m => m.Mode == DamageModifierMode.Reduce)) amount = Math.Max(0, amount - m.GetAmount(state, die));
        if (amount <= 0) return null;

        var recipient = interceptors
            .Where(m => m.Mode == DamageModifierMode.RedirectToSelf)
            .Select(m => m.RedirectTarget(state, die))
            .FirstOrDefault(d => d is not null) ?? die;

        recipient.Damage += amount;
        EventBus.Fire(state, queue, new GameEvent(TriggerKind.DieDamaged, recipient, recipient.ControllerId, state.CurrentStepId, new DamageDealtPayload(amount)));
        return recipient;
    }

    // KOs `die` if its marked Damage has reached its current Defense
    // (rule ~1.5) - the second half of what ApplyDamage used to do in
    // one step. Public so CombatEngine can run this as its own pass,
    // once per wave, after MarkDamage has already landed on both sides
    // of every engagement in that wave.
    // causedBy (2026-10-03, Aftershock): the player responsible, when known.
    public static bool TryResolveKO(GameState state, AbilityQueue queue, DieInstance die, string? causedBy = null)
    {
        if (QueryEngine.GetDefense(state, die) > die.Damage) return false;
        KoDie(state, queue, die, triggersKOAbilities: true, causedBy);
        return true;
    }

    // The single choke point ability damage funnels through (matching
    // v1's own DieStats.ApplyDamage precedent) - marks damage, then
    // resolves KO immediately, since ability damage resolves one
    // instance at a time (rule 3.2.2). Combat damage (Phase 7) calls
    // MarkDamage/TryResolveKO directly instead - see MarkDamage's own
    // remarks for why the two can't be one atomic call there.
    public static void ApplyDamage(GameState state, AbilityQueue queue, DamageSource source, string id, int amount, string? causedBy = null)
    {
        if (MarkDamage(state, queue, source, id, amount) is { } recipient)
            TryResolveKO(state, queue, recipient, causedBy);
    }

    private static void ExecuteKo(Ko n, EffectContext ctx, Action onComplete)
    {
        ResolveTarget(ctx, n.Target, ProtectionFor(ctx.Trigger), ChoiceIntent.Harmful, n, ids =>
        {
            foreach (var id in ids)
            {
                LogAbility(ctx, $"{SourceName(ctx)} knocks out {TargetName(ctx.State, id)}.");
                KoDie(ctx.State, ctx.Queue, FindDie(ctx.State, id), n.TriggersKOAbilities, ctx.ControllerId);
            }
            onComplete();
        });
    }

    // Rule 1.5.3.2 - a KO'd die always lands in its owner's Prep Area,
    // unrolled (MoveToZone's own leaving-the-field reset covers the
    // rest: Damage/AppliedModifiers/GrantedTags/CombatFlags all clear).
    // TriggersKOAbilities: false is the Sacrifice shape (Part 2's
    // Spidey's Last Stand example) - same zone transition, DieKOd simply
    // doesn't fire, so nothing reacts to it as a KO. Unlike v1, this
    // doesn't distinguish Sacrifice's own OutOfPlay-during-owner's-turn
    // nuance (Appendix 1 clarification) - a deliberate simplification,
    // not modeled anywhere in the closed vocabulary's data shape (Ko has
    // no separate destination-zone param); revisit via the tail policy
    // if a migrated card actually needs that distinction. Public +
    // (state, queue) for the same Phase 7/CombatEngine reason ApplyDamage
    // is.
    public static void KoDie(GameState state, AbilityQueue queue, DieInstance die, bool triggersKOAbilities, string? causedBy = null)
    {
        var controllerId = die.ControllerId;
        MoveToZone(state, die, Zone.PrepArea);
        state.CharacterDiceKOdThisTurn.Add(controllerId);
        if (triggersKOAbilities)
            EventBus.Fire(state, queue, new GameEvent(TriggerKind.DieKOd, die, controllerId, state.CurrentStepId));
        FireIfRemovedByOpponent(state, queue, die, controllerId, causedBy);
    }

    // Keyword Aftershock's trigger. "Because of your opponent" - the
    // cause is the other player (not unknown, not the die's own
    // controller, e.g. a Sacrifice or Tag Out).
    private static void FireIfRemovedByOpponent(GameState state, AbilityQueue queue, DieInstance die, string controllerId, string? causedBy)
    {
        if (causedBy is null || causedBy == controllerId) return;
        EventBus.Fire(state, queue, new GameEvent(TriggerKind.DieRemovedByOpponent, die, controllerId, state.CurrentStepId));
    }

    // --- Movement ---

    private const string SwapLane = ".lane", SwapOrder = ".order";

    private static void ExecuteMoveDie(MoveDie n, EffectContext ctx, Action onComplete)
    {
        ResolveTarget(ctx, n.Target, ProtectionFor(ctx.Trigger), MoveIntent(n), n, ids =>
        {
            foreach (var id in ids)
            {
                var die = FindDie(ctx.State, id);
                LogAbility(ctx, (n.ToZone, die.Zone) switch
                {
                    (Zone.Intimidated, _) => $"{SourceName(ctx)} intimidates {TargetName(ctx.State, id)} off the Field until end of turn.",
                    (Zone.FieldZone, Zone.AttackZone) when ctx.Bindings.GetValueOrDefault("self") == id =>
                        $"{SourceName(ctx)} slips back to the Field.",
                    (Zone.PrepArea, Zone.FieldZone) when ctx.Bindings.GetValueOrDefault("self") == id =>
                        $"{SourceName(ctx)} tags out to the Prep Area.",
                    _ when n.SwapFor is { } gone => $"{SourceName(ctx)} swaps in {TargetName(ctx.State, id)}"
                        + (ctx.Bindings.ContainsKey(gone + SwapLane) ? (die.ControllerId == ctx.State.ActivePlayerId ? ", attacking in its place." : ", blocking in its place.") : "."),
                    (Zone.UsedPile, _) => $"{SourceName(ctx)} moves {TargetName(ctx.State, id)} to the Used Pile.",
                    _ => $"{SourceName(ctx)} moves {TargetName(ctx.State, id)} to {n.ToZone}.",
                });
                var leftPlay = die.Zone is Zone.FieldZone or Zone.AttackZone && n.ToZone is not (Zone.FieldZone or Zone.AttackZone);
                var controllerId = die.ControllerId;
                // Where it was fighting, for whatever is swapped in for it.
                if (die.Zone == Zone.AttackZone && n.Target.BindAs is { } leaving)
                {
                    ctx.Bindings[leaving + SwapLane] = die.Lane?.ToString() ?? "";
                    ctx.Bindings[leaving + SwapOrder] = die.AttackOrder?.ToString() ?? "";
                }
                MoveToZone(ctx.State, die, n.ToZone);
                if (n.SwapFor is { } replaced && ctx.Bindings.TryGetValue(replaced + SwapLane, out var lane))
                {
                    die.Zone = Zone.AttackZone;
                    die.Lane = int.TryParse(lane, out var l) ? l : null;
                    die.AttackOrder = int.TryParse(ctx.Bindings[replaced + SwapOrder], out var o) ? o : null;
                    ctx.State.DeclaredBlocks?.Replace(ctx.Bindings[replaced], die.Id);
                }
                if (n.ToZone == Zone.Intimidated) die.IntimidatedBy = SourceName(ctx);
                if (leftPlay) FireIfRemovedByOpponent(ctx.State, ctx.Queue, die, controllerId, ctx.ControllerId);
            }
            onComplete();
        });
    }

    private static void ExecuteSpinByOwner(SpinByOwner n, EffectContext ctx, Action onComplete)
    {
        ResolveTarget(ctx, n.Target, ProtectionFor(ctx.Trigger), ChoiceIntent.Unknown, n, ids =>
        {
            foreach (var id in ids)
            {
                var die = FindDie(ctx.State, id);
                var up = die.ControllerId == ctx.ControllerId;
                LogAbility(ctx, $"{SourceName(ctx)} spins {OwnedName(ctx, die)} {(up ? "up" : "down")} {(n.Levels == 1 ? "a level" : $"{n.Levels} levels")}.");
                SpinLevel(ctx.State, ctx.Queue, die, null, up ? n.Levels : -n.Levels, SourceName(ctx));
            }
            onComplete();
        });
    }

    private static void ExecuteSacrifice(Sacrifice n, EffectContext ctx, Action onComplete)
    {
        ResolveTarget(ctx, n.Target, ProtectionFor(ctx.Trigger), ChoiceIntent.Harmful, n, ids =>
        {
            foreach (var id in ids)
            {
                var die = FindDie(ctx.State, id);
                LogAbility(ctx, $"{SourceName(ctx)} sacrifices {TargetName(ctx.State, id)}.");
                MoveToZone(ctx.State, die, die.OwnerId == ctx.State.ActivePlayerId ? Zone.OutOfPlay : Zone.UsedPile);
            }
            onComplete();
        });
    }

    private static void ExecuteMayPayEnergy(MayPayEnergy n, EffectContext ctx, Action onComplete)
    {
        var pool = ctx.State.DiceIn(ctx.ControllerId, Zone.ReservePool)
            .Where(d => ctx.State.GetCurrentFace(d)?.SymbolCount > 0).Select(d => d.Id).ToList();
        var available = pool.Sum(id => ctx.State.GetCurrentFace(FindDie(ctx.State, id))!.SymbolCount);
        if (n.Amount > 0 && available < n.Amount) { onComplete(); return; } // can't pay - nothing to offer

        PendingChoice Offer(string note) => new()
        {
            ControllerId = ctx.ControllerId,
            Description = $"{SourceName(ctx)}: {n.Prompt ?? $"pay {n.Amount} energy?"}{note} Pick energy to pay, or none to decline.",
            CandidateIds = pool,
            MinCount = 0,
            MaxCount = pool.Count,
            Intent = ChoiceIntent.Beneficial,
            Effect = n,
            Resolve = chosen =>
            {
                if (chosen.Count == 0) { onComplete(); return; } // declined
                var picked = chosen.Sum(id => ctx.State.GetCurrentFace(FindDie(ctx.State, id))?.SymbolCount ?? 0);
                if (picked < n.Amount)
                {
                    // Short - ask again rather than throw: the choice was
                    // already cleared, and a throw would strand the ability.
                    ctx.State.PendingChoice = Offer($" (that was only {picked} - pick at least {n.Amount}.)");
                    return;
                }
                TurnEngine.PayAbilityEnergy(ctx.State, ctx.ControllerId, chosen, n.Amount);
                LogAbility(ctx, $"{ctx.State.NameOf(ctx.ControllerId)} pays {n.Amount} energy for {SourceName(ctx)}.");
                Execute(n.Then, ctx, onComplete);
            },
        };
        ctx.State.PendingChoice = Offer("");
    }

    private static void ExecuteRangeShot(RangeShot n, EffectContext ctx, Action onComplete)
    {
        // "Each ACTIVE die with Range" - one already gone fires nothing.
        if (ctx.Bindings.GetValueOrDefault("self") is not { } selfId
            || FindDie(ctx.State, selfId).Zone is not (Zone.FieldZone or Zone.AttackZone)) { onComplete(); return; }
        var filter = new TargetFilter(Ownership: TargetOwnership.Opposing,
            Prompt: $"Range {n.Amount} - choose an opposing creature to hit for {n.Amount} (all Range damage lands together).");
        ResolveTarget(ctx, filter, ProtectionFor(ctx.Trigger), ChoiceIntent.Harmful, n, n.Amount, ids =>
        {
            foreach (var id in ids) ctx.State.RangeShots.Add((selfId, id, n.Amount));
            onComplete();
        });
    }

    private static void ExecuteResolveRangeShots(EffectContext ctx, Action onComplete)
    {
        var state = ctx.State;
        var hit = new List<DieInstance>();
        foreach (var (sourceId, targetId, amount) in state.RangeShots)
        {
            var target = FindDie(state, targetId);
            if (target.Zone is not (Zone.FieldZone or Zone.AttackZone)) continue;
            state.LogEvent(FindDie(state, sourceId).ControllerId, $"{DieName(state, FindDie(state, sourceId))}'s Range hits {DieName(state, target)} for {amount}.");
            if (MarkDamage(state, ctx.Queue, DamageSource.Ability, targetId, amount) is { } recipient) hit.Add(recipient);
        }
        state.RangeShots.Clear();
        foreach (var die in hit.DistinctBy(d => d.Id).ToList())
            TryResolveKO(state, ctx.Queue, die, causedBy: state.OpponentOf(die.ControllerId));
        onComplete();
    }

    private static void ExecuteDrawToZone(DrawToZone n, EffectContext ctx, Action onComplete)
    {
        // Drawing from the Bag refills it from the Used Pile when it runs
        // dry (rule 2.3.2 - "whenever you need to draw dice and your bag
        // is empty"), same as the turn's own draw.
        List<DieInstance> drawn;
        if (n.FromZone == Zone.Bag)
            drawn = TurnEngine.DrawFromBag(ctx.State, ctx.ControllerId, Math.Max(0, n.Count), ctx.Random);
        else
        {
            var pool = ctx.State.DiceIn(ctx.ControllerId, n.FromZone).ToList();
            Shuffle(pool, ctx.Random);
            drawn = pool.Take(Math.Max(0, n.Count)).ToList();
        }
        LogAbility(ctx, drawn.Count > 0
            ? $"{SourceName(ctx)}: {ctx.State.NameOf(ctx.ControllerId)} draws {drawn.Count} {(drawn.Count == 1 ? "die" : "dice")} into their {n.ToZone}."
            : $"{SourceName(ctx)}: {ctx.State.NameOf(ctx.ControllerId)} has no dice left to draw.");
        foreach (var die in drawn)
        {
            die.Zone = n.ToZone;
            if (n.ToZone == Zone.ReservePool)
            {
                // Landing in the Reserve Pool means rolled (DrawToZone's
                // own convention, mirrored from TurnEngine.Roll).
                // FaceChangeCause.Effect, not Roll - this is an ability
                // rolling a die (Mutant Research Program, Groot), not the
                // turn's own Roll and Reroll Step, and Energize's own
                // ExcludeCause: Roll carve-out depends on that distinction
                // (Part 30) - an Energize die drawn-and-rolled this way
                // must check immediately, not wait for a step boundary
                // that already passed.
                die.CurrentFaceIndex = ctx.Roller.Roll(ctx.State.GetDieDefinition(die));
                var payload = new DieFaceChangedPayload(null, ctx.State.GetCurrentFace(die)!, FaceChangeCause.Effect);
                EventBus.Fire(ctx.State, ctx.Queue, new GameEvent(TriggerKind.DieFaceChanged, die, die.ControllerId, ctx.State.CurrentStepId, payload));
            }
        }
        onComplete();
    }

    private static void ExecuteFieldDie(FieldDie n, EffectContext ctx, Action onComplete)
    {
        ResolveTarget(ctx, n.Target, ProtectionFor(ctx.Trigger), ChoiceIntent.Beneficial, ids =>
        {
            foreach (var id in ids)
            {
                var die = FindDie(ctx.State, id);
                // Whether it already had a level to be fielded at, read
                // BEFORE the move (MoveToZone gives a dormant die a
                // default face on entering an active zone).
                var rolledCharacterFace = ctx.State.GetCurrentFace(die)?.Character is not null;
                MoveToZone(ctx.State, die, Zone.FieldZone);

                // Re-face only when the card names a level, or when the
                // die has no character face to be fielded on. Otherwise it
                // keeps the face it rolled - it already has a level, and
                // that is the level it is fielded at.
                //
                // Three cases, and all three must end on a character face:
                //  - rolled a character face, no override -> keep it;
                //  - a named level -> take that level's face;
                //  - dormant OR showing an ENERGY face -> lowest character
                //    face. The energy-face case is why this can't just
                //    lean on MoveToZone's dormant-die default: such a die
                //    has a CurrentFaceIndex already, so MoveToZone leaves
                //    it alone and it would otherwise be fielded on an
                //    energy face.
                if (n.Level is not null || !rolledCharacterFace)
                {
                    var definition = ctx.State.GetDieDefinition(die);
                    var characterFaces = definition.Faces
                        .Select((f, i) => (f, i))
                        .Where(x => x.f.Character is not null)
                        .ToList();
                    var chosen = n.Level is { } level
                        ? characterFaces.FirstOrDefault(x => x.f.Character!.Level == level)
                        : default;
                    if (chosen.f is null && characterFaces.Count > 0)
                        chosen = characterFaces.MinBy(x => x.f.Character!.Level);
                    if (chosen.f is not null) die.CurrentFaceIndex = chosen.i;
                }

                ctx.State.FieldedCharacterThisTurn.Add(die.ControllerId);

                // Rule 2.6.3.6 - "when fielded" fires immediately, same
                // as TurnEngine.Field's own real-action path. FieldDie
                // has no energy-dice source in the closed vocabulary
                // (Free isn't wired to a payment mechanism - there isn't
                // one here to pay through); every ability-driven field is
                // effectively free today.
                EventBus.Fire(ctx.State, ctx.Queue, new GameEvent(TriggerKind.DieFielded, die, die.ControllerId, ctx.State.CurrentStepId));
            }
            onComplete();
        });
    }

    // --- Reroll / Spin / SpinToEnergy - the face-mutation templates.
    // Every one of these fires DieFaceChanged unconditionally, prior face
    // or not (Part 1's own "every face-mutation site" mandate; Part 30
    // removed the old "skip when no prior face" carve-out - see
    // DieFaceChangedPayload's own remarks for why it was wrong). ---

    private static void ExecuteReroll(Reroll n, EffectContext ctx, Action onComplete)
    {
        ResolveTarget(ctx, n.Target, ProtectionFor(ctx.Trigger), ids =>
        {
            foreach (var id in ids)
            {
                var die = FindDie(ctx.State, id);
                var definition = ctx.State.GetDieDefinition(die);
                var priorFace = ctx.State.GetCurrentFace(die);
                var newIndex = ctx.Roller.Roll(definition);
                die.CurrentFaceIndex = newIndex;
                var newFace = definition.Faces[newIndex];

                var payload = new DieFaceChangedPayload(priorFace, newFace, FaceChangeCause.Reroll);
                EventBus.Fire(ctx.State, ctx.Queue, new GameEvent(TriggerKind.DieFaceChanged, die, die.ControllerId, ctx.State.CurrentStepId, payload));

                // Finding 8 - the per-die multi-target Reroll pattern
                // (5 v1 users) folded into the node itself.
                if (newFace.Kind == FaceKind.ActionFace && n.ActionResultTo is { } actionDestination)
                    MoveToZone(ctx.State, die, actionDestination);
                else if ((n.ResultKindForMove is { } kind ? newFace.Kind == kind : newFace.Character is null) && n.NonCharacterMoveTo is { } moveTo)
                {
                    MoveToZone(ctx.State, die, moveTo);
                    if (n.DamagePerMoved > 0)
                        MarkDamage(ctx.State, ctx.Queue, DamageSource.Ability, n.DamageToRolledController ? die.ControllerId : ctx.State.OpponentOf(ctx.ControllerId), n.DamagePerMoved);
                }
                else if (n.RestoreOtherFaces && priorFace is not null)
                    die.CurrentFaceIndex = definition.Faces.ToList().IndexOf(priorFace);
                else LeaveFieldIfEnergy(ctx.State, die);
            }
            onComplete();
        });
    }

    private static void ExecuteSpin(Spin n, EffectContext ctx, Action onComplete)
    {
        ResolveTarget(ctx, n.Target, ProtectionFor(ctx.Trigger), (n.LevelDelta ?? 0) > 0 ? ChoiceIntent.Beneficial : n.LevelDelta < 0 || n.SetLevel is not null ? ChoiceIntent.Harmful : ChoiceIntent.Unknown, ids =>
        {
            foreach (var id in ids)
            {
                var die = FindDie(ctx.State, id);
                var before = ctx.State.GetCurrentFace(die)?.Character?.Level;
                SpinLevel(ctx.State, ctx.Queue, die, n.SetLevel, n.LevelDelta, SourceName(ctx));
                // Said in the log, as SpinByOwner already did (2026-11-20:
                // a Global that spun nothing left no trace of what it did).
                var after = ctx.State.GetCurrentFace(die)?.Character?.Level;
                if (before is { } from && after is { } to && from != to)
                    LogAbility(ctx, $"{SourceName(ctx)} spins {OwnedName(ctx, die)} {(to < from ? "down" : "up")} to level {to}.");
            }
            onComplete();
        });
    }

    // Spins a die to SetLevel, or by LevelDelta, clamped to the levels its
    // die actually has, firing DieFaceChanged(Spin). Shared with keyword
    // Energy Drain (CombatEngine), which spins without an ability.
    // Finding 12 - SetLevel/LevelDelta are mutually exclusive (an
    // authoring concern, not re-validated at runtime here).
    // `source` (status cues) names what caused it, for the client's
    // one-off "L3 -> L2 · Energy Drain" flash (DieInstance.LastSpin).
    public static void SpinLevel(GameState state, AbilityQueue queue, DieInstance die, int? setLevel, int? levelDelta, string? source = null)
    {
        var definition = state.GetDieDefinition(die);
        var levels = definition.Faces.Where(f => f.Character is not null)
            .Select(f => f.Character!.Level).Distinct().OrderBy(l => l).ToList();
        if (levels.Count == 0) return; // no character face on this die at all - nothing to spin to

        var priorFace = state.GetCurrentFace(die);
        var currentLevel = priorFace?.Character?.Level ?? levels[0];
        // A die's levels needn't be contiguous (a what-if Tardigrade with
        // only L1 and L3 faces): a LevelDelta steps through the levels the
        // die HAS, so "up a level" from L1 lands on L3; a SetLevel the die
        // lacks lands on the nearest one it has (the lower on a tie).
        var targetLevel = setLevel is { } set
            ? levels.OrderBy(l => Math.Abs(l - set)).ThenBy(l => l).First()
            : levels[Math.Clamp(Math.Max(0, levels.IndexOf(currentLevel)) + (levelDelta ?? 0), 0, levels.Count - 1)];

        var faceIndex = definition.Faces.Select((f, i) => (f, i)).First(x => x.f.Character?.Level == targetLevel).i;
        die.CurrentFaceIndex = faceIndex;
        if (source is not null && priorFace?.Character?.Level != targetLevel)
            die.LastSpin = new SpinRecord(++state.SpinSeq, priorFace?.Character?.Level, targetLevel, source);

        var payload = new DieFaceChangedPayload(priorFace, definition.Faces[faceIndex], FaceChangeCause.Spin);
        EventBus.Fire(state, queue, new GameEvent(TriggerKind.DieFaceChanged, die, die.ControllerId, state.CurrentStepId, payload));
    }

    private static void ExecuteSpinToEnergy(SpinToEnergy n, EffectContext ctx, Action onComplete)
    {
        ResolveTarget(ctx, n.Target, ProtectionFor(ctx.Trigger), ChoiceIntent.Harmful, ids =>
        {
            foreach (var id in ids)
            {
                var die = FindDie(ctx.State, id);
                var definition = ctx.State.GetDieDefinition(die);
                // Kind, not "Character is null" - a Basic Action die's
                // action faces have no character data either, and used to
                // qualify here as energy faces.
                var energyFaces = definition.Faces.Select((f, i) => (f, i))
                    .Where(x => x.f.Kind == FaceKind.EnergyFace).ToList();
                // Every face carries a creature (a what-if die): nothing to
                // spin to, so the spin does nothing to this die.
                if (energyFaces.Count == 0) continue;

                // Prefer an exact match on Amount (the physical face this
                // effect is describing); fall back to the die's first
                // energy face if no face shows exactly that many symbols
                // - most basic dice only have one energy amount anyway.
                // Exact pip count first - that is the physical face the
                // card is describing. The fallback is the FEWEST-pip face
                // rather than "the first one", which is rule 2.6.1.4's own
                // logic (a spin-down lands on the single) stated as a rule
                // instead of left to face order.
                var chosen = energyFaces.FirstOrDefault(x => x.f.SymbolCount == n.Amount);
                var (face, index) = chosen.f is not null
                    ? chosen
                    : energyFaces.OrderBy(x => x.f.SymbolCount).First();

                var priorFace = ctx.State.GetCurrentFace(die);
                die.CurrentFaceIndex = index;
                die.LastSpin = new SpinRecord(++ctx.State.SpinSeq, priorFace?.Character?.Level, null, SourceName(ctx));
                LogAbility(ctx, $"{SourceName(ctx)} spins {TargetName(ctx.State, id)} to an energy face.");

                var payload = new DieFaceChangedPayload(priorFace, face, FaceChangeCause.Spin);
                EventBus.Fire(ctx.State, ctx.Queue, new GameEvent(TriggerKind.DieFaceChanged, die, die.ControllerId, ctx.State.CurrentStepId, payload));
                LeaveFieldIfEnergy(ctx.State, die);
            }
            onComplete();
        });
    }

    // --- Stat / tag / life / combat-flag grants ---

    private static void ExecuteModifyStat(ModifyStat n, EffectContext ctx, Action onComplete)
    {
        ResolveTarget(ctx, n.Target, ProtectionFor(ctx.Trigger), (n.AtkDelta ?? 0) + (n.DefDelta ?? 0) > 0 ? ChoiceIntent.Beneficial : (n.AtkDelta ?? 0) + (n.DefDelta ?? 0) < 0 ? ChoiceIntent.Harmful : ChoiceIntent.Unknown, n, ids =>
        {
            var grantedDuring = n.Duration == Duration.UntilYourNextTurn ? ctx.State.ActivePlayerId : null;
            var source = ctx.Bindings.GetValueOrDefault("self", "ability");
            foreach (var id in ids)
            {
                var die = FindDie(ctx.State, id);
                // Finding 5 - SetAttack/SetDefense as a computed delta
                // modifier (v1's proven SetStat approach), mutually
                // exclusive with their matching delta field.
                //
                // Computed against the BASE queries (printed face +
                // AppliedModifiers), never the static-inclusive ones -
                // the game's own applied-vs-static distinction (user
                // ruling, 2026-08-24). A "set" replaces the die's OWN
                // value; conditional static auras then recompute on top
                // of the new value, because they depend on what the die
                // currently is, not on what it was when the aura started.
                //
                // Worked example that fixed this (was a real bug -
                // computing against GetAttack cancelled the aura out and
                // re-added it, landing a level too low): Lois Lane gives
                // other attacking SuperFriends +1A. An attacking 4A
                // SuperFriend shows 5A. Swap its attack with a 1A
                // Sidekick: the Sidekick becomes 4A, and the SuperFriend
                // becomes 2A - 1A swapped in, plus Lois's +1A again,
                // because it is still a SuperFriend and still attacking.
                // Against GetAttack it would have shown 1A.
                // A per-recipient binding lets one stat effect calculate each die independently.
                ctx.Bind("affected", id);
                var atkDelta = n.SetAttack is { } setAtk ? ResolveAmount(ctx, setAtk) - QueryEngine.GetBaseAttack(ctx.State, die) : (n.AtkDelta ?? 0) + (n.AttackBonus is { } bonusAtk ? ResolveAmount(ctx, bonusAtk) : 0);
                var defDelta = n.SetDefense is { } setDef ? ResolveAmount(ctx, setDef) - QueryEngine.GetBaseDefense(ctx.State, die) : (n.DefDelta ?? 0) + (n.DefenseBonus is { } bonusDef ? ResolveAmount(ctx, bonusDef) : 0);
                die.AppliedModifiers.Add(new AppliedModifier(atkDelta, defDelta, 0, source, n.Duration, grantedDuring));
                // Said in the log (2026-10-08: a recorded game showed "Wolf
                // uses their Champion power." and nothing about which
                // creature got the +3).
                var changes = new[] { (atkDelta, "ATK"), (defDelta, "DEF") }.Where(c => c.Item1 != 0)
                    .Select(c => $"{(c.Item1 > 0 ? "+" : "")}{c.Item1} {c.Item2}").ToList();
                if (changes.Count > 0)
                    LogAbility(ctx, $"{SourceName(ctx)}: {TargetName(ctx.State, id)} gets {string.Join(" and ", changes)}{(n.Duration == Duration.EndOfTurn ? " this turn" : "")}.");
            }
            onComplete();
        });
    }

    private static void ExecuteGrantTag(GrantTag n, EffectContext ctx, Action onComplete)
    {
        ResolveTarget(ctx, n.Target, ProtectionFor(ctx.Trigger), ChoiceIntent.Beneficial, n, ids =>
        {
            var grantedDuring = n.Duration == Duration.UntilYourNextTurn ? ctx.State.ActivePlayerId : null;
            foreach (var id in ids)
            {
                var die = FindDie(ctx.State, id);
                foreach (var tag in n.Tags)
                    die.GrantedTags.Add(new GrantedTag(tag, n.Duration, grantedDuring, SourceName(ctx)));
            }
            onComplete();
        });
    }

    // Mirrors ExecuteGrantTag exactly - same Duration handling, same
    // GrantedDuringPlayerId convention. The difference is only what lands
    // on the die, and that blanking never takes this back off again
    // (V2_VOCABULARY_HISTORY.md Part 16).
    private static void ExecuteGrantAbility(GrantAbility n, EffectContext ctx, Action onComplete)
    {
        ResolveTarget(ctx, n.Target, ProtectionFor(ctx.Trigger), ChoiceIntent.Beneficial, ids =>
        {
            var grantedDuring = n.Duration == Duration.UntilYourNextTurn ? ctx.State.ActivePlayerId : null;
            foreach (var id in ids)
                FindDie(ctx.State, id).GrantedAbilities.Add(new GrantedAbility(n.Ability, n.Duration, grantedDuring));
            onComplete();
        });
    }

    private static void ExecuteBlankText(BlankText n, EffectContext ctx, Action onComplete)
    {
        ResolveTarget(ctx, n.Target, ProtectionFor(ctx.Trigger), ChoiceIntent.Harmful, ids =>
        {
            var grantedDuring = n.Duration == Duration.UntilYourNextTurn ? ctx.State.ActivePlayerId : null;
            foreach (var id in ids)
                FindDie(ctx.State, id).Suppressions.Add(new DieSuppression(n.Duration, grantedDuring));
            onComplete();
        });
    }

    private static void ExecuteBlankCardText(BlankCardText n, EffectContext ctx, Action onComplete)
    {
        var grantedDuring = n.Duration == Duration.UntilYourNextTurn ? ctx.State.ActivePlayerId : null;

        void Suppress(string playerId, string cardId)
        {
            // Suppressing twice is not stronger than once, and would leave
            // a second entry behind when the first expired.
            if (ctx.State.CardSuppressions.Any(s =>
                    s.PlayerId == playerId && s.CardId == cardId && s.Kind == SuppressionKind.TextIgnored))
            {
                return;
            }
            ctx.State.CardSuppressions.Add(
                new CardSuppression(playerId, cardId, SuppressionKind.TextIgnored, n.Duration, grantedDuring));
        }

        if (n.AllOpposing)
        {
            // Every card the opponent could play, not merely the ones with
            // a die on the board - which is the whole reason this effect
            // is card-scoped. Their own dice tell us which cards are
            // theirs; a card with no die of theirs anywhere was never
            // going to matter.
            var opponentId = ctx.State.OpponentOf(ctx.ControllerId);
            foreach (var cardId in ctx.State.Dice
                         .Where(d => d.OwnerId == opponentId && d.CardId is not null)
                         .Select(d => d.CardId!)
                         .Distinct()
                         .ToList())
            {
                Suppress(opponentId, cardId);
            }
            onComplete();
            return;
        }

        ResolveTarget(ctx, n.Target ?? new TargetFilter(), ProtectionFor(ctx.Trigger), ids =>
        {
            foreach (var id in ids)
            {
                var die = FindDie(ctx.State, id);
                if (die.CardId is { } cardId) Suppress(die.ControllerId, cardId);
            }
            onComplete();
        });
    }

    private static void ExecuteRememberCard(RememberCard n, EffectContext ctx, Action onComplete)
    {
        ResolveTarget(ctx, n.Target, ProtectionFor(ctx.Trigger), ChoiceIntent.NameCard, ids =>
        {
            foreach (var id in ids)
            {
                if (ctx.State.IsPlayerId(id)) continue;
                var die = FindDie(ctx.State, id);
                if (die.CardId is not { } chosenCardId) continue;

                // Keyed on the SOURCE card - Blob - not the source die, and
                // not the chosen card. "Replacing all previous choices"
                // then falls out of the dictionary: a second Blob fielded
                // by the same player overwrites the choice rather than
                // stacking a second lockout, which is what the text says.
                if (!ctx.Bindings.TryGetValue("self", out var selfId)) continue;
                if (FindDie(ctx.State, selfId).CardId is not { } sourceCardId) continue;
                ctx.State.Memories[(ctx.ControllerId, sourceCardId, n.MemoryName)] = chosenCardId;
                // Said out loud, or a lockout is invisible (user,
                // 2026-11-15: a Wolverine "Purchase" that did nothing).
                LogAbility(ctx, $"{SourceName(ctx)} names {ctx.State.CardCatalog[chosenCardId].Name}.");
            }
            onComplete();
        });
    }

    private static void ExecuteUseRememberedOnField(UseRememberedOnField n, EffectContext ctx, Action onComplete)
    {
        if (ctx.Bindings.TryGetValue("self", out var selfId)
            && ctx.State.Dice.FirstOrDefault(d => d.Id == selfId) is { CardId: { } sourceCardId } self
            && ctx.State.Memories.TryGetValue((ctx.ControllerId, sourceCardId, n.MemoryName), out var chosenCardId)
            && chosenCardId != sourceCardId
            && ctx.State.CardCatalog.TryGetValue(chosenCardId, out var chosen))
        {
            var onField = chosen.Abilities
                .Concat(KeywordAbilities.For(chosen.Keywords.ToHashSet()))
                .Where(a => a.Trigger == TriggerKind.DieFielded && a.Filter is null)
                .ToList();
            LogAbility(ctx, onField.Count == 0
                ? $"{SourceName(ctx)} copies {chosen.Name}, which has no On Field ability."
                : $"{SourceName(ctx)} uses {chosen.Name}'s On Field ability.");
            foreach (var ability in onField)
                ctx.Queue.Enqueue(self.Id, ctx.ControllerId, TriggerKind.DieFielded, ability.Effect, self.Id,
                    sourceName: $"{SourceName(ctx)} (as {chosen.Name})");
        }
        onComplete();
    }

    private static void ExecuteLifeChange(LifeChange n, EffectContext ctx, Action onComplete)
    {
        var amount = ResolveAmount(ctx, n.Amount); // signed - positive gains, negative loses (n.Amount's own convention)
        var playerId = n.Whose == TargetOwnership.Own ? ctx.ControllerId : ctx.State.OpponentOf(ctx.ControllerId);
        ctx.State.GetPlayer(playerId).Life += amount;
        if (amount != 0)
            LogAbility(ctx, $"{SourceName(ctx)}: {ctx.State.NameOf(playerId)} {(amount > 0 ? "gains" : "loses")} {Math.Abs(amount)} life.");
        onComplete();
    }

    // Appendix A: GrantNextPurchaseDiscount/GrantNextPurchaseGoesToBag
    // generalized into one one-shot per-controller offer, consumed by
    // the next matching TurnEngine.Purchase call (or discarded unused at
    // CleanUp) - see GameState.PendingPurchaseModifiers' own remarks.
    private static void ExecutePurchaseModifier(PurchaseModifier n, EffectContext ctx, Action onComplete)
    {
        var sourceCard = ctx.Bindings.TryGetValue("self", out var self) ? FindDie(ctx.State, self).CardId : null;
        if (!n.NonStacking || !ctx.State.PendingPurchaseModifiers.Any(m => m.PlayerId == ctx.ControllerId
            && m.SourceCardId == sourceCard && m.EveryPurchase == n.EveryPurchase && m.CardKind == n.CardKind))
            ctx.State.PendingPurchaseModifiers.Add(new PendingPurchaseModifier(ctx.ControllerId, n.Delta, n.CardKind,
                n.GoesToZone, n.EveryPurchase, n.OptionalDestination, sourceCard, SourceName(ctx), ctx.State.ActivePlayerId));
        if (n.Delta < 0)
            LogAbility(ctx, $"{SourceName(ctx)}: the next {(n.CardKind == CardType.Character ? "creature" : "die")} {ctx.State.NameOf(ctx.ControllerId)} purchases this turn costs {-n.Delta} less (minimum 1).");
        onComplete();
    }

    // No Duration param on CombatFlag itself (V2_VOCABULARY_HISTORY.md Part 1) -
    // every real use is "(this turn)," so DieInstance.CombatFlags is
    // always EndOfTurn-scoped, cleared at CleanUp alongside
    // AppliedModifiers/GrantedTags. Combat itself (reading these) is
    // Phase 7's concern - this template only records the grant.
    private static void ExecuteCombatFlag(CombatFlag n, EffectContext ctx, Action onComplete)
    {
        // Armadillo's shield is a help, not a harm, and the choice names its
        // effect (2026-11-15): as a bare "harmful" pick the bot never saw it
        // was a shield and, harming itself as little as it could, shielded
        // its least valuable die - a Tardigrade in a lane sending nothing
        // through, over a Fox about to be KO'd with damage behind it.
        var intent = n.Flag == CombatFlagKind.PreventCombatDamage ? ChoiceIntent.Beneficial : ChoiceIntent.Harmful;
        ResolveTarget(ctx, n.Target, ProtectionFor(ctx.Trigger), intent, n, ids =>
        {
            foreach (var id in ids)
            {
                FindDie(ctx.State, id).CombatFlags.Add(n.Flag);
                FindDie(ctx.State, id).CombatFlagSources[n.Flag] = SourceName(ctx);
                LogAbility(ctx, n.Flag switch
                {
                    CombatFlagKind.Unblockable when ctx.Bindings.GetValueOrDefault("self") == id => $"{SourceName(ctx)} can't be blocked this turn.",
                    CombatFlagKind.PreventCombatDamage => $"{SourceName(ctx)} shields {TargetName(ctx.State, id)} from combat damage this turn.",
                    _ => $"{SourceName(ctx)}: {TargetName(ctx.State, id)} gets {n.Flag} this turn.",
                });
            }
            onComplete();
        });
    }

    // --- DrawAndChooseOne / GrantCounter ---

    // Finding 6 - covers v1's Corrupt (opponent's bag) and
    // DrawAndChooseOneToRoll (own bag) as one template. The ABILITY's
    // controller always makes the choice (Part 1's own note), regardless
    // of whose bag was drawn from.
    private static void ExecuteDrawAndChooseOne(DrawAndChooseOne n, EffectContext ctx, Action onComplete)
    {
        var targetPlayerId = n.PlayerTarget == TargetOwnership.Own ? ctx.ControllerId : ctx.State.OpponentOf(ctx.ControllerId);
        var pool = ctx.State.DiceIn(targetPlayerId, Zone.Bag).ToList();
        Shuffle(pool, ctx.Random);
        var drawn = pool.Take(Math.Max(0, n.Count)).ToList();

        if (drawn.Count == 0) { onComplete(); return; } // rule 3.1.10 - nothing drawn, nothing to choose

        ctx.State.PendingChoice = new PendingChoice
        {
            ControllerId = ctx.ControllerId,
            Description = "Choose one of the drawn dice.",
            CandidateIds = drawn.Select(d => d.Id).ToList(),
            MinCount = 1,
            MaxCount = 1,
            Resolve = chosen =>
            {
                var chosenId = chosen[0];
                MoveDrawnDie(ctx, FindDie(ctx.State, chosenId), n.ChosenToZone);
                foreach (var die in drawn.Where(d => d.Id != chosenId))
                    MoveDrawnDie(ctx, die, n.RestToZone);
                onComplete();
            },
        };
    }

    private static void MoveDrawnDie(EffectContext ctx, DieInstance die, Zone zone)
    {
        die.Zone = zone;
        // ReservePool destination = rolled (DrawToZone's own convention) -
        // and, like DrawToZone's own site (Part 30), must fire
        // DieFaceChanged (Cause.Effect, not Roll) so an Energize die drawn
        // this way (Gambit "Ace in the Hole") checks immediately rather
        // than silently never firing. Same gap, different site - found
        // while building Gambit, not anticipated.
        if (zone == Zone.ReservePool)
        {
            die.CurrentFaceIndex = ctx.Roller.Roll(ctx.State.GetDieDefinition(die));
            var payload = new DieFaceChangedPayload(null, ctx.State.GetCurrentFace(die)!, FaceChangeCause.Effect);
            EventBus.Fire(ctx.State, ctx.Queue, new GameEvent(TriggerKind.DieFaceChanged, die, die.ControllerId, ctx.State.CurrentStepId, payload));
        }
    }

    // Finding 13 - counters live on the resolved target's own CARD (all
    // copies/dice of it share the count), not the die - Sidekick dice
    // (no CardId) and player ids can't hold one and are silently skipped.
    private static void ExecuteGrantCounter(GrantCounter n, EffectContext ctx, Action onComplete)
    {
        ResolveTarget(ctx, n.Target, ProtectionFor(ctx.Trigger), ids =>
        {
            foreach (var id in ids)
            {
                if (ctx.State.IsPlayerId(id)) continue;
                var die = FindDie(ctx.State, id);
                if (die.CardId is not { } cardId) continue;
                var key = (die.ControllerId, cardId, n.CounterName);
                ctx.State.Counters[key] = ctx.State.Counters.GetValueOrDefault(key) + n.Amount;
            }
            onComplete();
        });
    }

    // --- Shared plumbing ---

    // TargetFilter resolution's own choice/no-choice split (V2_PLAN.md
    // Phase 5 task 1+2): 0 candidates fizzles (rule 3.1.10); Count == 0
    // means "all matches, no choice" (Part 1's own note); a candidate
    // pool no bigger than a non-Optional Count auto-selects everything
    // (nothing to actually choose between); anything else is a real
    // PendingChoice, routed to AnsweredBy.
    private static void ResolveTarget(EffectContext ctx, TargetFilter filter, ProtectionFrom? protection, Action<IReadOnlyList<string>> onResolved) =>
        ResolveTarget(ctx, filter, protection, ChoiceIntent.Unknown, onResolved);

    // A move toward the Field is good for the moved die's controller, a
    // move away from it bad - an attacker sent back to the Field Zone
    // (Distraction's Global) counts as away, since it loses its attack.
    private static ChoiceIntent MoveIntent(MoveDie n)
    {
        static int Rank(Zone z) => z switch
        {
            Zone.AttackZone => 5, Zone.FieldZone => 4, Zone.ReservePool => 3, Zone.PrepArea => 2, Zone.Bag => 1, _ => 0,
        };
        var from = n.Target.Zones is { Count: > 0 } zones ? zones.Max(Rank) : -1;
        if (from < 0) return ChoiceIntent.Unknown;
        return Rank(n.ToZone) > from ? ChoiceIntent.Beneficial : Rank(n.ToZone) < from ? ChoiceIntent.Harmful : ChoiceIntent.Unknown;
    }

    private static void ResolveTarget(EffectContext ctx, TargetFilter filter, ProtectionFrom? protection, ChoiceIntent intent, Action<IReadOnlyList<string>> onResolved) =>
        ResolveTarget(ctx, filter, protection, intent, null, onResolved);

    private static void ResolveTarget(EffectContext ctx, TargetFilter filter, ProtectionFrom? protection, ChoiceIntent intent, EffectNode? forEffect, Action<IReadOnlyList<string>> onResolved) =>
        ResolveTarget(ctx, filter, protection, intent, forEffect, null, onResolved);

    private static void ResolveTarget(EffectContext ctx, TargetFilter filter, ProtectionFrom? protection, ChoiceIntent intent, EffectNode? forEffect, int? damageHint, Action<IReadOnlyList<string>> onResolved)
    {
        var candidates = TargetResolver.Query(ctx.State, ctx.ControllerId, filter, ctx.Bindings, protection, snapshot: ctx.Snapshot);

        if (candidates.Count == 0)
        {
            // Said in the log (2026-11-22, user: Cuttlefish's On Attack
            // "didn't fire" - it had no level 1 creature to spin, and
            // nothing said so). A single-target pick only: "each" effects
            // and a die's effects on itself have nothing to report.
            if (filter.Count > 0 && !filter.Self && filter.Bound is null)
                LogAbility(ctx, $"{SourceName(ctx)} has no target, so it does nothing.");
            onResolved([]);
            return;
        }

        if (filter.Count == 0)
        {
            BindIfNeeded(ctx, filter, candidates);
            onResolved(candidates);
            return;
        }

        var needsChoice = filter.Optional || candidates.Count > filter.Count;
        if (!needsChoice)
        {
            var auto = candidates.Take(filter.Count).ToList();
            BindIfNeeded(ctx, filter, auto);
            onResolved(auto);
            return;
        }

        var answeredBy = filter.AnsweredBy == TargetOwnership.Own ? ctx.ControllerId : ctx.State.OpponentOf(ctx.ControllerId);
        var maxCount = Math.Min(filter.Count, candidates.Count);
        ctx.State.PendingChoice = new PendingChoice
        {
            ControllerId = answeredBy,
            // Names the source so an on-board prompt reads "Honey Badger:
            // choose 1 target." rather than a bare, sourceless instruction.
            Description = filter.Prompt is { } prompt
                ? $"{SourceName(ctx)}: {prompt}"
                : $"{SourceName(ctx)}: choose {(filter.Optional ? "up to " : "")}{maxCount} {(maxCount == 1 ? "target" : "targets")}.",
            CandidateIds = candidates,
            MinCount = filter.Optional ? 0 : maxCount,
            MaxCount = maxCount,
            Intent = intent,
            Effect = forEffect,
            DamageHint = damageHint,
            Resolve = chosen =>
            {
                BindIfNeeded(ctx, filter, chosen);
                onResolved(chosen);
            },
        };
    }

    // Finding 9 - BindAs remembers the FIRST resolved die under a name
    // for later Bound/CheckBinding references within the same ability;
    // every real card needing this binds a single specific die (there's
    // no authored case binding a multi-die choice as one name), so "the
    // first one" rather than a list is the right shape here.
    private static void BindIfNeeded(EffectContext ctx, TargetFilter filter, IReadOnlyList<string> resolvedIds)
    {
        if (filter.BindAs is { } name && resolvedIds.Count > 0)
            ctx.Bind(name, resolvedIds[0]);
    }

    private static int ResolveAmount(EffectContext ctx, Amount amount) => amount switch
    {
        StatOf s => ctx.CapturedStats.TryGetValue(s.Binding, out var captured) && captured.TryGetValue(s.Stat, out var value)
            ? value
            : throw new InvalidOperationException($"StatOf references binding '{s.Binding}', which is not bound to a die in this ability."),
        // Ability-context counterpart of AmountResolver's own MultipleOf
        // case - reads the same bind-time CapturedStats snapshot StatOf
        // does (not a live re-query), for the identical simultaneity
        // reason StatOf's own remarks give.
        MultipleOf m => ctx.CapturedStats.TryGetValue(m.Binding, out var mCaptured) && mCaptured.TryGetValue(m.Stat, out var mValue)
            ? mValue * m.Multiplier
            : throw new InvalidOperationException($"MultipleOf references binding '{m.Binding}', which is not bound to a die in this ability."),
        EventValue => ctx.EventValue
            ?? throw new InvalidOperationException("EventValue was used by an ability whose triggering event carries no numeric payload."),
        _ => AmountResolver.Resolve(ctx.State, ctx.ControllerId, amount, ctx.Bindings, ProtectionFor(ctx.Trigger)),
    };

    // Global/DieUsed are the only two trigger kinds targeting protection
    // can gate (rule 3.8's own scope - a targeted reactive trigger isn't
    // "using" anything), ported from v1 LegalTargets.Query's identical
    // `currentTrigger is TriggerType.Global or TriggerType.WhenUsed` check.
    private static ProtectionFrom? ProtectionFor(TriggerKind trigger) => trigger switch
    {
        TriggerKind.Global => ProtectionFrom.Global,
        TriggerKind.DieUsed => ProtectionFrom.Action,
        _ => null,
    };

    // The single zone-transition choke point every movement template
    // (MoveDie/Ko/FieldDie/Reroll's NonCharacterMoveTo/DrawAndChooseOne)
    // funnels through - rule 3.4.5.4's "modifier lifetime ends the
    // moment a die leaves the Field/Attack Zone" (immediately, not just
    // at Clean Up), and the mirror-image "a dormant die entering play
    // needs SOME current face:" defaults to the die's own first (lowest-
    // level) character face; an ability needing a SPECIFIC level follows
    // up with Spin(SetLevel:n) against the same (bound) die - the
    // pattern V2_VOCABULARY_HISTORY.md Part 2's Mutation writeup (Finding 12)
    // uses, rather than this helper guessing at a level nothing told it.
    // "Shows a face" zones are Field/Attack Zone plus Reserve Pool -
    // DrawToZone's own convention ("landing in ReservePool means rolled;
    // landing in PrepArea/Bag/UsedPile does not") applies here too. A die
    // moved OUT of Field/Attack Zone into a dormant zone (Bag/PrepArea/
    // UsedPile/OutOfPlay/Unpurchased) goes fully dormant; moved into the
    // Reserve Pool (Emma Frost "Finesse"'s own Reroll(NonCharacterMoveTo:
    // ReservePool) is the first real user), it keeps the face it just
    // rolled - the whole point of "energy faces are sent to the Reserve
    // Pool" is that the die is still usable there.
    // Intimidated keeps its face: the die comes back on the same level it
    // left on (TurnEngine.CleanUp).
    private static bool ShowsFace(Zone zone) => zone is Zone.FieldZone or Zone.AttackZone or Zone.ReservePool or Zone.Intimidated;

    private static void MoveToZone(GameState state, DieInstance die, Zone toZone)
    {
        var wasActive = die.Zone is Zone.FieldZone or Zone.AttackZone;
        var enteringActive = toZone is Zone.FieldZone or Zone.AttackZone;
        // Leaving the Attack Zone by any route (Infiltrate, Distraction-
        // style "back to the Field") drops the lane, or the die would
        // still draw in a lane until ReturnToField swept it.
        if (die.Zone == Zone.AttackZone && toZone != Zone.AttackZone)
        {
            die.Lane = null;
            die.AttackOrder = null;
        }
        die.Zone = toZone;
        if (!ShowsFace(toZone)) die.CurrentFaceIndex = null;

        if (wasActive && !enteringActive)
        {
            die.Damage = 0;
            die.AppliedModifiers.Clear();
            die.GrantedTags.Clear();
            die.GrantedAbilities.Clear();
            die.Suppressions.Clear();
            die.CombatFlags.Clear();
            die.CombatFlagSources.Clear();
        }
        else if (enteringActive && die.CurrentFaceIndex is null)
        {
            var definition = state.GetDieDefinition(die);
            var firstCharacter = definition.Faces.Select((f, i) => (f, i)).FirstOrDefault(x => x.f.Character is not null);
            die.CurrentFaceIndex = firstCharacter.f is not null ? firstCharacter.i : 0;
        }
    }

    // Rules 2.5.1-2.5.2: a die on an energy face can't be in the Field (or
    // Attack) Zone, so a creature spun or rerolled to energy there moves to
    // its controller's Reserve Pool - as spendable energy, cleared at their
    // next Clear & Draw - and loses its damage and modifiers (2.5.7). Not a
    // KO (2.5.3). Until 2026-10-11 it stayed in the Field as an energy die:
    // offered as a blocker, unspendable, never cleared.
    private static void LeaveFieldIfEnergy(GameState state, DieInstance die)
    {
        if (die.Zone is not (Zone.FieldZone or Zone.AttackZone)) return;
        if (state.GetCurrentFace(die) is not { Kind: FaceKind.EnergyFace }) return;
        MoveToZone(state, die, Zone.ReservePool);
    }

    private static DieInstance FindDie(GameState state, string dieId) =>
        state.Dice.FirstOrDefault(d => d.Id == dieId)
        ?? throw new InvalidOperationException($"No die with id '{dieId}'.");

    private static void Shuffle(List<DieInstance> dice, Random random)
    {
        for (var i = dice.Count - 1; i > 0; i--)
        {
            var j = random.Next(i + 1);
            (dice[i], dice[j]) = (dice[j], dice[i]);
        }
    }
}
