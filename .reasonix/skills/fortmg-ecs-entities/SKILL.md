---
name: fortmg-ecs-entities
description: 'Entity/component model and the data-driven entity-template pipeline: Entity/Component/BaseObject/Transform, EntityManager/EntityCollection/EntityRegistry, EntityDatabase/EntitySerializer/ComponentSerializer YAML templates, Json/Yaml converters. Use when creating entities or components, or editing entity-template YAML.'
runAs: inline
---

# Entities & components

The data model is a lightweight entity/component tree (AI_CONTEXT.md §17: `EntitySystem` owns entity
lifetime, hierarchy, component updates and scene object management — **not** rendering, assets,
networking or UI). Roots: `Fort.MG.Engine/EntitySystem/**` (incl. `Parsing/`),
`Fort.MG.Engine/JsonConverters/`, `Fort.MG.Engine/YamlConverters/`.
Rules: AI_CONTEXT.md §13 (never change the entity lifecycle), §19 (lifecycle guarantees),
§12 (avoid reflection after startup).

## Key code

- `EntitySystem/Entity.cs` — **contains two classes**: `BaseObject` (line 6) and `Entity` (line 59).
  - `BaseObject`: `Inited`, `InitedFirstFrame`, `Enabled`, `MarkedForDestroy`, `HasDestroyed`; virtuals
    `Init()` (once, on creation), `Start()` (first frame), `Update(IGameContext)`, `Destroy()`,
    `DrawGizmos()`, internal `UpdateFirstFrame(t)`. `Update` itself fires `Start()` when
    `InitedFirstFrame` is false — that is the whole first-frame mechanism.
  - `Entity`: `Id` (`EntityId`), `Type` (`EntityType`), `Name`, `Parent` (connect/disconnect with
    child-list bookkeeping), `Components` (`List<Component>`), `Transform`, `_children` (lazy),
    internal `_collection`. API: `GetComponent<T>()`, `GetComponent<T>(string name)`,
    `AddComponent<T>()`, `AddComponent(Component)`, internal `AddComponentViaSerializer`,
    `RemoveComponent`, `Init/Start/Destroy` (`Destroy` cascades to children), `OnDestroyed`,
    `Update`, `DrawGizmos`, `GetChildren()`, `Free()`, internal `Spawn()`/`SetupTransform()`.
    Statics: `Create<T>()`, `Create()`, `Instantiate<T>()`, `Instantiate()`, `Instantiate(Entity, EntityManager? target = null)`.
- `EntitySystem/Component.cs` — `abstract class Component : BaseObject`; `Id` from a **static**
  `_idPool` counter (starts at 1, never returned), `Name`, `Entity`, `Transform => Entity?.Transform`;
  `OnAdded()`/`OnDestroyed()`; `static Create<T>()` (`new T()` + `Init()`); `AddComponent<T>()`/
  `GetComponent<T>()` forwarders to `Entity`; internal `OnBeforeSerialize()`/`OnAfterDeserialize()`.
- `EntitySystem/Transform.cs` — `Transform : Component`; local/world `Vector3` with lazy
  `CalculateWorldPosition()` (dirty-flag + propagation to children), `Position`/`Position3`/`LocalPosition`/
  `LocalPosition3`, `Size` (`Vector2`), `Parent => Entity.Parent?.Transform`.
- `EntitySystem/EntityCollection.cs` + `BasicEntityCollection.cs` — the interface plus the concrete
  collection (also home of the **interfaces** `IFortRenderable`, `IFortDrawableGui`, `IFortDrawable`).
  `BasicEntityCollection`: `IdPool16S` id allocation, `Entities`, `_newEntities`/`_initedEntities`
  staging, `_renderables`, `Add`, `Remove`, `Update`, `GetComponent<T>`, `Get(name)`,
  `GetRenderables()`, `AddRenderable`/`RemoveRenderable` (each calls
  `OwningScene?.RenderPassManager.MarkDirty()`), `DrawGizmos`.
- `EntitySystem/EntityManager.cs` — `EntityManager : EngineSystem, IEntityManager` with an
  **`internal`** constructor taking an `EntityCollection` (the `Scene` builds it); `Collection`,
  `Add`, `Remove`, `SetEntityCollection`, `Update`, `GetComponent<T>`, `GetEntity(name)`,
  `GetRenderables()`, `DrawGizmos`.
- `EntitySystem/EntityRegistry.cs` — static template name ↔ `byte` type id ↔ template file path:
  `RegisterTemplate(name, filePath)`, `GetTypeForName`, `GetNameForType`, `GetFileForName`,
  `AllRegistered`.
- `EntitySystem/Parsing/` — the data-driven template pipeline:
  - `EntityDatabase` (static): `TemplatesFolderName = "templates"`, `LoadEntity(name)`,
    `LoadEntityTemplate(name)`, `Instantiate(name)`, `GetAllTemplateNames()`, `GetTemplatePath(name)`.
  - `EntitySerializer` (static): `SaveEntityTemplates`, `SerializeEntityTemplates`,
    `SaveEntityTemplate`, `SerializeTemplates`, `LoadEntityTemplates`, `DeserializeEntityTemplates`,
    `LoadEntityTemplate(...)`, `CreateEntityFromTemplate(EntityTemplate)`, `CreateTemplateFromEntity(Entity)`.
  - `ComponentSerializer` (static): `SerializeComponentToDict`, `DeserializeComponentFromDict`,
    and the reflection seams `GetSerializableMembers(Type)`, `GetSerializationName(MemberInfo)`,
    `GetMemberType`, `GetMemberValue`, `SetMemberValue` (used by `Fort.MG.Editor`).
  - `ComponentRegistry` (static) + `ComponentNameAttribute`: `RegisterComponent<T>()`,
    `RegisterComponent(string, Type)`, `GetComponentType`, `GetTypeName`, `CreateComponent(...)`
    overloads, `GetAllComponentNames/Types`, `IsRegistered`.
  - `DataRegistry`/`DataObject`/`DataLoader` (`DataFolderPath = "dataobjects"`),
    `EntityTemplate` (`Version`, `Name`, `Extends`, `Transform`, `Components`, `Children`),
    `TransformData`, `SerializeAttribute` (`Name`), `YamlSerializationFactory`.
- `JsonConverters/` + `YamlConverters/` — custom converters for `Color`, `Rectangle`, `Vector2`,
  `SpriteRegion`, and (YAML) cross-referenced data objects.
- `Scenes/SceneExtensions.cs` — `scene.GetComponent<T>()` looks a component up scene-wide.

## How it works

1. **Create** — `Entity.Create()` → `new Entity()` → `Spawn()` (resets parent/destroy flags and calls
   `SetupTransform()`, which creates a `Transform` and adds it as `Components[0]`) → `Init()`.
   `Entity.Create<T>()` then adds component `T`.
2. **Instantiate** — `Entity.Instantiate()` = `Create()` + `Instantiate(ent, target)` where
   `target ??= FortEngine.SceneManager.Scene.EntityManagerSystem`; this adds it to the collection
   (allocates an `Id`) and recursively instantiates not-yet-instantiated children. `_isInstantiated` is
   the guard. `Create` (no instantiate) is the editor/serializer path — it does **not** enter a scene.
3. **First frame** — `BasicEntityCollection.Update` takes entities from `_newEntities`, calls
   `UpdateFirstFrame` (→ `Start()`), then moves them to `_initedEntities`.
4. **Per frame** — `Entity.Update` → `Transform?.Update(t)` → first-frame sweep over components →
   destroy sweep (`RemoveComponent` for `MarkedForDestroy`) → `c.Update(t)` for enabled components.
5. **Destroy** — `Destroy()` sets `MarkedForDestroy` (and cascades to children); the collection removes
   it on a later `Update` → `OnDestroyed()` (which `OnDestroyed`s components, unregisters the
   renderables and clears `Components`). §19: removed next frame; `Draw()` is never called after it.
6. **Templates** — YAML under `Path.Combine(AssetManager.ContentRoot, EntityDatabase.TemplatesFolderName)`
   (`TemplatesFolderName` defaults to `"templates"`, scanned **recursively** for `*.yaml`) →
   `EntityTemplate` (with `Extends`, `Components`, `Children`) →
   `EntitySerializer.CreateEntityFromTemplate` builds the entity using
   `AddComponentViaSerializer` (init/`OnAdded` are deferred until every component is attached) →
   `EntityDatabase.Instantiate(name)` is the one-liner. Members are discovered by `[Serialize]`
   (`SerializeAttribute`, optional alias name) or the `YamlMember(Alias = ...)` attribute (see
   `Sprite`). That folder does **not** exist in `Fort.MG.Example/content` today: `MapFiles()` logs
   `Logger.Error("Missing templates folder: …")` and nothing is mapped until it is created.

## Conventions & gotchas

- **`GetComponent<T>()` (no name) only matches components whose `Name` is null/empty.** The
  implementation requires `string.IsNullOrEmpty(comp.Name)`; a component created with a name is
  invisible to it. Use `GetComponent<T>(name)` for named components (and note that the name match is
  `OrdinalIgnoreCase`).
- **`Components[0]` is always the `Transform`** (added by `SetupTransform` before `Init`). Code that
  assumes index 0 is a gameplay component is wrong — `Entity.ToString()` itself reads `Components[1]`.
- **`Entity.Instantiate()` needs a live scene.** The default target is
  `FortEngine.SceneManager.Scene.EntityManagerSystem`, so calling it with no active scene NREs — use the
  `Instantiate(entity, target)` overload (that overload exists for the editor/serializer path).
- **Component behaviour is exception-swallowed per entity.** `BasicEntityCollection.Update` wraps
  `e.Update(t)` in `try/catch` and only `Logger.Error`s; one throwing entity will not stop the frame,
  so a broken component degrades quietly instead of crashing — watch the log.
- **Component ids come from a static counter** and are never reused; ids are therefore only unique
  within a process run, never stable across runs. Do not persist them.
- **`AddComponent` registers a renderable only if the entity is already in a collection**
  (`_collection?.AddRenderable`). Adding an `IFortRenderable` component to a not-yet-instantiated
  entity relies on `BasicEntityCollection.Add` picking it up from `ent.Components` later.
- **Adding/removing a component does not re-sort the render buckets by itself** — the collection marks
  the scene's `RenderPassManager` dirty, but per-frame `DrawLayer` changes do not (see the
  fortmg-rendering skill).
- **Template names are the lower-cased file name**, so two template files with the same file name in
  different subfolders of the templates folder collide (the later directory scan overwrites
  `MappedFiles`), and `MapFiles`/the template `Cache` are **static**: a mapping or parsed template
  stays in memory for the process lifetime, so edits on disk are not picked up without a restart.
  `LoadEntityTemplate` also takes only `[0]` of the file's template list.
- **In Release builds a template whose file was not mapped yet returns an empty path** —
  `MapFiles()` re-scan on miss is `#if DEBUG` only, so `EntityDatabase.LoadEntity(name)` on a
  cold mapping leads to `FileNotFoundException` from `LoadEntityTemplate("")`. Create the templates
  folder and load the database before use (see fortmg-build-verify for the Debug/Release difference).
- **Do not change the entity lifecycle or update order** — AI_CONTEXT.md §13 forbids it explicitly,
  and §22 says preserve the architecture and minimize modified files.
- **Reflection is startup-only** (§12): the `Parsing/` registries scan types/members, which is fine at
  load time but must not run per frame.
- `Entity`/`Component`/`Transform` are used by `Fort.MG.Network` (`NetComponent`) — check the
  fortmg-networking skill before changing their shapes.

## Entry points

- **New component**: `public class X : Component` with `[Serialize]` public fields/properties; give it
  an `IFortRenderable` implementation if it draws (fortmg-rendering skill). For it to be usable in
  templates/editor, register it (`ComponentRegistry.RegisterComponent<X>()`), and add it with
  `entity.AddComponent<X>()` / `Entity.Create<X>()`.
- **New entity in a scene**: `Entity.Instantiate<MyComponent>()` (or `Entity.Create()` +
  `AddComponent` + `Instantiate(entity)`), then `Parent`/`AddChild()` for hierarchy.
- **New template**: add a `*.yaml` `EntityTemplate` file under
  `Path.Combine(AssetManager.ContentRoot, EntityDatabase.TemplatesFolderName)` (create the folder
  first, and keep file names unique); load with `EntityDatabase.LoadEntityTemplate(name)` /
  `Instantiate(name)`. `MapFiles()` registers each file via `EntityRegistry.RegisterTemplate` for you
  — call that directly only for templates that do **not** live in the templates folder.
- **Serialize an existing entity tree**: `EntitySerializer.SerializeEntityTemplates(entities)` /
  `CreateTemplateFromEntity(entity)`; the editor uses the same seams.
- **Register gameplay data objects**: `DataObject` + `DataLoader.Load<T>(name)` with files under
  `DataFolderPath` (`dataobjects`).

## Verify

`dotnet build "X:/dev/Projects/Fort.MG/Fort.MG.sln" -c Debug` → 0 errors (baseline ~243 warnings; see
fortmg-build-verify). The `Parsing/` layer is mostly pure data and **can** be probed from a `_temp/`
console project (build an `EntityTemplate`, serialize it with `EntitySerializer.SerializeTemplates`,
deserialize with `DeserializeEntityTemplates`, compare); `Entity`/`Component`/`EntityManager`
behaviour needs a scene and therefore a `GraphicsDevice`, so it is compile-verify + a manual
`dotnet run --project Fort.MG.Example` only. There are no tests — say exactly what you ran.

Siblings: fortmg-engine-lifecycle, fortmg-rendering, fortmg-editor, fortmg-networking, fortmg-tilemap.
