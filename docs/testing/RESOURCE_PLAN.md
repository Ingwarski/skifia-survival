# Keeping development small and cool

[Product vision](../product/PRODUCT_IDEA_AND_GAME_VISION.md) · [Acceptance decisions](../decisions/04-governance.md)

For milestone 0.0, follow the [Engine Evaluation Protocol](ENGINE_EVALUATION_PROTOCOL.md) or [Протокол оцінювання рушіїв](ENGINE_EVALUATION_PROTOCOL_UK.md). Check [peak disk use](ENGINE_EVALUATION_PROTOCOL.md#eval-02) before downloading and apply the [stop rules](ENGINE_EVALUATION_PROTOCOL.md#eval-03) throughout testing.

## Where work runs

| Place | Run here | Keep out |
| --- | --- | --- |
| Standard GitHub-hosted runners | Specification, preflight and size tests, Godot movement and rendering checks, [Unity movement and reference checks](UNITY_LANDSCAPE.md), activated builds and package inspection. | Unapproved paid runners, private Drive credentials and native performance claims. |
| Physical M1 MacBook Air | Thin working copy, direct interaction, visual review, offline launch, save recovery and sustained performance of standalone builds. | Public CI jobs, simultaneous editor imports, unrelated builds during profiling and duplicate asset trees. |
| Private archive | Verified results, short clips, source masters and selected historic builds. | Required build inputs, runtime dependencies, signing secrets and irreplaceable single copies. |

Use standard public [Actions compute](https://docs.github.com/en/billing/concepts/product-billing/github-actions). Check [runner specifications](https://docs.github.com/en/actions/reference/runners/github-hosted-runners) before planning a build. The standard ARM Mac configuration lists 7 GB RAM and 14 GB SSD. A large editor, an import cache and a full package may exceed that together. Prove each engine can build within the runner's actual free space and license conditions. Keep Codespaces, paid runners and billable storage out of the default workflow. Routine pushes retain no build artifacts or caches. For an owner-requested [prototype build](GODOT_LANDSCAPE.md), a public certificate enables one day of encrypted artifact retention. Verify private archival before retiring intermediate copies.

## Storage before speed

1. Measure available space on the destination volume. Separately estimate the download, staged app, mandatory external assets, rollback copy if additional, migration backups and working headroom. Include overlapping lifetimes. If it will not fit, skip the download. Keep the existing build and saves.
2. Prefer a standalone, Apple Silicon build. Test one candidate at a time. Acquire an editor locally only for work that requires it. Keep imports, screen recordings and generated builds out of Git.
3. Measure a complete, unpacked payload in staging before distributing or installing it. Run `python3 tools/size_budget.py "/staging/Скіфія.app"` and append each separate required runtime path once. The tool counts logical file bytes and internal link lengths, rejects external links and overlapping inputs, and fails above **10,000,000,000 bytes**. Hard-linked files count per path. This is a conservative content check. Also record actual on-disk use and verify the build can launch offline without fetching missing content.
4. Keep saves, caches, installer archives and rollback copies in separate storage accounting. Prefer a short evidence clip plus metrics over continuous high-resolution recording. Verify the remote file, its size and checksum before retiring a task-owned temporary copy. Preserve original assets and active acceptance evidence.

## Heat and performance

Begin with a short capped smoke test. Stop if the system reports critical thermal pressure. Under serious pressure end a timed trial immediately and suspend or reduce the workload while exiting. Use the [Metal HUD](https://developer.apple.com/documentation/xcode/understanding-metal-performance-hud-metrics) for frame timing and memory. Record [thermal state changes](https://developer.apple.com/documentation/foundation/processinfo/thermalstatedidchangenotification) separately. Check [memory pressure and swap](https://support.apple.com/guide/activity-monitor/view-memory-usage-actmntr1004/mac). Follow [Apple's thermal guidance](https://developer.apple.com/documentation/foundation/processinfo/thermalstate-swift.enum/serious).

For acceptance, test the intended preset with identical route, seed, camera motion, time of day, weather and NPC load. Record the power source, actual resolution, caps, build identifier, first and final ten minutes, frame-time distribution, 1% lows, peak memory and changes in thermal state. Count any intervention during the run. A 30 FPS comfort test cannot pass the ordinary exploration target.

Run native prototypes for 60 minutes, a dedicated thermal session for 90 minutes and extended play for three hours at major milestones. Use an isolated save for automated endurance checks. An eight-hour endurance test needs a resumable setup if spread across hosted jobs. Segmented checks cannot demonstrate eight uninterrupted hours.

## Reporting

Label records as specification check, synthetic test, hosted build, native playtest or owner approval. Attach the tested revision, environment, procedure, measured result, failures and remaining gaps. Keep raw evidence private. Publish the smallest reproducible summary that supports the decision.
