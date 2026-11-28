using System;
using System.Collections.Generic;
using UnityEngine;
namespace EasyCharacterAnimation
{
    [Serializable] public sealed class SecondaryBone
    {
        [InspectorName("Кость")] public Transform bone;
        [InspectorName("Направление кончика")] public Vector3 tip=Vector3.up*.15f;
        [InspectorName("Жёсткость")] public float stiffness=50;
        [InspectorName("Затухание")] public float damping=10;
        [InspectorName("Предел угла, °")] public float maxAngle=25;
        [NonSerialized] public Vector3 position,velocity;
        [NonSerialized] public bool initialized;
        [NonSerialized] public Quaternion baseline;
    }
    [DefaultExecutionOrder(220)] public sealed class SecondaryMotionRig : MonoBehaviour
    {
        [InspectorName("Пружины костей")] public List<SecondaryBone> bones=new List<SecondaryBone>();
        [InspectorName("Сила тяжести")] public Vector3 gravity=new Vector3(0,-1,0);
        [InspectorName("Влияние"),Range(0,1)]public float weight=1;
        void OnEnable(){foreach(var b in bones)b.initialized=false;}
        void Update(){foreach(var b in bones)if(b.initialized&&b.bone!=null)b.bone.localRotation=b.baseline;}
        void LateUpdate()
        {
            float dt=Mathf.Min(Time.deltaTime,.04f);
            foreach(var b in bones)if(b.bone!=null&&b.tip.sqrMagnitude>.000001f)
            {
                b.baseline=b.bone.localRotation;
                var target=b.bone.TransformPoint(b.tip);
                if(!b.initialized||Vector3.Distance(target,b.position)>2){b.position=target;b.velocity=Vector3.zero;b.initialized=true;}
                for(int i=0;i<4;i++){float step=dt/4;b.velocity+=((target-b.position)*Mathf.Max(0,b.stiffness)+gravity-b.velocity*Mathf.Max(0,b.damping))*step;b.position+=b.velocity*step;}
                var origin=b.bone.position;var from=target-origin;var to=b.position-origin;if(to.sqrMagnitude<.000001f)continue;
                var rotation=Quaternion.FromToRotation(from,to)*b.bone.rotation;
                b.bone.rotation=Quaternion.Slerp(b.bone.rotation,Quaternion.RotateTowards(b.bone.rotation,rotation,Mathf.Clamp(b.maxAngle,0,90)),weight);
                b.position=origin+(b.bone.rotation*b.tip.normalized)*from.magnitude;
            }
        }
        void OnDisable(){foreach(var b in bones)if(b.initialized&&b.bone!=null)b.bone.localRotation=b.baseline;}
    }
}
