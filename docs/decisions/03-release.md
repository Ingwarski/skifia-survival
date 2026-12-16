# Decisions 114–165 · Delivery and world identity

## Round 8 · Engine evaluation and resource budgets

| ID | Decision |
| --- | --- |
| Q114 | Compare Godot 4.8 and Unity 6 URP on the same M1 before choosing an engine. Start with Godot and exclude Unreal Engine 5 from this comparison. |
| Q115 | Start with a $0 external development budget. Require owner approval for purchases. |
| Q116 | Combine original work with appropriately licensed assets. Record each asset’s source, license, resolution, memory use and optimization status. |
| Q117 | Deliver Скіфія.app as a standalone Apple Silicon application. Play offline without an account, launcher, editor, terminal or server. |
| Q118 | Stream the island continuously, including in flight. Trial distance bands of 0–50 m for full detail, 50–150 m for active interaction, 150–300 m for reduced simulation, 300–600 m for simplified scenery and beyond 600 m for distant terrain and persistent state. |
| Q119 | Simulate NPCs at four levels, from full behavior through simplified movement and infrequent updates to dormant saved state. Use distance and relevance to select the level. |
| Q120 | Start with 2K textures for first-person equipment and terrain, 1K–2K for clothing and buildings, 1K for trees, 512–1K for small objects and 256–512 pixels for distant objects. Use compression, mipmaps and shared materials. |
| Q121 | Offer fixed or dynamic internal rendering at 1920 × 1200, 1600 × 1000, 1440 × 900 and 1280 × 800 as load increases. Keep the interface at native resolution. |
| Q122 | Aim for 8 GB of unified memory. Trial allocations in GB are 1.0 for the engine, 2.5 for textures, 1.0 for geometry, 1.0 for rendering buffers, 0.4 for audio, 0.6 for physics and NPCs, 0.5 for world data and 1.0 in reserve. |
| Q123 | Offer thermal-aware adjustment, automatic frame limiting and selectable 30, 40, 45 and 60 FPS caps. |
| Q124 | Store the seed, world changes, player state, buildings, vehicles, NPCs, production and progression locally. Version saves and support integrity checks, crash recovery, backups and migration. |
| Q125 | Maintain one active world. Require confirmation before a map wipe that retains learned recipes or a full wipe that also erases progression. Keep recovery backups separate. |
| Q126 | Build matched prototypes in stages. The full test covers a 1.5 × 1.5 km island, forest, rocks, snow, coast, ocean, changing light and weather, one industrial site, one furnished base, 20 active NPCs, wildlife, movement, inventory, one vehicle and automated production. |
| Q127 | Target 60 FPS during exploration, 50–60 in forests, 45–60 at industrial sites and 40–60 in storms or complex bases. Apply Q200’s minimums of 50, 45, 40 and 30 FPS for ordinary, dense, industrial and exceptional loads respectively. Require a 60-minute prototype run without crashes or unexpected loading pauses. Measure frame times, heat and memory. Installed size must be ≤ 10 GB. |
| Q128 | Obtain the owner’s visual approval from native gameplay, in-engine screenshots and recordings before full development. |
| Q129 | Preserve the complete product vision while delivering independent, testable stages that leave a stable playable build. |

## Round 9 · Playable releases and verification

| ID | Decision |
| --- | --- |
| Q130 | Each gameplay release must install, run and support independent testing on the target Mac. |
| Q131 | Prioritize stability, movement, survival, gathering, crafting, building, encounters, progression, transport, agriculture, automation and events in that order. Establish visual quality early and refine graphics and audio throughout. |
| Q132 | Keep deferred features in scope. Obtain owner approval before removing or materially simplifying one. |
| Q133 | The first survival release must support a complete trip from the beach through gathering, food, shelter, a sleeping bag, storage, processing, wildlife and a guarded site to returning with loot. Include a day and night, death recovery, saving and resuming. |
| Q134 | First survival release minimums include a 1.5 × 1.5 km island, 3 biomes, 3 major and 6 minor sites, 4 animal species, 2 NPC categories, 12 resources, 50 craftable items, 20 building elements, 5 material tiers, 2 workbench tiers, 3 weather conditions and 1 vehicle. |
| Q135 | Track temporary assets during development, disclose remaining placeholders at presented milestones and replace them before 1.0. |
| Q136 | Plan 0.0 engine evaluation, 0.1 survival, 0.2 construction, 0.3 exploration, 0.4 economy, 0.5 transport, 0.6 agriculture, 0.7 electricity, 0.8 industry, 0.9 events and underwater content, then 1.0 final balancing, optimization and acceptance. Preserve earlier features. |
| Q137 | Provide an owner playtest after each release and record approved feedback in the specification. |
| Q138 | Back up saves before upgrades and migrate existing progress wherever feasible. Require explicit owner approval for any unavoidable wipe. |
| Q139 | Automate regression checks for inventory, crafting, structures, death recovery, saves, generation, NPCs, vehicles, farming, circuits, industry, localization, performance and memory. |
| Q140 | Verify every completed feature and relevant failure case in the running native macOS game. |
| Q141 | Scale testing to the milestone. Plan 15 minutes for basic checks, 60 minutes for normal play, 90 minutes for heat, 3 hours for extended survival and 8 hours for automated endurance. |
| Q142 | Validate each generated island for accessible spawns, resources, complete progression routes, buildable land, biomes, site separation, transport connectivity and NPC navigation. Repair or regenerate invalid islands. |
| Q143 | Provide isolated developer testing for travel, cameras, time, weather, spawning, construction, profiling and world regeneration. Keep these controls disabled during ordinary Survival play. |
| Q144 | Offer an optional overlay with current, average and 1% low FPS, frame time, CPU and GPU load, memory, thermal state, active NPCs, loaded sections and render resolution. |
| Q145 | Require native launch, regression and gameplay checks, performance acceptance, English and Ukrainian coverage, no known save corruption or critical crashes, a playable build, launch instructions and documented minor issues. Record any owner-approved exceptions. |
| Q146 | Profile bottlenecks first. Optimize code, resource use, distant simulation, assets and rendering, then expose quality settings. Bring unresolved compromises to the owner. |
| Q147 | If neither candidate meets minimum performance at acceptable visual quality, pause full development and reassess the architecture with the owner. |

## Round 10 · Island, atmosphere and identity

| ID | Decision |
| --- | --- |
| Q148 | Set the game on an isolated fictional island with rocky shores, beaches, pine forest, meadows, snow, dry valleys, abandoned settlements, tunnels and offshore facilities. |
| Q149 | Use an unspecified contemporary or near-future period with recognizable machinery, electronics and improvised equipment. |
| Q150 | An incident forced most residents to evacuate an industrial and scientific exclusion zone. Selected facilities still operate and receive supplies. |
| Q151 | Begin on a beach with minimal belongings and leave the player’s past and purpose open. |
| Q152 | Ground hazards in weather, terrain, wildlife and human activity. Exclude supernatural threats, mutants and alien technology. |
| Q153 | Reveal history through homes, belongings, signs, documents, recordings, terminals and damaged facilities. Keep narrative discovery optional. |
| Q154 | Contrast the vulnerability of arrival and tension of exploration with the relief of returning home and satisfaction of a working base. |
| Q155 | Support whole sessions of peaceful play through fishing, growing food, cooking, decorating, travel, maintenance, building and automation. |
| Q156 | Let players furnish a lasting home with seating, storage, textiles, fireplaces, plants, lights, radios, signs, trophies and display shelves. |
| Q157 | Show age through corrosion, cracked concrete, peeling paint, broken windows, water damage, faded signs, overgrowth and partial collapse. |
| Q158 | Draw architectural detail from Ukrainian industrial towns, rail stations, rural homes, coastal infrastructure, substations and underground facilities. |
| Q159 | Use predominantly Ukrainian environmental text and English where appropriate. Offer translations of relevant material in the selected interface language. |
| Q160 | Provide Ukrainian and English voices for NPCs, broadcasts and recordings. Allow independent voice and interface language selection. |
| Q161 | A fictional Russian occupation force controls restricted sites. Faction membership determines hostility. Keep civilians, merchants and settlement security distinct, and avoid real units, public figures and reenactments of current conflicts. |
| Q162 | Use **Скіфія** as the complete title in both languages. |
| Q163 | Build the identity around an original stylized Ukrainian trident, condensed lettering, weathered steel, charcoal, faded orange and desaturated green. Include a monochrome mark and a simplified app icon. |
| Q164 | Show a live island scene in the main menu with warm window light, wind, waves and changing weather. Eventually show the player’s own base. Cap menu frame rate. |
| Q165 | Photo mode pauses time, hides the interface and offers camera movement, field of view, depth of field, exposure and high-resolution capture. Limit camera reach in Survival and allow unrestricted movement in Creative. |
