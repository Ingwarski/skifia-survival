# Design decisions

[Product Idea and Game Vision](../product/PRODUCT_IDEA_AND_GAME_VISION.md) · [Ідея та бачення гри](../product/VISION_UK.md)

[Game Design Document](../game-design/GDD.md) · [Дизайн-документ гри](../game-design/GDD_UK.md)

These are the approved requirements at the start of the project. A decision number identifies a design commitment, including exclusions and later corrections. It says nothing about how much of the game has been built.

| Decisions | Scope |
| --- | --- |
| [001–050](01-survival.md) | Survival, recovery, building, research, locations and NPCs |
| [051–113](02-systems.md) | Transport, agriculture, automation, character, graphics, audio, controls and saves |
| [114–165](03-release.md) | Engine trials, resource targets, release scope, testing and identity |
| [166–204](04-governance.md) | Product ownership, distribution, final rule changes and acceptance |

## How changes were applied

- Q018, Q023–025 and Q195 form a single death rule. The floating backpack and the separate item on the bottom have independent collection states. Each death has its own saved deadline.
- Q021, Q105, Q125 and Q194 allow one active world. The recovery copies are backups. Starting a new world replaces the active one after confirmation.
- Q090 and Q127 describe the early performance goals. Q200 sets the acceptance figures, including the final **10 GB** installed limit.
- Q161 and Q198 define hostility by faction. Q162, Q166 and Q186 establish **Скіфія** as the full title.
- Q172 and Q189–193 specify public development by one owner. Build inputs are public and the evidence archive is private.

Keep these identifiers stable. For a change, amend the affected decision and connected specifications in the same commit. Record why the acceptance test changes. Keep superseded rules in Git history.
