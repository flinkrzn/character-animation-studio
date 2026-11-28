using System;
using UnityEngine;

namespace EasyCharacterAnimation
{
    [DefaultExecutionOrder(-10000),DisallowMultipleComponent,AddComponentMenu("")]
    public sealed class RigFittingState : MonoBehaviour
    {
        [Serializable] public sealed class JointPose
        {
            public Transform joint;
            public Vector3 position,scale;
            public Quaternion rotation;
        }
        [Serializable] public sealed class Surface
        {
            public SkinnedMeshRenderer renderer;
            public Mesh original,working;
            public Matrix4x4[] anchor;
            public Bounds originalBounds,anchorBounds;
        }
        [HideInInspector] public bool pending,animatorEnabled;
        [HideInInspector] public Animator animator;
        [HideInInspector] public Avatar originalAvatar;
        [HideInInspector] public JointPose[] poses=Array.Empty<JointPose>();
        [HideInInspector] public Surface[] surfaces=Array.Empty<Surface>();
        [HideInInspector] public string assetFolder;
        void Awake()
        {
            if(!pending)return;
            if(animator!=null)animator.enabled=false;
            Debug.LogWarning("Подгонка скелета не применена. В Character Studio открой «Подгонка скелета» и нажми «Применить новые суставы».",this);
        }
    }
}
