# Скіфія · B3 · Death and recovery

[Українською](UNITY_RECOVERY_UK.md) · [Game rules](../game-design/GDD.md#gdd-04) · [Q018, Q023–Q025](../decisions/01-survival.md) · [Q195](../decisions/04-governance.md) · [Engine check](ENGINE_EVALUATION_PROTOCOL.md#eval-05)

Launch **Skifia-Unity-B.app** without arguments on seed 1701. Recovery is available in free play only. B3 keeps the high-detail island and targets 60 FPS with MetalDisplayLink and vSync on a 60 Hz display. The trial covers drowning and a manual death trigger. The full survival systems and production saves are outside its scope.

**Each death gives you 30 active minutes to return.** Each launch lasts up to 15 active minutes. When the session ends, quit, let the Mac cool and relaunch. Your recovery time continues from the saved value. It counts down even far from the site, in inventory, storage, the map and while choosing where to respawn. Pause, switching away and exit freeze it.

## Try it

| Input | Action |
| --- | --- |
| **J** / **Shift+J** | Place a sleeping bag / bed on clear, dry ground outside the building plot. Repeat to move that one spot. Placement is free in this trial. |
| **1–6**, then **K** | Select a belt slot. Close panels, put building tools away and hold **K** for 1.5 seconds to trigger a test death. Release early to cancel. |
| **Ctrl** / **Space** | Dive / surface. Keeping your eyes underwater for 40 continuous seconds causes drowning. Surfacing restores your breath. |
| **1**, **2**, **3** after death | Choose a random spot on the starting beach, your sleeping bag or your bed if available. Each life starts with a new stone hatchet and torch. **Esc** pauses here. |
| **G**, **↑** / **↓** | Open the map and scroll through death sites. Follow the bearing and distance to each drop and check the time remaining. **G** or **Esc** closes the map. Press **Esc** in the world to pause. |
| **E** | Aim within 2.5 m and tap to collect either drop. Dive for loose items at depths of 2 m or more. |

Only the item or stack in your active hand drops separately. With an empty slot or a building tool active, everything goes into the pack. The recovery pack holds everything else you carried, including worn gear, other belt items and your equipped backpack with its contents. On land, look for both drops on reachable ground. When swimming or wading with your feet more than 0.15 m underwater, the pack floats and the held item sinks.

For new deaths, re-equipping your backpack restores the items in their original slots, including split stacks. Items from your body or hand go to the main inventory or belt first when they fit. With limited space, matching stacks can merge in the backpack. Uncollected items stay at the site under the original deadline.

When a deadline expires, the notice shows the same site number as the map, the location and only what was left. For example, **Time’s up · #1 · Seabed · Torch ×1** means the pack was already safe. Each site gets four active seconds. Save errors take priority.

## Harbour check on the M1

Use a disposable save. Check [space and cooling](ENGINE_EVALUATION_PROTOCOL.md#eval-02) before each launch and follow the [stop rules](ENGINE_EVALUATION_PROTOCOL.md#eval-03). Use **F1** for coordinates and **F2** for language. Equip boots and a backpack from the [beach chest](UNITY_INVENTORY.md), put cloth inside and leave supplies in storage. Place a sleeping bag ashore near the harbour.

Put five cloth in backpack slot 5 and five scrap in slot 1. Check both slots after pickup and again after restart. Measure from the first death using active game time. Count travel and time in menus that keep the game running. Record actual seconds alongside these expected checkpoints.

| Elapsed | Action and expected result |
| --- | --- |
| 0 min | Hold the torch and drown near X 960, Z −1330. Respawn at the bag. Locate the floating pack and the original torch on the seabed. Leave both in place. |
| 12 min | Collect only the pack. Pause immediately, quit and reopen offline. The original torch on the bottom has **18 minutes** left. Verify that you have your gear, cloth and the new torch. |
| 17 min | After 5 more active minutes, die on land with an empty belt slot selected. The map should show **13 minutes** for the original torch and **30 minutes** for the new pack. There is no second loose item. |
| 30 min | After another 13 active minutes, the first torch expires. Only the second marker remains, with **17 minutes** left. Take the pack and check that the marker disappears. |

## Repeat on separate copies

- Take the submerged torch first. Leave the area and return for the pack. Repeat on land near the [shelter](UNITY_CONSTRUCTION.md). Verify both drops are reachable and the structure and stored goods survive.
- Take 5 scrap from the beach chest. Die on land holding the torch. Respawn, take the other 8 scrap and split wood and stone to fill every free inventory and belt slot. Leave the backpack in the chest. Try taking the pack. Only 2 scrap should fit, leaving 3 and the old hatchet under the original deadline. Restart, free space and collect the remainder once.
- Quit before choosing a respawn point. Expect the same choice on reopening. Test all destinations, pause and loss of focus. Record revision, settings, item counts, timer readings, frame timing, memory and heat.

## Isolate the first F1 delay on the M1

On `38172e2`, the first **F1** press in 5 of 5 launches coincided with a Metal interval of at least 66 ms. In 4 of 4 later toggles, the peak was 16.7 ms. At the respawn choice, the first **F1** measured 66.7 ms while the stats stayed hidden, before beach selection. An isolated first beach respawn measured 16.7 ms. These timings establish correlation only.

Compare the candidate's default input path with `--skifia-unity-keys` on the same build. In focused standalone free play, the default handles unmodified **F1** and **F2** locally within the Mac app, with Unity as fallback. The switch forces Unity input. Unmodified **I** toggles the same diagnostics in B3 free play.

Before each launch, check [peak space](ENGINE_EVALUATION_PROTOCOL.md#eval-02), green memory pressure and 5 continuous minutes at `nominal`. Follow the [stop rules](ENGINE_EVALUATION_PROTOCOL.md#eval-03). Restore the same disposable save for each pair on seed 1701. Keep high detail, AC power, MetalDisplayLink and 60 FPS vSync on the same 60 Hz display.

1. Record Metal before input. Test physical keys and CGEvent separately. Warm up the helper without sending keys, then timestamp each actual dispatch in UTC. Keep screenshots outside measurement windows.
2. Start alive in a fresh process for each sequence. Try **F1** first, an unbound key then **F1**, **F2** then **F1**, and **I** then **F1**. Leave at least 5 seconds between inputs. Check that **I** shows stats and **F1** then hides them. Repeat four toggles and check for missed or double actions.
3. Restart at the respawn choice. Try **1** first with diagnostics off, then **F1**. Reverse the order on a fresh launch. Allow at least 5 seconds between keys in both runs. Record beach coordinates. Score the first respawn separately from the next four death and respawn cycles.
4. Align `UNITY_B3_DIAGNOSTICS` with `UNITY_B_FRAME` by frame and Metal by UTC. Separate key arrival, the gap since the previous update and the first stats draw. Mark a hidden panel as undrawn. Check the first playable frame, input delay, peak interval and counts of windows reaching 32.5 and 49.5 ms. A repeatable 66.7 ms gap or a delayed response fails the check.

Check `source=appkit` for F1 or `f2=appkit` for F2. The startup request alone cannot confirm delivery. `f1_to_poll_ms` and `f2_to_poll_ms` start at the local callback, excluding earlier system processing. A value of `-1` means unavailable. `previous_update_ms` spans the preceding update. `draw_frame=-1` means no stats repaint was observed before the next toggle or flush. Otherwise `draw_wait_ms` ends when the stats draw begins and `draw_ms` covers its CPU work. Check that modified keys pass through and switching away clears pending taps.

The first repaint prepares text for diagnostics and a restored player's HUD. The game saves the new life on a worker and keeps the choice screen active until the write succeeds. Timers continue. A failed write leaves the character dead and allows another choice. Pause and quit drain the write. Match the buffered `UNITY_B3_TRANSITION` entries to `UNITY_B_FRAME` by frame and to Metal by UTC. Request-to-result time includes polling. `worker_ms` measures the save itself on a successful write. Only the device can verify presentation.

## First F1 stutter · closed on 29 December 2026

On build `06ff18b`, one physical F1 press and one targeted CGEvent opened diagnostics through AppKit in separate launches on the M1. Both used the same disposable save, seed 1701, high detail, MetalDisplayLink and 60 Hz vSync. The first draw occurred in the input frame in both runs. Metal reported no interval reaching 32.5 ms during either measured segment.

| Input | Seconds after HUD | Frame read → drawn | AppKit to Unity poll | Peak near F1 | Measured intervals |
| --- | ---: | ---: | ---: | ---: | ---: |
| Physical keyboard | 4.60 | 282 → 282 | 10.76 ms | 16.67 ms | 3708 |
| CGEvent | 10.14 | 618 → 618 | 6.22 ms | 16.67 ms | 3721 |

Timing starts at the app callback. The peak comes from complete Metal windows overlapping the next 500 ms. Neither measure gives physical key-to-screen latency. An earlier attempt with no confirmed toggle had a 33.3 ms interval and was excluded. Thermal pressure remained nominal during both scored launches. These short stationary checks close the reported first-press problem for this build. Repeat after input, HUD or presentation changes and reopen if the hitch returns.

## What persists

B3 writes `Application.persistentDataPath/InventoryTrial/seed-1701.v3`. On first use it reads an existing `seed-1701.v2` or, if absent, `seed-1701.v1`, leaving both untouched. Check inventory and buildings after migration. Saves include recovery sites, remaining times, respawn points and any pending respawn. A living player restarts on the beach. Placement, death, respawn, pickup and expiry trigger a save. Pending timer changes save on pause, normal exit or after 5 active minutes without a save.

Older v3 sites retain their counts. Their original slot positions were never recorded. A new death with an equipped backpack adds 24 bytes for slot data. Earlier builds cannot read that extended record. Use separate disposable copies when comparing builds.

## Trial art

[Procedural models](../../prototypes/unity/RecoveryArt.cs) by Ingwarski, Скіфія are licensed under [CC BY 4.0](../../CONTENT_LICENSE.md). One unit is one metre. The pack measures about 0.54 × 0.39 × 0.56 m. Loose items reach 0.64 m in length. The sleeping bag and bed are each 1.94 m long. The props have one detail level and no colliders. Drawing stops beyond 48 m, or 24 m for loose items. The [asset register](../../prototypes/unity/assets.json) estimates 289 960 bytes for 10 shared meshes and 349 524 bytes for the shared 256 × 256 RGBA32 texture with mipmaps. Runtime memory remains to be measured.
