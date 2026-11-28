using System;
using System.Collections.Generic;
using UnityEngine;

namespace EasyCharacterAnimation
{
    public enum PosePin { Character, World, Reference }
    [Serializable] public sealed class PoseLimb
    {
        public string label;
        public bool arm;
        public Transform upper, lower, tip, target, hint;
        [Range(0,1)] public float positionWeight=1,rotationWeight=1;
        [Range(0,175)] public float minBend=0,maxBend=155;
        public PosePin pin;
        public Transform reference;
        public Vector3 pinPosition;
        public Quaternion pinRotation=Quaternion.identity;
        public bool Valid=>upper!=null&&lower!=null&&tip!=null&&target!=null;
        public void Match()
        {
            if(!Valid)return;
            target.SetPositionAndRotation(tip.position,tip.rotation);
            var axis=tip.position-upper.position;
            var bend=lower.position-(upper.position+Vector3.Project(lower.position-upper.position,axis));
            if(bend.sqrMagnitude<.000001f&&hint!=null)bend=hint.position-lower.position;
            if(bend.sqrMagnitude<.000001f)bend=upper.forward*.2f;
            if(hint!=null)hint.position=lower.position+bend.normalized*Mathf.Max(.1f,axis.magnitude*.4f);
            CapturePin();
        }
        public void CapturePin()
        {
            if(target==null)return;
            pinPosition=pin==PosePin.Reference&&reference!=null?reference.InverseTransformPoint(target.position):target.position;
            pinRotation=pin==PosePin.Reference&&reference!=null?Quaternion.Inverse(reference.rotation)*target.rotation:target.rotation;
        }
        public void UpdatePin()
        {
            if(target==null||pin==PosePin.Character)return;
            if(pin==PosePin.Reference&&reference!=null)target.SetPositionAndRotation(reference.TransformPoint(pinPosition),reference.rotation*pinRotation);
            else target.SetPositionAndRotation(pinPosition,pinRotation);
        }
        public void Solve(float weight)
        {
            if(!Valid)return;float w=Mathf.Clamp01(weight*positionWeight);if(w<=0){tip.rotation=Quaternion.Slerp(tip.rotation,target.rotation,Mathf.Clamp01(weight*rotationWeight));return;}
            Vector3 a=upper.position,b=lower.position,c=tip.position;
            float ab=Vector3.Distance(a,b),bc=Vector3.Distance(b,c);if(ab<.00001f||bc<.00001f)return;
            var desired=Vector3.Lerp(c,target.position,w);var direction=desired-a;float requestedDistance=direction.magnitude;
            if(direction.sqrMagnitude<.00000001f)direction=c-a;
            if(direction.sqrMagnitude<.00000001f)return;var n=direction.normalized;
            float min=Mathf.Clamp(minBend,0,175),max=Mathf.Clamp(maxBend,min,179);
            float maxDistance=Mathf.Sqrt(ab*ab+bc*bc+2*ab*bc*Mathf.Cos(min*Mathf.Deg2Rad));
            float minDistance=Mathf.Sqrt(ab*ab+bc*bc+2*ab*bc*Mathf.Cos(max*Mathf.Deg2Rad));
            float distance=Mathf.Clamp(requestedDistance,Mathf.Max(.00001f,minDistance),Mathf.Max(.00002f,maxDistance-.000001f));
            var bend=Vector3.ProjectOnPlane((hint!=null?hint.position:b)-a,n);
            if(bend.sqrMagnitude<.00000001f)bend=Vector3.ProjectOnPlane(b-a,n);
            if(bend.sqrMagnitude<.00000001f)bend=Vector3.Cross(n,Mathf.Abs(n.y)<.9f?Vector3.up:Vector3.forward);
            float x=(ab*ab-bc*bc+distance*distance)/(2*distance);
            var elbow=a+n*x+bend.normalized*Mathf.Sqrt(Mathf.Max(0,ab*ab-x*x));
            var rotation=tip.rotation;
            upper.rotation=Quaternion.FromToRotation(b-a,elbow-a)*upper.rotation;
            lower.rotation=Quaternion.FromToRotation(tip.position-lower.position,a+n*distance-lower.position)*lower.rotation;
            tip.rotation=Quaternion.Slerp(rotation,target.rotation,Mathf.Clamp01(weight*rotationWeight));
        }
    }
    public enum PoseConstraintKind { Position, Rotation, Follow, LookAt }
    [Serializable] public sealed class PoseConstraint
    {
        public bool enabled=true;
        public PoseConstraintKind kind;
        public Transform driven,target;
        [Range(0,1)] public float weight=1;
        public Vector3 positionOffset,aimAxis=Vector3.forward;
        public Quaternion rotationOffset=Quaternion.identity;
        public void CaptureOffset()
        {
            if(driven==null||target==null)return;
            positionOffset=target.InverseTransformPoint(driven.position);
            rotationOffset=Quaternion.Inverse(target.rotation)*driven.rotation;
        }
        public void Solve(float globalWeight)
        {
            if(!enabled||driven==null||target==null||driven==target||target.IsChildOf(driven))return;
            float w=Mathf.Clamp01(weight*globalWeight);
            if(kind==PoseConstraintKind.Position||kind==PoseConstraintKind.Follow)driven.position=Vector3.Lerp(driven.position,target.TransformPoint(positionOffset),w);
            if(kind==PoseConstraintKind.Rotation||kind==PoseConstraintKind.Follow)driven.rotation=Quaternion.Slerp(driven.rotation,target.rotation*rotationOffset,w);
            if(kind==PoseConstraintKind.LookAt)
            {
                var d=target.position-driven.position;if(d.sqrMagnitude>.000001f&&aimAxis.sqrMagnitude>.000001f)
                    driven.rotation=Quaternion.Slerp(driven.rotation,Quaternion.FromToRotation(driven.TransformDirection(aimAxis.normalized),d.normalized)*driven.rotation,w);
            }
        }
    }
    [Serializable] public sealed class PoseJointLimit
    {
        public Transform bone;
        public bool enabled=true;
        public Quaternion reference=Quaternion.identity;
        public Vector3 min=new Vector3(-90,-90,-90),max=new Vector3(90,90,90);
        public void Solve(float weight)
        {
            if(!enabled||bone==null)return;var e=(Quaternion.Inverse(reference)*bone.localRotation).eulerAngles;
            for(int i=0;i<3;i++)e[i]=Mathf.Clamp(Mathf.DeltaAngle(0,e[i]),Mathf.Min(min[i],max[i]),Mathf.Max(min[i],max[i]));
            bone.localRotation=Quaternion.Slerp(bone.localRotation,reference*Quaternion.Euler(e),weight);
        }
    }
    [DefaultExecutionOrder(120),DisallowMultipleComponent]
    public sealed class CharacterPoseRig : MonoBehaviour
    {
        public List<PoseLimb> limbs=new List<PoseLimb>();
        public List<PoseConstraint> constraints=new List<PoseConstraint>();
        public List<PoseJointLimit> limits=new List<PoseJointLimit>();
        public List<PoseSpineLink> spine=new List<PoseSpineLink>();
        public Transform hips,bodyTarget;
        public bool ikEnabled;
        [Range(0,1)] public float weight=1,bodyWeight=1,reachAssist=.3f,torsoWeight=.35f;
        [Range(0,45)] public float maxSpineAngle=12;
        public float maxBodyCorrection=.15f,blendSeconds=.2f;
        [NonSerialized] public float blend;
        void OnEnable(){blend=ikEnabled?1:0;}
        void LateUpdate()
        {
            blend=Mathf.MoveTowards(blend,ikEnabled?1:0,blendSeconds<=0?1:Time.deltaTime/blendSeconds);
            if(blend>0)Solve(blend);
        }
        public void MatchTargets(){foreach(var limb in limbs)limb.Match();if(hips!=null&&bodyTarget!=null)bodyTarget.SetPositionAndRotation(hips.position,hips.rotation);}
        public void SetIK(bool enabled,bool match=true)
        {
            if(enabled&&!ikEnabled&&match)MatchTargets();ikEnabled=enabled;
            if(!Application.isPlaying)blend=enabled?1:0;
        }
        public void Solve(float amount=1)
        {
            float w=Mathf.Clamp01(weight*amount);if(w<=0)return;
            foreach(var limb in limbs)limb.UpdatePin();
            foreach(var constraint in constraints)constraint.Solve(w);
            if(hips!=null&&bodyTarget!=null)
            {
                hips.position=Vector3.Lerp(hips.position,bodyTarget.position,w*bodyWeight);
                hips.rotation=Quaternion.Slerp(hips.rotation,bodyTarget.rotation,w*bodyWeight);
                var correction=Vector3.zero;float count=0;
                foreach(var limb in limbs)if(limb.Valid&&limb.positionWeight>0)
                {
                    float length=Vector3.Distance(limb.upper.position,limb.lower.position)+Vector3.Distance(limb.lower.position,limb.tip.position);
                    var d=limb.target.position-limb.upper.position;
                    if(d.magnitude>length){correction+=d.normalized*(d.magnitude-length)*limb.positionWeight;count+=limb.positionWeight;}
                }
                if(count>0)hips.position+=Vector3.ClampMagnitude(correction/count,maxBodyCorrection)*reachAssist*w;
            }
            if(torsoWeight>0)foreach(var link in spine)
            {
                if(link.bone==null)continue;var rotationVector=Vector3.zero;float count=0;
                foreach(var limb in limbs)if(limb.arm&&limb.Valid&&limb.positionWeight>0)
                {
                    float reach=Vector3.Distance(limb.upper.position,limb.lower.position)+Vector3.Distance(limb.lower.position,limb.tip.position);
                    if(Vector3.Distance(limb.upper.position,limb.target.position)<reach*.95f)continue;
                    var from=limb.tip.position-link.bone.position;var to=limb.target.position-link.bone.position;
                    if(from.sqrMagnitude<.000001f||to.sqrMagnitude<.000001f)continue;
                    var delta=Quaternion.FromToRotation(from,to);delta.ToAngleAxis(out float angle,out var axis);
                    if(angle>180)angle-=360;if(Mathf.Abs(angle)<.001f)continue;
                    rotationVector+=axis*Mathf.Clamp(angle,-maxSpineAngle,maxSpineAngle)*limb.positionWeight;count+=limb.positionWeight;
                }
                if(count>0&&rotationVector.sqrMagnitude>.000001f)
                {
                    rotationVector*=torsoWeight*w/count;
                    var candidate=Quaternion.AngleAxis(rotationVector.magnitude,rotationVector.normalized)*link.bone.rotation;
                    var local=link.bone.parent!=null?Quaternion.Inverse(link.bone.parent.rotation)*candidate:candidate;
                    link.bone.localRotation=Quaternion.RotateTowards(link.reference,local,maxSpineAngle);
                }
            }
            foreach(var limb in limbs)limb.Solve(w);
            foreach(var limit in limits)limit.Solve(w);
        }
    }
    [Serializable] public sealed class PoseSpineLink
    {
        public Transform bone;
        public Quaternion reference=Quaternion.identity;
    }
}
