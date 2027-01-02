global using static WeAreUnited.Extensions;

namespace WeAreUnited;

public static class Extensions
{
    public static ModSettings Settings => Mod.Instance.Settings;

    public static Rect GetRect(this Listing_Standard layout, float height, float widthFactor) =>
        layout.GetRect(
#if RW_1_3
            height
#else
            height,
            widthFactor
#endif
    );

    public static bool IsHomelessFaction(this Faction? faction) =>
        faction is null || faction == Faction.OfAncients;

    public static bool IsCapableOf(this Pawn pawn, PawnCapacityDef capacity) =>
        pawn.health.capacities.CapableOf(capacity);
}
