using L = EasyCharacterAnimation.WorkshopLocalization;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

namespace EasyCharacterAnimation
{
    public sealed partial class CharacterWorkshop : EditorWindow
    {
        [SerializeField] GameObject character;
        [SerializeField] AnimationTake take;
        [SerializeField] AnimationLibrary library;
        [SerializeField] GameObject savedCharacterPrefab;
        [SerializeField] int tab, boneIndex;
        Transform[] bones=Array.Empty<Transform>();
        Transform selectedSocket;
        [SerializeField] WeaponGrip selectedWeapon;
        [SerializeField] GameObject gripObjectSelection;
        [SerializeField] int attachmentHandle;
        VisualElement content, keyRow;
        VisualElement timelineDock;
        CharacterTimeline tracks;
        CharacterViewport viewport;
        int viewportUndoGroup;
        bool viewportEditing;
        Transform editingBone;
        DropdownField boneField;
        DropdownField boneTool;
        Vector3Field bonePosition,boneRotation;
        Label boneSummary;
        [SerializeField] bool pinChildren=true;
        Dictionary<Transform,(Vector3,Quaternion)> pinned;
        Slider timeline;
        Label status, clock;
        bool moveBones, playing, ownsPreview, showBones=true;
        float time;
        double lastTick;
        AnimationClip preview;
        readonly AnimationPreviewSampler previewSampler=new AnimationPreviewSampler();
        [SerializeField] int skinSmoothPasses=4;
        [SerializeField] float skinSmoothStrength=.45f;
        [SerializeField] bool showStart = true;
        AnimationClip demoPreviewClip;
        bool releaseDemoOnEnd = true;
        WeightPaintSession painter;
        Toggle weightBrushToggle;
        Dictionary<Transform,(Vector3,Quaternion,Vector3)> rest;
        HumanPose? referenceHumanPose;
        bool restoring;
        static readonly List<string> Regions=new List<string>{"Всё тело","Верх тела","Обе руки","Левая рука","Правая рука","Ноги","Голова и шея","Пальцы левой руки","Пальцы правой руки"};
        [SerializeField] int handleSpace;
        Quaternion HandleOrientation(Transform target,Camera camera)=>handleSpace==1&&target!=null?target.rotation:handleSpace==2&&camera!=null?camera.transform.rotation:Quaternion.identity;
        Transform Bone => boneIndex>=0 && boneIndex<bones.Length ? bones[boneIndex] : null;
        [MenuItem("Tools/Easy Character Animation/Мастерская персонажа")]
        public static void Open() => GetWindow<CharacterWorkshop>("Character Workshop").Show();
        [MenuItem("Tools/Easy Character Animation/Открыть",false,0)]
        static void OpenStudio()=>Open();
        public static void UseCharacter(GameObject target)
        {
            Open();var w=GetWindow<CharacterWorkshop>();w.SetCharacterTarget(target);w.showStart=false;w.CreateGUI();
        }
        void OnEnable()
        {
            SceneView.duringSceneGui+=Scene;
            EditorApplication.update+=Tick;
            EditorApplication.playModeStateChanged+=PlayMode;
            EditorSceneManager.sceneSaving+=Saving;
            AssemblyReloadEvents.beforeAssemblyReload+=BeforeReload;
            Undo.undoRedoPerformed+=OnUndo;
            EditorApplication.projectChanged+=ImportedModelsChanged;
            EditorApplication.hierarchyChanged+=RefreshModelPickers;
        }
        void OnDisable()
        {
            BeforeReload();SceneView.duringSceneGui-=Scene;EditorApplication.update-=Tick;
            EditorApplication.playModeStateChanged-=PlayMode;EditorSceneManager.sceneSaving-=Saving;
            AssemblyReloadEvents.beforeAssemblyReload-=BeforeReload;Undo.undoRedoPerformed-=OnUndo;
            EditorApplication.projectChanged-=ImportedModelsChanged;
            EditorApplication.hierarchyChanged-=RefreshModelPickers;
        }
        void BeforeReload(){EndSession();if(character!=null)RigFittingTools.SaveWorking(character);viewport?.Dispose();viewport=null;}
        void OnLostFocus(){viewport?.EndInteraction();}
        void PlayMode(PlayModeStateChange state)
        {
            EndSession();
            if (state == PlayModeStateChange.EnteredEditMode || state == PlayModeStateChange.EnteredPlayMode)
            {
                liveWeapon = null;
                liveSelection = null;
                if (tab == 10) CreateGUI();
                else BuildTab();
            }
        }
        void Saving(UnityEngine.SceneManagement.Scene s,string p){if(!restoring)EndSession();foreach(var root in s.GetRootGameObjects())foreach(var fit in root.GetComponentsInChildren<RigFittingState>(true))RigFittingTools.SaveWorking(fit.gameObject);}
        void OnUndo(){if(character!=null)RigFittingTools.Refresh(character);if(painter!=null)Guard(()=>painter.Refresh());if(preview!=null)DestroyImmediate(preview);preview=null;viewport?.Invalidate();ReloadBones();if(boneField!=null){boneField.choices=bones.Select(b=>b.name).ToList();if(Bone!=null)boneField.SetValueWithoutNotify(Bone.name);}RefreshKeys();RefreshBoneControls();if(tab==2)SelectPaintBone();if(tab==1&&take!=null&&!viewportEditing&&!restoring){if(take.channels.Count>0)Guard(SampleTake);else{ReleaseSampleForEditing();RestorePose();}}if(tab==0||tab==4||tab>=6)BuildTab();SceneView.RepaintAll();}
        Transform AttachmentTarget()
        {
            if(selectedWeapon!=null){if(attachmentHandle==1||attachmentHandle==2)return selectedWeapon.leftHandTarget;if(attachmentHandle==3)return selectedWeapon.leftElbowHint;}
            return selectedSocket;
        }
        void OnSelectionChange()
        {
            if(syncingSelection)return;
            var selected=Selection.activeTransform;if(selected==null||EditRig==null||!selected.IsChildOf(EditRig.transform))return;
            if(bones.Contains(selected)){selectedBones=Selection.objects.Select(o=>o is GameObject go?go.transform:(o as Component)?.transform).Where(t=>t!=null&&bones.Contains(t)).Distinct().ToList();}
            PickViewport(selected,false);
        }
        void PickViewport(Transform selected){if(selected!=null&&bones.Contains(selected)){selectedBones.Clear();selectedBones.Add(selected);}PickViewport(selected,true);}
        void PickViewport(Transform selected,bool hierarchy)
        {
            if(selected==null)return;int index=Array.IndexOf(bones,selected);
            if(tab==8){poseSelection=selected;}
            if(index>=0){boneIndex=index;boneField?.SetValueWithoutNotify(selected.name);SelectPaintBone();RefreshBoneControls();}
            if(tab==3)
            {
                var socket=selected.GetComponent<AttachmentSocket>();if(socket!=null){selectedSocket=selected;attachmentHandle=0;}
                var grip=selected.GetComponentInParent<WeaponGrip>();if(grip!=null){selectedWeapon=grip;gripObjectSelection=grip.gameObject;if(selected==grip.leftHandTarget)attachmentHandle=1;else if(selected==grip.leftElbowHint)attachmentHandle=3;}
                BuildTab();
            }
            if(tab==8)BuildTab();
            if(hierarchy&&Selection.activeTransform!=selected)Selection.activeTransform=selected;
            SceneView.RepaintAll();
        }
        void BeginViewportEdit(Transform target)
        {
            if(LiveWeaponActive){BeginLiveWeaponDrag(target);return;}
            ValidateImportedMove(target);
            if(UsesManualRig)ManualRigTools.RequireScene(EditRig);else RequireTarget();if(tab!=3&&!(tab==8&&target.GetComponent<PoseHandle>()!=null)&&!bones.Contains(target))throw new InvalidOperationException("Выбери кость или контрол текущего инструмента.");
            if(tab==1){BeginPose();ReleaseSampleForEditing();}playing=false;Undo.IncrementCurrentGroup();viewportUndoGroup=Undo.GetCurrentGroup();if(tab==0&&!SeparateFitting)RigFittingTools.RecordMeshes(character);Undo.RegisterCompleteObjectUndo(target,"Изменить в 3D-окне");viewportEditing=true;editingBone=target;
            if(tab==8){BeginPose();if(!posePreview)CaptureFK();posePreview=true;Undo.RegisterCompleteObjectUndo(bones.Cast<UnityEngine.Object>().ToArray(),"Изменить IK-позу");Undo.RegisterCompleteObjectUndo(PoseRig,"Изменить IK-цель");PoseRig.SetIK(target.GetComponent<PoseHandle>()!=null,false);}
            PrepareGroupEdit(target);
            BeginImportedEdit();
            if(UsesManualRig){var data=EditRig.GetComponent<SkeletonRigDefinition>();if(data!=null){Undo.RegisterCompleteObjectUndo(data,"Изменить twist-оси");Undo.RegisterCompleteObjectUndo(data.twists.Where(t=>t.bone!=null).Select(t=>(UnityEngine.Object)t.bone).ToArray(),"Передвинуть twist-кости");}}
            if(pinned!=null&&pinned.Count>0)Undo.RegisterCompleteObjectUndo(pinned.Keys.Cast<UnityEngine.Object>().ToArray(),"Сохранить дочерние суставы");
        }
        void ReleaseSampleForEditing()
        {
            if(!ownsPreview||!AnimationMode.InAnimationMode())return;
            var pose=bones.Append(character.transform).Distinct().ToDictionary(b=>b,b=>(b.localPosition,b.localRotation,b.localScale));
            AnimationMode.StopAnimationMode();ownsPreview=false;
            previewSampler.Dispose();
            foreach(var item in pose)RestoreTransform(item.Key,item.Value);
        }
        void EditViewport(Transform target,Vector3 movement,Quaternion rotation)
        {
            if(LiveWeaponActive){DragLiveWeaponTarget(movement,rotation);return;}
            if(!viewportEditing)return;if(!MoveImportedIK(movement))TransformGroup(movement,rotation);
            if(ImportedTake)importedPosePending=true;
            if(UsesManualRig){var data=EditRig.GetComponent<SkeletonRigDefinition>();if(data!=null){AdvancedSkeletonTools.RefreshTwists(EditRig,false,editingTargets);foreach(var twist in data.twists)if(editingTargets.Contains(twist.bone))twist.restBone=twist.bone.localRotation;}}
            if(tab==8){if(PoseRig.ikEnabled){foreach(var limb in PoseRig.limbs)if(limb.target==target)limb.CapturePin();SolvePose();}else CaptureFK();}
            if(tab==0&&!SeparateFitting)RigFittingTools.Refresh(character);if(!UsesManualRig&&(tab!=0||!RigFittingTools.Pending(character)))viewport?.Invalidate();RefreshBoneControls();SceneView.RepaintAll();
        }
        void EndViewportEdit(Transform target)
        {
            if(liveDrag!=null){liveDrag=null;return;}
            if(!viewportEditing)return;Undo.CollapseUndoOperations(viewportUndoGroup);viewportEditing=false;editingBone=null;
            foreach(var changed in editingTargets)if(changed!=null)PrefabUtility.RecordPrefabInstancePropertyModifications(changed);
            if(MirrorEdits&&(tab==0||tab==6||tab==7))foreach(var changed in editingTargets){var other=AdvancedSkeletonTools.Opposite(EditRig,changed);if(other!=null)foreach(var t in other.GetComponentsInChildren<Transform>(true))PrefabUtility.RecordPrefabInstancePropertyModifications(t);}
            editingTargets=Array.Empty<Transform>();groupEditOrder=Array.Empty<Transform>();
            if(pinned!=null)foreach(var child in pinned.Keys)if(child!=null)PrefabUtility.RecordPrefabInstancePropertyModifications(child);pinned=null;RefreshBoneControls();
            DisposeImportedIK();
            if(ImportedTake&&importedAutoKey&&importedPosePending&&!restoring){RecordImportedSelection(importedChangedBones);Undo.CollapseUndoOperations(viewportUndoGroup);return;}
            if(tab==0)BuildTab();
            if(tab!=1&&EditRig!=null)EditorSceneManager.MarkSceneDirty(EditRig.scene);
            Message(tab==1?"Поза изменена. Нажми «Записать позу», чтобы сохранить её в текущем кадре.":"Изменение применено в Scene. Ctrl+Z — отменить.");SceneView.RepaintAll();
        }
        void Message(string text){if(status!=null){status.text=L.Get(text);status.parent?.EnableInClassList("ws-error",false);}}
        void ErrorMessage(string text){Message(text);status?.parent?.EnableInClassList("ws-error",true);}
        void Guard(Action action){try{action();}catch(Exception e){ErrorMessage(e.Message);}}
        static VisualElement Box(VisualElement parent,string css)
        {var el=new VisualElement();el.AddToClassList(css);parent.Add(el);return el;}
        static Label Text(VisualElement parent,string value,string css="muted")
        {var l=new Label(value);l.AddToClassList(css);parent.Add(l);return l;}
        Button Button(VisualElement parent,string text,Action action,string css=null)
        {var b=new Button(()=>Guard(action)){text=text};if(css!=null)b.AddToClassList(css);parent.Add(b);return b;}
        public void CreateGUI()
        {
            titleContent=new GUIContent("Character Studio");
            viewport?.Dispose();viewport=null;
            rootVisualElement.Clear();minSize=new Vector2(1000,720);
            WorkshopTheme.Apply(rootVisualElement);
            var page=Box(rootVisualElement,"studio");
            page.AddToClassList("workshop-page");
            page.AddToClassList("ws-shell");
            int uiSize=EditorPrefs.GetInt("ECA.Workshop.UiSize",0);
            page.EnableInClassList("ui-large",uiSize==1);page.EnableInClassList("ui-xl",uiSize==2);
            tab=Mathf.Clamp(tab,0,SectionTitles.Length-1);
            page.RegisterCallback<GeometryChangedEvent>(e=>{page.EnableInClassList("compact-height",rootVisualElement.contentRect.height<850);page.EnableInClassList("ws-narrow",rootVisualElement.contentRect.width<1280);});
            ShellHeader(page);var body=Box(page,"ws-body");ShellNavigation(body);var stage=ShellStage(body);
            float maxInspector=Mathf.Max(300,position.width-(position.width<1280?158:190)-320);
            var workspace=new TwoPaneSplitView(1,Mathf.Clamp(inspectorWidth,300,maxInspector),TwoPaneSplitViewOrientation.Horizontal){name="studioSplit"};workspace.AddToClassList("ws-split");stage.Add(workspace);
            var visual=Box(workspace,"workshop-visual");var common=Box(visual,"ws-selection-bar");
            ReloadBones();
            boneField=new WorkshopDropdown("Кость",bones.Select(b=>b.name).ToList(),bones.Length==0?-1:boneIndex,translateChoices:false);boneField.AddToClassList("grow");common.Add(boneField);
            boneField.RegisterValueChangedCallback(e=>{boneIndex=boneField.index;SelectPaintBone();if(Bone!=null)PickViewport(Bone);SceneView.RepaintAll();});
            selectionCount=Text(common,"Выделено: "+selectedBones.Count,"viewport-caption");selectionCount.tooltip="Ctrl + клик добавляет или убирает кость. Перетаскивай любую выбранную кость, чтобы двигать всю группу.";
            boneTool=new WorkshopDropdown(new List<string>{"Перемещение","Вращение"},moveBones?0:1){tooltip="Инструмент для выбранной кости или группы. Ctrl + клик — добавить кость в выделение."};common.Add(boneTool);boneTool.SetEnabled(tab==0||tab==1||tab==6||tab==7||tab==8);boneTool.RegisterValueChangedCallback(e=>moveBones=boneTool.index==0);
            if(tab==10&&EditorApplication.isPlaying)
            {
                boneField.style.display=DisplayStyle.None;
                selectionCount.style.display=DisplayStyle.None;
                boneTool.SetEnabled(true);
            }
            var space=new ToolbarMenu{text=new[]{"Оси: мир","Оси: кость","Оси: экран"}[handleSpace],name="handleSpace",tooltip="Система координат вращения и перемещения. Свободно — трекбол; цветные кольца — вращение вокруг конкретной оси."};common.Add(space);
            for(int i=0;i<3;i++){int mode=i;space.menu.AppendAction(L.Get(new[]{"Мировые оси","Локальные оси кости","Оси камеры"}[i]),_=>{viewport?.EndInteraction();handleSpace=mode;space.text=L.Get(new[]{"Оси: мир","Оси: кость","Оси: экран"}[mode]);viewport?.Invalidate();SceneView.RepaintAll();},_=>handleSpace==mode?DropdownMenuAction.Status.Checked:DropdownMenuAction.Status.Normal);}
            var visibility=new Toggle("Кости"){value=showBones};common.Add(visibility);visibility.RegisterValueChangedCallback(e=>{showBones=e.newValue;SceneView.RepaintAll();});
            viewport=new CharacterViewport
            {
                Source=()=>LiveWeaponActive?liveWeapon.Animator.gameObject:ViewportSource,OriginOverride=ExternalPreviewOrigin,
                ActiveDragSurface=()=>LiveWeaponActive&&liveSelection==liveWeapon.Weapon?liveSelection:null,
                TranslationHandles=()=>LiveWeaponActive,
                Bones=()=>LiveWeaponActive?liveWeapon.Targets:bones,Selected=()=>LiveWeaponActive?liveSelection:tab==3?AttachmentTarget():tab==8?PoseSelected:Bone,ShowBones=()=>showBones,
                PreferControls=()=>tab==8&&PoseRig!=null&&PoseRig.ikEnabled,PointPlacement=()=>tab==7&&placingLandmark,PlacePoint=PlaceLandmark,ExtraPoints=LandmarkPositions,
                ExtraSegments=PhysicsSegments,RequestRepaint=Repaint,
                CanEdit=()=>LiveWeaponActive||(!showStart&&!EditorApplication.isPlayingOrWillChangePlaymode&&tab!=4&&tab!=5&&(!UsesManualRig||(EditRig!=null&&!EditorUtility.IsPersistent(EditRig)))&&(tab!=2||painter?.enabled==true)),MoveTool=()=>tab==3?attachmentHandle!=2:moveBones,
                HandleFrame=()=>HandleOrientation(LiveWeaponActive?liveSelection:tab==3?AttachmentTarget():tab==8?PoseSelected:Bone,viewport?.PreviewCamera),HandlePivot=()=>LiveWeaponActive&&liveSelection!=null?liveSelection.position:tab==3&&AttachmentTarget()!=null?AttachmentTarget().position:tab==8&&PoseSelected!=null?PoseSelected.position:SelectionPivot(),
                Weights=()=>painter,Picked=t=>{if(LiveWeaponActive)PickLiveWeaponTarget(t);else PickViewport(t);},SelectWithModifiers=(t,m)=>LiveWeaponActive?PickLiveWeaponTarget(t):SelectViewport(t,m),IsSelected=t=>LiveWeaponActive?t==liveSelection:IsBoneSelected(t),BeginEdit=BeginViewportEdit,Edit=EditViewport,EndEdit=EndViewportEdit,Error=ErrorMessage
            };
            visual.Add(viewport);timelineDock=Box(visual,"timeline-dock");
            var inspector=Box(workspace,"ws-inspector-shell");inspector.name="studioInspector";
            inspector.RegisterCallback<GeometryChangedEvent>(e=>{if(inspector.panel!=null&&e.newRect.width>=300&&e.newRect.width<rootVisualElement.contentRect.width)inspectorWidth=e.newRect.width;});
            var inspectorHeader=Box(inspector,"ws-inspector-header");inspectorHeader.tooltip="Перетащи разделитель слева, чтобы изменить ширину панели.";Text(inspectorHeader,"Настройки","ws-inspector-title");Text(inspectorHeader,"ИНСТРУМЕНТ "+(tab+1).ToString("00"),"ws-inspector-index");
            var scroll=new ScrollView(ScrollViewMode.Vertical){name="studioSettings",horizontalScrollerVisibility=ScrollerVisibility.Hidden};scroll.AddToClassList("workshop-content");scroll.AddToClassList("workshop-inspector");inspector.Add(scroll);content=scroll;
            var footer=Box(page,"ws-footer");Box(footer,"ws-status-light");status=Text(footer,"Готово. Ctrl + клик — несколько костей. ПКМ + WASD — камера. Ctrl + Z — отмена.","status");
            L.Apply(page);
            BuildTab();
        }
        void ReloadBones(){bones=UsesManualRig?ManualBones():AuthoringTools.Bones(character);boneIndex=Mathf.Clamp(boneIndex,-1,Mathf.Max(0,bones.Length-1));RefreshSelection();}
        void RequireTarget()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Выйди из Play перед редактированием.");
            if(character==null||EditorUtility.IsPersistent(character)||!character.scene.IsValid())throw new InvalidOperationException("Выбери персонажа в сцене.");
            if(!character.activeInHierarchy)throw new InvalidOperationException("Включи персонажа в Hierarchy перед редактированием.");
            if(tab!=0&&RigFittingTools.Pending(character))throw new InvalidOperationException("Сначала примени или отмени подгонку в разделе «01 Подгонка скелета».");
            if(bones.Length==0)throw new InvalidOperationException("Сначала добавь скелет через «Добавить Humanoid».");
        }
        void BuildTab()
        {
            if(content==null)return;content.Clear();timeline=null;keyRow=null;clock=null;tracks=null;bonePosition=null;boneRotation=null;boneSummary=null;weightBrushToggle=null;
            UpdateShell();
            ClearExternalControls();timelineDock?.Clear();if(timelineDock!=null)timelineDock.EnableInClassList("is-hidden",tab!=1&&tab!=5);
            if(EditorApplication.isPlayingOrWillChangePlaymode){if(tab==9)PhysicsPlayTab();else if(tab==10){DrawLiveWeaponPose();if(liveWeapon==null&&character!=null&&character.GetComponent<ShooterAnimationRig>()!=null)ShooterTab();}else Text(content,"Для редактирования выйди из Play. Для проверки готовых действий используй Animation Studio.");FinishInspector();return;}
            if(showStart){StartTab();FinishInspector();return;}
            manualParentField=null;
            if(tab==0)
            {
                FittingSources();
                if(SeparateFitting)
                {
                    if(fittingDraft!=null)ManualRigEditor();
                    FinishInspector();SceneView.RepaintAll();return;
                }
            }
            if(character==null){EmptyCharacter();FinishInspector();return;}
            if(tab!=6&&tab!=7&&bones.Length==0){EmptyRig();FinishInspector();return;}
            if(RigFittingTools.Pending(character)&&tab!=0){content.Add(new HelpBox("Подгонка суставов ещё не применена. Тело зафиксировано, Animator приостановлен.",HelpBoxMessageType.Info));Button(content,"Продолжить подгонку скелета",()=>SwitchSection(0),"primary");FinishInspector();return;}
            if(tab==0)RigTab();if(tab==1)TimelineTab();if(tab==2)WeightsTab();if(tab==3)AttachmentsTab();if(tab==4)HotkeysTab();if(tab==5)ExternalClipsTab();if(tab==6)ManualBindingTab();if(tab==7)AdvancedSkeletonTab();if(tab==8)PoseTab();if(tab==9)PhysicsTab();if(tab==10)ShooterTab();FinishInspector();SceneView.RepaintAll();
        }
        void RigTab()
        {
            bool humanoid=MotionBuilder.HasHuman(character);
            Text(content,humanoid?"UNITY HUMANOID · +Y ВВЕРХ · +Z ВПЕРЁД":"GENERIC · РОДНАЯ ИЕРАРХИЯ КОСТЕЙ","section");
            Text(content,"Left / Right — стороны самого персонажа. В виде спереди его правая рука находится слева на экране.");
            if(UnityHumanoidRig.IsMirrored(character))content.Add(new HelpBox("У старого автоскелета перепутаны стороны. Исправь Humanoid перед переносом анимаций.",HelpBoxMessageType.Warning));
            if(humanoid)
            {
                Button(content,"Исправить стороны Humanoid",()=>{EndSession();bool changed=UnityHumanoidRig.FixSides(character);ReloadBones();CreateGUI();viewport?.View(0,0);viewport?.FrameScene();Message(changed?"Стороны исправлены. Avatar смотрит вдоль +Z; геометрия и веса сохранены. Повторно примени библиотеку в Studio для обновления старых заготовок.":"Стороны Humanoid уже правильные.");});
                Button(content,"Вернуть T-позу Avatar и вид спереди",()=>{EndSession();if(RigFittingTools.Pending(character))RigFittingTools.Cancel(character);UnityHumanoidRig.ReferencePose(character);viewport?.Invalidate();viewport?.View(0,0);viewport?.FrameScene();RefreshBoneControls();});
            }
            Text(content,"1  ПОДГОНИ СКЕЛЕТ ПОД НЕПОДВИЖНОЕ ТЕЛО","section");
            MirrorToggle(content);
            Text(content,"Двигай и вращай суставы внутри модели. Привязка компенсируется во время правки: поверхность, веса и blend shapes сохраняются. Начать можно кнопкой или первым перемещением кости.");
            if(RigFittingTools.Pending(character))content.Add(new HelpBox("Меш зафиксирован. Двигай кости в плагине, Scene или Inspector. Нажми «Применить новые суставы», чтобы завершить подгонку.",HelpBoxMessageType.Info));
            Button(content,"Начать подгонку с неподвижным телом",()=>{EndSession();RigFittingTools.Begin(character);moveBones=true;boneTool?.SetValueWithoutNotify("Перемещение");BuildTab();viewport?.Invalidate();}).SetEnabled(!RigFittingTools.Pending(character));
            Text(content,"Нажми на голубую точку кости. Выбери «Перемещение» над 3D-областью и перетащи сустав. Ctrl + клик — выделить несколько костей. Для глубины поверни камеру ПКМ или выбери локальную ось. Shift — точная правка, Ctrl+Z — отмена.");
            boneSummary=Text(content,"", "rig-status");
            var pin=new Toggle{text="Только выбранный сустав (дочерние на месте)",value=pinChildren};pin.AddToClassList("pin-children");content.Add(pin);pin.RegisterValueChangedCallback(e=>pinChildren=e.newValue);
            Text(content,"Включено: соседние дочерние суставы остаются на месте. Выключено: кость перемещает всю свою ветку.");
            bonePosition=new Vector3Field("Позиция (лок.)");content.Add(bonePosition);bonePosition.RegisterValueChangedCallback(e=>Guard(()=>ChangeBone(e.newValue,Bone.localRotation)));
            boneRotation=new Vector3Field("Поворот (град.)");content.Add(boneRotation);boneRotation.RegisterValueChangedCallback(e=>Guard(()=>ChangeBone(Bone.localPosition,Quaternion.Euler(e.newValue))));RefreshBoneControls();
            Text(content,"2  ПРИМЕНИ ПОДГОНКУ","section");
            Button(content,"Применить новые суставы",()=>{EndSession();RequireTarget();AuthoringTools.Rebind(character);ReloadBones();BuildTab();viewport?.Invalidate();RefreshBoneControls();Message("Подгонка применена: положение тела и суставов сохранено. Теперь можно проверять анимации.");},"primary");
            Button(content,"Отменить всю подгонку",()=>{EndSession();RigFittingTools.Cancel(character);ReloadBones();BuildTab();viewport?.Invalidate();}).SetEnabled(RigFittingTools.Pending(character));
            Text(content,"Новые суставы фиксируются без изменения поверхности и без пересчёта весов. Исходные меши и Avatar сохраняются. Для дальнейшей доводки используй «Веса и деформации»; для поз и движения — редактор анимации.");
            Text(content,"3  СОХРАНИ ГОТОВОГО ПЕРСОНАЖА","section");
            Button(content,"Сохранить персонажа в отдельный prefab",()=>{EndSession();RequireTarget();savedCharacterPrefab=CharacterPrefabExport.Save(character);BuildTab();EditorGUIUtility.PingObject(savedCharacterPrefab);Message("Готовый персонаж сохранён: "+AssetDatabase.GetAssetPath(savedCharacterPrefab)+". Для новых сцен добавляй эту копию.");},"primary");
            Text(content,"Копия сохраняет исправленный Avatar, меш, веса, крепления и контроллер. После ручной подгонки сначала привяжи тело к новым суставам. Старые prefab остаются отдельными версиями.");
            if(savedCharacterPrefab!=null){var saved=new ObjectField("Готовый prefab"){objectType=typeof(GameObject),allowSceneObjects=false,value=savedCharacterPrefab};saved.SetEnabled(false);content.Add(saved);}
            Button(content,"Открыть библиотеку движений",()=>AnimationWindow.UseCharacter(character));
        }
        void RefreshBoneControls()
        {
            if(selectionCount!=null)selectionCount.text=L.Get("Выделено: "+selectedBones.Count);
            bool valid=Bone!=null;bonePosition?.SetEnabled(valid);boneRotation?.SetEnabled(valid);if(!valid){boneField?.SetValueWithoutNotify("");if(boneSummary!=null)boneSummary.text=L.Get("Кости не выбраны. Ctrl + клик — добавить или убрать кость.");return;}
            boneField?.SetValueWithoutNotify(Bone.name);
            bonePosition?.SetValueWithoutNotify(ImportedTake?Bone.position:Bone.localPosition);boneRotation?.SetValueWithoutNotify(Bone.localEulerAngles);
            if(ImportedTake&&take.humanoid)bonePosition?.SetEnabled(Bone==character.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Hips)||ImportedLimb(Bone)!=null);
            if(UsesManualRig)manualParentField?.SetValueWithoutNotify(Bone.parent);
            if(boneSummary!=null)boneSummary.text=L.Get((selectedBones.Count>1?"Выделено костей: "+selectedBones.Count+"\nАктивная: ":"Выбрана: ")+Bone.name+"\nРодитель: "+(Bone.parent!=null?Bone.parent.name:"—"));
        }
        void ChangeBone(Vector3 position,Quaternion rotation)
        {
            if(Bone==null)return;var bone=Bone;BeginViewportEdit(bone);
            try{var world=bone.parent!=null?bone.parent.TransformPoint(position):position;var worldRotation=bone.parent!=null?bone.parent.rotation*rotation:rotation;EditViewport(bone,world-bone.position,worldRotation*Quaternion.Inverse(bone.rotation));}
            finally{EndViewportEdit(bone);}
        }
        void HotkeysTab()
        {
            Text(content,"АНИМАЦИИ ПО КЛАВИШАМ","section");
            var field=new ObjectField("Библиотека"){objectType=typeof(AnimationLibrary),allowSceneObjects=false,value=library};content.Add(field);field.RegisterValueChangedCallback(e=>{library=e.newValue as AnimationLibrary;BuildTab();});
            AnimationHotkeyPanel.Build(content,library,character,Message);
            Button(content,"Открыть библиотеку в Studio",()=>AnimationWindow.UseLibrary(library,character));
        }
        void BeginPose()
        {
            RequireTarget();if(rest!=null)return;
            rest=bones.Append(character.transform).Distinct().ToDictionary(b=>b,b=>(b.localPosition,b.localRotation,b.localScale));
            if(MotionBuilder.HasHuman(character)){var pose=new HumanPose();using(var handler=new HumanPoseHandler(character.GetComponent<Animator>().avatar,character.transform))handler.GetHumanPose(ref pose);referenceHumanPose=pose;}
        }
        void RestorePose()
        {
            if(rest==null)return;
            foreach(var entry in rest)RestoreTransform(entry.Key,entry.Value);
            SceneView.RepaintAll();
        }
        static void RestoreTransform(Transform bone,(Vector3 position,Quaternion rotation,Vector3 scale) pose)
        {
            if(bone==null)return;
            bone.SetLocalPositionAndRotation(pose.position,pose.rotation);
            bone.localScale=pose.scale;
        }
        void EndSession()
        {
            restoring=true;
            try
            {
                viewport?.EndInteraction();
                if(viewportEditing)EndViewportEdit(editingBone);
                StopLiveWeaponPreview();
                playing=false;
                ReleaseExternalCorrection();
                if(ownsPreview&&AnimationMode.InAnimationMode())AnimationMode.StopAnimationMode();ownsPreview=false;
                previewSampler.Dispose();
                if(preview!=null)DestroyImmediate(preview);preview=null;
                RestorePose();rest=null;referenceHumanPose=null;
                ResetExternalTransport();
                if(releaseDemoOnEnd&&demoPreviewClip!=null)
                {
                    if(externalClip==demoPreviewClip)externalClip=null;
                    if(externalAsset==demoPreviewClip)externalAsset=null;
                    DestroyImmediate(demoPreviewClip);demoPreviewClip=null;
                }
                painter?.Dispose();painter=null;
                posePreview=false;fkPose=null;placingLandmark=false;anatomySurface?.Dispose();anatomySurface=null;
                DisposeImportedIK();importedPosePending=false;
            }
            finally{restoring=false;}
        }
        void TimelineTab()
        {
            Text(content,"КЛЮЧЕВЫЕ КАДРЫ","section");
            Text(content,ImportedTake?"Правь готовый клип на выбранном кадре. Автоключ сохраняет изменения выбранных костей после перетаскивания; остальные каналы продолжают исходное движение.":"Поставь время → поверни кость в 3D-окне или Scene → «Записать позу». Повтори в другом кадре. Между ключами строится плавное движение. Выбранная область определяет, какие части тела записывать.");
            var row=Box(content,"row");
            var field=new ObjectField("Take"){objectType=typeof(AnimationTake),allowSceneObjects=false,value=take};field.AddToClassList("grow");row.Add(field);
            field.RegisterValueChangedCallback(e=>{EndSession();take=e.newValue as AnimationTake;time=0;BuildTab();});
            Button(row,"Новый take",()=>{RequireTarget();MotionBuilder.EnsureFolder();take=CreateInstance<AnimationTake>();AssetDatabase.CreateAsset(take,AssetDatabase.GenerateUniqueAssetPath(MotionBuilder.Output+"/AnimationTake.asset"));time=0;BuildTab();});
            if(take==null)return;
            if(ImportedTake)
            {
                try{ClipEditingTools.ValidateTarget(character,take);}
                catch(InvalidOperationException error)
                {
                    content.Add(new HelpBox(error.Message,HelpBoxMessageType.Info));
                    Button(content,"Выбрать клип для этого персонажа",()=>SwitchSection(5),"primary");
                    return;
                }
            }
            BeginPose();
            var takeName=new TextField(WorkshopLocalization.Get("Имя анимации")){value=take.name};content.Add(takeName);takeName.RegisterValueChangedCallback(e=>{Undo.RecordObject(take,"Имя анимации");take.name=string.IsNullOrWhiteSpace(e.newValue)?"Animation":e.newValue;EditorUtility.SetDirty(take);});
            if(Bone!=null&&!AuthoringTools.InRegion(take.region,Bone.name))
            {
                int first=Array.FindIndex(bones,b=>AuthoringTools.InRegion(take.region,b.name));
                if(first>=0){boneIndex=first;boneField?.SetValueWithoutNotify(Bone.name);}
            }
            ImportedEditingPanel();
            var area=new WorkshopDropdown("Записывать",Regions,(int)take.region);content.Add(area);area.SetEnabled(take.channels.Count==0);
            area.RegisterValueChangedCallback(e=>{Undo.RecordObject(take,"Область записи");take.region=(BodyRegion)area.index;EditorUtility.SetDirty(take);});
            var duration=new FloatField("Длительность, сек."){value=take.duration};content.Add(duration);
            var fps=new IntegerField("Кадров в секунду"){value=take.fps};content.Add(fps);fps.RegisterValueChangedCallback(e=>{Undo.RecordObject(take,"Частота кадров");take.fps=Mathf.Clamp(e.newValue,1,120);EditorUtility.SetDirty(take);});
            duration.RegisterValueChangedCallback(e=>{Undo.RecordObject(take,"Длительность");take.duration=Mathf.Clamp(Mathf.Max(e.newValue,take.Times().LastOrDefault()),.1f,120);EditorUtility.SetDirty(take);timeline.highValue=take.duration;});
            var loop=new Toggle("Цикл"){value=take.loop};content.Add(loop);loop.RegisterValueChangedCallback(e=>{Undo.RecordObject(take,"Цикл");take.loop=e.newValue;EditorUtility.SetDirty(take);});
            var transport=Box(timelineDock,"row");
            Button(transport,"◀ Кадр",()=>SetTime(time-1f/take.fps));Button(transport,"▶ / Пауза",()=>{RequireTarget();if(take.channels.Count==0)throw new InvalidOperationException("Запиши минимум два ключа.");playing=!playing;lastTick=EditorApplication.timeSinceStartup;});
            Button(transport,"Кадр ▶",()=>SetTime(time+1f/take.fps));
            Button(transport,"Вернуть исходную позу",()=>{EndSession();BeginPose();time=0;timeline.SetValueWithoutNotify(0);});
            timeline=new Slider("Время",0,take.duration){value=time,showInputField=true};timelineDock.Add(timeline);timeline.RegisterValueChangedCallback(e=>Guard(()=>SetTime(e.newValue)));
            clock=Text(timelineDock,"", "clock");
            var actions=Box(timelineDock,"row");
            Button(actions,"● Записать позу",()=>{BeginPose();if(ImportedTake){RecordImportedSelection(selectedBones);return;}AuthoringTools.Record(character,take,time);if(preview!=null)DestroyImmediate(preview);preview=null;RefreshKeys();Message("Ключ записан: "+time.ToString("0.00")+" сек.");},"primary");
            Button(actions,"Сохранить take",()=>{AssetDatabase.SaveAssetIfDirty(take);Message("Ключи сохранены в "+AssetDatabase.GetAssetPath(take));});
            Button(actions,"Удалить ключи всех частей в кадре",()=>DeleteTimelineKeys(null,time,true));
            var keyScroll=new ScrollView(ScrollViewMode.Horizontal);keyScroll.AddToClassList("timeline-key-scroll");timelineDock.Add(keyScroll);keyRow=Box(keyScroll,"timeline-keys");RefreshKeys();
            tracks=new CharacterTimeline(()=>Guard(()=>SetTime(tracks.RequestedTime)),(group,key,frame)=>Guard(()=>DeleteTimelineKeys(group,key,frame)),(group,key,offset)=>Guard(()=>MoveTimelineKey(group,key,offset)));timelineDock.Add(tracks);tracks.Refresh(character,take,time);
            var libField=new ObjectField("Библиотека"){objectType=typeof(AnimationLibrary),allowSceneObjects=false,value=library};content.Add(libField);libField.RegisterValueChangedCallback(e=>library=e.newValue as AnimationLibrary);
            libField.SetEnabled(!ImportedTake);
            if(!ImportedTake)
            {
                Button(content,"Экспортировать .anim",()=>ExportTake(false));Button(content,"Экспортировать и добавить в библиотеку",()=>ExportTake(true));
                Text(content,"Сохранение take сохраняет ключи; экспорт создаёт отдельный AnimationClip. После добавления в библиотеку примени набор в Studio. Частичные take будут играть отдельным слоем. Для цикла запиши одинаковую позу в начале и конце.");
            }
            if(time>0&&take.channels.Count>0)rootVisualElement.schedule.Execute(()=>{if(tab==1&&!playing&&take!=null&&character!=null&&!EditorApplication.isPlayingOrWillChangePlaymode)Guard(SampleTake);}).ExecuteLater(20);
        }
        void RefreshKeys()
        {
            if(keyRow==null||take==null)return;keyRow.Clear();
            foreach(float key in take.Times()){float t=key;Button(keyRow,"◆ "+key.ToString("0.00"),()=>SetTime(t));}
            if(clock!=null)clock.text=L.Format("{0} с  /  КАДР {1}  /  КЛЮЧИ: {2}",time.ToString("0.00"),Mathf.RoundToInt(time*take.fps),take.Times().Length);
            tracks?.Refresh(character,take,time);
        }
        void MoveTimelineKey(int group,float sourceTime,int offset)
        {
            if(take==null)return;
            int fps=Mathf.Max(1,take.fps);
            float destination=(Mathf.RoundToInt(sourceTime*fps)+offset)/(float)fps;
            if(destination<0||destination>take.duration)
                throw new InvalidOperationException("Ключ уже находится у границы клипа.");
            var changes=take.channels.Where(channel=>CharacterTimeline.Group(character,channel)==group)
                .Select(channel=>(channel.curve,index:Array.FindIndex(channel.curve.keys,key=>Mathf.Abs(key.time-sourceTime)<.0001f)))
                .Where(change=>change.index>=0).ToArray();
            if(changes.Length==0)return;
            if(changes.Any(change=>change.curve.keys.Any(key=>Mathf.RoundToInt(key.time*fps)==Mathf.RoundToInt(destination*fps))))
                throw new InvalidOperationException("На соседнем кадре уже есть ключ этой части. Освободи этот кадр перед сдвигом.");
            viewport?.EndInteraction();
            Undo.RegisterCompleteObjectUndo(take,"Сдвинуть ключи части тела");
            foreach(var change in changes)
            {
                var key=change.curve[change.index];
                key.time=destination;
                change.curve.MoveKey(change.index,key);
            }
            EditorUtility.SetDirty(take);
            if(preview!=null)DestroyImmediate(preview);
            preview=null;
            SetTime(destination);
            RefreshKeys();
            RefreshBoneControls();
            viewport?.Invalidate();
            Message("Ключи части «"+CharacterTimeline.GroupName(group)+"» перенесены на кадр "+Mathf.RoundToInt(destination*fps)+".");
        }
        void DeleteTimelineKeys(int? group,float? key,bool wholeFrame)
        {
            if(take==null||!take.HasKeys(character,group,key,wholeFrame))return;
            viewport?.EndInteraction();playing=false;Undo.IncrementCurrentGroup();Undo.RecordObject(take,"Удалить ключи дорожек");
            take.DeleteKeys(character,group,key,wholeFrame);EditorUtility.SetDirty(take);Undo.FlushUndoRecordObjects();
            importedPosePending=false;importedChangedBones=Array.Empty<Transform>();
            if(preview!=null)DestroyImmediate(preview);preview=null;
            if(key.HasValue)time=Mathf.Clamp(Mathf.Round(key.Value*Mathf.Max(1,take.fps))/Mathf.Max(1,take.fps),0,take.duration);
            if(take.channels.Count>0)SampleTake();else{EndSession();BeginPose();timeline?.SetValueWithoutNotify(time);}
            RefreshKeys();RefreshBoneControls();viewport?.Invalidate();
            Message((group.HasValue?"Ключи части «"+CharacterTimeline.GroupName(group.Value)+"»":"Ключи всех частей")+(key.HasValue?" удалены в кадре "+Mathf.RoundToInt(key.Value*Mathf.Max(1,take.fps)):" удалены во всём клипе")+". Ctrl+Z — отменить.");
        }
        void SetTime(float value)
        {
            BeginPose();playing=false;time=Mathf.Clamp(Mathf.Round(value*take.fps)/take.fps,0,take.duration);SampleTake();
        }
        void SampleTake()
        {
            if(take==null||take.channels.Count==0)return;
            BeginPose();
            if(!ownsPreview)
            {
                if(AnimationMode.InAnimationMode())throw new InvalidOperationException("Останови предпросмотр другого окна.");
                AnimationMode.StartAnimationMode();ownsPreview=true;
            }
            if(preview==null){preview=take.Clip();AuthoringTools.PrepareHumanoidPreview(character,preview,referenceHumanPose);}
            previewSampler.Sample(character,preview,time);
            if(take.region!=BodyRegion.FullBody&&rest!=null)
                foreach(var entry in rest)
                    if(entry.Key!=null&&!BodyRegionUtility.TransformIncluded(character,AnimationUtility.CalculateTransformPath(entry.Key,character.transform),take.region))
                        RestoreTransform(entry.Key,entry.Value);
            timeline?.SetValueWithoutNotify(time);if(clock!=null)clock.text=L.Format("{0} с  /  КАДР {1}",time.ToString("0.00"),Mathf.RoundToInt(time*take.fps));SceneView.RepaintAll();
            tracks?.SetTime(time);
        }
        public string ExportTake(bool addToLibrary)
        {
            if(take==null||take.channels.Count==0)throw new InvalidOperationException("Нет записанных ключей.");
            if(addToLibrary&&library==null)throw new InvalidOperationException("Выбери библиотеку.");
            MotionBuilder.EnsureFolder();var clip=take.Clip();string path=AssetDatabase.GenerateUniqueAssetPath(MotionBuilder.Output+"/Authored.anim");AssetDatabase.CreateAsset(clip,path);
            if(addToLibrary){Undo.RecordObject(library,"Добавить авторскую анимацию");library.motions.Add(new MotionRecipe{title=take.name,preset=MotionPreset.Imported,source=clip,region=take.region,loop=take.loop});EditorUtility.SetDirty(library);}
            AssetDatabase.SaveAssets();EditorGUIUtility.PingObject(clip);Message("Сохранено: "+path);return path;
        }
        double nextFittingRefresh;
        void RefreshFittedSurface()
        {
            if(!RigFittingTools.Refresh(character))return;
            viewport?.Invalidate();
            RefreshBoneControls();
            SceneView.RepaintAll();
        }
        void Tick()
        {
            double now=EditorApplication.timeSinceStartup;float dt=(float)(now-lastTick);lastTick=now;
            if(!EditorApplication.isPlayingOrWillChangePlaymode&&RigFittingTools.Pending(character)&&now>=nextFittingRefresh)
            {
                nextFittingRefresh=now+.05;
                Guard(RefreshFittedSurface);
            }
            if(tab==8){TickPose(now);return;}
            if(tab==5){TickExternal(dt,now);return;}
            if(!playing||take==null||Application.isPlaying)return;
            try{time+=dt;if(time>take.duration){if(take.loop)time%=take.duration;else{time=take.duration;playing=false;}}SampleTake();}
            catch(Exception error){EndSession();ErrorMessage(error.Message);}
        }
        void WeightsTab()
        {
            Text(content,"РУЧНАЯ КИСТЬ ВЕСОВ","section");
            Text(content,"Синий — вес выбранной кости 0, красный — 1. Создай редактируемую копию меша, включи кисть и рисуй ЛКМ по поверхности в Scene. Alt оставляет управление камерой. Ctrl+Z отменяет мазок. До четырёх костей на вершину; сумма весов нормализуется.");
            var skins=character.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(s=>s.sharedMesh!=null&&s.bones.Length>0).ToArray();
            if(skins.Length==0){Text(content,"Нет SkinnedMeshRenderer: сначала привяжи меш к скелету.");return;}
            var choice=new WorkshopDropdown("Меш",skins.Select(s=>s.transform==character.transform?s.name:AnimationUtility.CalculateTransformPath(s.transform,character.transform)).ToList(),0,translateChoices:false){name="weight-mesh-picker"};content.Add(choice);
            var controls=new VisualElement();content.Add(controls);
            void Load()
            {
                painter?.Dispose();painter=null;weightBrushToggle=null;controls.Clear();
                if(choice.index<0||choice.index>=skins.Length)return;
                try{painter=new WeightPaintSession(skins[choice.index]);}
                catch(InvalidOperationException error){controls.Add(new HelpBox(error.Message,HelpBoxMessageType.Warning));return;}
                SelectPaintBone();BuildWeightControls(controls);
            }
            choice.RegisterValueChangedCallback(_=>Guard(Load));Load();
        }
        void BuildWeightControls(VisualElement panel)
        {
            Button(panel,"Создать редактируемую копию меша",()=>{painter.MakeEditable();UpdateWeightBrushToggle();Message("Копия создана. Теперь можно рисовать веса.");},"primary");
            weightBrushToggle=new Toggle("Кисть включена"){name="weight-brush-enabled"};panel.Add(weightBrushToggle);
            weightBrushToggle.RegisterValueChangedCallback(e=>{painter.enabled=e.newValue;SceneView.RepaintAll();});UpdateWeightBrushToggle();
            var colors=new Toggle("Показывать цвета весов"){value=true};panel.Add(colors);colors.RegisterValueChangedCallback(e=>{painter.showColors=e.newValue;SceneView.RepaintAll();});
            AddSlider(panel,"Радиус в мире",.005f,.5f,.08f,v=>painter.radius=v);AddSlider(panel,"Сила",.01f,1,.25f,v=>painter.strength=v);AddSlider(panel,"Целевой вес",0,1,1,v=>painter.target=v);
            Text(panel,"КАЧЕСТВО ПРИВЯЗКИ","section");
            var smoothPasses=new IntegerField("Проходы сглаживания"){value=skinSmoothPasses};panel.Add(smoothPasses);smoothPasses.RegisterValueChangedCallback(e=>skinSmoothPasses=Mathf.Clamp(e.newValue,1,24));
            AddSlider(panel,"Плавность переходов",.05f,1,skinSmoothStrength,v=>skinSmoothStrength=v);
            Button(panel,"Сгладить веса на новой копии",()=>{painter.SmoothCopy(skinSmoothPasses,skinSmoothStrength);UpdateWeightBrushToggle();viewport?.Invalidate();Message(SkinBindingTools.Report(painter.skin.sharedMesh,painter.skin.bones.Length)+"\nИсходные веса сохранены отдельным мешем. Ctrl+Z — вернуть назначение.");},"primary");
            Button(panel,"Проверить качество весов",()=>Message(SkinBindingTools.Report(painter.skin.sharedMesh,painter.skin.bones.Length)));
            Button(panel,"Обновить поверхность кисти",()=>painter.Refresh());Button(panel,"Сохранить веса",()=>{AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(character.scene);Message("Меш сохранён. Сохрани сцену, чтобы сохранить назначение копии.");});
            Text(panel,"Кисть действует по радиусу в 3D, включая близкие вершины на обратной стороне тонкой детали. После Undo назначения меша создай новую редактируемую копию. Положение скелета меняй во вкладке «Скелет».");
        }
        void SelectPaintBone()
        {
            if(painter==null)return;int index=Bone!=null?Array.IndexOf(painter.skin.bones,Bone):-1;
            painter.selectedBone=index;
            if(index<0){painter.enabled=false;if(Bone!=null)Message("У выбранного меша нет этой кости. Выбери другой меш или другую кость.");}
            painter.Colors();UpdateWeightBrushToggle();
        }
        void UpdateWeightBrushToggle()
        {
            if(weightBrushToggle==null||painter==null)return;
            weightBrushToggle.SetEnabled(painter.editable!=null&&painter.selectedBone>=0);
            weightBrushToggle.SetValueWithoutNotify(painter.enabled);
        }
        void AttachmentsTab()
        {
            Text(content,"ОРУЖИЕ И ПРЕДМЕТЫ","section");
            Text(content,"Предмет следует выбранной кости. Ниже можно настроить IK левой руки для предмета, прикреплённого к правой кисти. IK проверяется в Play Mode.");
            var quick=Box(content,"row");Button(quick,"Правая кисть",()=>Hand(HumanBodyBones.RightHand));Button(quick,"Левая кисть",()=>Hand(HumanBodyBones.LeftHand));
            var id=new TextField(WorkshopLocalization.Get("Имя крепления")){value="WeaponSocket"};content.Add(id);
            var item=new ObjectField("Предмет / prefab"){objectType=typeof(GameObject),allowSceneObjects=true};content.Add(item);
            Button(content,"Создать крепление и прикрепить предмет",()=>{RequireTarget();selectedSocket=AuthoringTools.Socket(Bone,id.value,item.value as GameObject);BuildTab();Message("Крепление создано. Настрой локальные смещение и поворот ниже.");},"primary");
            var sockets=character.GetComponentsInChildren<AttachmentSocket>(true);
            if(sockets.Length==0)return;
            int selected=Array.FindIndex(sockets,s=>s.transform==selectedSocket);if(selected<0)selected=0;selectedSocket=sockets[selected].transform;
            var existing=new WorkshopDropdown("Крепление",sockets.Select(s=>s.name).ToList(),selected,translateChoices:false);content.Add(existing);existing.RegisterValueChangedCallback(e=>{selectedSocket=sockets[existing.index].transform;BuildTab();});
            var position=new Vector3Field("Смещение"){value=selectedSocket.localPosition};content.Add(position);position.RegisterValueChangedCallback(e=>Guard(()=>{Undo.RecordObject(selectedSocket,"Смещение крепления");selectedSocket.localPosition=e.newValue;PrefabUtility.RecordPrefabInstancePropertyModifications(selectedSocket);}));
            var rotation=new Vector3Field("Поворот"){value=selectedSocket.localEulerAngles};content.Add(rotation);rotation.RegisterValueChangedCallback(e=>Guard(()=>{Undo.RecordObject(selectedSocket,"Поворот крепления");selectedSocket.localEulerAngles=e.newValue;PrefabUtility.RecordPrefabInstancePropertyModifications(selectedSocket);}));
            var scale=new Vector3Field("Масштаб"){value=selectedSocket.localScale};content.Add(scale);scale.RegisterValueChangedCallback(e=>Guard(()=>{Undo.RecordObject(selectedSocket,"Масштаб крепления");selectedSocket.localScale=e.newValue;PrefabUtility.RecordPrefabInstancePropertyModifications(selectedSocket);}));
            WeaponSection();
        }
        void WeaponSection()
        {
            if(selectedWeapon!=null&&!selectedWeapon.transform.IsChildOf(character.transform))selectedWeapon=null;
            Text(content,"ДВУРУЧНЫЙ ХВАТ • HUMANOID IK","section");
            if(gripObjectSelection==null&&selectedWeapon!=null)gripObjectSelection=selectedWeapon.gameObject;
            var weaponField=new ObjectField("Оружие в сцене"){objectType=typeof(GameObject),allowSceneObjects=true,value=gripObjectSelection};content.Add(weaponField);
            weaponField.RegisterValueChangedCallback(e=>{gripObjectSelection=e.newValue as GameObject;selectedWeapon=gripObjectSelection!=null?gripObjectSelection.GetComponent<WeaponGrip>():null;BuildTab();});
            Button(content,"Создать точки кисти и локтя на предмете",()=>{RequireTarget();selectedWeapon=WeaponIKSetup.Targets(character,gripObjectSelection);BuildTab();Message("Точки созданы у текущих кисти и локтя. Подгони LeftHandGrip под оружие перед включением IK.");});
            if(selectedWeapon==null){Text(content,"Выбери прикреплённый к правой кисти экземпляр предмета и создай точки хвата.");return;}
            Text(content,"LeftHandGrip — положение и ориентация левой кисти; LeftElbowHint — направление локтя. Цель должна находиться в пределах досягаемости руки. Начальные точки копируют текущую позу, а не угадывают геометрию оружия.");
            var tool=new WorkshopDropdown("Манипулятор в Scene",new List<string>{"Крепление • позиция","Левая кисть • позиция","Левая кисть • поворот","Локоть • позиция"},attachmentHandle);content.Add(tool);tool.RegisterValueChangedCallback(e=>{attachmentHandle=tool.index;SceneView.RepaintAll();});
            var target=new ObjectField("Цель левой кисти"){objectType=typeof(Transform),allowSceneObjects=true,value=selectedWeapon.leftHandTarget};content.Add(target);target.RegisterValueChangedCallback(e=>GripEdit(()=>selectedWeapon.leftHandTarget=e.newValue as Transform));
            var hint=new ObjectField("Подсказка локтя"){objectType=typeof(Transform),allowSceneObjects=true,value=selectedWeapon.leftElbowHint};content.Add(hint);hint.RegisterValueChangedCallback(e=>GripEdit(()=>selectedWeapon.leftElbowHint=e.newValue as Transform));
            var hold=new Toggle("Удерживать левой рукой"){value=selectedWeapon.holdWithLeftHand};content.Add(hold);hold.RegisterValueChangedCallback(e=>GripEdit(()=>selectedWeapon.holdWithLeftHand=e.newValue));
            AddSlider(content,"Сила позиции",0,1,selectedWeapon.positionWeight,v=>GripEdit(()=>selectedWeapon.positionWeight=v));
            AddSlider(content,"Сила поворота",0,1,selectedWeapon.rotationWeight,v=>GripEdit(()=>selectedWeapon.rotationWeight=v));
            AddSlider(content,"Подсказка локтя",0,1,selectedWeapon.elbowWeight,v=>GripEdit(()=>selectedWeapon.elbowWeight=v));
            AddSlider(content,"Плавность, сек.",0,1,selectedWeapon.blendSeconds,v=>GripEdit(()=>selectedWeapon.blendSeconds=v));
            if(selectedWeapon.leftHandTarget!=null)
            {
                var p=new Vector3Field("Кисть • локальная позиция"){value=selectedWeapon.leftHandTarget.localPosition};content.Add(p);p.RegisterValueChangedCallback(e=>GripTransform(selectedWeapon.leftHandTarget,()=>selectedWeapon.leftHandTarget.localPosition=e.newValue));
                var r=new Vector3Field("Кисть • локальный поворот"){value=selectedWeapon.leftHandTarget.localEulerAngles};content.Add(r);r.RegisterValueChangedCallback(e=>GripTransform(selectedWeapon.leftHandTarget,()=>selectedWeapon.leftHandTarget.localEulerAngles=e.newValue));
            }
            if(selectedWeapon.leftElbowHint!=null)
            {
                var p=new Vector3Field("Локоть • локальная позиция"){value=selectedWeapon.leftElbowHint.localPosition};content.Add(p);p.RegisterValueChangedCallback(e=>GripTransform(selectedWeapon.leftElbowHint,()=>selectedWeapon.leftElbowHint.localPosition=e.newValue));
            }
            Button(content,"Включить двуручный хват на персонаже",()=>{RequireTarget();WeaponIKSetup.Configure(character,selectedWeapon);Message("IK настроен. Сохрани сцену и включи Play. Для отпускания руки отключи «Удерживать левой рукой» в WeaponGrip.");},"primary");
            Text(content,"Если контроллер не содержит IK-слой, создаётся его копия. Система поддерживает Humanoid; точность ограничена длиной руки и качеством Avatar. Это хват, без прицеливания, отдачи и анимации пальцев.");
        }
        void GripEdit(Action edit){Guard(()=>{Undo.RecordObject(selectedWeapon,"Настройка хвата");edit();PrefabUtility.RecordPrefabInstancePropertyModifications(selectedWeapon);});}
        void GripTransform(Transform target,Action edit){Guard(()=>{Undo.RecordObject(target,"Точка хвата");edit();PrefabUtility.RecordPrefabInstancePropertyModifications(target);SceneView.RepaintAll();});}
        void Hand(HumanBodyBones hand)
        {
            var a=character.GetComponent<Animator>();if(a==null||!a.isHuman)throw new InvalidOperationException("Для быстрого выбора нужен Humanoid Avatar. Иначе выбери кость вручную.");
            int index=Array.IndexOf(bones,a.GetBoneTransform(hand));if(index<0)throw new InvalidOperationException("Кисть отсутствует в списке костей.");boneIndex=index;boneField.index=index;SceneView.RepaintAll();
        }
        static void AddSlider(VisualElement parent,string label,float min,float max,float value,Action<float> action)
        {var s=new Slider(label,min,max){value=value,showInputField=true};parent.Add(s);s.RegisterValueChangedCallback(e=>action(Mathf.Clamp(e.newValue,min,max)));}
        void Scene(SceneView view)
        {
            if(EditRig==null||Application.isPlaying)return;
            if(Event.current.type==EventType.Repaint&&RigFittingTools.Pending(character))Guard(RefreshFittedSurface);
            if(showStart)return;
            if(tab==9){PhysicsScene();return;}
            if(tab==7)
            {
                foreach(var point in LandmarkPositions()){Handles.color=Color.green;Handles.SphereHandleCap(0,point,Quaternion.identity,HandleUtility.GetHandleSize(point)*.055f,EventType.Repaint);}
                if(placingLandmark){HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));if(Event.current.type==EventType.MouseDown&&Event.current.button==0&&!Event.current.alt){PlaceLandmark(HandleUtility.GUIPointToWorldRay(Event.current.mousePosition));Event.current.Use();return;}}
            }
            if(tab==2&&painter!=null){Guard(()=>painter.Scene(view));return;}
            if(showBones)
            {
                var old=Handles.zTest;Handles.zTest=CompareFunction.Always;
                foreach(var bone in bones)
                {
                    if(bone==null)continue;Handles.color=IsBoneSelected(bone)?new Color(1,.7f,.2f):new Color(.2f,.85f,1,.8f);
                    if(bone.parent!=null&&bones.Contains(bone.parent))Handles.DrawAAPolyLine(3,bone.position,bone.parent.position);
                    float size=HandleUtility.GetHandleSize(bone.position)*.045f;
                    if(Handles.Button(bone.position,Quaternion.identity,size,size,Handles.SphereHandleCap)){SelectViewport(bone,Event.current.control||Event.current.command);view.Repaint();}
                }
                Handles.zTest=old;
            }
            if(tab==3&&selectedSocket!=null)
            {
                Transform handle=selectedSocket;
                if(selectedWeapon!=null){if(attachmentHandle==1||attachmentHandle==2)handle=selectedWeapon.leftHandTarget;else if(attachmentHandle==3)handle=selectedWeapon.leftElbowHint;}
                if(handle==null)return;
                Handles.color=new Color(.25f,1,.65f);Handles.Label(handle.position,handle.name);
                EditorGUI.BeginChangeCheck();var p=handle.position;var r=handle.rotation;
                if(attachmentHandle==2)r=Handles.RotationHandle(r,p);else p=Handles.PositionHandle(p,r);
                if(EditorGUI.EndChangeCheck()){Undo.RecordObject(handle,"Переместить точку хвата");handle.SetPositionAndRotation(p,r);PrefabUtility.RecordPrefabInstancePropertyModifications(handle);}
                return;
            }
            if(tab==8){PoseScene(view);return;}
            if(Bone==null||(tab!=0&&tab!=1&&tab!=6&&tab!=7))return;
            EditorGUI.BeginChangeCheck();
            var center=SelectionPivot();var frame=HandleOrientation(Bone,view.camera);var newPosition=center;var newRotation=frame;
            if(moveBones)newPosition=Handles.PositionHandle(center,frame);
            else newRotation=Handles.RotationHandle(frame,center);
            if(EditorGUI.EndChangeCheck())Guard(()=>
            {
                if(!viewportEditing)BeginViewportEdit(Bone);
                EditViewport(Bone,newPosition-center,newRotation*Quaternion.Inverse(frame));
            });
            if(Event.current.rawType==EventType.MouseUp&&viewportEditing)EndViewportEdit(editingBone);
        }
    }
}
