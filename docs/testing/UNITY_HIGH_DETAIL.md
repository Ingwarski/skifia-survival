# Скіфія · Unity landscape at higher detail

[Українською](UNITY_HIGH_DETAIL_UK.md) · [Controls](UNITY_LANDSCAPE.md) · [Capture poses](VISUAL_TRIAL.md) · [Loaded route](LOADED_ISLAND.md) · [Thermal stops](ENGINE_EVALUATION_PROTOCOL.md#eval-03)

Can the M1 Air keep the shore, forest and harbour legible in motion at the higher setting? Inspect the six original camera angles before measuring. Compare the previous Unity build at `6cca998` against this variant. Look for light through branches, wind in clumps of grass, a broken rock silhouette, grain on steep slopes, foam over visible sand and a readable horizon. Check for pink materials, detached shadows, harsh changes in detail and bright snow losing texture. Keep art approval separate.

## Render profile

Use a 1920 × 1200 scene ceiling, 2× MSAA, fixed exposure, neutral tone mapping, subtle bloom, 3 directional shadow cascades to 105 m and a 2048 × 2048 shadow atlas. Terrain and foliage use local occlusion. The screen and UI can be larger. Verify the actual Metal output and render scale on the Mac. The previous ceiling was 1600 × 1000. Geometry, shading and pixel count all change together, so this comparison cannot assign a slowdown to any one change.

Free play defaults to higher detail. Uncheck the sharpness switch in the pause menu for the lower ceiling. The earlier short key 3–6 tests require that lower setting. Keys 7–9 require the higher setting. The commands below use a fresh player at the higher setting. Use only one option per launch.

| Standalone option | Key | Minutes | FPS cap | Purpose |
| --- | --- | ---: | ---: | --- |
| `--skifia-views` | — | — | 30 | Six stills, no timed route |
| `--skifia-detail-views` | — | — | 30 | Fourteen inspection frames, no timed route |
| `--skifia-smoke` | 7 | 10 | 30 | Single lap with the loaded sites |
| `--skifia-hour` | 8 | 60 | 60 | Six uninterrupted laps with vSync off |
| `--skifia-hour-vsync` | — | 60 | 60 | Six laps at one frame per display refresh |
| `--skifia-thermal` | 9 | 90 | 30 | Nine uninterrupted laps with vSync off |
| `--skifia-thermal-vsync` | — | 90 | 60 | Nine uninterrupted laps with vSync on |

The seed 1701 source grid, patrols, 60 Hz movement, route, weather, inventory and production clocks are unchanged. After 120 initial physics ticks a timed launch starts at the beach. Distant art may simplify or disappear without changing simulation. Free play pauses the clock and resumes in place. Focus loss or Escape ends a measurement. Use disposable logs and no player saves. Check all checkpoints against the reference, with 3 679 records per six-lap run and 5 518 per nine-lap run.

Build and test on standard hosted GitHub runners. Keep both previous apps and the new signed arm64 app isolated. Check peak scratch space separately from the 10 GB installed game cap. On AC, require 5 uninterrupted minutes of nominal thermal and normal memory pressure before each launch. Use a separate process to monitor the game, end a timed test at serious pressure and end the session at critical pressure. Allow full recovery between attempts. Never splice runs, lower detail mid-run or take screenshots during a timed replay. Compare each cap with its own earlier Unity diagnostic. The 30 FPS heat test cannot establish thermal behaviour at 60 FPS.

## Shore, pines and alpine terrain

Compare high detail with `80daf11`. Keep the six original cameras for the older trials. Run `--skifia-detail-views` separately with a 65° vertical field of view and an eye height of 1.62 m. Keep all fourteen JPEGs private.

- Compare the same shallows at 5 and 6.75 seconds at dawn. Check for broken foam over wet sand, polygon patterns, regular stripes or a fixed white border.
- Check the pine from below and in profile. Look for one pointed leader and gaps between staggered, tapering branches. Walk sideways and back through the 32–42 m transition in free play. Watch for a rounded crown or a sudden change in width.
- Inspect the slope, crest, snow line and basin by day. For the basin use 662.2 m east, 909.3 m south, bearing 58° and an estimated pitch of −14.5°. Look for deep cuts in the skyline, shadowed rock faces and snow settling on sheltered shelves. Reject boxy protrusions, tiled cracks, straight snow bands and floating stones. Check footing across the joins in free play.

[Staging](../../tools/stage_unity.py) uses C++17 to [bake the relief](../../tools/alpine.cpp). Within the 64 tiles, 746 mountain blocks use 0.73 m spacing in place of 2.93 m. The same static mesh carries the visible rock and snowbanks and their collision. [Six 1K maps](../../prototypes/alpine/manifest.json) provide colour, normals, ambient occlusion and roughness. Distance and pause leave the surface fixed. Restarting restores it without a save.

The ten original survey anchors and replay path stay fixed. Slopes and prop heights can change away from the route. Verify contacts, replay, frame times, memory and heat again on the M1. This Unity variant differs from the original Godot workload.

## Sky and sunlight

Compare against `d23be62` at seed 1701. The [sky register](../../prototypes/sky/manifest.json) identifies the CC0 panorama. [Reprojection](../../tools/bake_sky.cpp) is an optional art import. All builds use the packed map in the repository. Its upper hemisphere, the sun and the reflection share the original light direction. Wind follows simulation time. The horizon and the opening around the sun stay fixed. Pause freezes drift, and restarting the trial restores it without a save.

- At 116 seconds, `sky-ridge` and `sky-noon` look out from 665.8 m east and 912.9 m south at 253° with an estimated 23.1° upward pitch. Check the cloud edges and rays around one defined disc at dawn and in daylight. On a 2880 × 1800 display the disc should be near (851, 1124). Turn through the zenith and look away from the sun to check for seams.
- `sky-water` and `sky-dusk` use 779 m east, 1296 m south, bearing 243° and pitch +7° at the same time. Compare dawn and dusk. The glint should follow the waves beneath the sun without a second disc or an abrupt line across the sea. In the loaded route, verify that the storm suppresses the disc and that surfacing restores the sky. Check frame times and heat separately.

### Daylight and the sea horizon

Repeat the four views above against `b1272bb` on the same display. Keep the 1920 × 1200 scene, 2× MSAA, neutral tone mapping, bloom and clock fixed. The sky and its reflection reuse the same texture and light direction. The correction changes no geometry, collision, saved state or simulation timing.

- In `sky-noon`, look for a single bright disc and detail in the sunlit cloud edges. Compare the share of pixels with all three channels at least 250 in the top 1450 rows of the 2880 × 1800 captures. Check that the dawn rays remain visible.
- From the ridge and the beach, check the transition to distant water for a sudden colour step. In both shore views, check the low sky around bearing 205.5° for a dark vertical streak. The light on the waves should still fall beneath the sun.
- The [shader probe](../../tests/engine/SunlightProbe.cpp) checks the shared equations before post-processing. Review the actual Metal captures separately for bloom, reflections and the horizon.

### Low sun and moon

In free play, press **L** to cycle through dawn, daylight, dusk, moonrise and moonset. Check that the low sun at 230° appears larger than the daylight disc. Look for soft light around a distinct edge. The sea should reflect the colour of the clouds right up to the horizon. Check for a pale strip when looking away from the sun as well.

Compare `moon-rise` at 130° and `moon-set` at 230° from the same beach at 116 seconds, with the camera tilted up 4°. Both show the moon at 7° elevation. Look for surface markings, a dim halo and a broken path of light on the water. These lighting presets reuse the same directional light. Pause holds the view. Restarting or starting a guided or timed run restores dawn. The benchmark weather schedule is unchanged.

### Distant water and lunar detail

Compare the six sky and moon views with `203d94a` using the same seed, camera positions and exposure. The waves now fade towards the local reflected sky and sea colour. Both water passes use the same reflection blur at the mesh edge. The moon has irregular dark plains and shaded crater rims. Its halo fades out inside the disc. These changes reuse the existing sky map and leave the clock, controls, saves and collision unchanged.

- On the ridge, follow the water from the skyline towards the viewer. Check for a wide dark belt or a pale replacement stripe. On the beach, check for a thin dark line under the horizon at dawn, dusk and both moon angles. Inspect the same parts of the open sea away from the glint.
- At 2880 × 1800 the moon is centred near (1440, 826). Compare the tonal range and fraction of nearly white pixels in each half of the disc. Look for distinct highlands and shaded basins without losing the warm or cool tint. Check that the reflection stays beneath the moon.
- The probe checks several angles below the horizon, the transition from waves to distant water and variation inside both halves of the moon. Only the native frames include Unity’s final bloom and tone mapping. Keep image review separate from timed routes.

### Frame delivery through the forest and pass

For the `--skifia-hour` comparison, use `108cd44` as the baseline and seed 1701. Keep the high-detail profile, 60 FPS cap, vSync disabled and the full route. Watch the approach to the pines at 108–118 seconds, the turn at 122–138 seconds and the exposed ridge at 193–204 seconds of each lap. The last location lies in the interval labelled forest even though the ground there is rock and snow.

- Each frame, reject fully faded ground cover and roots outside the camera with 2.1 m of clearance for wind and scale. Preserve the tall blades across the 12 m transition and the outer fade at 23 m. Never use the camera test to reject trees that cast shadows. Pausing freezes wind, resuming refreshes the view and restarting rebuilds the same patches without a save.
- The hosted Editor checks 7 views against the generated plants. It checks transforms, tints, blade layers, camera turns and batch limits. It requires fewer than half as many submitted cover vertices as whole-cell drawing across these views. This measures work sent to the renderer. The terrain groups existing triangles by 8 × 8 source cells. Wave terms stop at their original zero weights at 14, 24 and 48 m.
- Compare the fixed forest, meadow, surf and ridge images. In free play turn in place, walk through the fade boundaries, then pause and resume. Look for missing tufts at screen edges, tint changes, detached shadows and broken ground contact.
- After a complete timed outing, run `python3 tools/check_camera_cadence.py --log PLAYER_LOG --trace OUTING_JSONL`. The player records cumulative URP camera completions at whole simulation seconds and prints them after the final checkpoint. Compare those counts against elapsed time and the independent Metal presentation data. Only presented frames count towards FPS. Check every 10-second dip against the same section of other laps and report both scene minimums and targets. Keep stopped attempts separate.

### Free play at 60 FPS

Launch without arguments on the M1. Check for `SKIFIA_PLAY fps=60 vsync=1` in the player log. Try **T**, pause, resume and switch away from the game. During a pause expect 10 FPS with vSync off. Check that resuming restores the selected cap. Try **Limit to 30 FPS** and verify that vSync stays off until you remove the limit. Restart to check that the default returns. Keep the same graphics profile throughout.

At the 60 FPS setting, check the display rate on resume and every simulation second. From 59.9 through 60.1 Hz, expect one refresh per frame. For any other or unknown rate, expect a software cap of 60 FPS with vSync off. Verify that returning to the supported range restores vSync. The timed tests on keys 3–9 and the capture modes keep their own settings.

### Six laps with vSync

Use `--skifia-hour-vsync` for a separate 60 FPS trial. Compare it with the completed `--skifia-hour` run from `cf03a1f` using seed 1701, the same graphics profile, replay, weather, simulation and camera. This experiment changes no display settings or saves.

- On desktop, [Unity vSync](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/QualitySettings-vSyncCount.html) takes precedence over the software cap. Use one refresh per frame. Check the reported rate at tick zero and every simulation second. Stop on an unknown rate, a value outside 59.9–60.1 Hz, a sync interval other than one or loss of focus. Retain only uninterrupted runs for comparison.
- Require `SKIFIA_HIGH laps=6 fps=60 vsync=1 driver=Metal` and both `SKIFIA_SYNC` records. The final record must show 216000 ticks and 3601 checks. Recheck all 3679 route checkpoints, compare Metal presentations and camera counts separately, and match the approach, pines and ridge on all six laps. Report long frame intervals, overlapping slow windows, memory and thermal pressure alongside the averages.

### 90-minute thermal test with vSync

Launch with `--skifia-thermal-vsync` from the command line. Keep seed 1701 and the same high-detail profile for nine uninterrupted laps. Key **9** still starts the 30 FPS test with vSync off.

- Require `SKIFIA_HIGH laps=9 fps=60 vsync=1 driver=Metal`. Check for a 59.9–60.1 Hz display and a sync interval of one at tick zero and every simulation second. Stop if the rate is unknown or out of range, the interval changes or the game loses focus.
- Verify the initial and final `SKIFIA_SYNC` records. Expect 5401 checks through tick 324000 and all 5518 route checkpoints. Compare the first and last ten minutes, then report Metal frame intervals, forest performance, memory and thermal pressure by lap. Record any interruption and how far the run progressed.
