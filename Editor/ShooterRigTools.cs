using System;
using System.Linq;
using UnityEngine;
using UnityEditor;
namespace EasyCharacterAnimation
{
    public static class ShooterRigTools
    {
        public static ShooterAnimationRig Create(GameObject character)
        {
            ManualRigTools.RequireScene(character);var rig=character.GetComponent<ShooterAnimationRig>();if(rig!=null)return rig;var a=character.GetComponent<Animator>();if(a==null||!a.isHuman)throw new InvalidOperationException("Нужен Humanoid Avatar.");
            rig=Undo.AddComponent<ShooterAnimationRig>(character);rig.thirdPerson=character.GetComponent<CharacterAnimationPlayer>();rig.head=a.GetBoneTransform(HumanBodyBones.Head);rig.chest=a.GetBoneTransform(HumanBodyBones.Chest);rig.leftHand=a.GetBoneTransform(HumanBodyBones.LeftHand);rig.rightHand=a.GetBoneTransform(HumanBodyBones.RightHand);rig.aimWeight=0;return rig;
        }
        public static int FitFingers(GameObject character,GameObject weapon,float maxCurl=85)
        {
            ManualRigTools.RequireScene(character);if(weapon==null)throw new InvalidOperationException("Выбери оружие с коллайдерами рукоятки.");var colliders=weapon.GetComponentsInChildren<Collider>().Where(c=>c.enabled&&!c.isTrigger).ToArray();if(colliders.Length==0)throw new InvalidOperationException("На рукоятке нужны коллайдеры.");
            var a=character.GetComponent<Animator>();if(a==null||!a.isHuman)throw new InvalidOperationException("Нужен Humanoid с пальцами.");int count=0;
            foreach(string side in new[]{"Left","Right"})foreach(string digit in new[]{"Thumb","Index","Middle","Ring","Little"})foreach(string segment in new[]{"Proximal","Intermediate","Distal"})
            {
                var role=(HumanBodyBones)Enum.Parse(typeof(HumanBodyBones),side+digit+segment);var bone=a.GetBoneTransform(role);if(bone==null)continue;var tip=bone.childCount>0?bone.GetChild(0):null;if(tip==null)continue;
                var rest=bone.localRotation;var best=rest;float closest=float.MaxValue;
                for(int step=0;step<=24;step++)
                {
                    bone.localRotation=rest*Quaternion.AngleAxis(maxCurl*step/24,side=="Left"?Vector3.forward:Vector3.back);float distance=colliders.Min(c=>Vector3.Distance(tip.position,c.ClosestPoint(tip.position)));if(distance<closest){closest=distance;best=bone.localRotation;}if(distance<.002f)break;
                }
                bone.localRotation=rest;Undo.RecordObject(bone,"Подогнать пальцы к рукоятке");bone.localRotation=best;count++;
            }
            return count;
        }
    }
}
