---
name: fortmg-assets-pipeline
description: 'Assets & content pipeline: AssetManager + Storage/* typed caches, Fort.MG.Assets.Data contracts, build-time PipelineExtension importer/processor/writer, runtime PipelineExtensionReaders ContentTypeReaders, FontStashSharp fonts, mgcb/Nopipeline content builds. Use when adding an asset type, changing content build, or loading fonts/atlases/tilesets.'
runAs: inline
---

# Assets & content pipeline

Four projects make one pipeline (AI_CONTEXT.md §4 layer 4): `Fort.MG.Assets.Data` (contracts) →
`Fort.MG.PipelineExtension` (**build-time**, MonoGame Content Pipeline) / `Fort.MG.PipelineExtensionReaders`
(**runtime** `ContentTypeReader`) → `Fort.MG.Assets` (`AssetManager` + typed storages).
Rules: §15 (no per-frame allocations; assets load at startup, not in `Draw`), §18 (dependency
direction: all four may depend on `Fort`, and `Assets` is below the engine).

Roots: `Fort.MG.Assets/`, `Fort.MG.Assets.Data/`, `Fort.MG.PipelineExtension/` (incl. `SpriteAtlas/`,
`Tileset/`), `Fort.MG.PipelineExtensionReaders/`.

## Key code

- `Fort.MG.Assets/AssetManager.cs` — the runtime entry point. Ctor takes `AssetConfig?` and:
  captures `FortCore.Game.Content` (so it must be constructed after MonoGame `Initialize`),
  sets the statics `ContentManager` / `ContentRoot` (`= ContentManager.RootDirectory`) /
  `FullContentPath`, calls `RegisterBaseStorage()` then `SetConfig(config)`.
  - `RegisterStorage<T>(BaseStorage<T>)` / `GetStorage<T>()` (throws `KeyNotFoundException` when
    nothing is registered for `T`), `LoadAsset<T>(name)` → `GetStorage<T>().Load(name)`,
    `GetAsset<T>(name)` → `Get(name)`, `Dispose()` (disposes every storage).
  - `Pixel` (`SpriteRegion`, a 1×1 white texture or the one from `AssetConfig.Pixel`),
    `DefaultFontSystem`/`DefaultFont` (FontStashSharp, 18 pt).
  - `GetSprite(name)` → dictionary lookup **with a fallback** to a 64×64 magenta/black checkerboard
    `"unknown"` region (missing sprites are visible, not crashes); `GetTile(tileset, orientation, variant)`
    → direct dictionary index (throws for unknown keys).
- `Fort.MG.Assets/Storage/` — `IAssetStorage<T>`, `BaseStorage<T>(string folder)` (`Folder`,
  `ContentPath => Path.Combine(AssetManager.ContentRoot, Folder)`, `Load`, `Get`, `Add`,
  `GetAssetType`, `Dispose`), and the five concrete storages registered by default:
  `TextureStorage` → `"textures"`, `SoundStorage` → `"sounds"`,
  `SpriteAtlasStorage` → `"textures"`, `TileAtlasStorage` (internal) → `"textures"`,
  `FontStorage` → `"content\\fonts"`.
- `Fort.MG.Assets/AssetConfig.cs` — optional overrides: `Pixel` (`SpriteRegion`) and `DefaultFont`
  (`FontSystem`), with ctors taking a `Texture2D` + `Point` source location.
- `Fort.MG.Assets.Data/` — the shared plain-data contracts used by both sides of the pipeline:
  `SpriteAtlas`, `SpriteRegion`, `TilesetAtlas`, `TilesetRegion`.
- `Fort.MG.PipelineExtension/` — build-time, referenced by `Fort.MG.Example/content/Content.mgcb`:
  `JsonImporter`, `JsonProcessor`, `JsonProcessResult`, `JsonTypeWriter`, plus
  `SpriteAtlas/{Atlas, SpriteAtlasImporter, SpriteAtlasProcessor, SpriteAtlasWriter}` and
  `Tileset/{TilesetAtlasImporter, TilesetAtlasProcessor, TilesetAtlasWriter, TilesetCollection}`.
- `Fort.MG.PipelineExtensionReaders/` — runtime counterparts: `JsonTypeReader`, `SpriteAtlasReader`,
  `TilesetAtlasReader`.
- Fonts: `FontStashSharp` (`FontSystem`, `DynamicSpriteFont`) — `AssetManager.DefaultFont`, plus
  `Fort.MG.Gui/GuiContent.cs` for the UI font stack (see fortmg-gui).
- Content build: `MonoGame.Content.Builder.Task` + `Nopipeline.Task` in `Fort.MG.Example`; see the
  fortmg-build-verify skill for the two MSBuild prerequisites (`dotnet tool restore` from
  `Fort.MG.Example/.config/dotnet-tools.json`, and the `SyncContentPipelineExtension` copy step).

## How it works

1. **Authoring** — PNGs/JSON live under the game's content root (`Fort.MG.Example/content/{textures,
   fonts,data}`), described by `Content.mgcb` (+ `Content.npl` for Nopipeline).
2. **Build time** — MGCB loads `Fort.MG.PipelineExtension.dll`, which imports (e.g. `JsonImporter`,
   `SpriteAtlasImporter`, `TilesetAtlasImporter`), processes (atlas packing via `RectpackSharp`;
   `System.Drawing.Common` for bitmap work) and writes the `.xnb` (`*Writer`).
3. **Runtime load** — `AssetManager` hands the content name to `ContentManager`, whose
   `ContentTypeReader`s (`SpriteAtlasReader`, `TilesetAtlasReader`, `JsonTypeReader`) reconstruct the
   `Fort.MG.Assets.Data` types; the result is cached in the matching `BaseStorage<T>`.
4. **Consumption** — `FortEngine.Assets` is the `AssetManager` the engine and games use:
   `Assets.GetSprite(name)` (→ `Sprite.SetSprite(name)`), `Assets.Pixel` for solid quads/fades,
   `Assets.GetTile(...)` for tilesets (see fortmg-tilemap).
5. **Templates and data objects** are a *separate* path (YAML/JSON read from disk at runtime, not
   through MGCB) — see fortmg-ecs-entities.

## Conventions & gotchas

- **`AssetManager`'s ctor needs a live `Game`.** It reads `FortCore.Game.Content`, and `SetConfig`
  creates a `Texture2D` on `Graphics.GraphicsDevice` and (when no `DefaultFont` is given) opens
  `"content/fonts/defaultfont.ttf"` through `TitleContainer.OpenStream` — a **hard-coded relative
  path** that ignores `ContentRoot`, so a game whose content folder is named differently must pass an
  `AssetConfig` with a `DefaultFont`.
- `FortEngine.Load()` constructs the `AssetManager`, so anything reaching for `FortEngine.Assets`
  before that (including `new Sprite()`, which reads `Assets.Pixel`) NREs.
- **Adding a new asset type is a four-part change** (AI_CONTEXT.md §6): build-time
  `Importer` + `Processor` + `Writer` in `Fort.MG.PipelineExtension`, the shared contract type in
  `Fort.MG.Assets.Data`, a runtime `ContentTypeReader` in `Fort.MG.PipelineExtensionReaders`, and a
  `BaseStorage<T>` registered by the `AssetManager`. Miss the writer/reader pair and the asset fails
  at load time, not build time.
- The `Fort.MG.PipelineExtension` project pulls in `System.Drawing.Common` and `RectpackSharp`
  (bitmap composition) — Windows-oriented, and AI_CONTEXT.md §9.7 notes the two `System.Drawing.Common`
  versions pinned across the repos differ (9.0.1 vs 8.0.10). §20: do **not** upgrade or unify these
  unless explicitly asked.
- The pipeline extension is copied into `Fort.MG.Example/content/` by an MSBuild target, so
  `Fort.MG.Example/content/Fort.MG.PipelineExtension.dll` is a build artifact that shows up dirty in
  `git status` — not a checked-in binary.
- `GetStorage<T>()` throws rather than returning null, so `LoadAsset<T>` for an unregistered type
  fails loudly (good); `GetSprite` silently degrades to the checkerboard (bad for typos — check the
  visual, and remember `GetTile` throws instead).
- Do not load assets during `Update`/`Draw` — §15 and the general engine rule about no per-frame
  allocations.
- Regenerating content rewrites `content/*.dll` + `.xnb` outputs; verify with the build tail from
  fortmg-build-verify and read `git status` afterwards.

## Entry points

- **Load a sprite/atlas**: `FortEngine.Assets.GetSprite(name)` / `LoadAsset<SpriteAtlas>(name)`;
  assign to `Sprite.SetSprite(region)` or `SetSprite(name)`.
- **Load a font**: `FortEngine.Assets.DefaultFont`, or your own `FontSystem`; the GUI has its own path
  in `Fort.MG.Gui/GuiContent.cs`.
- **Add an asset type**: follow the four-part recipe above; use `SpriteAtlas`/`TilesetAtlas` as the
  template (`Assets.Data` → `PipelineExtension/SpriteAtlas/*` / `PipelineExtension/Tileset/*` →
  `PipelineExtensionReaders/*Reader.cs` → `Storage/*Storage.cs`).
- **Change what gets packed**: `Fort.MG.Example/content/Content.mgcb` (+ `Content.npl`), and
  `Fort.TexturePacker` in the `Fort` repo for offline packing.
- **Tileset JSON**: runtime `tilesetdata.json` is consumed by `TileDataManager`, not MGCB — see
  fortmg-tilemap.

## Verify

`dotnet build "X:/dev/Projects/Fort.MG/Fort.MG.sln" -c Debug` → 0 errors (baseline ~243 warnings; see
fortmg-build-verify), and for content changes confirm the MGCB step inside the `Fort.MG.Example` build
succeeded. There is **no headless probe** for `AssetManager`/storages — `ContentManager`,
`GraphicsDevice` and `TitleContainer` all require a running `Game`. Verify by running
`dotnet run --project Fort.MG.Example` and confirming the atlas/fonts load, then say that is what you
did. A pure-data probe of the `Fort.MG.Assets.Data` contracts is possible but proves little. There are
no tests.

Siblings: fortmg-tilemap, fortmg-gui, fortmg-rendering, fortmg-build-verify.
For the `Fort`-repo side of the pipeline (`Fort.TexturePacker`, `Fort.Utility` JSON helpers) see the
`fort-add-utility-helper` and `fort-build-verify` skills.
