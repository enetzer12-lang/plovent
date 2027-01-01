---
title: How the Unity project is set up
summary: Non-obvious facts about the URP template, packages and the Bootstrap scene.
tags: [unity, urp, packages, gotchas]
status: current
updated: 2027-01-01
paths: [ProjectSettings/, Packages/manifest.json, Assets/_Project/Settings/, Assets/_Project/Scenes/Bootstrap.unity]
---

# How the Unity project is set up

- **Origin.** Created from Unity's Universal 3D template with Unity 6000.7.1f1, without Unity Cloud. The sample scene, tutorial files and mobile quality level were removed.
- **URP is set as the default render pipeline.** The template sets it only on each quality level and leaves the default empty, so a new quality level would silently use the old renderer. An EditMode test guards this.
- **Packages.** Unity Version Control (`collab-proxy`) was removed because we use Git. Test Framework and the Pipeline package were added, and for multiplayer Unity Netcode and the Linux build packages. Netcode's settings are in `Assets/NetcodeConfig.asset`.
- **Input.** `Assets/_Project/Settings/InputSystem_Actions.inputactions` holds the template's example actions and is registered as the project-wide asset. The grapple prototype uses `Move`, `Look` and `Jump`, and added `GrappleLeft`, `GrappleRight` and `Respawn`. `Attack` strikes, and moved from the left mouse button to `F`, because `GrappleLeft` uses that button. `Fire` shoots darts with `Q`.
- **Window mode.** Unity remembers the last window mode per computer, so a smoke test or autoplay run in a small window also made the next normal start small. `DisplayMode` therefore starts every build fullscreen, unless the command line contains `-screen-fullscreen`. F11 switches to a window and back.
- **Bootstrap scene.** It holds a camera, a light and `Bootstrapper`, which opens the second scene of the build and then logs a ready message. With the `-smokeTest` argument it then quits, which is how `dev.py build` tests a package. `tools/devlib/build.py` contains the same text, and a test keeps the two equal.
- **Names.** Code uses `Game.*`, so renaming the game only affects the product and company name in Player Settings, the repository name, and a few docs.
