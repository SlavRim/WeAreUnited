// =====================================================================================================
// Scenario 03: the chance of success (JobDriver_AskToUnite.Factor).
//
// Capability under test
//   Factor = RelationsFactor + OpinionFactor + SkillFactor, each with its own multiplier setting, as the README says:
//     relation importance / most important relation (Spouse) * RelationsMultiplier (default 0.25),
//     opinion of the target about the recruiter / 100 * OpinionMultiplier (default 0.5),
//     recruiter's social skill / 20 * SkillMultiplier (default 0.5).
//   Where: src/JobDriver_AskToUnite.Factor.cs; settings in src/ModSettings.cs.
//
// Arrange : stage cleared, a colonist recruiter and faction-less targets of our own, a driver instance built for the
//           job (no job is run; this scenario only reads the numbers).
// Act     : change one input at a time (skill level, opinion memory, relation) with the other multipliers at 1 or 0.
// Assert  : each factor equals the value computed here from the game's data (defs, skill level, OpinionOf), the
//           multipliers scale it, and Factor is the sum; with default settings the README proportions hold.
// Control : an unrelated pawn has relation factor 0; a multiplier of 0 removes a term; a weaker relation (Child) gives
//           less than a Spouse; a negative memory lowers the opinion factor.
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

WeAreUnited.JobDriver_AskToUnite MakeDriver(Pawn recruiter, Pawn target)
{
    var job = JobMaker.MakeJob(WeAreUnited.Definitions.AskPawnToUnite, target);
    var driver = new WeAreUnited.JobDriver_AskToUnite();
    driver.pawn = recruiter;
    driver.job = job;
    return driver;
}

bool Near(float a, float b)
{
    return Math.Abs(a - b) < 0.0001f;
}

string Factors(WeAreUnited.JobDriver_AskToUnite driver, Pawn recruiter, Pawn target)
{
    var relations = string.Join("+", target.GetRelations(recruiter).Select(r => r.defName + ":" + r.importance));
    var opinion = target.relations.OpinionOf(recruiter);
    var social = recruiter.skills.GetSkill(SkillDefOf.Social).Level;
    return $"relations [{relations}] opinion {opinion} social {social} | multipliers rel {driver.RelationsMultiplier}, op {driver.OpinionMultiplier}, skill {driver.SkillMultiplier} | RelationsFactor {driver.RelationsFactor}, OpinionFactor {driver.OpinionFactor}, SkillFactor {driver.SkillFactor}, Factor {driver.Factor}";
}

return await RunScenario("03 chance factor", 10, async () =>
{
    Phase("arrange");
    var map = Find.CurrentMap;
    var anchor = map.Center;
    var area = PrepareStage(anchor, 8);
    var center = area.CenterCell;
    var settings = WeAreUnited.Mod.Instance.Settings;

    var recruiter = MakeColonist(center, 0);
    var stranger = MakeOther(center + new IntVec3(3, 0, 0), null);
    var spouse = MakeOther(center + new IntVec3(-3, 0, 0), null);
    var child = MakeOther(center + new IntVec3(0, 0, 3), null);
    recruiter.relations.AddDirectRelation(PawnRelationDefOf.Spouse, spouse);
    recruiter.relations.AddDirectRelation(PawnRelationDefOf.Parent, child);

    var strangerRelated = recruiter.relations.RelatedPawns.Contains(stranger);
    var spouseRelated = recruiter.relations.DirectRelationExists(PawnRelationDefOf.Spouse, spouse);
    var childRelated = recruiter.relations.DirectRelationExists(PawnRelationDefOf.Parent, child);
    Check("arrange: stranger is unrelated, spouse and 'child' (recruiter's Parent relation) are related", !strangerRelated && spouseRelated && childRelated, $"stranger related {strangerRelated}, spouse {spouseRelated}, parent relation {childRelated}");

    var mostImportant = DefDatabase<PawnRelationDef>.AllDefs.Max(def => def.importance);
    var spouseImportance = PawnRelationDefOf.Spouse.importance;
    Check("arrange: Spouse is among the most important relations (README: 'Spouse is the most important')", spouseImportance == mostImportant, $"Spouse {spouseImportance}, max {mostImportant}");
    Check("arrange: the mod's MaxImportance equals that maximum", Near(WeAreUnited.JobDriver_AskToUnite.MaxImportance, mostImportant), $"expected {mostImportant}, observed {WeAreUnited.JobDriver_AskToUnite.MaxImportance}");
    Check("arrange: the mod's defaults are MaxOpinion 100 and MaxSkillLevel 20", WeAreUnited.JobDriver_AskToUnite.MaxOpinion == 100f && WeAreUnited.JobDriver_AskToUnite.MaxSkillLevel == 20f, $"MaxOpinion {WeAreUnited.JobDriver_AskToUnite.MaxOpinion}, MaxSkillLevel {WeAreUnited.JobDriver_AskToUnite.MaxSkillLevel}");

    var strangerDriver = MakeDriver(recruiter, stranger);
    var spouseDriver = MakeDriver(recruiter, spouse);
    var childDriver = MakeDriver(recruiter, child);

    Phase("act and assert: skill term (multipliers 1/1/1)");
    SetNumber(settings.RelationsMultiplier, 1f);
    SetNumber(settings.SkillMultiplier, 1f);
    SetNumber(settings.OpinionMultiplier, 1f);
    var skill = recruiter.skills.GetSkill(SkillDefOf.Social);

    skill.Level = 0;
    var skillAt0 = strangerDriver.SkillFactor;
    Check("skill 0 gives 0", Near(skillAt0, 0f), $"expected 0, observed {skillAt0}. {Factors(strangerDriver, recruiter, stranger)}");
    skill.Level = 10;
    var skillAt10 = strangerDriver.SkillFactor;
    Check("skill 10 gives 0.5", Near(skillAt10, 0.5f), $"expected 0.5, observed {skillAt10}. {Factors(strangerDriver, recruiter, stranger)}");
    skill.Level = 20;
    var skillAt20 = strangerDriver.SkillFactor;
    Check("skill 20 gives 1", Near(skillAt20, 1f), $"expected 1, observed {skillAt20}. {Factors(strangerDriver, recruiter, stranger)}");

    SetNumber(settings.SkillMultiplier, 0.5f);
    var skillHalf = strangerDriver.SkillFactor;
    Check("skill 20 with SkillMultiplier 0.5 gives 0.5", Near(skillHalf, 0.5f), $"expected 0.5, observed {skillHalf}");
    SetNumber(settings.SkillMultiplier, 0f);
    var skillZero = strangerDriver.SkillFactor;
    Check("control: SkillMultiplier 0 removes the term", Near(skillZero, 0f), $"expected 0, observed {skillZero}");
    SetNumber(settings.SkillMultiplier, 1f);

    Phase("act and assert: opinion term");
    skill.Level = 0;
    var opinionBefore = stranger.relations.OpinionOf(recruiter);
    var opinionFactorBefore = strangerDriver.OpinionFactor;
    Check("opinion factor is opinion/100 * multiplier", Near(opinionFactorBefore, opinionBefore / 100f), $"expected {opinionBefore / 100f}, observed {opinionFactorBefore}. {Factors(strangerDriver, recruiter, stranger)}");

    var kindWords = DefDatabase<ThoughtDef>.GetNamed("KindWords");
    stranger.needs.mood.thoughts.memories.TryGainMemory(kindWords, recruiter);
    var opinionAfter = stranger.relations.OpinionOf(recruiter);
    var opinionFactorAfter = strangerDriver.OpinionFactor;
    Check("arrange: a 'kind words' memory raised the stranger's opinion", opinionAfter > opinionBefore, $"opinion before {opinionBefore}, after {opinionAfter}");
    Check("opinion factor follows the opinion", Near(opinionFactorAfter, opinionAfter / 100f) && opinionFactorAfter > opinionFactorBefore, $"expected {opinionAfter / 100f} (> {opinionFactorBefore}), observed {opinionFactorAfter}");

    var insulted = DefDatabase<ThoughtDef>.GetNamedSilentFail("Insulted");
    if (insulted != null)
    {
        var insultTarget = MakeOther(center + new IntVec3(4, 0, 4), null);
        var insultDriver = MakeDriver(recruiter, insultTarget);
        var insultBefore = insultDriver.OpinionFactor;
        insultTarget.needs.mood.thoughts.memories.TryGainMemory(insulted, recruiter);
        var insultAfter = insultDriver.OpinionFactor;
        Check("control: an 'insulted' memory lowers the opinion factor", insultAfter < insultBefore, $"before {insultBefore}, after {insultAfter}");
    }
    else
    {
        Print("    UNVERIFIED: no 'Insulted' thought def, the negative opinion control was skipped");
    }

    SetNumber(settings.OpinionMultiplier, 0f);
    var opinionZero = strangerDriver.OpinionFactor;
    Check("control: OpinionMultiplier 0 removes the term", Near(opinionZero, 0f), $"expected 0, observed {opinionZero}");
    SetNumber(settings.OpinionMultiplier, 1f);

    Phase("act and assert: relations term");
    var strangerRelation = strangerDriver.RelationsFactor;
    Check("control: an unrelated pawn has relation factor 0", Near(strangerRelation, 0f), $"expected 0, observed {strangerRelation}. {Factors(strangerDriver, recruiter, stranger)}");

    var spouseRelation = spouseDriver.RelationsFactor;
    var expectedSpouse = spouseImportance / (float)mostImportant;
    Check("a spouse gives importance/max = 1 with multiplier 1", Near(spouseRelation, expectedSpouse) && Near(spouseRelation, 1f), $"expected {expectedSpouse}, observed {spouseRelation}. {Factors(spouseDriver, recruiter, spouse)}");

    var childRelation = childDriver.RelationsFactor;
    var childRelationDefs = child.GetRelations(recruiter).ToList();
    var expectedChild = childRelationDefs.Sum(def => def.importance / (float)mostImportant);
    Check("a child gives the importance of its own relation and less than a spouse", Near(childRelation, expectedChild) && childRelation < spouseRelation && childRelation > 0f, $"expected {expectedChild} (relations {string.Join(",", childRelationDefs.Select(d => d.defName))}), observed {childRelation}, spouse {spouseRelation}");

    SetNumber(settings.RelationsMultiplier, 0.25f);
    var spouseQuarter = spouseDriver.RelationsFactor;
    Check("a spouse with RelationsMultiplier 0.25 gives 0.25", Near(spouseQuarter, 0.25f), $"expected 0.25, observed {spouseQuarter}");
    SetNumber(settings.RelationsMultiplier, 0f);
    var spouseZero = spouseDriver.RelationsFactor;
    Check("control: RelationsMultiplier 0 removes the term", Near(spouseZero, 0f), $"expected 0, observed {spouseZero}");

    Phase("act and assert: the sum with the documented default multipliers");
    SetNumber(settings.RelationsMultiplier, 0.25f);
    SetNumber(settings.SkillMultiplier, 0.5f);
    SetNumber(settings.OpinionMultiplier, 0.5f);
    skill.Level = 20;
    var spouseOpinion = spouse.relations.OpinionOf(recruiter);
    var expectedSum = (spouseImportance / (float)mostImportant) * 0.25f + (spouseOpinion / 100f) * 0.5f + (20f / 20f) * 0.5f;
    var observedSum = spouseDriver.Factor;
    Check("Factor = 25% relation + 50% opinion + 50% skill for a spouse, social 20", Near(observedSum, expectedSum), $"expected {expectedSum}, observed {observedSum}. {Factors(spouseDriver, recruiter, spouse)}");

    skill.Level = 0;
    var strangerOpinion = stranger.relations.OpinionOf(recruiter);
    var expectedStranger = (strangerOpinion / 100f) * 0.5f;
    var observedStranger = strangerDriver.Factor;
    Check("control: Factor for an unrelated pawn with social 0 is only the opinion part", Near(observedStranger, expectedStranger), $"expected {expectedStranger}, observed {observedStranger}. {Factors(strangerDriver, recruiter, stranger)}");

    Check("control: the spouse has a higher chance than the stranger at the same skill", spouseDriver.Factor > strangerDriver.Factor, $"spouse {spouseDriver.Factor}, stranger {strangerDriver.Factor}");

    await Task.CompletedTask;
});
