# Decisions 166–204 · Project rules and acceptance

These decisions describe the intended product and its release criteria. Each row includes the latest amendments to that decision.

## Identity and specifications

| ID | Decision |
| --- | --- |
| Q166 | Use **Скіфія** in both languages, `Скіфія.app` for the Mac application, `Skifia` in technical identifiers and `skifia-survival` for the repository. |
| Q167 | Present several original Ukrainian trident designs for approval, including an industrial steel treatment, a monochrome mark and a simplified application icon. |
| Q168 | A fictional Russian occupation force controls restricted industrial and research facilities. Give the faction its own insignia, uniforms, hierarchy and history. |
| Q169 | Use specification-driven development tailored to gameplay, simulation, 3D assets, performance and verification in the native application. Keep the process independent of the SDD skillset. |
| Q170 | Maintain a Game Design Document as the authoritative reference for mechanics, content, progression, presentation and balancing. Link to it from related specifications. |
| Q171 | Keep a numbered decision register. Record changes in version history and apply the latest approved rule wherever earlier decisions overlap. |

## Development and delivery

| ID | Decision |
| --- | --- |
| Q172 | Maintain a public GitHub repository and a local working copy. Development is solo. |
| Q173 | Keep stable releases on `main`, integrate on `develop` and isolate work on `feature/*`, `experiment/*`, `fix/*` and `release/*` branches. |
| Q174 | Track code and specifications in Git. Use Git LFS selectively, keep active assets local, archive inactive material privately on Google Drive and exclude engine caches. |
| Q175 | Codex handles technical research, implementation, integration, verification, packaging and documentation. The owner directs the product and evaluates gameplay. |
| Q176 | Run as many independent agent tasks in parallel as the Mac can support. Assign separate responsibilities and check integration. |
| Q177 | Delegate routine engineering decisions. Reserve gameplay changes, scope cuts, visual direction, engine choice, spending and public game distribution for the owner. |
| Q178 | Archive milestone evidence privately on Google Drive. Include native gameplay captures, test and performance results, known defects, release notes and unverified items. |
| Q179 | Monitor storage, avoid duplicate libraries, preserve original assets and current evidence, and obtain approval before destructive cleanup of valuable data. |
| Q180 | Run relevant regressions after significant changes and wider suites at integration and release. Reuse evidence only while the tested behavior and dependencies remain unchanged. |
| Q181 | Install a standalone macOS application in Applications. Gameplay must work independently of the development checkout. |
| Q182 | Preserve saves, settings and progress across updates. Retain a recoverable previous application until the replacement passes verification. |
| Q183 | Require no account, internet activation, cloud service, online AI or mandatory updates. Exclude external telemetry, analytics, ads and in-game purchases. |
| Q184 | Generate a local dashboard from development records. Separate implemented features from verified ones and show defects, build availability and benchmark results. |
| Q185 | Default to zero external costs. The owner controls the project budget. |

## Public repository and private evidence

| ID | Decision |
| --- | --- |
| Q186 | The final title is **Скіфія**, with no subtitle. Retain the trident. |
| Q187 | Release original source code under the MIT license. Preserve the required notices. |
| Q188 | Use CC BY 4.0 for original documentation and general-purpose art. Reserve branding and logo rights, respect third-party licenses and track asset permissions in a machine-readable register. |
| Q189 | Use GitHub Issues, Projects, milestones, documentation, release notes, changelogs, branch rules and automated checks for owner-managed work. Enable applicable security checks and keep Discussions disabled. |
| Q190 | Offload eligible tests, validation and builds to free standard GitHub-hosted runners. Reserve gameplay, visual and thermal acceptance for the physical M1 MacBook. Keep public workflows off the personal Mac. |
| Q191 | Accept no outside pull requests or external development participation. Public access to the source does not confer a project role. |
| Q192 | Keep reproducible build inputs accessible through the public project. Publish sanitized test summaries and store raw evidence, asset masters and historical builds in a private Drive archive. |
| Q193 | Automate archival of completed evidence. Verify the upload and file integrity before removing eligible temporary copies. Keep originals, active work and explicitly retained files. |

## Gameplay clarifications

| ID | Decision |
| --- | --- |
| Q194 | Choose Survival, Custom or Creative when creating the single world. Changing modes requires a confirmed reset. Isolate developer tests in disposable copies. |
| Q195 | On death, only the held item drops separately. In water, the recovery backpack floats and the held item sinks to the bottom. Keep both reachable for 30 active minutes by default, preserve remaining time across saves and time each death independently. |
| Q196 | Freeze gameplay during photography. Limit Survival camera movement to prevent scouting or revealing hidden contents. Allow unrestricted photography in Creative. |
| Q197 | Validate each seed against the available progression routes. Every required item must be obtainable before the first step that depends on it. |
| Q198 | Hostile guards, security and research personnel belong to the occupation faction. Keep neutral traders, civilians and settlement security distinct. |

## Evaluation and product approval

| ID | Decision |
| --- | --- |
| Q199 | Compare Godot and Unity with matched assets, routes and workloads. Test landscape and movement first, then interactive systems, then sustained performance. Present blocking evidence before dropping a candidate. |
| Q200 | Target 60 FPS in ordinary and dense scenes, 50 in industrial areas and 45 under exceptional load. The respective minimums are 50, 45, 40 and 30 FPS. Require an installed size of **≤10 GB**. Prefer ≤8 GB memory. Evaluate frame pacing and thermal trends over at least 60 minutes for prototypes, aiming for three hours of stable play. |
| Q201 | Adapt concurrency to available memory, storage and heat. Serialize heavy imports and builds under pressure, isolate native benchmarks and prevent overlapping edits. |
| Q202 | Maintain versioned product, design, technical and test specifications alongside separate prototypes, game sources, assets, tests, tools and GitHub configuration. |
| Q203 | Begin with the Product Idea and Game Vision. Follow with the decision register, Game Design Document, technical evaluation plan and development roadmap. |
| Q204 | Build an offline, first-person Ukrainian survival sandbox for Apple Silicon. One player progresses from a beach landing to a self-sufficient home on a persistent island with wildlife and location-based NPCs. Exclude multiplayer and simulated rival players. |
