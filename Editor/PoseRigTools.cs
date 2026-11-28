using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace EasyCharacterAnimation
{
    public static class PoseRigTools
    {
        public static CharacterPoseRig Create(GameObject character)
        {
            ManualRigTools.RequireScene(character);var existing=character.GetComponent<CharacterPoseRig>();if(existing!=null)return existing;
            var a=character.GetComponent<Animator>();var map=character.GetComponent<HumanoidBoneMap>();
            Transform Bone(HumanBodyBones role)=>map!=null&&map.Get(role)!=null?map.Get(role):a!=null&&a.isHuman?a.GetBoneTransform(role):null;
            foreach(var role in new[]{HumanBodyBones.Hips,HumanBodyBones.LeftUpperArm,HumanBodyBones.LeftLowerArm,HumanBodyBones.LeftHand,HumanBodyBones.RightUpperArm,HumanBodyBones.RightLowerArm,HumanBodyBones.RightHand,HumanBodyBones.LeftUpperLeg,HumanBodyBones.LeftLowerLeg,HumanBodyBones.LeftFoot,HumanBodyBones.RightUpperLeg,HumanBodyBones.RightLowerLeg,HumanBodyBones.RightFoot})
                if(Bone(role)==null)throw new InvalidOperationException("Назначь роль "+ManualRigTools.Label(role)+" через вкладку «Привязка».");
            var rig=Undo.AddComponent<CharacterPoseRig>(character);var controls=new GameObject("Pose Controls").transform;controls.SetParent(character.transform,false);Undo.RegisterCreatedObjectUndo(controls.gameObject,"Создать IK-контролы");
            Transform Handle(string name,Vector3 position,Quaternion rotation,bool hint=false)
            {
                var t=new GameObject(name).transform;t.SetParent(controls,false);t.SetPositionAndRotation(position,rotation);t.gameObject.AddComponent<PoseHandle>().hint=hint;return t;
            }
            rig.hips=Bone(HumanBodyBones.Hips);rig.bodyTarget=Handle("Body • Таз",rig.hips.position,rig.hips.rotation);
            foreach(var role in new[]{HumanBodyBones.Spine,HumanBodyBones.Chest,HumanBodyBones.UpperChest}){var b=Bone(role);if(b!=null)rig.spine.Add(new PoseSpineLink{bone=b,reference=b.localRotation});}
            var data=character.GetComponent<SkeletonRigDefinition>();
            foreach(string side in new[]{"Left","Right"})foreach(bool arm in new[]{true,false})
            {
                HumanBodyBones Role(string suffix)=>(HumanBodyBones)Enum.Parse(typeof(HumanBodyBones),side+suffix);
                var role=Role(arm?"UpperArm":"UpperLeg");var upper=Bone(role);var lower=Bone(Role(arm?"LowerArm":"LowerLeg"));var tip=Bone(Role(arm?"Hand":"Foot"));
                string label=(side=="Left"?"Левая ":"Правая ")+(arm?"кисть":"стопа");
                var direction=data?.bends.FirstOrDefault(b=>b.role==role)?.direction??(arm?Vector3.back:Vector3.forward);
                var limb=new PoseLimb{label=label,arm=arm,upper=upper,lower=lower,tip=tip,target=Handle(label,tip.position,tip.rotation),hint=Handle(label+" • сгиб",lower.position+character.transform.TransformDirection(direction.normalized)*Vector3.Distance(upper.position,tip.position)*.4f,Quaternion.identity,true)};
                rig.limbs.Add(limb);limb.Match();
            }
            rig.ikEnabled=false;rig.blend=0;EditorSceneManager.MarkSceneDirty(character.scene);return rig;
        }
        public static Transform[] Controls(CharacterPoseRig rig)=>rig==null?Array.Empty<Transform>():rig.GetComponentsInChildren<PoseHandle>(true).Select(h=>h.transform).ToArray();
    }
}
