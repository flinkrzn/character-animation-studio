using System;
using System.Collections.Generic;
using UnityEngine;

namespace EasyCharacterAnimation
{
    [Serializable] public sealed class RigTwist
    {
        public Transform bone, driver, end;
        public float fraction=.5f;
        public Quaternion restDriver=Quaternion.identity;
        public Quaternion restBone=Quaternion.identity;
        public Vector3 axis=Vector3.right;
    }
    [Serializable] public sealed class RigBend
    {
        public HumanBodyBones role;
        public Vector3 direction=Vector3.forward;
    }
    [DefaultExecutionOrder(150), DisallowMultipleComponent]
    public sealed class SkeletonRigDefinition : MonoBehaviour
    {
        public List<Transform> extraWeightedBones=new List<Transform>();
        public List<RigTwist> twists=new List<RigTwist>();
        public List<RigBend> bends=new List<RigBend>();
        public bool distributeTwist=true;
        void LateUpdate(){if(distributeTwist)SolveTwist();}
        public void SolveTwist()
        {
            foreach(var t in twists)
            {
                if(t.bone==null||t.driver==null||t.bone.parent!=t.driver)continue;
                var delta=Quaternion.Inverse(t.restDriver)*t.driver.localRotation;
                var axis=t.axis.normalized;var v=new Vector3(delta.x,delta.y,delta.z);
                var projection=Vector3.Project(v,axis);
                var twist=new Quaternion(projection.x,projection.y,projection.z,delta.w);
                float length=Mathf.Sqrt(twist.x*twist.x+twist.y*twist.y+twist.z*twist.z+twist.w*twist.w);
                twist=length<.00001f?Quaternion.identity:new Quaternion(twist.x/length,twist.y/length,twist.z/length,twist.w/length);
                t.bone.localRotation=Quaternion.Inverse(twist)*Quaternion.Slerp(Quaternion.identity,twist,t.fraction)*t.restBone;
            }
        }
    }
    public enum RigNaming { Unity, Mixamo, MannyQuinn, Custom }
    [Serializable] public sealed class RigProfileBone
    {
        public string name;
        public int parent=-1, role=-1;
        public Vector3 position, scale=Vector3.one;
        public Quaternion rotation=Quaternion.identity;
        public bool weighted;
    }
    [Serializable] public sealed class RigProfileTwist
    {
        public int bone,driver,end;
        public float fraction;
        public Vector3 axis;
        public Quaternion restDriver;
        public Quaternion restBone=Quaternion.identity;
    }
    [Serializable] public sealed class AnatomicalPoint
    {
        public HumanBodyBones role;
        public Vector3 localPosition;
    }
}
