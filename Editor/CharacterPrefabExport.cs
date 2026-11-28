using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace EasyCharacterAnimation
{
    public static class CharacterPrefabExport
    {
        public static GameObject Save(GameObject target)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode||AnimationMode.InAnimationMode())throw new InvalidOperationException("Останови Play и предпросмотр перед сохранением персонажа.");
            if(target==null||EditorUtility.IsPersistent(target)||!target.scene.IsValid()||EditorSceneManager.IsPreviewScene(target.scene))throw new InvalidOperationException("Выбери персонажа в обычной сцене.");
            if(RigFittingTools.Pending(target))throw new InvalidOperationException("Примени или отмени текущую подгонку перед сохранением prefab.");
            if(UnityHumanoidRig.IsMirrored(target))throw new InvalidOperationException("Сначала исправь стороны Humanoid.");
            bool humanoid=MotionBuilder.HasHuman(target);
            if(humanoid)ValidateHumanoidPose(target);
            foreach(var skin in target.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if(skin.sharedMesh==null&&!skin.enabled)continue;
                if(skin.sharedMesh==null||skin.bones.Any(b=>b==null||!b.IsChildOf(target.transform))||skin.sharedMesh.bindposes.Length!=skin.bones.Length)
                    throw new InvalidOperationException("У меша «"+skin.name+"» неполная привязка. Проверь кости и bind pose.");
            }
            MotionBuilder.EnsureFolder();string folder=MotionBuilder.Output+"/Characters";
            if(!AssetDatabase.IsValidFolder(folder))AssetDatabase.CreateFolder(MotionBuilder.Output,"Characters");
            var invalid=Path.GetInvalidFileNameChars();string name=new string(target.name.Where(c=>!invalid.Contains(c)&&c!='/'&&c!='\\').ToArray()).Trim().Trim('.');if(string.IsNullOrEmpty(name))name="Character";
            string path=AssetDatabase.GenerateUniqueAssetPath(folder+"/"+name+(humanoid?"_Humanoid":"")+".prefab");
            var result=PrefabUtility.SaveAsPrefabAsset(target,path,out bool success);
            if(!success||result==null)throw new InvalidOperationException("Не удалось сохранить prefab персонажа.");
            AssetDatabase.SaveAssets();return result;
        }

        static void ValidateHumanoidPose(GameObject target)
        {
            var animator=target.GetComponent<Animator>();var description=animator.avatar.humanDescription;
            var reference=description.skeleton.GroupBy(b=>b.name).ToDictionary(g=>g.Key,g=>g.First());
            var checkedBones=new HashSet<Transform>();
            foreach(var human in description.human)
            {
                if(!Enum.TryParse(human.humanName.Replace(" ",""),out HumanBodyBones id))continue;
                var bone=animator.GetBoneTransform(id);if(bone==null)throw new InvalidOperationException("В Avatar отсутствует кость: "+human.humanName);
                for(var t=bone;t!=null&&t!=target.transform;t=t.parent)
                {
                    if(!checkedBones.Add(t)||!reference.TryGetValue(t.name,out var rest))continue;
                    if(Vector3.Distance(t.localPosition,rest.position)>.0001f||Quaternion.Angle(t.localRotation,rest.rotation)>.1f||Vector3.Distance(t.localScale,rest.scale)>.0001f)
                        throw new InvalidOperationException("Сустав «"+t.name+"» изменён. Сначала нажми «Привязать тело к новым суставам» или верни T-позу Avatar.");
                }
            }
        }
    }
}
