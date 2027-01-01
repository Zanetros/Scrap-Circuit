# Scrap Circuit — Agent Operating Guide

Unity 6 (`6000.3.24f1`) isometric action roguelite. Keep context small; rely on deterministic tools over guesswork.

## Token-Saving Workflow (Mandatory)
1. **Orient in 1 call**: Run `.\Tools\sc.cmd map` instead of recursive directory scans.
2. **Read APIs before implementations**: Run `.\Tools\sc.cmd api <Filter>` to inspect public types/members before opening large `.cs` files.
3. **Verify deterministically**: Run `.\Tools\sc.cmd check` after every C# or `.asmdef` change. Fix all `[ERR]` items before finishing.
4. **Art Direction (Mandatory for all visual assets)**: Before creating or editing any concept art, 3D model, texture, material, enemy, environment, prop, VFX, or UI asset, ALWAYS read `Concepts/ART_DIRECTION.md` to enforce consistent style, palette, silhouettes, and modular coupling standards.

## Architecture & Assembly DAG (Enforced by `Tools/check.ps1`)
- `Core` -> (none)
- `Combat` -> `Core`
- `Circuit` -> `Core`, `Combat`, `Unity.InputSystem`
- `Enemies` -> `Core`, `Combat`, `Unity.AI.Navigation`
- `Arena` -> `Core`, `Enemies`, `Unity.AI.Navigation`, `Unity.InputSystem`
- `Character` -> `Core`, `Combat`, `Circuit`, `Unity.InputSystem`, `Unity.Cinemachine`
- `UI` -> `Core`, `Circuit`, `Arena`, `Unity.InputSystem`

Never bypass layer boundaries or add cross-layer references without updating the DAG intentionally.

## Hard Rules ("No Weeds")
- No string-based `Invoke`, `InvokeRepeating`, `SendMessage`, `BroadcastMessage`, or `StartCoroutine("...")`.
- No `GameObject.Find*`, `Find*Object*`, or `Camera.main` inside `Update`/`FixedUpdate`/`LateUpdate`.
- No `using UnityEditor` in runtime scripts without `#if UNITY_EDITOR`.
- No commented-out code or redundant prose comments; prefer self-documenting names.
- Keep scripts `sealed` by default and under ~450 lines; split growing controllers.
- Every bug fix should add either a deterministic check (`Tools/check.ps1`) or an EditMode test (`Assets/_Project/Tests/EditMode/`).
- **Git Policy**: Never run `git push` to any remote server unless explicitly requested by the user.
