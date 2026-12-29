# Скіфія · Development Roadmap

[Українською](DEVELOPMENT_ROADMAP_UK.md) · [Vision](../product/PRODUCT_IDEA_AND_GAME_VISION.md) · [Game design](../game-design/GDD.md) · [Decisions](../decisions/README.md) · [Engine protocol](../testing/ENGINE_EVALUATION_PROTOCOL.md)

**Edition 1 · 17 December 2026 · Pre-production**

The first playable promise is a trip home. Start on the beach, put food and a bed under a roof, risk a visit to the harbour and return with something worth keeping. Each later release gives that same home a new use. By the end, a storm that once forced the player indoors can supply water and power while they are away.

**Now · 0.0.** The owner confirmed movement in Godot. The [Unity Prototype A Mac build](https://github.com/Ingwarski/skifia-survival/actions/runs/50180067243) passed physics checks and started headlessly. The Unity interaction trial now covers [inventory](../testing/UNITY_INVENTORY.md), [construction](../testing/UNITY_CONSTRUCTION.md), [B3 death and recovery](../testing/UNITY_RECOVERY.md) and the [B4 automated workshop](../testing/UNITY_WORKSHOP.md). The matched native comparison remains open. The owner will choose the engine and visual treatment after reviewing the evidence.

The [release order and minimum scope](../decisions/03-release.md) come from Q129–Q147. The work breakdown, examples and order within each release are proposals. Estimate dates after measuring the first working builds, import costs and native test turnaround. Keep a missed feature visible until delivered or explicitly changed by the owner.

<a id="contents"></a>

## Release map

| Milestone | What becomes possible | GitHub |
| --- | --- | --- |
| [0.0 · Engine evaluation](#release-0-0) | Compare the same trip on two engines and choose from evidence. | [Track](https://github.com/Ingwarski/skifia-survival/milestone/1) |
| [0.1 · Survive the first night](#release-0-1) | Return with loot, recover after a death and resume tomorrow. | [Track](https://github.com/Ingwarski/skifia-survival/milestone/2) |
| [0.2 · Build a lasting home](#release-0-2) | Expand, furnish and maintain a house on difficult ground. | [Track](https://github.com/Ingwarski/skifia-survival/milestone/3) |
| [0.3 · Explore the island](#release-0-3) | Read landmarks, plan around hazards and open new routes. | [Track](https://github.com/Ingwarski/skifia-survival/milestone/4) |
| [0.4 · Trade and research](#release-0-4) | Decide whether to use, sell or study a rare find. | [Track](https://github.com/Ingwarski/skifia-survival/milestone/5) |
| [0.5 · Travel by land, water and air](#release-0-5) | Bring cargo back from farther away. | [Track](https://github.com/Ingwarski/skifia-survival/milestone/6) |
| [0.6 · Grow food and manage water](#release-0-6) | Produce food through dry weather with finite supplies. | [Track](https://github.com/Ingwarski/skifia-survival/milestone/7) |
| [0.7 · Power the base](#release-0-7) | Keep a chosen device running through the night. | [Track](https://github.com/Ingwarski/skifia-survival/milestone/8) |
| [0.8 · Automate production](#release-0-8) | Return to finished goods and account for every input. | [Track](https://github.com/Ingwarski/skifia-survival/milestone/9) |
| [0.9 · Follow events and dive](#release-0-9) | Follow a broadcast or search a wreck on your own schedule. | [Track](https://github.com/Ingwarski/skifia-survival/milestone/10) |
| [1.0 · Final acceptance](#release-1-0) | Keep playing the same world offline through an update. | [Track](https://github.com/Ingwarski/skifia-survival/milestone/11) |

## Protect the Mac throughout development

Target the 16 GB M1 MacBook Air. Keep the working copy small. Use free standard GitHub-hosted jobs for eligible data checks, simulation, builds and package inspection. Check license terms and runner capacity before an import. Keep private evidence, paid services and the personal Mac out of public workflows. Follow the [resource plan](../testing/RESOURCE_PLAN.md).

| When | Action | If blocked |
| --- | --- | --- |
| Before a download, import, build or trial | Apply the [disk check](../testing/ENGINE_EVALUATION_PROTOCOL.md#eval-02). Estimate peak additional storage across overlapping archives, app copies, scratch space, caches, saves, swap growth and sync. Include uncertainty in this estimate and compare it with current free space on each storage pool. | Unknown cost, missing readings or a shortfall means hold. Continue with small fixtures, design and eligible remote jobs. Preserve the working app, backups and originals. |
| Before and during native work | Run one heavy task at a time. Start with 5 continuous minutes at `nominal`, green memory pressure and fresh free-space readings. Monitor throughout using the [stop rules](../testing/ENGINE_EVALUATION_PROTOCOL.md#eval-03). | At `fair` add no load. End a trial at `serious`. Stop immediately on `critical`, uncomfortable heat, lost safety readings, red memory pressure, yellow for 30 seconds or a storage shortfall. Keep partial results, investigate and cool before a fresh attempt. |
| Before installing a candidate | Measure the unpacked app and all mandatory content together. **Installed size ≤ 10 GB**. Prefer **≤ 8 GB** game memory. Download one standalone build at a time. | Reject an oversized package. Record memory exceptions and profile the cause. A host shortage leaves the engine question open. |

Use `python3 tools/engine_preflight.py` for a read-only snapshot. For a planned operation supply `--peak-bytes` with the estimated additional startup-disk bytes. Even `READY_FOR_REVIEW` needs the cooling history and checks of any other destination. Archive inactive evidence privately on Google Drive. Verify destination, access, size and checksum before retiring eligible temporary copies.

## What makes a playable release ready

1. **Specify and test.** Start each change with a player action, initial state, expected result and failure case. Check local, distant, paused and restored simulation. Track asset origin, rights, scale, collision, detail levels and cost. Name temporary assets and assign their replacements.
2. **Keep one world safe.** Version saves, back up before migration and rehearse failure on disposable data. Preserve a working app for rollback. Block acceptance on corrupt saves or critical crashes. Any unavoidable wipe requires owner approval. Never test on the player's only copy.
3. **Prove it on the M1.** Install `Скіфія.app` and launch offline without an editor, account or launcher. Repeat prior journeys and the new check below, including failure paths. Exercise the keyboard and external mouse, both interface and voice languages independently, interaction, animation, sound and visual continuity.
4. **Measure the release.** Use the [scene budgets](../testing/ENGINE_EVALUATION_PROTOCOL.md#eval-01) and record actual pixels, frame pacing, memory, heat and interruptions. Plan 15 minutes for smoke checks, 60 for normal play and 90 for thermal qualification. At major milestones add 3 hours of extended play and 8 hours of automated endurance in isolation. Respect every stop. Never add interrupted runs together.
5. **Hand it to the owner.** Provide the tested revision, build, launch and recovery instructions, known defects, settings, seed and missing evidence. Separate implemented, automatically tested, verified on the Mac and owner-approved work. Record the playtest and any exceptions. Keep a stable build and its evidence before expanding scope. See [Q169–Q193](../decisions/04-governance.md) for ownership and publication.

<a id="release-0-0"></a>

## 0.0 · Engine evaluation

**Entry.** Use the [evaluation protocol](../testing/ENGINE_EVALUATION_PROTOCOL.md) to compare Godot 4.8 first, then Unity 6 URP on the same Mac. Prototype systems are disposable. Even a successful comparison leaves production implementation to be verified.

| Work in order | Deliverable | Evidence to advance |
| --- | --- | --- |
| Prepare the workload | Version the [shared manifest](../../tests/fixtures/engine-evaluation/island.json) and run the [validator](../../tools/check_island.py). Fix the 1.5 × 1.5 km extent, camera route, scene times, load and budgets. | Reject missing intervals and changed workloads. List missing assets, hashes and build details. A valid schedule alone cannot start a scored trial. |
| Bind the actual inputs | Prepare the shared terrain, placements, licensed art, replay, saved state and runtime counters. Record exact engine versions, renderer, build instructions and resource estimates. | Match source hashes, output resolution, checkpoint counts and route tolerances. Inspect the standalone arm64 packages before local transfer. |
| A · Landscape | Walk, run, swim and turn between forest, rocks, snowy slopes and animated ocean. | Offline launch and a capped 15-minute movement test at 30 FPS. Investigate seams or stalls before adding systems. |
| B · Interaction | Add inventory, supported construction, death recovery, physics, NPCs, vehicle cargo, production and save restoration. | Reproduce the [state checks](../testing/ENGINE_EVALUATION_PROTOCOL.md#eval-05) in both native apps. Reconcile every missing or duplicated item. |
| C · Sustained play | Compare the coast, dense forest, harbour with 20 active NPCs and a furnished automated base in a storm. Use the same fixed 1600 × 1000 scene and native interface. | Compare all 24 scene intervals over 60 minutes. Qualifying candidates face a separate 90-minute heat trial covering 36 intervals. Preserve stops and failed attempts. |

**Prepared now.** The proposed test seed is 1701. The [weather and production fixture](../../tests/fixtures/engine-evaluation/simulation_and_weather.json) repeats the light and weather cycle every 600 seconds while the workshop keeps running. From 360 energy and 180 blanks it should produce 60 fittings in 60 minutes and 90 in 90 minutes. These are expected counts for the test only. The [small-crate example](../game-design/GDD.md#gdd-09) separately tests a blocked output.

Run `python3 tools/check_island.py` from the repository root. Add `--schedule sustained` or `--schedule thermal` to print the timed checkpoints. A successful check validates the plan. It cannot establish how either engine plays.

**Shared terrain.** The [heightmap, biome layout and asset register](../testing/SHARED_TERRAIN.md) are available with proposed site positions, timed paths and source decoders. The native comparison is still open.

**Shared trial.** The [initial world, movement and camera replay, tolerances and settings](../testing/TRIAL_REPLAY.md) are proposed. Both engines receive the same commands. The atlas previews the expected path.

**Prototype A.** The [Godot landscape and movement guide](../testing/GODOT_LANDSCAPE.md) describes the private arm64 build, controls and hosted checks. The [Unity guide](../testing/UNITY_LANDSCAPE.md) covers the same island and movement, activation and private builds.

**Next.** Check disk space and thermal pressure before each M1 session. On disposable saves, run B4 beside the press and beyond its loading range. Pause and restart midway through the second batch. Compare energy, stock and output after 5 active minutes, take 1 fitting and check the final batch. Recheck the B3 harbour and land deaths across restarts, including both deadlines. Repeat the interaction checks in both engines under matching conditions before sustained testing.

**Exit.** Show the owner paired gameplay, stills, recordings, late-session results, development overhead and visual compromises. Explain blockers before dropping either candidate. If neither qualifies, pause full production and revisit architecture. Record the chosen version, visual approval, exceptions and reasons to reopen the decision before starting 0.1.

[↑ Release map](#contents) · [Українською](DEVELOPMENT_ROADMAP_UK.md#release-0-0)

<a id="release-0-1"></a>

## 0.1 · Survive the first night

**Entry.** Start from the approved engine and a reproducible offline application. Build the smallest complete journey on the full island. Develop the following steps in order, keeping each earlier step playable.

1. **Beach and clock.** Generate reachable beaches and resource routes. Add the first-person body, movement, weather, survival needs, daylight and night. Establish world creation, input, pause, autosave, recovery and both languages early.
2. **Food and shelter.** Gather, split stacks, cook, process materials and craft. Build a dry room with storage and a sleeping bag. Make HQM available before the upgrade that needs it. Include basic upkeep and a route to both workbenches without electricity.
3. **First outing.** Encounter wildlife, find a guarded site, choose what to carry home and store the find. Provide a working vehicle. Test the essential route on foot without relying on a later transport system.
4. **Loss and return.** Respawn on a beach or at an available sleeping bag or bed. Recover the held item separately from equipment and inventory. Test consecutive deaths on land and in water. Save, quit and return with the home intact.

**Required minimums · Q134**

| Minimum | Required |
| --- | ---: |
| Island extent | 1.5 × 1.5 km |
| Biomes | 3 |
| Major sites | 3 |
| Minor sites | 6 |
| Animal species | 4 |
| NPC categories | 2 |
| Collectible resources | 12 |
| Distinct craftable outputs | 50 |
| Structural pieces | 20 |
| Construction material tiers | 5 |
| Workbench tiers | 2 |
| Weather conditions | 3 |
| Working vehicles | 1 |

Count outputs once. Colour variants and material upgrades add no distinct recipes. Count structural pieces separately from furnishings. The [example island and recipes](../game-design/GDD.md#gdd-14) and [first-night costs](../game-design/GDD.md#gdd-15) are proposals for playtesting.

**Exit.** Complete a day and night on each of two fresh seeds without developer grants. Trace every prerequisite. At the harbour, a death leaves the backpack floating and the held torch on the bottom. Collect the bag after 12 active minutes. Reopen offline with 18 of the original 30 minutes left for the torch. A later death keeps an independent deadline. Verify buildings, stored goods and learned recipes survive. Give the owner a playable build.

[↑ Release map](#contents) · [Українською](DEVELOPMENT_ROADMAP_UK.md#release-0-1)

<a id="release-0-2"></a>

## 0.2 · Build a lasting home

**Entry.** Bring forward the occupied shelter, resource costs, collision and stored items from 0.1. Try the same extension on a slope and at the waterline.

**Build.** Expand [construction](../game-design/GDD.md#gdd-07) with placement previews, rotation, structural support, balconies, repair, demolition and furnishing. Protect approaches to major sites. Preview the materials needed at the next upkeep interval. Keep the material order from twig through wood, stone and sheet metal to armoured construction using high-quality metal (HQM).

**Exit.** Reject an unsupported floor without charging the player. Add support, complete the balcony and upgrade it. Reopen an older save with a stocked chest. Compare connections, cost and contents. Run out of upkeep during active play and verify that time offline caused no further decay.

[↑ Release map](#contents) · [Українською](DEVELOPMENT_ROADMAP_UK.md#release-0-2)

<a id="release-0-3"></a>

## 0.3 · Explore the island

**Entry.** Keep access to the first guarded site and the player's home. Use the existing generation checks to test each [new route](../game-design/GDD.md#gdd-02) before population.

**Build.** Develop the island toward 8–12 distinct locations. Vary biomes, hazards, wildlife, loot, tunnels and access puzzles. Use Ukrainian signs and landmarks to suggest optional routes. Add local patrols, search, return and distant simulation. Distinguish the fictional Russian occupation force from traders, civilians and settlement security. Exclude simulated rival players and deliberate raids on the home.

**Exit.** Reject a seed that locks the only access card behind its own door. Restore access and walk the route without debug tools. At a cleared post, wait the default 20 active minutes in view. Verify no visible respawn. Leave, save, return and check for duplicate NPCs or replenished containers caused by loading.

[↑ Release map](#contents) · [Українською](DEVELOPMENT_ROADMAP_UK.md#release-0-3)

<a id="release-0-4"></a>

## 0.4 · Trade and research

**Entry.** Use the materials, workbenches and site rewards already obtainable on the island. Trace the [recipe and trade paths](../game-design/GDD.md#gdd-06) before adding dependencies.

**Build.** Expand the protected settlement, trade, recycling, repairs, blueprints, the technology tree and all 3 workbench tiers. Introduce industrial recipes when their inputs exist. Keep ordinary hand crafting useful. Show missing ingredients and preserve queue state when a player moves out of range.

**Exit.** Attempt a purchase without enough scrap. Verify unchanged stock, wallet and inventory. Learn a recipe and confirm it survives death. In separate disposable worlds verify that a confirmed map wipe retains learning and a full wipe removes it. Cancelling either must preserve the world.

[↑ Release map](#contents) · [Українською](DEVELOPMENT_ROADMAP_UK.md#release-0-4)

<a id="release-0-5"></a>

## 0.5 · Travel by land, water and air

**Entry.** Retain the first working vehicle. Use connected routes, streaming and cargo inventories to expand [transport](../game-design/GDD.md#gdd-10) one travel mode at a time.

**Build.** Develop mounts, cycles, road and snow vehicles, surface boats, rail and underground carts. Add late-game flight once long sightlines and fast crossings are measurable. Keep ordinary fast travel out. Coordinate submerged vehicles with the diving work in 0.9.

**Exit.** Park a loaded vehicle, unload the region by travelling away, save and return. Verify position, condition, fuel and cargo exactly once. Cross land, coast and a busy site at speed. Record streaming stalls and missing collision. Repeat from the air under the same resource limits.

[↑ Release map](#contents) · [Українською](DEVELOPMENT_ROADMAP_UK.md#release-0-5)

<a id="release-0-6"></a>

## 0.6 · Grow food and manage water

**Entry.** Start from established weather, food effects, storage and the active world clock. A small garden must work before electrical irrigation arrives.

**Build.** Expand [food and farming](../game-design/GDD.md#gdd-08) through manual watering, rain collection, water quality, crops, breeding, cooking, teas and animal care. Track finite supplies and growth when the region is unloaded. Prepare pumps and sprinklers for powered use in 0.7.

**Exit.** Water identical plots by hand in dry weather using a measured barrel supply. Stay nearby in one run and cross the island in the other. Compare consumption, crop progress and harvest. Pause, quit and return without gaining growth or losing feed. Verify that an empty water source changes the outcome.

[↑ Release map](#contents) · [Українською](DEVELOPMENT_ROADMAP_UK.md#release-0-6)

<a id="release-0-7"></a>

## 0.7 · Power the base

**Entry.** Use the furnished home, garden and weather timeline to give electricity an immediate purpose.

**Build.** Connect solar, wind and fuel generation to batteries, visible wiring, switches, logic and powered appliances. Add pumping, purification, desalination and automated irrigation. Show demand, supply and charge. Derive practical warnings from measured circuit costs on the M1.

**Exit.** Power a light and a sprinkler through a change in weather. Disconnect supply, drain the battery and reconnect. Check the [energy and water balances](../game-design/GDD.md#gdd-09) near and far, across pause and restore. A pump cannot continue for free. Recheck the manually watered garden.

[↑ Release map](#contents) · [Українською](DEVELOPMENT_ROADMAP_UK.md#release-0-7)

<a id="release-0-8"></a>

## 0.8 · Automate production

**Entry.** Reuse inventory transactions, research, power and distant simulation. Establish a single working line from raw storage to a finished item before extending the network.

**Build.** Connect machines through visible pipes and conveyors. Add source and destination choice, filters, quantity limits, automatic processing and crafting. Show why a machine stopped. Measure a furnished base with several lines under load.

**Exit.** Repeat the [full-crate example](../game-design/GDD.md#gdd-09). With 12 energy and 10 blanks, after 5 active minutes expect 2 fittings, 6 blanks and 4 energy. Collect 1 fitting and run another minute. Expect 2 stored, 1 collected, 4 blanks and no energy. Repeat from across the island. Save halfway through a batch and resume. Verify blocked output, power loss and missing input never duplicate or destroy goods.

[↑ Release map](#contents) · [Українською](DEVELOPMENT_ROADMAP_UK.md#release-0-8)

<a id="release-0-9"></a>

## 0.9 · Follow events and dive

**Entry.** Build on existing water recovery, navigation, vehicle persistence, encounter schedules and the world clock. A player should still be able to spend an evening at home.

**Build.** Add optional supply and cargo events, offshore sites, broadcasts, wrecks, underwater caves, research facilities, marine life, diving gear and small submarines. Coordinate [event timing](../game-design/GDD.md#gdd-05) with [underwater travel](../game-design/GDD.md#gdd-10). Keep essential progression reachable when a temporary event ends.

**Exit.** Start an event, leave the region and reload. Check announcement, position, remaining time and loot against uninterrupted play. Repeat the floating backpack and sinking hand item test at depth. Both must be reachable independently. Let an event expire and verify ordinary play continues.

[↑ Release map](#contents) · [Українською](DEVELOPMENT_ROADMAP_UK.md#release-0-9)

<a id="release-1-0"></a>

## 1.0 · Final acceptance

**Entry.** Review the full [decision register](../decisions/README.md) against working features and attached evidence. Resolve missing scope with the owner. Replace all temporary assets before the final build. Check provenance, redistribution rights and notices. Finalise the approved original trident, icon, live menu and bilingual presentation.

**Finish.** Balance early scarcity, expedition rewards and late-game upkeep. Verify Survival, Custom and Creative, confirmed resets and the limits of photo mode. Keep one active world, autosave every 5 minutes and at major transitions, and retain 3 rotating recovery backups. Test interrupted migration on a copy. Keep developer controls isolated from Survival.

**Exit.** Complete the [release checks](../game-design/GDD.md#gdd-16) on a clean install and an upgrade. Revisit the first-night route, a mature automated home and an offshore return. Repeat the sustained, thermal and endurance checks. Verify the game remains playable offline, including locally stored voices, after the development checkout is unavailable. Record every unmet target and owner decision.

**Release decision.** Provide the verified application, checksums, size report, installation and rollback instructions, known issues and test evidence. The owner decides acceptance and public distribution separately. A source push never publishes a playable release by itself.

[↑ Release map](#contents) · [Українською](DEVELOPMENT_ROADMAP_UK.md#release-1-0)
