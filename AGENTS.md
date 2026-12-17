# Скіфія · Working agreement

Read the [product vision](docs/product/PRODUCT_IDEA_AND_GAME_VISION.md), [decision register](docs/decisions/README.md) and [Game Design Document](docs/game-design/GDD.md) before changing scope. Maintain the English and Ukrainian editions together.

## Project method

Use plain versioned specifications tailored to game development. Do not install or invoke the SDD skillset in this repository.

1. Identify the decision, player outcome and failure cases. Capture the initial world state, inputs, clock, persistence and expected observable result.
2. Describe the simulation when active, distant, paused and restored. For 3D assets, record provenance, redistribution rights, scale, collision, levels of detail and resource costs.
3. Implement a bounded change. Keep a stable save path and exercise migrations on disposable data.
4. Run affected automated tests, then relevant native checks on the target Mac. Retain evidence tied to the revision, configuration and seed. Reuse earlier evidence only when its inputs and dependencies still match.
5. Report what ran, what failed and what remains unverified. Do not infer gameplay acceptance from documentation checks, test doubles, footage or hosted builds.

The owner controls gameplay, visual approval, engine selection, scope, external spending and release distribution. Do not silently remove approved features. Follow the owner's live account and usage instructions. Keep account details and private spending decisions out of the repository.

## Working safely

- Solo project. Do not invite outside developers or enable Discussions. Keep build inputs accessible without private storage. Never put private archive links, credentials, player saves or raw captures into Git.
- Use as much parallelism as available resources permit for independent tasks. Use separate write ownership. Offload eligible jobs to free standard GitHub-hosted runners. Avoid concurrent local engine imports, builds and benchmarks.
- See the [resource plan](docs/testing/RESOURCE_PLAN.md) for storage checks, thermal response and private evidence handling. Preserve the player's data and original assets.
- Use `develop` for integration and `feature/*`, `experiment/*`, `fix/*` or `release/*` for scoped work. Keep `main` stable. Prototype A has separate disposable Godot and Unity landscape trials. Keep both isolated from production saves.
- Release publication and installation are separate from a source push. Keep user-facing builds offline and independent of development tools.
