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
rim-mod-tool sync                        # regenerate version-derived files
rim-mod-tool build                       # build and deploy every supported version, debug configs
rim-mod-tool build -c Release            # build and deploy every supported version, release configs
rim-mod-tool build --version 1.7         # build one game version
rim-mod-tool dev --version 1.7           # build, deploy, launch, tail Player.log
rim-mod-tool verify                      # build all versions (Release) and validate the output
rim-mod-tool verify --version 1.7 --no-build
rim-mod-tool verify -c Debug             # validate the debug build instead
rim-mod-tool package --build             # build Release and package a universal zip
rim-mod-tool update                      # update SDK/tool pins to latest NuGet versions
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

## Source of truth

`versions.json` defines the supported game versions and `defaultVersion`.

Edit `versions.json`, then run:

```powershell
rim-mod-tool sync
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
rim-mod-tool add-version --version 1.8 --ref-package 1.8.5033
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

## Layout

- `src/` — C# project and source.
- `src/Properties/` — launch settings.
- `Assets/` — game-facing XML, `About`, languages, and `LoadFolders.xml`.
- `Generated/` — generated version metadata.
- `build/WeAreUnited/` — packaged, game-ready output.
- `LocalPaths.props` — local machine paths, generated and git-ignored.
- `versions.json` — supported game versions.
- `Assets/About/PublishedFileId.txt` — Steam Workshop item id, once published.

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

## Translations

Keyed strings live in `Assets/Languages/<Language>/Keyed/*.xml`; English is the reference.
When you add, rename, or remove a key, make the same change in every language folder under
`Assets/Languages/` (and any version-specific `Assets/<version>/Languages/`), translating the
text rather than copying the English. `rim-mod-tool verify` warns when a language's keys
differ from English; resolve those warnings before considering a change complete.

## Notes

- Requires .NET SDK 10.
- Game assemblies are publicized by default with `Krafs.Publicizer`. Disable with
  `-p:PublicizeGameAssemblies=false`.
- `rim-mod-tool setup` writes `LocalPaths.props` and
  `src/Properties/launchSettings.json`; both are git-ignored. The launch profiles
  run `rim-mod-tool dev` for the installed game versions.
- Run `rim-mod-tool verify` before considering a change complete.
