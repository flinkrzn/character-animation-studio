using System;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
namespace EasyCharacterAnimation
{
    public static class WeaponIKSetup
    {
        public static void AddLayer(AnimatorController controller)
        {
            var existing=controller.layers;
            for(int index=0;index<existing.Length;index++)
                if(existing[index].name==TwoHandWeaponIK.LayerName)
                {
                    if(!existing[index].iKPass || index!=existing.Length-1)
                        throw new InvalidOperationException("Слой ECA_WeaponIK должен быть последним, с IK Pass. Пересоздай контроллер через Studio.");
                    if(!HandsOnly(existing[index].avatarMask)){Undo.RegisterCompleteObjectUndo(controller,"Ограничить слой IK руками");existing[index].avatarMask=CreateMask(controller);controller.layers=existing;EditorUtility.SetDirty(controller);}
                    return;
                }
            controller.AddLayer(TwoHandWeaponIK.LayerName);
            var machine=controller.layers[controller.layers.Length-1].stateMachine;
            machine.defaultState=machine.AddState("NoWeapon");machine.defaultState.writeDefaultValues=false;
            Undo.RegisterCompleteObjectUndo(controller,"Настроить IK Pass");
            var layers=controller.layers;var last=layers[layers.Length-1];last.iKPass=true;last.defaultWeight=1;last.avatarMask=CreateMask(controller);
            controller.layers=layers;
            EditorUtility.SetDirty(controller);
        }
        static AvatarMask CreateMask(AnimatorController controller)
        {
            var mask=new AvatarMask{name="Weapon IK hands only"};
            for(int part=0;part<(int)AvatarMaskBodyPart.LastBodyPart;part++)mask.SetHumanoidBodyPartActive((AvatarMaskBodyPart)part,false);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftHandIK,true);mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightHandIK,true);
            mask.transformCount=1;mask.SetTransformPath(0,"");mask.SetTransformActive(0,false);AssetDatabase.AddObjectToAsset(mask,controller);return mask;
        }
        public static bool HandsOnly(AvatarMask mask)
        {
            if(mask==null||mask.transformCount!=1||mask.GetTransformPath(0)!=""||mask.GetTransformActive(0))return false;
            for(int part=0;part<(int)AvatarMaskBodyPart.LastBodyPart;part++)
                if(mask.GetHumanoidBodyPartActive((AvatarMaskBodyPart)part)!=(part==(int)AvatarMaskBodyPart.LeftHandIK||part==(int)AvatarMaskBodyPart.RightHandIK))return false;
            return true;
        }
        public static WeaponGrip Targets(GameObject character,GameObject weapon)
        {
            if(!MotionBuilder.HasHuman(character))throw new InvalidOperationException("Двуручный IK доступен для Humanoid Avatar.");
            if(weapon==null||EditorUtility.IsPersistent(weapon))throw new InvalidOperationException("Выбери экземпляр оружия в сцене, прикреплённый к правой кисти.");
            var animator=character.GetComponent<Animator>();var right=animator.GetBoneTransform(HumanBodyBones.RightHand);
            if(right==null||!weapon.transform.IsChildOf(right))throw new InvalidOperationException("Сначала прикрепи предмет к правой кисти через сокет.");
            Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Создать точки хвата");
            var grip=weapon.GetComponent<WeaponGrip>();if(grip==null)grip=Undo.AddComponent<WeaponGrip>(weapon);Undo.RecordObject(grip,"Точки хвата");
            var left=animator.GetBoneTransform(HumanBodyBones.LeftHand);var elbow=animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            if(grip.leftHandTarget==null)
            {
                var go=new GameObject("LeftHandGrip");Undo.RegisterCreatedObjectUndo(go,"Точка левой кисти");go.transform.SetParent(weapon.transform,false);
                go.transform.SetPositionAndRotation(left.position,left.rotation);grip.leftHandTarget=go.transform;
            }
            if(grip.leftElbowHint==null)
            {
                var go=new GameObject("LeftElbowHint");Undo.RegisterCreatedObjectUndo(go,"Направление локтя");go.transform.SetParent(weapon.transform,false);
                go.transform.position=elbow.position+character.transform.forward*animator.humanScale*.2f;grip.leftElbowHint=go.transform;
            }
            PrefabUtility.RecordPrefabInstancePropertyModifications(grip);Undo.CollapseUndoOperations(group);return grip;
        }
        public static TwoHandWeaponIK Configure(GameObject character,WeaponGrip grip)
        {
            if(Application.isPlaying||AnimationMode.InAnimationMode())throw new InvalidOperationException("Останови Play и предпросмотр.");
            if(!MotionBuilder.HasHuman(character))throw new InvalidOperationException("Нужен Humanoid Avatar.");
            if(grip==null||grip.leftHandTarget==null)throw new InvalidOperationException("Создай и настрой точки хвата.");
            var animator=character.GetComponent<Animator>();var original=animator.runtimeAnimatorController as AnimatorController;
            var right=animator.GetBoneTransform(HumanBodyBones.RightHand);
            if(right==null||!grip.transform.IsChildOf(right))throw new InvalidOperationException("Предмет должен быть прикреплён к правой кисти этого персонажа.");
            if(original==null)throw new InvalidOperationException("Сначала примени библиотеку Studio. AnimatorOverrideController здесь не поддерживается.");
            bool ready=original.layers.Length>0&&original.layers[original.layers.Length-1].name==TwoHandWeaponIK.LayerName&&original.layers[original.layers.Length-1].iKPass&&HandsOnly(original.layers[original.layers.Length-1].avatarMask);
            AnimatorController controller=original;
            if(!ready)
            {
                MotionBuilder.EnsureFolder();string path=AssetDatabase.GenerateUniqueAssetPath(MotionBuilder.Output+"/WeaponIK.controller");
                if(!AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(original),path))throw new InvalidOperationException("Не удалось скопировать контроллер.");
                controller=AssetDatabase.LoadAssetAtPath<AnimatorController>(path);AddLayer(controller);
            }
            else AddLayer(controller);
            AssetDatabase.SaveAssets();
            // The assets remain available on Undo; only the scene assignment is reverted.
            Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Настроить двуручный хват");
            if(!ready)
            {
                Undo.RecordObject(animator,"Контроллер IK");animator.runtimeAnimatorController=controller;
                var player=character.GetComponent<CharacterAnimationPlayer>();if(player!=null&&player.generatedController==original){Undo.RecordObject(player,"Контроллер проигрывателя");player.generatedController=controller;PrefabUtility.RecordPrefabInstancePropertyModifications(player);}
                PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
            }
            var ik=character.GetComponent<TwoHandWeaponIK>();if(ik==null)ik=Undo.AddComponent<TwoHandWeaponIK>(character);Undo.RecordObject(ik,"Назначить хват");ik.animator=animator;ik.weapon=grip;ik.enabled=true;
            PrefabUtility.RecordPrefabInstancePropertyModifications(ik);Undo.CollapseUndoOperations(group);AssetDatabase.SaveAssets();return ik;
        }
    }
}
