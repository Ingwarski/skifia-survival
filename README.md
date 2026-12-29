# Скіфія

**One island. One persistent world. A home built by hand.**

Скіфія is a first-person, single-player survival game in design for Apple Silicon. Start on a beach, learn the island and build a home worth coming back to. A fictional occupation force holds the industrial sites. Your time away from the game costs you nothing.

**[Game Design Document](docs/game-design/GDD.md) · [Дизайн-документ гри](docs/game-design/GDD_UK.md)**

**[Engine Evaluation Protocol](docs/testing/ENGINE_EVALUATION_PROTOCOL.md) · [Протокол оцінювання рушіїв](docs/testing/ENGINE_EVALUATION_PROTOCOL_UK.md)**

**[Development Roadmap](docs/roadmap/DEVELOPMENT_ROADMAP.md) · [Дорожня карта розробки](docs/roadmap/DEVELOPMENT_ROADMAP_UK.md)**

[Product Idea and Game Vision](docs/product/PRODUCT_IDEA_AND_GAME_VISION.md) · [Ідея та бачення гри](docs/product/VISION_UK.md) · [204 design decisions](docs/decisions/README.md)

| Project status | Current position |
| --- | --- |
| Phase | [0.0 · Engine evaluation](docs/roadmap/DEVELOPMENT_ROADMAP.md#release-0-0). Godot movement works on the owner’s Mac. Unity Prototype B4 tests a workshop that keeps producing while the player is away. |
| Engine | Open. Compare Godot 4.8 first, then Unity 6 URP in matched trials. |
| Target | Native, offline macOS application for a 16 GB M1 MacBook Air. |
| Size | Installed game and required content together must fit within **10 GB**. |
| Languages | Ukrainian and English, with independent interface and voice selection. |
| Verification | [Hosted checks](https://github.com/Ingwarski/skifia-survival/actions/workflows/baseline.yml) cover the specification and measurement tools. Both Mac builds are available for private playtesting. Visual quality, input and thermal behaviour still need a matched trial. |

## Prototype A · Godot 4.8

[Landscape and movement](docs/testing/GODOT_LANDSCAPE.md) · [Ландшафт і пересування](docs/testing/GODOT_LANDSCAPE_UK.md) · [Hosted build and checks](https://github.com/Ingwarski/skifia-survival/actions/runs/50156736049)

Explore with WASD and an external mouse. Hold **Shift** to sprint or **Control** or **C** to crouch. In water, hold **Control** to dive and **Space** to surface. Press **Escape** to choose hold or toggle controls for sprint and crouch, adjust mouse sensitivity or enable **Sharper image**.

Press **T** at spawn for a guided walk. Move the mouse to look around. If the cursor reappears during play, left-click to capture it. The private playtest caps gameplay at 30 FPS. The graphics and audio are provisional.

## Prototype A · Unity 6 URP

[Landscape, movement and Unity Personal setup](docs/testing/UNITY_LANDSCAPE.md) · [Ландшафт, пересування й налаштування Unity Personal](docs/testing/UNITY_LANDSCAPE_UK.md) · [Hosted build and checks](https://github.com/Ingwarski/skifia-survival/actions/runs/50180067243)

Unity uses the same beach spawn, heightmap, biomes, pine and boulder positions, manual movement speeds and guided input as Godot. The first Unity build passed all 301 route checkpoints and occupied 74.4 MB unpacked. No Unity Editor installation is needed on the target Mac.

Unity free play targets **60 FPS with vSync on a 60 Hz display**. For a lighter workload, press **Escape** and select **Limit to 30 FPS**. Both modes keep the same [graphics settings](docs/testing/UNITY_HIGH_DETAIL.md).

## Prototype B · Unity 6 URP

[Inventory and item interaction](docs/testing/UNITY_INVENTORY.md) · [Інвентар і взаємодія з предметами](docs/testing/UNITY_INVENTORY_UK.md)

Aim down at the beach supplies. Tap **E** to take a bundle or open the chest, hold **E** to inspect and press **Tab** to manage items. Use **1–6** or the mouse wheel to select a belt slot. B keeps the high-detail landscape and 60 Hz vSync default, with its own app and inventory save.

## Prototype B2 · Unity 6 URP

[Construction and structural stability](docs/testing/UNITY_CONSTRUCTION.md) · [Будівництво та стійкість споруд](docs/testing/UNITY_CONSTRUCTION_UK.md)

Collect wood on the beach. Press **B** and follow the bearing to the plot. Right-click to choose a piece, **R** to rotate, left-click to place. Try a foundation, then a balcony on a neighbouring cell. Add a pillar beneath it to make the placement valid. Use **V** for the hammer, **X** to dismantle and **B** to put tools away.

## Prototype B3 · Unity 6 URP

[Death and recovery](docs/testing/UNITY_RECOVERY.md) · [Смерть і повернення речей](docs/testing/UNITY_RECOVERY_UK.md)

In free play, place a sleeping bag with **J** or a bed with **Shift+J** on clear, dry ground. Select the torch and hold **K** for **1.5 seconds** while swimming to test a death in water. Respawn with **1** on a random beach, **2** at the bag or **3** at the bed. Press **G** to find the marker. Aim and tap **E** to collect the floating pack, then dive for the torch. Each death has its own **30 active minutes** across 15-minute sessions.

## Prototype B4 · Unity 6 URP

[Automated workshop](docs/testing/UNITY_WORKSHOP.md) · [Автоматизована майстерня](docs/testing/UNITY_WORKSHOP_UK.md)

From the starting beach, face **135°** and walk about **3 m** towards the yellow press. Aim at it and tap **E** to start. Leave for five active minutes. The press should stop after filling the crate with two fittings, leaving enough charge for one more. Tap **E** to take one fitting and check **Tab** for the new item. The last batch takes a full minute.

## Test island · 1701

[Shared terrain](docs/testing/SHARED_TERRAIN.md) · [Спільний рельєф острова](docs/testing/SHARED_TERRAIN_UK.md) · [Asset register](tests/fixtures/engine-evaluation/asset_register.json)

[Replay and checkpoints](docs/testing/TRIAL_REPLAY.md) · [Відтворення маршруту й контрольні точки](docs/testing/TRIAL_REPLAY_UK.md)

Run `python3 tools/terrain_inspector.py` and open `output/island.html` for a bilingual, offline map. Explore the coast, ridge, harbour and home, inspect the surface under the pointer and scrub through the movement, camera turns and actions. This view uses the same two grids as the prototype decoders.

## Development

This is a public solo project. External contributions and Discussions are closed. See [project policy](CONTRIBUTING.md), [working agreement](AGENTS.md), [resource and verification plan](docs/testing/RESOURCE_PLAN.md) and [change history](CHANGELOG.md).

Run the current checks from the repository root with Git and Python 3.9 or newer. No engine installation or package downloads are needed.

```sh
python3 tools/check_spec.py
python3 tools/check_island.py
python3 tools/check_replay.py --trial sustained
python3 tools/check_replay.py --trial thermal
python3 tools/build_terrain.py
python3 -m unittest discover -s tests
```

Use `python3 tools/check_island.py --schedule sustained` or `--schedule thermal` to inspect expected scene times and workshop totals. The [shared workload](tests/fixtures/engine-evaluation/island.json) is a proposal. These commands run without an engine. Check the [disk and heat rules](docs/testing/ENGINE_EVALUATION_PROTOCOL.md#eval-02) before staging any native build.

## Rights

[MIT](LICENSE) covers original source code. [Content licensing](CONTENT_LICENSE.md) covers the documentation, artwork, brand and third-party material.
