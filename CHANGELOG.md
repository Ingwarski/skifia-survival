# Change history

## 2026-12-30 · Unity workshop interaction

- Prepared walking calculations at startup and routed free-play movement through the Mac keyboard monitor. The [B4 comparison](docs/testing/UNITY_WORKSHOP.md) records the first step separately from the preceding delay. The effect on M1 frame times still needs measurement.
- Distinguished automatic save retries from cancelled actions in English and Ukrainian. Added a recovery check that exercises two failed checkpoints and verifies the restored press contents.

## 2026-12-29 · Unity interaction trials

- Closed the [first F1 delay](docs/testing/UNITY_RECOVERY.md) on B3 build `06ff18b`. The physical keyboard and CGEvent trials on the M1 both drew diagnostics in the input frame and peaked at 16.67 ms around the toggle.
- Started [B4 automated production](docs/testing/UNITY_WORKSHOP.md) in free play. A beach press makes fittings on the active clock, stops at a full crate, and saves its progress with the inventory. Starting it upgrades the trial snapshot at the existing path. Keep an untouched copy for B3.

## 2026-12-18 · Unity Personal on the hosted Mac

- Restricted the manual Unity workflow to the `unity-personal` environment on `main`. The pinned macOS client can request a Personal seat with a Unity ID. Removed the local license file requirement.
- The default run checks secret presence and runner space and stages the project. Sign-in, installation and export require separate owner approval. See the [English](docs/testing/UNITY_LANDSCAPE.md) and [Ukrainian](docs/testing/UNITY_LANDSCAPE_UK.md) setup guides.

## 2026-12-17 · Unity Prototype A

- Added the Unity 6 URP landscape, 60 Hz controller, first-person view, bilingual controls, animated coast, forest and original procedural sound. The existing Godot app and shared island inputs are unchanged.
- [GitHub checks](https://github.com/Ingwarski/skifia-survival/actions/runs/50162869760) exercised C# movement rules and compared the terrain and replay using substitute types. Linux and macOS passed 55 Python tests each.
- Prepared the owner-only Editor physics checks, Apple Silicon export and sealed delivery. [Unity Personal setup](docs/testing/UNITY_LANDSCAPE.md) is required before the first Editor run. Native play and visual approval remain open.

## 2026-12-17 · Prototype A movement

- Increased manual walking from 3.0 to 3.5 m/s and sprinting from 5.5 to 6.4 m/s. Kept the shared comparison route and swimming speed unchanged.
- Added crouching at 1.8 m/s with lower eye height, a shorter collision capsule and quieter steps. The player stays low under an obstruction and stands once clear. Control still dives while swimming.
- Added independent hold or toggle settings for sprint and crouch in the Ukrainian and English pause menu. The [hosted checks](https://github.com/Ingwarski/skifia-survival/actions/runs/50156736049) exercise all three land speeds, pause, clearance, guided takeover, diving and resurfacing.

## 2026-12-17 · Disk budget correction

- The 10 GB limit applies to the installed game and mandatory runtime content. Removed the separate fixed reserve from the island workload, preflight and both editions of the testing guides and roadmap. Check free space against the estimated peak of additional writes, including uncertainty. Thermal and memory checks still apply.

## 2026-12-17 · Prototype A mouse and landscape fixes

- Handle captured motion before the HUD can consume it. Restore look after pausing or losing capture, keep sensitivity consistent in scaled windows and allow free look during the guided walk.
- Reshaped the pines and boulders, softened the lighting on steep slopes and revised ground cover and foam. The optional sharper setting raises the scene limit from 1600 × 1000 to 1920 × 1200. Both keep the 30 FPS cap.
- [GitHub run 50057955839](https://github.com/Ingwarski/skifia-survival/actions/runs/50057955839) checked source `65c6890`. Both operating systems passed 50 tests and synthetic mouse checks. All 300 movement checkpoints passed. The verified Apple Silicon app is 71,676,263 bytes, with a 28,303,615-byte ZIP.
- A previous hosted Metal run timed out on the virtual GPU. The Mac input check uses a window with drawing disabled and OpenGL through ANGLE. The Linux images use software Vulkan. Physical mouse feel, the Metal image, frame pacing and heat on the M1 remain open. Some cliff edges remain angular.

## 2026-12-17 · Prototype A on Godot

- Built an isolated first-person island with Jolt collisions, a guided route, animated water, distance-based foliage, generated sound and a bilingual pause menu. See the [English](docs/testing/GODOT_LANDSCAPE.md) or [Ukrainian](docs/testing/GODOT_LANDSCAPE_UK.md) playtest guide.
- [GitHub run 50051101198](https://github.com/Ingwarski/skifia-survival/actions/runs/50051101198) tested source `b5f525a`. The Linux run reached 300 of 300 movement checkpoints with a maximum horizontal error of 0.2613 m. The macOS runner verified a 71,667,719-byte arm64 app and a 28,296,691-byte ZIP. The app launched headlessly.
- Corrected washed-out coastal light and audio shutdown warnings during hosted checks. The mountain pass still shows some angular edges. Target Mac input, Metal, sound, heat and frame pacing are unverified.

## 2026-12-17 · Island replay and comparison settings

- Prepared the disposable world, movement and camera controls, checkpoint tolerances and proposed matched settings. See the [English](docs/testing/TRIAL_REPLAY.md) and [Ukrainian](docs/testing/TRIAL_REPLAY_UK.md) guides.
- Added both input samplers, automated comparisons and an offline timeline. Native builds, gameplay, graphics, heat and performance remain unverified.

## 2026-12-17 · Shared test island

- Bound the original terrain and surface grids, [asset register](tests/fixtures/engine-evaluation/asset_register.json), site placements and timed route to seed 1701.
- Added source decoders for Godot and Unity, an offline inspection map and import notes in [English](docs/testing/SHARED_TERRAIN.md) and [Ukrainian](docs/testing/SHARED_TERRAIN_UK.md).
- Added regeneration, integrity, placement and route checks. Native import, movement, visuals and performance await builds.

## 2026-12-17 · Development roadmap and test workload

- Linked all 11 [GitHub milestones](https://github.com/Ingwarski/skifia-survival/milestones) to the [English](docs/roadmap/DEVELOPMENT_ROADMAP.md) and [Ukrainian](docs/roadmap/DEVELOPMENT_ROADMAP_UK.md) release plans.
- Added checks for release order, navigation, first playable minimums and parity between editions.
- Started 0.0 with a proposed island workload and repeatable timing, weather and production checks. No engine build or hardware benchmark ran.

## 2026-12-17 · Engine evaluation

- Defined the [English](docs/testing/ENGINE_EVALUATION_PROTOCOL.md) and [Ukrainian](docs/testing/ENGINE_EVALUATION_PROTOCOL_UK.md) protocols for matched Godot and Unity trials on the M1 MacBook Air.
- Added a read-only startup disk and thermal check, synthetic tests and bilingual protocol checks.
- Separated the proposed storage reserve from the installed size limit. Neither engine has been benchmarked.

## 2026-12-17 · Game design

- Added the [English](docs/game-design/GDD.md) and [Ukrainian](docs/game-design/GDD_UK.md) editions with matching chapter links and native playtest scenarios.
- Distinguished proposed island content and first-night costs from the approved release minimums.
- Extended specification checks to compare the two editions chapter by chapter.

## 2026-12-17 · Product definition

- Established the Скіфія vision in English and Ukrainian and indexed decisions Q001–Q204.
- Defined the floating recovery backpack, independent sinking item, single world and 10 GB installed limit.
- Established hosted specification checks, a package measurement utility and a native M1 evaluation plan.

There is no game release or engine selection at this stage.
