// =====================================================================================================
// Scenario 02: the conditions the README lists (JobValidator.Validate gates).
//
// Capability under test
//   reservable (recruiter on the map, target not destroyed), enemies nearby (+ MinDistanceFromEnemy), talking capability (+ ValidateCapability; social work being disabled does NOT matter),
//   recruitable (+ AllowLoyal), tried-too-recently cooldown, hostile target.
//   Where: src/JobValidator.cs (Reservable, EnemiesNearby, ValidateCapable, Recruitable, AttemptedRecently, Hostile),
//          src/Extensions.cs (IsCapableOf_WithFailReason),
//          settings ValidateCapability, AllowLoyal, MinDistanceFromEnemy in src/ModSettings.cs.
//
// Arrange : stage cleared, a colonist recruiter (social 10, no disabling traits) and a faction-less target, both
//           unfogged; per case the one property under test is flipped on a target that was accepted just before.
// Act     : JobValidator.Validate(recruiter, target) after each change; no ticks pass.
// Assert  : accepted / rejected, and the exact reason text the mod sets (JobFailReason) where it sets one.
// Control : every rejection case is preceded by an accepted baseline on the same pawns and followed by the flip back
//           (or by the setting that turns the rule off) which is accepted again.
//
// Game: RimWorld 1.7.5041 rev1065, save: quicktest colony. Budget: 0 ticks (allowed 10). Last run (all checks passed): 0 of 10 ticks used, 0.7 s.
// =====================================================================================================

Pawn Sanitize(Pawn pawn)
{
    var childhood = DefDatabase<BackstoryDef>.AllDefs.First(b => b.slot == BackstorySlot.Childhood && b.workDisables == WorkTags.None);
    var adulthood = DefDatabase<BackstoryDef>.AllDefs.First(b => b.slot == BackstorySlot.Adulthood && b.workDisables == WorkTags.None);
    pawn.story.Childhood = childhood;
    pawn.story.Adulthood = adulthood;
    pawn.story.traits.allTraits.Clear();
    pawn.Notify_DisabledWorkTypesChanged();

    foreach (var need in pawn.needs.AllNeeds)
    {
        need.CurLevel = need.MaxLevel;
    }

    return pawn;
}

void Discard(Pawn pawn)
{
    if (pawn.relations != null)
    {
        pawn.relations.ClearAllRelations();
    }

    if (!pawn.Destroyed)
    {
        pawn.Destroy();
    }

    if (Find.WorldPawns.Contains(pawn))
    {
        Find.WorldPawns.RemoveAndDiscardPawnViaGC(pawn);
    }
}

Pawn MakeColonist(IntVec3 cell, int socialLevel)
{
    var colonist = PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist, Faction.OfPlayer);
    Sanitize(colonist);
    colonist.skills.GetSkill(SkillDefOf.Social).Level = socialLevel;
    GenSpawn.Spawn(colonist, cell, Find.CurrentMap);
    OnCleanup("discard colonist " + colonist.LabelShort, () => Discard(colonist));
    return colonist;
}

Pawn MakeOther(IntVec3 cell, Faction faction, PawnKindDef kind = null)
{
    kind ??= faction?.def.basicMemberKind ?? PawnKindDefOf.Villager;
    var pawn = PawnGenerator.GeneratePawn(kind, faction);
    Sanitize(pawn);
    pawn.guest.Recruitable = true;
    GenSpawn.Spawn(pawn, cell, Find.CurrentMap);
    OnCleanup("discard " + pawn.LabelShort, () => Discard(pawn));
    return pawn;
}

void SetToggle(WeAreUnited.ModSettings.Toggle toggle, bool value)
{
    var before = toggle.Value;
    toggle.Value = value;
    OnCleanup("restore " + toggle.Name, () => toggle.Value = before);
}

void SetNumber(WeAreUnited.ModSettings.Numeric<float> number, float value)
{
    var before = number.Value;
    number.Value = value;
    OnCleanup("restore " + number.Name, () => number.Value = before);
}

void SetUnwavering(bool value)
{
    var difficulty = Find.Storyteller.difficulty;
    var before = difficulty.unwaveringPrisoners;
    difficulty.unwaveringPrisoners = value;
    OnCleanup("restore unwaveringPrisoners", () => difficulty.unwaveringPrisoners = before);
}

string Describe(Pawn pawn)
{
    var faction = pawn.Faction?.def.defName ?? "none";
    return $"{pawn.LabelShort} (faction {faction}, spawned {pawn.Spawned}, downed {pawn.Downed}, guest.Recruitable {pawn.guest?.Recruitable}, lastInteract {pawn.mindState.lastAssignedInteractTime}, tick {Find.TickManager.TicksGame})";
}

// Runs the mod's validation and returns the result and the reason text left in JobFailReason (or null).
(bool ok, string stored) Ask(Pawn recruiter, Pawn target)
{
    JobFailReason.Clear();
    var result = WeAreUnited.JobValidator.Validate(recruiter, target);
    var ok = result.Success;
    var stored = JobFailReason.HaveReason ? JobFailReason.Reason : null;
    Print($"    validate {recruiter.LabelShort} -> {target.LabelShort}: ok={ok}, JobFailReason={stored ?? "(none)"}");
    return (ok, stored);
}

// expectedReason null on a rejection means: rejected silently (no reason text).
void AssertAsk(string name, Pawn recruiter, Pawn target, bool expectedOk, string expectedReason = null)
{
    var (ok, stored) = Ask(recruiter, target);
    var passed = ok == expectedOk && stored == expectedReason;
    Check(name, passed, $"expected ok={expectedOk}, reason={expectedReason ?? "(none)"}; observed ok={ok}, reason={stored ?? "(none)"}. target: {Describe(target)}");
}

Pawn MakeUnsocialTarget(IntVec3 cell, BackstoryDef noSocial)
{
    var unsocialTarget = MakeOther(cell, null);
    unsocialTarget.story.Adulthood = noSocial;
    unsocialTarget.Notify_DisabledWorkTypesChanged();
    var disabled = unsocialTarget.WorkTagIsDisabled(WorkTags.Social);
    Check("arrange: the unsocial target has social work disabled", disabled, $"backstory {noSocial.defName}, disabled tags {unsocialTarget.CombinedDisabledWorkTags}");
    return unsocialTarget;
}

string IncapableText(Pawn pawn)
{
    return "IncapableOfCapacity".Translate(PawnCapacityDefOf.Talking.label, pawn.Named("PAWN")).ToString();
}

// The individual conditions as the mod evaluates them (for the hostile case).
string Probe(Pawn recruiter, Pawn target, out bool hostile, out bool enemiesNearby, out bool related, out bool recruitable, out bool reservable)
{
    var validator = new WeAreUnited.JobValidator(recruiter, target);
    hostile = validator.Hostile;
    enemiesNearby = validator.EnemiesNearby;
    related = validator.Related;
    recruitable = validator.Recruitable;
    reservable = validator.Reservable;
    return $"Hostile={hostile}, EnemiesNearby={enemiesNearby}, Related={related}, Recruitable={recruitable}, Reservable={reservable}";
}

return await RunScenario("02 conditions", 10, async () =>
{
    Phase("arrange");
    var map = Find.CurrentMap;
    var anchor = map.Center;
    var area = PrepareStage(anchor, 12);
    var center = area.CenterCell;
    var unfoggedCells = area.Cells.Count(cell => !cell.Fogged(map));
    Check("arrange: the whole stage is unfogged", unfoggedCells == area.Cells.Count(), $"expected {area.Cells.Count()} unfogged cells, observed {unfoggedCells}");

    var settings = WeAreUnited.Mod.Instance.Settings;
    var settingsAtStart = $"ValidateCapability={settings.ValidateCapability.Value}, AllowLoyal={settings.AllowLoyal.Value}, MinDistanceFromEnemy={settings.MinDistanceFromEnemy.Value}, AllowNotRelated={settings.AllowNotRelated.Value}";
    Check("arrange: settings are at their defaults", settings.ValidateCapability.Value && !settings.AllowLoyal.Value && settings.MinDistanceFromEnemy.Value == 40f && settings.AllowNotRelated.Value, settingsAtStart);

    var recruiter = MakeColonist(center, 10);
    var target = MakeOther(center + new IntVec3(4, 0, 0), null);
    var talking = recruiter.health.capacities.CapableOf(PawnCapacityDefOf.Talking) && target.health.capacities.CapableOf(PawnCapacityDefOf.Talking);
    Check("arrange: both pawns can talk", talking, $"talking {talking}");
    Check("arrange: the target is faction-less and recruitable", target.Faction == null && target.guest.Recruitable, Describe(target));
    AssertAsk("baseline: the target is accepted", recruiter, target, true);

    Phase("act and assert: reservable (CanReserve ignoring other reservations)");
    // CanReserve rejects a recruiter that is not on the map and a destroyed target; it does not reject an unspawned target.
    var recruiterCell = recruiter.Position;
    recruiter.DeSpawn();
    Check("arrange: the recruiter is not spawned", !recruiter.Spawned, Describe(recruiter));
    AssertAsk("reject: a recruiter that is not on the map cannot reserve", recruiter, target, false);
    GenSpawn.Spawn(recruiter, recruiterCell, map);
    AssertAsk("flip: accepted again once the recruiter is spawned", recruiter, target, true);

    var doomed = MakeOther(center + new IntVec3(8, 0, 0), null);
    AssertAsk("baseline: a fourth faction-less target is accepted while it exists", recruiter, doomed, true);
    doomed.Destroy();
    Check("arrange: the target is destroyed", doomed.Destroyed, Describe(doomed));
    AssertAsk("reject: a destroyed target cannot be reserved", recruiter, doomed, false);

    target.DeSpawn();
    Check("observation arrange: the target is not spawned", !target.Spawned, Describe(target));
    AssertAsk("observation: an unspawned (e.g. caravan) target is NOT rejected by Reservable, the game's CanReserve lets it through", recruiter, target, true);
    GenSpawn.Spawn(target, center + new IntVec3(4, 0, 0), map);
    AssertAsk("flip: accepted once spawned", recruiter, target, true);

    Phase("act and assert: capability (talking) and the ValidateCapability setting");
    var jaw = target.RaceProps.body.GetPartsWithDef(DefDatabase<BodyPartDef>.GetNamed("Jaw")).First();
    var hediffsBefore = target.health.hediffSet.hediffs.ToList();
    var missingJaw = HediffMaker.MakeHediff(HediffDefOf.MissingBodyPart, target, jaw);
    target.health.AddHediff(missingJaw, jaw);
    // Losing the jaw also makes the game add the missing child parts (the tongue): they are removed again below.
    var addedHediffs = target.health.hediffSet.hediffs.Where(h => !hediffsBefore.Contains(h)).ToList();
    var targetTalking = target.health.capacities.CapableOf(PawnCapacityDefOf.Talking);
    Check("arrange: the target can no longer talk", !targetTalking, $"talking capacity {target.health.capacities.GetLevel(PawnCapacityDefOf.Talking)}");
    AssertAsk("reject: the target cannot talk (reason is the incapable text)", recruiter, target, false, IncapableText(target));

    SetToggle(settings.ValidateCapability, false);
    AssertAsk("flip: accepted when ValidateCapability is off", recruiter, target, true);
    SetToggle(settings.ValidateCapability, true);
    AssertAsk("flip back: rejected again when ValidateCapability is on", recruiter, target, false, IncapableText(target));

    foreach (var added in addedHediffs)
    {
        target.health.RemoveHediff(added);
    }

    var talkingBack = target.health.capacities.CapableOf(PawnCapacityDefOf.Talking);
    Check("arrange: the target can talk again", talkingBack, $"removed {string.Join(", ", addedHediffs.Select(h => h.def.defName + "@" + h.Part?.def.defName))}, talking level {target.health.capacities.GetLevel(PawnCapacityDefOf.Talking)}");
    AssertAsk("flip: accepted again once the jaw and tongue are back", recruiter, target, true);

    // Social work disabled is not a requirement any more: only the talking capacity counts.
    var unsocialRecruiter = MakeColonist(center + new IntVec3(-4, 0, 0), 10);
    AssertAsk("baseline: a second recruiter is accepted", unsocialRecruiter, target, true);
    var noSocial = DefDatabase<BackstoryDef>.AllDefs.First(b => b.slot == BackstorySlot.Adulthood && (b.workDisables & WorkTags.Social) != WorkTags.None);
    unsocialRecruiter.story.Adulthood = noSocial;
    unsocialRecruiter.Notify_DisabledWorkTypesChanged();
    var unsocialDisabled = unsocialRecruiter.WorkTagIsDisabled(WorkTags.Social);
    var unsocialTalking = unsocialRecruiter.health.capacities.CapableOf(PawnCapacityDefOf.Talking);
    Check("arrange: social work is disabled for the second recruiter, who can still talk", unsocialDisabled && unsocialTalking, $"backstory {noSocial.defName}, disabled tags {unsocialRecruiter.CombinedDisabledWorkTags}, talking {unsocialTalking}");
    AssertAsk("accept: the recruiter has social work disabled but can talk", unsocialRecruiter, target, true);
    var unsocialTarget = MakeUnsocialTarget(center + new IntVec3(-4, 0, 4), noSocial);
    AssertAsk("accept: a target with social work disabled is accepted too", recruiter, unsocialTarget, true);

    Phase("act and assert: recruitable (unwavering) and the AllowLoyal setting");
    SetUnwavering(true);
    var loyal = MakeOther(center + new IntVec3(0, 0, 4), null);
    AssertAsk("baseline: a recruitable target is accepted with unwavering prisoners on", recruiter, loyal, true);
    loyal.guest.Recruitable = false;
    Check("arrange: the target is now unrecruitable for the game", !loyal.guest.Recruitable, Describe(loyal));
    var unrecruitableText = "Unrecruitable".Translate().ToString();
    AssertAsk("reject: an unrecruitable target (reason is the game's Unrecruitable text)", recruiter, loyal, false, unrecruitableText);
    SetToggle(settings.AllowLoyal, true);
    AssertAsk("flip: accepted when AllowLoyal is on", recruiter, loyal, true);
    SetToggle(settings.AllowLoyal, false);
    AssertAsk("flip back: rejected again when AllowLoyal is off", recruiter, loyal, false, unrecruitableText);
    SetUnwavering(false);
    Check("arrange: the target is recruitable again because the difficulty option is off", loyal.guest.Recruitable, Describe(loyal));
    AssertAsk("flip: accepted when the game's unwavering option is off", recruiter, loyal, true);

    Phase("act and assert: tried too recently (15000 ticks)");
    var recent = MakeOther(center + new IntVec3(0, 0, -4), null);
    var now = Find.TickManager.TicksGame;
    AssertAsk("baseline: a target never asked is accepted", recruiter, recent, true);
    var recentlyText = "WeAreUnited_TooRecently".Translate().ToString();
    recent.mindState.lastAssignedInteractTime = now;
    AssertAsk("reject: asked this very tick", recruiter, recent, false, recentlyText);
    recent.mindState.lastAssignedInteractTime = now - 14999;
    AssertAsk("reject: asked 14999 ticks ago", recruiter, recent, false, recentlyText);
    recent.mindState.lastAssignedInteractTime = now - 15000;
    AssertAsk("flip: accepted once 15000 ticks have passed", recruiter, recent, true);

    Phase("act and assert: enemies nearby and MinDistanceFromEnemy");
    var terhadler = Find.FactionManager.FirstFactionOfDef(FactionDefOf.OutlanderCivil);
    var enemyFaction = Find.FactionManager.AllFactionsVisible.First(f => !f.IsPlayer && f.def.humanlikeFaction && f.HostileTo(terhadler) && f.def.basicMemberKind != null);
    var relatedOutlander = MakeOther(center + new IntVec3(-6, 0, -6), terhadler);
    recruiter.relations.AddDirectRelation(PawnRelationDefOf.Spouse, relatedOutlander);
    AssertAsk("baseline: a related outlander is accepted with no enemy around", recruiter, relatedOutlander, true);

    var enemy = PawnGenerator.GeneratePawn(enemyFaction.def.basicMemberKind, enemyFaction);
    GenSpawn.Spawn(enemy, relatedOutlander.Position + new IntVec3(10, 0, 0), map);
    OnCleanup("discard enemy", () => Discard(enemy));
    var enemyNear = GenAI.EnemyIsNear(relatedOutlander, 40f);
    var distance = enemy.Position.DistanceTo(relatedOutlander.Position);
    Check("arrange: the game sees the enemy (10 cells away, hostile to the target)", enemy.HostileTo(relatedOutlander) && enemyNear && Math.Abs(distance - 10f) < 0.01f, $"hostile {enemy.HostileTo(relatedOutlander)}, EnemyIsNear(40) {enemyNear}, distance {distance}, enemy faction {enemyFaction.def.defName}, fogged {enemy.Position.Fogged(map)}");
    AssertAsk("reject: an enemy 10 cells away with the default distance 40", recruiter, relatedOutlander, false);

    SetNumber(settings.MinDistanceFromEnemy, 11f);
    AssertAsk("reject: MinDistanceFromEnemy 11, enemy at 10", recruiter, relatedOutlander, false);
    SetNumber(settings.MinDistanceFromEnemy, 9f);
    AssertAsk("flip: accepted with MinDistanceFromEnemy 9, enemy at 10", recruiter, relatedOutlander, true);
    SetNumber(settings.MinDistanceFromEnemy, 40f);
    AssertAsk("flip back: rejected again with MinDistanceFromEnemy 40", recruiter, relatedOutlander, false);

    enemy.DeSpawn();
    AssertAsk("flip: accepted again once the enemy is gone", recruiter, relatedOutlander, true);

    Phase("act and assert: hostile target");
    var pirateFaction = Find.FactionManager.AllFactionsVisible.First(f => !f.IsPlayer && f.def.humanlikeFaction && f.HostileTo(Faction.OfPlayer) && f.def.basicMemberKind != null);
    var hostileTarget = MakeOther(center + new IntVec3(6, 0, 6), pirateFaction);
    recruiter.relations.AddDirectRelation(PawnRelationDefOf.Spouse, hostileTarget);
    Check("arrange: the target is hostile to the recruiter and related to them", hostileTarget.HostileTo(recruiter) && recruiter.relations.RelatedPawns.Contains(hostileTarget), $"hostile {hostileTarget.HostileTo(recruiter)}, faction {pirateFaction.def.defName}");
    SetNumber(settings.MinDistanceFromEnemy, 0f);
    var hostileProbe = Probe(recruiter, hostileTarget, out var hostile, out var enemiesNearby, out var related, out var recruitable, out var reservable);
    Check("arrange: only Hostile can reject this target (enemy distance 0, related, recruitable, reservable)", hostile && !enemiesNearby && related && recruitable && reservable, hostileProbe);
    AssertAsk("reject: a hostile related target", recruiter, hostileTarget, false);

    var friendlyProbe = Probe(recruiter, relatedOutlander, out var friendlyHostile, out _, out _, out _, out _);
    Check("control: the related outlander is not hostile and is accepted under the same setting", !friendlyHostile, friendlyProbe);
    AssertAsk("control: the related non-hostile outlander is accepted with MinDistanceFromEnemy 0", recruiter, relatedOutlander, true);
    SetNumber(settings.MinDistanceFromEnemy, 40f);

    await Task.CompletedTask;
});
