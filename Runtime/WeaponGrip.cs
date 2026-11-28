using UnityEngine;
namespace EasyCharacterAnimation
{
    [DisallowMultipleComponent]
    public sealed class WeaponGrip : MonoBehaviour
    {
        public Transform leftHandTarget;
        public Transform leftElbowHint;
        public bool holdWithLeftHand = true;
        [Range(0,1)] public float positionWeight = 1;
        [Range(0,1)] public float rotationWeight = .8f;
        [Range(0,1)] public float elbowWeight = .4f;
        [Min(0)] public float blendSeconds = .2f;
    }
}
