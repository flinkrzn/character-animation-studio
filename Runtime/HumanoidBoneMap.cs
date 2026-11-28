using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace EasyCharacterAnimation
{
    [Serializable]
    public sealed class HumanoidBoneLink
    {
        public HumanBodyBones role;
        public Transform bone;
    }
    [DisallowMultipleComponent]
    public sealed class HumanoidBoneMap : MonoBehaviour
    {
        public List<HumanoidBoneLink> bones=new List<HumanoidBoneLink>();
        public Transform Get(HumanBodyBones role)=>bones.FirstOrDefault(b=>b.role==role)?.bone;
        public void Set(HumanBodyBones role,Transform bone)
        {
            var entry=bones.FirstOrDefault(b=>b.role==role);
            if(entry==null){entry=new HumanoidBoneLink{role=role};bones.Add(entry);}entry.bone=bone;
        }
    }
}
