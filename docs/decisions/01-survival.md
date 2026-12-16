# Decisions 001–050 · Survival and exploration

## Game identity

| ID | Decision |
| --- | --- |
| Q001 | Скіфія is an open-ended survival sandbox. Gather, craft, build a home, explore and recover loot in any order, without mandatory missions. |
| Q002 | Keep the island compact and the population manageable while preserving depth in each activity and detail in the immediate surroundings. |
| Q003 | Hostile NPCs guard specific locations. No bots simulate rival players, build independent settlements or pursue personal progression. |
| Q004 | Preserve one world across sessions. Freeze the simulation on exit and resume from the saved state. Wipes are manual. |
| Q005 | Use realistic 3D environments, human proportions, materials, vegetation, lighting, weather and animation. |
| Q006 | Play in first person using a keyboard and external mouse. Show the character separately in the inventory. |
| Q007 | Target 60 FPS with adjustable graphics and internal rendering resolution. Verify sustained performance on the target hardware. |
| Q008 | Deliver a native Apple Silicon game for offline solo play. Gameplay requires no account, network connection or external service. |
| Q009 | Make survival demanding by default. Let players adjust difficulty in Custom mode. |

## Island and survival

| ID | Decision |
| --- | --- |
| Q010 | Target an island roughly 1.5 × 1.5 km, or 2.25 km² within its bounding square. |
| Q011 | Generate terrain from a reusable seed and distribute handcrafted sites across it. Allow a fresh seed or a previous seed on reset. |
| Q012 | Combine beaches, meadows, forests, rocky mountains, snowy highlands, arid regions, rivers and lakes. Vary resources, wildlife and hazards by biome. |
| Q013 | Aim for 8–12 distinct sites, from roadside facilities to industrial, research, transport and offshore complexes. Give each major site its own layout, risks and rewards. |
| Q014 | Guards patrol nearby, investigate disturbances, pursue intruders within limits and return to their posts. |
| Q015 | Wildlife roams independently of guarded locations. Include bears, wolves, deer, boars, chickens and horses. |
| Q016 | NPCs do not deliberately raid player bases. Upkeep and decay still apply. |
| Q017 | Track health, hunger, thirst, heat, cold, wetness, radiation, bleeding, falls, drowning and food poisoning. Clothing, shelter, weather and food affect survival. |
| Q018 | On death, put all carried and equipped belongings except the held item in one recovery bag. Drop the held item separately. In water, the bag floats and the held item sinks to the bottom. Keep both reachable. Respawn on a random beach or at an available sleeping bag or bed. Buildings, stored goods and learned recipes persist. |
| Q019 | Progress from basic survival to advanced crafting, construction, electricity, automation and transport. Obtain rare components through exploration. |
| Q020 | Start with 45 minutes of daylight and 15 minutes of night. Allow adjustments and vary rain, fog, storms, snow, wind and temperature over time. |
| Q021 | Keep one active world. Require confirmation before either wipe. A map wipe replaces the world and possessions while retaining learned recipes. A full wipe also clears progression. |
| Q022 | Leave the ending to the player. Recurring events, rare discoveries and ambitious building projects sustain long-term play. |

## Recovery, inventory and construction

| ID | Decision |
| --- | --- |
| Q023 | The recovery bag and held item each last 30 minutes of active play by default. Save the time remaining. Pause, focus loss, photo mode and exit freeze the timer. |
| Q024 | Each death creates a separate recovery opportunity with its own timer. A later death leaves earlier drops intact until recovery or expiry. |
| Q025 | Mark each death on the map with the remaining recovery time. Remove its marker once all drops have been recovered or expired. |
| Q026 | Begin each life with a basic stone gathering tool and a torch. |
| Q027 | Provide 24 inventory slots, 6 hotbar slots, 7 equipment slots and an optional 12–24 slot backpack. Support dragging, stack splitting, quick transfers, automatic stacking and tooltips. |
| Q028 | Gather wood, stone, metal ores, sulfur ore, high-quality metal, cloth, fibers, leather, fat, food, seeds, crude oil, scrap and mechanical or electronic components. Support gathering, mining, hunting, farming, recycling and exploration. |
| Q029 | Regenerate trees, mineral deposits, wildlife and loot gradually at configurable rates outside the player's immediate view. |
| Q030 | Support basic hand crafting and three workbench tiers, progressing from mechanical tools through electrical equipment to industrial automation. |
| Q031 | Unlock recipes by finding blueprints, researching items or spending scrap in a technology tree. Death and ordinary map wipes preserve learned recipes. |
| Q032 | Queue timed crafting while moving or performing other activities. Require proximity to the appropriate workbench for recipes that need it. |
| Q033 | Snap square and triangular foundations, walls, half-walls, openings, floors, ceilings, roofs, stairs, ladders, pillars, gates and fences together. Preview, rotate and check support. Build balconies with floor extensions and low walls. |
| Q034 | Upgrade from twig through wood, stone and sheet metal to armored construction using high-quality metal (HQM). Vary appearance, durability, cost and upkeep by tier. |
| Q035 | Supply upkeep materials through a central cabinet. Structures gradually decay during active play when supplies run out. Allow decay speed adjustments or disabling decay. |
| Q036 | Furnish bases with storage, beds, cooking and processing equipment, workbenches, research and recycling stations, water systems, planters, power equipment, lighting, industrial conveyors, automated storage and decorations. |
| Q037 | Permit building on slopes, coasts, shallow water and elevated terrain. Reserve space around major sites to keep routes and NPC movement accessible. |

## Encounters and exploration

| ID | Decision |
| --- | --- |
| Q038 | A fictional Russian occupation force controls restricted sites. Its hostile personnel include guards, elite units and research staff. Distinguish underground threats, neutral merchants, civilians and settlement security by role and affiliation. |
| Q039 | Give NPCs limited sight and hearing. They patrol, investigate, communicate with nearby allies, search after losing sight of the player and return to their posts. |
| Q040 | Default to a configurable 20-minute NPC respawn delay. Require the player to leave the immediate vicinity and avoid visible spawning. |
| Q041 | Rate sites from tier 0 roadside finds to tier 4 restricted facilities. Keep difficulty independent of player progression and allow early visits at the player's risk. |
| Q042 | Use green, blue and red access cards, fuses, switches and environmental puzzles to gate restricted areas. Make every prerequisite obtainable before it is needed. |
| Q043 | Vary radiation by location and by area within a site. Let players prepare with appropriate protective clothing. |
| Q044 | Begin with one protected settlement offering merchants, vending machines, recycling, repairs, basic services and trading. |
| Q045 | Use scrap as the main currency for buying, selling, services and research. Preserve incentives to explore. |
| Q046 | Schedule supply drops, cargo ships, offshore events, locked containers, abandoned vehicles and temporary loot sites at variable intervals. Announce selected events on the map or by radio. |
| Q047 | Connect sites via underground tunnels with abandoned stations, NPCs, loot and usable transport. |
| Q048 | Vary loot by location, difficulty and container type. Include barrels, food and medical supplies, toolboxes, basic, industrial, military and elite crates, and locked containers. |
| Q049 | Use responsive first-person controls, directional audio, convincing animation, visible consequences and meaningful equipment differences. Omit floating damage numbers, enemy health bars and level-based damage scaling by default. |
| Q050 | Reduce simulation work for distant NPCs while retaining their state. Establish population limits through performance testing on the target M1. |
