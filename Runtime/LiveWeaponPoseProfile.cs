using System;
using System.Collections.Generic;
using UnityEngine;

namespace EasyCharacterAnimation
{
    public enum LiveWeaponState { Carry, Run, Aim }

    [Serializable]
    public struct LiveWeaponOffset
    {
        public string path;
        public LiveWeaponState state;
        public Vector3 position;
        public Vector3 angles;
        public bool preserveChildren;
    }

    public sealed class LiveWeaponPoseProfile : ScriptableObject
    {
        public List<LiveWeaponOffset> offsets = new List<LiveWeaponOffset>();
    }
}
