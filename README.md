<p align="center"><img src="Documentation~/images/cover.svg" alt="Character Animation Studio — rig, pose and animate inside Unity" width="100%"></p>

<p align="center"><b>Your character. Your animation. One Unity workspace.</b><br>Unity 6 · MIT · Public preview 0.23.1</p>

[Quick start](Documentation~/Quickstart.md) · [Overview](Documentation~/Overview.md) · [Manual](Documentation~/Manual.md) · [Roadmap](ROADMAP.md)

Character Animation Studio brings skeleton fitting, IK posing, clip corrections and skin-weight tools into the Unity Editor. Import your humanoid, adjust the rig, preview a motion and refine individual body regions in one workspace.

**Free and open source.** An experimental authoring toolkit, not a complete shooter or animation asset pack. Validated with **Unity 6000.6.9f1** on Windows.

## See the tools

### A character workspace inside Unity

![Actual character workshop with a procedural demonstration character](Documentation~/images/workshop.png)

Select a model, see its bones and work in the embedded 3D view. Screenshots show the actual plugin; no third-party character assets are bundled.

### Fit the skeleton to your model

![Skeleton fitting workspace](Documentation~/images/skeleton-fitting.png)

Place joints independently or with mirroring and bind a copy of the mesh. Fitting mode compensates bind matrices to hold the surface still while you adjust the reference skeleton.

### Refine clips by body region

![Animation authoring workspace and timeline](Documentation~/images/timeline.png)

Preview clips, adjust bone keys and delete keys by body-region track. Use IK and attachment sockets for poses around held objects.

## What you can do

| Workflow | Tools |
| --- | --- |
| Rig | Skeleton profiles, fingers/twist bones, manual fitting, anatomical landmarks |
| Pose | IK/FK, joint limits, contacts, multi-bone selection and coordinate spaces |
| Animate | Embedded preview, timeline, clip corrections, FBX/.anim import and body-region tracks |
| Bind | Skin weights, smoothing and diagnostics |
| Attach | Sockets, two-hand weapon IK, reusable live pose offsets |
| Prototype | Basic ragdoll, secondary motion and shooter-animation helpers |
| Export | Animation assets, prefabs and FBX |

Automatic weights and retargeting may need manual cleanup. Compatible skeletons, a valid Avatar and a good reference pose still matter. Physics/shooter helpers are building blocks. Roadmap entries are future ideas, not shipped features.

## Install

In **Window → Package Manager → + → Install package from Git URL**, paste:

```text
https://github.com/flinkrzn/character-animation-studio.git
```

This follows the default branch. Use a release tag for a pinned installation when one is published.

Alternatively, download **Code → Download ZIP**, extract outside Assets, and select its `package.json` using **Install package from disk**. Keep that folder in place. Do not copy the source into Assets: styles and translations use the UPM package identifier.

Dependencies: FBX Exporter **5.1.7**, Input System **1.20.1**. For runtime keyboard bindings, enable Input System or Both in Player Settings.

## Five steps to your first motion

1. In **Tools → Easy Character Animation**, choose the first menu item to open the workshop. Select **English (US)** through its **Interface** menu if needed. The top-level Unity menu currently retains its original labels.
2. Import your model. Validate its Humanoid Avatar, or create and fit a skeleton.
3. Bind a copy and check shoulder, hip and knee deformation.
4. Open the folder/clip importer in **Clip Library** and scan your own FBX/.anim files.
5. Preview, choose body regions, edit keys and save the action and scene.

[Read the illustrated quick start →](Documentation~/Quickstart.md)

Generated assets are written to `Assets/EasyCharacterAnimation` in your project. Keep working copies under version control.

## Included and optional

The repository includes toolkit source, shaders, styles, translations and documentation. **No game scenes, Manny/Quinn, Meshy models, weapons, audio, textures or external animation packs are included.** Optional integration shortcuts require your own imported reference assets. Other rigging tools work without Manny.

## Project status

Clean-project compilation and smoke checks passed: UPM resources, generated Humanoid Avatar, procedural walk curves and controller export. Full regression coverage of all workflows, earlier Unity versions and other operating systems is not claimed. See [validation](Documentation~/Validation.md).

[Report a bug](https://github.com/flinkrzn/character-animation-studio/issues) with your Unity version and reproduction steps. Share only assets you may redistribute. [Contributions welcome](CONTRIBUTING.md).

## License

[MIT](LICENSE) for toolkit source. Imported third-party assets retain their own terms; see [asset boundaries](THIRD_PARTY_NOTICES.md).
