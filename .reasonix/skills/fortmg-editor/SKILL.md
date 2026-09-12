---
name: fortmg-editor
description: 'The in-game entity editor (Fort.MG.Editor): EntityEditorSystem (F1), EntityEditorSession with YAML undo/redo, Panels/ (toolbar, template browser, hierarchy, inspector, gizmo preview), Fields/ (ComponentFieldModel, FieldWidgets) and the public engine seams it relies on. Use when changing editor UI, the template editing model, or the engine APIs the editor needs.'
runAs: inline
---

> ⚠️ **Gui refactor in progress:** `Fort.MG.Gui` is being rewritten with a clean-slate breaking API
> (phases 1–3 done; 4–6 pending). The editor's `EntityEditorSystem`/`Panels/`/`Fields/` still use the
> **old** Gui API (`Canvas.AddItem`, `Window.AddItem`, `StyleManager`, `Checkbox.OnCheckedChanged`,
> `TextBox.EditLabel`, `Dropdown.OnSelectionChanged`) and `Fort.MG.sln` does not build until phase 5
> migrates the consumers. See **`Fort.MG.Gui/PLAN.md`** and the fortmg-gui skill for the new API and
> the old-API → new-API mapping.

# Entity editor (Fort.MG.Editor)

The in-game template editor: browses, edits and saves the data-driven entity templates (see
fortmg-ecs-entities for the template format). Rules: AI_CONTEXT.md §18 (**the engine must never depend
on the editor**; the editor may depend on `Fort.MG.Engine`/`Fort.MG.Gui`, and `Fort.MG.Example` may
depend on the editor), §5 (editor design), §21 (follow-ups), §22 (minimize modified files).

Roots: `Fort.MG.Editor/{EntityEditorSystem.cs, EntityEditorSession.cs, README.md}`, `Fort.MG.Editor/Panels/`,
`Fort.MG.Editor/Fields/`. Its UI is built on `Fort.MG.Gui` (fortmg-gui skill) — this skill covers the
**editor**, not the widget toolkit.

## Key code

- `EntityEditorSystem.cs` — `EntityEditorSystem : EngineSystem`, `const Keys ToggleKey = Keys.F1`.
  Owns a private `Canvas`, a `List<EditorPanel>`, the `EntityEditorSession Session`, an
  `EditorPreview Preview`, and `bool IsOpen`.
  - `Init()` creates the canvas, adds the four panels (`ToolbarPanel`, `TemplateBrowserPanel`,
    `HierarchyPanel`, `InspectorPanel`, all at fixed positions) and the `EditorPreview` as a canvas
    item, then `Session.NewTemplate("untitled")` and `SetOpen(false)`.
  - `Update(t)` handles the F1 toggle, returns early while closed, otherwise updates the panels and
    `Canvas.Update(FortEngine.Time)`.
  - `RenderGui()` / `DrawGui()` call `Canvas.Render()` / `Canvas.Draw()` **only when open**, and the
    class doc is explicit: they must be called where **no `SpriteBatch` is active** (the same place a
    scene draws its canvas). The system is deliberately **not** an `IFortDrawableGui`, because the
    global `EngineSystemManager.DrawGui` pass runs inside an ambient batch.
  - `Toggle()` / `SetOpen(bool)` (`Canvas.IsVisible = open`).
- `EntityEditorSession.cs` — the document model (`sealed`): the working entity tree, the selection, a
  dirty flag and a YAML-snapshot undo/redo history.
  - **The working tree is detached from every scene**: it is built with `Entity.Create` and linked via
    `Entity.Parent`, never `Entity.Instantiate`, so editing cannot leak entities into the running game.
  - Surface: `Root`, `TemplateName` (registry name = lower-case file name), `TemplatePath`, `IsDirty`,
    `HasDocument`, `StructureVersion`, `SelectedEntity`/`SelectedComponent`, `CanUndo`/`CanRedo`,
    `event Action Changed`, `GetTemplateNames()`, `LoadTemplate(name)`, `Reload()`,
    `NewTemplate(name, path = null)`, `Save()`, `Commit()`, `Undo()`, `Redo()`, `Select(entity, component = null)`,
    `SetFieldValue(component, field, value)`, `SetEntityName(entity, name)`,
    `AddComponent(componentName)`, `RemoveComponent(component)`.
  - `StructureVersion` is bumped on structural changes (load/new/undo/add/remove/rename) but **not** on
    field edits, so panels rebuild only when they must and typing never destroys the widget being typed
    into. Undo/redo snapshots reuse the template serializer, so restore == save. Save writes
    `<AssetManager.ContentRoot>/templates/<name>.yaml` (falling back to `TemplatePath`).
- `Panels/EditorPanels.cs` — `abstract class EditorPanel` (`Window`, `virtual void Update()`), plus
  `ToolbarPanel`, `TemplateBrowserPanel` (`Refresh()`), `HierarchyPanel`, `InspectorPanel` — each takes
  the session and a position.
- `Panels/EditorPreview.cs` — the gizmo viewport for the working tree: click to select, drag to move.
- `Fields/ComponentFieldModel.cs` — `static ComponentFieldModel`: `GetFields(Type)`,
  `GetFields(string componentName)`, `GetComponentNames()` (→ `ComponentRegistry.GetAllComponentNames()`),
  `GetComponentTypeName(Type)`; it reuses `ComponentSerializer`'s discovery/naming rules and caches
  reflection results.
- `Fields/ComponentField.cs` — `sealed ComponentField` wrapping a `MemberInfo`: `Name`, `FieldType`,
  `IsEnum`, `MemberName`, `GetValue(component)` / `SetValue(component, value)` (through
  `ComponentSerializer.GetMemberValue`/`SetMemberValue`).
- `Fields/PropertyRow.cs`, `Fields/FieldWidgets.cs` — the type→widget mapping (bool → `Checkbox`,
  enum → `Dropdown`, numeric → `TextBox`, `Vector2`/`Vector3` → a numeric row, `Color` → swatch + RGBA
  boxes); types it cannot safely author are rendered read-only.
- Engine seams the editor depends on (all public **because of** the editor — keep them working):
  `ComponentSerializer.GetSerializableMembers/GetSerializationName/GetMemberType/GetMemberValue/SetMemberValue`,
  `EntitySerializer.SerializeEntityTemplates/DeserializeEntityTemplates/SerializeTemplates` +
  `CreateTemplateFromEntity`, `EntityDatabase.GetAllTemplateNames/GetTemplatePath`,
  `ComponentRegistry` (`GetAllComponentNames`, `GetTypeName`, `CreateComponent`).
- `Fort.MG.Editor/README.md` — the in-repo editor notes; keep it in sync if the UI changes.

## How it works

1. The game registers the system once (`FortEngine.RegisterSystem<EntityEditorSystem>()`); `Init()`
   builds the canvas, panels and preview, then starts on a blank `"untitled"` document with the editor
   closed so it consumes no input or frame time.
2. F1 toggles `IsOpen`; while closed, `Update` only checks the key and the draw calls are no-ops.
3. `TemplateBrowserPanel` lists `Session.GetTemplateNames()` (from `EntityDatabase`) and loads one with
   `Session.LoadTemplate(name)`; `NewTemplate` starts a fresh detached root.
4. `HierarchyPanel` walks `Root`; selecting sets `SelectedEntity`/`SelectedComponent`. `InspectorPanel`
   builds rows from `ComponentFieldModel.GetFields(...)` and writes back through
   `Session.SetFieldValue(...)`, which calls `Commit()` to push an undo snapshot.
5. `EditorPreview` draws the working tree as gizmos and drags entity positions. It is added as a
   **canvas item** (not a `Window`) so the canvas draws it after the windows and it never paints over
   the panels.
6. `Session.Save()` serializes the tree to a template file (`EntitySerializer`); the next process start
   picks it up through `EntityDatabase.MapFiles()`.

## Conventions & gotchas

- **Never build the working tree with `Entity.Instantiate`.** `Entity.Create` + `Parent` keeps it out of
  the scene; `Instantiate` would add it to `FortEngine.SceneManager.Scene.EntityManagerSystem` and it
  would start simulating. If an engine change makes this harder (e.g. requiring a collection for
  components to work), that is a design smell, not a reason to instantiate.
- **The editor's draw calls bypass the `IFortDrawableGui` pass on purpose.** `Canvas` owns a render
  target and issues its own `SpriteBatch.Begin/End`, while `EngineSystemManager.DrawGui` (reached from
  `FortEngine.Draw()`) runs inside an ambient batch — nesting is illegal. Call `RenderGui()`/`DrawGui()`
  from where the scene draws its canvas. Do not "fix" this by implementing the interface.
- **The `EngineSystem` API surface is narrower than AI_CONTEXT.md §5 claims**: there is no `DrawGui`
  virtual to override (see fortmg-engine-lifecycle) — that is why the editor exposes plain
  `RenderGui`/`DrawGui` methods the game calls.
- **`StructureVersion` is the anti-focus-reset mechanism.** Field edits must *not* bump it; structural
  changes must. Rebuilding panels on every keystroke is the bug this exists to prevent.
- **Template names are lower-case file names** and the mapping/cache in `EntityDatabase` is static, so a
  newly saved template may not appear until `TemplateBrowserPanel.Refresh()` / a restart re-maps the
  folder (and the templates folder must exist — `EntityDatabase.MapFiles()` logs
  `"Missing templates folder"`). See fortmg-ecs-entities.
- **Types the field model cannot safely author render read-only** (see `Fields/FieldWidgets.cs`); if you
  add a serializer feature, teach the widget map about it rather than letting the inspector silently
  drop the value.
- **Dependency direction is enforced by convention**: `Fort.MG.Editor` may reference the engine and the
  GUI, the engine must never reference the editor (§18), and `Fort.MG.Example` may reference both. When
  the editor needs a new engine capability, add a *public* seam in the engine and mention it in the
  fortmg-ecs-entities/fortmg-gui skills rather than reaching into internals.
- Editor work is not test-covered: AI_CONTEXT.md §21 lists the follow-ups (render real sprites in the
  viewport, cross-canvas input routing while the editor is open) — the preview currently draws gizmos,
  and widget input routing across the editor canvas and the game canvas is known to be incomplete.

## Entry points

- **Toggle/register**: `FortEngine.RegisterSystem<EntityEditorSystem>()` once; F1 toggles (or call
  `Toggle()` / `SetOpen(bool)`).
- **New panel**: subclass `EditorPanel` in `Panels/`, build its `Window` in the ctor, add it via
  `EntityEditorSystem.AddPanel(panel)` (private — you will be editing `Init()`), and drive refreshes
  from `Session.Changed` / `Session.StructureVersion` rather than per frame.
- **New field widget**: extend the type→widget mapping in `Fields/FieldWidgets.cs` and,
  if needed, the caching in `Fields/ComponentFieldModel.cs`.
- **New document operation**: add it to `EntityEditorSession` and call `Commit()` after mutations so
  undo/redo stays consistent.
- **Engine support for the editor**: expose a public method on `ComponentSerializer`/`EntitySerializer`/
  `EntityDatabase`/`ComponentRegistry` (the existing seams list above is the pattern).

## Verify

`dotnet build "X:/dev/Projects/Fort.MG/Fort.MG.sln" -c Debug` → 0 errors (baseline ~243 warnings; see
fortmg-build-verify). The editor needs a window, a canvas and a `GraphicsDevice`, so there is **no
headless probe**: verify by running `dotnet run --project Fort.MG.Example`, pressing F1, then
browsing/loading a template, editing a field, adding a component, dragging in the preview and
undoing — and say that is what you did. `EntityEditorSession`'s pure logic (load/save/undo round-trip
against `EntitySerializer`) is closer to testable but still touches `EntityDatabase`/file IO. There are
no tests.

Siblings: fortmg-ecs-entities, fortmg-gui, fortmg-rendering, fortmg-engine-lifecycle.
