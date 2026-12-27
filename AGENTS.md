# Ron-nRun development

- At the start of a task, read [development memory](docs/development-memory.md). Confirm the checkout and working tree with Git. Follow the source and serialized assets when they differ from historical notes.
- Start gameplay investigation in `Assets/Scenes/MainLevel.unity`, the enabled build scene. Keep the project's recorded Unity version and existing pipelines unless the task calls for changing them.
- Preserve Unity `.meta` files and serialized references when moving or renaming assets. The directory spelling `Assets/Scritps` and names such as `GameState.Contnue` appear in the existing project.
- Use the relevant game-development or Unity skill when available. The project memory includes upstream references and is usable in a fresh checkout without locally installed skills.
- At the end of a substantive development task, update the affected current-state notes and add a short handoff entry in the memory with the change, rationale, verification and outstanding work. Record any newly agreed product decisions there. Keep user preferences that matter to the project in this repo.
- Record the actual verification level. Keep credentials, signing files, local saves, transient logs and private conversation details out of the memory.
