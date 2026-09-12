---
name: fortmg-networking
description: 'Networking: Fort.Network (NetBase/NetServer/NetClient, MessageFactory, MessageListener, [NetData] source generation), Fort.MG.Network.Messages, and the Fort.MG.Network glue (FortGameServer/ServerScene/NetEntityManager/ClientNetManager). Use when adding wire messages or changing client/server session, entity sync, or threading.'
runAs: inline
---

# Networking

Two repos meet here: `Fort.Network` (+ `Fort.Network.SourceGen`) provides transport, message
registration and dispatch; `Fort.MG.Network` + `Fort.MG.Network.Messages` provide the game-level glue.
Rules: AI_CONTEXT.md §11 (a server must host several isolated lobbies in one process),
§14 (main thread owns scenes/entities; networking is a background thread), §9.4/§9.6 (wire ids and the
poll thread), §20 (treat those as tracked issues — don't fix unprompted).

Roots: `X:/dev/Projects/Fort/Fort.Network/`, `Fort.MG.Network.Messages/Messages.cs`,
`Fort.MG.Network/*.cs`.

## Key code

- `Fort/Fort.Network/` — `IMessage : INetSerializable`, `NetDataAttribute`, `MessageFactory`
  (reflection-scans assemblies for `IMessage` structs, assigns each a `byte` id, builds constructors
  via `DynamicMethod`), `MessageListener : IMessageListener, IDisposable` (`Sub<T>`/`UnSub<T>`, a
  dedicated background `Thread` polling `NetManager.PollEvents()` at `PollFrequency`),
  `NetServer.cs` holding `ConnectionState`, `NetEvents` (`OnPeerConnected`/`OnPeerDisconnected`
  delegates), `abstract NetBase`, `NetServer : NetBase` and `NetClient : NetBase`.
- `Fort/Fort.Network.SourceGen/MessageSourceGenerator.cs` — the legacy `ISourceGenerator` that emits
  `Serialize`/`Deserialize` for `[NetData] partial struct`s. The full rules (partial + attribute +
  namespace, fields only, primitive type switch, enum/Nullable pitfalls, append-only byte ids) are in
  the `fort-add-netdata-message` skill — read it before adding a message.
- `Fort.MG.Network.Messages/Messages.cs` — the game's wire contract, five structs:
  `EntitySpawnMessage` (`EntityId Id`, `EntityType Type`, `NetPosition Position`),
  `EntityRemoveMessage` (`EntityId Id`), `EntityPositionMessage` (Id + NetPosition),
  `EntityPositionSmoothMessage` (Id + NetPosition), `EntityStateMessage` (`EntityId Id`, `byte State`
  — the enum is sent as its underlying `byte`).
- `Fort.MG.Network/FortGameServer.cs` — `GameServerConfig { Version = 1, Name = "Fort",
  Port = 27150, TickRate = 60 }` and `FortGameServer`: virtuals `Configure(GameServerConfig)`,
  `Initialize()`, `OnSessionAdded(Session)`; `Run()` (redirects `Logger.LogFn`, installs
  Ctrl+C/ProcessExit shutdown, `new NetServer(); Net.Start(Config.Port)`, `Initialize()`,
  `CreateSession()`, blocks on a `CancellationTokenSource`), `AddSession`/`CreateSession`,
  `SendMessage<T>(T, NetPeer)` / `(T, IEnumerable<NetPeer>)`.
- `Fort.MG.Network/FortGameServer.cs` → `Session` (same file) — one **background thread** per session:
  `_fixedDeltaTime = 1/TickRate`, `MaxDeltaTime = 0.0166f`, `MaxTicksPerFrame = 5`, fixed-step
  accumulator with `Thread.Sleep` pacing; `Start(ct)`, `Stop()`, `CompletionTask`, `SetScene(ServerScene)`
  (`Scene.Attach(this); Init(); LoadContent()`), `Listener` (= `Server.Listener`), internal
  `RunLoop` → `ProcessMessages()` (`Server.Net.Update()`) then `Scene.Update(gt)` with a
  `ServerGameContext`.
- `Fort.MG.Network/ServerScene.cs` — `ServerScene : BaseScene` (the scene *without* camera/entity
  manager/canvas/render target), `Listener`, `InitNetEntities(IEntityFactory factory)`,
  protected `Send<T>`/`Broadcast<T>`.
- `Fort.MG.Network/NetEntityManager.cs` — `IEntityFactory { Entity Create(EntityId, EntityType); }`,
  `OnEntitySpawn`/`OnEntityRemove` delegates, `NetEntityManager : IDisposable` subscribing to
  `EntitySpawnMessage`/`EntityRemoveMessage` through `IMessageListener.Sub<T>`, mapping
  `EntityId → Entity` (`_entitiesById`), `GetEntity<T>(id)`, events `EntitySpawned`/`EntityRemoved`,
  `Dispose()` unsubscribing.
- `Fort.MG.Network/ClientNetManager.cs` — `ClientNetManager : EngineSystem` wrapping a `NetClient`:
  `Listener`, `State`, `OnConnected`/`OnDisconnected`, `Connect()` / `Disconnect()`,
  `SendMessage<T>(T)`.
- `Fort.MG.Network/ServerGameContext.cs` — `IGameContext` implementation with settable time, used to
  drive `Scene.Update` on the session thread. `NetComponent.cs` — `NetPosition : Component` (empty stub).

## How it works

1. **Messages** — declare a `[NetData] partial struct` with public fields in
   `Fort.MG.Network.Messages`; the generator emits `Serialize`/`Deserialize`. `MessageFactory`
   registers them (see the gotcha below) and assigns byte ids.
2. **Server** — subclass `FortGameServer`, override `Configure`/`Initialize`/`OnSessionAdded`; each
   `Session` runs its own fixed-step thread that pumps `NetServer.Update()` and advances its
   `ServerScene`. `ServerScene.InitNetEntities(factory)` instantiates the entity-sync layer, and
   `Send`/`Broadcast` write to peers.
3. **Entity sync** — the sender writes `EntitySpawnMessage`/`EntityRemoveMessage`; the receiver's
   `NetEntityManager` turns them into `IEntityFactory.Create(EntityId, EntityType)` calls, tracks them
   in `_entitiesById`, and raises `EntitySpawned`/`EntityRemoved` so the game can attach components.
   Position messages carry `NetPosition`; `NetPosition : Component` is where a game would keep synced
   transform state.
4. **Client** — register `ClientNetManager` as an engine system, call `Connect()`, subscribe to
   `Listener.Sub<T>(...)`, and send with `SendMessage<T>(...)`. Dispatch happens on the main/update
   thread because `MessageListener.Update()` drains a thread-safe queue filled by the poll thread.

## Conventions & gotchas

- **Wire ids are append-only.** `MessageFactory` assigns `byte` ids by iterating `assembly.GetTypes()`
  with no ordering guarantee and no protocol version check (AI_CONTEXT.md §9.4) — reordering, renaming
  or removing a message, or reordering its fields, silently corrupts the protocol. The id space is a
  `byte` with no bounds check, so the 256th message wraps. Details and the verification steps live in
  the `fort-add-netdata-message` skill; the `Session`/client pair ships a `GameServerConfig.Version`
  but nothing validates it on connect.
- **Sessions share one `MessageListener`.** `Session.Start` does `Listener = Server.Listener`, i.e.
  every session subscribes to the *same* listener from the same `NetServer`. With the §11
  multi-lobby goal in mind, a spawn message will be dispatched to every session's `NetEntityManager`
  handler, not just the owning lobby. Treat per-lobby isolation as unfinished work, and ask before
  restructuring it.
- **`ClientNetManager.Connect()` hard-codes `("localhost", 27150, "gammerslame")`** and subscribes
  `_client.ConnectedEvent`/`DisconnectedEvent` inside `Connect()`, so calling `Connect()` twice
  double-subscribes the handlers (duplicate `OnConnected` invocations). The `27150` matches
  `GameServerConfig.Port`; the connection key does not come from config anywhere.
- **`NetEntityManager` indexes `_entitiesById` directly** in `GetEntity<T>`/`OnEntityRemoveMessage`/
  `RemoveEntity`, so an unknown `EntityId` throws `KeyNotFoundException` rather than returning null —
  a message for an entity this side has not spawned is a crash path.
- **`NetEntityManager._registeredEntities` is unused**, and `ServerScene.Init`/`LoadContent`/`Update`
  are empty passthroughs (the class is a stub awaiting real lobby logic).
- **The session loop owns its own thread model**: `Session.Stop()` only clears a `volatile bool`; the
  thread exits at its next loop check, `Logger.Error`s and swallows any exception in
  `RunLoop` (the `finally` still completes the `CompletionTask`). `FortGameServer.Shutdown` waits at
  most 5 s for sessions. Do not touch `GraphicsDevice`/`SpriteBatch`/scene-entity state from a
  session thread unless the code is written for it (§14).
- `MessageListener`'s poll thread is a raw `Thread` with no `CancellationToken`/`Join` (AI_CONTEXT.md
  §9.6) — mention it if you touch start/stop lifecycle, don't silently rewrite it.
- `Fort.MG.Network` depends on `Fort.MG.Engine` (§18 allows this; the engine must never depend on
  `Fort.MG.Network`).
- Registering the message assemblies is the classic failure: only the declaring assembly that got
  scanned is usable (see `fort-add-netdata-message` §4, which records that
  `Fort.MG.Network.Messages` is currently **not** registered anywhere). Verify rather than assume.

## Entry points

- **Add a wire message**: follow the `fort-add-netdata-message` skill (partial struct, public fields,
  primitives or nested serializable types, append-only, and confirm the assembly is registered);
  consume with `Listener.Sub<T>((msg, type, peer) => ...)`.
- **Server**: `class Game : FortGameServer` + `Configure`/`Initialize`/`OnSessionAdded`;
  `CreateSession()`, then `session.SetScene(new MyServerScene())`; `ServerScene` gets
  `InitNetEntities(new MyEntityFactory())`.
- **Client**: `FortEngine.RegisterSystem<ClientNetManager>()`, `ClientNetManager.Connect()`,
  subscribe to `OnConnected`/`OnDisconnected` and message handlers.
- **Entity sync**: implement `IEntityFactory.Create(EntityId, EntityType)` (the consuming game owns
  this — in the CastleSieger game it lives in `CastleSieger.Shared/EntityFactory.cs`, a different repo)
  and hook `EntitySpawned`/`EntityRemoved` to build/destroy entities.

## Verify

`dotnet build "X:/dev/Projects/Fort.MG/Fort.MG.sln" -c Debug` → 0 errors (baseline ~243 warnings; see
fortmg-build-verify). There are **no tests** and no test harness; a two-process round trip is the only
real behavioural check (run the server host and `ClientNetManager` against each other), and
`MessageListener`/`MessageFactory` can be exercised in a `_temp/` console probe for
serialize/deserialize symmetry. If you changed the generator, rebuild `Fort.Network.SourceGen` first
and read `dotnet build -v normal` for its `GEN001`/`GEN002` diagnostics. State exactly what you ran —
compiling a message does not prove it round-trips.

Siblings: fortmg-ecs-entities, fortmg-engine-lifecycle, fortmg-build-verify.
`Fort`-repo networking internals: use the `fort-add-netdata-message` and `fort-build-verify` skills.
