using UnityEngine;

namespace EasyCharacterAnimation
{
    // Optional mapping for articulated Generic characters. Humanoid uses its Avatar instead.
    [DisallowMultipleComponent]
    public sealed class CharacterAnimationRig : MonoBehaviour
    {
        public Transform leftArm, rightArm, leftLeg, rightLeg;
        public Transform head;
    }
}
