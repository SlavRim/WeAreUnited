// =====================================================================================================
// Scenario 04: the right-click option ("Ask to unite" / "Ask to reunite").
//
// Capability under test
//   UniteComp.GetMenuOption (label by relation, disabled option with the fail reason, no option without a reason,
//   the action orders the AskPawnToUnite job) and the real float menu pipeline on 1.6+
//   (UniteComp.CompFloatMenuOptions reached through FloatMenuMakerMap.GetOptions).
//   Where: src/UniteComp.cs, Assets/Languages/*/Keyed (WeAreUnited_FloatMenu, WeAreUnited_FloatMenu_NotRelated,
//          WeAreUnited_Verb), the vanilla CannotGenericWork / IncapableOfCapacity strings.
//
// Arrange : stage cleared; a colonist recruiter (drafted: no, idle, social 10); a related faction-less target, an
//           unrelated faction-less target, a target that cannot talk, a hostile related pirate, an animal and a colonist.
// Act     : GetMenuOption for each target; run the enabled option; ask the real float menu for the options at the
//           target's draw position.
// Assert  : label text by relation; the disabled option's text contains the reason and the name and choosing it
//           starts no job; no option (null) for the pirate, the animal and the colonist; choosing the enabled option
//           gives the recruiter the AskPawnToUnite job targeting the pawn; the real float menu has exactly one option
//           with the expected label.
// Control : the same recruiter and the invalid targets in the real float menu do not get the option; a stale fail
//           reason from an earlier call does not leak into the next option.
//
// Game: RimWorld 1.7.5041 rev1065, save: quicktest colony. Budget: 0 ticks (allowed 10). Last run (all checks passed): 0 of 20 ticks used, 0.5 s.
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

string Describe(FloatMenuOption option)
{
    if (option == null)
    {
        return "null";
    }

    return $"'{option.Label}' disabled={option.Disabled}";
}

return await RunScenario("04 menu options", 20, async () =>
{
    Phase("arrange");
    var map = Find.CurrentMap;
    var anchor = map.Center;
    var area = PrepareStage(anchor, 12);
    var center = area.CenterCell;
    var unfoggedCells = area.Cells.Count(cell => !cell.Fogged(map));
    Check("arrange: the whole stage is unfogged", unfoggedCells == area.Cells.Count(), $"expected {area.Cells.Count()} unfogged cells, observed {unfoggedCells}");

    var recruiter = MakeColonist(center, 10);
    var related = MakeOther(center + new IntVec3(4, 0, 0), null);
    var unrelated = MakeOther(center + new IntVec3(-4, 0, 0), null);
    var mute = MakeOther(center + new IntVec3(0, 0, 4), null);
    var pirateFaction = Find.FactionManager.AllFactionsVisible.First(f => !f.IsPlayer && f.def.humanlikeFaction && f.HostileTo(Faction.OfPlayer) && f.def.basicMemberKind != null);
    var pirate = MakeOther(center + new IntVec3(0, 0, -4), pirateFaction);
    var animal = PawnGenerator.GeneratePawn(PawnKindDefOf.Muffalo, null);
    GenSpawn.Spawn(animal, center + new IntVec3(8, 0, 0), map);
    OnCleanup("discard animal", () => Discard(animal));
    var otherColonist = MakeColonist(center + new IntVec3(-8, 0, 0), 5);

    recruiter.relations.AddDirectRelation(PawnRelationDefOf.Spouse, related);
    recruiter.relations.AddDirectRelation(PawnRelationDefOf.Spouse, pirate);
    var jaw = mute.RaceProps.body.GetPartsWithDef(DefDatabase<BodyPartDef>.GetNamed("Jaw")).First();
    mute.health.AddHediff(HediffMaker.MakeHediff(HediffDefOf.MissingBodyPart, mute, jaw), jaw);

    Check("arrange: recruiter is idle and not drafted", !recruiter.Drafted && recruiter.CurJob?.def != WeAreUnited.Definitions.AskPawnToUnite, $"drafted {recruiter.Drafted}, job {recruiter.CurJob?.def.defName ?? "none"}");
    Check("arrange: related target is the recruiter's spouse, unrelated one is not", recruiter.relations.RelatedPawns.Contains(related) && !recruiter.relations.RelatedPawns.Contains(unrelated), $"related {recruiter.relations.RelatedPawns.Contains(related)}, unrelated {recruiter.relations.RelatedPawns.Contains(unrelated)}");
    Check("arrange: the mute target cannot talk", !mute.health.capacities.CapableOf(PawnCapacityDefOf.Talking), $"talking level {mute.health.capacities.GetLevel(PawnCapacityDefOf.Talking)}");
    Check("arrange: the pirate is hostile to the recruiter", pirate.HostileTo(recruiter), $"hostile {pirate.HostileTo(recruiter)}");

    Phase("act and assert: GetMenuOption");
    var relatedOption = WeAreUnited.UniteComp.GetMenuOption(recruiter, related);
    var relatedExpected = "WeAreUnited_FloatMenu".Translate(related.LabelShort).ToString();
    Check("related target: enabled option with the 'reunite' text", relatedOption != null && !relatedOption.Disabled && relatedOption.Label == relatedExpected, $"expected enabled '{relatedExpected}', observed {Describe(relatedOption)}");

    var unrelatedOption = WeAreUnited.UniteComp.GetMenuOption(recruiter, unrelated);
    var unrelatedExpected = "WeAreUnited_FloatMenu_NotRelated".Translate(unrelated.LabelShort).ToString();
    Check("unrelated target: enabled option with the 'unite' text", unrelatedOption != null && !unrelatedOption.Disabled && unrelatedOption.Label == unrelatedExpected, $"expected enabled '{unrelatedExpected}', observed {Describe(unrelatedOption)}");
    Check("control: the two texts differ", relatedExpected != unrelatedExpected, $"related '{relatedExpected}', unrelated '{unrelatedExpected}'");

    var muteOption = WeAreUnited.UniteComp.GetMenuOption(recruiter, mute);
    var muteReason = "IncapableOfCapacity".Translate(PawnCapacityDefOf.Talking.label, mute.Named("PAWN")).ToString();
    var muteLabelOk = muteOption != null && muteOption.Disabled && muteOption.Label.Contains(muteReason) && muteOption.Label.Contains(mute.LabelShort);
    Check("target who cannot talk: disabled option that names the target and the reason", muteLabelOk, $"expected disabled, containing '{muteReason}' and '{mute.LabelShort}'; observed {Describe(muteOption)}");

    var staleOption = WeAreUnited.UniteComp.GetMenuOption(recruiter, unrelated);
    Check("control: the reason of the previous call does not leak into the next option", staleOption != null && !staleOption.Disabled && !staleOption.Label.Contains(muteReason), $"observed {Describe(staleOption)}");

    var pirateOption = WeAreUnited.UniteComp.GetMenuOption(recruiter, pirate);
    Check("hostile related pirate: no option (rejected without a reason)", pirateOption == null, $"expected null, observed {Describe(pirateOption)}");
    var animalOption = WeAreUnited.UniteComp.GetMenuOption(recruiter, animal);
    Check("animal: no option", animalOption == null, $"expected null, observed {Describe(animalOption)}");
    var colonistOption = WeAreUnited.UniteComp.GetMenuOption(recruiter, otherColonist);
    Check("other colonist: no option", colonistOption == null, $"expected null, observed {Describe(colonistOption)}");
    var nullOption = WeAreUnited.UniteComp.GetMenuOption(null, related);
    Check("null recruiter: no option and no exception", nullOption == null, $"expected null, observed {Describe(nullOption)}");

    Phase("act and assert: choosing options");
    muteOption.Chosen(true, null);
    var jobAfterDisabled = recruiter.CurJob;
    Check("choosing the disabled option starts no job", jobAfterDisabled?.def != WeAreUnited.Definitions.AskPawnToUnite, $"recruiter job {jobAfterDisabled?.def.defName ?? "none"}");

    relatedOption.Chosen(true, null);
    var jobAfterEnabled = recruiter.CurJob;
    var jobTarget = jobAfterEnabled?.targetA.Thing;
    Check("choosing the enabled option gives the recruiter the AskPawnToUnite job for that pawn", jobAfterEnabled?.def == WeAreUnited.Definitions.AskPawnToUnite && jobTarget == related, $"expected {WeAreUnited.Definitions.AskPawnToUnite.defName} -> {related.LabelShort}; observed {jobAfterEnabled?.def.defName ?? "none"} -> {jobTarget?.LabelShort ?? "none"}");
    recruiter.jobs.EndCurrentJob(JobCondition.InterruptForced);
    var jobAfterEnd = recruiter.CurJob;
    Check("arrange: the ordered job is ended again", jobAfterEnd?.def != WeAreUnited.Definitions.AskPawnToUnite, $"recruiter job {jobAfterEnd?.def.defName ?? "none"}");

    Phase("act and assert: the real float menu");
    List<FloatMenuOption> MenuAt(Pawn clicked)
    {
        var context = (FloatMenuContext)null;
        var options = FloatMenuMakerMap.GetOptions(new List<Pawn> { recruiter }, clicked.DrawPos, out context);
        Print($"    float menu at {clicked.LabelShort}: {options.Count} option(s): {string.Join(" | ", options.Select(o => o.Label))}");
        return options;
    }

    var relatedMenu = MenuAt(related);
    var relatedMatches = relatedMenu.Count(option => option.Label == relatedExpected);
    Check("real float menu on the spouse has exactly one 'reunite' option", relatedMatches == 1, $"expected 1 option '{relatedExpected}', observed {relatedMatches} among {relatedMenu.Count}");

    var unrelatedMenu = MenuAt(unrelated);
    var unrelatedMatches = unrelatedMenu.Count(option => option.Label == unrelatedExpected);
    Check("real float menu on the unrelated pawn has exactly one 'unite' option", unrelatedMatches == 1, $"expected 1 option '{unrelatedExpected}', observed {unrelatedMatches} among {unrelatedMenu.Count}");

    var muteMenu = MenuAt(mute);
    var muteMatches = muteMenu.Count(option => option.Disabled && option.Label.Contains(muteReason));
    Check("real float menu on the mute pawn has the disabled option with the reason", muteMatches == 1, $"expected 1 disabled option with '{muteReason}', observed {muteMatches} among {muteMenu.Count}");

    var pirateMenu = MenuAt(pirate);
    var pirateMatches = pirateMenu.Count(option => option.Label.Contains("WeAreUnited") || option.Label == relatedExpected || option.Label == unrelatedExpected);
    Check("control: real float menu on the pirate has no unite option", pirateMatches == 0, $"expected 0, observed {pirateMatches} among {pirateMenu.Count}");

    var colonistMenu = MenuAt(otherColonist);
    var colonistMatches = colonistMenu.Count(option => option.Label == relatedExpected || option.Label == unrelatedExpected);
    Check("control: real float menu on another colonist has no unite option", colonistMatches == 0, $"expected 0, observed {colonistMatches} among {colonistMenu.Count}");

    await Task.CompletedTask;
});
