using JetBrains.Annotations;

namespace WeAreUnited;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public static class Translations
{
    public const string Prefix = nameof(WeAreUnited) + "_",
        Verb = Prefix + nameof(Verb);

    public static TaggedString FloatMenu(Pawn pawn) =>
        (Prefix + nameof(FloatMenu)).Translate(pawn.LabelShort);

    public static TaggedString FloatMenu_NotRelated(Pawn pawn) =>
        (Prefix + nameof(FloatMenu_NotRelated)).Translate(pawn.LabelShort);

    public static TaggedString FailedMessage(Pawn pawn) =>
        (Prefix + nameof(FailedMessage)).Translate(pawn.LabelShort);

    public static TaggedString SucceededMessage(Pawn pawn) =>
        (Prefix + nameof(SucceededMessage)).Translate(pawn.LabelShort);

    public static TaggedString FailedMote(float chance) =>
        (Prefix + nameof(FailedMote)).Translate(chance.ToStringPercent());

    public static TaggedString SucceededMote(float chance) =>
        (Prefix + nameof(SucceededMote)).Translate(chance.ToStringPercent());

    public static TaggedString TooRecently => (Prefix + nameof(TooRecently)).Translate();

    #region Game Translations

    public const string
        IncapableOfCapacity = nameof(IncapableOfCapacity),
        CannotGenericWork = nameof(CannotGenericWork),
        PawnArgument = "PAWN";

    public static TaggedString Unrecruitable => nameof(Unrecruitable).Translate();

    public static TaggedString Incapable(Pawn pawn, PawnCapacityDef capacity) =>
        IncapableOfCapacity.Translate(capacity.label, pawn.Named(PawnArgument));

    public static TaggedString JobFail(Pawn pawn) =>
        nameof(CannotGenericWork).Translate(Verb.Translate(), pawn.LabelShort, pawn);

    #endregion
}
