// =====================================================================================================
// Scenario 08: what Recruit() cleans up (lord, caravan, ropes, shuttle requirements).
//
// Capability under test
//   JobDriver_AskToUnite.Recruit(): a recruited pawn leaves its lord (Notify_PawnLost) and its caravan, drops the ropes it
//   holds, and is removed from the shuttle that required it as a passenger, before DoRecruit turns it into a colonist.
//   Where: src/JobDriver_AskToUnite.cs (Recruit, GetShuttlesRequiring).
//   The branches are called directly on a driver (they need the pawn in states the job itself cannot reach, e.g. inside a
//   caravan), so this scenario tests Recruit() and not the walking.
//
// Arrange : stage cleared; a colonist recruiter; per branch an outlander (Terhadler) target in the state under test:
//           in a LordJob_DefendPoint lord, inside a caravan next to another member, roping a muffalo, required by a shuttle
//           next to another required pawn (Royalty). Each arrangement is proven before Recruit() runs.
// Act     : driver.Recruit() (no ticks pass).
// Assert  : the target is a player pawn and has left the lord / caravan, no longer ropes the muffalo / is no longer required.
// Control : the other caravan member, the other required pawn and the roped muffalo's own state are untouched; a vanilla-only
//           DoRecruit of an identical arrangement is recorded as an "observation" check (always passes, the detail shows
//           what vanilla leaves behind, so the mod's cleanup can be judged).
//
// Game: RimWorld 1.7.5041 rev1065, save: quicktest colony. Budget: 0 ticks (allowed 10). Last run (all checks passed): 0 of 10 ticks used, 0.6 s.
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
    for (var hour = 0; hour < 24; hour++)
    {
        colonist.timetable.SetAssignment(hour, TimeAssignmentDefOf.Anything);
    }

    GenSpawn.Spawn(colonist, cell, Find.CurrentMap);
    OnCleanup("discard colonist " + colonist.LabelShort, () => Discard(colonist));
    return colonist;
}

Pawn MakeOther(IntVec3 cell, Faction faction)
{
    var kind = faction?.def.basicMemberKind ?? PawnKindDefOf.Villager;
    var pawn = PawnGenerator.GeneratePawn(kind, faction);
    Sanitize(pawn);
    pawn.guest.Recruitable = true;
    GenSpawn.Spawn(pawn, cell, Find.CurrentMap);
    OnCleanup("discard " + pawn.LabelShort, () => Discard(pawn));
    return pawn;
}

void SetNumber(WeAreUnited.ModSettings.Numeric<float> number, float value)
{
    var before = number.Value;
    number.Value = value;
    OnCleanup("restore " + number.Name, () => number.Value = before);
}

// Removes the letters and messages this scenario caused, so the game is left as found.
void WatchLettersAndMessages()
{
    var lettersBefore = Find.LetterStack.LettersListForReading.ToList();
    var messagesBefore = Find.Archive.ArchivablesListForReading.ToList();
    OnCleanup("remove letters and messages caused by the scenario", () =>
    {
        foreach (var letter in Find.LetterStack.LettersListForReading.Where(l => !lettersBefore.Contains(l)).ToList())
        {
            Find.LetterStack.RemoveLetter(letter);
        }

        foreach (var archivable in Find.Archive.ArchivablesListForReading.Where(a => !messagesBefore.Contains(a)).ToList())
        {
            Find.Archive.Remove(archivable);
        }
    });
}

bool ValidatorAccepts(Pawn recruiter, Pawn target)
{
    var result = WeAreUnited.JobValidator.Validate(recruiter, target);
    return result.Success;
}

bool MessageShown(string text)
{
    var live = typeof(Messages).GetField("liveMessages", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).GetValue(null) as List<Message>;
    var inLive = live.Any(m => m.text == text);
    var inArchive = Find.Archive.ArchivablesListForReading.OfType<Message>().Any(m => m.text == text);
    return inLive || inArchive;
}

WeAreUnited.JobDriver_AskToUnite MakeDriver(Pawn recruiter, Pawn target)
{
    var driver = new WeAreUnited.JobDriver_AskToUnite();
    driver.pawn = recruiter;
    driver.job = JobMaker.MakeJob(WeAreUnited.Definitions.AskPawnToUnite, target);
    return driver;
}

return await RunScenario("08 recruit side effects", 10, async () =>
{
    Phase("arrange");
    var map = Find.CurrentMap;
    var anchor = map.Center;
    var area = PrepareStage(anchor, 16);
    var center = area.CenterCell;
    var unfoggedCells = area.Cells.Count(cell => !cell.Fogged(map));
    Check("arrange: the whole stage is unfogged", unfoggedCells == area.Cells.Count(), $"expected {area.Cells.Count()} unfogged cells, observed {unfoggedCells}");
    WatchLettersAndMessages();

    var terhadler = Find.FactionManager.FirstFactionOfDef(FactionDefOf.OutlanderCivil);
    var recruiter = MakeColonist(center, 10);

    Phase("lord");
    var lordTarget = MakeOther(center + new IntVec3(4, 0, 0), terhadler);
    var lord = LordMaker.MakeNewLord(terhadler, new LordJob_DefendPoint(lordTarget.Position), map, new List<Pawn> { lordTarget });
    OnCleanup("remove the lord", () =>
    {
        if (map.lordManager.lords.Contains(lord))
        {
            map.lordManager.RemoveLord(lord);
        }
    });
    Check("arrange: the target is in the lord", lordTarget.GetLord() == lord && lord.ownedPawns.Contains(lordTarget), $"lord {lordTarget.GetLord()?.LordJob.GetType().Name ?? "none"}, owned {lord.ownedPawns.Count}");

    var vanillaLordTarget = MakeOther(center + new IntVec3(4, 0, 3), terhadler);
    var vanillaLord = LordMaker.MakeNewLord(terhadler, new LordJob_DefendPoint(vanillaLordTarget.Position), map, new List<Pawn> { vanillaLordTarget });
    OnCleanup("remove the second lord", () =>
    {
        if (map.lordManager.lords.Contains(vanillaLord))
        {
            map.lordManager.RemoveLord(vanillaLord);
        }
    });
    InteractionWorker_RecruitAttempt.DoRecruit(recruiter, vanillaLordTarget, useAudiovisualEffects: false);
    var vanillaStillInLord = vanillaLord.ownedPawns.Contains(vanillaLordTarget);
    Check("observation (control, vanilla DoRecruit alone): is the recruited pawn still in its lord?", true, $"still in lord: {vanillaStillInLord}, faction now {vanillaLordTarget.Faction?.def.defName}");

    var lordDriver = MakeDriver(recruiter, lordTarget);
    lordDriver.Recruit();
    Check("lord: the target is now a player pawn", lordTarget.Faction == Faction.OfPlayer, $"faction {lordTarget.Faction?.def.defName}");
    Check("lord: the target left the lord", lordTarget.GetLord() != lord && !lord.ownedPawns.Contains(lordTarget), $"lord {lordTarget.GetLord()?.LordJob.GetType().Name ?? "none"}, in owned list {lord.ownedPawns.Contains(lordTarget)}");

    Phase("caravan");
    var caravanTarget = MakeOther(center + new IntVec3(-4, 0, 0), terhadler);
    var caravanOther = MakeOther(center + new IntVec3(-4, 0, 3), terhadler);
    caravanTarget.DeSpawn();
    caravanOther.DeSpawn();
    var caravan = CaravanMaker.MakeCaravan(new List<Pawn> { caravanTarget, caravanOther }, terhadler, map.Tile, true);
    OnCleanup("remove the caravan", () =>
    {
        if (!caravan.Destroyed)
        {
            caravan.Destroy();
        }
    });
    Check("arrange: both pawns are in the caravan, not on the map", caravanTarget.GetCaravan() == caravan && caravanOther.GetCaravan() == caravan && !caravanTarget.Spawned, $"target caravan {caravanTarget.GetCaravan()?.Label ?? "none"}, other caravan {caravanOther.GetCaravan()?.Label ?? "none"}, spawned {caravanTarget.Spawned}");
    var vanillaCaravanTarget = MakeOther(center + new IntVec3(-8, 0, 0), terhadler);
    vanillaCaravanTarget.DeSpawn();
    var vanillaCaravan = CaravanMaker.MakeCaravan(new List<Pawn> { vanillaCaravanTarget }, terhadler, map.Tile, true);
    OnCleanup("remove the second caravan", () =>
    {
        if (!vanillaCaravan.Destroyed)
        {
            vanillaCaravan.Destroy();
        }
    });
    InteractionWorker_RecruitAttempt.DoRecruit(recruiter, vanillaCaravanTarget, useAudiovisualEffects: false);
    Check("observation (control, vanilla DoRecruit alone): is the recruited pawn still in its caravan?", true, $"still in caravan: {vanillaCaravanTarget.GetCaravan() == vanillaCaravan}, faction now {vanillaCaravanTarget.Faction?.def.defName}");

    var caravanDriver = MakeDriver(recruiter, caravanTarget);
    caravanDriver.Recruit();
    Check("caravan: the target is now a player pawn", caravanTarget.Faction == Faction.OfPlayer, $"faction {caravanTarget.Faction?.def.defName}");
    Check("caravan: the target left the caravan", caravanTarget.GetCaravan() != caravan && !caravan.PawnsListForReading.Contains(caravanTarget), $"target caravan {caravanTarget.GetCaravan()?.Label ?? "none"}, in list {caravan.PawnsListForReading.Contains(caravanTarget)}");
    Check("control: the other caravan member stays in the caravan and keeps its faction", caravanOther.GetCaravan() == caravan && caravanOther.Faction == terhadler, $"other caravan {caravanOther.GetCaravan()?.Label ?? "none"}, faction {caravanOther.Faction?.def.defName}");

    Phase("ropes");
    var roper = MakeOther(center + new IntVec3(0, 0, 5), terhadler);
    var ropee = PawnGenerator.GeneratePawn(PawnKindDefOf.Muffalo, terhadler);
    GenSpawn.Spawn(ropee, center + new IntVec3(1, 0, 5), map);
    OnCleanup("discard ropee", () => Discard(ropee));
    roper.roping.RopePawn(ropee);
    Check("arrange: the target ropes the muffalo", roper.roping.IsRopingOthers && ropee.roping.RopedByPawn == roper, $"roping others {roper.roping.IsRopingOthers}, ropee roped by {ropee.roping.RopedByPawn?.LabelShort ?? "none"}");
    var vanillaRoper = MakeOther(center + new IntVec3(0, 0, -5), terhadler);
    var vanillaRopee = PawnGenerator.GeneratePawn(PawnKindDefOf.Muffalo, terhadler);
    GenSpawn.Spawn(vanillaRopee, center + new IntVec3(1, 0, -5), map);
    OnCleanup("discard second ropee", () => Discard(vanillaRopee));
    vanillaRoper.roping.RopePawn(vanillaRopee);
    InteractionWorker_RecruitAttempt.DoRecruit(recruiter, vanillaRoper, useAudiovisualEffects: false);
    Check("observation (control, vanilla DoRecruit alone): does the recruited pawn still rope the muffalo?", true, $"still roping: {vanillaRoper.roping.IsRopingOthers}, faction now {vanillaRoper.Faction?.def.defName}");

    var ropeDriver = MakeDriver(recruiter, roper);
    ropeDriver.Recruit();
    Check("ropes: the target is now a player pawn", roper.Faction == Faction.OfPlayer, $"faction {roper.Faction?.def.defName}");
    Check("ropes: the target no longer ropes anyone and the muffalo is free", !roper.roping.IsRopingOthers && !ropee.roping.IsRoped, $"roping others {roper.roping.IsRopingOthers}, ropee roped {ropee.roping.IsRoped}");

    Phase("shuttle requirement (Royalty)");
    var shuttleDef = DefDatabase<ThingDef>.GetNamedSilentFail("Shuttle");
    if (ModsConfig.RoyaltyActive && shuttleDef != null)
    {
        var passenger = MakeOther(center + new IntVec3(6, 0, -6), terhadler);
        var otherPassenger = MakeOther(center + new IntVec3(7, 0, -6), terhadler);
        var shuttle = ThingMaker.MakeThing(shuttleDef);
        shuttle.SetFaction(terhadler);
        GenSpawn.Spawn(shuttle, center + new IntVec3(-8, 0, -8), map);
        Track(shuttle);
        var shuttleComp = shuttle.TryGetComp<CompShuttle>();
        shuttleComp.requiredPawns.Add(passenger);
        shuttleComp.requiredPawns.Add(otherPassenger);
        Check("arrange: the shuttle is on the map and requires both pawns", shuttle.Spawned && shuttleComp.requiredPawns.Contains(passenger) && shuttleComp.requiredPawns.Contains(otherPassenger), $"spawned {shuttle.Spawned}, required {shuttleComp.requiredPawns.Count}");

        var listed = WeAreUnited.JobDriver_AskToUnite.GetShuttlesRequiring(passenger);
        Check("GetShuttlesRequiring finds exactly this shuttle", listed.Count == 1 && listed[0] == shuttleComp, $"found {listed.Count}");

        var vanillaPassenger = MakeOther(center + new IntVec3(8, 0, -6), terhadler);
        shuttleComp.requiredPawns.Add(vanillaPassenger);
        InteractionWorker_RecruitAttempt.DoRecruit(recruiter, vanillaPassenger, useAudiovisualEffects: false);
        Check("observation (control, vanilla DoRecruit alone): is the recruited pawn still required by the shuttle?", true, $"still required: {shuttleComp.requiredPawns.Contains(vanillaPassenger)}, faction now {vanillaPassenger.Faction?.def.defName}");
        shuttleComp.requiredPawns.Remove(vanillaPassenger);

        var shuttleDriver = MakeDriver(recruiter, passenger);
        shuttleDriver.Recruit();
        Check("shuttle: the target is now a player pawn", passenger.Faction == Faction.OfPlayer, $"faction {passenger.Faction?.def.defName}");
        Check("shuttle: the target is no longer required", !shuttleComp.requiredPawns.Contains(passenger), $"required: {string.Join(", ", shuttleComp.requiredPawns.Select(p => p.LabelShort))}");
        Check("control: the other required pawn is still required", shuttleComp.requiredPawns.Contains(otherPassenger), $"required: {string.Join(", ", shuttleComp.requiredPawns.Select(p => p.LabelShort))}");
    }
    else
    {
        Print($"    UNVERIFIED: the shuttle branch needs Royalty and the Shuttle def (royalty {ModsConfig.RoyaltyActive}, def {shuttleDef != null})");
    }

    await Task.CompletedTask;
});
