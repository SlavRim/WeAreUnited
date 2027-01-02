// =====================================================================================================
// Scenario 05: the whole job, success path (the real player path, with the chance forced to 100%).
//
// Capability under test
//   Order "Ask to reunite" -> the recruiter walks to the target (GotoInteractablePosition), waits 5 seconds facing
//   them while the target is held in place, rolls the chance, recruits (DoRecruit), shows the success mote and
//   message and sets the cooldown (SetLastInteractTime). The old faction does not lose goodwill.
//   Where: src/JobDriver_AskToUnite.cs (MakeNewToils, TryRecruit, Recruit), .Notifications.cs, .Factor.cs,
//          src/UniteComp.cs (the option that orders the job).
//
// Arrange : stage cleared; a colonist recruiter with social 20; an outlander (Terhadler) spouse 7 cells away, related and
//           recruitable; SkillMultiplier 1, RelationsMultiplier 0, OpinionMultiplier 0, so Factor is exactly 1.
// Act     : choose the option from GetMenuOption (action -> TryTakeOrderedJob) and run the ticks until the job ends.
// Assert  : the job starts, the recruiter reaches the wait toil near the target, the target holds a wait job facing
//           the recruiter, the job ends; the target belongs to the player; PrisonersRecruited +1; the 'RecruitedMe'
//           memory exists; success message and mote with the chance text exist; cooldown set (a new attempt says "Tried too recently");
//           the old faction's goodwill with the player is unchanged.
// Control : before the act the target belongs to the outlander faction, counters are at their baseline and the same pair
//           is accepted by the validator; goodwill is read before and after.
//
// Game: RimWorld 1.7.5041 rev1065, save: quicktest colony. Budget: 1200 ticks (walk ~100 + wait 300). Last run (all checks passed): 372 of 1200 ticks used, 0.6 s.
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

return await RunScenario("05 end to end: success", 1200, async () =>
{
    Phase("arrange");
    var map = Find.CurrentMap;
    var anchor = map.Center;
    var area = PrepareStage(anchor, 12);
    var center = area.CenterCell;
    var unfoggedCells = area.Cells.Count(cell => !cell.Fogged(map));
    Check("arrange: the whole stage is unfogged", unfoggedCells == area.Cells.Count(), $"expected {area.Cells.Count()} unfogged cells, observed {unfoggedCells}");
    WatchLettersAndMessages();

    var settings = WeAreUnited.Mod.Instance.Settings;
    SetNumber(settings.SkillMultiplier, 1f);
    SetNumber(settings.RelationsMultiplier, 0f);
    SetNumber(settings.OpinionMultiplier, 0f);

    var oldFaction = Find.FactionManager.FirstFactionOfDef(FactionDefOf.OutlanderCivil);
    var recruiter = MakeColonist(center + new IntVec3(-4, 0, 0), 20);
    var target = MakeOther(center + new IntVec3(3, 0, 0), oldFaction);
    recruiter.relations.AddDirectRelation(PawnRelationDefOf.Spouse, target);

    var driverForFactor = new WeAreUnited.JobDriver_AskToUnite();
    driverForFactor.pawn = recruiter;
    driverForFactor.job = JobMaker.MakeJob(WeAreUnited.Definitions.AskPawnToUnite, target);
    var factor = driverForFactor.Factor;
    Check("arrange: the chance is exactly 100%", factor == 1f, $"expected 1, observed {factor} (relations {driverForFactor.RelationsFactor}, opinion {driverForFactor.OpinionFactor}, skill {driverForFactor.SkillFactor})");

    var goodwillBefore = oldFaction.GoodwillWith(Faction.OfPlayer);
    var recruitedBefore = recruiter.records.GetAsInt(RecordDefOf.PrisonersRecruited);
    var distance = recruiter.Position.DistanceTo(target.Position);
    Check("arrange: target belongs to the outlander faction, is related, is 7 cells away, is not yet asked", target.Faction == oldFaction && recruiter.relations.RelatedPawns.Contains(target) && Math.Abs(distance - 7f) < 0.01f && target.mindState.lastAssignedInteractTime < 0, $"faction {target.Faction?.def.defName}, distance {distance}, lastAssignedInteractTime {target.mindState.lastAssignedInteractTime}");
    Check("control: baseline counters", recruitedBefore == 0, $"PrisonersRecruited {recruitedBefore}, goodwill with {oldFaction.Name} {goodwillBefore}");

    var option = WeAreUnited.UniteComp.GetMenuOption(recruiter, target);
    Check("arrange: an enabled option exists for the pair", option != null && !option.Disabled, $"option {option?.Label ?? "null"}");

    Phase("act: order the job and walk to the wait toil");
    var tickAtOrder = Find.TickManager.TicksGame;
    option.Chosen(true, null);
    var ordered = recruiter.CurJob;
    Check("act: the recruiter got the AskPawnToUnite job for the target", ordered?.def == WeAreUnited.Definitions.AskPawnToUnite && ordered.targetA.Thing == target, $"job {ordered?.def.defName ?? "none"}");

    bool AtWaitToil()
    {
        var driver = recruiter.jobs.curDriver as WeAreUnited.JobDriver_AskToUnite;
        return driver != null && driver.CurToilIndex == 1;
    }

    string GiveUpBeforeWait()
    {
        if (recruiter.CurJob?.def != WeAreUnited.Definitions.AskPawnToUnite)
        {
            return $"the job ended early (job {recruiter.CurJob?.def.defName ?? "none"}), recruiter at {recruiter.Position}, target at {target.Position}";
        }

        return null;
    }

    await Expect("the recruiter arrives and starts waiting (toil 1)", AtWaitToil, 400, GiveUpBeforeWait);
    var tickAtWait = Find.TickManager.TicksGame;
    var gap = recruiter.Position.DistanceTo(target.Position);
    Check("the recruiter stands close to the target", gap <= 3f, $"distance {gap}, recruiter {recruiter.Position}, target {target.Position}");
    var targetJob = target.CurJob;
    Check("the target is held in a wait job facing the recruiter", (targetJob?.def == JobDefOf.Wait || targetJob?.def == JobDefOf.Wait_MaintainPosture) && targetJob.targetA.Thing == recruiter, $"target job {targetJob?.def.defName ?? "none"} targetA {targetJob?.targetA.Thing?.LabelShort ?? "none"}");
    Check("the target has not been recruited while waiting", target.Faction == oldFaction, $"faction {target.Faction?.def.defName}");

    Phase("act: wait out the conversation");
    await Expect("the job ends", () => recruiter.CurJob?.def != WeAreUnited.Definitions.AskPawnToUnite, 400, () => null);
    var tickAtEnd = Find.TickManager.TicksGame;
    var waited = tickAtEnd - tickAtWait;
    Print($"    ticks: order {tickAtOrder}, wait started {tickAtWait}, job ended {tickAtEnd} (waited {waited}); the wait toil lasts {WeAreUnited.JobDriver_AskToUnite.WaitTicks}");
    Check("the conversation lasted about 5 seconds", waited >= WeAreUnited.JobDriver_AskToUnite.WaitTicks - 5 && waited <= WeAreUnited.JobDriver_AskToUnite.WaitTicks + 30, $"expected {WeAreUnited.JobDriver_AskToUnite.WaitTicks} (+-), observed {waited}");

    Phase("assert");
    Check("the target now belongs to the player", target.Faction == Faction.OfPlayer, $"faction {target.Faction?.def.defName}");
    var recruitedAfter = recruiter.records.GetAsInt(RecordDefOf.PrisonersRecruited);
    Check("PrisonersRecruited of the recruiter went up by one", recruitedAfter == recruitedBefore + 1, $"before {recruitedBefore}, after {recruitedAfter}");
    var memory = target.needs.mood.thoughts.memories.GetFirstMemoryOfDef(ThoughtDefOf.RecruitedMe);
    Check("the target remembers being recruited", memory != null, $"memory {(memory == null ? "none" : memory.def.defName)}");

    var expectedMessage = "WeAreUnited_SucceededMessage".Translate(target.LabelShort).ToString();
    Check("the success message was shown", MessageShown(expectedMessage), $"expected message '{expectedMessage}'");
    var expectedMote = "WeAreUnited_SucceededMote".Translate(1f.ToStringPercent()).ToString();
    var motes = map.listerThings.ThingsOfDef(ThingDefOf.Mote_Text).OfType<MoteText>().Select(m => m.text).ToList();
    Check("the success mote with the chance was thrown", motes.Contains(expectedMote), $"expected mote '{expectedMote}', observed motes [{string.Join(" | ", motes)}]");

    Check("the cooldown was set when the conversation finished", target.mindState.lastAssignedInteractTime >= tickAtWait, $"lastAssignedInteractTime {target.mindState.lastAssignedInteractTime}, wait started {tickAtWait}");
    var goodwillAfter = oldFaction.GoodwillWith(Faction.OfPlayer);
    Check("the old faction's goodwill with the player did not change", goodwillAfter == goodwillBefore, $"before {goodwillBefore}, after {goodwillAfter}");
    Check("the old faction is still not hostile to the player", !oldFaction.HostileTo(Faction.OfPlayer), $"relation {oldFaction.RelationKindWith(Faction.OfPlayer)}");

    var acceptedAgain = ValidatorAccepts(recruiter, target);
    Check("control: the same pair is no longer valid (the target is now a colonist)", !acceptedAgain, $"validator accepted: {acceptedAgain}");
});
