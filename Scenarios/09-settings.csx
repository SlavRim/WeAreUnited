// =====================================================================================================
// Scenario 09: the mod settings (defaults, Reset, save/load round trip).
//
// Capability under test
//   The seven settings the README and the settings window expose: ValidateCapability, AllowNotRelated, AllowLoyal,
//   MinDistanceFromEnemy, RelationsMultiplier, SkillMultiplier, OpinionMultiplier: their defaults, Reset() and that their values
//   are written to and read back from the settings file (ExposeData).
//   Where: src/ModSettings.cs, ModSettings.Element.cs, ModSettings.Toggle.cs, ModSettings.Numeric.cs.
//   Not covered here: drawing the settings window (Draw) needs a GUI frame.
//
// Arrange : fresh ModSettings instances of our own (the running mod's settings and the user's config file are not touched).
// Act     : set every value away from its default, write it with Scribe to a temporary file and read it back into another
//           instance; call Reset() on every element.
// Assert  : defaults are the documented ones; the loaded instance has every changed value; Reset() restores the defaults;
//           the element list has the 7 settings.
// Control : before the round trip the changed values differ from the defaults; the loaded instance starts from defaults, so a
//           value that was not written would read back as the default and fail.
//
// Game: RimWorld 1.7.5041 rev1065, save: quicktest colony. Budget: 0 ticks (allowed 10). Last run (all checks passed): 0 of 10 ticks used, 0.2 s.
// =====================================================================================================

WeAreUnited.ModSettings RoundTrip(WeAreUnited.ModSettings toSave, string path)
{
    Scribe.saver.InitSaving(path, "SettingsBlock");
    try
    {
        Scribe_Deep.Look(ref toSave, "ModSettings");
    }
    finally
    {
        Scribe.saver.FinalizeSaving();
    }

    WeAreUnited.ModSettings loaded = null;
    Scribe.loader.InitLoading(path);
    try
    {
        Scribe_Deep.Look(ref loaded, "ModSettings");
    }
    finally
    {
        Scribe.loader.FinalizeLoading();
    }

    return loaded;
}

string Values(WeAreUnited.ModSettings s)
{
    return $"ValidateCapability={s.ValidateCapability.Value}, AllowNotRelated={s.AllowNotRelated.Value}, AllowLoyal={s.AllowLoyal.Value}, MinDistanceFromEnemy={s.MinDistanceFromEnemy.Value}, RelationsMultiplier={s.RelationsMultiplier.Value}, SkillMultiplier={s.SkillMultiplier.Value}, OpinionMultiplier={s.OpinionMultiplier.Value}";
}

return await RunScenario("09 settings", 10, async () =>
{
    Phase("arrange");
    var fresh = new WeAreUnited.ModSettings();
    Print("    defaults: " + Values(fresh));

    Phase("assert: defaults");
    Check("ValidateCapability defaults to true", fresh.ValidateCapability.Value, Values(fresh));
    Check("AllowNotRelated defaults to true", fresh.AllowNotRelated.Value, Values(fresh));
    Check("AllowLoyal defaults to false", !fresh.AllowLoyal.Value, Values(fresh));
    Check("MinDistanceFromEnemy defaults to 40", fresh.MinDistanceFromEnemy.Value == 40f, Values(fresh));
    Check("RelationsMultiplier defaults to 0.25 (README: relations affect the chance by 25%)", fresh.RelationsMultiplier.Value == 0.25f, Values(fresh));
    Check("OpinionMultiplier defaults to 0.5 (README: opinion 50%)", fresh.OpinionMultiplier.Value == 0.5f, Values(fresh));
    Check("SkillMultiplier defaults to 0.5 (README: social skill 50%)", fresh.SkillMultiplier.Value == 0.5f, Values(fresh));
    Check("the settings list has the 7 elements", fresh.Elements.Count == 7, $"observed {fresh.Elements.Count}: {string.Join(", ", fresh.Elements.Select(e => e.GetType().Name))}");

    var running = WeAreUnited.Mod.Instance.Settings;
    Check("the running mod uses the same defaults (nobody changed them in this game)", running.MinDistanceFromEnemy.Value == 40f && running.RelationsMultiplier.Value == 0.25f && running.SkillMultiplier.Value == 0.5f && running.OpinionMultiplier.Value == 0.5f, Values(running));

    Phase("act: change every value, save and load");
    var changed = new WeAreUnited.ModSettings();
    changed.ValidateCapability.Value = false;
    changed.AllowNotRelated.Value = false;
    changed.AllowLoyal.Value = true;
    changed.MinDistanceFromEnemy.Value = 12.5f;
    changed.RelationsMultiplier.Value = 0.1f;
    changed.SkillMultiplier.Value = 0.2f;
    changed.OpinionMultiplier.Value = 0.3f;
    var differs = changed.ValidateCapability.Value != fresh.ValidateCapability.Value
        && changed.AllowNotRelated.Value != fresh.AllowNotRelated.Value
        && changed.AllowLoyal.Value != fresh.AllowLoyal.Value
        && changed.MinDistanceFromEnemy.Value != fresh.MinDistanceFromEnemy.Value
        && changed.RelationsMultiplier.Value != fresh.RelationsMultiplier.Value
        && changed.SkillMultiplier.Value != fresh.SkillMultiplier.Value
        && changed.OpinionMultiplier.Value != fresh.OpinionMultiplier.Value;
    Check("arrange: every changed value differs from its default", differs, $"changed: {Values(changed)}");

    var path = Path.Combine(Path.GetTempPath(), "WeAreUnited_scenario_settings.xml");
    OnCleanup("delete the temporary settings file", () =>
    {
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    });

    var loaded = RoundTrip(changed, path);
    Check("the settings file was written", File.Exists(path), $"path {path}");
    Check("the settings were read back into an instance", loaded != null, "loaded instance is " + (loaded == null ? "null" : "set"));
    if (loaded != null)
    {
        Print("    loaded: " + Values(loaded));
        Check("ValidateCapability round-trips (false)", loaded.ValidateCapability.Value == false, Values(loaded));
        Check("AllowNotRelated round-trips (false)", loaded.AllowNotRelated.Value == false, Values(loaded));
        Check("AllowLoyal round-trips (true)", loaded.AllowLoyal.Value == true, Values(loaded));
        Check("MinDistanceFromEnemy round-trips (12.5)", loaded.MinDistanceFromEnemy.Value == 12.5f, Values(loaded));
        Check("RelationsMultiplier round-trips (0.1)", loaded.RelationsMultiplier.Value == 0.1f, Values(loaded));
        Check("SkillMultiplier round-trips (0.2)", loaded.SkillMultiplier.Value == 0.2f, Values(loaded));
        Check("OpinionMultiplier round-trips (0.3)", loaded.OpinionMultiplier.Value == 0.3f, Values(loaded));
    }

    Phase("act: reset every element");
    foreach (var element in changed.Elements)
    {
        element.Reset();
    }

    Check("Reset() restores every default", changed.ValidateCapability.Value && changed.AllowNotRelated.Value && !changed.AllowLoyal.Value && changed.MinDistanceFromEnemy.Value == 40f && changed.RelationsMultiplier.Value == 0.25f && changed.SkillMultiplier.Value == 0.5f && changed.OpinionMultiplier.Value == 0.5f, Values(changed));

    await Task.CompletedTask;
});
