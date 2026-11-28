using System;
using UnityEngine;

namespace EasyCharacterAnimation
{
    [Serializable]
    public sealed class AnimationAction
    {
        public string id, title, state;
        public int layer;
        public string layerName = "Base Layer";
        public KeyCode triggerKey=KeyCode.None;
    }

    [DisallowMultipleComponent, RequireComponent(typeof(Animator))]
    public sealed class CharacterAnimationPlayer : MonoBehaviour
    {
        public Animator animator;
        public RuntimeAnimatorController generatedController;
        public AnimationAction[] actions = Array.Empty<AnimationAction>();
        [Range(0, 1)] public float transition = .2f;
        public bool enableHotkeys=true;
        bool[] suppressed;

        void EnsureLayers()
        {
            if (animator != null && (suppressed == null || suppressed.Length != animator.layerCount))
                suppressed = new bool[animator.layerCount];
        }

        void Update()
        {
            if (animator == null || animator.runtimeAnimatorController != generatedController) return;
            if(enableHotkeys&&KeyboardFocused()&&actions!=null)
                for(int i=0;i<actions.Length;i++)if(AnimationKeyInput.Pressed(actions[i].triggerKey))Play(i);
            EnsureLayers();
            for (int layer = 1; layer < animator.layerCount; layer++)
            {
                if(animator.GetLayerName(layer)==TwoHandWeaponIK.LayerName)continue;
                string empty = animator.GetLayerName(layer) + ".Empty";
                int hash = Animator.StringToHash(empty);
                if (!animator.HasState(layer, hash)) continue;
                bool idle = animator.GetCurrentAnimatorStateInfo(layer).fullPathHash == hash && !animator.IsInTransition(layer);
                float goal = suppressed[layer] || idle ? 0 : 1;
                float weight = Mathf.MoveTowards(animator.GetLayerWeight(layer), goal,
                    transition <= 0 ? 1 : Time.deltaTime / Mathf.Max(.001f, transition));
                animator.SetLayerWeight(layer, weight);
                if (suppressed[layer] && weight == 0 && !idle) animator.Play(hash, layer, 0);
            }
        }
        static bool KeyboardFocused()
        {
            if(!Application.isFocused)return false;
#if UNITY_EDITOR
            var focused=UnityEditor.EditorWindow.focusedWindow;return focused!=null&&focused.GetType().Name=="GameView";
#else
            return true;
#endif
        }

        public bool ClearOverlays()
        {
            if (!Application.isPlaying || animator == null || animator.runtimeAnimatorController != generatedController) return false;
            EnsureLayers();
            for (int layer = 1; layer < suppressed.Length; layer++) if(animator.GetLayerName(layer)!=TwoHandWeaponIK.LayerName)suppressed[layer] = true;
            return true;
        }

        public bool Play(int index)
        {
            if (!Application.isPlaying || animator == null || !animator.isActiveAndEnabled ||
                animator.runtimeAnimatorController != generatedController || actions == null || index < 0 || index >= actions.Length)
                return false;
            var action = actions[index];
            int layer = action.layer;
            int hash = Animator.StringToHash((string.IsNullOrEmpty(action.layerName) ? "Base Layer" : action.layerName) + "." + action.state);
            if (layer < 0 || layer >= animator.layerCount || !animator.HasState(layer, hash)) return false;
            EnsureLayers(); suppressed[layer] = false;
            animator.CrossFadeInFixedTime(hash, Mathf.Clamp01(transition), layer, 0);
            return true;
        }

        public bool Play(string titleOrId)
        {
            if (actions == null) return false;
            for (int i = 0; i < actions.Length; i++)
                if (actions[i].id == titleOrId || actions[i].title == titleOrId) return Play(i);
            return false;
        }
    }
}
