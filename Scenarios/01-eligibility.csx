// =====================================================================================================
// Scenario 01: who may ask whom (eligibility rules of JobValidator.Validate).
//
// Capability under test
//   JobValidator.IsValid (alive, not downed, humanlike, not a mechanoid), IsColonist (home faction is the
//   player), the slave rules, the relation gate (Related / AllowNotRelated / IsHomelessFaction).
//   Where: src/JobValidator.cs (IsValid, IsColonist, Validate, Related), src/Extensions.cs (IsHomelessFaction),
//          setting AllowNotRelated in src/ModSettings.cs.
//
// Arrange : stage cleared; a colonist recruiter of our own (social 10, no traits, talking, full needs) and one
//           target per case, each fully specified (faction, relation, recruitable = true).
// Act     : JobValidator.Validate(recruiter, target); no ticks pass.
// Assert  : the accept/reject result of every case (and, for rejections without a reason text, that no
//           reason is set).
// Control : the baseline case (faction-less unrelated target) is accepted first; "flip" cases change exactly one
//           property of it (setting, relation, faction, downed, ...) so each rejection has its accepted twin.
//
// Game: RimWorld 1.7.5041 rev1065, save: quicktest colony. Budget: 0 ticks (allowed 10). Last run (all checks passed): 0 of 10 ticks used, 0.7 s.
// =====================================================================================================

Pawn Sanitize(Pawn pawn)
{
    // Neutral backstory without disabled work; full needs.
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

string Describe(Pawn pawn)
{
    if (pawn == null)
    {
        return "null";
    }

    var faction = pawn.Faction?.def.defName ?? "none";
    var home = pawn.HomeFaction?.def.defName ?? "none";
    return $"{pawn.LabelShort} (faction {faction}, home {home}, spawned {pawn.Spawned}, downed {pawn.Downed}, dead {pawn.Dead}, slave {pawn.IsSlave})";
}

// Runs the mod's validation and returns its result and the reason text it set (or null).
(bool ok, string reason) Ask(Pawn recruiter, Pawn target)
{
    JobFailReason.Clear();
    var result = WeAreUnited.JobValidator.Validate(recruiter, target);
    var ok = result.Success;
    var reason = result.Reason.HasValue ? result.Reason.Value.ToString() : null;
    var stored = JobFailReason.HaveReason ? JobFailReason.Reason : null;
    Print($"    validate {recruiter?.LabelShort ?? "null"} -> {target?.LabelShort ?? "null"}: ok={ok}, reason={reason ?? "(none)"}, JobFailReason={stored ?? "(none)"}");
    return (ok, reason);
}

void AssertAsk(string name, Pawn recruiter, Pawn target, bool expectedOk)
{
    var (ok, reason) = Ask(recruiter, target);
    var reasonLeft = JobFailReason.HaveReason;
    var passed = ok == expectedOk;
    if (!expectedOk)
    {
        // Every rejection in this scenario is silent: the mod sets no reason text.
        passed = passed && !reasonLeft;
    }

    Check(name, passed, $"expected ok={expectedOk} (no reason text); observed ok={ok}, reason={reason ?? "(none)"}, JobFailReason left={(reasonLeft ? JobFailReason.Reason : "(none)")}. recruiter: {Describe(recruiter)}; target: {Describe(target)}");
}

return await RunScenario("01 eligibility", 10, async () =>
{
    Phase("arrange");
    var map = Find.CurrentMap;
    var anchor = map.Center;
    var area = PrepareStage(anchor, 10);
    var center = area.CenterCell;
    var unfoggedCells = area.Cells.Count(cell => !cell.Fogged(map));
    Check("arrange: the whole stage is unfogged", unfoggedCells == area.Cells.Count(), $"expected {area.Cells.Count()} unfogged cells, observed {unfoggedCells}");

    var recruiter = MakeColonist(center, 10);
    var talking = recruiter.health.capacities.CapableOf(PawnCapacityDefOf.Talking);
    Check("arrange: recruiter is a colonist who can talk", recruiter.HomeFaction == Faction.OfPlayer && talking, $"home {recruiter.HomeFaction?.def.defName}, talking {talking}");

    var terhadler = Find.FactionManager.FirstFactionOfDef(FactionDefOf.OutlanderCivil);
    Check("arrange: an outlander faction exists and is not hostile", terhadler != null && !terhadler.HostileTo(Faction.OfPlayer), $"faction {terhadler?.Name}, relation {terhadler?.RelationKindWith(Faction.OfPlayer)}");

    var baseline = MakeOther(center + new IntVec3(3, 0, 0), null);
    Check("arrange: baseline target is faction-less, unrelated, humanlike, not downed", baseline.Faction == null && baseline.HomeFaction == null && !recruiter.relations.RelatedPawns.Contains(baseline) && baseline.RaceProps.Humanlike && !baseline.Downed, Describe(baseline));

    Phase("act and assert: faction-less target and the AllowNotRelated setting");
    var settings = WeAreUnited.Mod.Instance.Settings;
    Check("arrange: AllowNotRelated starts enabled", settings.AllowNotRelated.Value, $"observed {settings.AllowNotRelated.Value}");

    AssertAsk("baseline: faction-less unrelated target is accepted", recruiter, baseline, true);

    SetToggle(settings.AllowNotRelated, false);
    AssertAsk("flip: the same target is rejected when AllowNotRelated is off", recruiter, baseline, false);
    SetToggle(settings.AllowNotRelated, true);
    AssertAsk("flip back: accepted again when AllowNotRelated is on", recruiter, baseline, true);

    Phase("act and assert: ancient faction counts as homeless");
    var ancientsFaction = Faction.OfAncients;
    var ancient = MakeOther(center + new IntVec3(-3, 0, 0), ancientsFaction);
    Check("arrange: ancient target has the Ancients faction, is unrelated and not hostile", ancient.Faction == ancientsFaction && !recruiter.relations.RelatedPawns.Contains(ancient) && !ancient.HostileTo(recruiter), Describe(ancient) + $", hostile {ancient.HostileTo(recruiter)}");
    AssertAsk("accept: unrelated pawn of the Ancients faction", recruiter, ancient, true);
    SetToggle(settings.AllowNotRelated, false);
    AssertAsk("flip: the Ancients pawn is rejected when AllowNotRelated is off", recruiter, ancient, false);
    SetToggle(settings.AllowNotRelated, true);

    Phase("act and assert: a pawn of a real faction needs a relation");
    var outlander = MakeOther(center + new IntVec3(0, 0, 3), terhadler);
    Check("arrange: outlander target is from the outlander faction and unrelated", outlander.Faction == terhadler && !recruiter.relations.RelatedPawns.Contains(outlander), Describe(outlander));
    AssertAsk("reject: unrelated pawn of a real faction (AllowNotRelated on)", recruiter, outlander, false);

    recruiter.relations.AddDirectRelation(PawnRelationDefOf.Spouse, outlander);
    Check("arrange: outlander is now related to the recruiter", recruiter.relations.RelatedPawns.Contains(outlander), $"related pawns: {string.Join(", ", recruiter.relations.RelatedPawns.Select(p => p.LabelShort))}");
    AssertAsk("flip: the same outlander is accepted once related", recruiter, outlander, true);

    SetToggle(settings.AllowNotRelated, false);
    AssertAsk("accept: a related outlander does not need AllowNotRelated", recruiter, outlander, true);
    SetToggle(settings.AllowNotRelated, true);

    var relatedWanderer = MakeOther(center + new IntVec3(0, 0, -3), null);
    recruiter.relations.AddDirectRelation(PawnRelationDefOf.Parent, relatedWanderer);
    SetToggle(settings.AllowNotRelated, false);
    AssertAsk("accept: a related faction-less pawn (Parent relation) with AllowNotRelated off", recruiter, relatedWanderer, true);
    SetToggle(settings.AllowNotRelated, true);

    Phase("act and assert: colonists, downed, dead, animals, mechanoids");
    var colonistTarget = MakeColonist(center + new IntVec3(4, 0, 4), 5);
    AssertAsk("reject: the target is already a colonist", recruiter, colonistTarget, false);
    AssertAsk("reject: recruiter and target are the same pawn", recruiter, recruiter, false);
    AssertAsk("reject: null target", recruiter, null, false);
    AssertAsk("reject: null recruiter", null, baseline, false);

    var downedTarget = MakeOther(center + new IntVec3(-4, 0, 4), null);
    AssertAsk("baseline: a second faction-less target is accepted while healthy", recruiter, downedTarget, true);
    HealthUtility.DamageUntilDowned(downedTarget, allowBleedingWounds: false);
    Check("arrange: the target is now downed", downedTarget.Downed, Describe(downedTarget));
    AssertAsk("flip: the same target is rejected once downed", recruiter, downedTarget, false);

    var deadTarget = MakeOther(center + new IntVec3(-4, 0, -4), null);
    AssertAsk("baseline: a third faction-less target is accepted while alive", recruiter, deadTarget, true);
    deadTarget.Kill(null);
    Track(deadTarget.Corpse);
    Check("arrange: the target is now dead", deadTarget.Dead, Describe(deadTarget));
    AssertAsk("flip: the same target is rejected once dead", recruiter, deadTarget, false);

    var animal = PawnGenerator.GeneratePawn(PawnKindDefOf.Muffalo, null);
    GenSpawn.Spawn(animal, center + new IntVec3(5, 0, 0), map);
    OnCleanup("discard animal", () => Discard(animal));
    Check("arrange: animal is spawned and not humanlike", animal.Spawned && !animal.RaceProps.Humanlike, Describe(animal));
    AssertAsk("reject: the target is an animal", recruiter, animal, false);

    var mechKind = DefDatabase<PawnKindDef>.GetNamedSilentFail("Mech_Lifter");
    if (mechKind != null)
    {
        var mech = PawnGenerator.GeneratePawn(mechKind, null);
        GenSpawn.Spawn(mech, center + new IntVec3(-5, 0, 0), map);
        OnCleanup("discard mech", () => Discard(mech));
        Check("arrange: mech is a mechanoid", mech.RaceProps.IsMechanoid, Describe(mech));
        AssertAsk("reject: the target is a mechanoid", recruiter, mech, false);
    }
    else
    {
        Print("    UNVERIFIED: no Mech_Lifter kind, the mechanoid case was skipped");
    }

    var downedRecruiter = MakeColonist(center + new IntVec3(6, 0, 6), 10);
    AssertAsk("baseline: a second recruiter can ask", downedRecruiter, baseline, true);
    HealthUtility.DamageUntilDowned(downedRecruiter, allowBleedingWounds: false);
    Check("arrange: the second recruiter is now downed", downedRecruiter.Downed, Describe(downedRecruiter));
    AssertAsk("flip: the same recruiter is rejected once downed", downedRecruiter, baseline, false);

    Phase("act and assert: the recruiter must be one of our colonists");
    var foreignRecruiter = MakeOther(center + new IntVec3(6, 0, -6), terhadler);
    AssertAsk("reject: the recruiter belongs to another faction", foreignRecruiter, baseline, false);

    Phase("act and assert: slaves (Ideology)");
    Check("arrange: Ideology is active", ModsConfig.IdeologyActive, $"observed {ModsConfig.IdeologyActive}");
    if (ModsConfig.IdeologyActive)
    {
        var slaveTarget = MakeOther(center + new IntVec3(8, 0, 0), terhadler);
        recruiter.relations.AddDirectRelation(PawnRelationDefOf.Parent, slaveTarget);
        Check("arrange: the outlander is related to the recruiter (direct Parent relation)", recruiter.relations.RelatedPawns.Contains(slaveTarget), $"related pawns: {string.Join(", ", recruiter.relations.RelatedPawns.Select(p => p.LabelShort))}");
        AssertAsk("baseline: a related outlander is accepted before being a slave", recruiter, slaveTarget, true);
        var slaveOwner = Find.FactionManager.AllFactionsVisible.First(f => !f.IsPlayer && f != terhadler && !f.HostileTo(Faction.OfPlayer));
        slaveTarget.guest.SetGuestStatus(slaveOwner, GuestStatus.Slave);
        Check("arrange: the outlander is now a slave of another faction", slaveTarget.IsSlave, Describe(slaveTarget) + $", owner {slaveOwner.Name}");
        AssertAsk("flip: the same outlander is rejected as a slave of another faction", recruiter, slaveTarget, false);

        var slaveRecruiter = MakeColonist(center + new IntVec3(-8, 0, 0), 10);
        AssertAsk("baseline: a free colonist can ask", slaveRecruiter, baseline, true);
        slaveRecruiter.guest.SetGuestStatus(Faction.OfPlayer, GuestStatus.Slave);
        Check("arrange: the colonist is now a slave", slaveRecruiter.IsSlave, Describe(slaveRecruiter));
        AssertAsk("flip: a slave may not ask", slaveRecruiter, baseline, false);
    }

    await Task.CompletedTask;
});
