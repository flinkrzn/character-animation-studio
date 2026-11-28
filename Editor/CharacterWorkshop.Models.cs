using L = EasyCharacterAnimation.WorkshopLocalization;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace EasyCharacterAnimation
{
    public sealed partial class CharacterWorkshop
    {
        const string ModelPickerClass="ws-model-picker";
        (string path,UnityEngine.Object asset)[] projectModels;

        ToolbarMenu ModelPicker(string name,Action<UnityEngine.Object> choose)
        {
            var picker=new ToolbarMenu{name=name,text="Выбрать модель…",tooltip="Модели в открытых сценах и импортированные ассеты из Project."};
            picker.AddToClassList(ModelPickerClass);
            picker.userData=choose;
            PopulateModelMenu(picker);
            return picker;
        }

        void ImportedModelsChanged()
        {
            projectModels=null;
            RefreshModelPickers();
        }

        void RefreshModelPickers()=>rootVisualElement.Query<ToolbarMenu>(className:ModelPickerClass).ForEach(PopulateModelMenu);

        void PopulateModelMenu(ToolbarMenu picker)
        {
            var choose=(Action<UnityEngine.Object>)picker.userData;
            picker.menu.MenuItems().Clear();
            if(picker.name=="workshop-model-picker")
            {
                var manny=AssetDatabase.LoadAssetAtPath<GameObject>(MannyPrefabPath);
                if(manny!=null)picker.menu.AppendAction(L.Get("Готовые персонажи/Manny · родной скелет"),_=>Guard(()=>choose(manny)));
            }
            var sceneEntries=SceneModels().GroupBy(SceneModelPath).OrderBy(g=>g.Key,StringComparer.OrdinalIgnoreCase);
            foreach(var group in sceneEntries)
            {
                int index=0;bool duplicate=group.Skip(1).Any();
                foreach(var model in group)
                {
                    index++;
                    picker.menu.AppendAction(duplicate?$"{group.Key} [{index}]":group.Key,_=>Guard(()=>choose(model)));
                }
            }
            if(projectModels==null)projectModels=FindProjectModels();
            foreach(var entry in projectModels)
                picker.menu.AppendAction("Project/"+entry.path.Substring("Assets/".Length),_=>Guard(()=>choose(entry.asset)));
            if(picker.menu.MenuItems().Count==0)picker.menu.AppendAction(L.Get("Импортируй модель в Project"),_=>{},DropdownMenuAction.Status.Disabled);
        }

        static (string path,UnityEngine.Object asset)[] FindProjectModels()
        {
            return new[]{"t:Model","t:Prefab","t:Mesh"}.SelectMany(q=>AssetDatabase.FindAssets(q,new[]{"Assets"}))
                .Distinct().Select(AssetDatabase.GUIDToAssetPath).Where(path=>path.StartsWith("Assets/",StringComparison.Ordinal))
                .Select(path=>(path,asset:AssetDatabase.LoadMainAssetAtPath(path)))
                .Where(e=>e.asset is Mesh||e.asset is GameObject go&&go.GetComponentsInChildren<Renderer>(true).Any(HasGeometry))
                .OrderBy(e=>e.path,StringComparer.OrdinalIgnoreCase).ToArray();
        }

        static IEnumerable<GameObject> SceneModels()
        {
            var seen=new HashSet<GameObject>();
            for(int i=0;i<SceneManager.sceneCount;i++)
            {
                var scene=SceneManager.GetSceneAt(i);
                if(!scene.isLoaded||EditorSceneManager.IsPreviewScene(scene))continue;
                foreach(var root in scene.GetRootGameObjects())
                foreach(var renderer in root.GetComponentsInChildren<Renderer>(true))
                {
                    if(!HasGeometry(renderer)||(renderer.gameObject.hideFlags&HideFlags.DontSaveInEditor)!=0)continue;
                    var animator=renderer.GetComponentInParent<Animator>(true);
                    var model=animator!=null?animator.gameObject:PrefabUtility.GetNearestPrefabInstanceRoot(renderer.gameObject)??renderer.gameObject;
                    if(seen.Add(model))yield return model;
                }
            }
        }

        static bool HasGeometry(Renderer renderer)=>renderer is SkinnedMeshRenderer skin?skin.sharedMesh!=null:
            renderer is MeshRenderer&&renderer.TryGetComponent<MeshFilter>(out var filter)&&filter.sharedMesh!=null;

        static string SceneModelPath(GameObject model)
        {
            string sceneName=string.IsNullOrEmpty(model.scene.name)?L.Get("Без имени"):model.scene.name;
            return $"{L.Get("Сцены")}/{sceneName}/{HierarchyLabel(model.transform)}";
        }

        static string HierarchyLabel(Transform item)
        {
            var segments=new Stack<string>();
            for(var node=item;node!=null;node=node.parent)
            {
                string label=string.IsNullOrWhiteSpace(node.name)?"Без имени":node.name.Replace('/','∕');
                segments.Push(label);
            }
            return string.Join(" › ",segments);
        }

        void ChooseModel(UnityEngine.Object model)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Выйди из Play перед выбором модели для редактирования.");
            EndSession();
            if(AssetDatabase.GetAssetPath(model)==RiggingWindow.MannyReferencePath&&AssetDatabase.LoadAssetAtPath<GameObject>(MannyPrefabPath) is GameObject ready)
                model=ready;
            if(model is Mesh||(model is GameObject asset&&EditorUtility.IsPersistent(asset)))
            {
                var active=SceneManager.GetActiveScene();
                var existing=SceneModels().Where(go=>go.scene==active&&(model is Mesh mesh
                    ?go.TryGetComponent<MeshFilter>(out var filter)&&filter.sharedMesh==mesh
                    :PrefabUtility.GetCorrespondingObjectFromSource(go)==model)).Take(2).ToArray();
                model=existing.Length==1?existing[0]:AddModelToScene(model);
            }
            SetCharacterTarget(model as GameObject);
            showStart=false;
            if(character!=null)Selection.activeGameObject=character;
            CreateGUI();viewport?.Frame();
        }

        void SetCharacterTarget(GameObject target)
        {
            EndSession();fittingView=FittingView.Character;
            if(character==target)return;
            character=target;savedCharacterPrefab=null;selectedSocket=null;selectedWeapon=null;
            gripObjectSelection=null;attachmentHandle=0;poseSelection=null;
        }

        static GameObject AddModelToScene(UnityEngine.Object source)
        {
            GameObject instance=null;
            if(source is GameObject asset&&asset!=null)
                instance=PrefabUtility.InstantiatePrefab(asset) as GameObject;
            else if(source is Mesh mesh&&mesh!=null)
            {
                instance=new GameObject(mesh.name);
                instance.AddComponent<MeshFilter>().sharedMesh=mesh;
                var pipeline=UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
                instance.AddComponent<MeshRenderer>().sharedMaterial=pipeline!=null?pipeline.defaultMaterial:AssetDatabase.GetBuiltinExtraResource<Material>("Default-Material.mat");
            }
            if(instance==null)throw new InvalidOperationException("Выбери FBX, prefab или Mesh из Project.");
            Undo.RegisterCreatedObjectUndo(instance,"Добавить модель в сцену");
            return instance;
        }
    }
}
