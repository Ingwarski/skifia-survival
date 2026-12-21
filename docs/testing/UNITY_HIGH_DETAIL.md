# Скіфія · Unity landscape at higher detail

[Українською](UNITY_HIGH_DETAIL_UK.md) · [Controls](UNITY_LANDSCAPE.md) · [Capture poses](VISUAL_TRIAL.md) · [Loaded route](LOADED_ISLAND.md) · [Thermal stops](ENGINE_EVALUATION_PROTOCOL.md#eval-03)

Can the M1 Air keep the shore, forest and harbour legible in motion at the higher setting? Inspect the six original camera angles before measuring. Compare the previous Unity build at `6cca998` against this variant. Look for light through branches, wind in clumps of grass, a broken rock silhouette, grain on steep slopes, foam over visible sand and a readable horizon. Check for pink materials, detached shadows, harsh changes in detail and bright snow losing texture. Keep art approval separate.

## Render profile

Use a 1920 × 1200 scene ceiling, 2× MSAA, fixed exposure, neutral tone mapping, subtle bloom, 3 directional shadow cascades to 105 m and a 2048 × 2048 shadow atlas. Terrain and foliage use local occlusion. The screen and UI can be larger. Verify the actual Metal output and render scale on the Mac. The previous ceiling was 1600 × 1000. Geometry, shading and pixel count all change together, so this comparison cannot assign a slowdown to any one change.

Free play defaults to higher detail. Uncheck the sharpness switch in the pause menu for the lower ceiling. The earlier short key 3–6 tests require that lower setting. Keys 7–9 require the higher setting. The commands below use a fresh player at the higher setting. Use only one option per launch.

| Standalone option | Key | Minutes | FPS cap | Purpose |
| --- | --- | ---: | ---: | --- |
| `--skifia-views` | — | — | 30 | Six stills, no timed route |
| `--skifia-detail-views` | — | — | 30 | Eight close inspection frames, no timed route |
| `--skifia-smoke` | 7 | 10 | 30 | Single lap with the loaded sites |
| `--skifia-hour` | 8 | 60 | 60 | Six uninterrupted laps |
| `--skifia-thermal` | 9 | 90 | 30 | Nine uninterrupted laps for heat |

The seed 1701 source grid, patrols, 60 Hz movement, route, weather, inventory and production clocks are unchanged. After 120 initial physics ticks a timed launch starts at the beach. Distant art may simplify or disappear without changing simulation. Free play pauses the clock and resumes in place. Focus loss or Escape ends a measurement. Use disposable logs and no player saves. Check all checkpoints against the reference, including the 3 679 and 5 518 records in the two long runs.

Build and test on standard hosted GitHub runners. Keep both previous apps and the new signed arm64 app isolated. Check peak scratch space separately from the 10 GB installed game cap. On AC, require 5 uninterrupted minutes of nominal thermal and normal memory pressure before each launch. Use a separate process to monitor the game, end a timed test at serious pressure and end the session at critical pressure. Allow full recovery between attempts. Never splice runs, lower detail mid-run or take screenshots during a timed replay. Compare each cap with its own earlier Unity diagnostic. The 30 FPS heat test cannot establish thermal behaviour at 60 FPS.

## Shore, pines and alpine terrain

Compare high detail with `80daf11`. Keep the six original cameras for the older trials. Run `--skifia-detail-views` separately with a 65° vertical field of view and an eye height of 1.62 m. Keep all eight JPEGs private.

- Compare the same shallows at 5 and 6.75 seconds at dawn. Check for broken foam over wet sand, polygon patterns, regular stripes or a fixed white border.
- Check the pine from below and in profile. Look for one pointed leader and gaps between staggered, tapering branches. Walk sideways and back through the 32–42 m transition in free play. Watch for a rounded crown or a sudden change in width.
- Inspect the slope, crest, snow line and basin by day. For the basin use 662.2 m east, 909.3 m south, bearing 58° and an estimated pitch of −14.5°. Look for deep cuts in the skyline, shadowed rock faces and snow settling on sheltered shelves. Reject boxy protrusions, tiled cracks, straight snow bands and floating stones. Check footing across the joins in free play.

[Staging](../../tools/stage_unity.py) uses C++17 to [bake the relief](../../tools/alpine.cpp). Within the 64 tiles, 746 mountain blocks use 0.73 m spacing in place of 2.93 m. The same static mesh carries the visible rock and snowbanks and their collision. [Six 1K maps](../../prototypes/alpine/manifest.json) provide colour, normals, ambient occlusion and roughness. Distance and pause leave the surface fixed. Restarting restores it without a save.

The ten original survey anchors and replay path stay fixed. Slopes and prop heights can change away from the route. Verify contacts, replay, frame times, memory and heat again on the M1. This Unity variant differs from the original Godot workload.
