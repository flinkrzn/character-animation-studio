using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
namespace EasyCharacterAnimation
{
    [Serializable]
    public sealed class ExternalClipChoice
    {
        public AnimationClip clip;
        public string title;
        public bool selected=true,loop,holdLastPose;
        public bool removeSourceEvents=true;
        public BodyRegion region;
        public float speed=1;
        public string problem;
        public string sourceRecipeId;
        public BodyRegion sourceRegion;
    }
    public static class ExternalAnimationImport
    {
        internal static AnimationLibrary[] ProjectLibraries()=>AssetDatabase.FindAssets("t:AnimationLibrary",new[]{"Assets"})
            .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<AnimationLibrary>)
            .Where(l=>l!=null).OrderBy(l=>l.name,StringComparer.OrdinalIgnoreCase).ThenBy(AssetDatabase.GetAssetPath).ToArray();

        internal static string LibraryLabel(AnimationLibrary library,AnimationLibrary[] catalog)=>
            catalog.Count(l=>l.name==library.name)>1?AssetDatabase.GetAssetPath(library):library.name;

        public static AnimationClip[] Discover(UnityEngine.Object asset)
        {
            if(asset is AnimationClip clip)return new[]{clip};
            string path=AssetDatabase.GetAssetPath(asset);
            if(string.IsNullOrEmpty(path))return Array.Empty<AnimationClip>();
            if(AssetDatabase.IsValidFolder(path))return SourcePaths(path).SelectMany(p=>ClipsAt(p)).Distinct().OrderBy(c=>c.name).ToArray();
            return ClipsAt(path);
        }
        static AnimationClip[] ClipsAt(string path)
        {
            var controller=AssetDatabase.LoadMainAssetAtPath(path) as RuntimeAnimatorController;
            if(controller!=null)return controller.animationClips.Where(c=>c!=null&&!c.name.StartsWith("__preview__",StringComparison.OrdinalIgnoreCase)).Distinct().OrderBy(c=>c.name).ToArray();
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__preview__",StringComparison.OrdinalIgnoreCase)).OrderBy(c=>c.name).ToArray();
        }
        public static string[] SourcePaths(string folder)
        {
            if(!AssetDatabase.IsValidFolder(folder))throw new InvalidOperationException("Выбери папку из Project.");
            return AssetDatabase.FindAssets("",new[]{folder}).Select(AssetDatabase.GUIDToAssetPath).Distinct().Where(p=>new[]{".fbx",".anim",".controller",".overridecontroller"}.Contains(Path.GetExtension(p).ToLowerInvariant())).OrderBy(p=>p).ToArray();
        }
        public static string Problem(AnimationClip clip,GameObject target)
        {
            if(clip==null||clip.length<=0)return "Пустой клип.";if(clip.legacy)return "Legacy: подготовь Humanoid-копию исходного FBX.";
            if(!clip.humanMotion&&AnimationUtility.GetCurveBindings(clip).Length==0&&AnimationUtility.GetObjectReferenceCurveBindings(clip).Length==0)return "Клип без анимационных кривых. Возможно, это пустое ожидание оружия.";
            if(target==null)return null;
            try{MotionBuilder.Validate(target,new MotionRecipe{preset=MotionPreset.Imported,source=clip});return null;}catch(Exception e){return e.Message;}
        }
        public static string Folder()
        {
            MotionBuilder.EnsureFolder();const string folder=MotionBuilder.Output+"/ImportedAnimations";
            if(!AssetDatabase.IsValidFolder(folder))AssetDatabase.CreateFolder(MotionBuilder.Output,"ImportedAnimations");return folder;
        }
        public static UnityEngine.Object CopyFile(string file)
        {
            string extension=Path.GetExtension(file).ToLowerInvariant();
            if(extension!=".fbx"&&extension!=".anim")throw new InvalidOperationException("Поддерживаются FBX и .anim. Другие форматы сначала импортируй в Unity подходящим импортёром.");
            string path=AssetDatabase.GenerateUniqueAssetPath(Folder()+"/"+Path.GetFileName(file));
            File.Copy(Path.GetFullPath(file),Path.GetFullPath(path),false);
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            return AssetDatabase.LoadMainAssetAtPath(path);
        }
        public static UnityEngine.Object HumanoidCopy(UnityEngine.Object source,string repairCopy=null)
        {
            string original=AssetDatabase.GetAssetPath(source);
            if(!string.Equals(Path.GetExtension(original),".fbx",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Для преобразования выбери FBX. Отдельный .anim не содержит скелет для создания Avatar.");
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(original);HumanoidImportMapping.ByNames(model);
            string cacheKey="ECA.HumanoidCopy."+Application.dataPath+"."+AssetDatabase.AssetPathToGUID(original);string cached=EditorPrefs.GetString(cacheKey,"");
            if(repairCopy==null&&!string.IsNullOrEmpty(cached)){var existing=AssetDatabase.LoadAssetAtPath<GameObject>(cached);var a=existing!=null?existing.GetComponent<Animator>():null;if(a!=null&&a.avatar!=null&&a.avatar.isValid&&a.avatar.isHuman)return existing;}
            string path=repairCopy??AssetDatabase.GenerateUniqueAssetPath(Folder()+"/"+Path.GetFileNameWithoutExtension(original)+"_Humanoid.fbx");
            if(repairCopy!=null&&(!path.StartsWith(Folder()+"/",StringComparison.Ordinal)||path==original))throw new InvalidOperationException("Исправлять можно только копию в ImportedAnimations.");
            if(repairCopy==null&&!AssetDatabase.CopyAsset(original,path))throw new InvalidOperationException("Не удалось скопировать FBX.");
            var importer=AssetImporter.GetAtPath(path) as ModelImporter;
            if(importer==null)throw new InvalidOperationException("Копия FBX не импортирована.");HumanoidImportMapping.Configure(importer,model);
            importer.SaveAndReimport();
            var result=AssetDatabase.LoadAssetAtPath<GameObject>(path);var avatar=result!=null?result.GetComponent<Animator>()?.avatar:null;
            if(avatar==null||!avatar.isValid||!avatar.isHuman)throw new InvalidOperationException("Unity не принял Avatar копии. Настрой Rig → Configure у "+path);
            EditorPrefs.SetString(cacheKey,path);EditorGUIUtility.PingObject(result);return result;
        }
        public static int Add(AnimationLibrary library,IEnumerable<ExternalClipChoice> choices,GameObject target,bool skipDuplicates,bool addIdleBase=false,bool save=true)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Выйди из Play перед изменением библиотеки.");
            if(library==null)throw new InvalidOperationException("Выбери библиотеку или создай новую.");
            var pending=new List<MotionRecipe>();
            foreach(var choice in choices.Where(c=>c.selected))
            {
                if(choice.clip==null||choice.clip.legacy)throw new InvalidOperationException("Клип отсутствует или использует Legacy. Выбери Generic или Humanoid.");
                if(choice.clip.length<=0)throw new InvalidOperationException("Пустой клип: "+choice.clip.name);
                if(skipDuplicates&&(library.motions.Any(m=>m.preset==MotionPreset.Imported&&m.source==choice.clip&&m.region==choice.region)||pending.Any(m=>m.source==choice.clip&&m.region==choice.region)))continue;
                var recipe=new MotionRecipe{title=string.IsNullOrWhiteSpace(choice.title)?choice.clip.name:choice.title,source=choice.clip,preset=MotionPreset.Imported,region=choice.region,loop=choice.loop,holdLastPose=choice.holdLastPose,removeSourceEvents=choice.removeSourceEvents,speed=Mathf.Clamp(choice.speed,.1f,3)};
                if(!string.IsNullOrEmpty(choice.sourceRecipeId)&&choice.region==choice.sourceRegion&&
                    !library.motions.Concat(pending).Any(m=>m.id==choice.sourceRecipeId))recipe.id=choice.sourceRecipeId;
                if(target!=null){var test=MotionBuilder.Build(target,recipe);UnityEngine.Object.DestroyImmediate(test);}
                pending.Add(recipe);
            }
            if(pending.Count==0)return 0;
            int added=pending.Count;
            if(library.motions.Count==0&&pending[0].region!=BodyRegion.FullBody)
            {
                if(!addIdleBase)throw new InvalidOperationException("Первое действие пустой библиотеки должно быть «Всё тело». Сначала добавь базовую анимацию, затем жесты отдельных частей.");
                var idle=new MotionRecipe{title="Базовое ожидание",preset=MotionPreset.Idle,region=BodyRegion.FullBody,loop=true};if(target!=null)MotionBuilder.Validate(target,idle);pending.Insert(0,idle);
            }
            Undo.RecordObject(library,"Импорт сторонних анимаций");library.motions.AddRange(pending);EditorUtility.SetDirty(library);if(save)AssetDatabase.SaveAssetIfDirty(library);return added;
        }
    }
}

namespace EasyCharacterAnimation
{
    public static class HumanoidImportMapping
    {
        static string Key(string name)
        {
            int colon=name.LastIndexOf(':');if(colon>=0)name=name.Substring(colon+1);
            return new string(name.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
        }
        public static HumanBone[] ByNames(GameObject model)
        {
            if(model==null)throw new InvalidOperationException("Не найдена модель FBX.");
            var transforms=model.GetComponentsInChildren<Transform>(true);var result=new System.Collections.Generic.List<HumanBone>();
            for(int i=0;i<(int)HumanBodyBones.LastBone;i++)
            {
                var role=(HumanBodyBones)i;Transform found=null;
                foreach(var naming in new[]{RigNaming.Unity,RigNaming.Mixamo,RigNaming.MannyQuinn})
                {
                    string alias=Key(AdvancedSkeletonTools.Name(role,naming));var matches=transforms.Where(t=>t!=model.transform&&Key(t.name)==alias).ToArray();
                    if(matches.Length>1)throw new InvalidOperationException("Повторяется имя кости: "+matches[0].name);if(matches.Length==1){found=matches[0];break;}
                }
                if(found!=null)result.Add(new HumanBone{boneName=found.name,humanName=HumanTrait.BoneName[i],limit=new HumanLimit{useDefaultValues=true}});
                else if(HumanTrait.RequiredBone(i))throw new InvalidOperationException("Для переноса на Humanoid не найдена кость "+role+". Если это только руки FPS, нужен полный исходный скелет или вручную настроенный Avatar.");
            }
            return result.ToArray();
        }
        public static void Configure(ModelImporter importer,GameObject source)
        {
            var human=ByNames(source);var description=importer.humanDescription;
            description.human=human;description.skeleton=Array.Empty<SkeletonBone>();description.upperArmTwist=.5f;description.lowerArmTwist=.5f;description.upperLegTwist=.5f;description.lowerLegTwist=.5f;description.armStretch=.05f;description.legStretch=.05f;
            importer.importAnimation=true;importer.animationType=ModelImporterAnimationType.Human;importer.avatarSetup=ModelImporterAvatarSetup.CreateFromThisModel;importer.humanDescription=description;
        }
    }
}
