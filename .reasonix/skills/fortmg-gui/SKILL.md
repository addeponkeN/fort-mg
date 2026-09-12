---
name: fortmg-gui
description: 'The Fort.MG.Gui UI codebase (being rewritten): Widget/Panel/Container/StackPanel tree, measure-arrange layout, Canvas + GuiRenderer single render pass, InputRouter/FocusManager input routing, Theme, and the widgets Label/Button/Image/Checkbox/Slider/TextBox/Window + Background/Flat/ThreeSlice/NineSlice. Use when adding or changing UI widgets, layout, focus/input routing, or text rendering.'
runAs: inline
---

# Fort.MG.Gui — the UI codebase

> ⚠️ **MID-REFACTOR.** `Fort.MG.Gui` is being rewritten from scratch with a clean-slate breaking
> API. **Phases 1–3 are done and the project builds clean; phases 4–6 are pending** (composite
> widgets, consumer migration, verification). The full plan, status, next steps and the
> old-API → new-API migration mapping live in **`Fort.MG.Gui/PLAN.md`** — read it first.
>
> **Until phase 5 lands, the consumers are still on the OLD API**: `Fort.MG.Engine`
> (`CanvasSystem`, `Scene`), `Fort.MG.Editor` (`EntityEditorSystem`, `Panels/`, `Fields/`) and
> `Fort.MG.Example` reference `GuiComponent`, `StyleManager`, `AddItem`, `ItemOrientation`,
> `Canvas.Render()` and the old `Canvas` signatures. `Fort.MG.sln` therefore **does not build**;
> only `Fort.MG.Gui` itself does. The rules in the fortmg-editor / fortmg-engine-lifecycle /
> fortmg-rendering skills about `Canvas.Render()`/`Canvas.Draw()`/`CanvasSystem` describe the old
> contract and will be rewritten in phase 5.

Retained-mode UI toolkit. It depends only on `Fort.MG.Extensions` (which references `Fort.MG`) and
`FontStashSharp.MonoGame`. Root: `Fort.MG.Gui/`. Rules: no allocations in `Update`/`Draw` (§15),
GUI is main-thread only (§14).

## Architecture (the rewrite)

1. **One tree.** Everything is a `Widget` with one parent and one `WidgetCollection Children`
   (`Widget.cs`). `WidgetCollection` keeps parent links, `AddedToTree`/`RemovedFromTree` and layout
   invalidation in sync. There is no `Components` list and no `GuiComponent`/`ComponentBase` — the
   old `Skins`/`Components`/`AddComponent`/`Style`/`StyleManager`/`MouseClickEvent`/`InputHandlerArgs`
   members must **not** come back.
2. **Measure/Arrange layout.** `Measure(available)` → `DesiredSize`, `Arrange(RectF)` → `Bounds`;
   `MeasureOverride`/`ArrangeOverride` are the extension points. An explicit `Widget.Size`/`Position`
   overrides measurement / absolute placement. Dirty flags bubble to the root `Canvas`. No layout in
   `Update`.
3. **One render pass.** `Canvas` owns a `GuiRenderer` (SpriteBatch `Begin`/`End`, virtual-viewport
   transform, scissor clip stack). Widgets never touch `SpriteBatch`; they call
   `DrawRect`/`DrawTexture`/`DrawLine`/`DrawText`/`DrawRectBorder`/`PushClip`/`PopClip`.
4. **Input snapshot → hit-test → route.** `Canvas` builds an `InputSnapshot` from the static
   `Fort.MG.Input`; `InputRouter` hit-tests top-most-first, tracks hover, captures the pointer on
   left-down, routes click/drag/scroll, and delivers key/text input to the focused widget.
   `FocusManager` owns focus, Tab/Shift+Tab cycling and Enter/Space `Activate`.
5. **Theme, not statics.** `Canvas.Theme` holds the resolved colours/sizes; widgets read `Theme`
   (nullable when detached) and may override per instance.
6. **`Background` is a drawable, not a widget** — `Flat`, `ThreeSlice`, `NineSlice` compose with any
   widget through `Container.Background`.

## Files (all in `Fort.MG.Gui/`, namespace `Fort.MG.Gui`)

| File | Contents |
|---|---|
| `Widget.cs` | `Widget` base, `RectF`, `Thickness`, `PointerButton`, `KeyModifiers`, `WidgetCollection`; hosts `InternalsVisibleTo("Fort.MG.Gui.Tests")` |
| `Panel.cs` | `Panel : Widget` — `Padding`, virtual `ContentPadding`/`ContentBounds`, `DrawChildren`, `FindDescendant<T>` |
| `Container.cs` | `Panel` + `Background`/`BackgroundColor`/`BorderColor`/`BorderThickness`; `ResolveBackgroundColor()` is the state hook |
| `StackPanel.cs` | `StackPanel : Container` + `Orientation`, `Alignment` — flow layout with `Spacing`/`ChildAlignment` |
| `Canvas.cs` | Root `Panel`: `VirtualWidth/Height`, `Theme`, `Resources`, `Focus`, `Router`, `Content`, `Update(GameTime)`, `Draw()`, `PerformLayout()`, `ProcessInput(InputSnapshot)` (headless), `Dispose` |
| `GuiRenderer.cs` | the single render context (batch, transform, scissor stack, `DrawLine`) |
| `GuiResources.cs` | lazy FontStashSharp `FontSystem`s from `<contentRoot>/fonts/defaultfont.ttf` |
| `InputSnapshot.cs` / `InputRouter.cs` / `FocusManager.cs` | per-frame input state, routing, focus |
| `Theme.cs` | `Background1/2`, `Foreground1/2`, `Accent`, `Border`, `HoverTint`, `PressTint`, `DefaultFontSize` |
| `Background.cs` | `Background` base + `Flat`, `ThreeSlice` (+`SliceOrientation`), `NineSlice` |
| `Label.cs` | `Label` + `TextAlignment` (`Text`, `Wrap`, `Alignment`) |
| `Image.cs` | `Image` + `ImageStretch` (`None`/`Fill`/`Uniform`/`UniformToFill`) |
| `Button.cs` | `Button : Container` — `Text`, hover/press colours, `Clicked` |
| `Checkbox.cs` | `Checkbox` — `IsChecked` + `CheckedChanged`, optional `Text` |
| `Slider.cs` | `Slider` — `Minimum`/`Maximum`/`Value` + `ValueChanged`, `Orientation`, `Step` |
| `TextBox.cs` | `TextBox` — single-line field: `Text` + `TextChanged`, caret/selection, scissor-clipped scroll |
| `Window.cs` | `Window : Container` — title bar, drag, close (`Closed`), `BringToFront` |
| `PLAN.md` | the refactor plan, current status and next steps |

Phase 4 adds `Dropdown`, `ListBox`, `ScrollContainer` and a markdown renderer.

## How it works

- The engine creates a `Canvas` (in `Fort.MG.Engine/Systems/CanvasSystem.cs`, wired into each
  `Scene`) and calls `canvas.Update(gameTime)` then `canvas.Draw()` each frame. `Canvas.Draw` opens a
  single `GuiRenderer.Begin(TransformMatrix)` batch, walks the tree, then `End`s.
- `Update` runs layout only when dirty (`PerformLayout`), builds the snapshot from `Input`, routes it
  through `InputRouter`, then calls `UpdateTree` (per-widget `Update`).
- Hit testing is `Bounds.Contains(point)` (half-open on right/bottom), children before self, last
  child first. `IsVisible`/`IsHitTestVisible`/`IsEnabled` all gate it.
- Focus is opt-in via `IsFocusable` (set in the ctor of `Button`/`Checkbox`/`Slider`/`TextBox`/
  `Window`). Pointer-down on a focusable widget focuses it; Tab cycles; Enter/Space call `Activate`.
- Key events carry `KeyModifiers` (`Shift`/`Control`) so widgets don't touch statics.

## Conventions & gotchas

- **Never nest `SpriteBatch.Begin`.** All GUI drawing goes through `GuiRenderer` inside the one batch
  `Canvas.Draw` opens. `Scene.Draw`/`EngineSystemManager.DrawGui` run inside an ambient batch — GUI
  must be drawn outside it.
- **`GuiRenderer.End()` clears the scissor stack** and restores `ScissorRectangle`; an unbalanced
  `PushClip` no longer leaks, but still pair every `PushClip` with a `PopClip`.
- **Measure/Arrange ordering.** `MeasureOverride` runs before `Arrange`, so wrap/layout decisions must
  be made in measure and *reused* in draw (see `Label`'s recorded wrap width) — `Bounds` can differ
  from the measured available size.
- **`Canvas.ArrangeOverride` stretches a single root child** without an explicit `Size` to the canvas;
  give a root widget a `Size` if you don't want that.
- **Invalidate on property change.** Any property that affects desired size must call
  `InvalidateMeasure()` (see `Panel.Padding`, `Label.Text`, `StackPanel.Spacing`). Colour/appearance
  properties need no invalidation — the tree repaints every frame.
- **Text needs a `GraphicsDevice`.** FontStashSharp atlas creation requires a device, so `Widget.Font`
  is `null` and text measurement returns zero when detached/headless. Don't rely on text metrics in
  headless code.
- **No clipboard.** `TextBox` deliberately has none (a clipboard would need a dependency the engine
  doesn't have); the old `EditLabel` clipboard calls were commented out.

## Entry points

- **New widget**: subclass `Widget` (or `Panel`/`Container` for a layout host) in `Fort.MG.Gui/`;
  override `MeasureOverride`/`ArrangeOverride`/`Draw` and the `OnPointer*`/`OnKeyDown(Keys, KeyModifiers)`/
  `OnTextInput`/`Activate` hooks; set `IsFocusable` if it takes focus. Raise events (`Clicked`,
  `CheckedChanged`, `ValueChanged`, `TextChanged`, `Closed`) from the appropriate handler.
- **Layout host**: subclass `Panel`/`Container`/`StackPanel` and override `MeasureOverride` +
  `ArrangeOverride`; call `DrawChildren` after your own chrome (see `Window`).
- **Background**: implement `Background` (or use `Flat`/`ThreeSlice`/`NineSlice`) and assign to a
  `Container.Background`.
- **Add UI to the game**: `canvas.Content = <widget>`; compose with `Children.Add(...)`.

## Verify

`dotnet build "X:/dev/Projects/Fort.MG/Fort.MG.Gui/Fort.MG.Gui.csproj"` → **0 warnings, 0 errors**.
The full solution does not build yet (consumers are still on the old API until phase 5). The GUI
cannot be exercised headlessly for anything involving text (no `GraphicsDevice`); layout/input/state
can be driven through `canvas.PerformLayout()` and `canvas.ProcessInput(snapshot)`.
`Fort.MG.Gui.Tests` exists (untracked) but **does not compile** and is not wired in — see PLAN.md.

Siblings: fortmg-editor, fortmg-engine-lifecycle, fortmg-rendering, fortmg-assets-pipeline,
fortmg-core-runtime, fortmg-build-verify.
