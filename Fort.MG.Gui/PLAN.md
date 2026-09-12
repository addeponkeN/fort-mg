# Fort.MG.Gui — Total Refactor PLAN (persisted for handoff)

> Written: mid-refactor. Original decision id: `dec-b35068138934762b`.
> Popup/overlay decision id: `dec-0250bb65927215e8`.
> **Status: phases 1–4 done — `Fort.MG.Gui` builds with 0 warnings / 0 errors and the phase-4 logic
> passes a 70/70 headless probe. Next: phase 5 (consumer migration + demo), then phase 6
> (verification + docs).**
> If you are a fresh agent/session continuing this work: read this file first, then
> `X:\dev\Projects\Fort.MG\AI_CONTEXT.md`, then build (`§5`). The phase 1–3 rewrite is committed
> (commit `447f031`); phase 4 is **uncommitted** on branch `auto`; `Fort.MG.Gui.Tests` is tracked
> and does **not** compile (see below).

## 1. Goal and decisions (already approved — do not re-ask)

Rewrite `Fort.MG.Gui` from scratch with a **clean-slate breaking public API**,
new underlying implementation, and all consumers migrated.

1. **Compatibility**: breaking API; update `Fort.MG.Engine`, `Fort.MG.Editor`, `Fort.MG.Example`.
2. **Scope**: core framework first, then every current widget.
3. **Verification**: headless test project **and** a GUI demo in `Fort.MG.Example`.

## 2. Repository facts

- Repos: `X:\dev\Projects\Fort` (engine-agnostic libs) and `X:\dev\Projects\Fort.MG` (MonoGame engine + GUI).
- `Fort.MG.Gui` lives at `X:\dev\Projects\Fort.MG\Fort.MG.Gui\`.
- `.NET 10`, Nullable, file-scoped namespaces, `MonoGame.Framework.DesktopGL 3.8.4` via `Directory.Build.props`.
- `Fort.MG.Gui` references `Fort.MG.Extensions` (which references `Fort.MG`) and `FontStashSharp.MonoGame`.
- **No new NuGet packages** — the test project uses a zero-dependency console assert harness.
- Path policy: read+write only inside `Fort` and `Fort.MG`; scratch in `_temp/`; never `%TEMP%`.
- `Fort.MG.sln` references read-only `..\..\Clones\Nopipeline\...`.
- Design principles: correctness > determinism > readability > performance; avoid allocations in `Update()`/`Draw()`; composition over inheritance; no DI.

## 3. Target architecture (the rewrite's design)

Retained-mode widget tree + two-pass layout + one render pass + one input pass:

1. **One tree** — every element is a `Widget` with one parent and one `WidgetCollection Children`.
2. **Measure/Arrange layout** — `Measure(available)` → `DesiredSize`, `Arrange(RectF)` → `Bounds`; dirty-flag invalidation bubbles to the root; no layout in `Update`.
3. **One render pass** — `Canvas` owns `GuiRenderer` (SpriteBatch `Begin/End`, virtual-viewport transform, scissor clip stack). Widgets never touch SpriteBatch.
4. **Input snapshot + hit-test + route** — `Canvas` builds `InputSnapshot` from static `Fort.MG.Input`; `InputRouter` hit-tests top-down (topmost first), routes hover/pointer/click/scroll/key/text with pointer capture; `FocusManager` handles focus, Tab cycle, Enter/Space.
5. **Theme** — `Canvas.Theme` holds resolved values; widgets read `Theme` (nullable outside a canvas) and may override per instance. No static `StyleManager`.
6. **Widget set** — `Label`, `Button`, `Image`, `TextBox`, `Checkbox`, `Slider`, `Dropdown`, `ListBox`, `ScrollContainer`, `StackPanel`, `Window`, `Flat`/`ThreeSlice`/`NineSlice` backgrounds, markdown renderer.
7. **Overlay layer** (added in phase 4) — `Canvas.Overlay` is a size-less `Panel` that draws after the
   tree and hit-tests before it, so popups (and future tooltips/context menus) are never overdrawn by,
   or shadowed by, ordinary widgets. It is deliberately **not** in `Canvas.Children` (its `_parent` is
   set directly) so it cannot be reordered into the flow or swallow pointer input.

## 4. Current status (as of this file)

### Done (phase 1 core — compiles green)

`dotnet build X:\dev\Projects\Fort.MG\Fort.MG.Gui\Fort.MG.Gui.csproj` → **0 warnings, 0 errors**.

Old implementation deleted (all of `Components/`, `Controls/`, plus old `Canvas.cs`,
`FocusManager.cs`, `StyleManager.cs`, `GuiSettings.cs`, `GuiContent.cs`, `KeyRepeater.cs`,
`Markdowns.cs`, `Extensions.cs`, `ExtensionsInternal.cs`). `Fort.MG.Gui.csproj` kept.

New core files (namespace `Fort.MG.Gui`):

- `Widget.cs` — `Widget` base (parent/children, `Size`/`Position` overrides, `Measure`/`Arrange`,
  `Update(float)`, `Draw(GuiRenderer)`, `HitTest`, pointer/key/text virtuals, `Clicked` event,
  focus hooks); `RectF` (float rect with `==`/`!=`); `Thickness`; `PointerButton`; `WidgetCollection`
  (single child list; add/remove keep parent links + invalidate layout).
  Contains `[assembly: InternalsVisibleTo("Fort.MG.Gui.Tests")]`.
- `Panel.cs` — container base: `Padding`, `ContentBounds`, measure/arrange children, `Draw` children,
  `FindDescendant<T>`.
- `Theme.cs` — `Background1/2`, `Foreground1/2`, `Accent`, `Border`, `HoverTint`, `PressTint`,
  `DefaultFontSize`.
- `InputSnapshot.cs` — pure per-frame state: mouse pos, left/right down/up/held, scroll delta,
  shift/ctrl, `KeysPressed`, `TextCharacters` (reused lists).
- `FocusManager.cs` — focus set/clear, Tab `CycleFocus` (fixed off-by-one), Enter/Space `HandleKey`.
- `InputRouter.cs` — `Process(InputSnapshot)`: hover enter/leave, left down→capture+focus,
  left up→click when released over captured widget, drag, scroll, key/text routing; static
  `HitTest` top-most-first.
- `GuiRenderer.cs` — owns `SpriteBatch`, `RasterizerState` (scissor enabled), white pixel,
  `Begin(Matrix)/End`, `DrawRect/DrawTexture/DrawText/MeasureText/DrawRectBorder`, `PushClip/PopClip`
  (scissor stack, transform applied). `DrawText` uses FontStashSharp `SpriteFontBase`.
- `GuiResources.cs` — lazy `FontSystem` loading from MonoGame content `fonts/` dir (`defaultfont.ttf`),
  named fonts, `Dispose`.
- `Canvas.cs` — `Panel` root: `VirtualWidth/Height`, `Theme`, `Resources`, `Focus`, `Router`,
  `Hovered`, `Focused`, `MousePosition`, `TransformMatrix` (Screen→virtual scale), `Content`
  (single root child fills), `Update(GameTime)` (dirty layout → snapshot → route → update tree),
  `Draw()` (one batch + `DebugDraw`), `PerformLayout()`, `ProcessInput(InputSnapshot)` (headless),
  `Dispose` (unsubscribes `Input.OnTextInput`, disposes renderer/resources).

### Phase 2 — done (basic widgets)

Added (namespace `Fort.MG.Gui`):

- `Background.cs` — `Background` drawable base + `Flat`, `ThreeSlice` (+ `SliceOrientation`),
  `NineSlice`. Both sliced backgrounds fall back to stretching the whole texture when the source
  has no stretchable middle/centre region (no transparent holes), and to a flat fill with no texture.
- `Container.cs` — `Panel` + optional `Background`/`BackgroundColor`/`BorderColor`/`BorderThickness`.
  `ResolveBackgroundColor()` is the state hook that stateful widgets (`Button`) override.
- `StackPanel.cs` — `StackPanel` + `Orientation`, `Alignment`: flow layout along the stack axis
  with `Spacing` and cross-axis `ChildAlignment`; explicitly `Position`ed children stay out of flow.
- `Label.cs` — `Label` + `TextAlignment`: `Text`, `Foreground`, `FontSize`, `Alignment`, `Wrap`
  (greedy word wrap; measure caches the lines, draw reuses them), `\n` always splits.
- `Image.cs` — `Image` + `ImageStretch` (`None`/`Fill`/`Uniform`/`UniformToFill`, the last clipped).
- `Button.cs` — `Button`: `Text`, hover/press colors, `Clicked` (pointer and Enter/Space),
  focus accent border; defaults to `Flat.Instance` so it always paints a surface.

Core fixes made while adding these (all in phase-1 files):

- `Widget.Measure` re-measures when the available size changes, and still calls `MeasureOverride`
  when an explicit `Size` is set (previously children of a sized panel collapsed to zero).
- `RectF.ToRectangle` floors the origin and ceils the extent (no 1px seams between slices).
- `Widget.RaiseClicked` added so derived widgets can raise `Clicked` from `Activate`.
- `InputRouter` drops stale `_hovered`/`_captured` when a widget leaves the tree or the root changes.
- `Widget.Position` doc corrected: it is absolute (canvas) placement, not content-relative.

Build: `dotnet build Fort.MG.Gui/Fort.MG.Gui.csproj` → **0 warnings, 0 errors** (verified).

Not yet done for phase 2: headless tests, and wiring a `Canvas` demo.

### Phase 3 — done (interactive widgets + the three nit fixes)

Added (namespace `Fort.MG.Gui`):

- `Checkbox.cs` — `IsChecked` (+ `CheckedChanged` event), optional `Text`, `BoxSize`/`Spacing`,
  focusable; toggles on click and on Enter/Space; the check glyph is drawn with `GuiRenderer.DrawLine`.
- `Slider.cs` — `Minimum`/`Maximum`/`Value` (+ `ValueChanged`), `Orientation`, `Step` (snap applied
  to user input only), `ThumbSize`/`TrackThickness`, `NormalizedValue`; pointer-capture drag (the
  router captures on pointer down), click-to-jump, and arrow/Home/End nudging while focused.
- `TextBox.cs` — single-line field: `Text` (+ `TextChanged`), `Placeholder`, `MaxLength`, `ReadOnly`,
  `CaretIndex`/`SelectionStart`/`SelectionLength`, caret blink in `Update`, keyboard editing
  (arrows, Home/End, Backspace/Delete, Ctrl+A, Ctrl+arrow word moves, Shift-select), click-to-caret
  and drag-select, and scissor-clipped horizontal scrolling. Prefix widths are cached (rebuilt only
  after an edit) so `Draw` stays allocation-free per frame. **No clipboard** — it would need a
  dependency the engine does not have; the old `EditLabel` clipboard calls were commented out anyway.
- `Window.cs` — a `Container` with a title bar: dragging the bar moves `Position`, a close button
  raises `Closed`, pressing the window `BringToFront`s it among its siblings, and `ContentPadding`
  reserves the title bar so children lay out below it.

Enabling changes and the three nit fixes:

- `Widget.cs` — added `KeyModifiers` (`[Flags]`); `OnKeyDown(Keys)` became
  `OnKeyDown(Keys, KeyModifiers)` (dispatched by `RaiseKeyDown`), so widgets react to Shift/Ctrl
  without touching statics (keeps the headless path pure).
- `InputRouter.cs` — builds `KeyModifiers` from the snapshot and passes them to key events.
- `GuiRenderer.cs` — added `DrawLine(start, end, color, thickness)`; **`End()` now clears the
  scissor stack and restores `ScissorRectangle`** (nit 2).
- `Panel.cs` — **`Padding` now invalidates measure**; `ContentBounds` is virtual and a new virtual
  `ContentPadding` (default `Padding`) feeds both measure and bounds, so `Window` can reserve its
  title bar (nit 3). Child drawing moved into a reusable `DrawChildren`.
- `Label.cs` — **records the wrap width used at measure time and wraps to that same width in
  `Draw`/`Lines`**, so the drawn line count always matches the measured height (nit 1).

Note on nit 3: layout invalidation was added only where sizing is affected (`Panel.Padding`). The
`Container` colour/background properties do **not** invalidate layout because nothing about them
affects sizing — the tree repaints every frame, so there is nothing cached to invalidate.

Build: `dotnet build Fort.MG.Gui/Fort.MG.Gui.csproj` → **0 warnings, 0 errors** (verified).

Not yet done for phase 3: headless tests (deliberately skipped this pass) and a demo.

### Phase 4 — done (composite widgets + the overlay layer)

Added (namespace `Fort.MG.Gui`):

- `ScrollContainer.cs` — `ScrollContainer : Container` with a single `Content` child. **Notable
  properties**: `Orientation` (scroll + measure axis), `ScrollOffset` (clamped to the scrollable
  range during layout), `ScrollRate`, `ShowScrollBars`/`ScrollBarThickness`, `CanScroll`,
  `ViewportSize`/`ExtentSize`, `ScrollBarColor`/`ScrollBarTrackColor`; methods `ScrollBy`,
  `ScrollToStart`, `ScrollToEnd`. Measure gives the content an **unbounded main axis** (so it reports
  its full desired size), arrange places it at the negated offset, and `ClipBounds` (= `ContentBounds`)
  both clips drawing and cuts off pointer input for the subtree. The wheel, dragging the thumb,
  clicking the track and PageUp/PageDown all scroll it. The scrollbar gutter is reserved through
  `ContentPadding`, so content never runs under a scrollbar and there is no layout feedback loop.
- `ListBox.cs` — `ListBox : ScrollContainer` holding widget rows in an internal `StackPanel`
  (`Items`, `AddItem`, `ClearItems`, `ItemSpacing`, `ItemAlignment`, `Orientation`). Single selection
  (`SelectedIndex`/`SelectedItem` + `SelectionChanged(int)`); click and drag select, arrow/Home/End
  move the selection and scroll it into view (`ScrollSelectionIntoView`), hover is highlighted from
  the router's pointer position (no input statics). **The rows are display-only**: the row host is not
  hit-test visible, so the list box itself receives every click and maps it to a row — an interactive
  row widget (a `Button`, a `TextBox`) cannot be clicked, so place such a widget beside the list.
- `Dropdown.cs` — `Dropdown : Container` button plus a **private nested `DropdownPopup : Container`**
  hosted by `Canvas.Overlay`. `Items` (fill via `SetItems`), `Placeholder`, `SelectedItem`/
  `SelectedIndex` + `SelectionChanged(string?)`, `IsOpen`/`Open`/`Close`/`Toggle`, `MaxVisibleItems`
  (capped list with wheel/arrow scrolling + a mini scroll indicator), Enter/Space toggling and
  committing, Escape closing, and click-outside dismissal driven by
  `InputRouter.PointerPressed`/`PointerPosition`. `Open()` also positions the popup immediately and
  takes keyboard focus, so Escape/arrows work even when it is opened programmatically. The popup
  reads its rows straight from the owner (opening allocates nothing), sizes itself to the widest entry
  (never narrower than the button), and flips above the button when it would run off the bottom.
- `Markdown.cs` — `MarkdownColors` (a named-color registry: `TryGet`/`Get`/`Set`/`Remove`/`Entries`
  + `Default`, seeded with red/green/blue/yellow/purple/orange/gray/white/black) and
  `MarkdownLabel : Widget`, which draws text with inline color markup (`<red>x</red>`, `</>` or
  `</red>` closes), `\n` line breaks, optional `Wrap`, `Alignment`, `Foreground`. Unregistered tags
  stay literal text (including their closing marker). Wrapping is **index-preserving** (a line is a
  range of the plain text) so per-character colors stay aligned; runs and their widths are cached at
  measure time, so `Draw` allocates nothing.
  **Scope note**: only color is expressible — the engine ships no bold/italic font, so `**`/`_`
  markers stay literal text instead of being silently dropped (headings/bullets are not implemented).
  The old `Markdowns` static class was a color registry used by the old `TextRenderer`, so
  `MarkdownColors` + `MarkdownLabel` is its faithful replacement.

Core enabling changes made in phase 4:

- `Widget.cs` — **`HitTestTree(Vector2)`** is the new top-most-first hit-test entry point (children
  before self, last child first; leaf widgets do not materialise a child list) and **`ClipBounds`**
  (`RectF?`, default null) clips a **subtree** for drawing and input while the widget itself stays
  hit-testable in its own `Bounds` (so a `ScrollContainer`'s scrollbar remains reachable).
  `HitTest` stays the per-widget check; `InvalidateArrange` became `virtual`.
- `InputRouter.cs` — static `HitTest(widget, point)` now delegates to `Widget.HitTestTree`, so clips
  and the overlay are honoured; added `PointerPosition` and `PointerPressed` ("a left press happened
  this frame") so widgets can dismiss popups and track hover without touching input statics.
- `Canvas.cs` — added **`Overlay`** (size-less `Panel`, drawn after the tree, hit-tested first, not a
  member of `Children`); `InvalidateArrange` override keeps `_layoutDirty` set; `Update` now runs a
  layout pass after routing/updating, so anything input or `Update` changed (a popup opening, a
  dragged window, an edited text box) is arranged before the frame draws; `PerformLayout` clears
  `_layoutDirty` **before** the passes so a widget that invalidates layout while being arranged (the
  popup re-measuring against its button) still gets a pass in the same frame.
- **Bug fixed**: layout previously re-ran only when *measure* was invalidated, so arrange-only changes
  (dragging a `Window` via `Position`, any scroll offset) never took effect. `Canvas.InvalidateArrange`
  now marks layout dirty, which fixes `Window` dragging as well as scrolling.
- `InputSnapshot.cs` — documented the scroll convention (positive = wheel up = "scroll back").

Verification (phase 4):

- `dotnet build Fort.MG.Gui/Fort.MG.Gui.csproj -v m` → **0 warnings, 0 errors**.
- A throwaway **headless probe** (zero-dependency console app under the gitignored `_temp/probe`,
  run with `dotnet run --project _temp/probe/probe.csproj`; its csproj sets
  `<AssemblyName>Fort.MG.Gui.Tests</AssemblyName>` to borrow the `InternalsVisibleTo`) exercised the
  phase-4 logic with **no `GraphicsDevice`** (explicit `Size`s and row `Label`s, so no font
  measurement) and reported **70/70 checks passed**:
  scroll-container measure/clamp/`ScrollBy`/content offset, the clip suppressing input for a
  scrolled-out row while leaving the scrollbar reachable (track click pages, thumb drag scrolls to the
  end), ListBox click selection + `SelectionChanged` + hit-test ownership + keyboard navigation +
  scroll-into-view, the Dropdown popup (overlay hosting, width/position, hit-tests above the tree,
  row-click selection and auto-close, Escape, outside-press dismissal), `MarkdownLabel`/
  `MarkdownColors` parsing, and overlay hit-testing above the tree.
  The probe was **deleted** afterwards (scratch); recreate it from the recipe in
  `.reasonix/skills/fortmg-build-verify/SKILL.md` if phase 5/6 needs the same harness.
- Not verified for phase 4: anything that needs a real `GraphicsDevice` (all rendering), and the
  consumer migration.

### Still to do (phases 5–6)

2. ✅ **Renderer and basic widgets** — done; see "Phase 2" above. Headless tests for it are still pending.
3. ✅ **Interactive widgets** — done; see "Phase 3" above. Headless tests still pending.
4. ✅ **Composite widgets** — done; see "Phase 4" above (`Dropdown`, `ListBox`, `ScrollContainer`,
   markdown), verified by the 70/70 headless probe. Headless tests deferred at the project owner's request.
5. **Migrate consumers + demo** — audit GUI usage in `Fort.MG.Engine` (`CanvasSystem` + others),
   `Fort.MG.Editor` (`EntityEditorSystem`, `Panels/`, `Fields/`), `Fort.MG.Example`; migrate to the
   new API; add a `GuiDemo` scene in `Fort.MG.Example`; get `Fort.MG.sln` compiling again.
   Consumer files that use the old Gui API (from grep): `Fort.MG.Engine/Components/Sprite.cs`,
   `Fort.MG.Engine/Scenes/Scene.cs`, `Fort.MG.Engine/Systems/CanvasSystem.cs`,
   `Fort.MG.Engine/Systems/DebugPrinter.cs`, `Fort.MG.Engine/Systems/PerformanceMetricsSystem.cs`,
   `Fort.MG.Engine/Systems/SystemMessageSystem.cs`, `Fort.MG.Editor/EntityEditorSystem.cs`,
   `Fort.MG.Editor/Fields/FieldWidgets.cs`, `Fort.MG.Editor/Fields/PropertyRow.cs`,
   `Fort.MG.Editor/Panels/EditorPanels.cs`, `Fort.MG.Editor/Panels/EditorPreview.cs`,
   `Fort.MG.Example/ExampleGame.cs`.
   - Migration mapping already established: `StyleManager.ForegroundNColor` → `Theme.ForegroundN`;
     `StackPanel.ItemOrientation` → `Orientation`; `AutoSize`/`AddItem` → measure-based layout /
     `Children.Add`; `Image.Source` → `SourceRectangle`, `Image.Foreground` → `Tint`;
     `Checkbox.OnCheckedChanged` → `CheckedChanged`; `TextBox` + `EditLabel` → one `TextBox`
     (`Text`/`TextChanged`); `Dropdown.OnSelectionChanged` → `SelectionChanged`,
     `Dropdown.Items = new List<string>(...)` → `Dropdown.SetItems(...)`,
     `ListBox.AddItem(...)`/`Items`/`SelectedIndex` keep their shape with
     `SelectedItemChangedEvent` → `SelectionChanged(int)` and `UpdateItemTransforms()` gone
     (layout is automatic). `ListBox` rows must be display-only widgets (`Label`s): the list owns
     every click, so an interactive row cannot be clicked (put such a widget beside the list).
6. **Verification + polish + docs** — full builds (`Fort.MG.sln`, `Fort.sln`), headless tests green,
   manual demo/editor check, allocation/dispose review, `DebugDraw`, update `AI_CONTEXT.md` Gui section.

### Known temporary issues / notes

- `Fort.MG.Gui.Tests` is tracked (committed with the phase 1–3 rewrite) but **does not compile**, for
  two known reasons:
  1. `TestFramework/Assert.cs:96` passes `Assert.Format(object?)` where `Func<T, string>` is expected
     (`CS0123`). Pre-existing.
  2. Phase 3 changed `Widget.OnKeyDown(Keys)` → `OnKeyDown(Keys, KeyModifiers)`, so
     `TestWidget.OnKeyDown(Keys key)` no longer overrides anything (`CS0115`).
  Phase 4 adds more of the same class of breakage (`Widget.HitTestTree`/`ClipBounds`,
  `Canvas.Overlay`). Fix all of it before relying on the suite.
- Headless tests must not create a `GraphicsDevice`. `Canvas` can be constructed headless
  (its ctor only subscribes `Input.OnTextInput`), but do **not** call `Canvas.Update`/`Draw`
  headless (they touch `Screen`/`Graphics`). Use `canvas.ProcessInput(snapshot)` and
  `canvas.PerformLayout()` (internal, visible to tests via `InternalsVisibleTo`).
- Fonts need a `GraphicsDevice`, so anything that measures text (labels, button captions, caret
  x-positions, dropdown popup rows) cannot be exercised headless — expect `Font == null` and
  zero-size measurement there. The probe worked around this with explicit `Size`s and 20px row
  fallbacks in `DropdownPopup.RowHeight`.
- Host "read-evidence requirement" gate: after editing a file, write-mode `bash` is refused with
  `bash cannot declare which files it changes while a read-evidence requirement is outstanding (<file>)`.
  Phase 4 findings — none of these cleared it: re-reading the flagged file (fresh *or* deduped, alone
  or batched, range *or* full), declaring the build's output dirs via `additional_write_dirs`
  (sometimes worked, never reliably), running the build for a different project, `run_in_background`,
  or a read-only `bash` in between. What **does** clear it is a **new turn** (the interruption/fresh
  user turn); after that the identical command builds fine. Practical loop: batch the writes, then ask
  the user for a nudge / new turn and run `dotnet build` + the probe there. Do **not** keep retrying a
  refused command — the host loop-guards it; switch to an allowed tool or explain the blocker.
- Subagent tools (`tool:task`) hang in this environment (535s, then cancelled) — prefer doing the work
  inline with `read_file`/`edit_file`/`bash`.
- Known nits — **all three fixed in phase 3** (see "Phase 3" above):
  - ✅ `Label` wrap width now fixed at measure time and reused in `Draw`/`Lines`.
  - ✅ `GuiRenderer.End` clears the scissor stack and restores `ScissorRectangle`.
  - ✅ `Panel.Padding` invalidates measure (`Container` colours intentionally do not — no sizing impact).
- Phase 4 nits / follow-ups (deliberate, not regressions):
  - `ScrollContainer` reserves its scrollbar gutter whenever `ShowScrollBars` is true (not only when
    scrollable) — a fixed gutter is deterministic and avoids a measure/arrange feedback loop.
  - `ListBox`/`Dropdown` highlight with opaque `Color.Lerp` tints rather than `Theme.HoverTint`/
    `PressTint`, because those `Theme` values are not premultiplied-alpha safe under the current
    `AlphaBlend` state. Phase 6 could unify `Button`/`Checkbox` onto the same convention.
  - `Overlay` children are not in `Canvas.Children`, so they are not walked by
    `FocusManager.CollectFocusables` (popups are pointer-driven, not Tab-reachable) and are arranged
    by an explicit `PerformLayout` pass.
  - The dropdown popup has no scrolling animation and no shadow; `DropdownPopup.Draw` measures each
    visible entry every frame (font measurement of ≤ `MaxVisibleItems` strings per frame).

## 5. Build / verification commands

- Gui project: `dotnet build X:\dev\Projects\Fort.MG\Fort.MG.Gui\Fort.MG.Gui.csproj`
- Headless probe (recreate under `_temp/probe` when needed):
  `dotnet run --project X:\dev\Projects\Fort.MG\_temp\probe\probe.csproj`
- Headless tests (once fixed): `dotnet run --project X:\dev\Projects\Fort.MG\Fort.MG.Gui.Tests`
- Full solution: `dotnet build X:\dev\Projects\Fort.MG\Fort.MG.sln`
- Engine-agnostic sanity: `dotnet build X:\dev\Projects\Fort\Fort.sln`
- Manual: run `Fort.MG.Example`, open the GUI demo scene and F1 editor.

## 6. Intended API sketch

```csharp
var canvas = new Canvas(1280, 720);
canvas.Content = new StackPanel
{
    Orientation = Orientation.Vertical,
    Spacing = 8,
    Padding = new Thickness(8),
    Children =
    {
        new Button { Text = "Play" },          // subscribe to .Clicked for the action
        new Label  { Text = "Hello", Foreground = Color.White },
        new Window { Title = "Settings" }      // add content via .Children
    }
};

// phase 4 widgets
var dropdown = new Dropdown();
dropdown.SetItems(Enum.GetNames(typeof(Foo)));        // fill before selecting
dropdown.SelectionChanged += name => { /* ... */ };   // Action<string?>
var list = new ListBox { ItemSpacing = 2, Size = new Vector2(200, 200) };
list.AddItem(new Label { Text = "row" });             // rows are display-only widgets
list.SelectionChanged += index => { /* ... */ };      // Action<int>
var scroll = new ScrollContainer { Content = new StackPanel { /* tall content */ } };
var status = new MarkdownLabel { Text = "<green>ok</green> <red>failed</red>" };

// per frame (called by Fort.MG.Engine's CanvasSystem):
canvas.Update(gameTime);
canvas.Draw();
```

Key types: `Widget`, `Panel`, `Container`, `StackPanel`, `Canvas`, `Theme`, `InputSnapshot`,
`FocusManager`, `InputRouter`, `GuiRenderer`, `GuiResources`, `Background`, `Thickness`, `RectF`,
`PointerButton`, `KeyModifiers`, `MarkdownColors`.
Widgets: `Label`, `Button`, `Image`, `Checkbox`, `Slider`, `TextBox`, `Window`, `Dropdown`, `ListBox`,
`ScrollContainer`, `MarkdownLabel`.
Events: `Clicked`, `CheckedChanged`, `ValueChanged`, `TextChanged`, `Closed`, `SelectionChanged`
(`ListBox` → `Action<int>`, `Dropdown` → `Action<string?>`).
Old members (`Skins`, `Components`, `AddComponent`, `Style`, `StyleManager`, `GuiComponent`,
`ComponentBase`, `MouseClickEvent`, `InputHandlerArgs`) must **not** come back.
