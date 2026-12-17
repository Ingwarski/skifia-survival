# Скіфія · Prototype A in Unity

[Українською](UNITY_LANDSCAPE_UK.md) · [Godot comparison](GODOT_LANDSCAPE.md) · [Engine protocol](ENGINE_EVALUATION_PROTOCOL.md#eval-05)

**Unity 6000.3.30f1 · URP 17.3.0 · Seed 1701 · Private playtest**

This is the second implementation of the south beach, shallows, forest and snowy pass. The source and hosted checks are available. The first Unity Editor run, playable Mac app and native comparison are pending. Godot movement has been confirmed by the owner. The engine decision remains open.

## Set up Unity Personal once

The owner handles the account and terms. Keep the Editor, platform modules, project import and build cache on GitHub. The Mac needs only [Unity Hub](https://unity.com/download) for this activation method. Skip the Editor download and project creation prompts. Check the [available space and temperature](ENGINE_EVALUATION_PROTOCOL.md#eval-02) before downloading even the Hub.

1. Check [Personal eligibility](https://unity.com/products/unity-personal). Sign in with a Unity ID in the Hub. Open **Settings → Licenses**. If Personal is missing, choose **Add license → Get a free personal license**. Review the terms before agreeing. See [Unity's license instructions](https://docs.unity.com/en-us/hub/manage-license).
2. In Finder press **Shift + Command + G** and enter `/Library/Application Support/Unity/`. Find `Unity_lic.ulf`. Keep the full file private. If it is missing, refresh Licenses and check [GameCI activation](https://game.ci/docs/github/activation/).
3. Open this repository's [Actions secrets](https://github.com/Ingwarski/skifia-survival/settings/secrets/actions). Choose **New repository secret** for each row. Use the Secrets tab. Never put these values in chat, issue text, repository files, variables, workflow inputs or Drive. A trusted workflow and its dependencies can read the credentials during activation. Review the [pinned build workflow](../../.github/workflows/unity-player.yml) before granting access.

| Secret name | Private value |
| --- | --- |
| `UNITY_LICENSE` | Full plain text of `Unity_lic.ulf`, including its XML tags |
| `UNITY_EMAIL` | Email address of the same Unity ID |
| `UNITY_PASSWORD` | That Unity ID's password |

4. Clear any clipboard copy. Sign out of the Hub after saving the license to release the local Personal seat. Close the Hub. Leave account security enabled. If sign-in fails, stop and review the activation error privately.
5. Tell the assistant only that setup is complete. Review the terms for installation on the hosted runner before authorizing a build. The owner-only [Mac workflow](https://github.com/Ingwarski/skifia-survival/actions/workflows/unity-player.yml) runs manually on `main`. Its installer accepts the Editor terms during installation. Leave the approval box clear to check the hosted Mac and stage inputs without installing the Editor. Ordinary pushes use no Unity credentials.

For a private app, supply only the owner's **public** review certificate in the workflow's certificate field. The assistant can prepare this when arranging the build. With the field blank, the workflow tests the app and discards it. With a certificate it keeps only the encrypted ZIP for 1 day. Keep the private key off GitHub. Remove the repository secrets when hosted Unity builds are no longer needed.

## Play the comparison

| Input | Result |
| --- | --- |
| WASD, external mouse | Walk at 3.5 m/s and turn. Left-click to recapture the pointer. |
| Shift | Sprint at 6.4 m/s on land. |
| Ctrl or C | Crouch at 1.8 m/s, even with Shift held. The capsule and eye descend together. A low ceiling blocks standing and jumping. |
| Space, Ctrl in water | Jump on land. Swim at 2.1 m/s. Hold Ctrl to dive or Space to rise. |
| T at spawn | Follow the first 5 minutes at the recorded pace. Mouse movement takes over the view. T, movement, jumping or crouching returns manual control. |
| Escape | Pause, resume, set hold or toggle independently for sprint and crouch, adjust sensitivity, change language or picture detail, quit. |
| F1, F2, H | Statistics, language and interface visibility. |

Start a fresh session in each app. Repeat the beach walk, sprint, crouch, stand, dive and turn toward the trees. Try both control modes and check the view after switching away and resuming. Relaunch for the guided route. Watch the snow line, tree silhouettes, surf and seams while turning. Rounded trunk ends, grain, lighting, noise and controller contacts can differ between engines. Compare them on the Mac.

The unscored trial requests Metal, URP Forward, 2× MSAA, FXAA, a 1600 × 1000 scene ceiling and output-resolution controls. **Sharper image** raises the ceiling to 1920 × 1200. The app requests 30 FPS in play and 10 while paused with a 60 Hz simulation. Losing focus pauses the session. The trial ends after 15 minutes of simulation. It starts fresh, with no world saves.

Before a native run require 5 continuous minutes at nominal thermal state, green memory pressure and room for peak additional writes. Keep the working Godot app. Run only one candidate at a time and cool down between them. Follow the [stop rules](ENGINE_EVALUATION_PROTOCOL.md#eval-03). The 10 GB ceiling applies to installed content. The frame cap cannot measure heat.

## What GitHub checks

- [Staging](../../tools/stage_unity.py) validates the same [island](SHARED_TERRAIN.md) and [replay](TRIAL_REPLAY.md). The rasters, starting state and input track remain byte-identical. Every placement row becomes an ordered vector for Unity. The [register](../../prototypes/unity/assets.json) documents the adapted assets. The app uses all 1800 pines and 240 rocks.
- [Routine tests](../../.github/workflows/baseline.yml) compare both engines' inputs, exercise the C# movement rules and check all 263169 source vertices and 36001 replay samples with substitute types. The [reference compile](../../.github/workflows/unity-api.yml) uses actual Unity core assemblies on Linux. It excludes the URP component, Editor build script and shaders. Neither check runs Unity physics.
- The activated [Editor build](../../prototypes/unity/Editor/BuildPrototype.cs) imports URP and runs the [physics probe](../../prototypes/unity/Editor/IslandProbe.cs). It checks 64 tiles, 10 terrain probes, obstacle contacts, 301 route samples including spawn, eye height, clearance, jumping, swimming and diving. Any failed check blocks export. The [package check](../../tools/package_unity.py) requires an arm64 app, a valid ad hoc signature, the size limit, an intact ZIP round trip and headless startup. This private app is unnotarized.
- Physical mouse response, actual Metal rendering, sound, frame pacing, memory, heat and visual approval require the target Mac. Keep these results separate from the hosted checks.
