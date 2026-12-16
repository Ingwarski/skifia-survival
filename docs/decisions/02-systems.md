# Decisions 051–113 · Systems and player experience

## Transportation, farming and automation

| ID | Decision |
| --- | --- |
| Q051 | Offer horses with saddles and storage, bicycles, motorcycles, modular cars and snowmobiles. Give each distinct handling, terrain capabilities and carrying capacity. |
| Q052 | Support rowboats, motorboats, rigid inflatable boats, kayaks and small submarines for coastal and offshore travel. |
| Q053 | Make small helicopters and hot-air balloons late-game acquisitions. Balance availability and operating costs around the compact island. |
| Q054 | Let players find or buy vehicles and repair or customize them where appropriate. Persist location, condition, fuel and contents. |
| Q055 | Connect underground stations with controllable work carts and keep the surface network compact, with trains and cargo wagons. |
| Q056 | Include diving equipment, wrecks, sunken containers, caves, submerged research facilities, marine wildlife and underwater vegetation. |
| Q057 | Grow hemp, corn, pumpkins, potatoes, several berry varieties and other edible crops outdoors or in dedicated farm buildings. |
| Q058 | Let players clone and crossbreed plants for growth speed, yield, water use, environmental resistance and reproduction. |
| Q059 | Make water quality and quantity affect growth. Support rain collection, pumps, barrels, pipes, purification, desalination, sprinklers and automated irrigation. |
| Q060 | Give foods distinct nutritional values. Let players harvest ingredients, cook recipes and prepare teas with temporary benefits. |
| Q061 | Support horse care, chicken raising and small animal farms with feeding, shelter, eggs and fertilizer. |
| Q062 | Model solar exposure and orientation, wind and turbine placement, fuel generators and three battery sizes. Show generation, consumption and storage capacity. |
| Q063 | Let players route visible cables between input and output sockets with a wiring tool, connection previews and power indicators. |
| Q064 | Support switches, buttons, timers, splitters, branches, counters, memory cells, AND, OR and XOR gates, blockers, random switches and remote controls. |
| Q065 | Power indoor and outdoor lights, furnaces, doors, elevators, pumps, heaters, refrigerators, grow lights, CCTV cameras, computer stations, audio systems and signs. |
| Q066 | Link containers and machines through visible pipes and conveyors with selectable sources, destinations, item filters and quantity limits. |
| Q067 | Enable complete production chains from raw storage through processing and automatic crafting to finished goods storage. |
| Q068 | Keep crops, electricity, irrigation and production running during distant exploration using simplified calculations. Freeze them whenever simulation pauses or the game closes. |
| Q069 | Base automation capacity on measured performance. Warn players as complex circuits approach the budget and avoid an arbitrary component cap. |

## Characters, movement, visuals and sound

| ID | Decision |
| --- | --- |
| Q070 | Randomize facial features, body type, skin tone and hair. Allow customization or regeneration before world creation and preserve appearance across respawns. |
| Q071 | Use original, anatomically realistic characters with weathered skin, dirt, perspiration, worn clothes, improvised gear and visible reactions to weather. |
| Q072 | Give clothing cold, heat, radiation and water resistance, protection, weight and durability. Show equipped items on the body, including first-person sleeves and gloves. |
| Q073 | Show the player's torso, legs, footwear and equipment when looking down. Synchronize visible movement and the player's shadow. |
| Q074 | Support walking, sprinting, crouching, jumping, swimming, diving, climbing ladders, stepping over low obstacles, crawling while incapacitated, riding and driving. |
| Q075 | Allow unrestricted ordinary running. Apply appropriate limits to underwater swimming, climbing and other strenuous activities. |
| Q076 | Animate gathering, eating, drinking, medical care, doors, switches, building, tool use, fishing, harvesting and vehicle entry and exit. Keep frequent actions brief. |
| Q077 | Simulate falling and dropped items, collapsing structures, suspension, buoyancy, ragdolls, vegetation response and water displacement. Simplify distant physics. |
| Q078 | Show clothing damage, temporary visual impairment and character reactions to injury. Let players reduce or disable blood effects. |
| Q079 | Aim for realistic environments with optimized geometry, textures and lighting. Prioritize materials and detail within reach of the player. |
| Q080 | Blend biomes naturally with varied trees, dense grass, flowers, bushes, fallen foliage, moss, detailed ground, wind, snow and rain-soaked surfaces. |
| Q081 | Combine dynamic sunlight and shadows, moonlight, interior darkness, ambient occlusion, indirect light, firelight, artificial lights, fog and light shafts. Allow visually convincing approximations. |
| Q082 | Render waves, foam, reflections, transparency, depth-dependent color, underwater distortion and light patterns, rainfall and shoreline interaction. |
| Q083 | Make nights dark enough to reward carrying a light. Preserve outdoor silhouettes in moonlight and deeper darkness indoors. |
| Q084 | Default to natural color, subtle bloom, minimal depth of field, low camera shake and head bob, with motion blur, chromatic aberration and film grain off. Allow field-of-view adjustment. |
| Q085 | Convey direction, distance and surroundings through spatial audio, including surface-specific footsteps, vegetation, wildlife, machinery, voices, weather, echoes, wall muffling and underwater sounds. |
| Q086 | Favor environmental sound and occasional atmospheric music. Provide independent music, ambience, voice, effect and interface volume controls. |
| Q087 | Use varied, locally stored recordings for NPC voices, conversations, reactions and contextual lines. Require no online voice service. |
| Q088 | Reduce distant geometry, distant vegetation, distant shadows, reflection accuracy, volumetric lighting and internal resolution in that order. Reduce nearby object and texture quality last. |
| Q089 | Offer Performance, Balanced, Quality, Ultra and Custom presets. Calibrate Balanced as the default on the M1. |
| Q090 | Target 60 FPS at roughly 1600 × 1000 internally, upscaled to Retina output. Minimum FPS by scene is 50 ordinary, 45 dense, 40 industrial and 30 exceptional. Prefer ≤8 GB memory, cap the installed app at 10 GB and test continuously for at least 60 minutes on the M1. |

## Interface, controls and world management

| ID | Decision |
| --- | --- |
| Q091 | Use a restrained industrial interface with translucent dark panels, muted colors, clear type, detailed icons, subtle animation and adjustable scaling for a 13-inch display. |
| Q092 | Place the compass above, six quick slots at bottom center and vital indicators at bottom right. Show contextual warnings, prompts and pickup notices. Allow selective or complete HUD hiding. |
| Q093 | Show character, equipment and stats at left, inventory, backpack and quick slots centrally, and loot, crafting or item information at right. Support dragging, quick transfer, stack splitting and sorting. |
| Q094 | Provide a searchable crafting catalog with categories, previews, ingredient counts and shortages, workbench requirements, locked recipes, time estimates, a queue, favorites and recent crafts. |
| Q095 | Use radial building selection and contextual upgrade, rotation, repair and demolition options. Preview resource costs, structural stability and placement validity. |
| Q096 | Show a contextual prompt. Tap E for the default action or hold it for further options. |
| Q097 | Keep simulation running in inventory, crafting, map and storage screens. Freeze all timers, including death recovery, on explicit pause, focus loss, photo mode or exit. |
| Q098 | Reveal island terrain, elevations, biomes, roads, rivers, coastlines, major named locations, railways and coordinates immediately. Hide individual containers, NPC positions and undiscovered minor sites. |
| Q099 | Support unlimited named, colored map markers with selectable icons. Mark beds, sleeping bags, death locations and relevant events automatically. |
| Q100 | Navigate with the full map, compass and selected waypoints. Offer a minimap as an accessibility option, off by default. |
| Q101 | Exclude ordinary fast travel. Preserve beach, bed and sleeping bag respawns. |
| Q102 | Default to WASD movement, Shift sprint, Control crouch, Space jump, E interact, Tab inventory, G map, Q crafting, 1–6 quick slots, left and right click for primary and secondary actions, R rotate, F flashlight and Escape pause. Allow rebinding and check macOS conflicts. |
| Q103 | Support keyboard and external mouse only. Exclude trackpad support. Allow adjustment of sensitivity, scrolling and hold or toggle behavior for crouching and sprinting. |
| Q104 | Exclude controller support. |
| Q105 | Maintain one persistent playable world. Require confirmation to replace it through a map wipe or full wipe. |
| Q106 | Autosave every five minutes, on death, at major progression milestones, on return to the menu and on normal exit. Minimize interruptions. |
| Q107 | Retain three rotating recovery backups of the active world and provide a dedicated recovery interface. |
| Q108 | Persist Survival progress continuously to prevent reloading away a death. Reserve discretionary manual saves and reloads for Creative mode. |
| Q109 | Choose Survival, Custom or Creative at world creation. Use standard hardcore rules in Survival, adjustable rules in Custom and unrestricted building with unlimited resources in Creative. Require a confirmed reset to change modes. |
| Q110 | In Custom, expose resource yield and regeneration, loot, NPCs, wildlife, hunger, thirst, time, weather, decay, upkeep, crafting, research, farming, vehicles, recovery time, environmental damage and event frequency. Offer a one-click return to standard rules. |
| Q111 | Support Ukrainian and English only. Use English as the development language and allow independent interface and voice language selection. |
| Q112 | Offer dismissible, contextual tutorial objectives for essential survival tasks. |
| Q113 | Show a frame-limited live menu scene with changing weather and time, eventually featuring the player's base. Adapt creation, continuation, management and recovery to one world. Include settings, credits and quit. |
