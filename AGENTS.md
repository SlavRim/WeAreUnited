# AGENTS.md

Instructions for working in this RimWorld mod repository.

## Tool

The CLI is pinned in `.config/dotnet-tools.json` and restored with:

```powershell
dotnet tool restore
```

Run the local tool with:

```powershell
dotnet tool run rim-mod-tool <command>
```

A global install is also fine:

```powershell
dotnet tool install -g SlavRim.ModTool
rim-mod-tool <command>
```

The command examples below use `rim-mod-tool`; with the local tool, prefix them with
`dotnet tool run`.

## Common commands

```powershell
rim-mod-tool setup                       # detect RimWorld and write local paths/profiles
rim-mod-tool sync                        # regenerate version-derived files only (update runs it too)
rim-mod-tool build                       # build and deploy every supported version, debug configs
rim-mod-tool build -c Release            # build and deploy every supported version, release configs
rim-mod-tool build --version 1.7         # build one game version
rim-mod-tool dev --version 1.7           # build, deploy, launch, tail Player.log
rim-mod-tool format                      # apply the .editorconfig style for every version (dotnet format style, then jb cleanupcode)
rim-mod-tool verify                      # build all versions (Release) and validate the output
rim-mod-tool verify --version 1.7 --no-build
rim-mod-tool verify -c Debug             # validate the debug build instead
rim-mod-tool package --build             # build Release and package a universal zip
rim-mod-tool update                      # recommended: update SDK/tool pins to latest NuGet versions, then run sync
rim-mod-tool update --check              # fail when pins are out of date
rim-mod-tool version patch               # tag HEAD with the next vX.Y.Z (or minor, major, X.Y.Z) and push the tag
rim-mod-tool publish --change-note TEXT  # build, verify, and upload to the Steam Workshop
rim-mod-tool publish --dry-run           # show what would be uploaded, without contacting Steam
```

Direct project builds:

```powershell
dotnet build src/WeAreUnited.csproj
dotnet build src/WeAreUnited.csproj -c 1.6_DEBUG
dotnet build WeAreUnited.slnx -c 1.7_DEBUG
```

### Building

Always run the full `rim-mod-tool build` and `rim-mod-tool verify` (all versions), not only the
version you are working on. Code is shared across versions through `#if RW_X_Y` branches, so a
change that compiles for one version can break another. Fix every compile error, warning and
verify failure in any version. Do not use `-p:Deploy=false`.

### A missing game directory is expected, not an issue

"Deploy" means copying the built mod into the game's `Mods/` folder so it can be tested in
game. It does not commit, push or publish anything.

Only some game versions are installed on a given machine, usually just the `defaultVersion`
(`GAME_DIR` points at it). For the other versions the build cannot see a matching game folder.
It still compiles that version into `build/`, skips the copy into the game and says so, for
example:

- `GameDir '<GAME_DIR>' is game Y, not X; skipping deploy of the X build`

This only means no install for that version is configured (`LocalPaths.props` has no matching
`<GameDir Condition="'$(GameVersion)' == 'X.Y'">`). It is not a code problem. Do not clear or
change `GAME_DIR`, change `versions.json` or the SDK because of it. Only add a per-version
`<GameDir>` when the user provides that install path.

When reporting, separate the two kinds of result:

- Real failures (compile errors, warnings, verify checks): fix them in every version.
- "No game directory / skipping deploy" for a version: expected. Say that version was built
  but not copied to the game or tested in game, and do not count it as a failure.

## Source of truth

`versions.json` defines the supported game versions and `defaultVersion`.

Edit `versions.json`, then run (`update` also runs `sync`):

```powershell
rim-mod-tool update
```

The tool regenerates:

- `Generated/Versions.g.props`
- `Generated/VersionSelection.g.props`
- `Assets/LoadFolders.xml`
- `Assets/About/About.xml` `supportedVersions`, and `packageId` from `<PackageId>` in `src/WeAreUnited.csproj`
- `Assets/About/About.xml` `description`, from the `DESCRIPTION` section of `README.md` (edit the README, not `About.xml`)
- `WeAreUnited.slnx` configurations
- the version table in `README.md`

Do not edit generated files by hand. Remove a version by deleting its
`versions.json` entry and running `sync`.

Add a version with:

```powershell
rim-mod-tool add-version --version 1.8 --ref-package 1.8.5033 --harmony 3.*-*
```

## Versioning and releases

- The mod version comes from the nearest `vX.Y.Z` git tag (`1.2.1-dev.3` three commits after
  `v1.2.0`, `0.0.0-dev` without tags). Never write a version into the project files.
- Release with `rim-mod-tool version patch|minor|major|X.Y.Z`: it checks the version is above
  the latest tag (the remote's included), tags `HEAD`, and pushes the tag, which makes CI
  attach the mod zip to a GitHub release.
- `rim-mod-tool publish` uploads to the Steam Workshop and refuses untagged builds unless
  `--force`. The first run (`--create`) writes `Assets/About/PublishedFileId.txt`, which must be
  committed. The Workshop description comes from the `DESCRIPTION` section of `README.md`.
- Tagging, pushing, and publishing are visible to others: only run `version` or `publish` when
  asked to. Use `publish --dry-run` to check a release.

- `BuildMetadata` is generated by the SDK in the project's `RootNamespace`; its `PackageId` is
  the `<PackageId>` of `src/WeAreUnited.csproj`, or the `packageId` in `Assets/About/About.xml`
  when the project sets none.

## Layout

- `src/` — C# project and source.
- `src/Properties/` — launch settings.
- `Assets/` — game-facing XML, `About`, languages, and `LoadFolders.xml`.
- `Generated/` — generated version metadata.
- `build/WeAreUnited/` — packaged, game-ready output.
- `LocalPaths.props` — local machine paths, generated and git-ignored.
- `versions.json` — supported game versions.
- `Assets/About/PublishedFileId.txt` — Steam Workshop item id, once published.

## README

`README.md` holds only the mod's description, supported versions, credits, and functionality.
Do not put build, development, or deployment instructions in it: the
[Mod SDK](https://github.com/SlavRim/ModSdk) reference is enough to look those up.

## Game directory

To find the RimWorld install (game assemblies, `Data/`, `Mods/`, `Version.txt`) for a game
version (`defaultVersion` in `versions.json` unless you are working on another one), check in order:

1. `LocalPaths.props` in the repository root: a `<GameDir>` element per installed game
   version, selected by its `Condition="'$(GameVersion)' == 'X.Y'"`. Use the one for that
   version; an unconditional `<GameDir>` applies to any version.
2. The `GAME_DIR` environment variable, when `LocalPaths.props` is missing or has no `GameDir`
   for that version. `GAME_DIR` usually points at the install of the `defaultVersion` in
   `versions.json`.
3. Memory: a game directory recorded in an earlier session.
4. Otherwise, run `rim-mod-tool setup` to detect installs and write `LocalPaths.props`, or ask
   the user for the path.

The build checks the first two in the same order, and `-p:GameDir=...` overrides both. Check the
install's `Version.txt` to confirm its game version, especially when using `GAME_DIR` for a
version other than the default. `LocalPaths.props` is git-ignored; do not commit it.

Windows paths work for deploying: a `GameDir` (or `GAME_DIR`) given as a Windows path is
evaluated to its Unix path, so it keeps working in a Unix environment. For example,
`E:\dev\RimWorld` evaluates to `/e/dev/RimWorld`. Do not rewrite such paths by hand, and do not
treat a Windows-style `GameDir` as a missing game directory.

## Version-specific code

Use generated symbols, not configuration names:

```csharp
#if RW_1_7_OR_GREATER
// 1.7+ API
#endif

#if RW_1_6
// exactly 1.6
#endif
```

Available: `RW_1_3` … `RW_1_7`, `RW_1_3_OR_GREATER` … `RW_1_7_OR_GREATER`,
and `DEBUG` for `_DEBUG` configurations.

## Harmony

Harmony is optional: add it only when the mod needs to patch game (or other mods') code. Harmony
is provided at runtime by the Harmony mod (`brrainz.harmony`). To integrate it:

1. Enable it in `src/WeAreUnited.csproj`:

   ```xml
   <PropertyGroup>
   	<Harmony>true</Harmony>
   </PropertyGroup>
   ```

   The SDK then adds a compile-only `Lib.Harmony` reference (`0Harmony.dll` is not shipped) whose
   version depends on the game version being built. The versions come from the `harmony` field of
   each entry in `versions.json` (for example `2.2.*` for 1.3 and 1.4, `2.3.*` for 1.5, `2.4.*` for
   1.6, `3.*-*` for 1.7); run `rim-mod-tool sync` after editing it. An entry without `harmony`
   uses the one of the lowest game version that has it. `add-version --harmony VERSION` sets it
   for a new version.

   Do not add your own `<PackageReference Include="Lib.Harmony" ... />` and do not pin one
   Harmony version for the whole mod: each game version ships a different Harmony, so a single
   pinned version fails to compile or misbehaves on the others. Version-specific Harmony API
   differences go in `#if RW_...` blocks.

   Optionally add `<Using Include="HarmonyLib" />` (or a `global using HarmonyLib;`).
2. Declare the dependency in `Assets/About/About.xml`:

   ```xml
   <modDependencies>
   	<li>
   		<packageId>brrainz.harmony</packageId>
   		<displayName>Harmony</displayName>
   		<steamWorkshopUrl>steam://url/CommunityFilePage/2009463077</steamWorkshopUrl>
   		<downloadUrl>https://github.com/pardeike/HarmonyRimWorld/releases/latest</downloadUrl>
   	</li>
   </modDependencies>
   <loadAfter>
   	<li>brrainz.harmony</li>
   </loadAfter>
   ```

   and say the mod requires Harmony in the `DESCRIPTION` section of `README.md`.

Applying patches:

- Keep one `Harmony` instance, with the mod's package id as its id, in a public static readonly
  field of a `HarmonyPatcher` class, so other mods can find it and undo the patches
  (`HarmonyPatcher.Harmony.UnpatchAll(HarmonyPatcher.Harmony.Id)`) if needed. Apply the patches
  from the `Mod` constructor:

  ```csharp
  public static class HarmonyPatcher
  {
      public static readonly Harmony Harmony = new(BuildMetadata.PackageId);

      public static void Apply() => Harmony.PatchAll(typeof(HarmonyPatcher).Assembly);
  }
  ```

  ```csharp
  public Mod(ModContentPack content) : base(content)
  {
      Instance = this;
      HarmonyPatcher.Apply();
  }
  ```

  Manual and compatibility patches (below) also go in `HarmonyPatcher.Apply`.

- Use infix patching instead of transpilers when possible: https://github.com/pardeike/Harmony/blob/v3/Documentation/articles/patching-infix.md
- Prefer attribute patches (`[HarmonyPatch(typeof(X), nameof(X.Method))]` on a static class with
  `Prefix`/`Postfix`/`Transpiler` methods). Target members with `nameof`, not strings; game
  assemblies are publicized, so private members can be named and accessed directly instead of
  through `AccessTools`/`Traverse`.
- Patch by hand with `harmony.Patch(AccessTools.DeclaredMethod(...), postfix: new HarmonyMethod(...))`
  when attributes cannot express it: every override of a virtual method, or members of other
  mods. Look those up with `AccessTools.TypeByName`/`ModsConfig.IsActive`, skip the patch when
  the mod is absent, and wrap it in `try`/`catch` that logs the error with the mod's name, so one
  failing compatibility patch does not break the rest.
- Patches for only some game versions go inside `#if RW_...` blocks covering the whole patch class.

## Implicit use

Mark every type that is used from outside the compiled code, as seen by static analysis, with
`[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]` (`JetBrains.Annotations`). That covers:

- Mod API types other mods call or reference by reflection (public classes, interfaces, settings,
  defs' `Worker`/`CompClass` types, and so on).
- Harmony patch classes: the attribute patches and their `Prefix`/`Postfix`/`Transpiler`/`Finalizer`
  methods are only ever called by Harmony, so they look unused without it.
- Types and members the game instantiates or reads by name: `Def`/`Comp`/`ThingClass` classes
  referenced from XML, and fields filled from XML or `ExposeData`.

Put it on the type with `WithMembers` rather than on each member, so the members are covered too.

Mark only types that are really used implicitly, that is, never referenced from the assembly's own
code. A type the assembly uses explicitly does not get the attribute: the `Mod` class, for
example, is referenced by the code (`Mod.Instance`), whereas Harmony patch classes are
only discovered by `PatchAll`, so they need it.

## Translations

Keyed strings live in `Assets/Languages/<Language>/Keyed/<Language>.xml`; English is the reference.
The mod ships these languages (folder names are RimWorld's language folder names):

- `English`, `Russian`
- `ChineseSimplified`, `Korean`, `Japanese`
- `Spanish` (Spain), `SpanishLatin` (Latin America)
- `German`, `Italian`, `French`
- `PortugueseBrazilian`, `Polish`, `ChineseTraditional`, `Ukrainian`

Keep every translation up to date whenever you work on the code:

- When you add, rename, remove, or change the meaning of a key (or of a string a key replaces,
  such as a `.Translate()` call, a label, a tooltip, or a message), make the same change in every
  language folder under `Assets/Languages/` (and any version-specific `Assets/<version>/Languages/`)
  in the same change. Do not leave a language behind.
- Translate the text, do not copy the English. Write natural, in-game phrasing for each language
  and use RimWorld's own terminology for that language where it exists. Keep placeholders
  (`{0}`, `{PAWN_nameDef}`, ...) and formatting tags exactly as in English.
- `Spanish` and `SpanishLatin` are separate translations: use Latin American vocabulary and
  spelling in `SpanishLatin`, and Castilian in `Spanish`. They may be identical only where the
  wording really is the same.
- Add a new language by creating `Assets/Languages/<Language>/Keyed/<Language>.xml` with every
  key from English translated.
- Never hard-code user-facing text in C#; add a key and translate it into every language.
- In C#, declare each key once in the static `Translations` class
  (`public static TaggedString MyKey => nameof(MyKey).Translate();`, or
  `public const string MyKey = nameof(MyKey);` for a key translated with arguments) and use
  `Translations.MyKey` / `Translations.MyKey.Translate(...)`. Never pass a key as a string
  (`"MyKey".Translate()`, `Translator.Translate("MyKey")`): the SDK reports it as warning `SRSDK001`.
- `rim-mod-tool verify` warns when a language's keys differ from English; resolve those warnings
  before considering a change complete.

## Save data (Scribe keys)

- Use `nameof(field)` for the key of every Scribe call in `ExposeData`
  (`Scribe_Values.Look(ref myField, nameof(myField));`), not a string literal. Fall back to a
  `const string` only when `nameof` cannot name the value, such as a key that must differ from the
  field name.
- The key is written into save files, so renaming a field that already shipped renames its save
  key too and silently drops the saved value. Before renaming a shipped field, keep its old key as
  a `const string` (`private const string OldMyField = "myField";`) and pass it to the Scribe call
  in `ExposeData`.

## Code style

This section applies to a mod that has an `.editorconfig`. Without one (a mod that never included it), the
code style is not enforced: skip the steps below and match the surrounding code.

`.editorconfig` in the solution root is the code style: read it, and its comments, for what the style is.
`rim-mod-tool sync` replaces it with the latest shared one, so put rules for this mod only in
`src/.editorconfig`.
Follow it strictly in every file you write or change. Its rules are reported as build warnings (`IDE...`),
but not all of them (wrapping and alignment are not), so after making changes, always run from the
solution root:

```powershell
rim-mod-tool format
```

It runs `dotnet format style --severity warn` (fixes the reported `IDE...` warnings) and then
`dotnet jb cleanupcode` (wrapping, alignment, braces) once for every game version in `versions.json`,
because each version compiles different `#if RW_X_Y_OR_GREATER` branches and both tools skip the
branches their version does not compile. Never run `dotnet format` or `dotnet jb cleanupcode` by hand:
they would cover only one version's branches. `--version 1.7` limits it to one version, `--no-style` and
`--no-cleanup` skip a step. It reformats whole files, so review the diff, and build again to confirm no
`IDE...` warning remains.

`rim-mod-tool format` does not remove unused usings, since a using that only a newer version's `#if` branch
needs looks unused to the pass for an older version. Remove unused usings by hand, and build every version
afterwards.

If the command says the `jb` tool is missing, it is not in this mod's tool manifest: run `rim-mod-tool update`
to add it (it installs a large package, so it can take a few minutes).

## Notes

- Requires .NET SDK 10.
- Game assemblies are publicized by default with `Krafs.Publicizer`. Disable with
  `-p:PublicizeGameAssemblies=false`.
- `rim-mod-tool setup` writes `LocalPaths.props` and
  `src/Properties/launchSettings.json`; both are git-ignored. The launch profiles
  run `rim-mod-tool dev` for the installed game versions.
- The SDK generates a `BuildMetadata` class in the project's `RootNamespace` (`ModName`,
  `PackageId`, `Version`, `GameVersion`, `Commit`, `Summary`, ...); do not declare a
  `BuildMetadata` class of your own, which replaces it (add members with `partial class BuildMetadata`).
- Run `rim-mod-tool verify` before considering a change complete.
