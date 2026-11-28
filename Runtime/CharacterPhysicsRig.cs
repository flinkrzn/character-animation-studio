using System;
using System.Collections.Generic;
using UnityEngine;
namespace EasyCharacterAnimation
{
    public enum CharacterPhysicsMode { Animated, Ragdoll, Recovering }
    [Serializable] public sealed class PhysicsBone
    {
        public Transform bone;
        public Rigidbody body;
        public CapsuleCollider shape;
        public CharacterJoint joint;
        public Quaternion boneOffset=Quaternion.identity;
        [NonSerialized] public Vector3 restPosition,recoveryPosition;
        [NonSerialized] public Quaternion restRotation,recoveryRotation;
        [NonSerialized] public Quaternion animatedRotation;
    }
    [DefaultExecutionOrder(200),DisallowMultipleComponent]
    public sealed class CharacterPhysicsRig : MonoBehaviour
    {
        [HideInInspector] public List<PhysicsBone> parts=new List<PhysicsBone>();
        [InspectorName("Влияние физики"),Range(0,1)] public float physicsWeight=1;
        [InspectorName("Жёсткость мышц")] public float muscleSpring=0;
        [InspectorName("Затухание мышц")] public float muscleDamping=8;
        [InspectorName("Восстановление, с")] public float recoverySeconds=1;
        [InspectorName("Подъём с живота")] public string getUpFrontState;
        [InspectorName("Подъём со спины")] public string getUpBackState;
        [InspectorName("Слои поверхности")] public LayerMask groundMask=~0;
        [InspectorName("Отключать при падении")] public Behaviour[] suspendDuringRagdoll=Array.Empty<Behaviour>();
        public CharacterPhysicsMode Mode {get;private set;}
        readonly Dictionary<Behaviour,bool> suspended=new Dictionary<Behaviour,bool>();
        float recoveryTime,hitTime;
        Vector3 pelvisOffset;
        void Awake()
        {
            foreach(var p in parts)if(p.bone!=null){p.restPosition=p.bone.localPosition;p.restRotation=p.bone.localRotation;}
            if(parts.Count>0&&parts[0].bone!=null)pelvisOffset=transform.InverseTransformPoint(parts[0].bone.position);
            foreach(var p in parts)if(p.body!=null)p.body.isKinematic=true;
            for(int i=0;i<parts.Count;i++)for(int j=i+1;j<parts.Count;j++)if(parts[i].shape!=null&&parts[j].shape!=null)Physics.IgnoreCollision(parts[i].shape,parts[j].shape);
        }
        public void Fall()
        {
            if(!Application.isPlaying||parts.Count==0)return;
            if(Mode==CharacterPhysicsMode.Animated)
            {
                suspended.Clear();
                foreach(var behaviour in suspendDuringRagdoll)
                    if(behaviour!=null&&behaviour!=this&&!suspended.ContainsKey(behaviour))
                    {suspended.Add(behaviour,behaviour.enabled);behaviour.enabled=false;}
            }
            if(Mode!=CharacterPhysicsMode.Ragdoll)
            {
                foreach(var p in parts)if(p.body!=null&&p.bone!=null){p.animatedRotation=p.bone.rotation;p.body.position=p.bone.position;p.body.rotation=p.bone.rotation*Quaternion.Inverse(p.boneOffset);p.body.isKinematic=false;p.body.linearVelocity=Vector3.zero;p.body.angularVelocity=Vector3.zero;}
            }
            Mode=CharacterPhysicsMode.Ragdoll;hitTime=0;
        }
        public void Hit(Vector3 point,Vector3 impulse,float returnAfter=0)
        {
            Fall();if(Mode!=CharacterPhysicsMode.Ragdoll)return;PhysicsBone nearest=null;float distance=float.MaxValue;
            foreach(var p in parts)if(p.body!=null){float d=(p.body.worldCenterOfMass-point).sqrMagnitude;if(d<distance){distance=d;nearest=p;}}
            nearest?.body.AddForceAtPosition(Vector3.ClampMagnitude(impulse,1000),point,ForceMode.Impulse);hitTime=Mathf.Max(0,returnAfter);
        }
        public void Recover()
        {
            if(Mode!=CharacterPhysicsMode.Ragdoll)return;
            foreach(var p in parts)if(p.body!=null&&p.bone!=null){p.recoveryPosition=p.bone.position;p.recoveryRotation=p.bone.rotation;p.body.isKinematic=true;}
            // Move the actor to the fallen pelvis, retaining the rig's original floor offset.
            if(parts.Count>0&&parts[0].bone!=null&&parts[0].body!=null)
            {
                var p=parts[0];var target=p.recoveryPosition-transform.TransformVector(pelvisOffset);target.y=transform.position.y;
                float closest=float.MaxValue;foreach(var hit in Physics.RaycastAll(p.recoveryPosition+Vector3.up,Vector3.down,10,groundMask,QueryTriggerInteraction.Ignore))if(!hit.transform.IsChildOf(transform)&&hit.distance<closest){closest=hit.distance;target.y=hit.point.y;}
                transform.position=target;
            }
            var animator=GetComponent<Animator>();bool faceUp=parts.Count>1&&parts[1].body!=null&&Vector3.Dot(parts[1].body.rotation*Vector3.forward,Vector3.up)>0;
            string state=faceUp?getUpBackState:getUpFrontState;if(animator!=null&&animator.runtimeAnimatorController!=null&&!string.IsNullOrEmpty(state)&&animator.HasState(0,Animator.StringToHash(state)))animator.CrossFadeInFixedTime(state,.1f);
            recoveryTime=0;Mode=CharacterPhysicsMode.Recovering;
        }
        void FixedUpdate()
        {
            if(Mode==CharacterPhysicsMode.Animated){foreach(var p in parts)if(p.body!=null&&p.bone!=null){p.body.position=p.bone.position;p.body.rotation=p.bone.rotation*Quaternion.Inverse(p.boneOffset);}return;}
            if(Mode!=CharacterPhysicsMode.Ragdoll)return;
            if(hitTime>0){hitTime-=Time.fixedDeltaTime;if(hitTime<=0)Recover();}
            if(muscleSpring<=0)return;
            foreach(var p in parts)if(p.body!=null&&p.bone!=null)
            {
                var delta=p.animatedRotation*Quaternion.Inverse(p.boneOffset)*Quaternion.Inverse(p.body.rotation);delta.ToAngleAxis(out float angle,out var axis);if(angle>180)angle-=360;
                if(axis.sqrMagnitude>.001f)p.body.AddTorque(Vector3.ClampMagnitude(axis*angle*Mathf.Deg2Rad*muscleSpring-p.body.angularVelocity*muscleDamping,200),ForceMode.Acceleration);
            }
        }
        void Update(){if(Mode!=CharacterPhysicsMode.Animated)foreach(var p in parts)if(p.bone!=null){p.bone.localPosition=p.restPosition;p.bone.localRotation=p.restRotation;}}
        void LateUpdate()
        {
            if(Mode==CharacterPhysicsMode.Animated)return;
            var animator=GetComponent<Animator>();bool animated=animator!=null&&animator.isActiveAndEnabled&&animator.runtimeAnimatorController!=null;
            if(!animated)foreach(var p in parts)if(p.bone!=null){p.bone.localPosition=p.restPosition;p.bone.localRotation=p.restRotation;}
            if(Mode==CharacterPhysicsMode.Recovering)recoveryTime+=Time.deltaTime;
            float blend=Mode==CharacterPhysicsMode.Recovering?1-Mathf.SmoothStep(0,1,recoveryTime/Mathf.Max(.05f,recoverySeconds)):Mathf.Clamp01(physicsWeight);
            foreach(var p in parts)if(p.bone!=null)p.animatedRotation=p.bone.rotation;
            foreach(var p in parts)if(p.bone!=null&&p.body!=null)
            {
                var position=Mode==CharacterPhysicsMode.Recovering?p.recoveryPosition:p.body.position;var rotation=Mode==CharacterPhysicsMode.Recovering?p.recoveryRotation:p.body.rotation*p.boneOffset;
                p.bone.SetPositionAndRotation(Vector3.Lerp(p.bone.position,position,blend),Quaternion.Slerp(p.bone.rotation,rotation,blend));
            }
            GetComponent<SkeletonRigDefinition>()?.SolveTwist();
            if(Mode==CharacterPhysicsMode.Recovering&&blend<=0){Mode=CharacterPhysicsMode.Animated;foreach(var item in suspended)if(item.Key!=null)item.Key.enabled=item.Value;suspended.Clear();}
        }
        void OnDisable(){foreach(var p in parts)if(p.body!=null)p.body.isKinematic=true;foreach(var item in suspended)if(item.Key!=null)item.Key.enabled=item.Value;suspended.Clear();Mode=CharacterPhysicsMode.Animated;}
    }
}
