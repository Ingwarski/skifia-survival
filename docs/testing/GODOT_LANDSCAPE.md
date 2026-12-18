# Скіфія · Prototype A in Godot

[Українською](GODOT_LANDSCAPE_UK.md) · [Roadmap](../roadmap/DEVELOPMENT_ROADMAP.md#release-0-0) · [Native checks](ENGINE_EVALUATION_PROTOCOL.md#eval-05) · [Inhabited island](LOADED_ISLAND.md)

**Landscape and movement · Seed 1701 · Private playtest**

Start on the south coast, cross the shallows, swim parallel to the beach, then turn inland. The pine trail climbs through rock to a snowy pass. Look downhill at the coast. Can you move from sea to snow without sticking at a terrain edge, falling through a slope or seeing the forest disappear when you turn?

## Matched graphics and frame rate checks

The rock texture now follows steep faces. Check snow detail at the crest, branch outlines against the sky, variation between stones and repeating rows in the meadow. The new materials reuse the terrain, grain map and collision shapes.

On a fresh beach with default detail, press **3, 4, 5 or 6** for a single **30, 40, 45 or 60 FPS** run respectively. Each requests VSync off and keeps the 1600 × 1000 ceiling. The requested cap is a test input. Measure presented frames independently with Metal. The normal T route remains available for free play.

The timed route controls the camera and movement for 300 seconds at 60 physics ticks per second. Esc or loss of focus ends the attempt as interrupted. Completion quits the disposable game. Each attempt writes a small CSV to the prototype’s application data directory. Run `python3 tools/check_route_log.py PATH RATE` on the file to check all 301 samples against the shared movement, view and clock limits. Missing samples, mismatched settings or a paused run invalidate the result. No player saves are read or written.

Follow the [cooling and stop rules](ENGINE_EVALUATION_PROTOCOL.md#eval-03) before and throughout each attempt. Keep the longer interaction and thermal trials separate.

## Play on the target Mac

Use the verified owner build only after the [space and temperature checks](ENGINE_EVALUATION_PROTOCOL.md#eval-02). The offline app starts directly on the beach. It uses a separate prototype data directory, has no save system and cannot change the player's world. Each launch starts fresh. This is an unscored landscape trial. The harbour buildings, NPCs, workshop, vehicles and survival systems belong to later stages.

| Input | Effect |
| --- | --- |
| W A S D and external mouse | Walk at 3.5 m/s or swim at 2.1 m/s. Move the mouse to look around. If the pointer appears during play, left-click to capture it again. |
| Hold Shift on land | Sprint at 6.4 m/s. |
| Hold Ctrl or C on land | Crouch and move at 1.8 m/s, even with Shift held. Release to stand once there is room overhead. |
| Space | Jump on land or surface in water |
| Hold Ctrl while swimming | Dive. Release to float back up. |
| T at the start | Follow the first 5 minutes of the [shared replay](TRIAL_REPLAY.md) at the recorded pace. Move the mouse to look around. Press T again, move or crouch to take control. |
| Escape | Pause, resume, change sprint and crouch controls, adjust mouse sensitivity, toggle **Sharper image**, change language or quit |
| F1 / F2 / H | Toggle statistics, switch Ukrainian and English, or hide the display. Use Fn with the function keys if required. |

**First trip.** On the beach, turn left and right, then look up and down with the interface visible. Check the compass. Press Escape, move the sensitivity slider and click Resume. Check that moving the mouse in the menu left the view still and that you can turn again. Repeat after switching away from the app and returning. When paused or unfocused the simulation clock, listener and wind stop. Resume explicitly.

Start the guided leg before walking. Leave the mouse still for the scripted camera. Moving it gives you control of the view for the rest of the trip. The walk ends at the harbour approach. Turning it off keeps the current position. Relaunch to start a new route.

**Manual movement.** Walk, sprint and crouch along the same stretch of beach. Check that the view lowers smoothly and your feet stay planted when changing stance in place. Stand and jump, then swim, dive and try sharp turns at the forest edge. In the pause menu, try the separate toggle options for sprint and crouch. Tap once to start and again to stop. Both default to hold on each launch. Diving always requires holding Ctrl.

After 15 minutes of simulation the test ends. Exit and let the Mac cool. A stopped or interrupted run cannot count toward acceptance.

**Picture.** The default scene fits within 1600 × 1000 pixels. Smaller windows use their full resolution. **Sharper image** raises the ceiling to 1920 × 1200 for this session and can increase power use. The interface stays at output resolution. Both modes use 2× MSAA and FXAA. Compare pine tips, stone edges, the snow line and the surf while turning slowly. Record the setting and any remaining shimmer or sharp corners.

**Safety.** The requested caps are 30 FPS during play and 10 in the pause menu, with physics at 60 Hz. They cannot measure heat. Before a native session require 5 continuous minutes at nominal thermal state, green memory pressure and enough free space for the estimated peak of additional writes. Measure free space again and account for overlapping downloads, extraction, caches, possible swap growth, backups, evidence and uncertainty. Follow the [stop rules](ENGINE_EVALUATION_PROTOCOL.md#eval-03) throughout. End earlier for serious heat, a system warning, lost safety signals, inadequate space or discomfort. The app contains no independent system health monitor.

## What GitHub checks

The [workflow](../../.github/workflows/baseline.yml) uses standard public runners. [Staging](../../tools/stage_landscape.py) verifies the common input hashes and Godot notices, then creates a disposable project from the [source](../../prototypes/godot/project.godot). No local Godot installation or external game library is needed.

| Check | Evidence and boundary |
| --- | --- |
| Godot 4.8 stable on Linux | Replay 18000 ticks of Jolt physics. Compare 300 one-second positions, swimming state and view angles with the shared reference. Check seam, tree and rock contacts, pause, language, movement input and return to manual control. |
| Manual movement in Godot | Check the walking, sprinting and crouching speeds. Crouching reduces the collision capsule height from 1.8 to 1.2 m and eye height from 1.62 to 1.02 m. Request standing under a low ceiling. The player should stay crouched until clear. |
| Forward+ software Vulkan | Capture the beach, forest, ridge, underwater view and menu with an independent inspection camera. Check for rendering errors and empty frames. Review the images separately. Return to the player camera for the mouse check. |
| Mouse input on Linux and macOS | Send synthetic motion and clicks through a game window with the interface visible. Check normal look, sensitivity, resume, pointer recapture, simulated focus loss and guided look. The hosted Mac window uses OpenGL with drawing disabled for input testing. The exported game still requests Metal. |
| macOS arm64 export | Use the [export preset](../../prototypes/godot/export_presets.cfg) with the matching template. [Check](../../tools/package_prototype.py) the executable architecture, bundle, ad hoc signature, unpacked size, hashes and ZIP round trip. Launch the packaged app headlessly to verify startup and floor contact. |

For an owner rebuild, dispatch **Design baseline** on the reviewed commit with the Mac export enabled. The [build script](../../tools/hosted_landscape.sh) pins the official editor and templates by hash and extracts only the Mac template. With no review certificate, temporary outputs expire with the runner. For private retrieval supply only a base64-encoded public PEM certificate in `review_certificate`. CI seals the ZIP and images separately, with 1 day of retention. Keep the private key off GitHub, decrypt locally after preflight, verify the plaintext hashes from the run and archive privately. Never publish a release from this job.

**Before distribution.** This ad hoc build is unnotarized. A downloaded copy may be blocked by macOS. Preserve platform protections and record any launch failure. See the [Godot export notes](https://docs.godotengine.org/en/4.8/tutorials/export/exporting_for_macos.html). The [asset register](../../prototypes/godot/assets.json) describes the temporary procedural art, sound and collision costs. Vegetation streams by distance while the entire ground collider stays resident. Audio playback and its balance require listening on the Mac.

**Still open.** Verify the installed app offline, the time to control, Metal, actual pixels, frame pacing, mouse feel, memory, thermals, seams and visual quality on the M1. Record the full 15-minute run or its stop reason. Keep the engine decision and the next interaction stage open until the required evidence exists.
