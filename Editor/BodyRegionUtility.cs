using System;
using System.Linq;
using UnityEngine;
namespace EasyCharacterAnimation
{
    public static class BodyRegionUtility
    {
        static bool Branch(Transform bone,Transform root) => root!=null && (bone==root || bone.IsChildOf(root));
        public static bool TransformIncluded(GameObject character,string path,BodyRegion region)
        {
            if(region==BodyRegion.FullBody)return true;
            if(string.IsNullOrEmpty(path))return false;
            var bone=character.transform.Find(path);
            if(bone==null)return false;
            Transform leftArm=null,rightArm=null,leftLeg=null,rightLeg=null,head=null,spine=null;
            if(MotionBuilder.HasHuman(character))
            {
                var a=character.GetComponent<Animator>();
                if(region==BodyRegion.LeftFingers||region==BodyRegion.RightFingers)
                {
                    string side=region==BodyRegion.LeftFingers?"Left":"Right";
                    for(int i=0;i<(int)HumanBodyBones.LastBone;i++){var role=(HumanBodyBones)i;string name=role.ToString();if(name.StartsWith(side,StringComparison.Ordinal)&&(name.Contains("Proximal")||name.Contains("Intermediate")||name.Contains("Distal"))&&Branch(bone,a.GetBoneTransform(role)))return true;}return false;
                }
                leftArm=a.GetBoneTransform(HumanBodyBones.LeftShoulder)??a.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                rightArm=a.GetBoneTransform(HumanBodyBones.RightShoulder)??a.GetBoneTransform(HumanBodyBones.RightUpperArm);
                leftLeg=a.GetBoneTransform(HumanBodyBones.LeftUpperLeg);rightLeg=a.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                head=a.GetBoneTransform(HumanBodyBones.Neck)??a.GetBoneTransform(HumanBodyBones.Head);spine=a.GetBoneTransform(HumanBodyBones.Spine);
            }
            else
            {
                var rig=character.GetComponent<CharacterAnimationRig>();
                if(rig!=null){leftArm=rig.leftArm;rightArm=rig.rightArm;leftLeg=rig.leftLeg;rightLeg=rig.rightLeg;head=rig.head;}
            }
            bool left=Branch(bone,leftArm),right=Branch(bone,rightArm),legs=Branch(bone,leftLeg)||Branch(bone,rightLeg);
            if(leftArm!=null||rightArm!=null||leftLeg!=null||rightLeg!=null||head!=null)
            {
                switch(region)
                {
                    case BodyRegion.LeftArm:return left;
                    case BodyRegion.RightArm:return right;
                    case BodyRegion.Arms:return left||right;
                    case BodyRegion.Legs:return legs;
                    case BodyRegion.Head:return Branch(bone,head);
                    case BodyRegion.UpperBody:if(spine!=null)return Branch(bone,spine);break;
                }
            }
            // Match path segments rather than the full path: "Armature/LeftLeg" is not an arm.
            return path.Split('/').Any(n=>!n.Contains("Armature",StringComparison.OrdinalIgnoreCase)&&AuthoringTools.InRegion(region,n));
        }
    }
}
