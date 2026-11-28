using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace EasyCharacterAnimation
{
    [DisallowMultipleComponent]
    public sealed class LiveWeaponPose : MonoBehaviour
    {
        [SerializeField] Animator animator;
        [SerializeField] LiveWeaponPoseProfile profile;
        [SerializeField] Transform[] targets = Array.Empty<Transform>();

        readonly Dictionary<Transform, string> paths = new Dictionary<Transform, string>();
        readonly Dictionary<(Transform, LiveWeaponState), LiveWeaponOffset> draft =
            new Dictionary<(Transform, LiveWeaponState), LiveWeaponOffset>();
        readonly Dictionary<Transform, (Vector3 position, Quaternion rotation)> frame =
            new Dictionary<Transform, (Vector3, Quaternion)>();
        readonly HashSet<Transform> affected = new HashSet<Transform>();
        readonly List<(Transform bone, Vector3 position, Quaternion rotation)> children =
            new List<(Transform, Vector3, Quaternion)>();
        Transform[] orderedTargets = Array.Empty<Transform>();

        public Animator Animator => animator;
        public LiveWeaponPoseProfile Profile => profile;
        public Transform[] Targets => targets;
        public Transform Weapon { get; private set; }
        public Transform RightArmGoal => rightArm?.target;
        public Transform LeftArmGoal => leftArm?.target;
        public LiveWeaponState? PreviewState { get; set; }
        public LiveWeaponState CurrentState { get; private set; }
        public bool KeepGrip { get; set; } = true;
        float previousSpeed;
        bool paused;
        PoseLimb rightArm, leftArm;

        public bool Paused
        {
            get => paused;
            set
            {
                if (animator == null || paused == value) return;
                if (value) previousSpeed = animator.speed;
                animator.speed = value ? 0 : previousSpeed;
                paused = value;
            }
        }

        public void Configure(Animator source, LiveWeaponPoseProfile asset, Transform[] editableTargets)
        {
            animator = source;
            profile = asset;
            targets = editableTargets;
        }

        public void SetWeapon(Transform weapon, PoseLimb right = null, PoseLimb left = null)
        {
            Weapon = weapon;
            rightArm = right;
            leftArm = left;
        }

        public Transform ArmMoveTarget(Transform selected)
        {
            if (selected == null) return null;
            if (IsArmJoint(rightArm, selected)) return rightArm.target;
            if (IsArmJoint(leftArm, selected)) return leftArm.target;
            return null;
        }

        static bool IsArmJoint(PoseLimb arm, Transform selected) =>
            arm != null && arm.Valid && (selected == arm.upper || selected == arm.lower || selected == arm.tip || selected == arm.upper.parent);

        void Awake()
        {
            foreach (var target in targets)
            {
                if (target == null || target == transform || !target.IsChildOf(transform)) continue;
                var path = target.name;
                for (var parent = target.parent; parent != transform; parent = parent.parent)
                    path = parent.name + "/" + path;
                paths[target] = path;
            }
            orderedTargets = paths.Keys.OrderBy(Depth).ToArray();
            Reload();
        }

        static int Depth(Transform target)
        {
            int depth = 0;
            for (var parent = target.parent; parent != null; parent = parent.parent) depth++;
            return depth;
        }

        void OnDisable()
        {
            RestoreFrame();
            EndPreview();
        }

        public void EndPreview()
        {
            Paused = false;
            PreviewState = null;
            KeepGrip = true;
        }

        public LiveWeaponOffset GetOffset(Transform target, LiveWeaponState state) =>
            draft.TryGetValue((target, state), out var offset) ? offset : default;

        public void SetOffset(Transform target, LiveWeaponState state, Vector3 position, Vector3 angles, bool preserveChildren = false)
        {
            if (target == null || !paths.TryGetValue(target, out var path)) return;
            if (position == Vector3.zero && angles == Vector3.zero)
            {
                draft.Remove((target, state));
                if (!draft.Keys.Any(key => key.Item1 == target)) affected.Remove(target);
                return;
            }
            draft[(target, state)] = new LiveWeaponOffset
            {
                path = path, state = state, position = position, angles = angles, preserveChildren = preserveChildren
            };
            affected.Add(target);
        }

        public int CopyOffsets(LiveWeaponState source, LiveWeaponState destination, Transform selected = null)
        {
            if (source == destination) return 0;
            var matching = draft.Where(item => item.Key.Item2 == source && (selected == null || item.Key.Item1 == selected)).ToArray();
            foreach (var item in matching)
            {
                var offset = item.Value;
                SetOffset(item.Key.Item1, destination, offset.position, offset.angles, offset.preserveChildren);
            }
            return matching.Length;
        }

        public List<LiveWeaponOffset> Snapshot() => draft.Values.OrderBy(offset => offset.state)
            .ThenBy(offset => offset.path, StringComparer.Ordinal).ToList();

        public void Reload()
        {
            RestoreFrame();
            draft.Clear();
            affected.Clear();
            if (profile == null) return;
            var byPath = paths.ToDictionary(pair => pair.Value, pair => pair.Key, StringComparer.Ordinal);
            foreach (var offset in profile.offsets)
                if (byPath.TryGetValue(offset.path, out var target))
                    SetOffset(target, offset.state, offset.position, offset.angles, offset.preserveChildren);
        }

        public void RestoreFrame()
        {
            foreach (var pair in frame)
                if (pair.Key != null) pair.Key.SetLocalPositionAndRotation(pair.Value.position, pair.Value.rotation);
            frame.Clear();
        }

        public void Apply(float runWeight, float aimWeight)
        {
            runWeight = Mathf.Clamp01(runWeight);
            aimWeight = Mathf.Clamp01(aimWeight);
            CurrentState = aimWeight > .5f ? LiveWeaponState.Aim : runWeight > .5f ? LiveWeaponState.Run : LiveWeaponState.Carry;
            if (affected.Count == 0) return;
            foreach (var target in orderedTargets)
            {
                if (target == null || !affected.Contains(target)) continue;
                var carry = GetOffset(target, LiveWeaponState.Carry);
                var run = GetOffset(target, LiveWeaponState.Run);
                var aim = GetOffset(target, LiveWeaponState.Aim);
                var (position, rotation) = Blend(carry, run, aim, runWeight, aimWeight);
                bool isolate = target != Weapon && target.childCount != 0 && (carry.preserveChildren || run.preserveChildren || aim.preserveChildren);
                if (!isolate && position == Vector3.zero && rotation == Quaternion.identity) continue;
                var local = (target.localPosition, target.localRotation);
                frame.TryAdd(target, local);

                if (isolate)
                {
                    var (inheritedPosition, inheritedRotation) = Blend(
                        carry.preserveChildren ? default : carry,
                        run.preserveChildren ? default : run,
                        aim.preserveChildren ? default : aim, runWeight, aimWeight);
                    target.SetLocalPositionAndRotation(local.Item1 + inheritedPosition, inheritedRotation * local.Item2);
                    children.Clear();
                    foreach (Transform child in target)
                    {
                        frame.TryAdd(child, (child.localPosition, child.localRotation));
                        children.Add((child, child.position, child.rotation));
                    }
                    target.SetLocalPositionAndRotation(local.Item1 + position, rotation * local.Item2);
                    foreach (var child in children) child.bone.SetPositionAndRotation(child.position, child.rotation);
                }
                else target.SetLocalPositionAndRotation(local.Item1 + position, rotation * local.Item2);
            }
        }

        static (Vector3 position, Quaternion rotation) Blend(LiveWeaponOffset carry, LiveWeaponOffset run, LiveWeaponOffset aim,
            float runWeight, float aimWeight)
        {
            var position = Vector3.Lerp(Vector3.Lerp(carry.position, run.position, runWeight), aim.position, aimWeight);
            var rotation = Quaternion.Slerp(Quaternion.Slerp(Quaternion.Euler(carry.angles), Quaternion.Euler(run.angles), runWeight),
                Quaternion.Euler(aim.angles), aimWeight);
            return (position, rotation);
        }
    }
}
