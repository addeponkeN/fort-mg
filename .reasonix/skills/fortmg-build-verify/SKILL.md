---
name: fortmg-build-verify
description: 'Build & verify the Fort.MG engine solution — the one build command, the Directory.Build.props/sibling-repo layout, the fact that no test projects exist, and how to probe behavior with a throwaway project under _temp/. Use when building, verifying or reviewing any change in Fort.MG or Fort.'
runAs: inline
---

# Build & verify `Fort.MG.sln`

Durable docs: `X:/dev/Projects/Fort.MG/AI_CONTEXT.md` (architecture, §-referenced throughout) and
`AGENTS.md` (path + scratch policy). This skill covers the **mechanics of building and proving a
change**; every other `fortmg-*` skill defers here for its verify step.

## What is in the solution

`Fort.MG.sln` — 18 projects + 3 solution folders (`Fort`, `ThirdParty`, `Tools`). All `net10.0`
unless noted:

| Group | Projects |
|---|---|
| Core wrapper | `Fort.MG` |
| Engine | `Fort.MG.Engine` |
| Mid-layer libraries | `Fort.MG.Extensions`, `Fort.MG.Gui`, `Fort.MG.Assets`, `Fort.MG.Assets.Data`, `Fort.MG.Network.Messages` |
| Content pipeline | `Fort.MG.PipelineExtension` (build-time), `Fort.MG.PipelineExtensionReaders` (runtime) |
| Top layer | `Fort.MG.Network`, `Fort.MG.Editor`, `Fort.MG.Example` (`Exe`) |
| From the sibling `Fort` repo | `Fort.Utility`, `Fort.Network`, `Fort.TexturePacker`, `Fort.Network.SourceGen` (**netstandard2.0**, Roslyn component) |
| From `X:\dev\Clones\Nopipeline` | `Nopipeline`, `Nopipeline.Task` |

**`Fort.MG.Core` is not in the solution.** The folder and `.csproj` exist, reference `Fort.Utility`,
and contain zero source files; nothing references them. It is a known/vestigial issue
(AI_CONTEXT.md §9.2) — do not "fix" it unprompted, and do not treat it as a build target.

Every project **does** get `Directory.Build.props` from the repo root: `net10.0`, `ImplicitUsings`,
`Nullable`, and `PackageReference MonoGame.Framework.DesktopGL 3.8.4`. This is the big structural
difference from the `Fort` repo, which has **no** `Directory.Build.props` and declares
`TargetFramework`/`Nullable`/`ImplicitUsings` per `.csproj` — a csproj copied between the two repos
silently changes meaning.

## Build

```bash
dotnet build "X:/dev/Projects/Fort.MG/Fort.MG.sln" -c Debug
```

Run from `X:/dev/Projects/Fort.MG` (or pass the absolute `.sln` path as above).

**Baseline is 0 errors but ~243 warnings.** Verified in this repo: `243 Warning(s)` / `0 Error(s)`,
about 5 s. This is *not* the clean-build bar the `Fort` repo has (`Fort.sln` builds 0/0 — see the
`fort-build-verify` skill). Consequences:

- The bar here is **0 errors**, not 0 warnings. Do not claim you "fixed" warnings, and do not clean
  up unrelated ones — AI_CONTEXT.md §22 says avoid cosmetic refactors.
- Warnings are dominated by nullable diagnostics (`CS8602/CS8603/CS8618/CS8714` in
  `EntitySystem/Parsing/*`, `TilemapEngine/TileMap.cs`, `Systems/PerformanceMetricsSystem.cs`) and by
  `Fort.MG.Example`. A new warning of *your* kind is still worth reading — just do not mistake the
  existing noise for a regression you caused.

Building `Fort.MG.sln` also builds the four `Fort` projects referenced from `..\Fort\...`, so a
change to a `Fort.Utility`/`Fort.Network` public API is covered by this same command.

## There are no tests — do not pretend otherwise

Neither `Fort.MG.sln` nor `Fort.sln` contains a test project, and AI_CONTEXT.md §20 says do not add
one or add test-dependent workflows unless explicitly asked. "Verified" here means:

1. `dotnet build "X:/dev/Projects/Fort.MG/Fort.MG.sln" -c Debug` → 0 errors, **and**
2. when the change is behavioral, something actually exercised the changed code (see below).

If you only compiled, say exactly that. Never imply a test suite ran.

## Probing behavior with `_temp/`

Every repo has a gitignored `_temp/` folder (`X:/dev/Projects/Fort.MG/_temp`,
`X:/dev/Projects/Fort/_temp` — both exist) and it is the **only** sanctioned scratch location. Never
use `%TEMP%` / `%TMP%` / `/tmp` or a tracked path: the workspace hook
`.reasonix/hooks/restrict-paths.js` (wired as a blocking `PreToolUse` hook in
`.reasonix/settings.json`) denies them, and it is a **policy check, not a sandbox** — do not route
around a denial; ask instead, or set `REASONIX_PATH_GUARD=off` only if the guard itself is wrong
(AGENTS.md). Hooks are read when a session is constructed, so restart Reasonix after editing
`.reasonix/settings.json`.

Recipe (the `Fort`-side twin lives in the `fort-build-verify` skill):

1. `_temp/probe/probe.csproj` — `OutputType Exe`, `net10.0`, `Nullable`/`ImplicitUsings` enabled,
   `<ProjectReference>` to the project under test (e.g.
   `../../Fort.MG.Engine/Fort.MG.Engine.csproj`, plus `../../Fort/Fort.Utility/Fort.Utility.csproj`
   when needed).
2. `_temp/probe/Program.cs` — the actual exercise and assertions. A csproj with `OutputType Exe` and
   no `Program.cs` fails at `dotnet run` with no entry point.
3. `dotnet run --project _temp/probe -c Debug`.

**Hard limit: most engine code cannot be probed headlessly.** `Scene`, `EntityManager`, rendering,
GUI and the asset loaders all assume an initialized MonoGame `GraphicsDevice`/`SpriteBatch`, and
AI_CONTEXT.md §14 says those may only be touched on the main thread of a running game. Realistic
options:

- pure/data-path types — `Fort.Utility`, `EntitySystem/Parsing/*` (YAML round-trips through
  `EntitySerializer`/`EntityDatabase`), `TilemapEngine`, `JsonConverters`/`YamlConverters`, math/RNG
  helpers — probe these in `_temp/`;
- everything else — compile-verify only, plus a manual run of
  `dotnet run --project Fort.MG.Example` if the change is observable in the demo game.

Say which of the two you did. `_temp/` is not part of the solution, so `dotnet build Fort.MG.sln`
ignores the probe. Never add a probe to the `.sln`; a probe is not a deliverable. `dotnet sln add`
rewrites far more of the file than you expect — an altered/reordered `.sln` is a review smell.

## Cross-repo and external path dependencies

- `Fort.MG` consumes `Fort` through **relative** `ProjectReference` paths (`..\Fort\...`), so both
  repos must be checked out as siblings. No second build command is needed — `Fort.MG.sln` already
  includes and builds those four projects.
- `Fort.MG.sln` additionally references `..\..\Clones\Nopipeline\Nopipeline\...`, a sibling repo
  **outside** both workspaces (present at `X:\dev\Clones\Nopipeline`). Known,
  machine-specific layout dependency (AI_CONTEXT.md §9.1). §20 is explicit: **leave it as-is, do not
  fix or work around it** — if a build failure originates there, report it rather than patching.

## Content build (only when content changes)

`Fort.MG.Example` runs the MonoGame content build against `Fort.MG.Example/content/Content.mgcb`,
which has two non-obvious prerequisites (targets in `Fort.MG.Example/Fort.MG.Example.csproj`):

- `RestoreContentBuilderTool` (`BeforeTargets=PrepareContentBuilder`) runs `dotnet tool restore` in
  the project dir. MGCB is invoked as `dotnet mgcb`, resolved from
  `Fort.MG.Example/.config/dotnet-tools.json` (`dotnet-mgcb` 3.8.4.1). Without it the content build
  fails with MSB3073 / "Run dotnet tool restore".
- `SyncContentPipelineExtension` builds `Fort.MG.PipelineExtension` from source and copies it (plus
  `RectpackSharp.dll`) next to `content/` — `Content.mgcb` references
  `content/Fort.MG.PipelineExtension.dll`, a build output rather than a checked-in binary (which is
  why `Fort.MG.Example/content/Fort.MG.PipelineExtension.dll` shows as dirty in `git status`).

So verify a content change by building the solution (or `Fort.MG.Example`) and confirming the
content step succeeded — and read `git status`, because that `content/*.dll` is rewritten whenever
the extension is regenerated.

## Reporting

State the exact command and paste the tail of the output (the `N Warning(s)` / `N Error(s)` lines) —
do not claim success without it. If a command was denied by the path guard or the sandbox, say so
instead of silently substituting a different approach. Check `git status --short` before finishing:
scratch under `_temp/` must be gone, and nothing but your intended files should be modified.

Siblings: fortmg-core-runtime, fortmg-engine-lifecycle, fortmg-ecs-entities, fortmg-rendering,
fortmg-tilemap, fortmg-gui, fortmg-assets-pipeline, fortmg-networking, fortmg-editor.
For `Fort`-repo-only work use the `fort-build-verify`, `fort-add-utility-helper` and
`fort-add-netdata-message` skills instead.
