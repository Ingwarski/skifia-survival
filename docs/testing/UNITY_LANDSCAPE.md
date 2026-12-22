# Скіфія · Prototype A in Unity

[Українською](UNITY_LANDSCAPE_UK.md) · [Godot comparison](GODOT_LANDSCAPE.md) · [Engine protocol](ENGINE_EVALUATION_PROTOCOL.md#eval-05) · [Inhabited island](LOADED_ISLAND.md)

> The current Unity build uses the [higher detail profile](UNITY_HIGH_DETAIL.md). Use those settings for the stills and keys 7–9. The earlier matching settings describe build `6cca998`.

**Unity 6000.3.30f1 · URP 17.3.0 · Seed 1701 · Private playtest**

This is the second implementation of the south beach, shallows, forest and snowy pass. The owner confirmed movement in Godot. Both prototypes are ready for a matched playtest on the target Mac. The engine decision remains open.

The [first successful GitHub build](https://github.com/Ingwarski/skifia-survival/actions/runs/50180067243) used revision `9c19db3`. Unity Personal activated on the hosted Mac and returned the license after export. The physics probe passed all 301 route checkpoints, including spawn. It also verified walking, sprinting, crouching under an obstacle, jumping, swimming and diving. The arm64 app passed the signature check, ZIP round trip and headless launch. It occupies **74 425 639 bytes** unpacked. The owner still needs to compare mouse response, graphics, sound and sustained performance on the M1.

## Matched graphics and frame rate checks

The rock texture now follows steep faces. Check snow detail at the crest, branch outlines against the sky, variation between stones and repeating rows in the meadow. The [alpine variant](UNITY_HIGH_DETAIL.md) refines the mountain surface and its collision mesh together.

On a fresh beach with **Sharper image** off, press **3, 4, 5 or 6** for a single **30, 40, 45 or 60 FPS** run respectively. Each requests VSync off and keeps the 1600 × 1000 ceiling. The requested cap is a test input. Measure presented frames independently with Metal. The normal T route remains available for free play.

The timed route controls the camera and movement for 300 seconds at 60 physics ticks per second. Esc or loss of focus ends the attempt as interrupted. Completion quits the disposable game. Each attempt writes a small CSV to the prototype’s application data directory. Run `python3 tools/check_route_log.py PATH RATE` on the file to check all 301 samples against the shared movement, view and clock limits. Missing samples, mismatched settings or a paused run invalidate the result. No player saves are read or written.

Follow the [cooling and stop rules](ENGINE_EVALUATION_PROTOCOL.md#eval-03) before and throughout each attempt. Keep the longer interaction and thermal trials separate.

## Set up Unity Personal once

Keep the Editor, import cache and builds on GitHub. On macOS the pinned [GameCI v0.1.82 activation script](https://github.com/game-ci/cli/blob/v0.1.82/dist/platforms/mac/steps/activate.sh#L234-L351) can request a Personal seat with a Unity ID. Supplying a license file changes the [activation method](https://github.com/game-ci/cli/blob/v0.1.82/dist/platforms/mac/steps/licensing_method.sh#L59-L82). Leave the file out. Start without installing anything on the target Mac.

1. Check [Personal eligibility](https://unity.com/products/unity-personal) and review the [Unity Editor terms](https://unity.com/legal/editor-terms-of-service/software). Sign in with a Unity ID that has its own password and a Personal entitlement. A social login alone cannot answer the runner's password prompt. Keep account security enabled.
2. Open [GitHub Environments](https://github.com/Ingwarski/skifia-survival/settings/environments) and select `unity-personal`. Under **Environment secrets**, choose **Add environment secret** for each row. The environment allows the `main` branch only. Keep the values out of chat, variables, repository files, workflow inputs and Drive. Only enter them on GitHub. The [build action](../../.github/workflows/unity-player.yml) and its dependencies receive them during an approved run. Review changes to that workflow before running it.

| Secret name | Private value |
| --- | --- |
| `UNITY_EMAIL` | Unity ID email address |
| `UNITY_PASSWORD` | Password for the same Unity ID |

3. Run the [Mac workflow](https://github.com/Ingwarski/skifia-survival/actions/workflows/unity-player.yml) on `main` with approval **unchecked**. This reports whether both secrets exist, checks the hosted Mac's available space and stages the project. It cannot verify the password or activate Unity.
4. When ready, the owner may approve the hosted installation and build. The installer accepts the Editor terms automatically. Close other Unity Editor sessions using this seat first. Only the owner can dispatch the workflow. It runs one build at a time. GameCI [attempts to return the seat](https://github.com/game-ci/cli/blob/v0.1.82/dist/platforms/mac/entrypoint.sh#L59-L87) at the end. Routine pushes use no Unity credentials.

If Unity asks for device verification or a second factor, stop and review the account privately. If there is no Personal entitlement, follow [Unity's Hub instructions](https://docs.unity.com/en-us/hub/manage-license) after checking [space and temperature](ENGINE_EVALUATION_PROTOCOL.md#eval-02). Skip the Editor download and sign out of the Hub to release the local seat. Never share a password, verification code or license file in a support request.

For a private app use the owner's **public** review certificate in the certificate field. With the field blank, the workflow tests the app and discards it. With a certificate it keeps only the encrypted ZIP for 1 day. Keep the private key off GitHub. Remove the environment secrets when hosted builds are no longer needed.

## Play the comparison

| Input | Result |
| --- | --- |
| WASD, external mouse | Walk at 3.5 m/s and turn. Left-click to recapture the pointer. |
| Shift | Sprint at 6.4 m/s on land. |
| Ctrl or C | Crouch at 1.8 m/s, even with Shift held. The capsule and eye descend together. A low ceiling blocks standing and jumping. |
| Space, Ctrl in water | Jump on land. Swim at 2.1 m/s. Hold Ctrl to dive or Space to rise. |
| T at spawn | Follow the first 5 minutes at the recorded pace. Mouse movement takes over the view. T, movement, jumping or crouching returns manual control. |
| Escape | Pause, resume, set hold or toggle independently for sprint and crouch, adjust sensitivity, change language, picture detail or frame cap, quit. |
| L | Cycle through dawn, daylight, dusk, moonrise and moonset in free play. The bearing appears below the compass. |
| F1, F2, H | Statistics, language and interface visibility. |

Start a fresh session in each app. Repeat the beach walk, sprint, crouch, stand, dive and turn toward the trees. Try both control modes and check the view after switching away and resuming. Relaunch for the guided route. Watch the snow line, tree silhouettes, surf and seams while turning. Rounded trunk ends, grain, lighting, noise and controller contacts can differ between engines. Compare them on the Mac.

The unscored trial requests Metal, URP Forward, 2× MSAA, FXAA, a 1600 × 1000 scene ceiling and output-resolution controls. **Sharper image** is on by default and raises the ceiling to 1920 × 1200.

Free play and the **T** route target **60 FPS** with vSync on a 60 Hz display. To reduce load without changing graphics, press **Escape**, select **Limit to 30 FPS** and resume. This disables vSync for the rest of the session unless you switch the limit off. The simulation stays at 60 Hz. Pausing, losing focus or reaching the 15-minute limit stops the clock and requests 10 FPS with vSync off. Each launch starts fresh, with no world saves.

Before a native run require 5 continuous minutes at nominal thermal state, green memory pressure and room for peak additional writes. Keep the working Godot app. Run only one candidate at a time and cool down between them. Follow the [stop rules](ENGINE_EVALUATION_PROTOCOL.md#eval-03). The 10 GB ceiling applies to installed content. The frame cap cannot measure heat.

## What GitHub checks

- [Staging](../../tools/stage_unity.py) validates the same [island](SHARED_TERRAIN.md) and [replay](TRIAL_REPLAY.md). The rasters, starting state and input track remain byte-identical. Every placement row becomes an ordered vector for Unity. The [register](../../prototypes/unity/assets.json) documents the adapted assets. The app uses all 1800 pines and 240 rocks.
- [Routine tests](../../.github/workflows/baseline.yml) compare both engines' inputs, exercise the C# movement rules and check all 263169 source vertices and 36001 replay samples with substitute types. The [reference compile](../../.github/workflows/unity-api.yml) uses actual Unity core assemblies on Linux. It excludes the URP component, Editor build script and shaders. Neither check runs Unity physics.
- The activated [Editor build](../../prototypes/unity/Editor/BuildPrototype.cs) imports URP and runs the [physics probe](../../prototypes/unity/Editor/IslandProbe.cs). It checks 64 tiles, 10 terrain probes, obstacle contacts, 301 route samples including spawn, eye height, clearance, jumping, swimming and diving. Any failed check blocks export. The [package check](../../tools/package_unity.py) requires an arm64 app, a valid ad hoc signature, the size limit, an intact ZIP round trip and headless startup. This private app is unnotarized.
- Physical mouse response, actual Metal rendering, sound, frame pacing, memory, heat and visual approval require the target Mac. Keep these results separate from the hosted checks.
