using HarmonyLib;

namespace WeAreUnited;

/// <summary>
///     The mod's single Harmony instance, so other mods can find it and undo its patches
///     (<c>HarmonyPatcher.Harmony.UnpatchAll(HarmonyPatcher.Harmony.Id)</c>).
/// </summary>
public static class HarmonyPatcher
{
    public static readonly Harmony Harmony = new(BuildMetadata.PackageId);

    public static void Apply() => Harmony.PatchAll(typeof(HarmonyPatcher).Assembly);
}
