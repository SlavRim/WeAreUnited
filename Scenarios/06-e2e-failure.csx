// =====================================================================================================
// Scenario 06: the whole job, failure path (the real player path, with the chance forced to 0%).
//
// Capability under test
//   A declined attempt: the recruiter still walks and talks for 5 seconds, then the target declines: nobody is
//   recruited, a "declined" message and mote with the chance are shown and the cooldown is set, so the next attempt
//   says "Tried too recently".
//   Where: src/JobDriver_AskToUnite.cs (TryRecruit -> NotifyFailed, SetLastInteractTime), .Notifications.cs, JobValidator.AttemptedRecently.
//
// Arrange : stage cleared; a colonist recruiter with social 20; a faction-less, unrelated, recruitable target 6 cells away;
//           all three multipliers 0, so Factor is exactly 0 (Rand.Chance(0) is always false).
// Act     : choose the option and run the ticks until the job ends.
// Assert  : the target stays faction-less, PrisonersRecruited unchanged, no RecruitedMe memory, the failure message and mote
//           (with "0%") exist and the success ones do not, the cooldown is set, and validating the same pair now rejects with
//           the "Tried too recently" text.
// Control : the same pair was accepted before the attempt; the success message for this pawn is absent (05 is its twin).
//
// Game: RimWorld 1.7.5041 rev1065, save: quicktest colony. Budget: 1200 ticks (walk ~90 + wait 300). Last run (all checks passed): 300 of 1200 ticks used, 0.5 s.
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

return await RunScenario("06 end to end: failure", 1200, async () =>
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
    SetNumber(settings.SkillMultiplier, 0f);
    SetNumber(settings.RelationsMultiplier, 0f);
    SetNumber(settings.OpinionMultiplier, 0f);

    var recruiter = MakeColonist(center + new IntVec3(-3, 0, 0), 20);
    var target = MakeOther(center + new IntVec3(3, 0, 0), null);

    var driverForFactor = new WeAreUnited.JobDriver_AskToUnite();
    driverForFactor.pawn = recruiter;
    driverForFactor.job = JobMaker.MakeJob(WeAreUnited.Definitions.AskPawnToUnite, target);
    var factor = driverForFactor.Factor;
    Check("arrange: the chance is exactly 0%", factor == 0f, $"expected 0, observed {factor}");

    var recruitedBefore = recruiter.records.GetAsInt(RecordDefOf.PrisonersRecruited);
    var acceptedBefore = ValidatorAccepts(recruiter, target);
    Check("control: the pair is valid before the attempt", acceptedBefore, $"accepted {acceptedBefore}");
    Check("arrange: the target is faction-less and never asked", target.Faction == null && target.mindState.lastAssignedInteractTime < 0, $"faction {target.Faction?.def.defName ?? "none"}, lastAssignedInteractTime {target.mindState.lastAssignedInteractTime}");

    var option = WeAreUnited.UniteComp.GetMenuOption(recruiter, target);
    Check("arrange: an enabled option exists for the pair", option != null && !option.Disabled, $"option {option?.Label ?? "null"}");

    Phase("act");
    option.Chosen(true, null);
    var ordered = recruiter.CurJob;
    Check("act: the recruiter got the AskPawnToUnite job", ordered?.def == WeAreUnited.Definitions.AskPawnToUnite, $"job {ordered?.def.defName ?? "none"}");
    var tickAtOrder = Find.TickManager.TicksGame;
    await Expect("the job ends", () => recruiter.CurJob?.def != WeAreUnited.Definitions.AskPawnToUnite, 900, () => null);
    var tickAtEnd = Find.TickManager.TicksGame;
    Print($"    job lasted {tickAtEnd - tickAtOrder} ticks (order {tickAtOrder}, end {tickAtEnd})");

    Phase("assert");
    Check("the target was not recruited", target.Faction == null, $"faction {target.Faction?.def.defName ?? "none"}");
    var recruitedAfter = recruiter.records.GetAsInt(RecordDefOf.PrisonersRecruited);
    Check("PrisonersRecruited is unchanged", recruitedAfter == recruitedBefore, $"before {recruitedBefore}, after {recruitedAfter}");
    var memory = target.needs.mood.thoughts.memories.GetFirstMemoryOfDef(ThoughtDefOf.RecruitedMe);
    Check("no 'recruited me' memory", memory == null, $"memory {(memory == null ? "none" : memory.def.defName)}");

    var expectedFail = "WeAreUnited_FailedMessage".Translate(target.LabelShort).ToString();
    var unexpectedSuccess = "WeAreUnited_SucceededMessage".Translate(target.LabelShort).ToString();
    Check("the declined message was shown", MessageShown(expectedFail), $"expected message '{expectedFail}'");
    Check("control: the success message was not shown", !MessageShown(unexpectedSuccess), $"unexpected message '{unexpectedSuccess}'");
    var expectedMote = "WeAreUnited_FailedMote".Translate(0f.ToStringPercent()).ToString();
    var motes = map.listerThings.ThingsOfDef(ThingDefOf.Mote_Text).OfType<MoteText>().Select(m => m.text).ToList();
    Check("the declined mote with the chance was thrown", motes.Contains(expectedMote), $"expected mote '{expectedMote}', observed motes [{string.Join(" | ", motes)}]");

    Check("the cooldown was set even though the attempt failed", target.mindState.lastAssignedInteractTime >= tickAtOrder, $"lastAssignedInteractTime {target.mindState.lastAssignedInteractTime}, order at {tickAtOrder}");
    JobFailReason.Clear();
    var acceptedAfter = ValidatorAccepts(recruiter, target);
    var reason = JobFailReason.HaveReason ? JobFailReason.Reason : null;
    var expectedReason = "WeAreUnited_TooRecently".Translate().ToString();
    Check("a new attempt is rejected with 'Tried too recently'", !acceptedAfter && reason == expectedReason, $"expected rejected with '{expectedReason}', observed accepted={acceptedAfter}, reason '{reason ?? "(none)"}'");
    var optionAfter = WeAreUnited.UniteComp.GetMenuOption(recruiter, target);
    Check("the menu now shows the disabled option with that reason", optionAfter != null && optionAfter.Disabled && optionAfter.Label.Contains(expectedReason), $"option {optionAfter?.Label ?? "null"}, disabled {optionAfter?.Disabled}");
});
