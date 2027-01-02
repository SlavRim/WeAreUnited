// =====================================================================================================
// Scenario 07: the target is kept waiting during the conversation (ForceTargetToWait / KeepTargetWaiting).
//
// Capability under test
//   While the recruiter waits, the target is held in a Wait job facing them; when something else (a lord switching duties,
//   another job) interrupts the target, the mod puts the wait back on the next tick so the target does not walk off.
//   Where: src/JobDriver_AskToUnite.cs (ForceTargetToWait in toil PreInit, KeepTargetWaiting in PreTick).
//
// Arrange : stage cleared; a colonist recruiter with social 20; a faction-less recruitable target 6 cells away (already within
//           the game's interaction range, so the Goto toil ends at once and the wait starts on tick 0); the chance is
//           forced to 0 so the target stays where it is after the job. The job is ordered through the menu option.
// Act     : at the start of the wait toil, order the target to Goto a cell 15 cells away (InterruptForced) and tick.
// Assert  : within a few ticks the target is in the Wait job again, facing the recruiter, and stays within 1.5 cells of
//           where the conversation began for the rest of the wait.
// Control : after the job has ended, the same Goto order is obeyed (the target keeps the Goto job and walks), so the order
//           really can interrupt a pawn and it is the mod that held it back during the wait.
//
// Game: RimWorld 1.7.5041 rev1065, save: quicktest colony. Budget: 1200 ticks. Last run (all checks passed): 366 of 1200 ticks used, 0.7 s.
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

return await RunScenario("07 target is kept waiting", 1200, async () =>
{
    Phase("arrange");
    var map = Find.CurrentMap;
    var anchor = map.Center;
    var area = PrepareStage(anchor, 20);
    var center = area.CenterCell;
    var unfoggedCells = area.Cells.Count(cell => !cell.Fogged(map));
    Check("arrange: the whole stage is unfogged", unfoggedCells == area.Cells.Count(), $"expected {area.Cells.Count()} unfogged cells, observed {unfoggedCells}");
    WatchLettersAndMessages();

    var settings = WeAreUnited.Mod.Instance.Settings;
    SetNumber(settings.SkillMultiplier, 0f);
    SetNumber(settings.RelationsMultiplier, 0f);
    SetNumber(settings.OpinionMultiplier, 0f);

    var recruiter = MakeColonist(center + new IntVec3(-3, 0, 0), 20);
    var target = MakeOther(center + new IntVec3(3, 0, 0), null);
    var farCell = center + new IntVec3(17, 0, 0);
    var farStandable = farCell.Standable(map) && farCell.InBounds(map);
    Check("arrange: the far cell is standable", farStandable, $"cell {farCell}, standable {farStandable}");

    var option = WeAreUnited.UniteComp.GetMenuOption(recruiter, target);
    Check("arrange: an enabled option exists for the pair", option != null && !option.Disabled, $"option {option?.Label ?? "null"}");
    option.Chosen(true, null);

    bool AtWaitToil()
    {
        var driver = recruiter.jobs.curDriver as WeAreUnited.JobDriver_AskToUnite;
        return driver != null && driver.CurToilIndex == 1;
    }

    string GiveUp()
    {
        if (recruiter.CurJob?.def != WeAreUnited.Definitions.AskPawnToUnite)
        {
            return "the job ended before the wait toil";
        }

        return null;
    }

    await Expect("the recruiter starts waiting", AtWaitToil, 400, GiveUp);

    Phase("act: interrupt the waiting target");
    var heldAt = target.Position;
    var beforeJob = target.CurJob;
    Check("arrange: the target is in the wait job before the interruption", beforeJob?.def == JobDefOf.Wait || beforeJob?.def == JobDefOf.Wait_MaintainPosture, $"target job {beforeJob?.def.defName ?? "none"}");
    var goto_ = JobMaker.MakeJob(JobDefOf.Goto, farCell);
    target.jobs.StartJob(goto_, JobCondition.InterruptForced);
    var afterInterrupt = target.CurJob;
    Check("arrange: the interruption took effect (the target's job is Goto right now)", afterInterrupt?.def == JobDefOf.Goto, $"target job {afterInterrupt?.def.defName ?? "none"}");

    await Expect("the mod puts the target back into the wait job", () => target.CurJob?.def == JobDefOf.Wait || target.CurJob?.def == JobDefOf.Wait_MaintainPosture, 10, () => null);
    var restored = target.CurJob;
    Check("the restored wait faces the recruiter", restored?.targetA.Thing == recruiter, $"target job {restored?.def.defName ?? "none"} targetA {restored?.targetA.Thing?.LabelShort ?? "none"}");

    Phase("assert: the target stays in place for the rest of the wait");
    var stillInTalk = true;
    var maxDrift = 0f;
    var ticksChecked = 0;
    while (recruiter.CurJob?.def == WeAreUnited.Definitions.AskPawnToUnite && ticksChecked < 400)
    {
        await Advance(10);
        ticksChecked += 10;
        var drift = target.Position.DistanceTo(heldAt);
        maxDrift = Math.Max(maxDrift, drift);
        if (drift > 1.5f)
        {
            stillInTalk = false;
            break;
        }
    }

    Print($"    watched {ticksChecked} ticks, max drift {maxDrift} cells, target at {target.Position}, held at {heldAt}");
    Check("the target never moved more than 1.5 cells from the conversation spot", stillInTalk, $"max drift {maxDrift}, target job {target.CurJob?.def.defName ?? "none"}");
    Check("the conversation went on to the end (job over)", recruiter.CurJob?.def != WeAreUnited.Definitions.AskPawnToUnite, $"recruiter job {recruiter.CurJob?.def.defName ?? "none"}");

    Phase("control: the same order after the job is obeyed");
    var gotoAfter = JobMaker.MakeJob(JobDefOf.Goto, farCell);
    var startedAt = target.Position;
    target.jobs.StartJob(gotoAfter, JobCondition.InterruptForced);
    await Advance(5);
    var followingOrder = target.CurJob?.def == JobDefOf.Goto;
    Check("control: after the conversation the target keeps the Goto job", followingOrder, $"target job {target.CurJob?.def.defName ?? "none"}");
    await Advance(60);
    var moved = target.Position.DistanceTo(startedAt);
    Check("control: after the conversation the target walks away", moved >= 2f, $"moved {moved} cells in 65 ticks, from {startedAt} to {target.Position}");
});
