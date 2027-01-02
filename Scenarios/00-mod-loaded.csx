// =====================================================================================================
// Scenario 00: the mod is loaded and wired up.
//
// Capability under test
//   The mod loads, its defs and comps exist and its Harmony instance is set up.
//   Where: Assets/Defs/Jobs.xml (JobDef AskPawnToUnite -> JobDriver_AskToUnite),
//          Assets/Patches/PawnPatch.xml (adds UniteComp_Properties to BasePawn -> every pawn gets UniteComp),
//          src/Mod.cs, src/HarmonyPatcher.cs, src/Definitions.cs.
//
// Arrange : clear the stage, spawn a colonist (humanlike) and a muffalo (animal) of our own.
// Act     : none, this only reads the loaded state (0 ticks).
// Assert  : mod active, Mod.Instance and settings exist, the job def has the driver class and is the
//           [DefOf] field, the Harmony id is the package id, the comp properties are on the humanlike and the
//           animal def, and the comp is on the spawned pawns.
//           On 1.7 the mod has no attribute patches (FloatMenuPatch is compiled only before 1.6), so
//           the Harmony instance must have none.
// Control : a thing def that is not a pawn (Steel) has no UniteComp_Properties; the loaded dll is not
//           older than the newest source file.
//
// Game: RimWorld 1.7.5041 rev1065, save: quicktest colony. Budget: 0 ticks (allowed 10). Last run (all checks passed): 0 of 10 ticks used, 0.6 s.
// =====================================================================================================

Pawn MakeColonist(IntVec3 cell)
{
    var map = Find.CurrentMap;
    var colonist = PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist, Faction.OfPlayer);
    GenSpawn.Spawn(colonist, cell, map);
    OnCleanup("discard " + colonist.LabelShort, () => Discard(colonist));
    return colonist;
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

return await RunScenario("00 mod loaded", 10, async () =>
{
    Phase("arrange");
    var map = Find.CurrentMap;
    var anchor = map.Center;
    var area = PrepareStage(anchor, 6);
    var colonist = MakeColonist(area.CenterCell);
    var animal = PawnGenerator.GeneratePawn(PawnKindDefOf.Muffalo, Faction.OfPlayer);
    GenSpawn.Spawn(animal, area.CenterCell + new IntVec3(2, 0, 0), map);
    OnCleanup("discard animal", () => Discard(animal));

    Check("arrange: colonist is spawned and humanlike", colonist.Spawned && colonist.RaceProps.Humanlike, $"spawned {colonist.Spawned}, humanlike {colonist.RaceProps.Humanlike}");
    Check("arrange: animal is spawned and not humanlike", animal.Spawned && !animal.RaceProps.Humanlike, $"spawned {animal.Spawned}, humanlike {animal.RaceProps.Humanlike}");

    Phase("assert");
    var uniteMod = WeAreUnited.Mod.Instance;
    var packageId = "Sl4vP0weR.WeAreUnited";
    var active = ModsConfig.IsActive(packageId);
    Check("mod is in the running mod list", active, $"expected {packageId} active, observed {active}");
    Check("Mod.Instance exists", uniteMod != null, $"expected an instance, observed {(uniteMod == null ? "null" : "set")}");
    Check("settings exist", uniteMod?.Settings != null, $"expected settings, observed {(uniteMod?.Settings == null ? "null" : "set")}");

    var settingsCategory = uniteMod.SettingsCategory();
    Check("settings category name", settingsCategory == "We Are United", $"expected 'We Are United', observed '{settingsCategory}'");

    var jobDef = DefDatabase<JobDef>.GetNamedSilentFail("AskPawnToUnite");
    Check("JobDef AskPawnToUnite exists", jobDef != null, $"expected the def, observed {(jobDef == null ? "null" : "found")}");
    var driverClass = jobDef?.driverClass;
    Check("job def uses JobDriver_AskToUnite", driverClass == typeof(WeAreUnited.JobDriver_AskToUnite), $"expected JobDriver_AskToUnite, observed {driverClass?.FullName ?? "null"}");
    Check("[DefOf] field is filled with that def", object.ReferenceEquals(WeAreUnited.Definitions.AskPawnToUnite, jobDef), $"expected the same def, observed {WeAreUnited.Definitions.AskPawnToUnite?.defName ?? "null"}");

    var harmonyId = WeAreUnited.HarmonyPatcher.Harmony.Id;
    Check("Harmony instance id is the package id", harmonyId == packageId, $"expected {packageId}, observed {harmonyId}");
    var patched = WeAreUnited.HarmonyPatcher.Harmony.GetPatchedMethods().ToList();
    var patchedNames = string.Join(", ", patched.Select(m => m.DeclaringType?.Name + "." + m.Name));
    Check("no attribute patches on 1.7 (FloatMenuPatch is 1.3 to 1.5 only)", patched.Count == 0, $"expected 0 patched methods, observed {patched.Count}: {patchedNames}");

    var humanProps = ThingDefOf.Human.GetCompProperties<WeAreUnited.UniteComp_Properties>();
    var animalProps = animal.def.GetCompProperties<WeAreUnited.UniteComp_Properties>();
    var steelProps = ThingDefOf.Steel.GetCompProperties<WeAreUnited.UniteComp_Properties>();
    Check("Human def has UniteComp_Properties", humanProps != null, $"expected properties, observed {(humanProps == null ? "null" : "set")}");
    Check("Muffalo def has UniteComp_Properties (patch is on BasePawn)", animalProps != null, $"expected properties, observed {(animalProps == null ? "null" : "set")}");
    Check("control: Steel def has no UniteComp_Properties", steelProps == null, $"expected null, observed {(steelProps == null ? "null" : "set")}");
    Check("properties use UniteComp as compClass", humanProps?.compClass == typeof(WeAreUnited.UniteComp), $"expected UniteComp, observed {humanProps?.compClass?.Name ?? "null"}");

    var colonistComp = colonist.GetComp<WeAreUnited.UniteComp>();
    var animalComp = animal.GetComp<WeAreUnited.UniteComp>();
    Check("spawned colonist has UniteComp", colonistComp != null, $"expected a comp, observed {(colonistComp == null ? "null" : "set")}");
    Check("spawned animal has UniteComp", animalComp != null, $"expected a comp, observed {(animalComp == null ? "null" : "set")}");

    var animalOption = WeAreUnited.UniteComp.GetMenuOption(colonist, animal);
    Check("control: no menu option for an animal", animalOption == null, $"expected null, observed {animalOption?.Label ?? "null"}");

    var assemblyPath = typeof(WeAreUnited.Mod).Assembly.Location;
    var assemblyTime = File.GetLastWriteTimeUtc(assemblyPath);
    var sourceFolder = new DirectoryInfo(@"E:\dev\WeAreUnited\src");
    var sourceExists = sourceFolder.Exists;
    Check("arrange: source folder is readable from the game", sourceExists, $"expected {sourceFolder.FullName} to exist");
    if (sourceExists)
    {
        var newestSource = sourceFolder.GetFiles("*.cs", SearchOption.AllDirectories)
            .Where(file => !file.FullName.Contains(@"\obj\") && !file.FullName.Contains(@"\bin\"))
            .OrderByDescending(file => file.LastWriteTimeUtc)
            .First();
        Check("loaded dll is not older than the newest source file", assemblyTime >= newestSource.LastWriteTimeUtc, $"dll {assemblyTime:o} ({assemblyPath}); newest source {newestSource.LastWriteTimeUtc:o} ({newestSource.Name})");
    }

    await Task.CompletedTask;
});
