using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace EasyCharacterAnimation
{
    // The FBX supplies the UE5 hierarchy and bone axes.
    public static class UnrealRigTemplate
    {
        public sealed class Result
        {
            public Transform[] weightedBones;
            public Transform[] allBones;
            public HumanBone[] human;
        }
        static readonly Dictionary<string, string> Mapping = new Dictionary<string, string>
        {
            {"Hips","pelvis"}, {"Spine","spine_01"}, {"Chest","spine_03"}, {"UpperChest","spine_05"},
            {"Neck","neck_01"}, {"Head","head"},
            {"LeftShoulder","clavicle_l"}, {"LeftUpperArm","upperarm_l"}, {"LeftLowerArm","lowerarm_l"}, {"LeftHand","hand_l"},
            {"RightShoulder","clavicle_r"}, {"RightUpperArm","upperarm_r"}, {"RightLowerArm","lowerarm_r"}, {"RightHand","hand_r"},
            {"LeftUpperLeg","thigh_l"}, {"LeftLowerLeg","calf_l"}, {"LeftFoot","foot_l"}, {"LeftToes","ball_l"},
            {"RightUpperLeg","thigh_r"}, {"RightLowerLeg","calf_r"}, {"RightFoot","foot_r"}, {"RightToes","ball_r"}
        };
        public static void Validate(GameObject reference)
        {
            if (reference == null) throw new InvalidOperationException("Для UE5 добавь эталонный FBX Manny/Quinn в поле «Эталон UE5». Он не входит в пакет.");
            var skeletonRoot = SkeletonRoot(reference);
            var joints = skeletonRoot.GetComponentsInChildren<Transform>(true);
            var names = joints.Select(t => t.name).ToArray();
            var required = Mapping.Values.Concat(new[] { "root", "spine_02", "spine_04", "neck_02" }).Distinct();
            var missing = required.Where(n => !names.Contains(n)).ToArray();
            if (missing.Length > 0) throw new InvalidOperationException("В эталоне нет костей UE5: " + string.Join(", ", missing) + ". Выбери FBX Manny/Quinn с полным скелетом, не UE4 Mannequin.");
            if (names.GroupBy(n => n).Any(g => g.Count() > 1)) throw new InvalidOperationException("В эталоне повторяются имена объектов. Используй FBX одного персонажа с уникальными именами.");
            var all = joints.ToDictionary(t => t.name);
            var boneRoot = all["root"];
            foreach (string name in Mapping.Values)
                if (!all[name].IsChildOf(boneRoot)) throw new InvalidOperationException("Кость " + name + " должна находиться внутри root эталона.");
            if (all["pelvis"].parent != boneRoot) throw new InvalidOperationException("В эталоне ожидается иерархия root → pelvis.");
            string parent = "pelvis";
            for (int i = 1; i <= 5; i++)
            {
                string bone = "spine_0" + i;
                if (all[bone].parent != all[parent]) throw new InvalidOperationException("Неверная цепочка spine_01…spine_05 в эталоне.");
                parent = bone;
            }
        }
        static Transform SkeletonRoot(GameObject reference)
        {
            var roots = reference.GetComponentsInChildren<Transform>(true)
                .Where(t => t.name == "root" && t.Find("pelvis") != null).ToArray();
            if (roots.Length != 1) throw new InvalidOperationException("В эталоне нужен один скелет UE5 с иерархией root → pelvis.");
            return roots[0];
        }
        public static Result Copy(GameObject target, GameObject reference, Bounds modelBounds,bool faceForward=false)
        {
            Validate(reference);
            var wrapper = new GameObject("UE5_Reference").transform;
            wrapper.SetParent(target.transform, false);
            var copies = new Dictionary<string, Transform>();
            Action<Transform, Transform> copy = null;
            copy = (original, parent) =>
            {
                var bone = new GameObject(original.name).transform;
                bone.SetParent(parent, false); bone.localPosition = original.localPosition;
                bone.localRotation = original.localRotation; bone.localScale = original.localScale;
                copies.Add(bone.name, bone);
                foreach (Transform child in original) copy(child, bone);
            };
            // Copy transforms only: no user components, scripts, meshes or callbacks.
            var skeletonRoot = SkeletonRoot(reference);
            copy(skeletonRoot, wrapper);
            if (skeletonRoot == reference.transform)
            {
                copies["root"].localPosition = Vector3.zero;
                copies["root"].localRotation = Quaternion.identity;
                copies["root"].localScale = Vector3.one;
            }
            else if (skeletonRoot.parent != reference.transform)
            {
                copies["root"].localPosition = reference.transform.InverseTransformPoint(skeletonRoot.position);
                copies["root"].localRotation = Quaternion.Inverse(reference.transform.rotation) * skeletonRoot.rotation;
                copies["root"].localScale = new Vector3(skeletonRoot.lossyScale.x / reference.transform.lossyScale.x,
                    skeletonRoot.lossyScale.y / reference.transform.lossyScale.y, skeletonRoot.lossyScale.z / reference.transform.lossyScale.z);
            }
            if (!copies.ContainsKey("root")) throw new InvalidOperationException("Не удалось скопировать root эталона.");
            var result=Describe(copies["root"],copies);
            var relevant=result.weightedBones;
            Bounds Measure()
            {
                var bounds=new Bounds(target.transform.InverseTransformPoint(relevant[0].position),Vector3.zero);
                foreach(var bone in relevant)bounds.Encapsulate(target.transform.InverseTransformPoint(bone.position));
                return bounds;
            }
            var rb=Measure();
            if (rb.size.z > rb.size.y && skeletonRoot != reference.transform)
            {
                // FBX can store its up-axis conversion on the model node above root.
                wrapper.localRotation = reference.transform.rotation;
                rb=Measure();
            }
            if (rb.size.y < .0001f || rb.size.z > rb.size.y) throw new InvalidOperationException("Импортируй эталон в Unity с осью Y вверх. Проверь преобразование осей FBX.");
            if(faceForward)
            {
                var right=target.transform.InverseTransformDirection(copies["thigh_r"].position-copies["thigh_l"].position);
                wrapper.localRotation=YawBetween(right,Vector3.right)*wrapper.localRotation;
                rb=Measure();
            }
            // Uniform fit outside the bone hierarchy; never rewrite the local bone transforms.
            float factor = modelBounds.size.y * .94f / rb.size.y;
            wrapper.localScale = Vector3.one * factor;
            wrapper.localPosition = new Vector3(modelBounds.center.x - rb.center.x * factor,
                modelBounds.min.y + modelBounds.size.y * .025f - rb.min.y * factor,
                modelBounds.center.z - rb.center.z * factor);
            return result;
        }

        internal static Result NativeRig(GameObject model)
        {
            Validate(model);
            var root=model.transform.Find("root");
            if(root==null)throw new InvalidOperationException("Нужен prefab Manny с родной иерархией root → pelvis.");
            return Describe(root,root.GetComponentsInChildren<Transform>(true).ToDictionary(t=>t.name));
        }

        static Result Describe(Transform root,Dictionary<string,Transform> copies)
        {
            var human = Mapping.Select(pair => new HumanBone {
                humanName = pair.Key, boneName = pair.Value, limit = new HumanLimit { useDefaultValues = true }
            }).ToList();
            for (int i = (int)HumanBodyBones.LeftThumbProximal; i <= (int)HumanBodyBones.RightLittleDistal; i++)
            {
                var role = (HumanBodyBones)i;
                string name = AdvancedSkeletonTools.Name(role, RigNaming.MannyQuinn);
                if (copies.TryGetValue(name, out var joint) && joint.IsChildOf(root))
                    human.Add(new HumanBone { humanName = HumanTrait.BoneName[i], boneName = name, limit = new HumanLimit { useDefaultValues = true } });
            }
            return new Result
            {
                weightedBones = human.Select(bone=>copies[bone.boneName]).Distinct().ToArray(),
                allBones = root.GetComponentsInChildren<Transform>(true),
                human = human.ToArray()
            };
        }

        internal static Animator FindHumanoid(GameObject model)
        {
            if(model==null)return null;
            var rootAnimator=model.GetComponent<Animator>();
            if(HasAvatar(rootAnimator))return rootAnimator;
            var animators=model.GetComponentsInChildren<Animator>(true).Where(HasAvatar).Take(2).ToArray();
            return animators.Length==1?animators[0]:null;
        }

        static bool HasAvatar(Animator animator)=>animator!=null&&animator.avatar!=null&&animator.avatar.isValid&&animator.isHuman;

        internal static Quaternion Heading(Animator animator)
        {
            if(animator==null)return Quaternion.identity;
            var left=animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            var right=animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            return left!=null&&right!=null?YawBetween(Vector3.right,right.position-left.position):Quaternion.identity;
        }

        static Quaternion YawBetween(Vector3 from,Vector3 to)
        {
            from.y=0;to.y=0;
            return from.sqrMagnitude>1e-8f&&to.sqrMagnitude>1e-8f
                ?Quaternion.AngleAxis(Vector3.SignedAngle(from,to,Vector3.up),Vector3.up):Quaternion.identity;
        }

        internal static void FitToHumanoid(Result rig,Animator source,bool alignHeading=true)
        {
            var positions=new Dictionary<string,Vector3>();
            foreach(var mapping in rig.human)
            {
                if(!Enum.TryParse(mapping.humanName.Replace(" ",""),out HumanBodyBones role))continue;
                var bone=source.GetBoneTransform(role);
                if(bone!=null)positions[mapping.humanName]=bone.position;
            }
            FitToJoints(rig,positions,alignHeading);
        }

        internal static void FitToJoints(Result rig,IReadOnlyDictionary<string,Vector3> positions,bool alignHeading=true)
        {
            var joints=rig.allBones.ToDictionary(b=>b.name);
            var targets=new Dictionary<Transform,Vector3>();
            foreach(var mapping in rig.human)
                if(positions.TryGetValue(mapping.humanName,out var point))targets[joints[mapping.boneName]]=point;

            // Align the reference heading before fitting individual chains.
            var left=joints["thigh_l"];
            var right=joints["thigh_r"];
            if(alignHeading&&targets.TryGetValue(left,out var leftLeg)&&targets.TryGetValue(right,out var rightLeg))
            {
                var wrapper=rig.allBones[0].parent;
                var heading=YawBetween(right.position-left.position,rightLeg-leftLeg);
                var pelvis=joints["pelvis"].position;
                wrapper.SetPositionAndRotation(pelvis+heading*(wrapper.position-pelvis),heading*wrapper.rotation);
            }

            var reference=rig.allBones.ToDictionary(b=>b,b=>(position:b.position,rotation:b.rotation));
            var spine=new[]{"pelvis","spine_01","spine_02","spine_03","spine_04","spine_05","neck_01","neck_02","head"};
            int previous=-1;
            for(int i=0;i<spine.Length;i++)
            {
                var end=joints[spine[i]];
                if(!targets.TryGetValue(end,out var endPoint))continue;
                if(previous>=0&&i>previous+1)
                {
                    var start=joints[spine[previous]];
                    Vector3 basePoint=reference[start].position;
                    Vector3 segment=reference[end].position-basePoint;
                    for(int j=previous+1;j<i;j++)
                    {
                        var bone=joints[spine[j]];
                        float t=Vector3.Dot(reference[bone].position-basePoint,segment)/Mathf.Max(1e-8f,segment.sqrMagnitude);
                        targets[bone]=Vector3.Lerp(targets[start],endPoint,t);
                    }
                }
                previous=i;
            }

            var directions=new Dictionary<Transform,Quaternion>();
            var fitted=new Dictionary<Transform,(Vector3 position,Quaternion rotation)>();
            foreach(var joint in rig.allBones)
            {
                bool hasParent=directions.TryGetValue(joint.parent,out var direction);
                if(!hasParent)direction=Quaternion.identity;
                Vector3 point=reference[joint].position;
                if(targets.TryGetValue(joint,out var target))
                {
                    point=target;
                    var next=joint.Cast<Transform>().Where(targets.ContainsKey)
                        .OrderByDescending(b=>(reference[b].position-reference[joint].position).sqrMagnitude).FirstOrDefault();
                    if(next!=null)
                    {
                        var before=direction*(reference[next].position-reference[joint].position);
                        var after=targets[next]-point;
                        if(before.sqrMagnitude>1e-8f&&after.sqrMagnitude>1e-8f)
                            direction=Quaternion.FromToRotation(before,after)*direction;
                    }
                    else if((joint.name=="hand_l"||joint.name=="hand_r")&&targets.TryGetValue(joint.parent,out var wristParent)&&
                            joints.TryGetValue("middle_01"+joint.name.Substring(4),out var middle))
                    {
                        var before=direction*(reference[middle].position-reference[joint].position);
                        var after=point-wristParent;
                        if(before.sqrMagnitude>1e-8f&&after.sqrMagnitude>1e-8f)
                            direction=Quaternion.FromToRotation(before,after)*direction;
                    }
                }
                else if(hasParent)point=fitted[joint.parent].position+direction*(point-reference[joint.parent].position);
                directions.Add(joint,direction);
                fitted.Add(joint,(point,direction*reference[joint].rotation));
            }
            foreach(var joint in rig.allBones)
            {
                var pose=fitted[joint];
                joint.SetPositionAndRotation(pose.position,pose.rotation);
            }
        }
    }
}
