# Character Animation Studio roadmap

Current public preview: **0.23.1**.

This is a catalog of development proposals, not a list of completed features or a release schedule. It preserves 22 areas and 132 proposal identifiers, **F001–F132**. Some proposals already have basic implementations; the items below describe the broader workflows and professional extensions under consideration.

The existing toolkit includes an editor workspace, skeleton fitting, basic IK/FK, weight tools, timeline editing, external clip import, attachments, basic ragdoll tools and procedural shooter-animation helpers. Check the [README](README.md), [manual](Documentation~/Manual.md) and [validation scope](Documentation~/Validation.md) for current capabilities and limitations.

Earlier internal milestones introduced parameterized skeletons, fingers and twist bones, X-axis mirroring, local axes, anatomical landmarks and profiles; IK/FK, limb and pelvis targets, limits, contacts and key recording; basic physics and shooter helpers; and a reorganized editor with grouped tools, search and resizable panels. These foundations do not imply that every extension below is complete.

The goal is an approachable character preparation and animation workspace inside Unity. Advanced controls should be introduced progressively so that beginners can complete a useful workflow without learning every tool first.

## 1. Workspace and interface

- **F001** — A guided Model → Rig → Weights → Animation → Validation → Character workflow, with checks at each step.
- **F002** — Four synchronized views: front, side, top and perspective, with dedicated workspace layouts.
- **F003** — X-ray, wireframe, transparent-body, clothing visibility and body-region isolation modes.
- **F004** — Joint handles with large targets and snapping to surfaces, a grid or a chosen plane.
- **F005** — Short built-in tutorials, actionable error explanations and navigation to a problematic joint.
- **F006** — Before/after comparisons, local rig/pose/weight history and restoration of saved states.

## 2. Imported model preparation

- **F007** — A wizard for normalizing axes, units, scale, negative transforms and ground placement.
- **F008** — T-pose/A-pose suitability checks and interactive reference-pose correction.
- **F009** — Deformation-oriented mesh diagnostics: gaps, duplicates, unwanted intersections and overly dense regions.
- **F010** — A lightweight proxy for fitting complex characters, with results transferred to the original model.
- **F011** — Treat multiple body parts, clothing meshes and accessories as one character.
- **F012** — Preserve and transfer blend shapes during rebinding instead of losing them.

## 3. Professional skeleton tools

- **F013** — A parameterized Humanoid skeleton with configurable spine joints, extra chest bones and complete fingers.
- **F014** — Twist bones for upper arms, forearms, thighs and lower legs to reduce skin twisting.
- **F015** — Mirrored bone placement, renaming and editing with a configurable symmetry axis.
- **F016** — Local-axis and bone-roll controls with visual bend-direction checks.
- **F017** — Fitting from anatomical landmarks marked on the model: pelvis, shoulders, elbows, knees, hands and feet.
- **F018** — Reusable modular templates and mapping profiles for Unity Humanoid, Mixamo, UE Manny/Quinn and custom rigs.

## 4. Skinning and manual weights

- **F019** — Brushes for adding, subtracting, smoothing, blurring, replacing and averaging influences.
- **F020** — Mirrored strokes, weight symmetrization and correction for imperfect mesh symmetry.
- **F021** — Bone locking, vertex masks, visible-surface editing and selection through geometry.
- **F022** — A numeric vertex-influence table, weak-weight filtering, normalization and influence limits.
- **F023** — Geodesic, voxel, heat-based and other initial binding methods beyond distance to bones.
- **F024** — Weight transfer between bodies, clothing, LOD meshes and similar characters, plus diagnostic poses.

## 5. Posing and IK

- **F025** — Two-bone IK for positioning a hand or foot without rotating every joint separately.
- **F026** — IK/FK switching without a pose jump and baking the result into standard keys.
- **F027** — Full-body IK coordinating the pelvis, spine, arms and legs as targets move.
- **F028** — Joint limits, elbow/knee pole targets and safeguards against unnatural bending.
- **F029** — Look-at, aim, parent, position and rotation constraints with animated influence weights.
- **F030** — Pinned contacts: hold a hand on a table or a foot on the ground, with world/character/object spaces.

## 6. Keyframe editing

- **F031** — Bone and property tracks with selection, dragging, copying and deletion of key groups.
- **F032** — A curve editor with tangents, easing, holds and interpolation controls.
- **F033** — Auto-key, changed-property filtering and recording restricted to selected joints.
- **F034** — A pose library for saving, blending, mirroring and transferring poses between characters.
- **F035** — Joint trajectories, previous-pose silhouettes, motion trails and onion-skin previews.
- **F036** — Video/audio references in the timeline, time controls and adjustable loop ranges.

## 7. Clip sequencing and animation layers

- **F037** — Block-based clip sequencing: trimming, moving, reversing, looping and speed changes.
- **F038** — Smooth transitions with editable blend regions and phase synchronization.
- **F039** — Additive layers for breathing, recoil, aiming and small corrections.
- **F040** — Body-mask stacks with priorities, weight curves and conflict visualization.
- **F041** — Nondestructive correction layers over imported animation.
- **F042** — Loop creation, drift removal, seam smoothing and redundant-key reduction.

## 8. Retargeting and compatibility

- **F043** — Interactive retargeting with source and target characters shown side by side.
- **F044** — Chain profiles and saved T-poses/A-poses for models with different proportions.
- **F045** — Arm/leg length adaptation while preserving hand and foot contacts.
- **F046** — Retarget fingers, facial motion and extra bones when corresponding data is available.
- **F047** — Batch library processing with incompatibility reports and previews.
- **F048** — In-place/root-motion conversion, trajectory correction and independent orientation checks.

## 9. Character locomotion

- **F049** — Ready-to-configure walking, running, sprinting, crouching, crawling and backward movement systems.
- **F050** — Movement in any direction: strafing, turns in place, starts, stops and direction changes.
- **F051** — Foot IK, planted-foot locking, pelvis adjustment and steps on stairs or slopes.
- **F052** — Stride and orientation warping to adapt steps and body direction to movement.
- **F053** — Motion Matching: choose suitable poses from a motion database using trajectory and current state.
- **F054** — Transition smoothing and inertial blending during abrupt action changes.

## 10. Shooter animation

- **F055** — Linked first-person and third-person variants, visible player bodies and separate viewmodel arms.
- **F056** — Aiming, aim offsets, independent gaze, head/chest turning and cover leaning.
- **F057** — Procedural recoil, sway, breathing and weapon bob with adjustable strength.
- **F058** — A visual reload editor for magazines, bolts, cartridges, grip changes and synchronization events.
- **F059** — Weapon switching, equipping, holstering, slings, grenade throws and melee actions.
- **F060** — Pose libraries for weapon classes, character proportions and weapon attachments.

## 11. Hands, fingers and held objects

- **F061** — Grip presets, independent finger control and gesture blending.
- **F062** — Fit fingers to an object's surface, then refine them manually.
- **F063** — Switch an object between hands, pass it to another character and support two-handed holding.
- **F064** — Animated sockets and attachment switching without position jumps.
- **F065** — Per-object grip settings for weapons, magazines, tools and other items.
- **F066** — Detect hands or held objects intersecting the body, with highlights and correction targets.

## 12. Environment interaction

- **F067** — Motion Warping to fit part of an action to a door, ledge or other target.
- **F068** — Ladders, climbing, vaulting, pull-ups and controlled descents.
- **F069** — Opening doors, pressing buttons, operating levers and using tools.
- **F070** — Sitting on chairs, entering/exiting vehicles and attaching to moving platforms.
- **F071** — Picking up, carrying and placing objects while preserving hand contacts.
- **F072** — Synchronized interactions between characters, such as handshakes, supporting an injured person and carrying together.

## 13. Physics and secondary motion

- **F073** — A ragdoll editor with joint limits and visual diagnostics.
- **F074** — Blend animation and physical reactions by body region.
- **F075** — Hit reactions that account for impact direction and strength.
- **F076** — Falling, entering ragdoll and returning to animation through a get-up sequence.
- **F077** — Secondary motion for hair, straps, backpacks, tails, ears and clothing details.
- **F078** — Active ragdoll, balance and physically controlled movement as a separate advanced module.

## 14. Facial animation and speech

- **F079** — A facial editor with muscle groups/FACS, emotion presets and expression blending.
- **F080** — Support for facial bones, blend shapes and combinations of both.
- **F081** — Lip synchronization from audio/text: phonemes, visemes, jaw and tongue motion.
- **F082** — Gaze, blinking, eye movement and subtle head motion.
- **F083** — Save and retarget expressions between different facial rigs.
- **F084** — Procedural emotions, dialogue reactions and coordination between facial and body motion.

## 15. Motion capture

- **F085** — Body capture from a webcam or phone with user calibration.
- **F086** — Motion extraction from recorded video with camera and scale controls.
- **F087** — Separate hand and facial capture, with recordings aligned in time.
- **F088** — Receive data from VR controllers, trackers, IMUs and motion-capture systems through suitable SDKs/protocols.
- **F089** — Jitter cleanup, gap filling, floor stabilization and foot-sliding correction.
- **F090** — Live character preview, take recording and conversion into editable keys.

## 16. AI-assisted workflows

- **F091** — Predict a skeleton and initial weights from geometry, with manual correction available.
- **F092** — Generate skeletal motion from text with a specified duration and constraints.
- **F093** — Generate transitions between supplied poses.
- **F094** — Edit movement through text, such as making it slower, more cautious or more tired.
- **F095** — Create motion variations while preserving contacts and key events.
- **F096** — A diagnostic assistant that suggests fixes for weights, bending, contacts and transitions.

## 17. Deformation quality

- **F097** — Corrective blend shapes for shoulders, elbows, the pelvis and knees.
- **F098** — Pose-space deformation with shape corrections driven by joint positions.
- **F099** — Twist-bone and skinning controls to reduce volume collapse.
- **F100** — Muscle and soft-tissue deformation, including research-stage ML deformers.
- **F101** — Transfer corrective shapes to clothing and coordinate the body with equipment.
- **F102** — Inspect skinning problems in extreme poses and compare deformation methods.

## 18. Other character types

- **F103** — Quadruped rigs with dedicated gait and paw-contact templates.
- **F104** — Birds and winged creatures: folding wings, flapping, landing and taking off.
- **F105** — Tails, tentacles and snakes: chain solvers, spline IK and wave motion.
- **F106** — Insects and other multi-legged creatures with support phases and surface adaptation.
- **F107** — Robots and mechanisms: rigid connections, pistons, hinges and movement limits.
- **F108** — Stylized characters: squash/stretch, exaggerated poses and silhouette controls.

## 19. Events, sound and effects

- **F109** — Tracks for footsteps, sounds, shots, shell casings, magazines, damage and visual effects.
- **F110** — Parameterized events, active ranges and detection of missing handlers.
- **F111** — Synchronize footsteps and equipment sounds with body contacts.
- **F112** — Record and preview hitboxes/hurtboxes during attack and dodge phases.
- **F113** — Detect contacts automatically and suggest markers for manual confirmation.
- **F114** — Audition events in the editor without executing gameplay logic.

## 20. Import, export and workflow

- **F115** — Profiles and batch conversion for FBX, AnimationClip, BVH and other supported formats.
- **F116** — Blender/Maya bridges and glTF/USD exchange where the selected tools support it.
- **F117** — Export baked skeletons, geometry, animations, metadata and compatibility reports.
- **F118** — Explicit Unity/Unreal profiles for axes, scale, names, extra bones and IK bones.
- **F119** — Reimport validation: saved results should match the preview.
- **F120** — Character presets, batch processing, dependencies, version migration and minimal runtime exports.

## 21. Performance and reliability

- **F121** — Profile animation, IK, skinning and editor-preview costs.
- **F122** — Animation LOD that reduces evaluated bones, IK and update frequency at a distance.
- **F123** — Key reduction and compression with a specified visual-error limit.
- **F124** — Jobs/Burst/GPU and crowd optimizations for suitable workloads after profiling.
- **F125** — Consistency tests across the plugin, Scene view, Play Mode, prefabs and builds.
- **F126** — Diagnostics for missing bones, incompatible Avatars, invalid masks, outdated dependencies and data loss.

## 22. Collaboration, networking and reuse

- **F127** — Git-friendly rig/animation data and comparisons of pose and weight changes.
- **F128** — Team-shared libraries of motion, grips, rigs and validated presets.
- **F129** — A runtime networking adapter that synchronizes states, events and targets rather than every bone unnecessarily.
- **F130** — Coordinate animation with movement prediction and network-character corrections.
- **F131** — Record gameplay replays, then extract and edit animations from them.
- **F132** — Extensible modules and APIs for custom importers, solvers, generators and gameplay systems.

## Suggested development sequence

These stages describe areas to deepen, not commitments that every earlier stage is complete.

| Stage | Focus | Complexity | Intended result |
| --- | --- | --- | --- |
| 1 | Diagnostics, mirrored fitting, clear handles and improved weights | Medium | Predictable character preparation |
| 2 | Arm/leg IK/FK, pinned contacts and a pose library | Medium to high | Faster posing with direct manipulation |
| 3 | Keys, curves, clip sequencing, additive layers and events | High | Complete manual animation authoring |
| 4 | Retargeting, foot IK, locomotion and sliding correction | High | Reusable, higher-quality motion |
| 5 | First/third-person workflows, finger grips, aiming, recoil and reloads | High | Practical shooter-animation foundations |
| 6 | Stable camera/video capture, cleanup and editable output | High | Faster creation of source motion |
| 7 | Motion Matching, warping and physical reactions | Very high | Responsive gameplay animation |
| 8 | AI rigging, motion generation/editing and physically trained characters | Research | Assistance with complex creative tasks |

## Technical boundaries

- Unreal tools are references, not imported Unity functionality. Control Rig, IK Retargeter, Pose Search and Animation Blueprints require separate implementations or compatible integrations.
- Motion Matching selects motion from a prepared database; it does not create missing animations by itself.
- Camera-derived body landmarks are inputs. A useful clip still needs depth/orientation recovery, IK, contacts, cleanup and retargeting.
- Facial and finger animation requires suitable geometry, bones or blend shapes. Adding controls does not create missing facial topology.
- AI-generated video and editable skeletal animation are different outputs. This toolkit needs the latter.
- Research AI/physics approaches need isolated prototypes. Code availability, model weights, GPU requirements and usage terms must be checked for each selected solution.
- Scheduling and compatibility with specific Unity versions depend on feature selection and short technical prototypes.

## Technical references and further reading

These are reference materials, not bundled dependencies or a claim that the corresponding systems are implemented.

- [Unity Animation Rigging: constraints and rig controls](https://docs.unity3d.com/Packages/com.unity.animation.rigging@1.3/manual/index.html)
- [Epic: Motion Matching](https://dev.epicgames.com/documentation/en-us/unreal-engine/motion-matching-in-unreal-engine)
- [Epic: IK Retargeting](https://dev.epicgames.com/documentation/unreal-engine/ik-rig-animation-retargeting-in-unreal-engine?lang=en-US)
- [Epic: Motion Warping](https://dev.epicgames.com/documentation/unreal-engine/motion-warping-in-unreal-engine?lang=en-US)
- [Google: Pose Landmarker](https://developers.google.com/edge/mediapipe/solutions/vision/pose_landmarker)
- [Google: Face Landmarker](https://developers.google.com/edge/mediapipe/solutions/vision/face_landmarker)
- [UniRig: skeleton and skinning prediction](https://github.com/VAST-AI-Research/UniRig)
- [CondMDI: keyframe-conditioned motion generation](https://arxiv.org/abs/2405.11126)

Practical areas to prioritize include F015 (rig symmetry), F019–F024 (weights), F025–F030 (IK) and F031–F042 (editing), followed by F049–F066 (locomotion, shooter tools and held objects).
