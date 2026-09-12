---
name: fortmg-tilemap
description: 'Tilemaps: TileMap/TileDataManager chunked storage, TileMapAutoTiler rules, TileHelper, WeightedVariantSelector, TileMapRenderer + TileRenderLayerCache culling. Use when changing tile storage, auto-tiling rules, tileset/tile ids, or tile rendering.'
runAs: inline
---

# Tilemap engine

Chunked tile storage plus a batched renderer. Roots: `Fort.MG.Engine/TilemapEngine/`
(`TileMap.cs`, `TileDataManager.cs`, `TileHelper.cs`, `TileMapAutoTiler.cs`,
`WeightedVariantSelector.cs`, `TileExtensions.cs`, `TileMapExtensions.cs`) and
`Fort.MG.Engine/Renderers/TileMapRenderer.cs`. Rendering pass/layer rules: see the fortmg-rendering
skill. No dedicated doc section exists in AI_CONTEXT.md — this skill is the reference.

## Key code

- `TilemapEngine/TileMap.cs` — **four types in one file**:
  - `TileOrientation : byte` — `[Flags]`, `None = 0` … `All = 15` (Top/Right/Bot/Left bit
    combinations; the ordering of the enum members is the auto-tile orientation space).
  - `Tile` — `Type` (tileset type id), `Orientation`, `Variant`; parameterless ctor yields
    `(0, None, 0)`.
  - `TileMap` — `ChunkSize = 10`, `ChunkLength` (= `ChunkSize²`), `TileSize = 32`, `Layers = 3`
    (all public mutable fields), `Content` (`TileDataManager`), `ObjectStore` (`TileObjectStore`),
    `Chunks` (`Dictionary<Point, Chunk>`); `SetTile(tileX, tileY, layer, byte type, TileOrientation, byte variant)`,
    `SetTile(..., Tile)`, `GetTile(tileX, tileY, layer)`, `GetChunk`, `GetChunkByCC`, `CreateChunk`,
    `Clear()`.
  - `TileLayer` (`Tile[] Tiles` of `ChunkLength`, `Setup`, `Clear`), `TileObject`/`TileObjectWorldData`/
    `TileObjectStore` (`RequestStorage`/`ReturnStorage` over a free-list), `TileObjectData`
    (`Width`/`Height`/`Roots[]`) and `Chunk` (`Layers`, `X`, `Y`, `ChunkSize` as a **`byte`**,
    `Setup`, `GetTile(i, layer)`, `SetTile(i, layer, tile)`, `Clear`).
- `TilemapEngine/TileDataManager.cs` — `TilesetDataFile` (`type`, `tileset`, `solo`, `autoTiles`,
  `variances` with per-orientation `chances`), `TilesetVariance`, `TileDataKey(type, orientation, variant)`.
  `TileDataManager(string tilesetDataName)` appends `.json` if needed; `DefaultTileType = 1`;
  `Load()` (idempotent) reads a `List<TilesetDataFile>` via `JsonHelper.Load` and assigns
  `Id = ++typeId` **in file order, starting at 1**; `GetTilesets()`, `GetTilesetData(byte)`,
  `GetTile(type, orientation = All, variant = 0)` — all accessors call `Load()` lazily.
- `TilemapEngine/TileHelper.cs` — the coordinate math: `TileToTileIndex` (2 overloads), `TileIndexToWorld`,
  `TileToChunk`, `ChunkToTile`, `ChunkToWorld`, `WorldToTile`, `TileToWorld`, `WorldToChunk`,
  `TileToLocal`, `LocalToTile`, `TileToWorldCenter`, `ChunkToWorldCenter`, `WorldRectToChunks`,
  `WorldRectToTiles`, `TileDistance`, `TileManhattanDistance`, `IsTileInChunk`.
- `TilemapEngine/TileMapAutoTiler.cs` — `AutoTileConfig(WeightedVariantSelector)` with
  `PreserveExistingVariants` (false) and `UseWeightedSelection` (true) and `SelectVariant(tileType,
  orientation)`; `TileMapAutoTiler(TileMap map, AutoTileConfig config = null)` with
  `AutoTile(int startX, int startY, int width, int height, int layer = 0)`.
- `TilemapEngine/WeightedVariantSelector.cs` — `WeightedVariantSelector(TileDataManager)`;
  `SelectVariant(byte, TileOrientation)`, `GetVariantCount`, `GetChances`, `ClearCache()`, an internal
  `TileWeightKey`/`WeightedVariantData` cache (`SelectWeightedVariant`).
- `Renderers/TileMapRenderer.cs` — `TileRenderData` (`Load(string tilesetName = "tiles")`, `Frames`,
  `TilesetAtlas`, `GetFrame(byte type, TileOrientation, byte variant)`), `TileRenderCache` struct,
  `TileRenderLayerCache` (`AddCache`, `Reset`, `GetCacheLength(layer)`, `TileCache`,
  `DrawLayer(layer, SpriteBatch, Texture2D atlas)` which batches in chunks of 512 sprites), and
  `TileMapRenderer : Component, IFortRenderable` with `DrawLayer = 0.25f`,
  `RenderPass = RenderPasses.DefaultTileMapRenderer`, `CurrentChunks`, `RefreshCurrentChunks()`,
  `SetTileMap(TileMap)`, `SetBounds(Rectangle)`, `Start`, `Update`, `Render` (empty), `Draw`.

## How it works

1. A `TileDataManager` loads `tilesetdata.json` lazily → every tileset gets `Id = ++typeId` in file
   order → `LoadTile` materializes one `Tile` per (type, orientation, variant) into a dictionary keyed
   by `TileDataKey`; solo tilesets get a single `All` orientation, non-solo ones get every
   `TileOrientation` plus the variants listed in `variances`.
2. `TileMap.SetTile(...)` → `GetChunk` → `TileHelper.TileToTileIndex` → `Chunk.SetTile(index, layer, tile)`;
   `GetTile` is the exact inverse. Chunks are created on demand by `GetChunkByCC` (10×10 tiles by
   default, 3 layers, 32 px tiles).
3. `TileMapAutoTiler.AutoTile(startX, startY, width, height, layer)` reads the surrounding tiles per
   cell, derives the `TileOrientation` flags and asks `AutoTileConfig.SelectVariant` →
   `WeightedVariantSelector.SelectVariant` (weighted by the `chances` arrays, memoized in
   `WeightedVariantData`) which tile type/variant to stamp, honouring `PreserveExistingVariants`.
4. `TileMapRenderer.SetBounds(bounds)` converts the camera rect to a chunk rect, pads it by 2 chunks
   and calls `RefreshCurrentChunks()` when the rect changed; `RefreshCurrentChunks` rebuilds
   `CurrentChunks` and the per-layer `TileRenderLayerCache`. `Draw()` then replays each layer through
   `TileRenderLayerCache.DrawLayer`, which issues at most 512 sprites per batch.
5. The renderer is an ordinary `IFortRenderable` component, so it goes through the scene's
   `RenderPassManager` with the tilemap pass (`Priority = -10`, Deferred, PointClamp) and
   `DrawLayer = 0.25f` — below normal sprites.

## Conventions & gotchas

- **Tileset ids are positional.** `Id = ++typeId` over the JSON array means the file order *is* the
  id space: reordering or inserting an entry in `tilesetdata.json` re-points every id after it and
  silently corrupts existing maps/templates. Treat the tileset list as append-only, exactly like the
  append-only `[NetData]` wire ids (see fortmg-networking).
- **`ChunkSize`, `TileSize` and `Layers` are plain public fields, but chunks bake them in at
  creation** (`Chunk.ChunkSize` is even cast to `byte`). Changing them after chunks exist leaves
  mismatched chunk geometry — set them before generating the map.
- **`GetChunkByCC` creates chunks on read.** `GetTile`/`SetTile` on far-away coordinates allocate
  chunks, so probing the map at random positions grows memory; iterating a huge world (or a
  pathfinder) is not free.
- **`TileDataManager.GetTile` indexes the dictionary directly** (`_tiles[key]`, the `TryGetValue`
  fallback is commented out) → an unknown (type, orientation, variant) combination throws
  `KeyNotFoundException`, and `_tilesets[tileType]` in `GetTilesetData` likewise. `TileDataManager`
  also resolves its file through `JsonHelper` relative to the content root, so the name must match a
  `data/` asset shipped by the game.
- **`TileLayer.Setup` allocates `Tile[ChunkLength]` per layer per chunk** (100 entries × 3 layers by
  default) and fills it with `null`; `TileLayer.Tiles` is declared non-nullable, which is why the
  build reports `CS8618`/`CS8625` in this file (a known baseline warning — see fortmg-build-verify).
- **`TileMap.Clear()` clears chunk layer arrays but keeps the chunk objects** in `Chunks`.
- `TileMapRenderer.Update` is a no-op (its debug/test controls are commented out), and its
  `SetTile(byte type, byte layer, int radius = 0)` painter is **private** — it exists as a
  sample/debug path and is the only caller of `AutoTile`. Real gameplay is expected to call
  `TileMap.SetTile` + `TileMapAutoTiler.AutoTile` itself and then `RefreshCurrentChunks()`.
- `TileMapRenderer.Render()` is an intentional no-op (like `Sprite.Render`); actual drawing happens in
  `Draw`, inside the pass that `RenderPassManager` selected.
- `TileObject`/`TileObjectStore`/`TileObjectData` are placeholders (an id free-list plus an unused
  `byte[] Roots`) — nothing in the engine consumes them yet.

## Entry points

- **New tileset type**: append an entry to the tileset JSON (`type`, `tileset`, `solo`, `autoTiles`,
  `variances[].orientation` + `[].chances`) — never reorder existing entries (ids shift).
- **Paint tiles**: `map.SetTile(tileX, tileY, layer, type, orientation, variant)` then
  `autoTiler.AutoTile(x, y, w, h, layer)` for automatic orientation/variant selection.
- **Render a map**: add a `TileMapRenderer` component to an entity, `SetTileMap(map)` once, then call
  `SetBounds(cam.Bounds)` each frame (or when the camera moves) so culling and cache rebuilds follow
  the view.
- **Tune auto-tiling**: construct `WeightedVariantSelector(tileDataManager)` → `new AutoTileConfig(selector)`
  (`UseWeightedSelection`, `PreserveExistingVariants`) → `new TileMapAutoTiler(map, config)`; clear the
  selector cache with `ClearCache()` if tileset data changes at runtime.
- **Coordinate math**: always go through `TileHelper` rather than hand-rolling chunk arithmetic.

## Verify

`dotnet build "X:/dev/Projects/Fort.MG/Fort.MG.sln" -c Debug` → 0 errors (baseline ~243 warnings; see
fortmg-build-verify). `TileMap`/`TileDataManager`/`TileHelper`/`WeightedVariantSelector` are pure data
and coordinate math, so they are the **best candidates for a `_temp/` probe** — e.g. `Load()` a
tileset JSON, `SetTile` a few cells, assert `GetTile` round-trips and that `TileHelper.WorldToTile`/
`TileToWorld` are inverses. `TileMapRenderer` draws, so it needs a `GraphicsDevice` and a scene:
compile-verify plus a manual `dotnet run --project Fort.MG.Example`. There are no tests — state what
you actually ran.

Siblings: fortmg-rendering, fortmg-ecs-entities, fortmg-assets-pipeline, fortmg-engine-lifecycle.
