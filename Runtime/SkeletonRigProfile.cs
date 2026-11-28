using System.Collections.Generic;
using UnityEngine;
namespace EasyCharacterAnimation
{
    [CreateAssetMenu(menuName="Character Animation/Skeleton Profile")]
    public sealed class SkeletonRigProfile : ScriptableObject
    {
        public RigNaming naming;
        public List<RigProfileBone> bones=new List<RigProfileBone>();
        public List<RigProfileTwist> twists=new List<RigProfileTwist>();
        public List<RigBend> bends=new List<RigBend>();
    }
}
