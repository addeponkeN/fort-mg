---
name: fortmg-engine-lifecycle
description: 'Engine lifecycle: FortEngine/FortGame/GameInstance, EngineSystem/EngineSystemManager and built-in systems, Scene/SceneManager, State/StateManager, Threading/TaskNotifier, Utils timers. Use when adding or changing scenes, game states, global systems, the per-frame update/draw order, or async work marshalling.'
runAs: inline
---

> ⚠️ **Gui refactor in progress:** the `Canvas`/`CanvasSystem` contract described below is the **old**
> one. `Fort.MG.Gui` is being rewritten (phases 1–3 done; 4–6 pending) and phase 5 migrates
> `Scene`/`CanvasSystem`/`EntityEditorSystem` to the new API (`Canvas.Update(GameTime)` +
> `Canvas.Draw()`, no `Canvas.Render()`, no `GuiComponent`). Until then `Fort.MG.sln` does not build.
> See **`Fort.MG.Gui/PLAN.md`** and the fortmg-gui skill.

# Engine lifecycle, scenes & states

The engine's spine: who owns what per frame, how scenes and states transition, and where the global
systems hook in. Roots: `Fort.MG.Engine/{FortEngine.cs,FortGame.cs,GameInstance.cs,Scenes/,StateEngine/,Systems/,Threading/,Utils/}`.
Rules: AI_CONTEXT.md §7 (call chain), §11–§13 (multi-lobby; **do not change update/draw ordering**),
§14 (thread model), §19 (lifecycle guarantees).

## Key code

- `FortEngine.cs` — static facade, now forwarding to one instance: `public static GameInstance Default { get; }`,
  with `Game`, `Time`, `SceneManager`, `Cam` (= `SceneManager.Scene.Cam`), `Assets`, internal
  `SystemManager`. Lifecycle: `Start(FortGame)` → `Load()`/`Load(IGameContext)` →
  `PreUpdate/Update/PostUpdate` → `DrawBegin/Draw/DrawEnd`, plus `Exit()`.
- `GameInstance.cs` — plain instantiable holder of the simulation state that used to be bare statics:
  `Game`, `Time`, `SceneManager`, `SystemManager`, `Assets`, `TaskNotifiers`
  (`TaskNotifierManager`, created eagerly), `double TimeScale = 1.0`, internal `StartedExiting`.
  This is the (partial) answer to AI_CONTEXT.md §12's static-facade problem — **extend this
  direction rather than adding new statics**, but do not launch the whole refactor unprompted.
- `FortGame.cs` — `FortGame : FortCoreGame`, the class consumers subclass. Ctor creates the
  `SceneManager` (`FortEngine.CreateSceneManager()`) and calls `FortEngine.Start(this)`;
  `LoadContent()` → `FortEngine.Load()`; `OnFirstFrame` → `FortEngine.FirstFrameInit`.
- `FortEngine.Load()` registers the built-in global systems **in this order**: `TimerSystem`,
  `PerformanceMetricsSystem`, `SystemMessageSystem`, `TaskNotifierSystem` (`Register<DebugPrinter>()`
  is commented out), then `new AssetManager()`. `RegisterSystem<T>() where T : EngineSystem, new()`,
  `GetSystem<T>()`.
- `Systems/EngineSystem.cs` — `abstract class EngineSystem : BaseObject` with exactly five virtuals:
  `PreUpdate(IGameContext)`, `OnSceneChanged(Scene)`, `PostUpdate(IGameContext)`, `Render()`, `Draw()`
  (plus inherited `Init/Start/Update/Enabled`). Draw hooks are **not** here (see gotchas).
- `Systems/EngineSystemManager.cs` — `sealed`; `Systems` list plus three separate lists built at
  `Add()` time by interface test: `_renderables` (`IFortRenderable`), `_guiDrawables`
  (`IFortDrawableGui`), `_drawableControls` (`IFortDrawable`). `Register<T>()`, `Add()`, `Get<T>()`,
  `Clear()`, `OnSceneChanged`, `PreUpdate/Update/PostUpdate` (only `Enabled` systems), `Render`,
  `Draw`, `DrawGui`, `OnDrawBegin`, `OnDrawEnd`.
- `Scenes/Scene.cs` — `Scene : BaseScene` (in the same file). `BaseScene` holds `State`
  (internal `SceneStates` field), `SceneSystemManager` (an `EngineSystemManager` per scene),
  `InitedFirstFrame`, `IsLoaded/IsInited`, and the virtuals `Init`, `LoadContent`, `Start`,
  `SetState`, `Update`, `ActiveUpdate`, `Exit`. `Scene.Init()` sets `EnterTime/ExitTime = 0.1f`,
  creates the `CanvasSystem`, a `BasicEntityCollection { OwningScene = this }` +
  `EntityManager`, a `Camera` entity, and the scene `RenderTarget2D`. `Scene` exposes `Cam`,
  `EntityManagerSystem`, `Canvas`, `MousePosition`, `MousePositionWorld`, static `Scene.Current`.
- `Scenes/SceneManager.cs` — `SceneManager : EngineSystem`; `SetScene(Scene)`, `Scene`,
  static `CurrentScene`, `Update/Render/Draw`. `Scenes/LoadingScene.cs` — `LoadingScene(Scene sceneToLoad)`
  with `AddLoadTask(Action)` / `AddAsyncLoadTask(Func<Task>)` and the `ILoadTask`/`LoadItem`/
  `LoadItemAsync` helpers. `Scenes/SceneExtensions.cs` — `scene.GetComponent<T>()`.
- `StateEngine/State.cs` + `StateManager.cs` — a **separate, generic** FSM for gameplay-level state,
  independent of `Scene`: `StateType { None, Starting, Updating, Exiting }`, `StartTime`/`ExitTime`/
  `Timer`, progress accessors, `StateType`-driven virtuals `Start/UpdateStarting/OnUpdate/Update/
  Exit/UpdateExiting/OnExited`. `StateUpdater.UpdateState<T>(IGameContext, ref T)` drives it;
  `StateManager(Type? defaultState = null)` with `SetState(State)`, `Update(IGameContext)`,
  `virtual OnStateExit(State)`.
- `Threading/TaskNotifier.cs` + `TaskNotifierManager.cs` — `TaskNotifierManager.Get`
  (→ `FortEngine.Default.TaskNotifiers`), `Add`, `Update()` (drops inactive notifiers),
  `Call<T>(Task<T>, Action<T>, Action<Exception>?, CancellationToken?)` via an internal
  `TaskNotifierLocal`; drained by `Systems/TaskNotifierSystem.cs`.
- `Utils/FortTimer.cs` — `Implicit operator FortTimer(float)`, `Interval`, `Timer`, `Loop`,
  `TimeScaled`, `IsRunning`, `event Action OnTick`, `Lerp` (= `1 - Timer/Interval`),
  `LerpReverse` (= `Timer/Interval`), `Start/Stop/Dispose`; updated by `Systems/TimerSystem.cs`
  (which it registers itself with). Also `Utils/Time.cs` (see fortmg-core-runtime), `Life.cs`,
  `TextureFactory.cs`.

## The per-frame call chain (verified against source, AI_CONTEXT.md §7)

```
MonoGame Update(gt)
 └ FortCoreGame.Update(gt)
    ├ OnFirstFrame(gt)            // only while the flag is false
    ├ FortCore.Update(gt)         -> Input.Update()
    ├ UpdateGame(gt)              // FortGame overrides:
    │   ├ FortEngine.Update()     -> SystemManager.Update(Time.GetTimeManager())
    │   ├ SceneManager.Update(t)  -> Scene.Update(t)
    │   │     └ BaseScene.Update: Start() on first frame
    │   │        -> SceneSystemManager.Update(t)  (CanvasSystem, EntityManager)
    │   │        -> ActiveUpdate() only when State == Active
    │   └ FortEngine.PostUpdate() -> SystemManager.PostUpdate(...)
    └ PostUpdateGame(gt)          -> FortCore.PostUpdate(gt) -> Input.PostUpdate()

MonoGame Draw(gt)
 └ FortCoreGame.Draw(gt) -> Render(gt)   // FortGame.Render: SceneManager.Render()
    │     └ Scene.Render(): Canvas.Render(); SceneSystemManager.Render()
    └ FortGame.Draw(gt)
        ├ FortEngine.DrawBegin()   -> SystemManager.OnDrawBegin()
        ├ SceneManager.Draw()      -> Scene.Draw(): RT clear -> pass buckets -> gizmos
        │                             -> fade -> blit to backbuffer -> Canvas.Draw()
        │                             -> SceneSystemManager.DrawGui()
        ├ FortEngine.Draw()        -> SpriteBatch.Begin(); SystemManager.Draw();
        │                             SystemManager.DrawGui(); SpriteBatch.End()
        └ FortEngine.DrawEnd()     -> SystemManager.OnDrawEnd()
```

`FortGame.Update` also sets `FortEngine.Time = gt` before `FortEngine.PreUpdate()`. `FortEngine.Update`
short-circuits to `Game.Exit()` when `GameInstance.StartedExiting` is set by `FortEngine.Exit()`.

## Scene & state transitions

- **Scene**: `SceneManager.SetScene(scene)` — sets `scene.SceneManager`, records the **first** scene's
  type as `_defaultSceneType`, then either activates immediately (no current scene) or calls
  `Scene.Exit()` and enqueues. `SetActiveScene` sets `State = Entering`, runs `Init()`/`LoadContent()`
  once, and calls `FortEngine.SystemManager.OnSceneChanged(scene)`. `EnterTime`/`ExitTime`
  (`FortTimer`, default 0.1 s) call `SetState(Active)` / `SetState(Exited)` from `OnTick`. `SceneManager.Update`
  promotes the next queued scene on `Exited`, otherwise a **fresh** default scene.
- **State**: `StateManager.SetState(new X())` → `state.Init()`; if a state is current, it is `Exit()`ed
  (timer starts) and the new one is parked in `_next`; `Update` only calls `GoNextState()` while
  `Current == null`, which starts `_next` or `Activator.CreateInstance(_defaultStateType)`.

## Conventions & gotchas

- **`EngineSystem` does not expose `DrawGui`/`OnDrawBegin`/`OnDrawEnd`.** AI_CONTEXT.md §5 lists them
  as system hooks; they are actually methods on `EngineSystemManager` that dispatch to systems
  implementing `IFortDrawableGui` / `IFortDrawable`. `SystemMessageSystem` is a system that opts in
  by implementing `IFortDrawableGui`. To hook those, implement the interface — do not look for a
  virtual on `EngineSystem`.
- **`CanvasSystem.Render()` and `CanvasSystem.DrawGui()` are dead code.** `CanvasSystem` implements
  neither `IFortRenderable` nor `IFortDrawableGui`, so `EngineSystemManager.Render()`/`DrawGui()`
  never reach it; `Scene.Render()`/`Scene.Draw()` call `Canvas.Render()`/`Canvas.Draw()` on the
  `Canvas` object directly (grep-verified: the only callers of `Canvas.Render()`/`Canvas.Draw()` are
  `Scene.cs` and `Fort.MG.Editor/EntityEditorSystem.cs`). Only `CanvasSystem.Update` runs, and it has
  its `Canvas.UpdateInput()` call commented out.
- **Register before fetch.** `EngineSystemManager.Get<T>()` returns `null` when nothing was
  registered (no diagnostic), so `FortEngine.GetSystem<T>()` NREs at the call site. Systems are
  created in `FortEngine.Load()`, i.e. from `LoadContent` onward — anything reaching for a system
  earlier (or for `TimerSystem`, which `FortTimer.Start()` does via
  `FortEngine.SystemManager.Get<TimerSystem>()`) fails. `FortEngine.Load()` calls
  `Utils.Time.Init(...)` and `FortExtensions.Initialize(Graphics.SpriteBatch)`, so both `Time` and the
  draw helpers are also uninitialized before it.
- **`Add()` freezes interface-based bucketing.** `EngineSystemManager.Add` inspects the system's
  interfaces once; a system that gains a renderable/gui role later is not re-bucketed. `Init()` also
  runs exactly once, guarded by `Inited`.
- **Call `base.Update(t)` in `Scene`/`State`/`EngineSystem` overrides.** `Scene.Update` → `BaseScene.Update`
  is what fires `Start()` on the first frame and updates the scene's own systems; overriding without
  calling base silently stops entity/component updates.
- **`Scene.State` is an `internal` field on `BaseScene`**, so game code in another assembly cannot
  read the scene state — `Scene`, `SceneManager`, `Scene.EnterTime/ExitTime` are the public surface.
- **`SceneManager.Update` notifies the *global* `FortEngine.SystemManager.OnSceneChanged`,** not the
  `SystemManager` handed to it in the ctor. Per-scene systems live in `SceneSystemManager` and are
  never told about scene changes.
- **A default scene is re-*created*, not re-used.** When the queue is empty and the current scene has
  exited, `CreateDefaultScene` calls `Activator.CreateInstance(_defaultSceneType)` — the default
  scene type must therefore have a parameterless ctor, and its `Init` runs again.
- **The scene `RenderTarget2D` is sized once in `Scene.Init()`** from `Screen.Width/Height`; nothing
  in `Scene.cs` recreates it on `Screen.OnScreenSizeChanged`, so a runtime resolution change keeps
  the old target size until a new scene is activated.
- `EngineSystem`s only run while `Enabled`; `FortTimer` requires `TimerSystem` (registered by
  `FortEngine.Load()`), and `FortTimer.Dispose`/`Stop` also touch that system.
- **Do not reorder** update/draw steps or change the entity lifecycle — AI_CONTEXT.md §13 forbids it
  outright, and §22 says preserve the architecture and minimize modified files.
- Threading: the main thread owns `GraphicsDevice`, `SpriteBatch`, `SceneManager`, entity updates and
  draw (§14). Async results must come back through `TaskNotifier`/`TaskNotifierSystem`; never build
  engine state on a background thread.

## Entry points

- **New scene**: subclass `Scene` under your game, override `Init`/`LoadContent`/`Start`/`ActiveUpdate`
  (call base where you override); activate with `SetScene(new MyScene())` from inside a scene or
  `FortEngine.SceneManager.SetScene(...)`.
- **New gameplay state**: subclass `State`, override `Update`/`OnUpdate`/`OnExited`; drive with a
  `StateManager` (`new StateManager(typeof(DefaultState))`) and `SetState(new X())` — remember
  `State.SetState` is `protected` and goes through the manager.
- **New global system**: subclass `EngineSystem`; register with `FortEngine.RegisterSystem<T>()` after
  `FortEngine.Load()` (e.g. from your game's `LoadContent`); implement `IFortDrawableGui` if it draws
  UI.
- **New per-scene system**: `SceneSystemManager.Add(new X())` from a `Scene` override.
- **Loading screen**: `new LoadingScene(sceneToLoad)` + `AddLoadTask`/`AddAsyncLoadTask`, then
  `SetScene(loadingScene)`.
- **Timer**: `FortTimer t = 0.5f; t.OnTick += handler; t.Start();` (set `Loop` for repeating).
- **Async work**: `TaskNotifierManager.Get.Call(task, onSuccess, onError)`.

## Verify

`dotnet build "X:/dev/Projects/Fort.MG/Fort.MG.sln" -c Debug` → 0 errors (baseline ~243 warnings; see
fortmg-build-verify). Everything here needs a live `GraphicsDevice` and a running game loop, so there
is **no headless probe** for scene/state/system behavior: compile + a manual
`dotnet run --project Fort.MG.Example` is the honest bar. Say plainly that you did not run a test —
there are none. `FortTimer`'s arithmetic (`Lerp`/`LerpReverse`, implicit conversion) is the one piece
you can exercise from a `_temp/` probe, though `Start()` itself needs `TimerSystem`.

Siblings: fortmg-core-runtime, fortmg-ecs-entities, fortmg-rendering, fortmg-gui, fortmg-networking.
