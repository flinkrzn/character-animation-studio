using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace EasyCharacterAnimation
{
    public static class ManualRigTools
    {
        public static readonly HumanBodyBones[] MainRoles={HumanBodyBones.Hips,HumanBodyBones.Spine,HumanBodyBones.Chest,HumanBodyBones.UpperChest,HumanBodyBones.Neck,HumanBodyBones.Head,HumanBodyBones.LeftShoulder,HumanBodyBones.LeftUpperArm,HumanBodyBones.LeftLowerArm,HumanBodyBones.LeftHand,HumanBodyBones.RightShoulder,HumanBodyBones.RightUpperArm,HumanBodyBones.RightLowerArm,HumanBodyBones.RightHand,HumanBodyBones.LeftUpperLeg,HumanBodyBones.LeftLowerLeg,HumanBodyBones.LeftFoot,HumanBodyBones.LeftToes,HumanBodyBones.RightUpperLeg,HumanBodyBones.RightLowerLeg,HumanBodyBones.RightFoot,HumanBodyBones.RightToes};
        public static string Label(HumanBodyBones role)
        {
            string[] labels={"Таз","Позвоночник","Грудь","Верх груди","Шея","Голова","Левое плечо","Левая рука","Левый локоть","Левая кисть","Правое плечо","Правая рука","Правый локоть","Правая кисть","Левое бедро","Левое колено","Левая стопа","Левые пальцы стопы","Правое бедро","Правое колено","Правая стопа","Правые пальцы стопы"};
            int index=Array.IndexOf(MainRoles,role);return index>=0?labels[index]:role.ToString();
        }
        public static void RequireScene(GameObject root)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode||AnimationMode.InAnimationMode())throw new InvalidOperationException("Останови Play и предпросмотр.");
            if(root==null||EditorUtility.IsPersistent(root)||!root.scene.IsValid()||EditorSceneManager.IsPreviewScene(root.scene))throw new InvalidOperationException("Нужен объект в обычной сцене. Сначала добавь модель из Project в сцену.");
        }
        public static HumanoidBoneMap Map(GameObject root)
        {
            RequireScene(root);var map=root.GetComponent<HumanoidBoneMap>();if(map==null)map=Undo.AddComponent<HumanoidBoneMap>(root);return map;
        }
        public static void FromAvatar(GameObject root)
        {
            var map=Map(root);if(!MotionBuilder.HasHuman(root))throw new InvalidOperationException("У этого скелета ещё нет Humanoid Avatar. Назначь роли вручную.");
            Undo.RecordObject(map,"Взять назначения Avatar");var a=root.GetComponent<Animator>();map.bones.Clear();
            for(int i=0;i<(int)HumanBodyBones.LastBone;i++){var bone=a.GetBoneTransform((HumanBodyBones)i);if(bone!=null)map.Set((HumanBodyBones)i,bone);}Changed(map);
        }
        public static void ByName(GameObject root)
        {
            var map=Map(root);Undo.RecordObject(map,"Назначить кости по именам");
            var transforms=root.GetComponentsInChildren<Transform>(true).Where(t=>t!=root.transform).ToArray();
            Func<string,string> key=s=>new string(s.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray()).Replace("mixamorig","");
            for(int i=0;i<(int)HumanBodyBones.LastBone;i++)
            {
                var role=(HumanBodyBones)i;var names=new[]{role.ToString(),AdvancedSkeletonTools.Name(role,RigNaming.Mixamo),AdvancedSkeletonTools.Name(role,RigNaming.MannyQuinn)}.Select(key).ToArray();var found=transforms.Where(t=>names.Contains(key(t.name))).ToArray();
                if(found.Length==1)map.Set(role,found[0]);
            }
            Changed(map);
        }
        public static void Assign(GameObject root,HumanBodyBones role,Transform bone)
        {
            if((int)role<0||role>=HumanBodyBones.LastBone)throw new InvalidOperationException("Недопустимая роль Humanoid.");
            var map=Map(root);if(bone!=null&&(bone==root.transform||!bone.IsChildOf(root.transform)))throw new InvalidOperationException("Выбранная кость должна находиться внутри корня ручного скелета.");
            Undo.RecordObject(map,"Назначить роль кости");map.Set(role,bone);Changed(map);
        }
        static void Changed(HumanoidBoneMap map){EditorUtility.SetDirty(map);PrefabUtility.RecordPrefabInstancePropertyModifications(map);EditorSceneManager.MarkSceneDirty(map.gameObject.scene);}
        public static string[] Problems(GameObject root)
        {
            if(root==null)return new[]{"Выбери или создай ручной скелет."};var map=root.GetComponent<HumanoidBoneMap>();if(map==null)return new[]{"Заполни соответствие костей."};var errors=new List<string>();
            for(int i=0;i<(int)HumanBodyBones.LastBone;i++)if(HumanTrait.RequiredBone(i)&&map.Get((HumanBodyBones)i)==null)errors.Add("Не назначено: "+Label((HumanBodyBones)i));
            var assigned=map.bones.Where(b=>b.bone!=null).ToArray();
            foreach(var group in map.bones.GroupBy(b=>b.role).Where(g=>g.Count()>1))errors.Add("Повторяется роль: "+group.Key);
            foreach(var link in assigned)if((int)link.role<0||link.role>=HumanBodyBones.LastBone)errors.Add("Недопустимая роль: "+link.role);
            foreach(var group in assigned.GroupBy(b=>b.bone).Where(g=>g.Count()>1))errors.Add("Одна кость назначена нескольким ролям: "+group.Key.name);
            foreach(var link in assigned)if(link.bone==root.transform||!link.bone.IsChildOf(root.transform))errors.Add("Чужая кость: "+link.bone.name);
            foreach(var group in root.GetComponentsInChildren<Transform>(true).GroupBy(t=>t.name).Where(g=>g.Count()>1))errors.Add("Повторяется имя объекта: "+group.Key);
            Action<HumanBodyBones,HumanBodyBones> branch=(parent,child)=>{var p=map.Get(parent);var c=map.Get(child);if(p!=null&&c!=null&&!c.IsChildOf(p))errors.Add(Label(child)+" должна быть потомком: "+Label(parent));};
            branch(HumanBodyBones.Hips,HumanBodyBones.Spine);branch(HumanBodyBones.Spine,HumanBodyBones.Head);
            branch(HumanBodyBones.Spine,HumanBodyBones.Chest);branch(HumanBodyBones.Chest,HumanBodyBones.UpperChest);branch(HumanBodyBones.Spine,HumanBodyBones.Neck);branch(HumanBodyBones.Neck,HumanBodyBones.Head);
            branch(HumanBodyBones.LeftShoulder,HumanBodyBones.LeftUpperArm);branch(HumanBodyBones.RightShoulder,HumanBodyBones.RightUpperArm);branch(HumanBodyBones.LeftFoot,HumanBodyBones.LeftToes);branch(HumanBodyBones.RightFoot,HumanBodyBones.RightToes);
            branch(HumanBodyBones.Head,HumanBodyBones.LeftEye);branch(HumanBodyBones.Head,HumanBodyBones.RightEye);branch(HumanBodyBones.Head,HumanBodyBones.Jaw);
            foreach(var chain in new[]{new[]{HumanBodyBones.Spine,HumanBodyBones.LeftUpperArm,HumanBodyBones.LeftLowerArm,HumanBodyBones.LeftHand},new[]{HumanBodyBones.Spine,HumanBodyBones.RightUpperArm,HumanBodyBones.RightLowerArm,HumanBodyBones.RightHand},new[]{HumanBodyBones.Hips,HumanBodyBones.LeftUpperLeg,HumanBodyBones.LeftLowerLeg,HumanBodyBones.LeftFoot},new[]{HumanBodyBones.Hips,HumanBodyBones.RightUpperLeg,HumanBodyBones.RightLowerLeg,HumanBodyBones.RightFoot}})for(int i=1;i<chain.Length;i++)branch(chain[i-1],chain[i]);
            return errors.Distinct().ToArray();
        }
        public static Avatar Apply(GameObject root)
        {
            RequireScene(root);var problems=Problems(root);if(problems.Length>0)throw new InvalidOperationException(string.Join("\n",problems));var map=root.GetComponent<HumanoidBoneMap>();
            AdvancedSkeletonTools.CaptureTwistRest(root);
            var transforms=root.GetComponentsInChildren<Transform>(true);var rest=transforms.ToDictionary(t=>t,t=>(t.localPosition,t.localRotation,t.localScale));
            var avatar=AvatarBuilder.BuildHumanAvatar(root,new HumanDescription{human=map.bones.Where(b=>b.bone!=null).Select(b=>new HumanBone{boneName=b.bone.name,humanName=HumanTrait.BoneName[(int)b.role],limit=new HumanLimit{useDefaultValues=true}}).ToArray(),skeleton=transforms.Select(t=>new SkeletonBone{name=t.name,position=t.localPosition,rotation=t.localRotation,scale=t.localScale}).ToArray(),upperArmTwist=.5f,lowerArmTwist=.5f,upperLegTwist=.5f,lowerLegTwist=.5f,armStretch=.05f,legStretch=.05f});
            foreach(var item in rest){item.Key.localPosition=item.Value.Item1;item.Key.localRotation=item.Value.Item2;item.Key.localScale=item.Value.Item3;}
            if(!avatar.isValid||!avatar.isHuman){UnityEngine.Object.DestroyImmediate(avatar);throw new InvalidOperationException("Unity не принял скелет. Проверь T/A-позу и назначения суставов.");}
            MotionBuilder.EnsureFolder();avatar.name="Manual Humanoid Avatar";AssetDatabase.CreateAsset(avatar,AssetDatabase.GenerateUniqueAssetPath(MotionBuilder.Output+"/ManualAvatar.asset"));
            var a=root.GetComponent<Animator>();if(a==null)a=Undo.AddComponent<Animator>(root);Undo.RecordObject(a,"Применить ручное соответствие");a.avatar=avatar;a.Rebind();
            foreach(var item in rest){item.Key.localPosition=item.Value.Item1;item.Key.localRotation=item.Value.Item2;item.Key.localScale=item.Value.Item3;}PrefabUtility.RecordPrefabInstancePropertyModifications(a);EditorSceneManager.MarkSceneDirty(root.scene);AssetDatabase.SaveAssets();return avatar;
        }
        public static Bounds ModelBounds(GameObject model)
        {
            var renderers=model.GetComponentsInChildren<Renderer>(true).Where(r=>r is MeshRenderer||r is SkinnedMeshRenderer).ToArray();bool found=false;var bounds=new Bounds();
            foreach(var r in renderers)
            {
                Mesh temp=null;try
                {
                    Mesh mesh;if(r is SkinnedMeshRenderer skin){temp=new Mesh();skin.BakeMesh(temp);mesh=temp;}else mesh=r.GetComponent<MeshFilter>()?.sharedMesh;
                    if(mesh==null)continue;var b=mesh.bounds;for(int i=0;i<8;i++){var p=r.transform.TransformPoint(b.center+Vector3.Scale(b.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1)));if(!found){bounds=new Bounds(p,Vector3.zero);found=true;}else bounds.Encapsulate(p);}
                }
                finally{if(temp!=null)UnityEngine.Object.DestroyImmediate(temp);}
            }
            if(!found||bounds.size.y<.001f)throw new InvalidOperationException("Не найдена геометрия стоящей модели.");return bounds;
        }
        public static GameObject CreateDraft(GameObject model)
        {
            RequireScene(model);var bounds=ModelBounds(model);var draft=HumanoidTemplate.Create();PrefabUtility.UnpackPrefabInstance(draft,PrefabUnpackMode.Completely,InteractionMode.UserAction);draft.name=model.name+" • Ручной скелет";Undo.RecordObject(draft.transform,"Совместить скелет с моделью");draft.transform.position=new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);draft.transform.localScale=Vector3.one*(bounds.size.y/1.8f);FromAvatar(draft);return draft;
        }
        internal static GameObject CreateMeshDraft(GameObject mesh,int pose)
        {
            RequireScene(mesh);
            var draft=new GameObject(mesh.name+" • Unity Humanoid");
            try
            {
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(draft,mesh.scene);
                draft.transform.position=mesh.transform.position;
                var map=draft.AddComponent<HumanoidBoneMap>();
                var joints=new Dictionary<string,Transform>();
                foreach(var point in EstimateFittingPose(mesh,ModelBounds(mesh),pose))
                {
                    var joint=new GameObject(point.name).transform;
                    joint.SetParent(point.parent==null?draft.transform:joints[point.parent],false);
                    joint.position=point.position;joints.Add(point.name,joint);
                    map.Set((HumanBodyBones)Enum.Parse(typeof(HumanBodyBones),point.name),joint);
                }
                Undo.RegisterCreatedObjectUndo(draft,"Создать скелет Unity под меш");
                return draft;
            }
            catch{UnityEngine.Object.DestroyImmediate(draft);throw;}
        }

        static IEnumerable<(string name,string parent,Vector3 position)> EstimateFittingPose(GameObject mesh,Bounds bounds,int pose)
        {
            var settings=new AutoRigBuilder.Settings{armAngle=pose==2?35:0};
            float angle=settings.armAngle;
            if(pose==0)
            {
                var geometry=mesh.GetComponentsInChildren<MeshFilter>(true).Where(f=>f.sharedMesh!=null&&f.sharedMesh.isReadable&&f.GetComponent<MeshRenderer>()!=null)
                    .Select(f=>f.sharedMesh.vertices.Select(f.transform.TransformPoint).ToArray());
                angle=AutoRigBuilder.DetectArmAngle(bounds,geometry,settings);
            }
            return AutoRigBuilder.EstimateMeshJoints(bounds,settings,angle);
        }

        internal static GameObject CreateSeparateRig(GameObject source,GameObject mesh,bool mannyReference,int pose=0)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode||AnimationMode.InAnimationMode())throw new InvalidOperationException("Останови Play и предпросмотр.");
            if(source==null)throw new InvalidOperationException("Выбери корень скелета или prefab с костями.");
            var draft=new GameObject(source.name+" • Скелет");
            try
            {
                if(mesh!=null&&!EditorUtility.IsPersistent(mesh)&&mesh.scene.IsValid())
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(draft,mesh.scene);
                var map=draft.AddComponent<HumanoidBoneMap>();
                if(mannyReference)
                {
                    var bounds=ModelBounds(mesh!=null?mesh:source);
                    var rig=UnrealRigTemplate.Copy(draft,source,bounds,true);
                    var positions=UnrealRigTemplate.FindHumanoid(mesh);
                    if(positions!=null&&!EditorUtility.IsPersistent(mesh))
                    {
                        UnrealRigTemplate.FitToHumanoid(rig,positions);
                        var wrapper=rig.allBones[0].parent;
                        var point=wrapper.position;var rotation=wrapper.rotation;
                        draft.transform.rotation=UnrealRigTemplate.Heading(positions);
                        wrapper.SetPositionAndRotation(point,rotation);
                    }
                    else if(mesh!=null&&mesh.GetComponentInChildren<MeshFilter>(true)!=null&&mesh.GetComponentInChildren<SkinnedMeshRenderer>(true)==null)
                        UnrealRigTemplate.FitToJoints(rig,EstimateFittingPose(mesh,bounds,pose).ToDictionary(j=>j.name,j=>j.position));
                    var joints=rig.allBones.ToDictionary(b=>b.name);
                    foreach(var role in rig.human)
                        if(Enum.TryParse(role.humanName.Replace(" ",""),out HumanBodyBones humanRole))map.Set(humanRole,joints[role.boneName]);
                }
                else
                {
                    draft.transform.SetPositionAndRotation(source.transform.position,source.transform.rotation);
                    draft.transform.localScale=source.transform.lossyScale;
                    var copies=new Dictionary<Transform,Transform>{{source.transform,draft.transform}};
                    var skinBones=new HashSet<Transform>(source.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                        .SelectMany(s=>s.bones).Where(b=>b!=null));
                    foreach(var bone in source.GetComponentsInChildren<Transform>(true).Skip(1))
                    {
                        if(bone.childCount==0&&bone.GetComponent<Renderer>()!=null&&!skinBones.Contains(bone))continue;
                        var copy=new GameObject(bone.name).transform;
                        copy.SetParent(copies[bone.parent],false);
                        copy.SetLocalPositionAndRotation(bone.localPosition,bone.localRotation);copy.localScale=bone.localScale;
                        copies.Add(bone,copy);
                    }
                    if(copies.Count==1)throw new InvalidOperationException("У выбранного объекта нет костей. Выбери корень скелета.");
                    var oldMap=source.GetComponent<HumanoidBoneMap>();
                    if(oldMap!=null)
                        foreach(var link in oldMap.bones)
                            if(link.bone!=null&&copies.TryGetValue(link.bone,out var copy))map.Set(link.role,copy);
                    var animator=UnrealRigTemplate.FindHumanoid(source);
                    var roles=animator!=null?animator.avatar.humanDescription.human:null;
                    if(roles!=null)
                    {
                        var byName=copies.Values.GroupBy(t=>t.name).Where(g=>g.Count()==1).ToDictionary(g=>g.Key,g=>g.Single());
                        foreach(var role in roles)
                            if(Enum.TryParse(role.humanName.Replace(" ",""),out HumanBodyBones humanRole)&&map.Get(humanRole)==null&&byName.TryGetValue(role.boneName,out var joint))
                                map.Set(humanRole,joint);
                    }
                    if(map.bones.Count==0)ByName(draft);
                    AdvancedSkeletonTools.CopyDefinition(source,draft,copies.Values.ToArray());
                }
                Undo.RegisterCreatedObjectUndo(draft,"Создать отдельный скелет");
                return draft;
            }
            catch{UnityEngine.Object.DestroyImmediate(draft);throw;}
        }
        public static Transform AddBone(GameObject root,Transform parent,string name)
        {
            RequireScene(root);if(parent==null)parent=root.transform;if(parent!=root.transform&&!parent.IsChildOf(root.transform))throw new InvalidOperationException("Родитель должен находиться внутри ручного скелета.");
            string prefix=string.IsNullOrWhiteSpace(name)?"Joint":name.Trim();if(prefix.Contains('/'))throw new InvalidOperationException("Имя кости не должно содержать /.");string unique=prefix;int index=1;var all=root.GetComponentsInChildren<Transform>(true);while(all.Any(t=>t.name==unique))unique=prefix+"_"+(index++);
            var bone=new GameObject(unique).transform;bone.SetParent(parent,false);bone.localPosition=Vector3.up*.1f;Undo.RegisterCreatedObjectUndo(bone.gameObject,"Добавить ручную кость");EditorSceneManager.MarkSceneDirty(root.scene);return bone;
        }
        public static void Reparent(GameObject root,Transform bone,Transform parent)
        {
            RequireScene(root);if(bone==null||bone==root.transform||!bone.IsChildOf(root.transform))throw new InvalidOperationException("Выбери сустав внутри ручного скелета.");
            if(parent==null||parent==bone||(parent!=root.transform&&!parent.IsChildOf(root.transform))||parent.IsChildOf(bone))throw new InvalidOperationException("Родитель должен быть другой костью этого рига. Циклическая связь запрещена.");
            if(PrefabUtility.IsPartOfPrefabInstance(bone))throw new InvalidOperationException("Для изменения иерархии используй отдельный черновик или распакуй экземпляр prefab в Unity.");
            Undo.SetTransformParent(bone,parent,"Изменить родителя кости");PrefabUtility.RecordPrefabInstancePropertyModifications(bone);EditorSceneManager.MarkSceneDirty(root.scene);
        }
    }
}

namespace EasyCharacterAnimation
{
    public static class RigFittingTools
    {
        public static bool Pending(GameObject target)=>target!=null&&target.GetComponent<RigFittingState>()?.pending==true;
        public static RigFittingState.JointPose[] Capture(GameObject target)=>target.GetComponentsInChildren<Transform>(true).Select(t=>new RigFittingState.JointPose{joint=t,position=t.localPosition,rotation=t.localRotation,scale=t.localScale}).ToArray();
        public static void Restore(RigFittingState.JointPose[] poses){foreach(var p in poses)if(p.joint!=null){p.joint.localPosition=p.position;p.joint.localRotation=p.rotation;p.joint.localScale=p.scale;}}
        static Bounds TransformBounds(Matrix4x4 matrix,Bounds bounds)
        {
            var result=new Bounds(matrix.MultiplyPoint3x4(bounds.center),Vector3.zero);
            for(int i=0;i<8;i++)result.Encapsulate(matrix.MultiplyPoint3x4(bounds.center+Vector3.Scale(bounds.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1))));return result;
        }
        public static RigFittingState Begin(GameObject target)
        {
            ManualRigTools.RequireScene(target);var existing=target.GetComponent<RigFittingState>();if(existing!=null&&existing.pending)return existing;
            var skins=target.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(s=>s.sharedMesh!=null).ToArray();
            foreach(var skin in skins)if(skin.bones.Any(b=>b==null)||skin.sharedMesh.bindposes.Length!=skin.bones.Length)throw new InvalidOperationException("У меша не назначены кости или повреждена исходная привязка.");
            MotionBuilder.EnsureFolder();string folder=AssetDatabase.GenerateUniqueAssetPath(MotionBuilder.Output+"/RigFitting");AssetDatabase.CreateFolder(MotionBuilder.Output,System.IO.Path.GetFileName(folder));
            var state=existing??Undo.AddComponent<RigFittingState>(target);state.hideFlags=HideFlags.HideInInspector;Undo.RegisterCompleteObjectUndo(state,"Начать подгонку скелета");
            state.poses=Capture(target);state.animator=target.GetComponent<Animator>();state.originalAvatar=state.animator!=null?state.animator.avatar:null;state.animatorEnabled=state.animator!=null&&state.animator.enabled;state.assetFolder=folder;
            var rootInverse=target.transform.worldToLocalMatrix;
            state.surfaces=skins.Select(s=>new RigFittingState.Surface{renderer=s,original=s.sharedMesh,originalBounds=s.localBounds,anchorBounds=TransformBounds(rootInverse*s.transform.localToWorldMatrix,s.localBounds),anchor=s.bones.Select((b,i)=>rootInverse*b.localToWorldMatrix*s.sharedMesh.bindposes[i]).ToArray()}).ToArray();
            try
            {
                if(state.animator!=null){Undo.RecordObject(state.animator,"Приостановить Animator для подгонки");state.animator.enabled=false;}
                for(int i=0;i<state.surfaces.Length;i++)
                {
                    var entry=state.surfaces[i];entry.working=UnityEngine.Object.Instantiate(entry.original);AssetDatabase.CreateAsset(entry.working,folder+"/Surface_"+i+".asset");
                    Undo.RecordObject(entry.renderer,"Подгонка: копия меша");entry.renderer.sharedMesh=entry.working;PrefabUtility.RecordPrefabInstancePropertyModifications(entry.renderer);
                }
                state.pending=true;EditorUtility.SetDirty(state);PrefabUtility.RecordPrefabInstancePropertyModifications(state);EditorSceneManager.MarkSceneDirty(target.scene);Refresh(target);return state;
            }
            catch
            {
                foreach(var entry in state.surfaces)if(entry.renderer!=null){entry.renderer.sharedMesh=entry.original;entry.renderer.localBounds=entry.originalBounds;}
                Restore(state.poses);if(state.animator!=null)state.animator.enabled=state.animatorEnabled;Clear(state);AssetDatabase.DeleteAsset(folder);throw;
            }
        }
        public static void RecordMeshes(GameObject target)
        {
            var state=Begin(target);foreach(var e in state.surfaces)Undo.RegisterCompleteObjectUndo(e.working,"Подогнать суставы без деформации");
        }
        public static bool Refresh(GameObject target)
        {
            var state=target!=null?target.GetComponent<RigFittingState>():null;
            if(state==null||!state.pending)return false;
            if(state.animator!=null&&state.animator.enabled)state.animator.enabled=false;
            var rootMatrix=target.transform.localToWorldMatrix;
            bool changed=false;
            foreach(var e in state.surfaces)
            {
                if(e.renderer==null||e.working==null||e.renderer.sharedMesh!=e.working)continue;
                var bones=e.renderer.bones;if(bones.Length!=e.anchor.Length)throw new InvalidOperationException("Во время подгонки изменился список костей меша. Отмени подгонку и назначь кости заново.");
                var current=e.working.bindposes;
                var bindposes=new Matrix4x4[bones.Length];
                bool bindingChanged=current.Length!=bones.Length;
                for(int i=0;i<bones.Length;i++)
                {
                    if(bones[i]==null)throw new InvalidOperationException("Одна из костей меша удалена.");
                    bindposes[i]=bones[i].worldToLocalMatrix*rootMatrix*e.anchor[i];
                    if(!bindingChanged&&current[i]!=bindposes[i])bindingChanged=true;
                }
                var bounds=TransformBounds(e.renderer.transform.worldToLocalMatrix*rootMatrix,e.anchorBounds);
                if(bindingChanged)
                {
                    int shapeCount=e.working.blendShapeCount;
                    var shapeWeights=new float[shapeCount];
                    for(int i=0;i<shapeCount;i++)shapeWeights[i]=e.renderer.GetBlendShapeWeight(i);
                    e.working.bindposes=bindposes;
                    e.renderer.sharedMesh=null;
                    e.renderer.sharedMesh=e.working;
                    for(int i=0;i<shapeCount;i++)e.renderer.SetBlendShapeWeight(i,shapeWeights[i]);
                    e.renderer.localBounds=bounds;
                    EditorUtility.SetDirty(e.working);
                }
                else if(e.renderer.localBounds!=bounds)
                {
                    e.renderer.localBounds=bounds;
                    bindingChanged=true;
                }
                changed|=bindingChanged;
            }
            return changed;
        }
        public static void SaveWorking(GameObject target)
        {
            var state=target!=null?target.GetComponent<RigFittingState>():null;if(state==null||!state.pending)return;Refresh(target);foreach(var e in state.surfaces)if(e.working!=null)AssetDatabase.SaveAssetIfDirty(e.working);
        }
        static void Clear(RigFittingState state){state.pending=false;state.originalAvatar=null;state.poses=Array.Empty<RigFittingState.JointPose>();state.surfaces=Array.Empty<RigFittingState.Surface>();EditorUtility.SetDirty(state);PrefabUtility.RecordPrefabInstancePropertyModifications(state);}
        public static void Cancel(GameObject target)
        {
            ManualRigTools.RequireScene(target);var state=target.GetComponent<RigFittingState>();if(state==null||!state.pending)return;
            Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();Undo.RegisterCompleteObjectUndo(state,"Отменить подгонку");Undo.RecordObjects(state.poses.Where(p=>p.joint!=null).Select(p=>(UnityEngine.Object)p.joint).ToArray(),"Вернуть суставы");
            foreach(var e in state.surfaces)if(e.renderer!=null){Undo.RecordObject(e.renderer,"Вернуть исходный меш");e.renderer.sharedMesh=e.original;e.renderer.localBounds=e.originalBounds;PrefabUtility.RecordPrefabInstancePropertyModifications(e.renderer);}
            var rootPosition=target.transform.localPosition;var rootRotation=target.transform.localRotation;var rootScale=target.transform.localScale;
            Restore(state.poses);target.transform.localPosition=rootPosition;target.transform.localRotation=rootRotation;target.transform.localScale=rootScale;
            if(state.animator!=null){Undo.RecordObject(state.animator,"Вернуть Animator");state.animator.avatar=state.originalAvatar;state.animator.enabled=state.animatorEnabled;PrefabUtility.RecordPrefabInstancePropertyModifications(state.animator);}
            foreach(var p in state.poses)if(p.joint!=null)PrefabUtility.RecordPrefabInstancePropertyModifications(p.joint);Clear(state);Undo.CollapseUndoOperations(group);EditorSceneManager.MarkSceneDirty(target.scene);
        }
        public static void Apply(GameObject target)
        {
            ManualRigTools.RequireScene(target);Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();var state=Begin(target);Refresh(target);var pose=Capture(target);var animator=state.animator;Avatar avatar=null;
            if(animator!=null&&animator.avatar!=null&&animator.avatar.isHuman)
            {
                var description=animator.avatar.humanDescription;description.skeleton=pose.Select(p=>new SkeletonBone{name=p.joint.name,position=p.position,rotation=p.rotation,scale=p.scale}).ToArray();
                try{avatar=AvatarBuilder.BuildHumanAvatar(target,description);}finally{Restore(pose);}
                if(avatar==null||!avatar.isHuman||!avatar.isValid){if(avatar!=null)UnityEngine.Object.DestroyImmediate(avatar);throw new InvalidOperationException("Avatar не принял положение суставов. Тело сохранено неподвижным. Исправь суставы или отмени подгонку.");}
                try
                {
                    FittingPlaybackValidation.Check(target,state,avatar);
                }
                catch
                {
                    UnityEngine.Object.DestroyImmediate(avatar);
                    throw;
                }
                AssetDatabase.CreateAsset(avatar,AssetDatabase.GenerateUniqueAssetPath(state.assetFolder+"/Avatar.asset"));
            }
            Undo.RegisterCompleteObjectUndo(state,"Применить подгонку");if(animator!=null)Undo.RecordObject(animator,"Применить новый Avatar");Undo.RecordObjects(pose.Select(p=>(UnityEngine.Object)p.joint).ToArray(),"Сохранить положение скелета");
            try
            {
                if(avatar!=null){animator.avatar=avatar;animator.Rebind();}Restore(pose);Refresh(target);
                foreach(var e in state.surfaces)
                {
                    Undo.RecordObject(e.renderer,"Зафиксировать новую привязку");var bones=e.renderer.bones;var root=e.renderer.rootBone;var bounds=e.renderer.localBounds;
                    e.renderer.sharedMesh=null;e.renderer.bones=Array.Empty<Transform>();e.renderer.rootBone=null;e.renderer.bones=bones;e.renderer.rootBone=root;e.renderer.sharedMesh=e.working;e.renderer.localBounds=bounds;PrefabUtility.RecordPrefabInstancePropertyModifications(e.renderer);
                }
                Restore(pose);if(animator!=null){animator.enabled=state.animatorEnabled;PrefabUtility.RecordPrefabInstancePropertyModifications(animator);}
                foreach(var p in pose)PrefabUtility.RecordPrefabInstancePropertyModifications(p.joint);AdvancedSkeletonTools.CaptureTwistRest(target);Clear(state);Undo.CollapseUndoOperations(group);AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(target.scene);
            }
            catch
            {
                if(animator!=null){animator.avatar=state.originalAvatar;animator.enabled=false;}Restore(pose);Refresh(target);throw;
            }
        }
    }
}

namespace EasyCharacterAnimation
{
    internal static class FittingPlaybackValidation
    {
        internal static void Check(GameObject target, RigFittingState state, Avatar fittedAvatar)
        {
            if (!(state.animator?.runtimeAnimatorController is UnityEditor.Animations.AnimatorController controller)
                || controller.layers.Length==0 || state.surfaces.Length==0)
                return;

            var clips=controller.layers[0].stateMachine.states
                .Select(stateEntry=>stateEntry.state.motion as AnimationClip)
                .Where(clip=>clip!=null&&clip.humanMotion&&clip.length>.2f)
                .Distinct().Take(12).ToArray();
            if(clips.Length==0)return;
            var originalJoints=state.poses.Where(pose=>pose.joint!=null).ToDictionary(pose=>pose.joint);
            foreach(var surface in state.surfaces)
            {
                if(surface.renderer==null)continue;
                foreach(var bone in surface.renderer.bones)
                {
                    if(bone==null||!originalJoints.TryGetValue(bone,out var original))continue;
                    float length=original.position.magnitude;
                    if(length<.035f)continue;
                    float ratio=bone.localPosition.magnitude/length;
                    if(ratio<.45f||ratio>2.2f)
                        throw new InvalidOperationException("Новые суставы заметно растягивают меш в движении. Слишком сильно изменилась длина сегмента "+bone.name+". Черновик сохранён.");
                }
            }

            var baseline=UnityEngine.Object.Instantiate(target,target.transform.parent,false);
            var fitted=UnityEngine.Object.Instantiate(target,target.transform.parent,false);
            baseline.hideFlags=fitted.hideFlags=HideFlags.HideAndDontSave;
            var baked=new Mesh();
            try
            {
                var sourceTransforms=target.GetComponentsInChildren<Transform>(true);
                var oldTransforms=baseline.GetComponentsInChildren<Transform>(true);
                var newTransforms=fitted.GetComponentsInChildren<Transform>(true);
                var byTransform=sourceTransforms.Select((transform,index)=>(transform,index))
                    .ToDictionary(item=>item.transform,item=>item.index);
                var oldAnimator=baseline.GetComponent<Animator>();
                var newAnimator=fitted.GetComponent<Animator>();
                oldAnimator.avatar=state.originalAvatar;
                newAnimator.avatar=fittedAvatar;
                oldAnimator.enabled=true;
                newAnimator.enabled=true;
                oldAnimator.Rebind();
                newAnimator.Rebind();
                for(int i=0;i<sourceTransforms.Length;i++)
                {
                    var source=sourceTransforms[i];
                    var destination=newTransforms[i];
                    destination.localPosition=source.localPosition;
                    destination.localRotation=source.localRotation;
                    destination.localScale=source.localScale;
                }
                foreach(var item in state.poses)
                {
                    if(item.joint==null||!byTransform.TryGetValue(item.joint,out int index))continue;
                    oldTransforms[index].localPosition=item.position;
                    oldTransforms[index].localRotation=item.rotation;
                    oldTransforms[index].localScale=item.scale;
                }
                foreach(var surface in state.surfaces)
                {
                    if(surface.renderer==null||surface.original==null)continue;
                    int index=byTransform[surface.renderer.transform];
                    oldTransforms[index].GetComponent<SkinnedMeshRenderer>().sharedMesh=surface.original;
                }

                var oldPose=RigFittingTools.Capture(baseline);
                var newPose=RigFittingTools.Capture(fitted);
                foreach(var surface in state.surfaces)
                {
                    if(surface.renderer==null||surface.working==null||!surface.working.isReadable)continue;
                    int index=byTransform[surface.renderer.transform];
                    var oldSkin=oldTransforms[index].GetComponent<SkinnedMeshRenderer>();
                    var newSkin=newTransforms[index].GetComponent<SkinnedMeshRenderer>();
                    RigFittingTools.Restore(oldPose);
                    RigFittingTools.Restore(newPose);
                    oldSkin.BakeMesh(baked,true);
                    var oldRest=baked.vertices;
                    newSkin.BakeMesh(baked,true);
                    var newRest=baked.vertices;
                    var triangles=surface.working.triangles;
                    int stride=Mathf.Max(1,triangles.Length/3/16000);
                    var edges=new List<(int a,int b,float oldLength,float newLength)>();
                    for(int i=0;i+2<triangles.Length;i+=3*stride)
                    {
                        for(int side=0;side<3;side++)
                        {
                            int a=triangles[i+side],b=triangles[i+(side+1)%3];
                            float oldLength=Vector3.Distance(oldRest[a],oldRest[b]);
                            float newLength=Vector3.Distance(newRest[a],newRest[b]);
                            if(oldLength>.002f&&newLength>.002f)edges.Add((a,b,oldLength,newLength));
                        }
                    }
                    if(edges.Count==0)continue;
                    foreach(var clip in clips)
                    {
                        foreach(float phase in new[]{.15f,.45f,.75f})
                        {
                            RigFittingTools.Restore(oldPose);
                            RigFittingTools.Restore(newPose);
                            clip.SampleAnimation(baseline,clip.length*phase);
                            clip.SampleAnimation(fitted,clip.length*phase);
                            oldSkin.BakeMesh(baked,true);
                            var oldVertices=baked.vertices;
                            newSkin.BakeMesh(baked,true);
                            var newVertices=baked.vertices;
                            int oldStretch=0,newStretch=0,oldCompression=0,newCompression=0;
                            foreach(var edge in edges)
                            {
                                float originalRatio=Vector3.Distance(oldVertices[edge.a],oldVertices[edge.b])/edge.oldLength;
                                float fittedRatio=Vector3.Distance(newVertices[edge.a],newVertices[edge.b])/edge.newLength;
                                if(originalRatio>1.5f)oldStretch++;
                                else if(originalRatio<.60f)oldCompression++;
                                if(fittedRatio>1.5f)newStretch++;
                                else if(fittedRatio<.60f)newCompression++;
                            }
                            if(newCompression>oldCompression*1.35f+edges.Count*.002f)
                                throw new InvalidOperationException("После подгонки поверхность сжимается сильнее в движении («"+clip.name+"»). Уточни суставы или отмени подгонку. Черновик сохранён.");
                            if(newStretch>oldStretch*1.5f+edges.Count*.003f)
                                throw new InvalidOperationException("Новые суставы заметно растягивают меш в движении. Уточни положение суставов или восстанови подгонку. Черновик сохранён.");
                        }
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(baseline);
                UnityEngine.Object.DestroyImmediate(fitted);
                UnityEngine.Object.DestroyImmediate(baked);
            }
        }
    }
}
