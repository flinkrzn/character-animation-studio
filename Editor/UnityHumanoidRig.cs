using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace EasyCharacterAnimation
{
    public static class UnityHumanoidRig
    {
        public static bool IsMirrored(GameObject target)
        {
            if(target==null||!MotionBuilder.HasHuman(target))return false;
            var a=target.GetComponent<Animator>();var left=a.GetBoneTransform(HumanBodyBones.LeftUpperArm);var right=a.GetBoneTransform(HumanBodyBones.RightUpperArm);
            if(left==null||right==null)return false;
            var reference=a.avatar.humanDescription.skeleton.GroupBy(b=>b.name).ToDictionary(g=>g.Key,g=>g.First());
            Func<Transform,Matrix4x4> matrix=null;matrix=t=>
            {
                if(t==null||t==target.transform)return Matrix4x4.identity;
                var local=reference.TryGetValue(t.name,out var b)?Matrix4x4.TRS(b.position,b.rotation,b.scale):Matrix4x4.TRS(t.localPosition,t.localRotation,t.localScale);
                return matrix(t.parent)*local;
            };
            return matrix(right).MultiplyPoint3x4(Vector3.zero).x<matrix(left).MultiplyPoint3x4(Vector3.zero).x;
        }
        static void Require(GameObject target)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode||AnimationMode.InAnimationMode())throw new InvalidOperationException("Останови Play и предпросмотр.");
            if(target==null||EditorUtility.IsPersistent(target)||!MotionBuilder.HasHuman(target))throw new InvalidOperationException("Выбери Humanoid-персонажа в сцене.");
        }
        public static bool FixSides(GameObject target)
        {
            Require(target);if(!IsMirrored(target))return false;
            var a=target.GetComponent<Animator>();var description=a.avatar.humanDescription;
            if(description.human.Any(h=>h.boneName!=h.humanName))throw new InvalidOperationException("Эта команда исправляет автоскелет плагина. Для импортированного рига настрой соответствие в Rig → Configure.");
            var transforms=target.GetComponentsInChildren<Transform>(true);
            if(transforms.GroupBy(t=>t.name).Any(g=>g.Count()>1))throw new InvalidOperationException("Для исправления нужны уникальные имена костей и объектов внутри персонажа.");
            var oldPose=transforms.ToDictionary(t=>t,t=>(t.localPosition,t.localRotation,t.localScale));
            var renamed=description.human.Where(h=>h.humanName.StartsWith("Left")||h.humanName.StartsWith("Right")).ToDictionary(h=>transforms.Single(t=>t.name==h.boneName),h=>Swap(h.boneName));
            var leftHand=a.GetBoneTransform(HumanBodyBones.LeftHand);var rightHand=a.GetBoneTransform(HumanBodyBones.RightHand);
            var sockets=target.GetComponentsInChildren<AttachmentSocket>(true).Where(s=>s.transform.parent==leftHand||s.transform.parent==rightHand).Select(s=>(s.transform,s.transform.parent==leftHand?rightHand:leftHand,s.transform.localPosition,s.transform.localRotation,s.transform.localScale)).ToArray();
            MotionBuilder.EnsureFolder();Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Исправить стороны Unity Humanoid");
            Avatar avatar=null;bool committed=false;
            try
            {
                Undo.RegisterCompleteObjectUndo(transforms.Select(t=>(UnityEngine.Object)t.gameObject).ToArray(),"Имена костей");
                Undo.RecordObject(a,"Исправить Avatar");
                foreach(var item in renamed)item.Key.name="ECA_SideSwap_"+Guid.NewGuid().ToString("N");
                foreach(var item in renamed)item.Key.name=item.Value;
                // Naming and semantic mapping change together; skin indices and bind matrices stay intact.
                description.skeleton=transforms.Select(t=>new SkeletonBone{name=t.name,position=t.localPosition,rotation=t.localRotation,scale=t.localScale}).ToArray();
                avatar=AvatarBuilder.BuildHumanAvatar(target,description);
                if(!avatar.isValid||!avatar.isHuman)throw new InvalidOperationException("Не удалось исправить Avatar. Изменения отменены.");
                avatar.name="Unity Humanoid • +Z forward";
                AssetDatabase.CreateAsset(avatar,AssetDatabase.GenerateUniqueAssetPath(MotionBuilder.Output+"/CorrectedHumanoidAvatar.asset"));a.avatar=avatar;a.Rebind();
                foreach(var item in oldPose){item.Key.localPosition=item.Value.Item1;item.Key.localRotation=item.Value.Item2;item.Key.localScale=item.Value.Item3;}
                foreach(var socket in sockets){Undo.SetTransformParent(socket.Item1,socket.Item2,"Сохранить сторону крепления");Undo.RecordObject(socket.Item1,"Положение крепления в кисти");socket.Item1.localPosition=socket.Item3;socket.Item1.localRotation=socket.Item4;socket.Item1.localScale=socket.Item5;}
                var rig=target.GetComponent<CharacterAnimationRig>();
                if(rig!=null){Undo.RecordObject(rig,"Обновить стороны рига");rig.leftArm=a.GetBoneTransform(HumanBodyBones.LeftUpperArm);rig.rightArm=a.GetBoneTransform(HumanBodyBones.RightUpperArm);rig.leftLeg=a.GetBoneTransform(HumanBodyBones.LeftUpperLeg);rig.rightLeg=a.GetBoneTransform(HumanBodyBones.RightUpperLeg);PrefabUtility.RecordPrefabInstancePropertyModifications(rig);}
                foreach(var t in transforms){PrefabUtility.RecordPrefabInstancePropertyModifications(t);PrefabUtility.RecordPrefabInstancePropertyModifications(t.gameObject);}
                PrefabUtility.RecordPrefabInstancePropertyModifications(a);EditorSceneManager.MarkSceneDirty(target.scene);Undo.CollapseUndoOperations(group);AssetDatabase.SaveAssets();committed=true;return true;
            }
            finally
            {
                if(!committed){Undo.RevertAllDownToGroup(group);if(avatar!=null&&!EditorUtility.IsPersistent(avatar))UnityEngine.Object.DestroyImmediate(avatar);}
            }
        }
        static string Swap(string name)=>name.StartsWith("Left",StringComparison.Ordinal)?"Right"+name.Substring(4):"Left"+name.Substring(5);
        public static void ReferencePose(GameObject target)
        {
            Require(target);var description=target.GetComponent<Animator>().avatar.humanDescription;
            var transforms=target.GetComponentsInChildren<Transform>(true).Where(t=>t!=target.transform).ToArray();
            var lookup=description.skeleton.ToDictionary(b=>b.name);Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();Undo.RegisterCompleteObjectUndo(transforms.Cast<UnityEngine.Object>().ToArray(),"Вернуть T-позу Avatar");
            foreach(var t in transforms)if(lookup.TryGetValue(t.name,out var bone)){t.localPosition=bone.position;t.localRotation=bone.rotation;t.localScale=bone.scale;PrefabUtility.RecordPrefabInstancePropertyModifications(t);}
            Undo.CollapseUndoOperations(group);EditorSceneManager.MarkSceneDirty(target.scene);SceneView.RepaintAll();
        }
    }
}
