using UnityEngine;
namespace EasyCharacterAnimation
{
    [DisallowMultipleComponent, RequireComponent(typeof(Animator)), DefaultExecutionOrder(100)]
    public sealed class TwoHandWeaponIK : MonoBehaviour
    {
        public const string LayerName = "ECA_WeaponIK";
        public Animator animator;
        public WeaponGrip weapon;
        public float CurrentBlend { get; private set; }
        public int LastIKFrame { get; private set; } = -1;
        public Vector3 LastTargetPosition { get; private set; }
        void Awake() { if(animator==null)animator=GetComponent<Animator>(); }
        void Update()
        {
            if(animator==null || !animator.isActiveAndEnabled || !animator.isInitialized)return;
            int layer=animator.GetLayerIndex(LayerName);
            if(layer>0)animator.SetLayerWeight(layer,1);
        }
        void OnDisable() { CurrentBlend=0; }
        void LateUpdate()
        {
            if(LastIKFrame!=Time.frameCount || CurrentBlend<=0 || animator==null || !animator.isActiveAndEnabled || weapon==null || weapon.leftHandTarget==null)return;
            // Apply the desired bone orientation after IK, avoiding Avatar-specific IK goal axes.
            var hand=animator.GetBoneTransform(HumanBodyBones.LeftHand);
            if(hand!=null)hand.rotation=Quaternion.Slerp(hand.rotation,weapon.leftHandTarget.rotation,CurrentBlend*Mathf.Clamp01(weapon.rotationWeight));
        }
        public void SetWeapon(WeaponGrip grip) { weapon=grip; }
        void OnAnimatorIK(int layer)
        {
            if(animator==null || !animator.isHuman || animator.GetLayerName(layer)!=LayerName)return;
            LastIKFrame=Time.frameCount;
            bool active=weapon!=null && weapon.isActiveAndEnabled && weapon.holdWithLeftHand && weapon.leftHandTarget!=null;
            float duration=weapon!=null?Mathf.Max(0,weapon.blendSeconds):.2f;
            CurrentBlend=Mathf.MoveTowards(CurrentBlend,active?1:0,duration<=0?1:Time.deltaTime/Mathf.Max(.001f,duration));
            bool hasTarget=weapon!=null && weapon.leftHandTarget!=null;
            animator.SetIKPositionWeight(AvatarIKGoal.LeftHand,hasTarget?CurrentBlend*Mathf.Clamp01(weapon.positionWeight):0);
            animator.SetIKRotationWeight(AvatarIKGoal.LeftHand,0);
            bool hasHint=weapon!=null && weapon.leftElbowHint!=null;
            animator.SetIKHintPositionWeight(AvatarIKHint.LeftElbow,hasHint?CurrentBlend*Mathf.Clamp01(weapon.elbowWeight):0);
            if(!hasTarget || CurrentBlend<=0)return;
            var position=weapon.leftHandTarget.position;
            LastTargetPosition=position;
            animator.SetIKPosition(AvatarIKGoal.LeftHand,position);
            if(hasHint)animator.SetIKHintPosition(AvatarIKHint.LeftElbow,weapon.leftElbowHint.position);
        }
    }
}
