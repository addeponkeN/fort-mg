---
name: fortmg-core-runtime
description: 'Fort.MG core runtime: FortCore/FortCoreGame game loop wrapper, Graphics/Input/Screen/Logger statics, IGameContext time abstraction, VirtualViewports scaling, Fort.MG.Extensions helpers. Use when changing windowing, input polling, resolution/vsync, time/GameTime plumbing, or design-space scaling.'
runAs: inline
---

# Fort.MG core runtime

The `Fort.MG` project is the thin MonoGame wrapper (AI_CONTEXT.md §4 layer 3): it owns the `Game`
subclass, the static facades over one-per-process resources, and the time abstraction. No engine
concepts (scenes, entities, rendering passes) live here. Rules: AI_CONTEXT.md §12/§14 (statics that
represent a genuine one-per-process resource may stay static — `GraphicsDevice`, `SpriteBatch`,
`Screen`, client `Input`) and §18 (`Fort` must never depend on `Fort.MG`).

Roots: `Fort.MG/*.cs`, `Fort.MG/VirtualViewports/`, `Fort.MG.Extensions/*.cs`.

## Key code

- `FortCoreGame.cs` — `FortCoreGame : Game`, the type consumers subclass. Ctor sets
  `Content.RootDirectory = "content"`, `Window.AllowAltF4`, `IsMouseVisible`, `IsFixedTimeStep = true`,
  then calls `FortCore.Start(this)`; optional `GameConfig { bool PreferHalfPixelOffset }` sets
  `Graphics.GDM.PreferHalfPixelOffset`. `Initialize()` calls `LimitFPS(300)`, sets
  `Screen.Width/Height = 1920/1080`, `MSAA = true`, `VSync = true`, `Screen.Apply()`, then
  `FortCore.Init()`. Overridable: `OnFirstFrame`, `UpdateGame`, `PostUpdateGame`, `Render`.
- `FortCore.cs` — static owner of the `Game` reference: `Start(Game)` (also `Graphics.Start()`),
  `Init()` (→ `Graphics.Init()`, hooks `Window.ClientSizeChanged` → `WindowSizeChanged` event),
  `Update(gt)` (→ `Input.Update()`) and `PostUpdate(gt)` (→ `Input.PostUpdate()`), `Dispose()`.
- `Graphics.cs` — static `SpriteBatch`, `GraphicsDevice`, `GDM` (`GraphicsDeviceManager`).
  `Start()` only constructs the GDM; `Init()` captures `Game.GraphicsDevice` and creates the
  `SpriteBatch` — so both are null until `Initialize` has run. Helpers: `CopyTextureRegion`,
  `SetRenderTarget`/`ResetRenderTarget`, `Clear`, `BeginText()` (Deferred/AlphaBlend/AnisotropicClamp).
- `Screen.cs` — static backbuffer/vsync/MSAA/window-mode facade over `GDM`
  (`Width`, `Height`, `IsFullscreen`, `VSync`, `MSAA`, `Bounds`, `Dimensions`, `Apply()`),
  `event Action OnScreenSizeChanged`, `SetResolution`, `SetWindowMode(WindowModes)`,
  `ToggleFullscreen()`, `CenterScreen()`, `GetDisplayDimensions()`.
- `Input.cs` — static polling snapshot: `KeyState`/`MouseState` + `*Old` pairs, `ScrollValue`/`ScrollValueOld`,
  `MousePos`, `MouseTransformedPos(Matrix)`, `OnTextInput` event (hooked to `Window.TextInput`),
  and the query helpers `KeyClick`/`KeyRelease`/`KeyHold`, `LeftClick`/`RightClick`/`MiddleClick`
  (+ `*Hold`/`*Release`/`*ClickRec(Rectangle)`), `ShiftDown`/`CtrlDown`, `WheelUp`/`WheelDown`,
  `KeyToChar`/`KeyToCharUpper`.
- `Logger.cs` — `Logger.Debug/Info/Warn/Error` (static, `MinimumLevel` = `Debug` in DEBUG builds else
  `Info`, `LogFn` redirectable) writing to console **and** appending
  `AppContext.BaseDirectory/logs/log_{yyyy-MM-dd_HH-mm-ss}.txt`. Use this, not `Console.WriteLine`.
- `IGameContext.cs` — `float Delta`, `float TotalGameTime`, `double Delta64`, `double TotalGameTime64`.
  Everything in the engine is updated through `IGameContext`, not MonoGame's `GameTime`.
- `VirtualViewports/VirtualViewport.cs` + `VirtualViewportScaling.cs` — design-space scaling:
  `Bounds`, `Scale`, `virtual Matrix Matrix`; the scaling variant returns
  `Matrix.CreateScale(Screen.Width / Width, Screen.Height / Height, 1)` — i.e. **non-uniform**
  (independent X/Y), so a mismatched aspect ratio distorts rather than letterboxes.
- `Fort.MG.Extensions/` — MonoGame-flavored helpers: `DrawHelper` (`DrawLine`, `DrawRec`,
  `Rectangle.DrawRec/DrawLined`), `GHelper.Center` overloads, `RngMG` (`RngDirection`, `RandomColor`,
  `PositionInRadius`, `PositionOnCircle`), `FortExtensions.Initialize(SpriteBatch[, pixel, pixelSource])`,
  `GameTimeExtensions` (`gt.Delta()`, `DeltaMs()`, `TotalSeconds()`, `Delta64()`, `TotalSeconds64()`),
  `VectorExtensions.ToVector3`, `DirectionExtensions` (`Direction`↔`Point`/`Vector2`), `LineRenderer`,
  and `Json/`.
- `Fort.MG.Core/` — csproj + `bin`/`obj` only; **zero source files and not in `Fort.MG.sln`**
  (AI_CONTEXT.md §9.2). Vestigial — do not treat it as a real project.

## How it works

1. `FortCoreGame` ctor → `FortCore.Start(this)` → `Graphics.Start()` (GDM created).
2. MonoGame `Initialize()` → window/backbuffer config + `Screen.Apply()` → `FortCore.Init()` →
   `Graphics.Init()` (`GraphicsDevice` + `SpriteBatch` now valid) and the window-resize hook.
3. `Update(gt)`: first frame fires `OnFirstFrame` (see gotcha), then `FortCore.Update(gt)` →
   `Input.Update()`, then `UpdateGame(gt)`, then `PostUpdateGame(gt)` → `FortCore.PostUpdate(gt)` →
   `Input.PostUpdate()`.
4. `Draw(gt)` → `Render(gt)`. (In `Fort.MG.Engine`, `FortGame` overrides these to add the scene
   manager — see the fortmg-engine-lifecycle skill.)
5. `Time` (`Fort.MG.Engine/Utils/Time.cs`) implements the `IGameContext` contract on top of the
   MonoGame `GameTime`: `DefaultGameContext.Delta => FortEngine.Time.Delta()` etc. via
   `GameTimeExtensions`. `FortEngine.Load()` calls `Utils.Time.Init(gameContext)`.

## Conventions & gotchas

- **`Graphics.SpriteBatch`/`GraphicsDevice` are null before `Initialize`.** Any code touched from a
  ctor or from `FortCore.Start` that reads them will NRE.
- **`OnFirstFrame` only runs once if you call `base.OnFirstFrame(gt)`.** `FortCoreGame.Update` does
  `if (!_isFirstFrame) OnFirstFrame(gt);` and the flag is set *inside* the base implementation — an
  override that forgets `base.OnFirstFrame(gt)` runs its body **every frame**. `FortGame` does call
  base (see fortmg-engine-lifecycle).
- **`Input.Update` bails out when the window is not focused** (`if (!Game.IsActive) return;`), leaving
  `KeyState`/`MouseState` at their last values — a "held" key can look stuck after an alt-tab. Only
  `PostUpdate` (`ScrollValueOld = ScrollValue`) runs unconditionally.
- **`WheelUp`/`WheelDown` compare against `ScrollValueOld`**, which `Input.PostUpdate` resets once per
  frame; if you read the wheel more than once per frame, the second reader sees `false` unless it
  resets `Input.ScrollValueOld` itself (the XML docs on those properties say exactly this).
- The static facades are a **known, tracked** issue (AI_CONTEXT.md §9.3/§12), not a design goal:
  they conflict with the multi-lobby hosting requirement (§11) and are being moved toward an
  explicit instance (`FortEngine.Default`, a `GameInstance`). Statics that represent a genuine
  one-per-process resource may stay static. Do not start that refactor opportunistically — §12 says
  it is its own planned work item and to ask before starting it.
- `Logger` writes a **new log file per process start** and never deletes old ones.
- `Fort.MG.Extensions` must not leak into `Fort` — generic helpers belong in `Fort.Utility`
  (`fort-add-utility-helper` skill), MonoGame-specific ones here.

## Entry points

- New game: subclass `FortCoreGame` (or better, `FortGame` in `Fort.MG.Engine`); set up defaults in
  `Initialize`/`LoadContent` overrides.
- Resolution/window: `Screen.SetResolution/SetWindowMode/ToggleFullscreen`, then `Screen.Apply()`;
  subscribe to `Screen.OnScreenSizeChanged` or `FortCore.WindowSizeChanged` to react.
- Design-space scaling: instantiate `VirtualViewportScaling(virtualW, virtualH)` and use its `Matrix`.
- Diagnostics: `Logger.Info/Warn/Error`; heavy logging is gated by `Logger.MinimumLevel`.

## Verify

`dotnet build "X:/dev/Projects/Fort.MG/Fort.MG.sln" -c Debug` must stay at 0 errors (baseline ~243
warnings — see the fortmg-build-verify skill). Windowing/input/`GraphicsDevice` code **cannot** be
probed headlessly, because `Screen`/`Graphics`/`Input` all dereference `FortCore.Game`: compile
verification plus a manual `dotnet run --project Fort.MG.Example` run is the honest bar — say which
one you did. `VirtualViewportScaling.Matrix`, `GameTimeExtensions` and the pure helpers in
`Fort.MG.Extensions` are arithmetic-only and *can* be probed from a `_temp/` console project.

Siblings: fortmg-engine-lifecycle, fortmg-rendering, fortmg-gui.
