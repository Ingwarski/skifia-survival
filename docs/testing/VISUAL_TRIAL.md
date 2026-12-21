# Скіфія · Native landscape comparison

[Українською](VISUAL_TRIAL_UK.md) · [Thermal stop rules](ENGINE_EVALUATION_PROTOCOL.md#eval-03) · [Route](LOADED_ISLAND.md)

> The current Unity build uses the [higher detail profile](UNITY_HIGH_DETAIL.md). Use those settings for the stills and keys 7–9. The earlier matching settings describe build `6cca998`.

Use the two standalone Apple Silicon builds of the same revision on AC. Keep the map, seed 1701, contacts, camera and movement unchanged. The purpose is to judge whether small photographic maps and procedural foliage, water and light hold up during actual play. Owner approval remains separate.

## Six stills per engine

After five continuous minutes of nominal thermal state and normal memory pressure, check space, AC, display availability and the independent stop monitor before each launch. Start Godot with `-- --skifia-views` or Unity with `--skifia-views`. Both hide the interface, use a 65° vertical field of view and set the eye 1.62 m above terrain. Sample animation at 5 s. The review runs alone and exits. No production saves are opened. Focus loss, Escape, a resize or incomplete images invalidate the set.

| Subject | East / south (m) | Yaw / pitch (°) | Light | Inspect |
| --- | --- | --- | --- | --- |
| Beach | 786 / 1280 | 244.59 / −6 | Dawn | Sand texture, water line and sun path |
| Surf | 782 / 1294 | 217 / −18 | Dusk | Ripple scale, foam and horizon |
| Forest | 570 / 1130 | 335 / 3 | Day | Pine silhouettes, needles, bark and shade |
| Boulder | 920 / 927 | 66 / −8 | Dawn | Chipped edges, rock grain and contact |
| Meadow | 746 / 1215 | 320 / −5 | Dawn | Cover density, repetition and long shadows |
| Ridge | 650 / 874 | 107 / −12 | Day | Steep projection, snow and distant terrain |

Each application writes six JPEGs in a fresh `views-PID-epoch` folder in its trial data directory. The limit is 8 MiB per image, 96 MiB for the pair. Check dimensions and framing before comparing matched originals at display size and at 100%. Keep images private.

[Four CC0 photographs](../../prototypes/surfaces/manifest.json) add 3 920 731 source bytes. An uncompressed RGBA8 mip chain for all four would use 22 369 616 bytes. The stone map is shared. These materials have no collision or simulation state. New shading does not establish final art quality.

## Reverse order

After visual inspection, repeat the five-minute checks. Run Godot first, then Unity, with separate cooldowns. Use `-- --skifia-hour` and `--skifia-hour` respectively. Each trial has six uninterrupted laps at a requested 60 FPS with a 1600 × 1000 rendering ceiling, VSync requested off and a 60 Hz simulation. Never take screenshots during the timed laps. Compare all 3 679 checkpoints per engine with the reference and each other. Report 24 scene intervals per engine, elapsed presentation rates, slowest ten seconds, memory, swap, heat and any interruptions. Stop at serious pressure. A critical reading ends the session. Never combine attempts.

The earlier pair ran Unity first. Changing the graphics also changes the workload. Compare the two new builds directly and keep the earlier numbers as historical context.
