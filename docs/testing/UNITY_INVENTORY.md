# Скіфія · Inventory on the beach

[Українською](UNITY_INVENTORY_UK.md) · [Inventory rules](../game-design/GDD.md#gdd-06) · [Landscape controls](UNITY_LANDSCAPE.md) · [High detail](UNITY_HIGH_DETAIL.md)

Launch **Skifia-Unity-B.app** without arguments. This first Unity inventory trial starts on the beach at seed 1701 with the high-detail landscape from Prototype A. Free play targets 60 FPS with vSync on a 60 Hz display. You have 15 minutes of active play. Time keeps running while you browse your inventory or the chest.

## Try it

- Look slightly down at the wood, stone or cloth near you. Hold **E** to inspect a bundle. Releasing after inspection leaves it in place. Tap **E** to pick it up or to open the nearby chest.
- Press **Tab** for inventory and **F2** to switch languages. Choose a belt slot with **1–6** or the mouse wheel. You start with a stone tool and a torch.
- Left-click a stack to select it. Drag to move, merge matching stacks or swap items. Right-click to split off half. For an exact split, select the amount and use the split button.
- **Shift-click** or use the quick action button to transfer items between the open chest and your inventory. With the chest closed, use the same action on clothing in your inventory to wear it, or drag it to its equipment slot. Sorting combines stacks in the main inventory and backpack, leaving the belt, equipment and chest alone.
- **Esc** closes the inventory. Press **Esc** again to pause. Switching away also pauses play. For the low-detail benchmarks in B, hold **Left Alt** (left **Option** on Mac) and press **3–6**. Keys **7–9** work as in A.

## External mouse check

On seed 1701, press **F1** in free play. The three wheel counters show vertical scroll events seen by the interface, eligible gameplay frames with a vertical delta, and belt changes successfully saved from those frames. The interface only observes. A frame moves at most one slot. A simultaneous number key wins. The first 128 observations per session include frame numbers in the local player log while diagnostics are on.

Start at slot **1**. Turn the physical wheel one notch at a time with a short gap. Cross the boundary between **1** and **6** in both directions. Repeat after closing the chest and after closing **Tab**. Scrolling inside a panel must leave selection unchanged. Quit and verify the final slot after reopening. Record skipped or doubled steps and all three counters. Several events can share a frame. Test injected input separately from physical input.

## Check on Mac

Start with a fresh, disposable trial save. The main inventory has 24 slots, the belt 6 and the chest 12. The chest contains supplies, scrap and gear for all 7 equipment slots (cap, mask, jacket, gloves, trousers, boots and backpack).

1. Leave the backpack in the chest. Pick up 18 wood and 6 cloth. Transfer the stack of 8 scrap from the chest. Split the wood and cloth across 23 slots so that every main slot is occupied. Skip sorting.
2. Shift-click the remaining 5 scrap in the chest. Check that the game reports 2 moved, the carried stack reaches its limit of 10 and 3 remain in the chest. Try again. Neither count should change.
3. Select the torch. Walk away, return and check the chest. Quit and relaunch. Verify both scrap counts, the selected belt slot and the absence of the collected bundles.
4. Sort to free space. Equip the backpack to open 12 more slots. Place an item inside and try to remove the backpack. It must stay equipped until emptied. Try putting boots in the mask slot. Both slots must retain their contents. Equip the boots correctly and check the portrait.

The original B1 app saves to `Application.persistentDataPath/InventoryTrial/seed-1701.v1`. [B2](UNITY_CONSTRUCTION.md) imports this file and keeps it intact. It saves inventory and construction together in `seed-1701.v2`. World time and player position restart. Crafting, resource gathering, combat and death are outside this trial.

The project generates the beach props, 128 × 128 icons and a 256 × 512 portrait without external assets. The chest and bundles use small, fixed meshes at a single level of detail. Only the chest blocks movement.

The [project licence](../../CONTENT_LICENSE.md) covers original art by Ingwarski (CC BY 4.0) and source (MIT). One world unit equals one metre. The chest collider measures 1.08 × 0.56 × 0.64 m. The five meshes total about 5 400 triangles. In B1, the shared prop texture, 13 icons and portrait use about 2.42 MiB of uncompressed texture data with mipmaps. The [B4 workshop](UNITY_WORKSHOP.md) adds a fitting icon, bringing the estimate to 14 icons and 2.50 MiB for the same set. These estimates exclude CPU copies, driver overhead and the press model.

GitHub checks the item rules and 5 000 seeded operations. The packaged Mac player targets the four props without graphics, writes disposable saves and reads them in a second process. This leaves pointer input, presentation and sustained performance for the M1 playtest.
