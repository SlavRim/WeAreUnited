#if !RW_1_6_OR_GREATER
using HarmonyLib;

namespace WeAreUnited;

/// Before 1.6 the float menu only asks things standing in the exact clicked cell for options,
/// so clicking a part of the pawn's texture that overlaps a neighbouring cell (or a walking pawn,
/// whose texture lags behind its cell) gave no option. Detect pawns by distance to their
/// drawn position instead, the same way 1.6+ does.
[HarmonyPatch(typeof(FloatMenuMakerMap), nameof(FloatMenuMakerMap.ChoicesAtFor))]
public static class FloatMenuPatch
{
    /// Matches the radius used by 1.6+ float menus.
    public const float PawnClickRadius = 0.8f;

    private static readonly TargetingParameters PawnsOnly = new()
    {
        canTargetPawns = true,
        canTargetBuildings = false,
        canTargetItems = false,
    };

    public static void Postfix(Vector3 clickPos, Pawn pawn, List<FloatMenuOption>? __result)
    {
        if (__result is null || pawn is null || pawn.Map is null || pawn.Map != Find.CurrentMap)
            return;

        try
        {
            foreach (var thing in GenUI.ThingsUnderMouse(clickPos, PawnClickRadius, PawnsOnly))
            {
                if (thing is not Pawn target || target == pawn)
                    continue;

                if (UniteComp.GetMenuOption(pawn, target) is not { } option)
                    continue;

                if (__result.Any(existing => existing.Label == option.Label))
                    continue;

                __result.Add(option);
            }
        }
        catch (Exception exception)
        {
            Log.Error(exception.ToString());
        }
    }
}
#endif
