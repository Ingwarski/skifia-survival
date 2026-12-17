# Скіфія · Game Design Document

[Українською](GDD_UK.md) · [Game vision](../product/PRODUCT_IDEA_AND_GAME_VISION.md) · [Decision register](../decisions/README.md) · [Engine protocol](../testing/ENGINE_EVALUATION_PROTOCOL.md) · [Resource plan](../testing/RESOURCE_PLAN.md) · [Development roadmap](../roadmap/DEVELOPMENT_ROADMAP.md)

**Design edition 1 · 17 December 2026 · Pre-production**

How much of the island can you bring home before dark? How far can you go tomorrow because of what you built today?

This is the gameplay reference for **Скіфія**. It covers the full design, with the first playable release defined in chapter 14. Use the Q numbers to find approved decisions. A **Proposal** is a candidate for playtesting. Examples illustrate behaviour. Neither changes an approved decision. The **Native check** at the end of each chapter is a test to run on a future Mac build. No engine has been chosen and no playtest results are claimed.

Project policies live separately in [decisions Q169–Q193](../decisions/04-governance.md). Q202–Q203 identify the follow-up documents.

Start with the first outing in [01](#gdd-01), try the [harbour recovery](#gdd-04) and trace a [first-night budget](#gdd-15). For a late-game example, follow [a full crate and a draining battery](#gdd-09).

<a id="contents"></a>

## Contents

| The island and its people | Making a home | Playing and saving | Release and balance |
| --- | --- | --- | --- |
| [01 · The trip home](#gdd-01) | [06 · What earns a place in the pack](#gdd-06) | [10 · Routes, vehicles and diving](#gdd-10) | [14 · The first playable island](#gdd-14) |
| [02 · Learning the island](#gdd-02) | [07 · Building a place to return to](#gdd-07) | [11 · Reading the world and taking action](#gdd-11) | [15 · Balance the first night](#gdd-15) |
| [03 · The survivor and the elements](#gdd-03) | [08 · Water, harvests and the kitchen](#gdd-08) | [12 · Art, animation and sound](#gdd-12) | [16 · What a release must prove](#gdd-16) |
| [04 · Death and the return trip](#gdd-04) | [09 · Electricity and the workshop](#gdd-09) | [13 · One world, one clock](#gdd-13) |   |
| [05 · Encounters and when to turn back](#gdd-05) |   |   |   |

<a id="gdd-01"></a>

## 01 · The trip home

*Q001–Q009 · Q019 · Q022 · Q133 · Q148–Q156 · Q162 · Q166 · Q183 · Q186 · Q204*

At the harbour a light comes on behind a dusty window. There is room in the pack for a single find. Take a part for the workshop, leave it for food, or follow the light? The game works when a player remembers what is waiting at home before deciding.

**Скіфія** is an offline first-person survival sandbox for one player. The island bears the traces of Ukrainian coastal life. The player has no fixed biography, no compulsory campaign and no obligation to win a war. A fictional Russian occupation force holds particular sites. A home is safe from deliberate raids by non-player characters (NPCs). Weather, scarcity, maintenance and the risk of a trip give that home value.

### Three ways to spend an evening

| Intention | Decision during play | What should be different afterwards |
| --- | --- | --- |
| Stay dry tonight | Gather enough for a roof, or reach the next building before the rain? | The player knows where to sleep, stores a first surplus and recognises the way back. |
| Reach somewhere new | Spend scrap on knowledge, pack extra food or keep a slot free? | A new route, recipe or component changes the next outing. Even an empty-handed return can teach the route. |
| Stay home | Mend a failing water supply, change a floor plan or furnish a room? | A problem is easier to see or solve. A familiar room looks, sounds or works differently. |

### What keeps the loop alive

The player sets a need, reads the map and conditions, prepares, travels, chooses a turning point, returns and puts the result to use. A mistake can interrupt that sequence with a recovery trip. A quiet session can start and end inside the same boundary fence.

Progress is visible in the world. A sleeping bag becomes a dependable place to return. A workshop converts a difficult find into a repeatable recipe. A working pump changes the value of the next rainstorm. Late play asks which remaining chores are worth automating, which routes are worth opening and what kind of place to leave behind. The player decides when to wipe.

**Native check.** On a fresh Survival seed, dismiss the tutorial and build a shelter before visiting a guarded location. On another outing bring home a useful find. Then spend a session improving the shelter. Verify that each choice leaves a visible result after restart and that no compulsory objective or surprise raid overrides the player's plan.

[↑ Contents](#contents) · [Українською](GDD_UK.md#gdd-01)

<a id="gdd-02"></a>

## 02 · Learning the island

*Q010–Q013 · Q017 · Q020 · Q037 · Q042–Q043 · Q047 · Q080 · Q083 · Q098–Q101 · Q118 · Q134 · Q142 · Q148–Q153 · Q157–Q159 · Q197*

The player should recognise the way home from either end of a familiar route. At first light the compass and map give a bearing. After several trips a ridge, a bend in the railway and the sound of surf should be enough to place the player even in fog.

An incident emptied most of the island’s industrial and research district. Its time period is deliberately imprecise. Old rail equipment and contemporary electronics still work side by side. A locked-up school, a repaired pump and a radio call can each tell a different part of the evacuation story. All hazards have a physical cause. Reading every note remains optional.

### What changes along a route

A reusable seed places handcrafted sites on an island roughly **1.5 × 1.5 km** across. The full design targets **8–12** distinct sites. In **0.1** the same footprint holds at least **3** biomes, **3** major sites and **6** minor ones. Validate only the progression available in that release.

| Landscape | Choice for the player |
| --- | --- |
| Beaches, rivers and lakes | Follow the waterline or cut inland to find food and a sheltered building plot. |
| Meadows and pine forest | Gather near home or carry a load of timber back through unfamiliar woods. |
| Rocky slopes and snowy heights | Weigh the view of distant landmarks against the cold and the climb back. |
| Dry valleys | Decide how much carrying space to give to water before leaving the settlement. |

Default daylight lasts **45 minutes**, followed by **15 minutes** of night. Rain, wind, snow, fog and changing temperatures alter visibility and exposure. Moonlit silhouettes help with orientation outdoors. Interiors can require a light. The map shows major sites, terrain and transport lines from the start. Explore to find minor sites. The map omits individual containers and NPC positions. Travel is continuous, including in flight.

### A route the generator must prove

From each starting beach, trace the path to supplies, buildable land and the materials for a first workbench. Each newly obtainable material, recipe, card or form of transport can open further routes. Repeat until nothing new is reachable. Reject or repair a layout if required progress stalls, sites overlap, routes break or NPCs cannot traverse their assigned ground. Recheck after repair.

**Proposal.** At a disused ferry landing, an evacuation timetable in Ukrainian points to a rail stop inland. A green card at the stop opens the ferry office. Inside, fresh maintenance entries beside a rusted dispatch board explain why power still reaches the pier. Finding the timetable is optional. The player can discover the stop directly.

**Native check.** In a disposable test world using the proposed route, make the office a required destination and place the only green card inside it. Generation must catch the circular dependency before play. Restore the card to the stop, walk the route from the beach, then recreate the same seed in a fresh test world and verify the landmarks and route still agree.

[↑ Contents](#contents) · [Українською](GDD_UK.md#gdd-02)

<a id="gdd-03"></a>

## 03 · The survivor and the elements

*Q006 · Q017 · Q020 · Q043 · Q070–Q078 · Q085 · Q092–Q093 · Q097 · Q110 · Q124*

The shortest way home crosses a flooded quarry. The player can swim in their dry clothes or walk the ridge and risk losing daylight. Both routes should feel viable. The choice depends on the weather, the clothes they have and their condition when they reach the water.

### A body the player recognises

Generate a face, build, skin tone and hair before world creation. The player can adjust the result or roll again. Keep that identity across deaths. The inventory portrait, sleeves, gloves, torso, legs, footwear and moving shadow must agree about what the player wears. Show the effects of dirt, perspiration, weather and wear on original character models.

Walking, sprinting, crouching, jumping and stepping over low obstacles let the player choose a line across uneven ground. Ordinary running has no stamina limit. Climbing ladders, swimming underwater and other strenuous actions have limits. Match body movement and sound to the transition between land, water, a mount or a vehicle. Keep repeated hand actions brief.

### Reading a change in condition

With the default interface, health, hunger and thirst remain visible. Contextual warnings identify other pressures. A player who turns off blood effects still receives injury feedback through character reactions, visible clothing damage and temporary visual impairment.

| Pressure | Consequence to communicate | Player decision |
| --- | --- | --- |
| Hunger, thirst or food poisoning | Distinguish an unmet need from the effects of food poisoning. | Consume supplies, cook or shorten the trip. |
| Wetness, cold or heat | Show when weather and clothing change exposure. | Change layers, find shelter or take a drier route. |
| Radiation | Exposure varies even within a single site. | Compare clothing resistance and choose a route. |
| Falls, bleeding or drowning | Identify the cause of health loss even when risks overlap. | Reconsider a descent or break off a dive. |

Clothing trades protection against weight and durability. Compare resistance to heat, cold, water and radiation separately. Preserve current conditions and equipment wear across saves. Pausing freezes those changes.

**Proposal.** Allow three outcomes after an injury. The survivor may remain mobile, become incapacitated and crawl, or die. During incapacitation, show whether recovery is possible. Test the recovery window and the transition to death before setting thresholds. Only death starts item recovery.

**Native check.** Walk the same route through rain twice, changing only the coat’s water resistance. Compare wetness at the same landmark. Verify the sleeves match the coat. Pause while exposed, resume, quit and reopen the world. Wetness must advance only during active play.

[↑ Contents](#contents) · [Українською](GDD_UK.md#gdd-03)

<a id="gdd-04"></a>

## 04 · Death and the return trip

*Q018 · Q023–Q027 · Q070 · Q077 · Q097 · Q099 · Q106–Q110 · Q124 · Q195–Q196*

Death turns a familiar route into a timed journey. After drowning near the pier, the player can collect the floating backpack, take it home and return for the item on the seabed. Both trips draw on the same time allowance.

### Where the belongings go

At death, resolve the item actually in hand first. Remove it from its slot and drop it separately. Put the remaining inventory, worn gear, other hotbar items and the equipped backpack with its contents into a single recovery backpack. Each possession has exactly one destination. An empty hand creates no loose item.

| Death location | Recovery backpack | Item held in the hand |
| --- | --- | --- |
| Land | Rests on reachable ground. | Lands separately within reach. |
| Water | Floats at the surface. | Sinks to the bottom and remains accessible there. |

Keep drops clear of terrain seams, solid walls and inaccessible spaces beneath structures. Leaving the area and returning must preserve each drop’s location, contents and remaining time. Collecting either drop leaves the other available.

### Returning to the world

Save on death. Offer a random beach or an available sleeping bag or bed. Start the new life with a basic stone gathering tool and a torch. Keep the survivor’s appearance, buildings, stored supplies and learned recipes. The new starting items are distinct from anything left at the death site.

Each death creates its own map marker and a **30-minute** deadline by default. Custom mode can adjust the duration. Keep the time visible on that marker while any belongings remain. At expiry remove only what is still unclaimed from that death. Remove the marker when nothing remains to recover.

The clock runs during inventory, crafting, storage and map use. Pause, loss of focus, photography and exit freeze it. Save the remaining time so that a later death or a restart cannot reset it.

**Proposal.** When a transfer exceeds free space, move what fits and show what remains at the original location. Keep the original deadline. Test a full inventory before fixing the transfer behaviour.

**Native check.** Die in the harbour holding a torch. Collect the floating backpack after 12 active minutes, quit and resume. The original torch remains on the bottom with 18 minutes left. Die on land 5 active minutes later with an empty hand. The map must show 13 minutes for the original torch and 30 for the new backpack. After another 13 active minutes the original torch expires. Only the second marker remains, showing 17 minutes.

[↑ Contents](#contents) · [Українською](GDD_UK.md#gdd-04)

<a id="gdd-05"></a>

## 05 · Encounters and when to turn back

*Q003 · Q014–Q016 · Q029 · Q038–Q050 · Q085 · Q087 · Q097 · Q099 · Q110 · Q119 · Q155 · Q160–Q161 · Q168 · Q198*

A trip inland can end with a trade, a discovery or a retreat. With a pack full of supplies, a player might turn for home at the sound of a ship’s horn. With room to spare, the same player might head for the harbour. Site difficulty stays fixed as players grow more experienced.

### Who belongs where

| Encounter | Behaviour the player can learn |
| --- | --- |
| Occupied site | Guards, elite personnel and hostile researchers belong to a fictional Russian occupation force. Affiliation determines hostility. Patrols stay tied to their location. Underground inhabitants have their own local routes. |
| Protected settlement | Merchants, residents and settlement security are distinct from the occupying force. Spend scrap at stalls or vending machines, sell goods, recycle materials or arrange repairs. |
| Open country | Bears, wolves, deer, boars, chickens and horses roam independently of site schedules. Animal encounters can interrupt travel far from occupied sites. |

No NPC plays a rival survivor, establishes a competing base or organises a raid on the player’s home. A quiet session of building or fishing is a valid way to play.

### Leaving a site and coming back

A guard on patrol can investigate a disturbance, exchange information with nearby allies and pursue locally. After losing contact, the guard searches, then returns to the post. Let footsteps, voices, movement and injury reactions carry the encounter. Omit enemy health bars and floating damage numbers by default.

A defeated NPC becomes eligible to return after **20 active minutes** by default. The player must also have left the vicinity. Defer the return while it would be visible. Reducing distant simulation detail, unloading a site or restoring a save must preserve eligibility and time remaining. Opening the map lets time pass. Pausing or closing the game freezes it.

**Proposal.** Use these observable outcomes to tune the first guarded site. Record how the player recognised the change, including when the sound was muted.

| Player action | Immediate response | State after leaving |
| --- | --- | --- |
| Pass along the edge of the area without being noticed | The patrol continues its route. | The visit alone changes no occupant or loot timer. |
| Attract attention, then withdraw | A change of posture, movement and a local call signal the investigation. | Search ends and surviving guards return to the site. There is no revenge trip to the player’s house. |
| Finish an encounter and take only part of a find | The player can inspect the remainder and the condition of their clothing. | Store the changed container and each absent guard separately. Returning early cannot reset either. |

### Reasons to return

Site difficulty runs from tier **0** roadside finds to tier **4** restricted facilities. Players can approach any site early. Local radiation, environmental puzzles, green, blue and red cards, switches and fuses determine which rooms they can explore. Location and container type shape the odds of finding food, tools, medical supplies or rare components. Loot returns gradually outside immediate view.

Supply drops, cargo ships, offshore activity, locked containers, abandoned vehicles and temporary caches can change the value of a detour. Announce selected events by radio or on the map. Event timing varies. The player can let an opportunity pass without losing the route to progression.

**Native check.** On default settings, remain near a cleared post for **20** active minutes. Confirm the post stays empty. Leave, save, reopen and revisit. Verify a single guard returned out of sight. Reloading must neither duplicate the guard nor refill nearby containers on demand.

[↑ Contents](#contents) · [Українською](GDD_UK.md#gdd-05)

<a id="gdd-06"></a>

## 06 · What earns a place in the pack

*Q018–Q019 · Q027–Q032 · Q044–Q045 · Q048 · Q093–Q094 · Q097 · Q110 · Q134 · Q136 · Q197*

**Example.** The player finds a pump component with one slot left. Keeping it could finish an irrigation project. Recycling it could supply several smaller jobs. Trading it could pay for a recipe. The player gets to see the return before committing to a choice.

### From a find to a useful item

| Source | What comes home | Where it goes |
| --- | --- | --- |
| Trees, outcrops and deposits | Wood, stone, ores, high-quality metal and crude oil | Construction, processing and upkeep |
| Plants, animals and crops | Fibre, cloth, leather, fat, seeds and food | Clothing, meals and the next harvest |
| Crates, wrecks and recycling | Scrap, recovered materials, mechanical and electronic parts | Equipment, research and trade |

Resource yields and replenishment rates are adjustable in Custom. Depleted sites recover gradually outside the player's view. Opening and closing a container must preserve what remains inside it.

There are 24 main slots, 6 hotbar slots and 7 equipment slots. A backpack adds 12–24 slots. Support dragging, splitting, sorting, quick transfers and automatic stacking. A transfer must conserve the total across both containers. For ordinary storage, if only part fits, keep the remainder at the source and show how much moved. Chapter 04 covers the special case of a recovery backpack.

### Learning and making

A discovered blueprint, a researched item or a technology tree purchase with scrap can unlock a recipe. The player still needs the materials and, for some recipes, a suitable workbench. At the settlement, scrap also pays for goods and services. Show the cost, quantity received and any shortfall before purchase. A failed transaction leaves both sides unchanged.

The catalogue shows locked recipes, ingredient counts, station requirements, duration, favourites and recent work. Hand crafting continues while walking. Timed work at a bench requires proximity. The first playable release includes 2 bench tiers, 12 or more resources and at least 50 craftable items. Every necessary step must be possible with that set. Later releases expand trade, research and production through tier 3.

**Proposal.** Reserve ingredients in their slots when the job enters the queue. Leaving the required bench pauses progress. Returning resumes it. If the output will not fit after consuming inputs, wait for space. On cancellation release the reservation. On death cancel unfinished personal jobs before distributing belongings. Save progress and reservations together so a reload cannot duplicate materials.

**Native check.** Fill the pack except for room to add 2 units to an existing stack. Quick-transfer 5 matching units from storage. Verify the stack gains 2 and storage retains 3. Close the game and reopen it. Check both counts again, then try a purchase with insufficient scrap. Verify stock, inventory and balance are unchanged.

[↑ Contents](#contents) · [Українською](GDD_UK.md#gdd-06)

<a id="gdd-07"></a>

## 07 · Building a place to return to

*Q016 · Q018 · Q033–Q037 · Q095 · Q110 · Q124 · Q133–Q136 · Q156*

The first shelter keeps out rain, gives the player a respawn point and protects supplies. A sleeping bag, a chest and access to both matter more than floor area on the first night.

### Placement and support

Select a piece on the radial menu. Rotate the translucent preview and snap it to an available connection. Show the resource cost, stability and reason for any rejection before the player commits.

| Check | Valid placement | If it fails |
| --- | --- | --- |
| Site | A foundation meets the terrain, including suitable slopes, shoreline and shallow water. | Show where contact fails or where a reserved route or site begins. |
| Fit | Edges align and the piece clears existing geometry. | Highlight the obstruction. Keep the preview active. |
| Support | The piece has a stable connection through the structure to the ground. | Identify the unsupported span so the player can add a pillar or shorten it. |
| Cost | The player can supply the materials in Survival. | Show the missing quantities. Leave the structure and inventory unchanged. |

Square and triangular foundations set the footprint. Walls, openings, floors, roofs, stairs and ladders define rooms and access. Extend a supported floor and add low walls to form a balcony. Gates and fences enclose the yard. Contextual actions offer upgrades, repairs and demolition. Recalculate connected pieces when a support disappears. Unrelated buildings retain their stability.

### What a larger home costs

The material sequence is twig, wood, stone, sheet metal and armoured high-quality metal (HQM). All 5 tiers belong in the first playable release alongside at least 20 building elements. Further construction options follow in 0.2. Each upgrade changes appearance, durability, construction cost and upkeep. The player can improve the workshop before committing resources to the entire house.

The central cabinet supplies upkeep. When supplies run out, structures gradually deteriorate during active play, even when the player is elsewhere. Pause and exit stop decay. Custom mode can change its rate or disable it. Death leaves the building and stored possessions intact. NPCs never deliberately raid the house.

**Proposal.** Let the cabinet show materials needed at the next upkeep interval and warn which sections face a shortage. Preview the effect of an upgrade on that list. Keep exact costs and decay rates open for playtesting.

Later, a room can hold a furnace and sorting line or simply a chair, a lamp and a shelf of finds. Keep access to doors, storage and workstations visible as the player furnishes the space.

**Native check.** Try to extend a floor beyond its support. Verify that rejection costs nothing. Add support, finish the balcony, store supplies indoors and leave the area. Save, quit and resume. Verify the connections, material tier and chest contents. Confirm that time offline consumed no upkeep.

[↑ Contents](#contents) · [Українською](GDD_UK.md#gdd-07)

<a id="gdd-08"></a>

## 08 · Water, harvests and the kitchen

*Q017 · Q020 · Q036 · Q057–Q061 · Q068 · Q097 · Q110 · Q124 · Q136 · Q155*

The player comes home to a barrel full of rainwater. How much can go to the garden before the next trip? A larger plot promises a better harvest, but the player has to keep it watered while away. Finding food and cooking belong to early survival. The deeper farming systems are planned for 0.6.

### From the barrel to the table

| Player choice | Consequence to inspect |
| --- | --- |
| Collect rain or pump water into storage | The available amount limits irrigation. Quality also affects growth. At the coast, desalination makes seawater useful. |
| Run pipes from barrels through treatment to sprinklers | Check water at the source and at the plot. An empty barrel, an unpowered pump and poor water quality call for different remedies. |
| Grow outdoors or furnish a farm building | Compare the conditions at each plot with the needs of corn, hemp, pumpkins, potatoes and different berry varieties. Indoor lighting draws on the same power supply as the workshop. |
| Keep horses, raise chickens or expand a small farm | Budget feed and shelter alongside crops. Eggs supply the kitchen and fertiliser goes back into cultivation. |
| Eat now, cook a meal or brew tea | Foods differ in nutritional value. Compare the ingredients needed for a recipe against the value of the meal or the temporary benefit of a tea. |

### What persists across harvests

Cloning preserves a plant’s traits. Crossbreeding gives the player a reason to compare growth speed, yield, water use, environmental resistance and reproduction. A crop that needs little water may be worth keeping even if another produces more per harvest.

**Proposal.** Put inherited traits and current growing conditions in separate rows on the planter. Show the limiting condition and its source. For example, a full barrel beside a dry plot could show “Pump without power”. When the player restores power, the reading should change as soon as water reaches the sprinkler.

Crop progress, growth settings in Custom mode, stored water and irrigation state survive a reload. Apply weather changes and withdrawals in active time while the player travels. An empty source stops delivery. Any water left in the plot still counts. Pause and exit suspend growth and consumption together.

**Native check.** Use the same saved garden twice in dry weather with one powered sprinkler and no inflow. Observe the barrel empty nearby, then repeat from across the island for the same active duration. Compare delivered water, crop progress and remaining reserves. Restore the saved state halfway through a run and confirm that time spent outside the game changes none of them.

[↑ Contents](#contents) · [Українською](GDD_UK.md#gdd-08)

<a id="gdd-09"></a>

## 09 · Electricity and the workshop

*Q036 · Q062–Q069 · Q097 · Q124 · Q136 · Q139*

A light over the workbench answers a simple question. Can the player still work after dark? A powered workshop raises a harder one. Will the pump and the furnace both run until sunrise? Electricity is planned for 0.7 and industrial production for 0.8.

### Trace a circuit

The wiring tool previews the connection between sockets. The player chooses a visible cable route and reads the power indicators along it. Solar output depends on exposure and orientation, turbine output on wind and placement. A generator consumes fuel. Batteries come in small, medium and large sizes. Show current generation, demand, charge and capacity separately. Warn when a circuit approaches measured performance limits. Avoid a fixed cap on component count.

| Goal | Tools and feedback |
| --- | --- |
| Control a load | Use switches, buttons, timers, remote controls and blockers. Trace the control signal and the power available at the appliance. |
| Distribute or combine signals | Connect splitters, branches, counters, memory cells, random switches and AND, OR and XOR gates. Inspect input and output states. |
| Choose what to keep running | Compare demand from lights, heating, refrigeration, grow lights, pumps, furnaces, doors, lifts, cameras, computer stations, audio and signs. |

### Follow the material

Route ore from storage to an electric furnace, then send processed material to an automatic crafting station and finished goods to a crate. Each conveyor has a source, destination, filter and quantity limit. A full destination or missing input stops that stage. A blocked line must account for every item at its source, in processing or at its destination.

**Proposal.** Reserve space for the entire result before starting a batch. Display the first reason work stopped. Retain partial work on power loss. Save the batch, its inputs and reserved space together.

### Worked example with test values

A battery holds 12 energy units and can supply the full load. A single machine uses 4 units per active minute, consumes 2 blanks and delivers 1 fitting per minute. There are 10 blanks, room for 2 fittings and no other loads, generation or idle draw.

After 5 active minutes the crate holds 2 fittings, the source holds 6 blanks and the battery retains 4 units. The crate filled after 2 minutes. The machine must stop drawing power then, even if the player is across the island. Clearing a space allows one final batch.

**Native check.** On disposable saves, repeat the example at the bench and away from home. Pause halfway through the second batch, exit and resume from that checkpoint. Compare the balances after 5 active minutes. Remove 1 fitting and run for another minute. Expect 2 in the crate, 1 collected, 4 blanks left and an empty battery.

[↑ Contents](#contents) · [Українською](GDD_UK.md#gdd-09)

<a id="gdd-10"></a>

## 10 · Routes, vehicles and diving

*Q046–Q047 · Q051–Q056 · Q061 · Q074–Q075 · Q098–Q101 · Q118 · Q124 · Q134 · Q136 · Q195 · Q197*

### Plan the return trip

The harbour is visible from home. On foot, the player can take a short route down the bluff. Bringing a vehicle means finding a usable road or beach, but opens up room for salvage. The map shows the coast, relief and transport links. The player can mark a parked vehicle, a landing or a tunnel entrance and follow the compass back. A waypoint never moves the player.

| Route | Options | Decision |
| --- | --- | --- |
| Land | Bicycle, saddled horse with storage, motorcycle, modular car, snowmobile | Match the terrain and cargo to the cost of feeding a horse or supplying a motor. |
| Water | Kayak, rowboat, motorboat, rigid inflatable boat, small submarine | Compare a short paddle with a longer powered trip to an offshore site or wreck. |
| Rail | Underground work cart, surface train and cargo wagons | Haul along fixed lines, then cover the distance from the station to home. |
| Air | Small helicopter, hot-air balloon | Late in the game, weigh the operating cost of crossing the island by air against the short surface route. |

### From the road to the seabed

Find or buy vehicles. Repair or customise those that support it. Vehicle storage remains distinct from carried inventory. Unloading a region, returning to it or reopening a save must preserve the vehicle’s position, condition, fuel and cargo. At speed, test the ground ahead, tunnel transitions and landing surfaces for gaps in collision as scenery streams in.

A diver can inspect sunken containers, submerged facilities and caves among marine life. The player must allow for the return swim when choosing how deep to search with the available diving equipment. After a death in water, the floating backpack and the separate item on the bottom can require different trips.

**Proposal.** Start release 0.1 with a rowboat. Test whether a shoreline run is worth the walk back to the boat.

Keep every required destination reachable with the transport available in that release. Expand the fleet in 0.5 and underwater exploration in 0.9.

**Native check.** Put a recognisable stack in a vehicle, note its condition and fuel where applicable, and mark the parking spot. Travel far enough on foot to unload the region. Save, quit, resume and walk back. Verify the same vehicle and cargo appear once, with no refill or repair. Transfer the stack and confirm the vehicle slot empties.

[↑ Contents](#contents) · [Українською](GDD_UK.md#gdd-10)

<a id="gdd-11"></a>

## 11 · Reading the world and taking action

*Q006 · Q025 · Q027 · Q084 · Q091–Q113 · Q121 · Q159–Q160 · Q164–Q165 · Q194–Q196*

### From the menu to the beach

With no world, offer creation, mode selection and character customisation. With a world, offer Continue, management and recovery. Show what a reset erases before confirmation. Cancelling leaves the current save intact. Settings, credits and quit remain available. Cap the frame rate of the live island backdrop. Eventually show the player's home as weather changes. Keep saved-world time frozen.

Teach gathering, shelter and storage through dismissible prompts during play. A player who dismisses every prompt can still complete the first night.

### Controls and feedback

Use a keyboard and external mouse. Allow rebinding, sensitivity and scrolling adjustments, plus hold or toggle for sprint and crouch. Check macOS shortcut conflicts. Controller and trackpad support are outside scope.

| Task | Default input | What the player sees |
| --- | --- | --- |
| Move | WASD, Shift, Control, Space | Walk, sprint, crouch and jump in first person. |
| Interact | E, left and right mouse buttons | The prompt names the default action. Tap E to perform it or hold for alternatives. Mouse buttons perform primary and secondary actions. |
| Manage items | Tab, 1–6 | Character and gear on the left, carried items centrally, selected item or container on the right. Drag, split, sort or transfer quickly. |
| Craft and build | Q for crafting, R to rotate a building piece | Search recipes, inspect shortages, unlock conditions, workbench needs and queue times. Select parts radially. Preview price, support and placement validity. |
| Navigate | G, F | Full map and flashlight. The compass points towards a selected waypoint. |
| Pause | Escape | Time stops. Map, inventory, storage and crafting screens leave time running. |

On a 13-inch display, scale the translucent panels and keep text at native resolution. Place the compass above, quick slots below and vitals at lower right. Warnings and pickup notices appear in context. Hide individual elements or the entire HUD. The optional minimap starts off.

### Information boundaries

Show terrain, grid, transport routes and major sites immediately. Allow unlimited named markers with colours and icons. Mark beds, sleeping bags, events and timed recovery sites. Keep individual containers, NPCs and undiscovered minor sites hidden. Waypoints offer directions without fast travel.

Photography freezes time and hides the HUD. Adjust framing, depth of field and exposure. Allow high-resolution capture. Constrain camera travel in Survival to prevent scouting. Allow free movement in Creative.

**Native check.** Set Ukrainian text and English voices. Rebind interaction, examine a sign, then talk to a trader. Check the prompt shows the new key. Verify the Ukrainian translation and English speech. Reverse the languages and repeat. At maximum interface scale, verify that the action, item count and recovery time remain legible.

[↑ Contents](#contents) · [Українською](GDD_UK.md#gdd-11)

<a id="gdd-12"></a>

## 12 · Art, animation and sound

*Q005 · Q049 · Q070–Q089 · Q116 · Q118 · Q120–Q121 · Q128 · Q135 · Q153–Q154 · Q157–Q164 · Q167–Q168*

### The same place in different conditions

Use a recognisable stretch of coast to judge both engine candidates. The following scenes illustrate the intended experience. Preserve the player's ability to read distance, surfaces and shelter as light changes.

| View | Visual cue | Sound and motion |
| --- | --- | --- |
| Railway stop in daylight | Faded Ukrainian lettering survives on cracked concrete. Grass gives way to gravel at the platform edge. | Wind passes through the trees. Steps change as each foot crosses onto steel. |
| Harbour at dusk | Wet rails catch the last sunlight. Foam breaks against the quay. The seabed fades with depth. | Waves reach the wall. Below the surface, sounds soften and light ripples over the bottom. |
| Home in a storm | A warm window marks the way back. Moonlight preserves the roof silhouette. An unlit room needs a light. | Close the door. Rain now drums overhead and outside machinery sounds muffled. |

Use Ukrainian coastal towns, railways and industrial buildings as references. Give the fictional occupation force original uniforms and insignia. Keep the title Скіфія in both languages. Present the trident in weathered steel, monochrome and simplified icon studies for owner review. Pair condensed lettering with charcoal, restrained orange and muted green.

### First-person continuity

Match visible hands, sleeves, boots, torso and shadow to equipped gear. Align the hand with a door handle, the foot with a rung and the sound with contact. Keep repeated gathering motions brief. Carry wetness, dirt and clothing damage across views. Let players reduce blood effects or turn them off.

Default to natural colour, subtle bloom, minimal depth of field and little camera shake or head movement. Disable motion blur, chromatic aberration and film grain. Offer adjustable field of view. Use occasional music and locally stored voice variants. Give music, ambience, voices, effects and interface sounds separate volume controls.

### Asset and performance review

Record source, redistribution terms, scale, collision, detail levels, texture resolution and measured cost per asset. Start with 2K terrain and first-person textures, 1K–2K characters and buildings, 512–1K small props and 256–512 pixels for distant objects. Track temporary art through replacement.

Calibrate Balanced on M1 alongside Performance, Quality, Ultra and Custom. Reduce distant geometry, vegetation and shadows first, then reflections, volumetric lighting and internal resolution. Preserve nearby material detail until last.

**Native check.** Walk the same route in each build with matching weather and headphones. Capture foot contact, water entry and the closing door. Compare silhouettes, sound transitions and glove continuity at different detail levels. Record visible breaks and submit actual gameplay for visual approval.

[↑ Contents](#contents) · [Українською](GDD_UK.md#gdd-12)

<a id="gdd-13"></a>

## 13 · One world, one clock

*Q004 · Q008 · Q011 · Q020–Q025 · Q068 · Q097 · Q105–Q110 · Q117 · Q124–Q125 · Q138 · Q143 · Q164–Q165 · Q181–Q183 · Q194–Q196*

### Create or replace the world

Choose a seed and mode when starting the island. Continue returns to the single active world. The main menu can show weather moving over the player's house while the saved world stays frozen.

| Mode | What the player controls |
| --- | --- |
| Survival | Standard survival rules. Progress persists through death. No discretionary reload. |
| Custom | Adjust resources, loot, NPCs, wildlife, survival needs, time, weather, hazards, upkeep, crafting, research, farming, vehicles, recovery and event frequency. Restore standard rules in one action. |
| Creative | Unlimited resources, unrestricted construction and photography, manual saves and reloads. |

Changing mode requires a confirmed reset. A map wipe replaces the island and possessions while retaining learned recipes. A full wipe clears progression too. Before confirmation, show what survives and let the player cancel without losing anything. Reusing a seed restores the geography without the previous player-built structures. Developer experiments run on disposable copies.

### Clock boundaries

| Situation | World time | Check on return |
| --- | --- | --- |
| Reading a map, sorting a chest or queuing work | Advances | A lit furnace can run out of fuel during the interaction. |
| Away from home, including an unloaded region | Advances | Reconstruct each production stop in time order, including full storage. |
| Paused, in photo mode, unfocused or closed | Frozen | Stocks and recovery times are unchanged. No events have passed. |

Apply each interval once, even when the player saves during travel. Resume from the stored time remaining. Changing the system clock cannot finish a crop or expire a backpack.

### Save and recover

Autosave every 5 active minutes, on death, at major milestones, on return to the menu and on normal exit. Store a consistent versioned snapshot of the seed, rules, player, world changes, NPCs, transport, production and pending timers locally. Keep 3 rotating recovery backups and a dedicated recovery screen. Before an update, preserve the previous app, saves and settings. Test migration offline. An unavoidable wipe requires explicit owner approval.

**Proposal.** Validate a staged save before replacing the current one. On a failed write, retain the last valid copy, warn that recent changes are unsaved and offer a retry. Never rotate a corrupt file into the backups.

**Native check.** In a disposable world, pause the game while a production line is running, switch away, then return with pause still active. Confirm unchanged stock. Resume, save and quit. Reopen offline and compare stock and timers. Cancel a full wipe and verify the same state. On a separate test copy, simulate a corrupt save and verify recovery from a valid backup.

[↑ Contents](#contents) · [Українською](GDD_UK.md#gdd-13)

<a id="gdd-14"></a>

## 14 · The first playable island

*Q010–Q013 · Q028–Q036 · Q040–Q043 · Q051–Q056 · Q129–Q138 · Q142 · Q197*

**Release 0.1 must stand on its own.** The player can start on the beach, find food and water, gather, process materials, meet wildlife, construct a home with storage and a respawn point, visit a guarded site, return with loot and live through the night. Include death, recovery on land and in water, saving and resuming. Keep the full island footprint.

| Required minimum | 0.1 |
| --- | --- |
| Biomes, major sites, minor sites, weather conditions | 3 · 3 · 6 · 3 |
| Animal species, NPC categories, working vehicles | 4 · 2 · 1 |
| Collectible resources, craftable items, building elements | 12 · 50 · 20 |
| Construction materials, workbench tiers | 5 · 2 |

### A playable route through nine sites

**Proposal.** The rest of this chapter is a sample content set for testing the minimums. The seed changes positions. The relationships must still work. A sheltered bay, pine forest and high meadow share clear weather, rain and fog. Deer, boars, wolves and chickens live outside the sites. Occupation guards and neutral traders make up the first NPC cast. A rowboat opens a shortcut. All essential steps also work on foot.

| Major site | Two minor sites | Reason to cross the island |
| --- | --- | --- |
| Lypky settlement | Orchard and forester’s lodge | Food and fibre on the outskirts. Trade for a missing part or keep the scrap for research. |
| Rudka works | Quarry shed and pump house | Find ore and recover processing parts. Look for a fuse before climbing back out of the valley. |
| Pereviz harbour | Railway halt and boathouse | Find the green card at the halt. Reach the guarded ferry office by land or via the boathouse. Bring home a rare component. |

The ferry timetable in chapter 02 ties the halt to the harbour. Neither a vehicle nor a rare card should stand between a new arrival and their first dry night. Replenishable salvage must support both workbench tiers. Make HQM obtainable before any upgrade that needs it.

### Count distinct results

Use wood, stone, plant fibre, cloth, leather, animal fat, metal ore, HQM, scrap, mechanical parts, electronic parts and food as the first resource set. Make potatoes, corn and berries available through gathering and food crates. The oil lamp can use animal fat. Check that hand tools, a campfire, a furnace and the first two workbench tiers suffice for every recipe without electricity. Count each recipe output once. A colour variant or a higher material tier cannot fill a missing slot.

| Five groups of 10 craftable items | Candidate outputs |
| --- | --- |
| Camp | Torch, lantern, campfire, sleeping bag, bed, small chest, large chest, cupboard, stool, table |
| Clothing | Shirt, trousers, coat, gloves, boots, cap, raincoat, vest, warm jumper, backpack |
| Kitchen | Cup, bottle, cooking pot, bucket, barrel, rain collector, baked potato, roast corn, vegetable soup, berry tea |
| Workshop | Building plan, hammer, furnace, workbench 1, workbench 2, research table, repair bench, storage shelf, locker, tool chest |
| Outfitting | Rope, cloth roll, metal sheet, sign, curtain, rug, door, shutters, chair, oil lamp |

For the 20 structural pieces, trial 2 foundations, 2 floors, 3 wall heights, door and window frames, 2 roof shapes, 2 stairs, a ladder, a pillar, a ramp, a fence, a gate, a railing and a hatch frame. Test each shape for a distinct placement purpose. Count placeable objects separately from structural pieces.

**Native check.** Complete the route from a fresh seed with no debug grants, then repeat on a second seed with a different coast. Record what actually unlocked each step. Reject a layout that requires a later release’s vehicle, recipe or electrical network.

[↑ Contents](#contents) · [Українською](GDD_UK.md#gdd-14)

<a id="gdd-15"></a>

## 15 · Balance the first night

*Q009 · Q016–Q020 · Q023 · Q026–Q036 · Q040 · Q045 · Q068–Q069 · Q110 · Q133 · Q137*

The first trip should teach a choice. If the player can carry everything and reach every destination before dusk, the trip has little suspense. If every seed forces the same stop for cloth, exploration has become an errand.

### A starting economy to test

**Proposal.** Use these figures only in a disposable balancing scenario. Start with the ordinary stone tool and torch. Let the player place basic twig pieces by hand before acquiring a building plan. Test one enclosed room on level ground, including a separate door. A dry room, nearby water and a usable respawn point are different outcomes. Show which ones the player has earned.

| Trial expense | Wood | Fibre | Cloth |
| --- | ---: | ---: | ---: |
| Square foundation | 20 | 4 | 0 |
| 3 walls and a door frame together | 40 | 8 | 0 |
| Roof and door together | 25 | 4 | 0 |
| Sleeping bag | 0 | 0 | 12 |
| Small chest | 15 | 0 | 0 |
| **Total** | **100** | **16** | **12** |

Give an isolated test character 100 wood, 16 fibre and 12 cloth. Building in any valid order should leave none of those materials. Repeat with 90 wood. Finishing the shell leaves 5 wood. The chest preview must show a shortage of 10. Someone who built the chest first has to make another trip to finish the room. Do not apply these numbers to free construction in Creative.

### What to watch in play

| Observation | Possible problem | First comparison |
| --- | --- | --- |
| Most arrivals spend the evening hunting cloth. | A basic material depends on one route. | Compare coverage of renewable sources across beach spawns before reducing all costs. |
| Players empty a site repeatedly by leaving and returning. | Region loading may be refreshing stock. | Compare container identity and elapsed time before changing rewards. |
| A death feels impossible to recover from. | Travel, access or visibility has consumed the recovery window. | Record time to surface and bottom separately. Check reachability before changing the default timer. |
| Nobody visits the settlement after learning recipes. | Scrap has lost its later uses. | Compare service prices, repair demand and surplus scrap across late saves. |
| A working base demands constant manual attention. | Upkeep or bottlenecks leave no time for travel. | Compare actual consumption and storage headroom over the same journey. |

Keep raw observations local or in the private test archive. Record the seed, settings, starting inventory, actual route and reason for turning back. Change one variable between trials. Prices, condition thresholds, growth rates and upkeep intervals remain open until playtesting.

**Native check.** Run both material budgets on isolated copies. Then remove the test supplies, begin on two different beaches and attempt the same build during normal play. Record what prevented completion or what the player chose to do instead. A successful inventory calculation alone cannot validate pacing.

[↑ Contents](#contents) · [Українською](GDD_UK.md#gdd-15)

<a id="gdd-16"></a>

## 16 · What a release must prove

*Q007–Q008 · Q088–Q090 · Q114–Q128 · Q130–Q147 · Q177–Q184 · Q190 · Q199–Q201*

**Target device.** A fanless M1 MacBook Air with a 7-core GPU and 16 GB unified memory. The standalone Apple Silicon application must work offline, including progression, saves, both languages and local voices. No account, editor, server, activation, analytics, ads, purchases or mandatory update may be required.

### Evidence before selection

For 0.0, start with Godot 4.8 and compare Unity 6 URP. Match asset quality, internal resolution, route, weather, seed and simulation load. First test movement, terrain, forest and ocean. Then add character interactions, NPCs, inventory, construction and physics. Finally cover the island, snow, changing light, industrial site, furnished automated base, wildlife, 20 active NPCs and a vehicle in a sustained run. The benchmark NPC count describes the test load. Actual population remains to be measured.

| Native scene | Desired FPS | Minimum FPS |
| --- | ---: | ---: |
| Ordinary exploration | 60 | 50 |
| Dense vegetation and environments | 60 | 45 |
| Complex industrial sites | 50 | 40 |
| Exceptional load | 45 | 30 |

Start around 1600 × 1000 internally with a sharp native-resolution interface. Record actual resolution changes, frame times, 1% lows, memory pressure and thermal state. Offer 30, 40, 45 and 60 FPS caps and automatic control. Keep results for capped comfort play separate from the normal target.

- **Installed size ≤ 10 GB** including all required content. Count the unpacked game. Budget free space separately for staging, rollback and saves.
- **Preferred memory ≤ 8 GB.** Reduce the cost of distant objects and updates before sacrificing nearby detail. Pause heavy work if the Mac reaches critical thermal pressure.
- **Duration.** Plan 15 minutes for a smoke test, at least 60 minutes per representative prototype, 90 minutes for heat, 3 hours of extended play and 8 hours of automated endurance at major milestones. Keep interrupted runs identifiable.

The owner reviews matching gameplay, screenshots and recordings before choosing the engine. Escalate a blocking result before removing a candidate. If neither succeeds after optimisation, revisit the design with the owner.

### Extend a working game

After 0.1, deepen building in 0.2, encounters and sites in 0.3, trade and research in 0.4, transport in 0.5, farming in 0.6, power in 0.7, industry in 0.8 and events and underwater content in 0.9. For 1.0, finish the assets, verify balance and recheck the full loop. Earlier releases can introduce small working parts of these systems.

Use isolated developer worlds to vary time, weather, resources and NPCs. For each release, check prior saves, the new mechanic and its failure cases, both languages and the offline application. Record placeholders, performance exceptions, minor issues and owner decisions. Known critical crashes or corrupt saves block acceptance.

**Native check.** Launch the installed game offline with the editor closed. Play the route in chapter 14, save and resume. Repeat the same timed section late in the run. Compare the opening and closing measurements alongside the player's report. A hosted build or a successful document check supplies no evidence of sustained gameplay.

[↑ Contents](#contents) · [Українською](GDD_UK.md#gdd-16)
