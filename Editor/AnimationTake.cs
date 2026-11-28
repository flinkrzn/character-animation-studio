using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace EasyCharacterAnimation
{
    [Serializable]
    public sealed class AuthoredChannel
    {
        public string path, property;
        public bool muscle;
        public AnimationCurve curve = new AnimationCurve();
    }
    public sealed class AnimationTake : ScriptableObject
    {
        public float duration = 2;
        public int fps = 30;
        public bool loop;
        public bool humanoid;
        public BodyRegion region;
        public AnimationClip sourceClip, originalClip, savedClip;
        public AnimationLibrary editingLibrary;
        public string editingRecipeId;
        public Avatar editingAvatar;
        public List<AuthoredChannel> channels = new List<AuthoredChannel>();
        public void Put(string path, string property, bool muscle, float time, float value)
        {
            var c = channels.FirstOrDefault(x => x.path == path && x.property == property && x.muscle == muscle);
            if (c == null) { c = new AuthoredChannel { path = path, property = property, muscle = muscle }; channels.Add(c); }
            int key = -1;
            var keys=c.curve.keys;
            for(int i=0;i<keys.Length;i++)if(Mathf.Abs(keys[i].time-time)<.0001f){key=i;break;}
            if (key >= 0) c.curve.MoveKey(key, new Keyframe(time, value)); else c.curve.AddKey(time, value);
        }
        public float[] Times() => channels.SelectMany(c => c.curve.keys.Select(k => k.time)).Distinct().OrderBy(t => t).ToArray();
        public AnimationClip Clip()
        {
            var clip = sourceClip!=null?UnityEngine.Object.Instantiate(sourceClip):new AnimationClip();
            clip.name=name;clip.frameRate=fps;
            foreach (var channel in channels)
            {
                var curve = new AnimationCurve(channel.curve.keys){preWrapMode=channel.curve.preWrapMode,postWrapMode=channel.curve.postWrapMode};
                if(curve.length==0&&sourceClip!=null)
                {
                    var original=AnimationUtility.GetEditorCurve(sourceClip,EditorCurveBinding.FloatCurve(channel.path,channel.muscle?typeof(Animator):typeof(Transform),channel.property));
                    if(original!=null)curve=AnimationCurve.Constant(0,Mathf.Max(.01f,duration),original.Evaluate(0));
                }
                if ((sourceClip==null||duration>sourceClip.length)&&curve.length > 0 && curve.keys[curve.length - 1].time < duration)
                    curve.AddKey(duration, curve.keys[curve.length - 1].value);
                for (int i = 0; sourceClip==null && i < curve.length; i++)
                {
                    AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
                    AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
                }
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(channel.path, channel.muscle ? typeof(Animator) : typeof(Transform), channel.property), curve);
            }
            clip.EnsureQuaternionContinuity();
            var settings = AnimationUtility.GetAnimationClipSettings(clip); settings.loopTime = loop;
            if(sourceClip!=null){settings.startTime=0;settings.stopTime=duration;}
            AnimationUtility.SetAnimationClipSettings(clip, settings); return clip;
        }
        public void DeleteTime(float time)
        {
            DeleteKeys(null,null,time,false);
        }
        public bool HasKeys(GameObject character,int? group,float? time,bool wholeFrame=true)
        {
            return channels.Any(c=>(!group.HasValue||CharacterTimeline.Group(character,c)==group.Value)&&c.curve.keys.Any(k=>!time.HasValue||KeyMatches(k.time,time.Value,wholeFrame)));
        }
        bool KeyMatches(float key,float time,bool wholeFrame)=>wholeFrame?Mathf.RoundToInt(key*Mathf.Max(1,fps))==Mathf.RoundToInt(time*Mathf.Max(1,fps)):Mathf.Abs(key-time)<.0001f;
        public int DeleteKeys(GameObject character,int? group,float? time,bool wholeFrame=true)
        {
            int removed=0;
            foreach(var channel in channels)
            {
                if(group.HasValue&&CharacterTimeline.Group(character,channel)!=group.Value)continue;
                var keys=channel.curve.keys;
                if(!time.HasValue){removed+=keys.Length;channel.curve.keys=Array.Empty<Keyframe>();continue;}
                var retained=keys.Where(key=>!KeyMatches(key.time,time.Value,wholeFrame)).ToArray();
                if(retained.Length!=keys.Length){removed+=keys.Length-retained.Length;channel.curve.keys=retained;}
            }
            if(sourceClip==null)channels.RemoveAll(c=>c.curve.length==0);
            return removed;
        }
    }

    public static class AuthoringTools
    {
        public static void PrepareHumanoidPreview(GameObject target,AnimationClip clip,HumanPose? reference=null)
        {
            if(!clip.humanMotion||!MotionBuilder.HasHuman(target))return;
            HumanPose pose;
            if(reference.HasValue)pose=reference.Value;
            else{pose=new HumanPose();using(var handler=new HumanPoseHandler(target.GetComponent<Animator>().avatar,target.transform))handler.GetHumanPose(ref pose);}
            Action<string,float> fill=(property,value)=>
            {
                var binding=EditorCurveBinding.FloatCurve("",typeof(Animator),property);
                if(AnimationUtility.GetEditorCurve(clip,binding)==null)AnimationUtility.SetEditorCurve(clip,binding,AnimationCurve.Constant(0,Mathf.Max(.01f,clip.length),value));
            };
            for(int i=0;i<HumanTrait.MuscleName.Length;i++)fill(HumanTrait.MuscleName[i],pose.muscles[i]);
            for(int i=0;i<3;i++)fill("RootT."+"xyz"[i],pose.bodyPosition[i]);
            for(int i=0;i<4;i++)fill("RootQ."+"xyzw"[i],pose.bodyRotation[i]);
        }
        public static Transform[] Bones(GameObject root)
        {
            if (root == null) return Array.Empty<Transform>();
            var bones = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).SelectMany(s => s.bones).Where(t => t != null).Distinct().ToArray();
            if (bones.Length > 0) return bones;
            var animator = root.GetComponent<Animator>();
            if (animator != null && animator.avatar != null && animator.avatar.isHuman)
                return Enumerable.Range(0, (int)HumanBodyBones.LastBone).Select(i => animator.GetBoneTransform((HumanBodyBones)i)).Where(b => b != null).Distinct().ToArray();
            var rig = root.GetComponent<CharacterAnimationRig>();
            return rig == null ? Array.Empty<Transform>() : new[] { rig.leftArm, rig.rightArm, rig.leftLeg, rig.rightLeg, rig.head }.Where(b => b != null).ToArray();
        }
        public static bool InRegion(BodyRegion region, string name)
        {
            if (region == BodyRegion.FullBody) return true;
            string n = name.ToLowerInvariant();
            if(region==BodyRegion.LeftFingers||region==BodyRegion.RightFingers){bool finger=n.Contains("thumb")||n.Contains("index")||n.Contains("middle")||n.Contains("ring")||n.Contains("little")||n.Contains("pinky");return finger&&(region==BodyRegion.LeftFingers?(n.Contains("left")||n.EndsWith("_l")):(n.Contains("right")||n.EndsWith("_r")));}
            bool arm = n.Contains("arm") || n.Contains("hand") || n.Contains("shoulder") || n.Contains("clavicle") || n.Contains("finger") || n.Contains("thumb") || n.Contains("index");
            bool leg = n.Contains("leg") || n.Contains("foot") || n.Contains("thigh") || n.Contains("calf") || n.Contains("ball") || n.Contains("toes");
            bool head = n.Contains("head") || n.Contains("neck");
            if (region == BodyRegion.Head) return head;
            if (region == BodyRegion.Legs) return leg;
            if (region == BodyRegion.Arms) return arm;
            if (region == BodyRegion.LeftArm) return arm && (n.Contains("left") || n.EndsWith("_l"));
            if (region == BodyRegion.RightArm) return arm && (n.Contains("right") || n.EndsWith("_r"));
            return arm || head || n.Contains("spine") || n.Contains("chest");
        }
        public static void Record(GameObject target, AnimationTake take, float time)
        {
            bool humanoid = MotionBuilder.HasHuman(target);
            if (take.channels.Count > 0 && take.humanoid != humanoid) throw new InvalidOperationException("Этот take создан для другого типа рига.");
            Undo.RecordObject(take, "Записать ключи позы"); take.humanoid = humanoid;
            if (humanoid)
            {
                var pose = new HumanPose();
                using (var handler = new HumanPoseHandler(target.GetComponent<Animator>().avatar, target.transform)) handler.GetHumanPose(ref pose);
                for (int i = 0; i < HumanTrait.MuscleName.Length; i++)
                    if (InRegion(take.region, HumanTrait.MuscleName[i])) take.Put("", HumanTrait.MuscleName[i], true, time, pose.muscles[i]);
                if (take.region == BodyRegion.FullBody)
                {
                    for (int i = 0; i < 3; i++) take.Put("", "RootT." + "xyz"[i], true, time, pose.bodyPosition[i]);
                    for (int i = 0; i < 4; i++) take.Put("", "RootQ." + "xyzw"[i], true, time, pose.bodyRotation[i]);
                }
            }
            else foreach (var bone in Bones(target))
            {
                if (!InRegion(take.region, bone.name)) continue;
                string path = AnimationUtility.CalculateTransformPath(bone, target.transform);
                for (int i = 0; i < 3; i++) take.Put(path, "m_LocalPosition." + "xyz"[i], false, time, bone.localPosition[i]);
                for (int i = 0; i < 4; i++) take.Put(path, "m_LocalRotation." + "xyzw"[i], false, time, bone.localRotation[i]);
            }
            EditorUtility.SetDirty(take);
        }
        public static void Rebind(GameObject target){RigFittingTools.Apply(target);}
        public static Transform Socket(Transform bone, string id, GameObject item)
        {
            if (bone == null) throw new InvalidOperationException("Выбери кость.");
            if (item != null && !EditorUtility.IsPersistent(item) && (bone.IsChildOf(item.transform) || bone == item.transform))
                throw new InvalidOperationException("Нельзя прикрепить родительский объект персонажа к собственной кости.");
            Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Создать крепление");
            var go = new GameObject(string.IsNullOrWhiteSpace(id) ? "Socket" : id); go.transform.SetParent(bone, false);
            var socket = go.AddComponent<AttachmentSocket>(); socket.socketId = go.name;
            Undo.RegisterCreatedObjectUndo(go, "Создать крепление");
            if (item != null)
            {
                GameObject instance;
                if (EditorUtility.IsPersistent(item))
                {
                    instance = (GameObject)PrefabUtility.InstantiatePrefab(item); Undo.RegisterCreatedObjectUndo(instance, "Прикрепить предмет");
                }
                else instance = item;
                Undo.SetTransformParent(instance.transform, go.transform, "Прикрепить предмет");
                Undo.RecordObject(instance.transform, "Положение предмета"); instance.transform.localPosition = Vector3.zero; instance.transform.localRotation = Quaternion.identity;
                PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);
            }
            Undo.CollapseUndoOperations(group); return go.transform;
        }
    }
}

namespace EasyCharacterAnimation
{
    public static class ClipEditingTools
    {
        static string FileName(string title)=>new string(title.Select(c=>System.IO.Path.GetInvalidFileNameChars().Contains(c)?'_':c).ToArray()).Trim().TrimEnd('.');
        public static string Folder()
        {
            MotionBuilder.EnsureFolder();const string path=MotionBuilder.Output+"/EditedAnimations";
            if(!AssetDatabase.IsValidFolder(path))AssetDatabase.CreateFolder(MotionBuilder.Output,"EditedAnimations");return path;
        }
        public static AnimationTake CreateDraft(GameObject target,AnimationLibrary library,MotionRecipe recipe)
        {
            var clip=MotionBuilder.Build(target,recipe);string folder=Folder();
            if(clip.humanMotion)AuthoringTools.PrepareHumanoidPreview(target,clip);
            else
            {
                var existing=AnimationUtility.GetCurveBindings(clip).Where(b=>b.type==typeof(Transform)).ToLookup(b=>b.path);
                var bindings=new List<EditorCurveBinding>();var curves=new List<AnimationCurve>();
                float length=Mathf.Max(.01f,clip.length);
                foreach(var bone in AuthoringTools.Bones(target))
                {
                    string path=AnimationUtility.CalculateTransformPath(bone,target.transform);
                    var properties=existing[path].Select(b=>b.propertyName).ToHashSet();
                    var euler=properties.FirstOrDefault(p=>p.Contains("Euler"));
                    void Fill(string property,float value)
                    {
                        if(properties.Contains(property))return;
                        bindings.Add(EditorCurveBinding.FloatCurve(path,typeof(Transform),property));
                        curves.Add(AnimationCurve.Constant(0,length,value));
                    }
                    for(int i=0;i<3;i++)Fill("m_LocalPosition."+"xyz"[i],bone.localPosition[i]);
                    if(euler!=null)
                    {
                        string prefix=euler.Substring(0,euler.Length-1);var angles=bone.localEulerAngles;
                        for(int i=0;i<3;i++)Fill(prefix+"xyz"[i],angles[i]);
                    }
                    else
                    {
                        var rotation=bone.localRotation;
                        for(int i=0;i<4;i++)Fill("m_LocalRotation."+"xyzw"[i],rotation[i]);
                    }
                }
                if(bindings.Count>0)AnimationUtility.SetEditorCurves(clip,bindings.ToArray(),curves.ToArray());
            }
            string sourcePath=AssetDatabase.GenerateUniqueAssetPath(folder+"/Base.anim");
            AssetDatabase.CreateAsset(clip,sourcePath);
            var draft=ScriptableObject.CreateInstance<AnimationTake>();draft.name=recipe.title+" · правка";
            draft.sourceClip=clip;draft.originalClip=recipe.source;draft.editingLibrary=library;draft.editingRecipeId=recipe.id;
            draft.humanoid=MotionBuilder.HasHuman(target);draft.editingAvatar=draft.humanoid?target.GetComponent<Animator>().avatar:null;
            draft.duration=Mathf.Max(.01f,clip.length);draft.fps=Mathf.Clamp(Mathf.RoundToInt(clip.frameRate),1,120);draft.loop=recipe.loop;draft.region=recipe.region;
            foreach(var b in AnimationUtility.GetCurveBindings(clip))
                if(b.type==typeof(Animator)||b.type==typeof(Transform))draft.channels.Add(new AuthoredChannel{path=b.path,property=b.propertyName,muscle=b.type==typeof(Animator),curve=AnimationUtility.GetEditorCurve(clip,b)});
            AssetDatabase.CreateAsset(draft,AssetDatabase.GenerateUniqueAssetPath(folder+"/"+FileName(recipe.title)+"_Edit.asset"));AssetDatabase.SaveAssets();return draft;
        }
        public static void ValidateTarget(GameObject target,AnimationTake draft)
        {
            if(draft==null||draft.sourceClip==null)throw new InvalidOperationException("Открой готовый клип для редактирования.");
            bool compatible = target != null && draft.humanoid == MotionBuilder.HasHuman(target);
            if (compatible && draft.humanoid)
            {
                var current = target.GetComponent<Animator>().avatar;
                compatible = current == draft.editingAvatar;
                if (!compatible && draft.editingAvatar != null)
                {
                    var originalMap = draft.editingAvatar.humanDescription.human.OrderBy(b => b.humanName);
                    var currentMap = current.humanDescription.human.OrderBy(b => b.humanName);
                    compatible = originalMap.Select(b => (b.humanName, b.boneName))
                        .SequenceEqual(currentMap.Select(b => (b.humanName, b.boneName)));
                }
            }
            if (!compatible)
                throw new InvalidOperationException("Роли костей отличаются от черновика. Открой исходный клип для правки на текущем персонаже.");
            MotionBuilder.Validate(target,new MotionRecipe{preset=MotionPreset.Imported,source=draft.sourceClip});
        }
        public static void RecordSelected(GameObject target,AnimationTake draft,IEnumerable<Transform> selection,float time)
        {
            ValidateTarget(target,draft);var selected=new HashSet<Transform>(selection.Where(t=>t!=null));
            if(selected.Count==0)throw new InvalidOperationException("Выбери хотя бы одну кость.");
            time=Mathf.Clamp(time,0,draft.duration);var values=new List<(string,string,bool,float)>();
            if(draft.humanoid)
            {
                var a=target.GetComponent<Animator>();var pose=new HumanPose();using(var handler=new HumanPoseHandler(a.avatar,target.transform))handler.GetHumanPose(ref pose);
                for(int i=0;i<HumanTrait.MuscleCount;i++)
                {
                    int role=HumanTrait.BoneFromMuscle(i);if(role<0)continue;var bone=a.GetBoneTransform((HumanBodyBones)role);
                    if(bone!=null&&selected.Contains(bone)&&AuthoringTools.InRegion(draft.region,HumanTrait.MuscleName[i]))values.Add(("",HumanTrait.MuscleName[i],true,pose.muscles[i]));
                }
                if(selected.Contains(a.GetBoneTransform(HumanBodyBones.Hips))&&draft.region==BodyRegion.FullBody)
                {
                    for(int i=0;i<3;i++)values.Add(("","RootT."+"xyz"[i],true,pose.bodyPosition[i]));
                    for(int i=0;i<4;i++)values.Add(("","RootQ."+"xyzw"[i],true,pose.bodyRotation[i]));
                }
            }
            else foreach(var bone in selected)
            {
                string path=AnimationUtility.CalculateTransformPath(bone,target.transform);if(!BodyRegionUtility.TransformIncluded(target,path,draft.region))continue;
                for(int i=0;i<3;i++)values.Add((path,"m_LocalPosition."+"xyz"[i],false,bone.localPosition[i]));
                var euler=draft.channels.Where(c=>c.path==path&&!c.muscle&&c.property.Contains("Euler")).ToArray();
                if(euler.Length>0)foreach(var c in euler){int axis="xyz".IndexOf(c.property[c.property.Length-1]);if(axis>=0){float basis=c.curve.Evaluate(time);values.Add((path,c.property,false,basis+Mathf.DeltaAngle(basis,bone.localEulerAngles[axis])));}}
                else for(int i=0;i<4;i++)values.Add((path,"m_LocalRotation."+"xyzw"[i],false,bone.localRotation[i]));
            }
            if(values.Count==0)throw new InvalidOperationException("У выбранных костей нет каналов в области этого клипа. Выбери кость анимируемой части тела.");
            Undo.RecordObject(draft,"Коррекция выбранных костей");
            foreach(var v in values)
            {
                draft.Put(v.Item1,v.Item2,v.Item3,time,v.Item4);
                var c=draft.channels.First(x=>x.path==v.Item1&&x.property==v.Item2&&x.muscle==v.Item3);
                int index=Array.FindIndex(c.curve.keys,k=>Mathf.Abs(k.time-time)<.0001f);
                AnimationUtility.SetKeyLeftTangentMode(c.curve,index,AnimationUtility.TangentMode.ClampedAuto);AnimationUtility.SetKeyRightTangentMode(c.curve,index,AnimationUtility.TangentMode.ClampedAuto);
            }
            EditorUtility.SetDirty(draft);
        }
        public static string Save(GameObject target,AnimationTake draft,bool replace,bool overwriteOriginal=false)
        {
            ValidateTarget(target,draft);if(AnimationMode.InAnimationMode()||EditorApplication.isPlaying)throw new InvalidOperationException("Останови предпросмотр перед сохранением.");
            var library=draft.editingLibrary;if(library==null)throw new InvalidOperationException("Выбери библиотеку действия перед сохранением.");
            var recipe=library.motions.FirstOrDefault(m=>m.id==draft.editingRecipeId);
            if(replace&&recipe==null)throw new InvalidOperationException("Исходное действие удалено из библиотеки. Сохрани как новое действие.");
            bool hasController=target.GetComponent<Animator>()?.runtimeAnimatorController!=null;
            if(!hasController)foreach(var motion in library.motions)MotionBuilder.Validate(target,motion);
            string libraryBefore=EditorJsonUtility.ToJson(library);var savedBefore=draft.savedClip;var originalBefore=draft.originalClip;string idBefore=draft.editingRecipeId;
            var output=draft.Clip();AnimationClip destination=null;string draftPath=AssetDatabase.GetAssetPath(draft);string folder=string.IsNullOrEmpty(draftPath)?Folder():System.IO.Path.GetDirectoryName(draftPath).Replace('\\','/'),path=null;
            if(replace)destination=overwriteOriginal?draft.originalClip:draft.savedClip;
            if(overwriteOriginal&&replace)
            {
                path=AssetDatabase.GetAssetPath(destination);
                if(destination==null||AssetDatabase.IsSubAsset(destination)||!path.StartsWith("Assets/",StringComparison.Ordinal)||!path.EndsWith(".anim",StringComparison.OrdinalIgnoreCase)){UnityEngine.Object.DestroyImmediate(output);throw new InvalidOperationException("Исходный FBX или пакет нельзя перезаписать. Выключи перезапись: действие будет заменено отдельным .anim.");}
            }
            string backup=null;
            if(destination!=null)
            {
                path=AssetDatabase.GetAssetPath(destination);backup=AssetDatabase.GenerateUniqueAssetPath(folder+"/Backup.anim");
                if(!AssetDatabase.CopyAsset(path,backup)){UnityEngine.Object.DestroyImmediate(output);throw new InvalidOperationException("Не удалось создать резервную копию.");}
                Undo.RegisterCompleteObjectUndo(destination,"Заменить клип анимации");EditorUtility.CopySerialized(output,destination);UnityEngine.Object.DestroyImmediate(output);EditorUtility.SetDirty(destination);
                destination.name=System.IO.Path.GetFileNameWithoutExtension(path);
            }
            else{path=AssetDatabase.GenerateUniqueAssetPath(folder+"/"+FileName(draft.name)+".anim");output.name=System.IO.Path.GetFileNameWithoutExtension(path);AssetDatabase.CreateAsset(output,path);destination=output;}
            Undo.RecordObject(library,"Заменить действие анимации");
            if(library.motions.Count==0&&draft.region!=BodyRegion.FullBody)library.motions.Add(new MotionRecipe{title="Базовое ожидание",preset=MotionPreset.Idle,region=BodyRegion.FullBody,loop=true});
            if(!replace){recipe=new MotionRecipe{title=draft.name,region=draft.region};library.motions.Add(recipe);}
            recipe.preset=MotionPreset.Imported;recipe.source=destination;recipe.loop=draft.loop;recipe.holdLastPose=false;recipe.removeSourceEvents=false;
            EditorUtility.SetDirty(library);Undo.RecordObject(draft,"Сохранить редакцию клипа");draft.savedClip=destination;
            if(!replace){draft.editingRecipeId=recipe.id;draft.originalClip=destination;}
            EditorUtility.SetDirty(draft);
            try
            {
                AssetDatabase.SaveAssetIfDirty(destination);AssetDatabase.SaveAssetIfDirty(library);
                if(hasController)MotionBuilder.AppendActions(target,library,new[]{recipe},true);
                else MotionBuilder.Export(target,library,true);
                AssetDatabase.SaveAssets();
            }
            catch
            {
                if(backup!=null){var previous=AssetDatabase.LoadAssetAtPath<AnimationClip>(backup);EditorUtility.CopySerialized(previous,destination);EditorUtility.SetDirty(destination);AssetDatabase.SaveAssetIfDirty(destination);}
                else AssetDatabase.DeleteAsset(path);
                EditorJsonUtility.FromJsonOverwrite(libraryBefore,library);draft.savedClip=savedBefore;draft.originalClip=originalBefore;draft.editingRecipeId=idBefore;EditorUtility.SetDirty(library);EditorUtility.SetDirty(draft);AssetDatabase.SaveAssets();
                throw;
            }
            return path;
        }
    }
}
