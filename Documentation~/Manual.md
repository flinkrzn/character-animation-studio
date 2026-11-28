# Character Animation Studio manual

This manual covers public preview 0.23.1. Internal game scenes, third-party characters and external animation libraries are not included.

## Open the workshop and select a model

Install the package through Package Manager. From **Tools → Easy Character Animation**, choose the first menu item to open the workshop. The top-level Unity menu currently retains its original labels; select **English (US)** from the workshop's **Interface** menu for the English workspace.

Import your own model into Assets and select it in the workshop. Start with a correctly scaled humanoid in a T-pose or A-pose. For an existing rig, check the Humanoid import setting and validate its Avatar.

Work on a copy and save the scene. Generated assets are stored in `Assets/EasyCharacterAnimation` in your project. Importing a source FBX, editing a scene instance and saving a prefab are separate operations.

## Fit a skeleton

Open **01 Fit Skeleton**. For an unrigged model, start with **Rig Builder** or **Bind Model**. Select the source mesh and skeleton. You can view the skeleton alone or overlaid on the mesh. The tool can generate a Unity-style template. Workflows using the native Manny skeleton require a compatible reference that you import yourself; the model and clips are not included.

Use the fixed-mesh fitting mode to change the reference joint positions. This mode also starts when you first edit a joint. Bind-matrix compensation keeps the surface in place while the skeleton is adjusted. This is different from editing an animated pose.

Move or rotate joints. **Ctrl-click** adds bones to the selection. Choose mirrored or independent editing for the two sides. The child-joint preservation option lets you adjust one joint while keeping its children in place, or move the whole branch. Use world, bone or screen axes. Hold **Shift** for finer adjustments.

Applying the new joints updates the binding and Humanoid Avatar. Canceling the fitting session restores the previous binding and joint positions. The Animator remains paused until fitting is complete. Apply or cancel fitting before playing a clip.

After applying changes, test the shoulders, pelvis, knees, hands and feet in several poses. Changes to proportions or the reference pose may require further Avatar or weight adjustments.

## Bind a mesh and edit weights

Mesh binding can preserve existing weights or calculate new ones. Weight transfer uses Humanoid roles and bone names. New weights are calculated from nearby skeletal chains and smoothed using surface connectivity.

You can adjust transitions, smoothing and the limit of one, two or four influences per vertex. The output supports up to four influences. Weights for additional bones without an exact match may be assigned to a matching parent.

**03 Weights & Deformation** includes manual tools, smoothing on a copy and weight diagnostics. Checks cover missing weights, invalid indices, nonnumeric values and influence totals. Automatic binding does not guarantee good shoulder or clothing deformation; manual correction may be necessary.

Smoothing a copy of an existing mesh preserves blend shapes. Creating a newly bound character from a snapshot of a skinned mesh does not transfer facial blend shapes.

## Import animation

In **06 Clip Library**, open the folder/clip importer. Select your folder in the Project window and scan it. The importer collects clips from FBX files, .anim files and Animator Controllers, removes duplicates and reports incompatible clips.

Choose a body region, playback speed and loop setting for each entry. Adding and applying the selection creates a separate controller. You can remove external clip events so that they do not call missing demonstration scripts.

A Humanoid clip requires a valid Humanoid Avatar. A Generic clip requires matching object paths and a compatible reference pose. Legacy clips are not supported. Animation for an individual weapon component is not automatically compatible with the character's body rig.

Import Asset Store packs and other external collections yourself under their respective terms. Optional shortcuts to known asset folders work only when those folders exist in your project.

## Edit clips and timeline keys

Select a clip and open it for bone and key editing. The editor creates a draft. Scrub the clip, select bones and change the pose in the embedded 3D preview or Scene view.

Auto-key records the selected bones after a drag. You can disable it and record explicitly. For Humanoid animation, rotate joints, move the pelvis and use IK for hands and feet; avoid stretching limb segments. Generic animation permits local movement of selected nodes.

The **⋯** menu on a track can delete keys for that body region at the current frame or across the entire track. The main deletion menu operates on all body regions. Save draft changes to a Take or animation clip.

Saving as a new action creates an independent action. Replacing an action updates that action and its controller. Editing an FBX clip produces a separate .anim file. Overwriting an existing editable .anim requires an explicit choice and creates a backup. Save the result and the scene, rather than relying on the temporary preview pose.

## Use IK and attach objects

IK targets move hands and feet through their joint chains. Bend directions, limits and contacts must be configured for the character's proportions. The basic IK/FK and constraint tools do not replace a complete locomotion system or balance solver.

Attach objects through sockets with local position and rotation offsets. A two-handed grip requires the correct primary hand, a secondary IK target and a compatible rig. Check weapon placement across several clips. Live profiles can reuse pose offsets; saving a profile is separate from making temporary Play Mode changes.

## Physics and shooter helpers

The package contains basic ragdoll tools, secondary motion, controls for existing corrective shapes, procedural aiming, recoil, breathing, weapon sway and reload events. These are configurable components, not a finished FPS controller, sound library or animation pack. Getting up from ragdoll requires a suitable clip. A complete soft-tissue simulator is not included.

## Preview and input

The embedded 3D preview and Scene view display the character being edited. Select bones and use the manipulation handles in the preview.

| Input | Action |
| --- | --- |
| Ctrl-click | Add bones to the selection |
| Right mouse button + WASD | Fly the preview camera |
| Q / E | Move the camera down / up |
| Shift | Move faster while flying; make finer adjustments when editing joints |
| F | Frame the character |

Bone editing and camera flight use different input modes. In-place playback keeps the character within the preview; it does not create gameplay locomotion. Check root motion in your own character controller.

For runtime keyboard triggers, configure the relevant component and enable **Input System** or **Both** in Player Settings. A working editor preview does not mean that a gameplay controller has been configured.

## Export and limitations

Export prefabs together with their generated assets. FBX Exporter is installed as a package dependency. Unity components, procedural effects and gameplay logic do not automatically become part of an FBX file.

Validation covers Unity 6000.6.9f1 on Windows. Support for arbitrary creatures, automatic recognition of every model, production-ready Motion Matching, complete environment interactions or networking is not claimed. The roadmap contains proposals, not a list of guaranteed features.

If the body collapses or twists after fitting, stop overwriting the source asset. Return to a working copy and check the bind pose, Avatar, scale, bone mapping and weights. When reporting a problem, include the Unity version, reproduction steps and a minimal model that you are permitted to redistribute.

[Quick start](Quickstart.md) · [Validation scope](Validation.md) · [Main page](../README.md)
