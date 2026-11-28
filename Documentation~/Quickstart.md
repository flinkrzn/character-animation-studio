# Quick start

Screenshots show the actual plugin in English (US), using a procedural demonstration character. Change the workspace language through the **Interface** menu. The top-level Unity Tools menu currently retains its original labels.

## 1. Install and open

Install the Git URL from the [README](../README.md), or select `package.json` through Package Manager's **Install package from disk** option. In **Tools → Easy Character Animation**, choose the first menu item to open the workshop.

![Main workshop](images/workshop.png)

Select your model in the workshop. The built-in articulated demonstration character lets you try basic motion workflows; it is not a production character mesh.

## 2. Prepare a rig

For an existing rig, configure the model as Humanoid and validate its Avatar. For an unrigged humanoid, create a skeleton and fit its joints in a T-pose or A-pose.

![Skeleton fitting](images/skeleton-fitting.png)

In **Fit Skeleton**, use fixed-mesh fitting mode to adjust reference joints without moving the surface. **Ctrl-click** adds bones to the selection. Disable mirroring to edit each side independently. Apply or cancel fitting before playing an animation. Test shoulder, hip and knee weights on a copy of the model.

## 3. Add motion

Open the folder/clip importer in **Clip Library**, select a Project folder and scan it. Humanoid clips require a valid Humanoid Avatar. Generic clips require matching bone paths. Legacy clips are not supported. Remove external clip events during import if the scripts they call are absent from your project.

## 4. Refine the animation

![Timeline](images/timeline.png)

Scrub or play a clip, select a body region and adjust bones. Use IK for hands and feet. Auto-key records edits after a drag when enabled.

The **⋯** menu on a track deletes keys for the selected body region. The main deletion menu can operate on all regions. Previewing does not automatically save your changes: save the Take or animation clip.

## 5. Save and reuse

Save a new action to create an independent variant, or explicitly replace an existing action. FBX clips are edited through separate .anim assets. Save generated assets and the scene. Temporary Play Mode changes are not automatically permanent.

For held objects, configure a socket, grip and IK targets. Live profiles can reuse offsets across actions, but each clip still needs a visual check.

## Troubleshooting

| Symptom | What to check |
| --- | --- |
| A Humanoid clip cannot play | Avatar validity and the Humanoid import setting |
| A Generic clip has no effect | Matching object paths and reference poses |
| The body collapses after fitting | Finish or cancel fitting; check the bind pose, scale, Avatar and weights |
| Runtime keys do not trigger | Input System/Both and component bindings |
| Styles or translations are missing | Install through UPM with the original package identifier |
| A Manny shortcut cannot find assets | Supply your own compatible reference; it is not bundled |

[Detailed manual](Manual.md) · [Validation scope](Validation.md) · [Main page](../README.md)
