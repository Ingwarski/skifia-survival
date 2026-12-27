# Скіфія · B2 · Construction and structural stability

[Українською](UNITY_CONSTRUCTION_UK.md) · [Building rules](../game-design/GDD.md#gdd-07) · [Inventory](UNITY_INVENTORY.md) · [Engine check](ENGINE_EVALUATION_PROTOCOL.md#eval-05)

Launch **Skifia-Unity-B.app** without arguments. On seed 1701, build a shelter and a supported balcony on the beach. The trial keeps the high-detail island and targets 60 FPS with vSync on a 60 Hz display. Each launch gives you 15 minutes of active play. Browsing storage takes game time. Pause, loss of focus and exit stop the clock.

## Find the plot and build

Follow the bearing west-southwest from the starting supplies. Take out the plan to see the grid of **4 × 3 cells**, each 3 m square. Move close enough to aim at the ground or deck within 7 m. Stand clear of the preview.

| Input | Action |
| --- | --- |
| **B** | Take out the plan or put it away. |
| **Right-click**, then **left-click** | Open the radial menu and choose a piece. |
| **R**, then **left-click** | Rotate in quarter turns as needed, then place. Check the cost, stability and any reason for rejection first. |
| **V** | Switch between plan and hammer. Aim the hammer at an existing piece. Left-click to upgrade one tier or press **X** to dismantle. |
| **Esc** | Close the picker, then put away the tool. |
| **E** | With tools away, operate a door or open a chest. |

Each twig piece costs **1 wood**. The successive upgrades cost **2 wood → 2 stone → 1 sheet metal → 1 high-quality metal (HQM)**. Wood and stone come from your inventory, belt or equipped backpack. The trial kit supplies 12 sheets and 6 HQM. Dismantling returns the entire investment. If the refund will not fit, the piece stays in place.

## Check on the M1

Use a fresh, disposable trial save. Check [free disk space](ENGINE_EVALUATION_PROTOCOL.md#eval-02) and wait for 5 continuous minutes of nominal thermal pressure and green memory pressure. Follow the [stop rules](ENGINE_EVALUATION_PROTOCOL.md#eval-03) throughout play. Press **F1** for position and **F2** to switch languages. Use the two middle cells of the middle row.

1. Pick up **18 wood, 12 stone and 6 cloth** on the beach. Leave the beach chest untouched. Place a foundation in the western cell (X 774, Z −1284). Expect 100% stability and 17 wood left.
2. Try a balcony in the eastern cell (X 777, Z −1284). With no pillar it must fail and leave all 17 wood. Place a pillar there, then a balcony in **that same cell**. Expect 94% stability on the balcony. Add a railing on its east edge. Try removing the foundation with the hammer. The balcony still needs it, so the attempt must leave the structure and materials unchanged.
3. On the foundation, add a west wall. Try a roof. It needs a second full frame. Add a north door, then fit the roof and place the home chest. Use the hammer to upgrade the railing through all tiers. Expect **8 wood, 10 stone, 11 sheets and 5 HQM** remaining.
4. Approach from the north. Check that the closed door blocks entry, open it and jump onto the deck if needed. Put the 6 cloth in the home chest. Close the chest and try dismantling it. It must stay intact with the cloth inside. Leave the door open.
5. Walk more than **80 m** from the plot centre to unload the structure. Return within **70 m**. Check the supports, armoured railing, open door, cloth and material counts. Quit, relaunch and check again from the beach. The home chest has 12 slots of its own. The beach chest must still have its original contents.

**Optional stairs check.** After verifying the saved shelter, dismantle the roof, then the north door. Expect 1 wood back each time. Build the door on the south edge and an upper floor in place of the roof. Place a foundation immediately north of the shelter and add stairs facing south. Keep both ends clear and walk up to the landing. A stair cell cannot also contain a chest, roof or upper floor.

## First approach and standing aim

On a fresh launch, collect the beach bundles without moving. From X 786, Z −1280, face west at 270° and look down toward the sand. Open **B** outside the plot, wait for a steady frame rate and hold **W** for 3 seconds. Keep screenshots and menu changes outside this interval. Record the worst displayed frame interval in Metal, including the first preview. Compare with the earlier 250 ms gap. Repeat with a fresh plot and the same heading. Check for any flash at startup.

At X 775.8, Z −1280, face 202° and aim about 22° down. Check that the foundation snaps to X 774, Z −1284 in both stances. After building, stand near X 774, Z −1281.2. Aim through the closed door toward the chest. **E** should open the door first and the chest on the next press. Repeat crouched. Check the hammer on the deck. A wall must still block the chest. The use limit is 3.25 m and tools reach 7 m.

With **F1** enabled, the player log records the target on **E** and the elapsed time across the first preview frames. Use Metal for displayed frame times. The hosted player checks collider selection, reach, occlusion and saved contents. The M1 check covers mouse and keyboard input, visual quality and frame pacing.

## Measuring short frame gaps

On seed 1701 keep high detail and 60 Hz vSync. In two runs of `f0190db` all 3 windows peaking near 50 ms overlapped screenshots or likely helper launches. The one-second samples cannot establish the cause.

1. Use a disposable save and one persistent input process. Separate screenshots from timing by at least 2 seconds. Mark each span with `done label:measure` and `done label:endmeasure`. Avoid captures, launching processes, checking logs or hashing files within spans. Keep thermal protection active.
2. Repeat the same actions on both builds. Turn, aim and press **E** on empty ground as a control. In another span, aim through the open door and repeat 24 chest open/close pairs standing still. Verify all 6 cloth and the unchanged save afterwards. Also recheck dragging, the wheel, pause slider and resume.
3. With **F1** enabled, pause or quit to write up to 128 buffered records and the overflow count. `UNITY_B_FRAME` measures the gap to the next Unity update. Cursor and save time can overlap input or GUI time. Use Metal for display timing.
4. Run the analyzer on the private launch prefix with `.appstart`, `.actions`, `.metal`, `inputs.json` and optional `.finish`. The first and last completed labels bound active play. A new action after more than 2 seconds of silence suggests a helper launch. Keep all windows in the overall result. Compare peaks including edges and counts of full windows reaching 32.5 and 49.5 ms. Investigate any repeated 50 ms gaps in capture-free play.

```sh
python3 -B tools/check_b2_frames.py evidence/SESSION/b1 --require-measure
```

GitHub checks chest cycles and reuse of HUD assets before and after restart. Only foreground play on the M1 measures native frame pacing.

### First chest opening

On `461ef9b` the standing player's first home chest cost 16.25 ms of GUI work. The next 23 opens had a median of 1.20 ms. The same Metal window peaked at 33.33 ms and included a separate 31.67 ms Unity update two frames before opening. Keep both observations in the comparison.

In free play the first usable repaint prepares the panel text offscreen at the inventory scale, including both languages and both chest headings. Expect one `UNITY_B_PANEL_WARM` before interaction. The pass must leave the world, cursor, storage and selection untouched. GitHub verifies the text requests on fresh and restored sessions without a graphics device. Only the foreground player exercises Unity's actual font layout.

1. Launch a fresh process on seed 1701 with the saved open doorway and 6 cloth in home storage. Enable **F1** before any panel opens. Confirm no panel flashes, high detail and 60 FPS vSync. Keep the same standing view through the doorway.
2. Run the chest block first. Keep all 24 open/close pairs, including the first **E**. If using CGEvent, prepare an unposted key event before timing and buffer actual dispatch timestamps. Never send a practice press. Take verification screenshots outside the block. Pause afterwards to flush F1.
3. With the matching `.player.log` alongside the trace, run the command below. Compare first-open GUI time, later median and preceding recorded update with the baseline. Aim for a first open within one 16.67 ms refresh and no Metal interval reaching 32.5 ms during opening. Repeat across fresh launches before claiming a fix. Verify the home and beach inventories, both languages and the unchanged save.

```sh
python3 -B tools/check_b2_frames.py evidence/SESSION/b1 --first-chest
```

### Metal presentation and cursor handoff

On `9d7f685`, 10 of 11 slow one-second windows during the automated 24-pair block also had a wait of at least one refresh for the next Metal drawable. None of the other 36 windows did. Slow updates also occurred while standing still. A separate close spent 18.32 ms in the cursor path. These are separate leads. The two maxima in a Metal window can come from different frames.

The Mac build enables [Unity's Metal display link](https://unity.com/releases/editor/whats-new/6000.3.11f1). GitHub checks the Editor setting before and after export. The headless player uses a simulated pointer to check 24 chest cycles, including 12 closes without recapture, on each launch. [Locking hides the pointer](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Cursor-visible.html). Free play changes the lock only when needed and restores visibility if still hidden after release.

1. Launch without a display-link environment override. Look for `CAMetalDisplayLink created` in the player log. If missing, mark activation unconfirmed. Verify the same high detail, resolution, 60 Hz and `fps=60 vsync=1`.
2. Compare the first-opening block above and an equally framed stationary control. Report complete windows reaching 32.5 ms, their overlap with waits of at least 1000/60 ms, and peak GPU time. In `--first-chest`, compare slow Unity updates with and without pointer writes. The F1 fields `lock_ms` and `visible_ms` measure setters within `cursor_ms`, which includes device reads. Older logs have only the combined time.
3. Outside timing, check the visible pointer, drag, wheel, mouse close, **E**, **Tab**, **Esc**, radial menu and focus loss. Expect no recapture until resume after focus loss and no camera jump on recapture. Verify 30 FPS, pause and return to 60 FPS vSync. Keep the M1 thermal monitor active.

### Movement and presentation

On `bcd0339`, eight complete one-second Metal windows reached 33 ms before the chest cycles. Four overlapped screenshots. The main westward walk was clean. Only one of seven windows overlapping walking input reached 33 ms, during a position correction. The helper launches and captures make the cause uncertain.

Reserve vegetation lists before walking. Skip empty or fully offscreen ground cover cells and distant non-shadow-casting grove cells outside the view, with room for wind. Keep the original shadows, detail distances, colliders, input and fixed timestep. GitHub checks the view bounds on turns and cell crossings, then tests the standing approach on fresh and restored construction data.

1. Compare both revisions on AC after the [thermal and storage checks](RESOURCE_PLAN.md). Confirm high detail, matching resolution, MetalDisplayLink and 60 FPS vSync as above. Use the same disposable seed 1701 beach start, open doorway and six cloth in the chest. Stand facing west. Enable F1.
2. Run `tools/b2_walk.py` through one already running controller with guarded walk, look and wait callbacks. Keep focus and heat checks active. Hold still for eight seconds, walk three forward and backward pairs of three seconds each way, then walk west and turn towards the doorway. Keep captures, helper launches and action log writes outside the timed sequence. Check the final standing pose and unchanged save afterwards.
3. Run `python3 -B tools/check_b2_frames.py evidence/SESSION/b1 --movement`. For each phase report complete windows reaching 32.5 ms, skipped frames, and the maximum including boundary windows separately. Target zero skips and zero slow windows. Keep Metal presentation distinct from Unity update intervals. On the candidate, F1 reports steps, horizontal travel and vegetation CPU time (`grove_ms`) for slow updates. `UNITY_B_MOTION` covers the whole F1 session, including setup. A clean pass covers only this route.

## Trial boundaries

Every balcony needs a pillar underneath and an edge-connected path to a foundation. Each balcony along the shortest path reduces stability by 6 percentage points. Corners do not connect. Upgrades preserve the load path. The trial supports up to 64 pieces on this plot. Damage, repair, upkeep and decay come later.

Successful changes save the structure and inventory together in `Application.persistentDataPath/InventoryTrial/seed-1701.v2`. On first use, B2 can read an existing `seed-1701.v1` without overwriting it. The player restarts on the beach with a fresh clock. No production save is used.

Record the build revision, actual results, frame timing, memory and thermal state.

## Construction assets

Free play prepares the grid, foundation, finishes and tool icons at launch. The camera submits the grid, preview and solid foundation once inside its near clip distance to prepare the rendering paths. These draws have no colliders and change no saves. Other meshes still load on demand.

[Building meshes](../../prototypes/unity/BuildArt.cs), [plot markings](../../prototypes/unity/BuildSite.cs) and [tool icons](../../prototypes/unity/BuildDisplay.cs) are original procedural work. Redistribution follows the [MIT licence](../../LICENSE). The trial uses the existing Unity Lit shader. No external model or texture download is required.

- Each 3 m bay has 2.8 m between floors. A built piece uses one renderer and 1–9 box colliders. Stairs have a continuous ramp. The opening of a sliding door is 1.2 × 2.18 m. Aim at the frame to close it. The grid and preview have no collision.
- A single level of detail streams with the plot. At most 64 placed pieces, one preview and one grid are visible. The largest piece has 2,272 triangles. The 55 possible shared meshes are created on demand. Together their raw geometry is estimated at 4.58 MiB. Two 512 × 512 textures use about 1.33 MiB for surfaces with mipmaps and 1 MiB for icons. These estimates exclude engine overhead.
