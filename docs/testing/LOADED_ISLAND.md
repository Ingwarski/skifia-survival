# Скіфія · Inhabited island trials

[Українською](LOADED_ISLAND_UK.md) · [Protocol and stop rules](ENGINE_EVALUATION_PROTOCOL.md#eval-03) · [Reference inputs](TRIAL_REPLAY.md) · [Visual comparison](VISUAL_TRIAL.md)

> The current Unity build uses the [higher detail profile](UNITY_HIGH_DETAIL.md). Use those settings for the stills and keys 7–9. The earlier matching settings describe build `6cca998`.

These are disposable, instrumented trials. They leave the normal 15-minute landscape build and its T route available. A completed script alone does not approve an engine.

## Starting a run

After 5 minutes of nominal thermal state and normal memory pressure, check free space, AC, the display, remaining measurement overhead and the independent stop monitor. Then launch one build at the beach on seed 1701 with standard detail. Escape or focus loss ends the attempt. Never join parts of interrupted attempts.

| Key | Laps | Minutes | Requested FPS | Purpose |
| --- | ---: | ---: | ---: | --- |
| 7 | 1 | 10 | 30 | Check interactions and staging on the Mac |
| 8 | 6 | 60 | 60 | Repeated route under load |
| 9 | 9 | 90 | 30 | Separate capped heat diagnostic after qualification |

These settings use the 1600 × 1000 ceiling and request VSync off. They leave the fixed graphics preset and unrestricted end-to-end qualification open. The game closes on completion. An external monitor stops the game if heat or disk usage reaches the limits in the protocol. The game cannot detect discomfort.

For an attended Mac benchmark with the external monitor running, launch the standalone app with the arguments `-- --skifia-hour`. After 120 physics ticks at the beach, it starts the same 6 laps as key 8. Keep the window focused. Escape and loss of focus still interrupt the attempt. Ordinary launches do not start the benchmark.

## What changes in the world

A fresh run verifies transfers, support and a balcony, floating gear, a separate submerged torch, expiry, output saturation, vehicle contents, cancelled wipe and recovery using temporary files. This is a simulation and serialization check with one backpack and one held-item slot. It does not exercise an interactive construction UI or production player saves.

The 60 Hz route starts without cargo. Three deer move on the forest leg. At dusk, 20 guards patrol the harbour. Their positions follow the absolute clock even outside the active segment. The player opens a crate, takes 1 scrap, closes it, boards at the jetty and drives back through rain. Steering and acceleration feed the kinematic controller, which uses the player collision envelope. A separate rigid vehicle chassis, combat and independent NPC navigation remain outside this load test. The home door moves during entry and exit. Production consumes 4 energy and 2 blanks per fitting every 60 seconds. Expect 6 scrap, 3 left in storage and 60 fittings after 6 laps.

Each attempt records local JSON lines at second boundaries and around each input action. Check the full files with `python3 tools/check_replay.py --trial sustained --trace PATH`. Keep clock, camera, contacts, actor positions and all failed checks. Collect presentation, health and memory independently. A missing interaction, drift, interruption, serious thermal state or incomplete log invalidates the run.

## Asset and cost record

All additions are original procedural work by Ingwarski, Скіфія. Redistribution follows [CC BY 4.0](../../CONTENT_LICENSE.md) with credit, a license link and identification of changes. The [layout](../../tools/site_layout.py) produces 336 box parts with 4032 triangles and 54 collision boxes. The yard spans 129.7 m, the home 15.1 m and the vehicle 4.405 m. The raised door disables its collider. Materials use shared colours and lighting. One detail level uses engine visibility culling.

The patrol generators use 10 shared meshes with 1904 vertices and 3584 triangles, including a 16 × 1 palette in the 104000-byte input estimate. A guard stands about 1.84 m tall, a stag about 2.05 m. Both use one articulated detail level and no contact shapes. Up to 480 rain streaks move with the storm. No extra texture downloads are required. Runtime costs must be measured on the Mac.
