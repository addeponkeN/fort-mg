---
name: fortmg-rendering
description: 'Rendering: RenderPass/RenderPasses/RenderPassManager bucketing, Sprite and IFortRenderable/IFortDrawable/IFortDrawableGui, Scene render targets + blit, Camera/CameraFollower/DefaultCameraControls, ParticleEngine. Use when changing draw order, layers, cameras, or adding drawables and particle effects.'
runAs: inline
---

> ⚠️ **Gui refactor in progress:** the `Scene.Render()` → `Canvas.Render()` / `Scene.Draw()` →
> `Canvas.Draw()` blit contract described below is the **old** Gui API. `Fort.MG.Gui` is being
> rewritten (phases 1–3 done; 4–6 pending); phase 5 migrates `Scene` to the new
> `Canvas.Update(GameTime)` + `Canvas.Draw()` contract. Until then `Fort.MG.sln` does not build. See
> **`Fort.MG.Gui/PLAN.md`** and the fortmg-gui skill.

# Rendering & sprites

Strictly 2D (AI_CONTEXT.md §11): X/Y are world space, Z and `DrawLayer` are draw-order/cosmetics, not
a projection. Roots: `Fort.MG.Engine/Rendering/`, `Fort.MG.Engine/Components/{Sprite,Camera,CameraFollower,DefaultCameraControls,Body}.cs`,
`Fort.MG.Engine/Renderers/` (`CircleRenderer`, `TileMapRenderer`), `Fort.MG.Engine/ParticleEngine/`,
and `Scene.Draw`/`Scene.Render` in `Fort.MG.Engine/Scenes/Scene.cs`.
Rules: §13 (never change draw ordering), §14 (`GraphicsDevice`/`SpriteBatch` are main-thread only),
§15 (no allocations in Draw).

## Key code

- `Rendering/RenderPass.cs` — `sealed class RenderPass`: `SpriteSortMode SortMode` (default
  `BackToFront`), `BlendState`/`SamplerState`/`DepthStencilState`/`RasterizerState`/`Effect`
  (all `init`), `Name` (`init`), `int Priority` (settable). `Equals`/`GetHashCode` compare
  **SortMode + BlendState + SamplerState + DepthStencilState + RasterizerState + Effect** — `Name`
  and `Priority` are *not* part of equality. Also `RenderPassBucket` (non-pooled variant).
- `Rendering/RenderPasses.cs` — static shared passes: `DepthStencilLess`, `AlphaTestEffectDefault`,
  `Default` (FrontToBack, AlphaBlend, PointClamp, `AlphaTestEffectDefault`), `DefaultSharedDepth`
  (same but with `DepthStencilLess`), `DefaultTileMapRenderer` (Deferred, PointClamp,
  `Priority = -10`, **no effect**, and *not* `readonly`), `Additive`, `UI`, `OpaqueWithDepth`.
- `Rendering/RenderPassManager.cs` — per-scene bucketer. `IsDirty` (starts `true`), `MarkDirty()`,
  `MarkRenderableSortChanged(IFortRenderable)` (currently just marks the whole manager dirty — the
  per-bucket partial sort is a `#todo`), `CollectIntoBuckets(IEnumerable<IFortRenderable>, List<PooledRenderPassBucket>)`.
  Buckets are pooled (`PooledRenderPassBucket`), keyed by pass in a `Dictionary<RenderPass, ...>`,
  sorted by `Priority` asc, then "depth-sorted sort modes first", then by `GetHashCode()`; within a
  bucket, `BackToFront` → `DrawLayer` **descending**, `FrontToBack` → **ascending**, Deferred/others
  → insertion order.
- `EntitySystem/BasicEntityCollection.cs` — declares `IFortRenderable { void Draw(); void Render();
  bool Enabled; float DrawLayer; bool MarkedForDestroy; RenderPass RenderPass; }`,
  `IFortDrawableGui { void DrawGui(); bool Enabled; }`,
  `IFortDrawable { void OnDrawBegin(); void OnDrawEnd(); bool Enabled; }`.
- `Components/Sprite.cs` — `Sprite : Component, IFortRenderable`; statics `DefaultDrawLayer = 0f`,
  `DefaultRenderPass = RenderPasses.Default`; `[Serialize]` `Region`/`Color`/`Rotation`/`Origin`/
  `SpriteEffect`; `Frame`, `Texture => Region`; instance `DrawLayer`/`RenderPass` **initialized from
  the statics at construction**; `SetSprite(SpriteRegion|string)`; `Draw()` computes
  `pos = Transform.Position + Origin`, `scale = Transform.Size / Frame.Size`, and passes `DrawLayer`
  as the sprite depth. `Render()` is an intentional no-op.
- `Components/Camera.cs` — `static Camera Main => Scene.Current.Cam`; `Viewport`
  (defaults to `new VirtualViewportScaling(1280, 720)`), `Zoom`, `Rotation`, `DrawMatrix`,
  `UpdateMatrix` (both built identically in `Update` as translate × rotZ × scale × `Viewport.Matrix`),
  `Bounds`/`BoundsExcludeZoom`, `Reset()`. Plus `CameraFollower` and `DefaultCameraControls`.
- `Scenes/Scene.cs` — `Scene.Render()` → `Canvas.Render()` + `SceneSystemManager.Render()`;
  `Scene.Draw()` → `PreDrawUpdate()` (sets `RenderPasses.AlphaTestEffectDefault.Projection`), set its
  own `RenderTarget2D`, `Clear(new Color(25,25,25))`, collect buckets from
  `EntityManagerSystem.GetRenderables()`, one `SpriteBatch.Begin/End` per bucket with `Cam.DrawMatrix`,
  `DrawGizmos()` under its own `Begin(Deferred, AlphaBlend, AnisotropicClamp)`, the enter/exit fade
  (`FortEngine.Assets.Pixel` tinted `Color.Black * lerp`), reset the render target, blit the RT to
  `Screen.Bounds`, then `Canvas.Draw()` and `SceneSystemManager.DrawGui()`.
- `Renderers/CircleRenderer.cs` — drawing helper, **not** an `IFortRenderable`.
- `ParticleEngine/` — `ParticleEngine : EngineSystem` (not registered by the engine), `ParticleEmitter
  : Entity, IFortRenderable`, `EmitterData`, `ParticleData`, `Particle`, `EmitterStates/`.

## How it works

1. A component implements `IFortRenderable` (`Draw`, `Render`, `DrawLayer`, `RenderPass`) and is added
   to an entity; the collection registers it when the entity joins the collection, marking the
   scene's `RenderPassManager` dirty.
2. `Scene.Draw` asks the collection for renderables and calls `CollectIntoBuckets`. While `IsDirty`
   the manager rebuilds buckets and per-bucket sort order; when clean it reuses the previous bucket
   list untouched (cheap, but stale if nothing marked it dirty).
3. Buckets are draw-call groups, not draw calls: one `SpriteBatch.Begin(pass, Cam.DrawMatrix)` per
   bucket, then `Draw()` on each renderable in that bucket.
4. Passes with `RenderPass == null` land in `RenderPasses.Default`. Within `BackToFront` a **larger**
   `DrawLayer` is drawn earlier (further back); within `FrontToBack` the smaller one is.
5. `Scene` renders into its own `RenderTarget2D`, then blits that to the backbuffer and draws the GUI
   outside the world batch.

## Conventions & gotchas

- **`RenderPass` equality ignores `Name` and `Priority`.** A newly constructed pass that differs only
  in those silently merges into the existing bucket, and the *first* pass instance's `Priority` wins
  (the dictionary key is kept). Two passes with the same blend/sampler/depth/effect states are one
  bucket, whatever they are called — keep per-pass state combinations stable.
- **Touching `RenderPasses` (or `Sprite`) before the graphics device exists is a landmine.**
  `RenderPasses.AlphaTestEffectDefault` is a static field initializer that runs
  `new AlphaTestEffect(Graphics.GraphicsDevice)`, and `Sprite.DefaultRenderPass` references it — so
  any first use of these types before `FortCoreGame.Initialize`/`InitializeComponent` throws.
- **`RenderPasses.AlphaTestEffectDefault.Projection` is overwritten every frame** in
  `Scene.PreDrawUpdate`; a custom `Effect` must copy it or draws with the wrong projection.
- **Per-frame `DrawLayer` mutation does not re-sort anything.** Bucket contents and their order are
  only recomputed while `IsDirty`; nothing calls `MarkRenderableSortChanged` in the engine today, and
  it marks the whole manager dirty anyway. If you animate depth per frame, call it (and expect a full
  rebuild).
- **Bucket order between passes with equal `Priority` and the same sort-mode class is decided by
  `GetHashCode()`** — deterministic within a run, but effectively arbitrary. Use `Priority` to order
  passes deliberately instead of relying on hash luck.
- **Don't nest `SpriteBatch.Begin` inside `IFortRenderable.Draw`** — you are already inside an active
  pass. Use `IFortDrawable` (`OnDrawBegin`/`OnDrawEnd`) or `IFortDrawableGui` (`DrawGui`) for
  out-of-band draws; both are dispatched by `EngineSystemManager` for systems, and
  `Scene.Draw` calls `SceneSystemManager.DrawGui()` after the blit.
- `Sprite.DrawLayer`/`RenderPass` snapshot the statics when the sprite is constructed — changing
  `Sprite.DefaultDrawLayer`/`DefaultRenderPass` later affects only new sprites.
- `Sprite`'s constructor reads `FortEngine.Assets.Pixel`, so `Sprite` (and `ParticleEmitter.Init`)
  require the `AssetManager` to exist, i.e. after `FortEngine.Load()`.
- **The particle subsystem is not wired up.** Grep-verified: nothing outside `ParticleEngine/`
  references `ParticleEngine` or `AddEmitter`, so `ParticleEngine.Draw()` is never invoked by the
  engine — a game must register the system and drive it itself. On top of that:
  `AddEmitter(string)` and `AddEmitter(int)` are **empty stubs**, and `ParticleEmitter.Update` indexes
  `_states[i]` with the *particle* index instead of the state index `j` (index-out-of-range once
  there are more particles than states). Treat the subsystem as unfinished.
- `Scene`'s `RenderTarget2D` is created once in `Scene.Init()` at the then-current `Screen` size (see
  fortmg-engine-lifecycle).
- Do not allocate, use LINQ, or concatenate strings in `Draw`/`Update` (§15), and never touch
  `GraphicsDevice`/`SpriteBatch` off the main thread (§14).

## Entry points

- **Add a drawable**: implement `IFortRenderable` on a `Component` (`Draw` does the real work,
  `Render` stays empty), set `DrawLayer`/`RenderPass`; the collection handles registration. For UI
  overlays or global post-draw work implement `IFortDrawableGui`/`IFortDrawable` instead.
- **Change defaults**: `Sprite.DefaultDrawLayer` / `Sprite.DefaultRenderPass`.
- **New pass**: add a static `RenderPass` in `RenderPasses` (give it a distinct state combination and
  an explicit `Priority`) and assign it to the renderables that need it.
- **Camera**: `Scene.Cam` / `Camera.Main` / `FortEngine.Cam`; set `Zoom`, `Rotation`, position via the
  camera entity's `Transform`; add `CameraFollower`/`DefaultCameraControls` for standard behaviour.
- **Tiles**: `TileMapRenderer` is an `IFortRenderable` component — see the fortmg-tilemap skill.
- **Particles**: construct `ParticleEmitter` + `Init(EmitterData)`, register the `ParticleEngine`
  system yourself and call `AddEmitter(emitter)` — the other two overloads do nothing.

## Verify

`dotnet build "X:/dev/Projects/Fort.MG/Fort.MG.sln" -c Debug` → 0 errors (baseline ~243 warnings; see
fortmg-build-verify). All of this needs a live `GraphicsDevice`, so there is **no headless probe**:
compile-verify plus a manual `dotnet run --project Fort.MG.Example` (which renders the atlas, sprites
and the editor preview) is the honest bar — say that you did that rather than implying a test ran.
`RenderPass` equality/hash behaviour is pure object logic and *can* be probed from a `_temp/` project,
but constructing one touches no graphics state only because `Scene.Draw` is what sets the effect
projection; `RenderPasses.Default` itself allocates an `AlphaTestEffect` and therefore needs a device.

Siblings: fortmg-engine-lifecycle, fortmg-tilemap, fortmg-gui, fortmg-ecs-entities, fortmg-editor.
