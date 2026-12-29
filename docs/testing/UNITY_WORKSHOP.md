# Скіфія · B4 · Automated workshop

[Українською](UNITY_WORKSHOP_UK.md) · [Workshop rules](../game-design/GDD.md#gdd-09) · [One clock](../game-design/GDD.md#gdd-13) · [Engine check](ENGINE_EVALUATION_PROTOCOL.md#eval-05)

**Will a full crate waste the last battery charge while you are away?** The press should make two fittings, stop, then make one more when you clear a space.

B4 adds a single preinstalled press to free play on seed 1701. This is part of the 0.0 engine evaluation. The production game’s power grid and conveyors come later. The separate [timed island workload](LOADED_ISLAND.md) keeps its own workshop settings.

## Start the press

1. Launch **Skifia-Unity-B.app** without arguments. Keep high detail, MetalDisplayLink and the 60 FPS vSync default on the 60 Hz display. Free play lasts up to 15 active minutes per launch.
2. From the starting beach, face **135°** and walk about **3 m** towards the yellow press on the teal bench at **X 790, Z −1284**. Put building tools away. Aim slightly down from within **4.5 m**. Check the energy, blanks and crate readings. **F2** switches languages.
3. Hold **E** for at least **0.36 s** to inspect. Release it and check that nothing starts. To start the press, tap and release **E** while aiming at it. A running batch shows the time remaining.
4. Once the crate holds a fitting, tap **E** to take exactly one. Check **Tab** and the belt for the new item. A fitting follows the usual [inventory](UNITY_INVENTORY.md) and [death recovery](UNITY_RECOVERY.md) rules.

The indicator is green while the press works, amber when the crate blocks production and red when the battery is empty. Confirm each state against the readings. Looking away before releasing **E** cancels the action.

If a sleeping spot or a recovery drop occupies the usual site on an older save, look east along the beach. At launch the game checks alternative sites every 6 m up to X 838. If every site is occupied, clear one and relaunch.

## Check the balances on the M1

Use separate disposable copies of the same unstarted save. Before each launch, check [peak disk space](ENGINE_EVALUATION_PROTOCOL.md#eval-02) and allow 5 continuous minutes at nominal thermal pressure with green memory pressure. Stay on AC and follow the [heat stop rules](ENGINE_EVALUATION_PROTOCOL.md#eval-03).

Start timing when the press starts. Each batch takes 60 active seconds (3 600 simulation ticks). It needs room for the result. When a fitting reaches the crate, the machine spends 4 energy and 2 blanks together. A full crate draws no power and earns no credit towards the next batch.

| Checkpoint | Energy | Blanks | In crate | Taken | Expected behaviour |
| --- | ---: | ---: | ---: | ---: | --- |
| Start | 12 | 10 | 0 | 0 | First batch begins. |
| 1 min | 8 | 8 | 1 | 0 | Second batch begins. |
| 1 min 30 s | 8 | 8 | 1 | 0 | Pause halfway through the second batch. |
| 2 min | 4 | 6 | 2 | 0 | Crate full. The press stops. |
| 5 min | 4 | 6 | 2 | 0 | The last charge is still available. |
| Take 1 | 4 | 6 | 1 | 1 | A fresh batch starts automatically. |
| 60 s after pickup | 0 | 4 | 2 | 1 | Battery empty. No further batches are possible. |

- **At the bench.** At the halfway checkpoint, close any panel, press **Esc**, quit normally and reopen offline. The game restores partial progress. Count the walk back from spawn as active time. Inventory, storage, the map and the respawn choice keep time running. Pausing, switching away and closing the app freeze it.
- **Away from the bench.** On the second copy, go more than **80 m** inland before the first fitting finishes. The press model, animation and collision switch off while its clock continues. Pause and restart at the same halfway checkpoint. After restarting, move away again. Return within **70 m** after 5 active minutes and compare the balances. Record actual travel time. The last fitting still needs the full 60 s after pickup.
- **Empty battery.** After the final checkpoint, take another fitting. The crate has space again but the press stays off. Quit and reopen. Expect 1 fitting in the crate and 2 collected.
- **Full inventory.** Leave the backpack unequipped. Fill all main and belt slots with other items. A failed pickup must leave the fitting in the crate. Free a slot, take one, then reopen and verify that it exists in exactly one place.
- **First F1 press.** In a fresh launch, press **F1** once before any other input. Check the first diagnostics draw and surrounding Metal intervals against the [B3 procedure](UNITY_RECOVERY.md). Record the build revision, input method, resolution, frame timing, memory, free space and thermal state.

## First step on the M1

On `ed74d90`, peak Metal intervals around the first forward step were 83.33, 66.67 and 16.67 ms across three launches. No save was logged at either stall. Another preview was open but idle. The cause remains unknown.

1. Close other previews. Repeat the preflight above and use the same build, save copy, camera and display settings. After the belt appears, wait 10 s without input, hold **W** for 1 s, then release. Run each mode in a fresh process, alternating the order on repeat. Keep physical keyboard trials separate from targeted CGEvent trials.
2. Compare the default (app-local physical WASD via AppKit) with `--skifia-unity-movement` (Unity WASD, native F1). Use `--skifia-unity-keys` as a control with both routed through Unity. Confirm the actual path in the deferred `UNITY_B4_STEP` log after quitting. Record `source=appkit` or `source=unity` and flag any fallback.
3. Match the event’s UTC timestamp to Metal windows spanning the preceding Update through 500 ms after the step. Report each peak and count intervals of at least 32.5 ms. The target is zero such intervals on the default path. `before_step_ms` measures time since the preceding Update. `step_ms` measures the controller call. Neither measures key-to-screen latency.
4. After timing, check **W+D**, **W+S**, **Shift+W** and **Ctrl+W** for normal diagonal speed, cancellation, sprint and crouch. Release keys while in a menu or out of focus. Verify no movement in menus and no stuck keys on return. Confirm in the running Mac player before closing the issue.

## Save and failure checks

B4 keeps `Application.persistentDataPath/InventoryTrial/seed-1701.v3`. Before the press starts, the game writes schema 3. Starting it switches the contents to schema 4 at the same path. Inventory, structures, recovery sites, completed batches, collected fittings and partial progress share one snapshot. Keep an untouched copy for earlier builds. Restarting the app cannot recharge this press or replenish its blanks.

Use only an isolated, disposable save folder. Record its permissions and restore them even if the test stops early. Never fill the disk. On separate copies, a denied start or pickup must show cancellation and leave the press and inventory unchanged.

1. Start the press. After the first successful batch, record hashes of the save and `.bak`. Before the second finishes, deny writes to the test folder while keeping reads available. Use a timed helper so Unity retains focus.
2. Leave the crate full and the game active. Look for “Check write access” and an automatic retry every 300 active ticks (5 s). Verify both files remain byte-identical through a failed retry. Check separate messages for lack of space, invalid data and other errors using simulated failures.
3. Restore write access without pausing, collecting or quitting. The next retry must clear the warning and save the full crate. Verify the backup matches the previous save before quitting. Relaunch and confirm exactly 4 energy, 6 blanks, 2 in the crate and 0 taken.

On GitHub, check for `CSHARP_WORKSHOP_OK` in the simulation tests and `UNITY_B4_HUD_OK`, `UNITY_B4_PRESS_OK` and `UNITY_B4_RESTART_OK` in the Unity checks. Record physical input, visibility and sustained performance separately in native play.

## Trial art

The [press](../../prototypes/unity/WorkshopSite.cs) and [fitting icon](../../prototypes/unity/InventoryArt.cs) are original procedural assets by Ingwarski, Скіфія, licensed under [CC BY 4.0](../../CONTENT_LICENSE.md). One world unit is one metre. The assembly measures 2.68 × 0.90 × 2.12 m and uses 3 box colliders, one level of detail and a shared 256 × 128 RGBA32 texture with mipmaps. The 5 meshes total 2 340 triangles, or 2 852 when both fittings are visible. The game retains the inactive model between visits. See the [asset register](../../prototypes/unity/assets.json) for the estimated cost. Measure actual memory in the running app.
