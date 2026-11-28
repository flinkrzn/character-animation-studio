# Overview and installation

Character Animation Studio is a public-preview toolkit for preparing and animating humanoid characters inside Unity. Version **0.23.1** has been validated with **Unity 6000.6.9f1** on Windows. Support for earlier editor versions is not confirmed.

![Character Animation Studio](images/cover.svg)

## Install from GitHub

In **Window → Package Manager → + → Install package from Git URL**, enter:

```text
https://github.com/flinkrzn/character-animation-studio.git
```

This installs the default branch. For a reproducible setup, use a published release tag when one is available.

## Install from a downloaded archive

1. Download the repository and extract it outside your project's Assets folder.
2. Open **Window → Package Manager → + → Install package from disk**.
3. Select the extracted `package.json` and wait for dependency installation to finish.
4. In **Tools → Easy Character Animation**, choose the first menu item to open the workshop.
5. Select **English (US)** through the workshop's **Interface** menu if needed.

Keep the extracted folder in place after installation. Do not copy the sources directly into Assets: styles and translations are loaded through the UPM package identifier.

Dependencies are FBX Exporter **5.1.7** and Input System **1.20.1**. For runtime keyboard input, enable **Input System** or **Both** in Player Settings.

## Start with a character

Import a model and select it in the workshop. For a rigged character, configure Humanoid import and validate the Avatar. For an unrigged character, create a skeleton, place its joints, bind a mesh copy and finish fitting before previewing motion.

Import your own FBX/.anim clips through **Clip Library**, select body regions, edit keys and save the result. Generated files are written to `Assets/EasyCharacterAnimation` in your project. Keep backups. Automatic weights and retargeting may need manual cleanup, especially around shoulders, clothing and fingers.

## What is included

The toolkit provides an embedded 3D preview, timeline, clip import, skeleton fitting, IK/FK tools, weight editing, object attachments and basic physics and shooter-animation helpers. This is a preview of authoring tools, not a finished game.

Manny/Quinn models, Meshy characters, third-party animations, weapons, maps and textures are not included. Import your own permitted assets separately. Some optional shortcuts expect specific folders to have already been imported.

The toolkit source uses the MIT license. External assets retain their own terms.

[Quick start](Quickstart.md) · [Detailed manual](Manual.md) · [Roadmap](../ROADMAP.md) · [Main page](../README.md)
