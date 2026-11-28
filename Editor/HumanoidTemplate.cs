using System;
using System.Linq;
using UnityEngine;
using UnityEditor;
namespace EasyCharacterAnimation
{
    public static class HumanoidTemplate
    {
        public static GameObject Create()
        {
            MotionBuilder.EnsureFolder();var root=new GameObject("Humanoid Template • 1.8m");
            Func<Transform,string,Vector3,Transform> bone=(p,n,v)=>{var t=new GameObject(n).transform;t.SetParent(p,false);t.localPosition=v;return t;};
            var hips=bone(root.transform,"Hips",new Vector3(0,.94f,0));
            var spine=bone(hips,"Spine",new Vector3(0,.17f,0));var chest=bone(spine,"Chest",new Vector3(0,.22f,0));
            var neck=bone(chest,"Neck",new Vector3(0,.22f,0));bone(neck,"Head",new Vector3(0,.13f,0));
            foreach(string side in new[]{"Left","Right"})
            {
                float sign=side=="Left"?-1:1;
                var upper=bone(hips,side+"UpperLeg",new Vector3(sign*.14f,-.04f,0));var lower=bone(upper,side+"LowerLeg",new Vector3(0,-.42f,0));var foot=bone(lower,side+"Foot",new Vector3(0,-.42f,.02f));bone(foot,side+"Toes",new Vector3(0,0,.13f));
                var shoulder=bone(chest,side+"Shoulder",new Vector3(sign*.08f,.08f,0));var arm=bone(shoulder,side+"UpperArm",new Vector3(sign*.1f,0,0));var forearm=bone(arm,side+"LowerArm",new Vector3(sign*.28f,0,0));bone(forearm,side+"Hand",new Vector3(sign*.25f,0,0));
            }
            var transforms=root.GetComponentsInChildren<Transform>();
            var description=new HumanDescription
            {
                human=transforms.Where(t=>t!=root.transform).Select(t=>new HumanBone{boneName=t.name,humanName=t.name,limit=new HumanLimit{useDefaultValues=true}}).ToArray(),
                skeleton=transforms.Select(t=>new SkeletonBone{name=t.name,position=t.localPosition,rotation=t.localRotation,scale=t.localScale}).ToArray(),
                upperArmTwist=.5f,lowerArmTwist=.5f,upperLegTwist=.5f,lowerLegTwist=.5f,armStretch=.05f,legStretch=.05f
            };
            var avatar=AvatarBuilder.BuildHumanAvatar(root,description);
            if(!avatar.isValid||!avatar.isHuman){UnityEngine.Object.DestroyImmediate(root);UnityEngine.Object.DestroyImmediate(avatar);throw new InvalidOperationException("Не удалось создать шаблон.");}
            AssetDatabase.CreateAsset(avatar,AssetDatabase.GenerateUniqueAssetPath(MotionBuilder.Output+"/HumanoidTemplateAvatar.asset"));root.AddComponent<Animator>().avatar=avatar;
            PrefabUtility.SaveAsPrefabAssetAndConnect(root,AssetDatabase.GenerateUniqueAssetPath(MotionBuilder.Output+"/HumanoidTemplate.prefab"),InteractionMode.AutomatedAction);
            Undo.RegisterCreatedObjectUndo(root,"Создать Humanoid-шаблон");Selection.activeGameObject=root;return root;
        }
        public static UnrealRigTemplate.Result Copy(GameObject target,GameObject reference)
        {
            var animator=reference!=null?reference.GetComponent<Animator>():null;
            if(animator==null||animator.avatar==null||!animator.avatar.isValid||!animator.avatar.isHuman)throw new InvalidOperationException("Шаблону нужен Animator с корректным Humanoid Avatar.");
            if(UnityHumanoidRig.IsMirrored(reference))throw new InvalidOperationException("В шаблоне перепутаны стороны. Открой его в Мастерской и нажми «Исправить стороны Humanoid».");
            var wrapper=new GameObject("FittedHumanoid").transform;wrapper.SetParent(target.transform,false);wrapper.position=reference.transform.position;wrapper.rotation=reference.transform.rotation;
            var a=reference.transform.lossyScale;var b=target.transform.lossyScale;wrapper.localScale=new Vector3(a.x/b.x,a.y/b.y,a.z/b.z);
            Action<Transform,Transform> copy=null;copy=(original,parent)=>{var t=new GameObject(original.name).transform;t.SetParent(parent,false);t.localPosition=original.localPosition;t.localRotation=original.localRotation;t.localScale=original.localScale;foreach(Transform child in original)copy(child,t);};
            foreach(Transform child in reference.transform)copy(child,wrapper);
            var all=wrapper.GetComponentsInChildren<Transform>().Where(t=>t!=wrapper).ToArray();
            var human=animator.avatar.humanDescription.human;
            foreach(var h in human)if(all.Count(t=>t.name==h.boneName)!=1)throw new InvalidOperationException("В шаблоне отсутствует или повторяется кость "+h.boneName);
            AdvancedSkeletonTools.CopyDefinition(reference,target,all);
            var extras=target.GetComponent<SkeletonRigDefinition>();
            return new UnrealRigTemplate.Result{allBones=all,weightedBones=human.Select(h=>all.First(t=>t.name==h.boneName)).Concat(extras!=null?extras.extraWeightedBones:Enumerable.Empty<Transform>()).Distinct().ToArray(),human=human};
        }
    }
}
