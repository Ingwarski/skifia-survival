# Скіфія
## Product Idea and Game Vision

**Design baseline · 17 December 2026 · [Українською](VISION_UK.md)**

*An offline, first-person survival game about making a home on a Ukrainian island under occupation.*

Rain starts on the way back from the harbour. The player has one empty inventory slot, a salvaged electrical part and a long walk home. The lights in the yard below are still on. Is there time to search one more building?

On the first evening, home is a sleeping bag under a roof. Weeks later, the lights on the far ridge come from a house the player designed and wired. The same storm that chilled them on the beach now fills their water tanks.

**That change in what the rain means is the promise of Скіфія.**

### Who it is for

A solo player who enjoys the risk of a supply run as much as an uninterrupted evening building a workshop. They want to own their time, run a convincing 3D world on a 16 GB M1 MacBook Air, and return to it exactly where they stopped.

| Player promise | How the game earns it |
| --- | --- |
| My decisions matter on the way home. | Carrying capacity, daylight, exposure and the value of a find shape the route back. Death creates a timed recovery trip. |
| I can learn this place. | Recognisable landmarks, local dangers, audible activity and fixed site difficulty let knowledge improve the odds. |
| My work changes how I live. | A roof keeps out rain. A stove changes what I can eat. Power and storage change how long I can stay away. |
| I can leave without a penalty. | All simulation stops when play stops. No scheduled wipe, offline decay, rival player simulation or deliberate NPC raids on the home. |
| This can be a quiet game. | Fishing, breeding plants, decorating, exploring and engineering can occupy a whole session. There is no compulsory campaign or ending. |

### A day on the island

1. **Choose a need.** On the beach, a stone gathering tool and a torch are enough to start. Seek drinking water, food, dry clothing, a sheltered building site and a place to respawn.
2. **Plan an outing.** Read the island map, check the weather and decide what to carry. Walking, riding, driving, sailing and eventually flying give familiar routes different costs. Ordinary fast travel is unavailable.
3. **Decide when to turn back.** Follow a road to an abandoned village, trade at the neutral settlement or enter an occupied facility. Each extra room costs time and inventory space. A storm or a passing cargo ship can change the plan.
4. **Bring something home.** A found component can be used, recycled, traded or researched. Spend scrap on knowledge, improve the workshop or save it for the next trip.
5. **Make the next trip different.** Build a more durable shelter, cultivate food, store power or automate a task. Leave again for a reason the player chose.

A late-game base still depends on finite inputs. Irrigation consumes water, machinery uses energy and structures need upkeep. A distant factory must stop when a required input runs out or its destination fills up.

### A compact world with a Ukrainian identity

A reusable seed shapes an island about **1.5 × 1.5 km**. Handcrafted locations sit among forest, fields, rock, snow, dry valleys and water. Coastlines, tunnels, railways, wrecks and offshore sites give a small map depth. The full design calls for 8–12 distinct locations, with different risks and reasons to return.

An incident emptied much of this fictional industrial and scientific exclusion zone. A **fictional Russian occupation force** controls restricted sites. Guards and hostile research personnel belong to that force. They patrol locally, investigate disturbances and return to their posts. Neutral traders, residents and settlement security have distinct roles. Wildlife roams independently. No bot impersonates a human player or pursues a competing settlement.

A faded Ukrainian evacuation notice beside a working pump can tell the player that somebody still needs this place. Architecture, belongings, radio traffic and terminals reveal the past. The player has no prescribed biography. There are no supernatural explanations.

**Скіфія** is the title in both languages. The identity uses an original, stylised Ukrainian trident, weathered steel and restrained industrial orange. Ukrainian signage anchors the setting. Players choose Ukrainian or English independently for the interface and voices. The approved symbol still needs a finished design.

### Survival, building and progression

| System | Early game | Long-term purpose |
| --- | --- | --- |
| Survival | Find food and shelter, manage wetness and temperature, learn the local wildlife. | Prepare for radiation, severe weather, diving and longer expeditions. |
| Construction | Snap supported floors, walls and roofs together. Place storage and a sleeping bag. | Upgrade from twig through wood, stone and sheet metal to armoured HQM. Maintain, furnish and personalise the home. |
| Research | Craft by hand, salvage components and learn recipes. | Find blueprints, research items and spend scrap across three workbench tiers. Use access cards and environmental puzzles to reach rarer resources. |
| Food and water | Gather, hunt, cook, collect rain and grow a first crop. | Select plant traits, irrigate, raise animals, purify water and prepare specialised food. |
| Power and industry | Light a room and store electricity. | Wire switches, sensors and logic, sort resources, automate production and monitor supply constraints. |
| Travel and discovery | Navigate by landmarks, full map and compass. | Maintain vehicles, follow rail lines, investigate offshore events and revisit the island from the air or below the surface. |

Each generated world must have a reachable progression path. An access card behind its own locked door, a required ingredient missing from the seed, or a mandatory destination that needs unavailable transport makes that seed invalid.

### The rules the player can rely on

**One world.** Choose Survival, Custom or Creative at creation. Changing mode requires a confirmed reset. A map wipe replaces the island and possessions but retains learned recipes. A full wipe clears progression too. Three rotating recovery backups protect against corruption. Normal Survival play cannot reload a convenient past outcome.

**One clock.** The default day is 45 minutes of daylight and 15 minutes of night. Inventory, map, storage and crafting leave the simulation running. Pause, loss of focus, photography and exit freeze it, including death timers, farming, fuel use and decay. Survival photography limits camera travel. Creative photography allows free movement.

**One recovery rule.** The active hand item drops separately. Everything else, including worn gear, other hotbar items and the equipped backpack with its contents, goes into a single recovery backpack.

| Place of death | Recovery backpack | Item held in the hand |
| --- | --- | --- |
| Land | Rests on reachable ground | Lands separately on reachable ground |
| Water | **Floats at the surface** | **Sinks to the bottom** |

Both drops remain recoverable for **30 minutes of active play** by default. Each death keeps its own deadline and map marker. Recovering one drop leaves the other available. An empty hand produces no separate item. A player returns on a beach or at an available bed or sleeping bag. Buildings, stored goods and learned recipes survive.

*Acceptance example.* Die in the harbour holding a torch. Return after 12 active minutes, collect the floating backpack and exit. Reopen the game the next day. The torch should be on the bottom with 18 active minutes left. A second death must neither erase it nor extend its deadline.

### Feel and presentation

The player looks down and sees their clothing and feet. Footsteps change from wet grass to corrugated steel. When the player closes the door, the rain moves from the foreground to the roof. These moments set the visual and audio quality bar. Close materials, lighting, natural movement and spatial sound take priority over distant detail.

Use a keyboard and external mouse, remappable controls, adjustable field of view and a restrained, scalable interface. No controller or trackpad-specific scheme is planned. Keep the interface sharp at display resolution when the 3D image scales. The optional tutorial teaches through ordinary play.

### The first playable release

**0.0 · Choose the engine.** Compare Godot and Unity URP on the same landscape, assets, weather, camera route and simulation load. Start with movement, terrain, forest and ocean. Then add NPCs, construction, physics and inventory. Finally run the representative sustained workload, including 20 active NPCs, wildlife, a vehicle and an automated base. Bring evidence to the owner before eliminating a candidate. Engine choice and visual approval remain open.

**0.1 · Survive the first night.** Starting on a fresh seed, the player can build a shelter, set a respawn point, feed themselves, process materials, retrieve loot from a guarded site, die, recover belongings, save and return. Repeat the loop on a different seed. Verify the water case separately.

| Minimum content for 0.1 | Target |
| --- | --- |
| Geography | Full island footprint, 3 biomes, 3 major and 6 minor sites, 3 weather conditions |
| Population | 4 animal species and 2 NPC categories |
| Craft and construction | 12+ resources, 50+ craftable items, 20+ building elements, 5 material tiers and 2 workbench tiers |
| Transport | 1 functional vehicle |

**0.2 to 1.0 · Deepen the same world.** Expand construction, exploration, economy, transport, farming, electricity, industry and events in playable increments. Preserve saves through migrations and recovery copies. A smaller initial release leaves the approved long-term features in scope.

### What must hold on the Mac

The deliverable is a standalone **Скіфія.app** for Apple Silicon. Gameplay, saves and progression work offline without an editor, launcher, account, server, telemetry or mandatory update. The target machine is a fanless M1 MacBook Air with a seven-core GPU and 16 GB of unified memory.

| Native gameplay scene | Desired FPS | Minimum FPS |
| --- | ---: | ---: |
| Ordinary exploration | 60 | 50 |
| Dense vegetation and environments | 60 | 45 |
| Complex industrial sites | 50 | 40 |
| Exceptional load | 45 | 30 |

- **Installed game ≤ 10 GB.** Count the unpacked application and all additional mandatory runtime content. A small installer alone cannot satisfy this limit. Report saves, staging space, rollback copies and development storage separately.
- **Prefer ≤ 8 GB memory.** Track memory pressure, swap growth, frame times, 1% lows and thermal state. Compare the opening and closing portions of identical routes.
- **Sustain the experience.** Evaluate native prototype builds for at least 60 minutes and target three hours of stable play. Run with editors and unrelated heavy work closed. Use a frame cap and scale distant detail first. A cooler low-power mode cannot substitute for the normal performance test.
- **Protect the host.** Run eligible automation remotely. Check local free space before downloading a build. Stop a test if thermal pressure becomes critical. Record the interruption and investigate it.

These are acceptance targets. No engine, visual result, installation size or performance figure has been validated. If both engines miss the targets after optimisation, bring the measured trade-offs back to the owner.

### How to read the project

Development is solo. The repository is public and the game is independently designed. Each future specification should identify the player-visible rule, the simulation or asset it depends on, how to test it, and what the native build demonstrated. Hosted checks and design documents cannot establish playability.

The [decision register](../decisions/README.md) preserves all 204 interview decisions with amendments applied. The [Game Design Document](../game-design/GDD.md) explains how those decisions work in play. The [Engine Evaluation Protocol](../testing/ENGINE_EVALUATION_PROTOCOL.md) defines the comparison on the target Mac. The [Development Roadmap](../roadmap/DEVELOPMENT_ROADMAP.md) maps each release to a playable outcome and its acceptance checks.
