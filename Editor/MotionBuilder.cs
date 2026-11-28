using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace EasyCharacterAnimation
{
    public static class MotionBuilder
    {
        public const string Output = "Assets/EasyCharacterAnimation";
        public static bool HasHuman(GameObject target)
        {
            var animator = target.GetComponent<Animator>();
            return animator != null && animator.avatar != null && animator.avatar.isValid && animator.avatar.isHuman;
        }

        public static void Validate(GameObject target, MotionRecipe recipe)
        {
            if (target == null || EditorUtility.IsPersistent(target) || !target.scene.IsValid() || EditorSceneManager.IsPreviewScene(target.scene))
                throw new InvalidOperationException("Выбери персонажа в обычной сцене. Если есть Animator — выбери объект с ним.");
            if(RigFittingTools.Pending(target))throw new InvalidOperationException("Сначала примени подгонку скелета в разделе «01 Подгонка скелета».");
            if (!target.activeInHierarchy) throw new InvalidOperationException("Включи персонажа в Hierarchy.");
            if (target.GetComponent<Animation>() != null) throw new InvalidOperationException("Legacy Animation не поддерживается: нужен Animator.");
            if (recipe == null) throw new InvalidOperationException("Выбери действие в библиотеке.");
            if (recipe.preset == MotionPreset.Imported)
            {
                if (recipe.source == null || recipe.source.legacy) throw new InvalidOperationException("Добавь клип Generic или Humanoid (не Legacy).");
                if (recipe.source.humanMotion && !HasHuman(target)) throw new InvalidOperationException("Клип Humanoid требует корректного Humanoid Avatar на выбранном объекте.");
                if (!recipe.source.humanMotion)
                {
                    foreach (var binding in AnimationUtility.GetCurveBindings(recipe.source))
                        if (!string.IsNullOrEmpty(binding.path) && target.transform.Find(binding.path) == null)
                            throw new InvalidOperationException("Не найдена кость/объект «" + binding.path + "». Generic-клип должен соответствовать иерархии персонажа.");
                }
            }
            else if (recipe.preset == MotionPreset.HeadTurn && !HasHuman(target))
            {
                var rig = target.GetComponent<CharacterAnimationRig>();
                if (rig == null || rig.head == null || !rig.head.IsChildOf(target.transform))
                    throw new InvalidOperationException("Назначь head в CharacterAnimationRig или используй Humanoid Avatar.");
            }
            else if (recipe.preset <= MotionPreset.Wave && !HasHuman(target))
            {
                var rig = target.GetComponent<CharacterAnimationRig>();
                if (rig == null || rig.leftArm == null || rig.rightArm == null || rig.leftLeg == null || rig.rightLeg == null)
                    throw new InvalidOperationException("Для этого движения нужен Humanoid Avatar или CharacterAnimationRig с назначенными руками и ногами. Можно создать шарнирного демо-персонажа.");
                foreach (var bone in new[] { rig.leftArm, rig.rightArm, rig.leftLeg, rig.rightLeg })
                    if (bone == target.transform || !bone.IsChildOf(target.transform)) throw new InvalidOperationException("Все суставы CharacterAnimationRig должны находиться внутри выбранного персонажа.");
            }
        }

        public static AnimationClip Build(GameObject target, MotionRecipe recipe)
        {
            Validate(target, recipe);
            AnimationClip clip=null;
            try
            {
            if (recipe.preset == MotionPreset.Imported)
            {
                clip = UnityEngine.Object.Instantiate(recipe.source);
                clip.name = recipe.title;
                if(recipe.removeSourceEvents)AnimationUtility.SetAnimationEvents(clip,Array.Empty<AnimationEvent>());
            }
            else
            {
                clip = new AnimationClip { name = recipe.title, frameRate = 60 };
                float amount = Mathf.Clamp(recipe.strength, .1f, 2);
                if (HasHuman(target))
                {
                    // Start from the Avatar's actual reference pose, not zero muscles (which can crouch the body).
                    var restPose = new HumanPose();
                    using (var handler = new HumanPoseHandler(target.GetComponent<Animator>().avatar, target.transform))
                        handler.GetHumanPose(ref restPose);
                    for (int i = 0; i < HumanTrait.MuscleName.Length; i++)
                    {
                        float rest = restPose.muscles[i];
                        Curve(clip, recipe, "", typeof(Animator), HumanTrait.MuscleName[i], _ => rest);
                    }
                    for (int i = 0; i < 3; i++)
                    {
                        float value = restPose.bodyPosition[i];
                        int component=i;float humanScale=Mathf.Max(.001f,target.GetComponent<Animator>().humanScale);
                        Curve(clip, recipe, "", typeof(Animator), "RootT." + "xyz"[i], t => value+(component==1?
                            (recipe.preset==MotionPreset.Jump?.6f*amount*Mathf.Pow(Mathf.Sin(Mathf.PI*t),2):recipe.preset==MotionPreset.Sway?.04f*amount*(1-Mathf.Cos(2*Mathf.PI*t)):0)/humanScale:0));
                    }
                    for (int i = 0; i < 4; i++)
                    {
                        int component=i;
                        Curve(clip, recipe, "", typeof(Animator), "RootQ." + "xyzw"[i], t => (restPose.bodyRotation*(recipe.preset==MotionPreset.Turn?Quaternion.Euler(0,25*amount*Mathf.Sin(2*Mathf.PI*t),0):Quaternion.identity))[component]);
                    }
                    Func<string, float> restMuscle = name => restPose.muscles[Array.IndexOf(HumanTrait.MuscleName, name)];
                    foreach (string side in new[] { "Left", "Right" })
                    {
                        float phase = side == "Left" ? 1 : -1;
                        Curve(clip, recipe, "", typeof(Animator), side + " Arm Down-Up", _ => -.8f);
                        if (recipe.preset == MotionPreset.Walk)
                        {
                            Curve(clip, recipe, "", typeof(Animator), side + " Upper Leg Front-Back", t => restMuscle(side + " Upper Leg Front-Back") + .25f * amount * phase * Mathf.Sin(t * Mathf.PI * 2));
                            Curve(clip, recipe, "", typeof(Animator), side + " Lower Leg Stretch", t => restMuscle(side + " Lower Leg Stretch") - .45f * amount * Mathf.Max(0, -phase * Mathf.Sin(t * Mathf.PI * 2)));
                            Curve(clip, recipe, "", typeof(Animator), side + " Arm Front-Back", t => restMuscle(side + " Arm Front-Back") - .15f * amount * phase * Mathf.Sin(t * Mathf.PI * 2));
                        }
                    }
                    Curve(clip, recipe, "", typeof(Animator), "Spine Front-Back", t => .025f * amount * Mathf.Sin(t * Mathf.PI * 2));
                    if (recipe.preset == MotionPreset.HeadTurn)
                        Curve(clip, recipe, "", typeof(Animator), "Head Turn Left-Right", t => .4f * amount * Mathf.Sin(t * Mathf.PI * 2));
                    if (recipe.preset == MotionPreset.Wave)
                    {
                        Curve(clip, recipe, "", typeof(Animator), "Right Arm Down-Up", _ => .65f);
                        Curve(clip, recipe, "", typeof(Animator), "Right Forearm Stretch", t => .3f + .2f * amount * Mathf.Sin(t * Mathf.PI * 4));
                        Curve(clip, recipe, "", typeof(Animator), "Right Hand In-Out", t => .3f * amount * Mathf.Sin(t * Mathf.PI * 4));
                    }
                }
                else
                {
                    var p = target.transform.localPosition;
                    var q = target.transform.localRotation;
                    Curve(clip, recipe, "", typeof(Transform), "m_LocalPosition.x", _ => p.x);
                    Curve(clip, recipe, "", typeof(Transform), "m_LocalPosition.z", _ => p.z);
                    Curve(clip, recipe, "", typeof(Transform), "m_LocalPosition.y", t => p.y +
                        (recipe.preset == MotionPreset.Jump ? .6f * amount * Mathf.Pow(Mathf.Sin(Mathf.PI * t), 2) :
                         recipe.preset == MotionPreset.Sway || recipe.preset == MotionPreset.Idle ? .04f * amount * (1 - Mathf.Cos(2 * Mathf.PI * t)) : 0));
                    Rotation(clip, recipe, "", q, t => recipe.preset == MotionPreset.Turn ? Quaternion.Euler(0, 25 * amount * Mathf.Sin(2 * Mathf.PI * t), 0) : Quaternion.identity);
                    var rig = target.GetComponent<CharacterAnimationRig>();
                    if (rig != null && recipe.preset == MotionPreset.HeadTurn)
                        Rotation(clip, recipe, AnimationUtility.CalculateTransformPath(rig.head, target.transform), rig.head.localRotation,
                            t => Quaternion.Euler(0, 35 * amount * Mathf.Sin(t * Mathf.PI * 2), 0));
                    if (rig != null && recipe.preset <= MotionPreset.Wave)
                    {
                        foreach (var bone in new[] { rig.leftArm, rig.rightArm, rig.leftLeg, rig.rightLeg })
                        {
                            bool arm = bone == rig.leftArm || bone == rig.rightArm;
                            float phase = bone == rig.leftArm || bone == rig.leftLeg ? 1 : -1;
                            Rotation(clip, recipe, AnimationUtility.CalculateTransformPath(bone, target.transform), bone.localRotation, t =>
                            {
                                if (recipe.preset == MotionPreset.Walk) return Quaternion.Euler((arm ? -22 : 32) * amount * phase * Mathf.Sin(2 * Mathf.PI * t), 0, 0);
                                if (recipe.preset == MotionPreset.Wave && bone == rig.rightArm) return Quaternion.Euler(0, 0, 125 + 18 * amount * Mathf.Sin(4 * Mathf.PI * t));
                                return Quaternion.identity;
                            });
                        }
                    }
                }
            }
            try { FilterRegion(target, clip, recipe.region); }
            catch { UnityEngine.Object.DestroyImmediate(clip); throw; }
            if(recipe.preset==MotionPreset.Imported&&recipe.holdLastPose)
            {
                float end=clip.length;
                foreach(var binding in AnimationUtility.GetCurveBindings(clip))
                {
                    float value=AnimationUtility.GetEditorCurve(clip,binding).Evaluate(end);
                    AnimationUtility.SetEditorCurve(clip,binding,AnimationCurve.Constant(0,1,value));
                }
                foreach(var binding in AnimationUtility.GetObjectReferenceCurveBindings(clip))
                {
                    var keys=AnimationUtility.GetObjectReferenceCurve(clip,binding);
                    if(keys.Length>0)AnimationUtility.SetObjectReferenceCurve(clip,binding,new[]{new ObjectReferenceKeyframe{time=0,value=keys[keys.Length-1].value},new ObjectReferenceKeyframe{time=1,value=keys[keys.Length-1].value}});
                }
            }
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = recipe.loop;
            if(recipe.preset==MotionPreset.Imported&&recipe.holdLastPose){settings.startTime=0;settings.stopTime=1;}
            if(recipe.preset!=MotionPreset.Imported&&HasHuman(target))
            {
                settings.loopBlendOrientation=true;settings.loopBlendPositionY=true;settings.loopBlendPositionXZ=true;
                settings.keepOriginalOrientation=true;settings.keepOriginalPositionY=true;settings.keepOriginalPositionXZ=true;
            }
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            return clip;
            }
            catch{if(clip!=null)UnityEngine.Object.DestroyImmediate(clip);throw;}
        }

        static bool Includes(BodyRegion region, string name)
        {
            if (region == BodyRegion.FullBody) return true;
            bool arm = name.Contains("Arm") || name.Contains("Hand") || name.Contains("Shoulder") || name.Contains("Thumb") || name.Contains("Index") || name.Contains("Middle") || name.Contains("Ring") || name.Contains("Little");
            bool leg = name.Contains("Leg") || name.Contains("Foot") || name.Contains("Toes");
            bool head = name.Contains("Head") || name.Contains("Neck") || name.Contains("Eye") || name.Contains("Jaw");
            bool finger=name.Contains("Thumb")||name.Contains("Index")||name.Contains("Middle")||name.Contains("Ring")||name.Contains("Little");
            switch (region)
            {
                case BodyRegion.UpperBody: return arm || head || name.Contains("Spine") || name.Contains("Chest");
                case BodyRegion.Arms: return arm;
                case BodyRegion.LeftArm: return arm && name.Contains("Left");
                case BodyRegion.RightArm: return arm && name.Contains("Right");
                case BodyRegion.Legs: return leg;
                case BodyRegion.Head: return head;
                case BodyRegion.LeftFingers:return finger&&name.Contains("Left");
                case BodyRegion.RightFingers:return finger&&name.Contains("Right");
                default: return false;
            }
        }

        static void FilterRegion(GameObject target, AnimationClip clip, BodyRegion region)
        {
            if (region == BodyRegion.FullBody) return;
            foreach (var binding in AnimationUtility.GetCurveBindings(clip))
            {
                bool included = binding.type == typeof(Animator) ? Includes(region,binding.propertyName) : BodyRegionUtility.TransformIncluded(target,binding.path,region);
                if (!included) AnimationUtility.SetEditorCurve(clip, binding, null);
            }
            foreach (var binding in AnimationUtility.GetObjectReferenceCurveBindings(clip))
                AnimationUtility.SetObjectReferenceCurve(clip, binding, null);
            if (AnimationUtility.GetCurveBindings(clip).Length == 0)
                throw new InvalidOperationException("В этом движении нет кривых выбранной части тела. Выбери скелетное движение или «Всё тело».");
        }

        static void Curve(AnimationClip clip, MotionRecipe recipe, string path, Type type, string property, Func<float, float> evaluate)
        {
            var curve = new AnimationCurve();
            for (int i = 0; i <= 60; i++) curve.AddKey(i / 60f * Mathf.Clamp(recipe.duration, .3f, 5), evaluate(i / 60f));
            for (int i = 0; i < curve.length; i++)
            {
                AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
                AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
            }
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, type, property), curve);
        }

        static void Rotation(AnimationClip clip, MotionRecipe recipe, string path, Quaternion basis, Func<float, Quaternion> rotation)
        {
            for (int axis = 0; axis < 4; axis++)
            {
                int component = axis;
                Curve(clip, recipe, path, typeof(Transform), "m_LocalRotation." + "xyzw"[axis], t => (basis * rotation(t))[component]);
            }
        }

        public static void EnsureFolder()
        {
            if (!AssetDatabase.IsValidFolder(Output)) AssetDatabase.CreateFolder("Assets", "EasyCharacterAnimation");
        }

        static AvatarMask CreateMask(GameObject target, BodyRegion region)
        {
            var mask = new AvatarMask { name = "Mask_" + region };
            for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++) mask.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i, false);
            bool upper = region == BodyRegion.UpperBody;
            if (upper) mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Body, true);
            if (upper || region == BodyRegion.Head) mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Head, true);
            if (upper || region == BodyRegion.Arms || region == BodyRegion.LeftArm)
            {
                mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftArm, true);
                mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftFingers, true);
            }
            if (upper || region == BodyRegion.Arms || region == BodyRegion.RightArm)
            {
                mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightArm, true);
                mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightFingers, true);
            }
            if (region == BodyRegion.Legs)
            {
                mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftLeg, true);
                mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightLeg, true);
            }
            if(region==BodyRegion.LeftFingers)mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftFingers,true);
            if(region==BodyRegion.RightFingers)mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightFingers,true);
            var transforms = target.GetComponentsInChildren<Transform>(true);
            mask.transformCount = transforms.Length;
            for (int i = 0; i < transforms.Length; i++)
            {
                string path = AnimationUtility.CalculateTransformPath(transforms[i], target.transform);
                mask.SetTransformPath(i, path);
                mask.SetTransformActive(i, !string.IsNullOrEmpty(path) && BodyRegionUtility.TransformIncluded(target,path,region));
            }
            return mask;
        }

        internal static void AppendActions(GameObject target,AnimationLibrary settings,MotionRecipe[] recipes,bool updateExisting=false)
        {
            if(Application.isPlaying||AnimationMode.InAnimationMode())throw new InvalidOperationException("Останови Play и предпросмотр перед применением.");
            if(recipes.Length==0)return;
            var animator=target.GetComponent<Animator>();
            var current=animator!=null?animator.runtimeAnimatorController:null;
            if(current==null)
            {
                var starter=ScriptableObject.CreateInstance<AnimationLibrary>();
                starter.motions.AddRange(recipes);starter.returnToFirst=settings.returnToFirst;starter.transition=settings.transition;
                if(starter.motions[0].region!=BodyRegion.FullBody)starter.motions.Insert(0,new MotionRecipe{title="Базовое ожидание"});
                try{Export(target,starter,false);}finally{UnityEngine.Object.DestroyImmediate(starter);}
                return;
            }
            if(!(current is AnimatorController original)||!AssetDatabase.IsMainAsset(original))
                throw new InvalidOperationException("Для добавления действий нужен обычный Animator Controller из Project. Клипы можно сохранить в библиотеку отдельно.");
            foreach(var recipe in recipes)Validate(target,recipe);
            EnsureFolder();
            string folder=AssetDatabase.GenerateUniqueAssetPath(Output+"/AnimationSet");
            AssetDatabase.CreateFolder(Output,System.IO.Path.GetFileName(folder));
            int undoGroup=-1;
            try
            {
                string path=folder+"/Character.controller";
                if(!AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(original),path))throw new InvalidOperationException("Не удалось сделать копию контроллера.");
                var controller=AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
                var player=target.GetComponent<CharacterAnimationPlayer>();
                var actions=new System.Collections.Generic.List<AnimationAction>();
                if(player!=null&&player.generatedController==current&&player.actions!=null)actions.AddRange(player.actions);
                for(int i=0;i<recipes.Length;i++)
                {
                    var recipe=recipes[i];int layer=0;
                    int existing=updateExisting?actions.FindIndex(a=>a.id==recipe.id):-1;
                    if(existing>=0)
                    {
                        var action=actions[existing];var layers=controller.layers;
                        if(action.layer<0||action.layer>=layers.Length)throw new InvalidOperationException("Слой действия отсутствует в контроллере.");
                        var editedState=layers[action.layer].stateMachine.states.FirstOrDefault(s=>s.state.name==action.state).state;
                        if(editedState==null||AssetDatabase.GetAssetPath(editedState)!=path)throw new InvalidOperationException("Состояние действия отсутствует в локальном контроллере.");
                        var editedClip=Build(target,recipe);AssetDatabase.CreateAsset(editedClip,folder+"/Motion_"+i+".anim");
                        var previousMotion=editedState.motion;editedState.motion=editedClip;editedState.speed=Mathf.Clamp(recipe.speed,.1f,3);
                        if(previousMotion!=null)
                            foreach(var tree in AssetDatabase.LoadAllAssetsAtPath(path).OfType<BlendTree>())
                            {
                                var children=tree.children;bool changed=false;
                                for(int child=0;child<children.Length;child++)if(children[child].motion==previousMotion)
                                {children[child].motion=editedClip;changed=true;}
                                if(changed)tree.children=children;
                            }
                        actions[existing]=new AnimationAction{id=action.id,title=recipe.title,state=action.state,layer=action.layer,
                            layerName=action.layerName,triggerKey=action.triggerKey};
                        continue;
                    }
                    if(recipe.region!=BodyRegion.FullBody)
                    {
                        string layerName="Overlay_"+recipe.region;
                        layer=System.Array.FindIndex(controller.layers,l=>l.name==layerName&&l.stateMachine.defaultState?.name=="Empty");
                        if(layer<0)
                        {
                            controller.AddLayer(controller.MakeUniqueLayerName(layerName));
                            layer=controller.layers.Length-1;
                            var layers=controller.layers;var overlay=layers[layer];
                            var mask=CreateMask(target,recipe.region);AssetDatabase.AddObjectToAsset(mask,controller);
                            overlay.avatarMask=mask;overlay.defaultWeight=0;overlay.blendingMode=AnimatorLayerBlendingMode.Override;
                            var empty=overlay.stateMachine.AddState("Empty",Vector3.zero);empty.writeDefaultValues=false;
                            overlay.stateMachine.defaultState=empty;controller.layers=layers;
                        }
                    }
                    var model=controller.layers[layer];var machine=model.stateMachine;
                    if(AssetDatabase.GetAssetPath(machine)!=path)
                        throw new InvalidOperationException("Этот слой ссылается на внешнюю машину состояний. Клипы можно сохранить в библиотеку отдельно.");
                    var clip=Build(target,recipe);AssetDatabase.CreateAsset(clip,folder+"/Motion_"+i+".anim");
                    var state=machine.AddState(machine.MakeUniqueStateName("Imported_"+i));
                    state.motion=clip;state.speed=Mathf.Clamp(recipe.speed,.1f,3);state.writeDefaultValues=false;
                    if(settings.returnToFirst&&!recipe.loop&&machine.defaultState!=null&&state!=machine.defaultState)
                    {
                        var transition=state.AddTransition(machine.defaultState);
                        transition.hasExitTime=true;transition.exitTime=1;transition.hasFixedDuration=true;
                        transition.duration=Mathf.Clamp01(settings.transition);
                    }
                    actions.Add(new AnimationAction{id=recipe.id,title=recipe.title,state=state.name,layer=layer,layerName=model.name});
                }
                AssetDatabase.SaveAssets();
                Undo.IncrementCurrentGroup();undoGroup=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Добавить действия в контроллер");
                Undo.RecordObject(animator,"Назначить копию контроллера");animator.runtimeAnimatorController=controller;animator.enabled=true;
                bool newPlayer=player==null;
                if(newPlayer)player=Undo.AddComponent<CharacterAnimationPlayer>(target);
                Undo.RecordObject(player,"Добавить действия");
                player.animator=animator;player.generatedController=controller;player.actions=actions.ToArray();
                if(newPlayer)player.transition=Mathf.Clamp01(settings.transition);
                PrefabUtility.RecordPrefabInstancePropertyModifications(animator);PrefabUtility.RecordPrefabInstancePropertyModifications(player);
                EditorSceneManager.MarkSceneDirty(target.scene);Undo.CollapseUndoOperations(undoGroup);
            }
            catch
            {
                if(undoGroup>=0)Undo.RevertAllDownToGroup(undoGroup);
                AssetDatabase.DeleteAsset(folder);throw;
            }
        }

        public static AnimatorController Export(GameObject target, AnimationLibrary library, bool replace)
        {
            if (Application.isPlaying || AnimationMode.InAnimationMode()) throw new InvalidOperationException("Останови Play и предпросмотр перед применением.");
            if (library == null || library.motions.Count == 0) throw new InvalidOperationException("Добавь хотя бы одно действие в библиотеку.");
            foreach (var recipe in library.motions) Validate(target, recipe);
            var animator = target.GetComponent<Animator>();
            if (animator != null && animator.runtimeAnimatorController != null && !replace)
                throw new InvalidOperationException("Включи «Заменить контроллер», чтобы назначить новый набор. Исходный файл сохранится.");
            EnsureFolder();
            string folder = AssetDatabase.GenerateUniqueAssetPath(Output + "/AnimationSet");
            AssetDatabase.CreateFolder(Output, System.IO.Path.GetFileName(folder));
            try
            {
                var controller = AnimatorController.CreateAnimatorControllerAtPath(folder + "/Character.controller");
                if (library.motions[0].region != BodyRegion.FullBody)
                    throw new InvalidOperationException("Базовое действие должно анимировать всё тело. Перенеси ожидание на первое место.");
                var machine = controller.layers[0].stateMachine;
                var states = new AnimatorState[library.motions.Count];
                var actions = new AnimationAction[states.Length];
                var layersByRegion = new System.Collections.Generic.Dictionary<BodyRegion, int>();
                for (int i = 0; i < states.Length; i++)
                {
                    var recipe = library.motions[i];
                    int layer = 0;
                    if (recipe.region != BodyRegion.FullBody && !layersByRegion.TryGetValue(recipe.region, out layer))
                    {
                        var mask = CreateMask(target, recipe.region);
                        AssetDatabase.AddObjectToAsset(mask, controller);
                        controller.AddLayer("Overlay_" + recipe.region);
                        layer = controller.layers.Length - 1;
                        var layers = controller.layers;
                        layers[layer].avatarMask = mask;
                        layers[layer].defaultWeight = 0;
                        layers[layer].blendingMode = AnimatorLayerBlendingMode.Override;
                        controller.layers = layers;
                        var empty = controller.layers[layer].stateMachine.AddState("Empty", new Vector3(0, 0, 0));
                        empty.writeDefaultValues = false;
                        controller.layers[layer].stateMachine.defaultState = empty;
                        layersByRegion.Add(recipe.region, layer);
                    }
                    var layerMachine = controller.layers[layer].stateMachine;
                    var clip = Build(target, recipe);
                    AssetDatabase.CreateAsset(clip, folder + "/Motion_" + i + ".anim");
                    states[i] = layerMachine.AddState("Action_" + i, new Vector3(260, i * 80, 0));
                    states[i].motion = clip; states[i].speed = Mathf.Clamp(recipe.speed, .1f, 3);
                    states[i].writeDefaultValues = false;
                    actions[i] = new AnimationAction { id = recipe.id, title = recipe.title, state = states[i].name, layer = layer, layerName = controller.layers[layer].name, triggerKey=recipe.triggerKey };
                }
                machine.defaultState = states[0];
                if (library.returnToFirst)
                    for (int i = 1; i < states.Length; i++)
                        if (!library.motions[i].loop)
                        {
                            int layer = actions[i].layer;
                            var destination = layer == 0 ? states[0] : controller.layers[layer].stateMachine.defaultState;
                            var transition = states[i].AddTransition(destination);
                            transition.hasExitTime = true; transition.exitTime = 1;
                            transition.hasFixedDuration = true; transition.duration = Mathf.Clamp01(library.transition);
                        }
                WeaponIKSetup.AddLayer(controller);
                Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup();
                Undo.SetCurrentGroupName("Применить библиотеку анимаций");
                if (animator == null) animator = Undo.AddComponent<Animator>(target);
                Undo.RecordObject(animator, "Назначить контроллер");
                animator.runtimeAnimatorController = controller; animator.enabled = true;
                animator.applyRootMotion = false;
                var player = target.GetComponent<CharacterAnimationPlayer>();
                if (player == null) player = Undo.AddComponent<CharacterAnimationPlayer>(target);
                Undo.RecordObject(player, "Назначить действия");
                player.animator = animator; player.actions = actions; player.generatedController = controller;
                player.transition = Mathf.Clamp01(library.transition);
                PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
                PrefabUtility.RecordPrefabInstancePropertyModifications(player);
                EditorSceneManager.MarkSceneDirty(target.scene);
                Undo.CollapseUndoOperations(group);
                AssetDatabase.SaveAssets();
                return controller;
            }
            catch
            {
                // Only this export's newly-created assets are removed on failure.
                AssetDatabase.DeleteAsset(folder);
                throw;
            }
        }
    }
}
