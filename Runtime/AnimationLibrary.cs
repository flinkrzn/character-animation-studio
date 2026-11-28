using System;
using System.Collections.Generic;
using UnityEngine;

namespace EasyCharacterAnimation
{
    public enum MotionPreset { Idle, Walk, Wave, Sway, Jump, Turn, Imported, HeadTurn }
    public enum BodyRegion { FullBody, UpperBody, Arms, LeftArm, RightArm, Legs, Head, LeftFingers, RightFingers }

    [Serializable]
    public sealed class MotionRecipe
    {
        public string id = Guid.NewGuid().ToString("N");
        public string title = "Ожидание";
        public MotionPreset preset;
        public AnimationClip source;
        [Range(.3f, 5f)] public float duration = 1.5f;
        [Range(.1f, 2f)] public float strength = 1;
        [Range(.1f, 3f)] public float speed = 1;
        public bool loop = true;
        public bool holdLastPose;
        public bool removeSourceEvents;
        public BodyRegion region;
        public KeyCode triggerKey=KeyCode.None;
    }

    [CreateAssetMenu(menuName = "Easy Character Animation/Библиотека анимаций")]
    public sealed class AnimationLibrary : ScriptableObject
    {
        public List<MotionRecipe> motions = new List<MotionRecipe>();
        [Range(0, 1)] public float transition = .2f;
        public bool returnToFirst = true;
    }

}
