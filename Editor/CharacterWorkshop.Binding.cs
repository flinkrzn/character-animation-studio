using System;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace EasyCharacterAnimation
{
    public sealed partial class CharacterWorkshop
    {
        [SerializeField] GameObject manualSkeleton;
        [SerializeField] bool manualHideSource=true;
        [SerializeField] SkinBindingSettings manualSkinning=new SkinBindingSettings();
        enum FittingView { Character, Skeleton, Overlay }
        [SerializeField] FittingView fittingView;
        [SerializeField] GameObject fittingSkeletonSource,fittingDraft,fittingDraftSource,fittingStagedMesh;
        [SerializeField] UnityEngine.Object fittingMeshSource;
        [SerializeField] int fittingInputPose;
        bool SeparateFitting=>tab==0&&fittingView!=FittingView.Character;
        bool UsesManualRig=>SeparateFitting||tab==6||tab==7;
        GameObject FittingMesh=>fittingStagedMesh!=null?fittingStagedMesh:fittingMeshSource as GameObject;
        GameObject ViewportSource=>SeparateFitting?(fittingView==FittingView.Overlay&&FittingMesh!=null?FittingMesh:fittingDraft):character;
        ObjectField manualParentField;
        Transform[] ManualBones()=>EditRig!=null?EditRig.GetComponentsInChildren<Transform>(true).Where(t=>t!=EditRig.transform&&t.GetComponent<Renderer>()==null).ToArray():Array.Empty<Transform>();

        void FittingSources()
        {
            Text(content,"СКЕЛЕТ И МЕШ","section");
            var rig=new ObjectField("Скелет"){name="fitting-rig",objectType=typeof(GameObject),allowSceneObjects=true,value=fittingSkeletonSource};content.Add(rig);
            rig.RegisterValueChangedCallback(e=>Guard(()=>{EndSession();fittingSkeletonSource=e.newValue as GameObject;fittingView=FittingView.Character;CreateGUI();}));
            var model=new ObjectField("Меш / модель"){name="fitting-mesh",objectType=typeof(UnityEngine.Object),allowSceneObjects=true,value=fittingMeshSource};content.Add(model);
            model.RegisterValueChangedCallback(e=>Guard(()=>
            {
                if(e.newValue!=null&&!(e.newValue is Mesh)&&!(e.newValue is GameObject))
                {model.SetValueWithoutNotify(fittingMeshSource);throw new InvalidOperationException("Выбери Mesh, FBX, prefab или объект модели из Hierarchy.");}
                EndSession();fittingMeshSource=e.newValue;fittingStagedMesh=null;
                if(fittingView==FittingView.Overlay&&e.newValue==null)fittingView=FittingView.Skeleton;
                if(fittingView==FittingView.Overlay)EnsureFittingMesh();
                CreateGUI();
            }));
            var sources=Box(content,"row");
            sources.Add(ModelPicker("fitting-model-picker",asset=>model.value=asset));
            var manny=AssetDatabase.LoadAssetAtPath<GameObject>(RiggingWindow.MannyReferencePath);
            if(manny!=null)Button(sources,"Выбрать Manny",()=>rig.value=manny);
            var nativeManny=AssetDatabase.LoadAssetAtPath<GameObject>(MannyPrefabPath);
            if(nativeManny!=null)Button(sources,"Открыть Manny с родным скелетом",OpenMannyDemo);
            if(character!=null&&character.GetComponentInChildren<Renderer>(true)!=null)
                Button(sources,"Меш текущего персонажа",()=>model.value=character);
            var inputPose=new WorkshopDropdown("Исходная поза меша",new System.Collections.Generic.List<string>{"Авто","T-поза","A-поза"},fittingInputPose){name="fitting-input-pose"};
            content.Add(inputPose);inputPose.RegisterValueChangedCallback(_=>fittingInputPose=inputPose.index);
            Button(sources,"Создать Unity под меш",CreateUnityFittingDraft).SetEnabled(fittingMeshSource!=null);
            var views=Box(content,"row");
            var solo=Button(views,"Скелет отдельно",()=>OpenSeparateFitting(FittingView.Skeleton),"ws-preview-mode");
            solo.name="fitting-solo";solo.EnableInClassList("selected",fittingView==FittingView.Skeleton);
            var overlay=Button(views,"Скелет + меш",()=>OpenSeparateFitting(FittingView.Overlay),"ws-preview-mode");
            overlay.name="fitting-overlay";overlay.EnableInClassList("selected",fittingView==FittingView.Overlay);
            overlay.SetEnabled(fittingMeshSource!=null);
            if(SeparateFitting)Button(views,"Текущий персонаж",()=>{EndSession();fittingView=FittingView.Character;CreateGUI();});
            Text(content,"Открой скелет отдельно или поверх меша. Для начальной автоподгонки Manny выбери оба поля до первого открытия. Расстановка костей сохраняется при переключении вида.");
            var output=Box(content,"row");
            Button(output,"Сохранить скелет как prefab",SaveSeparateSkeleton).name="fitting-save-rig";
            var bind=Button(output,"Привязать копию меша",BindFittingMesh,"primary");bind.name="fitting-bind";bind.SetEnabled(fittingMeshSource!=null);
            if(nativeManny!=null)
            {
                var adapt=Button(output,"Подогнать родной скелет Manny",()=>AdaptMannyToMesh(nativeManny),"primary");
                adapt.name="fitting-adapt-native-manny";adapt.SetEnabled(fittingMeshSource!=null);
                adapt.tooltip="Подстраивает родные кости Manny под модель и назначает клипы Manny в формате Humanoid.";
                var replace=Button(output,"Заменить меш Manny",()=>ReplaceMannyMesh(nativeManny));
                replace.name="fitting-replace-manny";replace.SetEnabled(fittingMeshSource!=null);
                replace.tooltip="Совмести новый меш с Manny в его исходной позе. Команда создаёт prefab с родными костями и клипами.";
            }
            if(fittingMeshSource!=null)
            {
                var weights=new Foldout{text="Настройки привязки",value=false};content.Add(weights);SkinBindingTools.SettingsUI(weights,manualSkinning);
            }
        }
        void EnsureFittingMesh()
        {
            if(FittingMesh!=null&&!EditorUtility.IsPersistent(FittingMesh))return;
            fittingStagedMesh=AddModelToScene(fittingMeshSource);
        }
        void ReplaceMannyMesh(GameObject prefab)
        {
            EndSession();EnsureFittingMesh();
            var animator=character!=null?character.GetComponent<Animator>():null;
            var native=animator!=null&&!animator.isHuman&&character.GetComponent<CharacterAnimationPlayer>()!=null&&
                character.transform.Find("root/pelvis/spine_01/spine_02/spine_03/spine_04/spine_05")!=null?character:prefab;
            var result=AutoRigBuilder.ReplaceNativeMannyMesh(FittingMesh,native,manualSkinning);
            var library=AssetDatabase.LoadAssetAtPath<AnimationLibrary>("Assets/UE5Manny/Manny_Original.asset");
            UseImportedLibrary(result,library);
            Selection.activeGameObject=result;
            Message("Новый prefab готов. Проверь исходные клипы Manny во вкладке «Клипы».");
        }
        void AdaptMannyToMesh(GameObject prefab)
        {
            EndSession();EnsureFittingMesh();
            var library=AssetDatabase.LoadAssetAtPath<AnimationLibrary>(RiggingWindow.MannyRetargetLibraryPath);
            if(library==null)throw new InvalidOperationException("Библиотека Humanoid-клипов Manny отсутствует в Project.");
            var result=AutoRigBuilder.ReplaceNativeMannyMesh(FittingMesh,prefab,manualSkinning,library,fittingInputPose);
            UseImportedLibrary(result,library);Selection.activeGameObject=result;
            Message("Родной скелет Manny подогнан. Новый prefab сохранён, Humanoid-клипы готовы к просмотру.");
        }
        void CreateUnityFittingDraft()
        {
            EndSession();EnsureFittingMesh();
            fittingDraft=ManualRigTools.CreateMeshDraft(FittingMesh,fittingInputPose);
            fittingSkeletonSource=fittingDraft;fittingDraftSource=fittingDraft;
            OpenSeparateFitting(FittingView.Overlay);
        }
        void EnsureFittingDraft(GameObject mesh)
        {
            var source=fittingSkeletonSource!=null?fittingSkeletonSource:character;
            if(source==null)throw new InvalidOperationException("Выбери скелет из Hierarchy или Project, либо нажми «Выбрать Manny».");
            if(RigFittingTools.Pending(source))throw new InvalidOperationException("Примени или отмени текущую подгонку исходного персонажа.");
            if(fittingDraft!=null&&fittingDraftSource==source)return;
            bool manny=AssetDatabase.GetAssetPath(source)==RiggingWindow.MannyReferencePath;
            if(!EditorUtility.IsPersistent(source)&&source.GetComponentInChildren<Renderer>(true)==null)
                fittingDraft=source;
            else fittingDraft=ManualRigTools.CreateSeparateRig(source,mesh,manny,fittingInputPose);
            fittingDraftSource=source;
        }
        void OpenSeparateFitting(FittingView view)
        {
            EndSession();
            if(view==FittingView.Overlay)EnsureFittingMesh();
            EnsureFittingDraft(FittingMesh);
            fittingView=view;moveBones=true;CreateGUI();viewport?.Frame();
        }
        void SaveSeparateSkeleton()
        {
            EndSession();EnsureFittingDraft(FittingMesh);
            ManualRigTools.RequireScene(fittingDraft);
            if(fittingDraft.GetComponentInChildren<Renderer>(true)!=null)throw new InvalidOperationException("Для сохранения выбери отдельный скелет без меша.");
            if(ManualRigTools.Problems(fittingDraft).Length==0)ManualRigTools.Apply(fittingDraft);
            MotionBuilder.EnsureFolder();
            var path=AssetDatabase.GenerateUniqueAssetPath(MotionBuilder.Output+"/Skeleton.prefab");
            var prefab=PrefabUtility.SaveAsPrefabAsset(fittingDraft,path);
            if(prefab==null)throw new InvalidOperationException("Unity не смог сохранить prefab скелета.");
            EditorGUIUtility.PingObject(prefab);Message("Скелет сохранён: "+path);
        }
        void BindFittingMesh()
        {
            EndSession();EnsureFittingMesh();EnsureFittingDraft(FittingMesh);
            if(RigFittingTools.Pending(FittingMesh))throw new InvalidOperationException("Сначала примени или отмени текущую подгонку меша.");
            if(FittingMesh==fittingDraft||FittingMesh.transform.IsChildOf(fittingDraft.transform))
                throw new InvalidOperationException("Выбери меш отдельным объектом.");
            var result=CreateManualCharacter(FittingMesh,fittingDraft,false);
            fittingView=FittingView.Character;
            ShowManualCharacter(result);
        }
        void ManualBindingTab()
        {
            manualParentField=null;
            Text(content,"1  МОДЕЛЬ И ЧЕРНОВИК СКЕЛЕТА","section");
            Text(content,"Модель выбрана сверху. Создай отдельный черновик: его кости можно двигать поверх тела, не деформируя исходник. Сначала останови анимацию и поставь модель в T/A-позу.");
            if(EditorUtility.IsPersistent(character))
                Button(content,"Добавить модель из Project в сцену",()=>{var instance=(GameObject)PrefabUtility.InstantiatePrefab(character);Undo.RegisterCreatedObjectUndo(instance,"Добавить модель для ручной привязки");character=instance;CreateGUI();viewport?.Frame();},"primary");
            Button(content,"Создать черновик Humanoid под модель",()=>{EndSession();manualSkeleton=ManualRigTools.CreateDraft(character);moveBones=true;boneIndex=0;CreateGUI();viewport?.View(0,0);viewport?.FrameScene();Message("Черновик создан. Перемещай голубые суставы по модели. Исходное тело остаётся неподвижным.");},"primary");
            var root=new ObjectField("Ручной скелет"){objectType=typeof(GameObject),allowSceneObjects=true,value=manualSkeleton};content.Add(root);root.RegisterValueChangedCallback(e=>{EndSession();manualSkeleton=e.newValue as GameObject;boneIndex=0;CreateGUI();});
            if(manualSkeleton==null){Text(content,"Можно также выбрать корень своего скелета из Hierarchy и назначить роли ниже.");return;}
            if(EditorUtility.IsPersistent(manualSkeleton)){Text(content,"Добавь скелет в сцену: объект из Project пока нельзя двигать и назначать.");return;}
            if(manualSkeleton==character)content.Add(new HelpBox("Выбран исходный скелет модели. Его перемещение изменяет исходную позу. Для независимой подгонки создай отдельный черновик.",HelpBoxMessageType.Warning));
            ManualRigEditor();
            Text(content,"4  ПРИВЯЖИ ТЕЛО К РУЧНОМУ РИГУ","section");
            var hide=new Toggle{text="Скрыть исходную модель после создания копии",value=manualHideSource};hide.AddToClassList("pin-children");content.Add(hide);hide.RegisterValueChangedCallback(e=>manualHideSource=e.newValue);
            SkinBindingTools.SettingsUI(content,manualSkinning);
            Button(content,"Создать привязанную копию персонажа",BuildManualCharacter,"primary");
            Text(content,"При расчёте новых весов учитываются цепочки костей и связность поверхности. Старые веса можно перенести по ролям Humanoid и именам. Проверь результат в движении и при необходимости поправь веса вручную. Исходные меши и старые веса сохраняются. При повторной привязке SkinnedMesh используется снимок текущей позы; лицевые blend shapes этой копии не переносятся.");
        }
        void ManualRigEditor()
        {
            var rig=EditRig;
            if(PrefabUtility.IsAnyPrefabInstanceRoot(rig))Button(content,"Распаковать этот риг для изменения иерархии",()=>{ManualRigTools.RequireScene(rig);PrefabUtility.UnpackPrefabInstance(rig,PrefabUnpackMode.Completely,InteractionMode.UserAction);CreateGUI();Message("Риг распакован в сцене. Теперь можно менять родительские связи. Файл исходного prefab сохранён.");});
            var position=new Vector3Field("Сдвиг всего рига"){value=rig.transform.position};content.Add(position);position.RegisterValueChangedCallback(e=>Guard(()=>MoveWholeManual(()=>rig.transform.position=e.newValue)));
            var rotation=new Vector3Field("Поворот рига"){value=rig.transform.eulerAngles};content.Add(rotation);rotation.RegisterValueChangedCallback(e=>Guard(()=>MoveWholeManual(()=>rig.transform.eulerAngles=e.newValue)));
            var scale=new FloatField("Масштаб рига"){value=rig.transform.localScale.x};content.Add(scale);scale.RegisterValueChangedCallback(e=>Guard(()=>{if(e.newValue<=.0001f)throw new InvalidOperationException("Нужен положительный масштаб.");MoveWholeManual(()=>rig.transform.localScale=Vector3.one*e.newValue);}));
            Text(content,"2  ВЫСТАВЬ СУСТАВЫ ПОД ТЕЛО","section");
            MirrorToggle(content);
            Text(content,"ЛКМ по точке — выбрать кость; перетаскивание — сдвиг или поворот выбранным инструментом сверху. Для глубины используй локальную ось и вид сбоку. ПКМ + WASD — камера; Shift — точная правка; Ctrl+Z — отмена.");
            var pin=new Toggle{text="Сохранять дочерние суставы на месте",value=pinChildren};pin.AddToClassList("pin-children");content.Add(pin);pin.RegisterValueChangedCallback(e=>pinChildren=e.newValue);
            boneSummary=Text(content,"","rig-status");bonePosition=new Vector3Field("Сустав: позиция");boneRotation=new Vector3Field("Сустав: поворот");content.Add(bonePosition);content.Add(boneRotation);
            bonePosition.RegisterValueChangedCallback(e=>Guard(()=>{if(Bone!=null)ChangeBone(e.newValue,Bone.localRotation);}));boneRotation.RegisterValueChangedCallback(e=>Guard(()=>{if(Bone!=null)ChangeBone(Bone.localPosition,Quaternion.Euler(e.newValue));}));RefreshBoneControls();
            var hierarchy=new Foldout{text="Свои кости и иерархия",value=false};content.Add(hierarchy);
            manualParentField=new ObjectField("Родитель сустава"){objectType=typeof(Transform),allowSceneObjects=true,value=Bone!=null?Bone.parent:null};hierarchy.Add(manualParentField);manualParentField.RegisterValueChangedCallback(e=>Guard(()=>{try{ManualRigTools.Reparent(rig,Bone,e.newValue as Transform);}catch{manualParentField.SetValueWithoutNotify(Bone!=null?Bone.parent:null);throw;}ReloadBones();CreateGUI();Message("Родитель кости изменён с сохранением её положения в мире.");}));
            var newName=new TextField(WorkshopLocalization.Get("Имя новой кости")){value="Joint"};hierarchy.Add(newName);
            Button(hierarchy,"Добавить кость к выбранной",()=>{var added=ManualRigTools.AddBone(rig,Bone,newName.value);ReloadBones();boneIndex=Array.IndexOf(bones,added);CreateGUI();Selection.activeTransform=added;Message("Кость добавлена. Выставь её на модели и назначь роль ниже. Дополнительной кости без роли можно вручную задать веса после привязки.");});
            Text(content,"3  НАЗНАЧЬ КОСТИ ГУМАНОИДА","section");
            Text(content,"Перетащи кость из Hierarchy в нужную роль. Или выбери её в 3D и нажми ← у роли. * — обязательный сустав. Соответствие сохраняется на объекте ручного скелета.");
            var fill=Box(content,"row");Button(fill,"Взять из Avatar",()=>{ManualRigTools.FromAvatar(rig);BuildTab();});Button(fill,"Заполнить по именам",()=>{ManualRigTools.ByName(rig);BuildTab();});
            var map=rig.GetComponent<HumanoidBoneMap>();
            foreach(var role in ManualRigTools.MainRoles)ManualRoleRow(content,map,role);
            var extras=new Foldout{text="Дополнительно: пальцы, глаза и челюсть",value=false};content.Add(extras);
            for(int i=0;i<(int)HumanBodyBones.LastBone;i++)if(!ManualRigTools.MainRoles.Contains((HumanBodyBones)i))ManualRoleRow(extras,map,(HumanBodyBones)i);
            var problems=ManualRigTools.Problems(rig);Text(content,problems.Length==0?"Все обязательные роли назначены. Проверь расположение суставов на модели.":string.Join("\n",problems.Take(8))+(problems.Length>8?"\n… ещё "+(problems.Length-8):""),"rig-status");
            Button(content,"Применить назначения к этому скелету",()=>{ManualRigTools.Apply(rig);BuildTab();Message("Создан Humanoid Avatar по твоим назначениям. Веса существующих мешей не изменены.");});
        }
        void ManualRoleRow(VisualElement parent,HumanoidBoneMap map,HumanBodyBones role)
        {
            var row=Box(parent,"manual-role-row");var label=ManualRigTools.Label(role)+(HumanTrait.RequiredBone((int)role)?" *":"");
            var field=new ObjectField(label){objectType=typeof(Transform),allowSceneObjects=true,value=map!=null?map.Get(role):null,tooltip=role.ToString()};field.AddToClassList("grow");row.Add(field);
            field.RegisterValueChangedCallback(e=>{Guard(()=>ManualRigTools.Assign(EditRig,role,e.newValue as Transform));BuildTab();});
            var assign=Button(row,"←",()=>{if(Bone==null)throw new InvalidOperationException("Выбери кость точкой в 3D или списком сверху.");ManualRigTools.Assign(EditRig,role,Bone);BuildTab();});assign.tooltip="Назначить выбранную в 3D кость";
        }
        void MoveWholeManual(Action edit)
        {
            var rig=EditRig;ManualRigTools.RequireScene(rig);Undo.RecordObject(rig.transform,"Совместить ручной риг");edit();PrefabUtility.RecordPrefabInstancePropertyModifications(rig.transform);EditorSceneManager.MarkSceneDirty(rig.scene);viewport?.Invalidate();SceneView.RepaintAll();
        }
        void BuildManualCharacter()
        {
            EndSession();ManualRigTools.RequireScene(character);
            var result=CreateManualCharacter(character,manualSkeleton,manualHideSource);
            if(manualHideSource&&manualSkeleton!=character){Undo.RecordObject(manualSkeleton,"Скрыть использованный черновик");manualSkeleton.SetActive(false);PrefabUtility.RecordPrefabInstancePropertyModifications(manualSkeleton);}
            ShowManualCharacter(result);
        }
        GameObject CreateManualCharacter(GameObject mesh,GameObject rig,bool hide)
        {
            ManualRigTools.Apply(rig);
            return AutoRigBuilder.Build(mesh,new AutoRigBuilder.Settings{unityTemplate=rig,hideOriginal=hide,rebindSkinnedCopy=true,binding=manualSkinning});
        }
        void ShowManualCharacter(GameObject result)
        {
            character=result;tab=0;ReloadBones();CreateGUI();viewport?.View(0,0);viewport?.FrameScene();Message("Создана копия с твоим скелетом. Проверь движение, поправь веса во вкладке «03 Веса», затем примени анимации через Studio и сохрани prefab.");
        }
    }
}
