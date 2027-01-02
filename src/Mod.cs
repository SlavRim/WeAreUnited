global using Mod = WeAreUnited.Mod;

namespace WeAreUnited;

public sealed class Mod : Verse.Mod
{
    private new ModSettings? modSettings;

    public Mod(ModContentPack content) : base(content)
    {
        Instance = this;
        HarmonyPatcher.Apply();
    }

    public static Mod Instance { get; private set; }
    public ModSettings Settings => modSettings ??= GetSettings<ModSettings>();

    public override string SettingsCategory() => GenText.SplitCamelCase(nameof(WeAreUnited));

    public override void DoSettingsWindowContents(Rect rect) => Settings.Draw(rect);
}
