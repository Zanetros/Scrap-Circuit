---
name: scrap-circuit-workflow
description: >-
  High-confidence engineering and verification workflow for Scrap Circuit (Unity 6).
  Use when adding new gameplay features, weapon modules, enemies, UI, refactors,
  or turning bug fixes into deterministic checks and EditMode tests.
---

# Scrap Circuit — High-Confidence Engineering Workflow

Based on the inverted trust pyramid: invest first in deterministic constraints (assemblies, static checks, compiler, tests), then runtime verification, and keep prose minimal.

## 1. Before Editing (Minimize Token Spend)
1. Run `.\Tools\sc.cmd map` once to see assemblies, scripts, scenes, prefabs, data, and UI assets.
2. Run `.\Tools\sc.cmd api <AssemblyOrClass>` to inspect public contracts and events without reading full files.
3. Only read the exact line ranges you need to change.

## 2. Implementation Standards
- Respect the `.asmdef` DAG (`.\Tools\sc.cmd graph`). Communicate upward via C# `event Action<...>` or `Core` interfaces (`IDamageable`, `IAimProvider`, `IMassProvider`), never downward/sideways concrete dependencies.
- Keep MonoBehaviours `sealed` unless designed for inheritance (`WeaponModuleBase`).
- Do not add narrative comments explaining what code does; let names and types carry intent.
- Prefer pure C# state helpers or small focused components so logic is testable in EditMode.

## 3. Turning Fixes into Permanent Guardrails ("Weeding the Garden")
Whenever a bug or anti-pattern is fixed:
- If it is a structural/pattern mistake (e.g., forbidden API, bad dependency, stale pattern), add a rule to `Tools/check.ps1`.
- If it is a gameplay/state invariant (e.g., health bounds, cooldowns, wave counts, socket limits), add an NUnit test under `Assets/_Project/Tests/EditMode/`.

## 4. Verification Loop
1. Run `.\Tools\sc.cmd check` (runs assembly DAG check, anti-pattern lint, comment hygiene, file-size budget, and `dotnet build` on `Core`/`Combat`).
2. When Unity Editor / Unity MCP is running:
   - Trigger script compilation and confirm 0 console errors.
   - Run EditMode tests (`ScrapCircuit.Tests.EditMode`).
   - For visual/UI/gameplay changes, capture a Play Mode screenshot or state log as verification evidence.
