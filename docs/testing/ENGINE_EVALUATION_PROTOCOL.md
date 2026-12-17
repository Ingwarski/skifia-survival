# Скіфія · Engine Evaluation Protocol

[Українською](ENGINE_EVALUATION_PROTOCOL_UK.md) · [Game design](../game-design/GDD.md#gdd-16) · [Resource plan](RESOURCE_PLAN.md) · [Development roadmap](../roadmap/DEVELOPMENT_ROADMAP.md)

**Edition 1 · 17 December 2026 · Milestone 0.0 · No engine selected**

Can the player cross the island, enter a crowded harbour and get home through a storm without a loading pause or a lasting drop in performance? Run the same trip on the same M1 MacBook Air with **Godot 4.8 first, then Unity 6 URP**. The target Mac trials are pending for both candidates.

**Before downloading anything**, estimate peak storage in [02](#eval-02) and check the Mac in [03](#eval-03). If either check fails, continue with the work that can run remotely. A low-space hold tells us about the Mac today. It tells us nothing about which engine will run better.

<a id="contents"></a>

## Contents

| Prepare | Test and decide |
| --- | --- |
| [01 · What counts as a pass](#eval-01) | [06 · The timed island route](#eval-06) |
| [02 · Disk space before download](#eval-02) | [07 · Frame pacing and memory](#eval-07) |
| [03 · Heat and stop rules](#eval-03) | [08 · What the player sees and hears](#eval-08) |
| [04 · Match the builds](#eval-04) | [09 · Record a run](#eval-09) |
| [05 · Prove the game works](#eval-05) | [10 · Make the decision](#eval-10) |

<a id="eval-01"></a>

## 01 · What counts as a pass

The [engine and release decisions](../decisions/03-release.md) Q114–Q129 and Q139–Q147 define the experiment. [Q199–Q201](../decisions/04-governance.md) set the comparison order and final budgets. The route, settings, storage estimates, sampling intervals and scoring procedure below are **proposed test conditions**. Version any change and repeat affected tests for both candidates.

| Scene | Target FPS | Minimum FPS |
| --- | ---: | ---: |
| Ordinary exploration | 60 | 50 |
| Dense forest | 60 | 45 |
| Industrial site | 50 | 40 |
| Exceptional load | 45 | 30 |

- **Required.** Standalone offline Apple Silicon application. All mandatory installed content together ≤ 10 GB. Complete the matched 60-minute route without crashes, corrupt saves, unexpected loading pauses or a scene below its minimum under [07](#eval-07).
- **Preferred.** Reach each target and stay within 8 GB of unified memory for the game. Report each miss, even when the minimum holds.
- **Owner review.** Show native play, stills, short recordings and sustained results before choosing an engine. A prototype pass covers only this workload. The [first playable release](../game-design/GDD.md#gdd-14) has a wider scope.

[↑ Contents](#contents) · [Українською](ENGINE_EVALUATION_PROTOCOL_UK.md#eval-01)

<a id="eval-02"></a>

## 02 · Disk space before download

Use decimal GB throughout. Measure two different quantities.

| Question | Measurement | Action |
| --- | --- | --- |
| Does the game fit? | On staging, count the unpacked app and every required external runtime path once. | Above 10 000 000 000 bytes, fail the package. Include any mandatory first-launch downloads and flag the offline failure. |
| Can the Mac stage and run it? | On each storage pool, find the largest sum of **additional** bytes present together across download, extraction, installation, first launch, play, rollback and archival. | Compare the peak estimate, including uncertainty, with the free space on each pool. The installed size limit applies only to the game. There is no fixed free-space reserve. |

Run the [size utility](../../tools/size_budget.py) on the build host. Append separate mandatory paths to the command. Report allocated disk use separately. A compressed archive alone cannot establish installed size.

```sh
python3 tools/size_budget.py "/staging/Скіфія.app"
```

List archive, extraction scratch, new app copies, separately stored content, additional rollback and migration copies, saves, import or shader caches, possible swap growth, logs and archive sync staging. Allow for uncertainty. Existing files already reduce free space. Count new copies while they coexist. [APFS volumes can share space](https://support.apple.com/guide/disk-utility/file-system-formats-dsku19ed921c/mac). Never add their free-space readings. Check each destination's quota as well. An external drive still leaves some writes on the startup disk.

**Worked example.** A 2 GB download overlaps a 4 GB expanded app, 1 GB of other temporary writes and 0.1 GB of evidence. If these figures include uncertainty and cover all concurrent writes, the Mac needs **7.1 GB free** for this operation. Replace the example with a measured upper estimate. Unknown costs or a shortfall put local work on hold.

```sh
python3 tools/engine_preflight.py
python3 tools/engine_preflight.py --peak-bytes 7100000000
```

The [read-only check](../../tools/engine_preflight.py) samples startup disk space and the current thermal state. Without `--peak-bytes` it reports a snapshot and returns `HOLD`. Supply the upper estimate of peak additional bytes as a positive whole number. Only a `nominal` reading and enough free space for that peak yield `READY_FOR_REVIEW`. Missing readings return `HOLD`. Exit 1 means hold, 2 means invalid input and 0 means `READY_FOR_REVIEW`. Check other volumes, memory pressure and the cooling period yourself. The tool cannot start or monitor a run.

Use free standard GitHub-hosted runners where licensing and resources permit. Download only the standalone build needed for the next trial. Obtain owner approval before incurring any cost. Keep editors, imports and duplicate asset libraries off the Mac where possible. Preserve the working app, saves and rollback copy. Archive and verify the first trial before staging the next. Measure free space again with every retained build in place. Budget any new rollback copies and sync staging. Never delete personal files to make a trial fit.

[↑ Contents](#contents) · [Українською](ENGINE_EVALUATION_PROTOCOL_UK.md#eval-02)

<a id="eval-03"></a>

## 03 · Heat and stop rules

Use a [hard, ventilated surface](https://support.apple.com/en-us/102336). Match room conditions, power source, charging state, energy mode, display and brightness. Close editors and unrelated heavy jobs. Suspend builds, recording and sync for scored runs. Leave macOS protections enabled. Run only one candidate at a time.

Read [ProcessInfo.thermalState](https://developer.apple.com/documentation/foundation/processinfo/thermalstate-swift.enum) before subscribing to [state changes](https://developer.apple.com/documentation/foundation/processinfo/thermalstatedidchangenotification). Timestamp changes on the frame clock. These states describe system-wide conditions without reporting temperatures. Before each stage require 5 continuous minutes at `nominal`, green [memory pressure](https://support.apple.com/guide/activity-monitor/view-memory-usage-actmntr1004/mac) and a fresh space check for the remaining work. A single preflight sample cannot establish that history.

Throughout the trial, sample state, memory, swap and active workload every second. Recheck free space at least every 30 seconds and before large writes.

| Signal during a trial | Response |
| --- | --- |
| `nominal` | Continue the planned route. |
| `fair` | Mark onset and duration. Follow the current script, watch for deterioration and add no extra load. Wait for the full cool period before another stage. |
| [`serious`](https://developer.apple.com/documentation/foundation/processinfo/thermalstate-swift.enum/serious) | End the timed run immediately. Suspend the workload or cap it at 30 FPS while exiting. Record a thermal stop. |
| [`critical`](https://developer.apple.com/documentation/foundation/processinfo/thermalstate-swift.enum/critical) or system heat warning | Stop the workload immediately. Skip captures and further trials. Let the Mac cool and investigate before a new session. |
| Red memory pressure, yellow for 30 seconds, lost safety signals, or insufficient free space for the remaining peak growth | Stop and retain the partial record. Check swap, background activity and the revised peak before retrying. |

If the Mac feels uncomfortably hot, stop immediately regardless of telemetry. Never continue just to finish a time target. After a stop, correct the cause, repeat preflight and start a fresh run. Never stitch together interrupted intervals.

[↑ Contents](#contents) · [Українською](ENGINE_EVALUATION_PROTOCOL_UK.md#eval-03)

<a id="eval-04"></a>

## 04 · Match the builds

Freeze a shared test manifest in Git before implementing the route. Both builds must reproduce it. Compare actual settings and checkpoint counts on a short rehearsal. Allow the Mac to cool before scoring.

| Control | Fixed comparison |
| --- | --- |
| Hardware | Same M1 MacBook Air, 16 GB unified memory, same macOS build, internal display at 60 Hz, keyboard and external mouse. |
| Executable | Pin full editor, export template, packages, scripting backend and build flags. Record source revision and app digest. Run native arm64 release builds offline with the editor closed. Exclude translated, development and profiler builds. |
| Rendering | Godot Forward+ and Unity URP Forward, both using native Metal. Record requested and actual renderer and driver. A fallback invalidates the pair. Test other paths separately. |
| Pixels | Fixed 1600 × 1000 scene, native 2560 × 1600 interface and output. Verify actual pixel sizes. Match scaling filter, anti-aliasing and vertical sync. Cap at 60 FPS. Disable adaptive resolution, automatic quality changes and generated frames for scoring. |
| Island | Same 1.5 × 1.5 km terrain, heightmap, coast, biome masks, rocks, trees, snow, animated ocean, industrial harbour and furnished home. Hash exported placements and paths. A seed alone cannot guarantee equivalence. |
| Art | Lock asset versions, rights, scale, collision, triangles, texture sizes, compression, mipmaps, detail transitions, shadows, lights, fog, water and effects. Record any placeholders and visible differences. |
| Simulation | Pin start state, simulation step, camera path and field of view, inputs, light, weather, streaming boundaries, wildlife, NPC schedules, vehicle physics and production. Compare transforms, active counts and work completed at checkpoints. |

Verify [Godot export settings](https://docs.godotengine.org/en/4.8/tutorials/editor/command_line_tutorial.html) and the [runtime renderer](https://docs.godotengine.org/en/4.8/classes/class_renderingserver.html#class-renderingserver-method-get-current-rendering-driver-name). For Unity check the pinned version's [macOS build](https://docs.unity3d.com/6000.3/Documentation/Manual/macosbuildsettings.html), [graphics API](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/SystemInfo-graphicsDeviceType.html) and [URP render scale](https://docs.unity3d.com/6000.3/Documentation/Manual/urp/universalrp-asset.html). Unity 6.3 documentation illustrates these checks. Pin the actual patch used for the trial.

Separately test comfort settings at 30, 40, 45 and 60 FPS and dynamic steps of 1920 × 1200, 1600 × 1000, 1440 × 900 and 1280 × 800. Log actual changes and any lost detail. Keep these results separate from the fixed comparison.

[↑ Contents](#contents) · [Українською](ENGINE_EVALUATION_PROTOCOL_UK.md#eval-04)

<a id="eval-05"></a>

## 05 · Prove the game works

Advance both candidates through the same stages, starting with Godot at each stage. Run eligible data, simulation, import, compilation and package checks remotely first. Use disposable test worlds and separate save directories. Repeat player-visible checks in the installed app on the M1.

**A · Landscape and movement.** Launch offline without a launcher, login, terminal or editor. Record the first launch to the first controllable frame separately. Spend 15 minutes capped at 30 FPS walking, running, swimming, crossing terrain seams and turning rapidly between forest and ocean. Check collision, input response, reflections and streaming. Resolve any stop or blocking defect before adding load.

**B · Interaction and persistence.** Restore the same starting snapshot for each independent check. Record the expected and observed states.

| Check | Expected result |
| --- | --- |
| [Inventory](../game-design/GDD.md#gdd-06) | Transfer 5 units into space for 2. The source keeps 3. Both counts survive restart. |
| [Construction](../game-design/GDD.md#gdd-07) | An unsupported balcony costs nothing when rejected. Add support and build it. Its connections, material and stored contents survive unloading and restart. |
| [Harbour death](../game-design/GDD.md#gdd-04) | Only the held torch sinks. Equipped gear and inventory float in the backpack. Collect it after 12 active minutes, save and reopen. The torch has 18 of its original 30 minutes left. Pause and offline time consume none. |
| [Automated production](../game-design/GDD.md#gdd-09) | Start with 12 energy, 10 blanks and room for 2 fittings. Each active minute costs 4 energy and 2 blanks per fitting. After 5 minutes expect 2 fittings, 6 blanks and 4 energy. Take 1 fitting. After another minute expect 2 stored, 4 blanks and no energy. Repeat with the area unloaded. |
| [NPCs](../game-design/GDD.md#gdd-05) and [vehicle](../game-design/GDD.md#gdd-10) | Leave and revisit the site across a save. Check location-based NPCs follow the same schedule without duplicates. The parked vehicle retains cargo and condition. |
| [Recovery](../game-design/GDD.md#gdd-13) | Cancel a wipe. Compare world and progression. On another disposable copy, simulate a failed save and verify recovery of the last valid state. |

**C · Sustained play.** Proceed to [06](#eval-06) only after A and B are documented and the paired workload matches. Report missing systems as gaps. A scene with empty buildings or idle NPC substitutes cannot qualify.

[↑ Contents](#contents) · [Українською](ENGINE_EVALUATION_PROTOCOL_UK.md#eval-05)

<a id="eval-06"></a>

## 06 · The timed island route

Start with the same prepared save and cache policy. Keep first-run shader and loading costs in the launch record. After the cool period, launch the installed build again. Start the monotonic clock on the first controllable frame at the beach. No unrecorded warm-up laps.

Repeat this **10-minute loop 6 times without interruption**. Use a time-based input replay with walking, swimming and driving under normal physics. Freeze the route file, checkpoint tolerances and camera turns before comparing builds. Time ranges include their start and exclude their end.

| Seconds in lap | Scene | Work and checkpoint |
| --- | --- | --- |
| 0–120 | Ordinary | Walk the clear shore at dawn, enter shallow water, swim and return to the forest path. Look back across the animated sea. |
| 120–300 | Dense | Run through pines, rocks and a snowy ridge. Cross streaming boundaries as wildlife moves. Log visible instances, loaded regions and active animals at the crest. |
| 300–480 | Industrial | Enter the harbour at dusk with 20 active location-based NPCs. Cross the yard, interact with storage and board the vehicle. Check the active behaviour count throughout the segment. |
| 480–600 | Exceptional | Drive to the furnished waterfront base in a storm. Check live production, enter, close the door, exit and reach the start as the storm clears. Log physics work and completed batches. |

Loop the test lighting and weather schedule continuously. Board at the jetty shared by the harbour and the base. Drive a closed circuit and park back at that jetty before entering the house. Keep production supplied and give it enough output space for the full session. Never reset the world, clear caches, teleport, pause or omit a slow crossing between laps. Record any discrepancy between replay and actual travel.

Compare the opening and final 10 minutes by matching scene. After a qualifying run and a fresh safety check, schedule a separate 90-minute thermal trial over 9 laps for each viable candidate. Apply the same checks to all 36 scene intervals. A heat stop leaves sustained suitability unresolved even after a successful hour. Reserve 3 hours of extended survival and 8 hours of automated endurance for later milestones. Segmented hosted tests cannot demonstrate continuous native play.

[↑ Contents](#contents) · [Українською](ENGINE_EVALUATION_PROTOCOL_UK.md#eval-06)

<a id="eval-07"></a>

## 07 · Frame pacing and memory

Use identical lightweight instrumentation. Log actual presentation timestamps, scene markers and system events on one monotonic timeline. Verify the logger on a short trial before scoring. [Metal HUD metrics](https://developer.apple.com/documentation/xcode/understanding-metal-performance-hud-metrics) help diagnose stalls. Retain [per-frame intervals](https://developer.apple.com/documentation/xcode/monitoring-your-metal-apps-graphics-performance) for analysis. A rolling average cannot establish percentiles. Keep detailed profiling and video capture in separate runs.

| Measure | Calculation for each scene in each lap |
| --- | --- |
| FPS | Count newly presented game frames in the interval and divide by elapsed seconds. Count no generated frames. Compare unrounded values with [01](#eval-01). |
| Sustained dips | Slide a 10-second window in 1-second steps within the scene. Report the lowest FPS and its time. Flag any window below the minimum for investigation. |
| Pacing | Let N be the number of gaps between consecutive presentations. Measure them in milliseconds and assign each gap to the scene where it ends. Start with the last presentation before the route. Sort ascending. For p95 and p99 take ranks `ceil(0.95 × N)` and `ceil(0.99 × N)`, counting from 1. |
| 1% low FPS | Divide 1000 by the mean duration of the slowest `ceil(0.01 × N)` gaps. Keep every hitch. Mark gaps over 100 ms with the location and likely cause, if known. |
| Memory | Sample process physical footprint every second. Report peak and change, system pressure, swap change and disk low point. On [Apple silicon](https://developer.apple.com/videos/play/wwdc2022/10106/) GPU resources can already be in the footprint. Report graphics allocations separately. |
| Drift | For each scene report `100 × (last FPS − first FPS) / first FPS`, changes in p99 and footprint, and time in each thermal state. Inspect all intermediate laps. A decline alone cannot identify the cause. |

**Scoring rule.** Each of the 24 scene averages must meet or exceed its minimum. A single miss fails the run. Show target misses separately. Investigate flagged windows, hitches and rising memory before recommending an engine. Mark unresolved pacing issues for review. A confirmed unexpected loading pause fails even with a good average. Missing telemetry or unmatched workload invalidates a comparison. A crash remains a recorded failure even if it truncated the log.

[↑ Contents](#contents) · [Українською](ENGINE_EVALUATION_PROTOCOL_UK.md#eval-07)

<a id="eval-08"></a>

## 08 · What the player sees and hears

Use the [art and sound brief](../game-design/GDD.md#gdd-12). Revisit the same marked camera positions outside the timed run. Match headphones, volume, display, weather, exposure and movement speed. Show the owner both native builds with labels hidden where practical. Keep the key to the labels with the evidence.

| Paired moment | Ask the player |
| --- | --- |
| Daylight on the forest ridge | Can you follow the trail and distinguish moving wildlife through foliage? Note shimmer, abrupt detail changes and sliding feet. |
| Entering the harbour at dusk | Do wet materials, silhouettes and reflections stay readable while turning? Do the hands, sleeves, splashes and sound agree at water entry? |
| Closing the door during the storm | Can you hear the rain become muffled and still locate the machine? Do shadows, indoor light and controls remain stable? |

Test walking, aiming the view, inventory and rebinding with the external mouse and keyboard. Switch between Ukrainian text with English voices and the reverse. Check the [prompts and recovery timer](../game-design/GDD.md#gdd-11) at maximum interface scale. Mark missing audio or temporary assets explicitly.

Collect one matched still per moment and brief motion samples within the storage estimate. Record **acceptable**, **revise** or **unreviewed** for each scene, with the owner's reason and timecode. Synthetic renders, editor views and written descriptions cannot complete this review.

[↑ Contents](#contents) · [Українською](ENGINE_EVALUATION_PROTOCOL_UK.md#eval-08)

<a id="eval-09"></a>

## 09 · Record a run

Copy this sheet for each attempt, including interrupted ones. Use `—` for missing data. Keep the reason alongside the gap. Save raw records under the ignored `evidence/` directory until archived.

| Field | Entry |
| --- | --- |
| Run ID, date, operator, stage, attempt order, protocol revision | — |
| Commit, engine patch, packages, export flags, arm64, app SHA-256 | — |
| Manifest hash, save hash, seed, route hash, cache state, settings and actual driver | — |
| Mac, OS, room, power, display, logger version and sampling gaps | — |
| Installed bytes, peak growth estimate, free bytes before / lowest / after | — |
| Cool period, initial pressure and swap, launch time, offline result | — |
| A and B outcomes, expected / observed states, defects and reproduction | — |
| Elapsed time, stop reason, peak footprint, swap change, thermal timeline | — |
| Matched first / last scenes, drift, exceptions, evidence IDs and owner review | — |
| Status, unresolved risks, next test and decision owner | — |

Add one row per scene per lap. Link time-stamped exceptions to the original record.

| Lap | Scene | Seconds | Frames | FPS | Worst 10 s | p95 / p99 ms | 1% low | Peak GB | Thermal state | Workload / exceptions |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- | --- |
| — | — | — | — | — | — | — | — | — | — | — |

Start with an evidence allowance of 100 MB per attempt. Estimate logs and captures before launch. Increase the plan and repeat the disk check if needed. Keep compact frame records and brief clips. Archive privately on Google Drive, verify destination, access, size and SHA-256 before retiring any eligible temporary copy. Publish only reproducible settings and sanitized results. Keep personal paths, private links, saves and raw captures out of Git.

[↑ Contents](#contents) · [Українською](ENGINE_EVALUATION_PROTOCOL_UK.md#eval-09)

<a id="eval-10"></a>

## 10 · Make the decision

Use the same evidence standard for both candidates. Start with this empty comparison.

| Evidence | Godot 4.8 | Unity 6 URP |
| --- | --- | --- |
| Offline launch, size and gameplay | Untested | Untested |
| Scene minimums, targets and frame pacing | Untested | Untested |
| Memory, thermal drift and stops | Untested | Untested |
| Visual quality, sound and controls | Unreviewed | Unreviewed |
| Build reproducibility, licensing, storage and development cost | Unverified | Unverified |
| Owner decision | Pending | Pending |

1. Label each attempt `BLOCKED` before launch, `STOPPED` for a safety interruption, `INVALID` for a broken comparison, `FAIL` for a demonstrated requirement breach or `PASS` for all required checks in that stage. Preserve all failures and stop reasons. A storage hold alone cannot disqualify an engine.
2. Compare valid pairs first. If both pass, prioritize owner-approved visual quality, late-session pacing, heat, memory and remaining disk headroom. Compare build time, package size, tool requirements and maintenance effort when results are close. Avoid a combined score that hides a failure.
3. If both qualify and performance would decide the choice, or if order may have affected the result, repeat the pair in reverse order after cooling and fresh checks. Report each result and the range. If rankings reverse, keep the decision open. After a heat stop, resolve the cause before testing again.
4. Profile a failure before tuning. Follow [Q088–Q090](../decisions/02-systems.md) for the Balanced preset, starting with distant geometry, vegetation and shadows. Change one factor at a time, disclose quality loss and rerun affected checks at matched settings. Keep the original result.
5. Present any blocker before dropping a candidate. If neither qualifies, pause full production and review the architecture with the owner. Otherwise submit the evidence, trade-offs and recommendation. Record the owner's choice, approved exceptions, date, exact builds and conditions for reopening the decision.

[↑ Contents](#contents) · [Українською](ENGINE_EVALUATION_PROTOCOL_UK.md#eval-10)
