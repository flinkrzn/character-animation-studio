using System;
using System.Linq;
using UnityEngine;
using UnityEditor;
namespace EasyCharacterAnimation
{
    public static class CharacterPhysicsTools
    {
        public static CharacterPhysicsRig Create(GameObject character,float mass=75)
        {
            ManualRigTools.RequireScene(character);var existing=character.GetComponent<CharacterPhysicsRig>();if(existing!=null)return existing;
            var animator=character.GetComponent<Animator>();if(animator==null||!animator.isHuman)throw new InvalidOperationException("Нужен Humanoid Avatar.");
            var roles=new[]{HumanBodyBones.Hips,HumanBodyBones.Chest,HumanBodyBones.Head,HumanBodyBones.LeftUpperArm,HumanBodyBones.LeftLowerArm,HumanBodyBones.LeftHand,HumanBodyBones.RightUpperArm,HumanBodyBones.RightLowerArm,HumanBodyBones.RightHand,HumanBodyBones.LeftUpperLeg,HumanBodyBones.LeftLowerLeg,HumanBodyBones.LeftFoot,HumanBodyBones.RightUpperLeg,HumanBodyBones.RightLowerLeg,HumanBodyBones.RightFoot};
            if(roles.Any(r=>animator.GetBoneTransform(r)==null))throw new InvalidOperationException("Для физического шаблона нужны таз, грудь, голова и полные цепочки рук/ног.");
            var rig=Undo.AddComponent<CharacterPhysicsRig>(character);var root=new GameObject("Physics Bodies").transform;root.SetParent(character.transform,false);root.localScale=new Vector3(1/character.transform.lossyScale.x,1/character.transform.lossyScale.y,1/character.transform.lossyScale.z);Undo.RegisterCreatedObjectUndo(root.gameObject,"Создать ragdoll");
            float height=ManualRigTools.ModelBounds(character).size.y;
            foreach(var role in roles)
            {
                var bone=animator.GetBoneTransform(role);var next=bone.Cast<Transform>().FirstOrDefault(t=>t.GetComponent<AttachmentSocket>()==null&&!t.name.Contains("twist"));
                float length=next!=null?Vector3.Distance(bone.position,next.position):height*.07f;
                length=Mathf.Clamp(length,height*.04f,height*.22f);
                var direction=next!=null?(next.position-bone.position).normalized:role.ToString().Contains("Foot")?character.transform.forward:role.ToString().Contains("Hand")&&bone.parent!=null?(bone.position-bone.parent.position).normalized:character.transform.up;
                var body=new GameObject("Physics • "+role).transform;body.SetParent(root,false);body.SetPositionAndRotation(bone.position,Quaternion.FromToRotation(Vector3.up,direction));
                var rb=body.gameObject.AddComponent<Rigidbody>();rb.mass=Mathf.Max(.1f,mass/roles.Length);rb.isKinematic=true;rb.interpolation=RigidbodyInterpolation.Interpolate;rb.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;rb.solverIterations=12;rb.maxDepenetrationVelocity=3;
                var shape=body.gameObject.AddComponent<CapsuleCollider>();shape.direction=1;shape.radius=height*(role==HumanBodyBones.Hips||role==HumanBodyBones.Chest?.065f:role==HumanBodyBones.Head?.055f:.027f);shape.height=Mathf.Max(shape.radius*2,length*.85f);shape.center=Vector3.up*length*.5f;
                var parent=rig.parts.LastOrDefault(p=>bone.IsChildOf(p.bone));if(parent==null&&rig.parts.Count>0)parent=rig.parts[0];
                CharacterJoint joint=null;if(parent!=null){joint=body.gameObject.AddComponent<CharacterJoint>();joint.connectedBody=parent.body;joint.autoConfigureConnectedAnchor=false;joint.anchor=Vector3.zero;joint.connectedAnchor=parent.body.transform.InverseTransformPoint(bone.position);joint.axis=Vector3.right;joint.swingAxis=Vector3.forward;joint.lowTwistLimit=new SoftJointLimit{limit=-30};joint.highTwistLimit=new SoftJointLimit{limit=30};joint.swing1Limit=new SoftJointLimit{limit=45};joint.swing2Limit=new SoftJointLimit{limit=30};joint.enableProjection=true;joint.enableCollision=false;}
                rig.parts.Add(new PhysicsBone{bone=bone,body=rb,shape=shape,joint=joint,boneOffset=Quaternion.Inverse(body.rotation)*bone.rotation});
            }
            rig.suspendDuringRagdoll=character.GetComponents<Behaviour>().Where(b=>b is CharacterPoseRig||b is TwoHandWeaponIK).ToArray();
            Undo.RecordObject(rig,"Настроить физику персонажа");EditorUtility.SetDirty(rig);return rig;
        }
    }
}
