# Скіфія · Replay the island trial

[Українською](TRIAL_REPLAY_UK.md) · [Island map](SHARED_TERRAIN.md) · [Trial protocol](ENGINE_EVALUATION_PROTOCOL.md#eval-06)

**Proposed workload · Seed 1701**
Can both games follow the same controls through the surf, the harbour and a storm, and come home with one more piece of scrap? These are authored commands and expected outcomes. Native recordings and the owner's visual review are still pending.

## Inspect the trip

From the repository root, run the checks without an editor, downloads or a timed wait.

```sh
python3 tools/check_island.py
python3 tools/check_replay.py --trial sustained
python3 tools/check_replay.py --trial thermal
python3 tools/terrain_inspector.py
```

Open `output/island.html`. Drag the slider to any moment. Its arrow keys step one tick. The buttons jump to the previous or next waypoint or action. The map arrow shows where the camera looks. The map integrates requested speed on a horizontal plane. It cannot detect collisions or measure a frame rate.

## Start a disposable world

Load the [initial world](../../tests/fixtures/engine-evaluation/initial_world.json) once per independent trial. Use [shared placements](../../tests/fixtures/engine-evaluation/placements_and_paths.json) and project the anchors onto the ground. At the first controllable frame start tick 0 at the beach, 786 m east and 1280 m south of the northwest corner. The player is standing still, empty-handed and fully healthy. The door and storage are closed. Park at the jetty facing 77°. Combat, damage, survival drain and fuel depletion are disabled for this workload only.

Advance [weather and production](../../tests/fixtures/engine-evaluation/simulation_and_weather.json) on one 60 Hz clock. Repeat lighting, weather and controls every 600 s. Keep the vehicle, door, inventory, patrol clocks and workshop running across laps. Distant actors may advance analytically. Restore them at their current path positions. Pause or focus loss freezes the trial and invalidates the attempt. Preserve the partial log and restart from the fixture. Never write to the player's save.

| Independent trial | Laps | Checkpoints | Scrap carried / stored | Fittings | Energy / blanks left |
| --- | ---: | ---: | ---: | ---: | ---: |
| Sustained | 6 | 3679 | 6 / 3 | 60 | 120 / 60 |
| Thermal | 9 | 5518 | 9 / 0 | 90 | 0 / 0 |

## Feed the same controls to both engines

Verify the [manifest](../../tests/fixtures/engine-evaluation/island.json) before loading the [replay](../../tests/fixtures/engine-evaluation/input_and_camera_replay.json). Pass its JSON text once to [Godot SharedReplay.decode](../../prototypes/godot/shared_replay.gd) or [Unity SharedReplay.Decode](../../prototypes/unity/SharedReplay.cs). Call `sample` or `Sample` with the absolute physics tick. Use east as positive X. South is positive Z in Godot and negative Z in Unity.

1. At the boundary, finish the previous physics step and any production due. Select the new weather and apply the current camera request. Yaw starts at north and increases clockwise. Pitch is positive up. Ease between keys with smoothstep on the shortest yaw arc. Use a 65° vertical field of view.
2. Record the checkpoint before dispatching the new action. `mode` is the incoming command. `locomotion` reports the actual state after the preceding step. At tick 33000 the player is still aboard and the next command is to run. At 33001 the player must be on foot.
3. Dispatch the action once. Feed the linearly interpolated midpoint velocity in m/s to normal movement or to steering, throttle and brake controls. Preserve inertia and collisions. Never move a body to the expected coordinates, correct drift or reset at a waypoint.

| Seconds in lap | What to check |
| --- | --- |
| 0–120 | Wade, request swimming from 28 to 71, look back at the ocean and enter the forest. |
| 120–300 | Run across the ridge. All 3 animals follow their paths, turning at the ends. |
| 300–480 | Keep 20 site guards active. Open storage at 369, take one scrap at 386, close at 400 and board at 475. |
| 480–600 | Drive the circuit. Turn at the jetty and park facing the next departure at 550. Open and close the door at 574.7 and 575.35, inspect the machine, then open and close at 579.5 and 580.3. Return to the beach. |

Use the vehicle's boarding point as its reference, including while seated. Keep that point clear of the chassis. For this trial, retain the door handle within 2 m after opening so it can be pulled shut behind the player. Confirm clearance, actual door movement, the swimming transition and the next departure during rehearsal. If the controls cannot produce the route, revise the shared inputs and repeat both runs.

## Compare the observations

Use [these proposed limits](../../tests/fixtures/engine-evaluation/checkpoint_tolerances.json) inclusively for each trace against the reference and between the two traces. A mismatch invalidates the comparison. Preserve the discrepancy. The [frame budgets](ENGINE_EVALUATION_PROTOCOL.md#eval-07) apply separately.

| Measurement | Maximum error |
| --- | --- |
| Horizontal displacement | 1.5 m walking, 2 m running or swimming, 3 m driving |
| Start, idle, storage, boarding, parking and door windows | 0.5 m, also for the parked vehicle |
| Required active patrols | 1 m per actor, exact ID set |
| Yaw and pitch | 2° each, wrapping yaw through north |
| Vertical field of view | 0.2° |
| Monotonic elapsed time | 0.25 s against the absolute tick, strictly increasing |
| Tick, mode, locomotion, weather, items, action count, door, storage, occupancy and production | Exact |

Log UTF-8 JSON Lines from tick 0 through the final boundary. Include every 60th tick, every action tick and its following tick. Write each once, in order. Use one object per line, up to 16384 characters. Inspect an expected row and then compare private measurements with these commands.

```sh
python3 tools/check_replay.py --at-tick 33000
python3 tools/check_replay.py --trial sustained --trace evidence/godot.jsonl --trace evidence/unity.jsonl
```

Use a single `--trace` for one build. Report actual ground coordinates in east/south metres, camera angles in degrees and elapsed wall time in seconds. Use `foot`, `swim` or `vehicle` for observed locomotion. Count only completed actions. In `actors`, map the required active IDs to coordinate pairs during the forest and harbour segments. Use an empty object elsewhere. Retain separate records for continuous activity, state transitions, streaming, vertical contacts, frame presentation and safety. A row alone cannot show what happened between samples.

## Next native check

Apply the [matched settings request](../../tests/fixtures/engine-evaluation/matched_settings.json) to both candidates. It specifies Metal, a fixed 1600 × 1000 scene, 2560 × 1600 output and interface, bilinear scaling, 2× MSAA and a 60 FPS cap. Record actual pixels, driver, patches, settings, asset differences and executable hashes. Keep both build hashes empty until binaries exist.

The [hosted checks](../../.github/workflows/baseline.yml) compare 36001 input samples including the lap boundary in headless Godot and isolated C# with substitutes for Unity types. The [Godot landscape test](GODOT_LANDSCAPE.md) exercises the opening leg with collision. The [Unity trial](UNITY_LANDSCAPE.md) checks the same leg in the activated Editor. Both controllers and M1 performance still need matched native evidence. Follow the [disk and heat rules](ENGINE_EVALUATION_PROTOCOL.md#eval-02) before any transfer. Start with a short capped landscape test in Godot. Test Unity separately after cooling.

Only after an intentional change, run `python3 tools/check_replay.py --write` on a clean branch to regenerate the motion and tolerance files and refresh the four input hashes. Review the changes together and repeat affected checks.
