using L = EasyCharacterAnimation.WorkshopLocalization;
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace EasyCharacterAnimation
{
    public sealed partial class CharacterWorkshop
    {
        [SerializeField] UnityEngine.Object externalAsset;
        [SerializeField] AnimationClip externalClip;
        [SerializeField] BodyRegion externalRegion;
        [SerializeField] float externalSpeed=1;
        [SerializeField] bool externalLoop=true;
        [SerializeField] bool externalInPlace;
        [SerializeField] bool externalHoldLastPose;
        [SerializeField] string externalRecipeId;
        float externalTime;
        double nextExternalSample;
        Transform[] externalFrozenBones=Array.Empty<Transform>();
        Transform externalMotionAnchor;
        Transform externalLeftLeg, externalRightLeg;
        Vector3 externalAnchorStart, externalViewStart;
        Vector3 externalHeadingStart, externalHeadingAxis;
        Quaternion externalUprightCorrection;
        (Vector3 position,Quaternion rotation)? externalUncorrectedTransform;
        Slider externalTimeline;
        Label externalClock;
        Button externalPlay, externalInPlaceButton;
        Toggle externalLoopToggle;
        public static void UseImportedLibrary(GameObject target,AnimationLibrary set)
        {
            UseCharacter(target);var w=GetWindow<CharacterWorkshop>();w.tab=5;w.SelectExternalLibrary(set);w.CreateGUI();
        }

        void SelectExternalLibrary(AnimationLibrary set)
        {
            EndSession();library=set;
            var recipe=library?.motions.FirstOrDefault(m=>m.preset==MotionPreset.Imported&&m.source!=null);
            if(recipe!=null)UseExternalRecipe(recipe);
            else{externalRecipeId=null;externalAsset=null;externalClip=null;externalHoldLastPose=false;}
        }

        public static void PreviewExternal(GameObject target,AnimationLibrary set,MotionRecipe recipe)
        {
            if(target==null)throw new InvalidOperationException("Сначала выбери персонажа в сцене.");
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Выйди из Play для предпросмотра в редакторе.");
            if(recipe==null||recipe.preset!=MotionPreset.Imported||recipe.source==null)throw new InvalidOperationException("Выбери готовый AnimationClip.");
            UseCharacter(target);var w=GetWindow<CharacterWorkshop>();w.library=set;w.tab=5;
            w.UseExternalRecipe(recipe);w.CreateGUI();w.Guard(w.ToggleExternalPlayback);
        }
        void UseExternalRecipe(MotionRecipe recipe)
        {
            EndSession();externalRecipeId=recipe.id;externalAsset=recipe.source;externalClip=recipe.source;
            externalRegion=recipe.region;externalSpeed=Mathf.Clamp(recipe.speed,.1f,3);externalLoop=recipe.loop;externalHoldLastPose=recipe.holdLastPose;
        }
        void SetExternalAsset(UnityEngine.Object asset)
        {
            EndSession();externalAsset=asset;externalRecipeId=null;externalHoldLastPose=false;
            externalClip=ExternalAnimationImport.Discover(asset).FirstOrDefault();
            if(externalClip!=null)externalLoop=AnimationUtility.GetAnimationClipSettings(externalClip).loopTime;
            BuildTab();
            Message(externalClip==null?"В источнике нет клипов. Для FBX проверь Import Animation.":"Клип выбран. Нажми ▶ под персонажем — Play Mode Unity не нужен.");
        }
        void ClearExternalControls(){externalTimeline=null;externalClock=null;externalPlay=null;externalInPlaceButton=null;externalLoopToggle=null;}
        void ResetExternalTransport(){externalTime=0;nextExternalSample=0;externalFrozenBones=Array.Empty<Transform>();externalMotionAnchor=externalLeftLeg=externalRightLeg=null;UpdateExternalClock();}
        void ExternalClipsTab()
        {
            Text(content,"ГОТОВЫЕ КЛИПЫ В 3D","section");
            Text(content,"Выбери добавленную анимацию из библиотеки или перетащи .anim / FBX из Project. Управление находится прямо под персонажем. Предпросмотр работает вне Play и одновременно виден в Scene.");
            var catalog=ExternalAnimationImport.ProjectLibraries();
            var libraries=new WorkshopDropdown("Библиотека",new[]{"Выбрать библиотеку…"}.Concat(catalog.Select(l=>ExternalAnimationImport.LibraryLabel(l,catalog))).ToList(),Array.IndexOf(catalog,library)+1,firstChoiceOnly:true){name="clip-library-catalog"};
            content.Add(libraries);
            libraries.RegisterValueChangedCallback(_=>Guard(()=>
            {
                SelectExternalLibrary(libraries.index>0?catalog[libraries.index-1]:null);
                BuildTab();
            }));
            Button(content,"Перенести клипы из библиотеки…",()=>{EndSession();ExternalAnimationWindow.UseCatalog(library,character);},"primary").name="clip-library-transfer";
            var recipes=library!=null?library.motions.Where(m=>m.preset==MotionPreset.Imported&&m.source!=null).ToArray():Array.Empty<MotionRecipe>();
            if(externalAsset==null&&externalClip==null&&recipes.Length>0)UseExternalRecipe(recipes[0]);
            var choices=new[]{"Выбрать добавленную анимацию…"}.Concat(recipes.Select(m=>m.title+" · "+L.Get(Regions[(int)m.region]))).ToList();
            int selected=Array.FindIndex(recipes,m=>m.id==externalRecipeId)+1;
            var fromLibrary=new WorkshopDropdown("Из библиотеки",choices,selected,firstChoiceOnly:true);content.Add(fromLibrary);
            fromLibrary.RegisterValueChangedCallback(e=>Guard(()=>{if(fromLibrary.index<1)return;UseExternalRecipe(recipes[fromLibrary.index-1]);BuildTab();}));
            var asset=new ObjectField("Клип / FBX"){objectType=typeof(UnityEngine.Object),allowSceneObjects=false,value=externalAsset};content.Add(asset);
            asset.RegisterValueChangedCallback(e=>Guard(()=>SetExternalAsset(e.newValue)));
            var tools=Box(content,"row");
            Button(tools,"Из выделения Project",()=>{if(!EditorUtility.IsPersistent(Selection.activeObject))throw new InvalidOperationException("Выбери .anim или FBX в Project.");SetExternalAsset(Selection.activeObject);});
            Button(tools,"Импорт папки / клипов…",()=>{EndSession();ExternalAnimationWindow.Use(library,character);});
            Button(tools,"Набор AlterunaFPS",()=>{EndSession();ExternalAnimationWindow.UseFolder(library,character,"Assets/AlterunaFPS/Animations");});
            var clips=ExternalAnimationImport.Discover(externalAsset);
            if(clips.Length>0)
            {
                int index=Mathf.Max(0,Array.IndexOf(clips,externalClip));externalClip=clips[index];
                var clipChoice=new WorkshopDropdown("Клип в файле",clips.Select(c=>c.name).ToList(),index,translateChoices:false);content.Add(clipChoice);
                clipChoice.RegisterValueChangedCallback(e=>{EndSession();externalClip=clips[clipChoice.index];externalRecipeId=null;externalHoldLastPose=false;BuildTab();});
            }
            if(externalClip==null){Text(content,"Клип ещё не выбран. Добавленные в библиотеку анимации появятся в списке сверху.");return;}
            Text(content,externalClip.name+"\n"+(externalClip.humanMotion?"Humanoid":"Generic")+" · "+externalClip.length.ToString("0.00")+" сек. · "+externalClip.frameRate.ToString("0")+" FPS","rig-status");
            var problem=ExternalAnimationImport.Problem(externalClip,character);
            if(problem!=null)content.Add(new HelpBox(problem,HelpBoxMessageType.Warning));
            if(!ReferenceEquals(externalClip,demoPreviewClip))Button(content,"Редактировать кости и ключи…",()=>
            {
                EndSession();var recipe=library!=null?library.motions.FirstOrDefault(m=>m.id==externalRecipeId):null;
                if(recipe==null){if(library==null)throw new InvalidOperationException("Выбери библиотеку для сохранения правки.");recipe=new MotionRecipe{title=externalClip.name,preset=MotionPreset.Imported,source=externalClip,region=externalRegion,loop=externalLoop,holdLastPose=externalHoldLastPose,removeSourceEvents=true};}
                EditImported(character,library,recipe);
            },"primary").SetEnabled(problem==null);
            if(!externalClip.humanMotion&&MotionBuilder.HasHuman(character))
            {
                Text(content,"Generic требует одинаковых путей костей. Для анимаций другого персонажа используй Humanoid-копию FBX.");
                if(string.Equals(Path.GetExtension(AssetDatabase.GetAssetPath(externalAsset)),".fbx",StringComparison.OrdinalIgnoreCase))
                    Button(content,"Создать Humanoid-копию FBX",()=>{EndSession();SetExternalAsset(ExternalAnimationImport.HumanoidCopy(externalAsset));});
            }
            var region=new WorkshopDropdown("Показывать",Regions,(int)externalRegion);content.Add(region);
            region.RegisterValueChangedCallback(e=>{EndSession();externalRegion=(BodyRegion)region.index;Message("Область предпросмотра: "+region.value+". Нажми ▶ для просмотра.");});
            if((externalRegion==BodyRegion.LeftFingers||externalRegion==BodyRegion.RightFingers)&&MotionBuilder.HasHuman(character))
            {
                var hand=externalRegion==BodyRegion.LeftFingers?HumanBodyBones.LeftIndexProximal:HumanBodyBones.RightIndexProximal;
                if(character.GetComponent<Animator>().GetBoneTransform(hand)==null)content.Add(new HelpBox("В Avatar персонажа не назначены кости пальцев этой руки. Клип сохранён, но для сгибания пальцев сначала привяжи их к модели и обнови Avatar.",HelpBoxMessageType.Warning));
            }
            AddSlider(content,"Скорость",.1f,3,externalSpeed,v=>{externalSpeed=v;UpdateExternalClock();});
            externalLoopToggle=new Toggle{text="Повторять по кругу",value=externalLoop};content.Add(externalLoopToggle);
            externalLoopToggle.RegisterValueChangedCallback(e=>externalLoop=e.newValue);
            var hold=new Toggle{text="Удерживать конечную позу",value=externalHoldLastPose};content.Add(hold);hold.RegisterValueChangedCallback(e=>{EndSession();externalHoldLastPose=e.newValue;BuildTab();});
            Text(content,"Выбор области и скорости меняет только предпросмотр. Исходный клип, библиотека и контроллер остаются сохранёнными в прежнем виде.");
            var transport=Box(timelineDock,"row");
            Button(transport,"◀ Кадр",()=>SetExternalTime(externalTime-ExternalFrameStep));
            externalPlay=Button(transport,"▶ Смотреть",ToggleExternalPlayback,"primary");
            externalInPlaceButton=Button(transport,"На месте",ToggleExternalInPlace,"ws-preview-mode");
            externalInPlaceButton.name="externalInPlace";
            externalInPlaceButton.tooltip="Повторяет клип по кругу и удерживает персонажа в кадре. Высота прыжка сохраняется.";
            Button(transport,"Кадр ▶",()=>SetExternalTime(externalTime+ExternalFrameStep));
            Button(transport,"■ Стоп / вернуть позу",()=>{releaseDemoOnEnd=false;try{EndSession();}finally{releaseDemoOnEnd=true;}viewport?.Invalidate();});
            externalTimeline=new Slider("Время клипа",0,ExternalLength){value=externalTime,showInputField=true};timelineDock.Add(externalTimeline);
            externalTimeline.RegisterValueChangedCallback(e=>Guard(()=>SetExternalTime(e.newValue)));
            externalClock=Text(timelineDock,"","clock");UpdateExternalInPlaceControls();UpdateExternalClock();
            if(problem!=null){transport.SetEnabled(false);externalTimeline.SetEnabled(false);}
        }
        bool ExternalInPlaceActive=>tab==5&&externalInPlace&&externalRegion==BodyRegion.FullBody&&externalMotionAnchor!=null;
        Vector3? ExternalPreviewOrigin()
        {
            if(ExternalInPlaceActive)return externalViewStart;
            if(tab!=5||character==null||!externalUncorrectedTransform.HasValue)return null;
            var position=externalUncorrectedTransform.Value.position;
            var parent=character.transform.parent;
            return parent!=null?parent.TransformPoint(position):position;
        }
        void ToggleExternalInPlace()
        {
            externalInPlace=!externalInPlace;
            UpdateExternalInPlaceControls();
            if(ownsPreview)
            {
                try
                {
                    SampleExternal();
                    if(ExternalInPlaceActive)viewport?.Frame();
                }
                catch{EndSession();throw;}
            }
            Message(externalInPlace?"Режим «На месте» включён. Клип повторяется по кругу.":"Режим «На месте» выключен.");
        }
        void UpdateExternalInPlaceControls()
        {
            if(externalInPlaceButton!=null)
            {
                externalInPlaceButton.text=L.Get(externalInPlace?"На месте ✓":"На месте");
                externalInPlaceButton.EnableInClassList("selected",externalInPlace);
            }
            externalLoopToggle?.SetValueWithoutNotify(externalInPlace||externalLoop);
            externalLoopToggle?.SetEnabled(!externalInPlace);
        }
        void CaptureExternalMotionAnchor()
        {
            if(externalMotionAnchor!=null)return;
            var root=character.transform;
            var humanoid=MotionBuilder.HasHuman(character)?character.GetComponent<Animator>():null;
            var hips=humanoid?.GetBoneTransform(HumanBodyBones.Hips);
            var skinRoot=character.GetComponentInChildren<SkinnedMeshRenderer>()?.rootBone;
            externalMotionAnchor=hips??bones.FirstOrDefault(IsExternalPelvis)??(skinRoot!=null&&skinRoot.IsChildOf(root)?skinRoot:root);
            externalAnchorStart=externalMotionAnchor.position;
            externalViewStart=root.position;
            var map=character.GetComponent<HumanoidBoneMap>();
            var rig=character.GetComponent<CharacterAnimationRig>();
            externalLeftLeg=humanoid?.GetBoneTransform(HumanBodyBones.LeftUpperLeg)??map?.Get(HumanBodyBones.LeftUpperLeg)??rig?.leftLeg;
            externalRightLeg=humanoid?.GetBoneTransform(HumanBodyBones.RightUpperLeg)??map?.Get(HumanBodyBones.RightUpperLeg)??rig?.rightLeg;
            externalHeadingStart=ExternalHipHeading();
            if(externalHeadingStart.sqrMagnitude<1e-8f)externalHeadingStart=Vector3.forward;
            externalHeadingAxis=Quaternion.Inverse(externalMotionAnchor.rotation)*externalHeadingStart;
            externalUprightCorrection=ExternalUprightCorrection(root,hips,humanoid?.GetBoneTransform(HumanBodyBones.Head));
        }
        static Quaternion ExternalUprightCorrection(Transform root,Transform hips,Transform head)
        {
            if(hips==null||head==null)return Quaternion.identity;
            var up=root.InverseTransformDirection(head.position-hips.position).normalized;
            var x=Mathf.Abs(up.x);var y=Mathf.Abs(up.y);var z=Mathf.Abs(up.z);
            var axis=x>y&&x>z?Vector3.right:z>y?Vector3.forward:Vector3.up;
            var alignment=Vector3.Dot(up,axis);
            // Some FBX Avatars have an axis-conversion transform on the Animator.
            // Mecanim samples the body in that transform's basis, while the rest skeleton is already converted.
            if(Mathf.Abs(alignment)<.95f)return Quaternion.identity;
            return Quaternion.FromToRotation(root.up,root.TransformDirection(axis*Mathf.Sign(alignment)));
        }
        Vector3 ExternalHipHeading()=>externalLeftLeg!=null&&externalRightLeg!=null?
            Vector3.Cross(externalRightLeg.position-externalLeftLeg.position,Vector3.up):Vector3.zero;
        static bool IsExternalPelvis(Transform bone)
        {
            if(bone==null)return false;
            string name=bone.name;
            int ns=name.LastIndexOf(':');
            if(ns>=0)name=name.Substring(ns+1);
            return name.Equals("Hips",StringComparison.OrdinalIgnoreCase)||name.Equals("Pelvis",StringComparison.OrdinalIgnoreCase)||name.Equals("mixamorigHips",StringComparison.OrdinalIgnoreCase);
        }
        void ReleaseExternalCorrection()
        {
            if(externalUncorrectedTransform.HasValue&&character!=null)
            {
                var (position,rotation)=externalUncorrectedTransform.Value;
                character.transform.SetLocalPositionAndRotation(position,rotation);
            }
            externalUncorrectedTransform=null;
        }
        float ExternalFrameStep=>1f/Mathf.Max(1,externalClip!=null?externalClip.frameRate:30);
        float ExternalLength=>externalHoldLastPose?1:Mathf.Max(.01f,externalClip!=null?externalClip.length:0);
        void EnsureExternalPreview()
        {
            RequireTarget();if(externalClip==null||externalClip.length<=0)throw new InvalidOperationException("Выбери непустой AnimationClip.");
            if(!ownsPreview&&AnimationMode.InAnimationMode())throw new InvalidOperationException("Останови предпросмотр другого окна, затем нажми ▶ здесь.");
            if(preview==null)
            {
                if(UnityHumanoidRig.IsMirrored(character))throw new InvalidOperationException("У старого рига перепутаны стороны. Открой «01 Скелет» → «Исправить стороны Humanoid».");
                var recipe=new MotionRecipe{title=externalClip.name,preset=MotionPreset.Imported,source=externalClip,region=externalRegion,loop=false,holdLastPose=externalHoldLastPose};
                MotionBuilder.Validate(character,recipe);BeginPose();CaptureExternalMotionAnchor();preview=MotionBuilder.Build(character,recipe);preview.hideFlags=HideFlags.HideAndDontSave;
                AuthoringTools.PrepareHumanoidPreview(character,preview,referenceHumanPose);AnimationUtility.SetAnimationEvents(preview,Array.Empty<AnimationEvent>());
                if(externalRegion!=BodyRegion.FullBody)
                    externalFrozenBones=rest.Keys.Where(b=>!BodyRegionUtility.TransformIncluded(character,
                        AnimationUtility.CalculateTransformPath(b,character.transform),externalRegion)).ToArray();
            }
            if(!ownsPreview){AnimationMode.StartAnimationMode();ownsPreview=true;}
        }
        void ToggleExternalPlayback()
        {
            if(playing){playing=false;UpdateExternalClock();return;}
            try
            {
                EnsureExternalPreview();if(externalTime>=ExternalLength)externalTime=0;
                playing=true;lastTick=EditorApplication.timeSinceStartup;nextExternalSample=0;SampleExternal();
                Message("Предпросмотр идёт в 3D-окне и Scene. Пауза сохраняет кадр, Стоп возвращает исходную позу.");
            }
            catch{EndSession();throw;}
        }
        void SetExternalTime(float value)
        {
            playing=false;try{EnsureExternalPreview();externalTime=Mathf.Clamp(value,0,ExternalLength);SampleExternal();}catch{EndSession();throw;}
        }
        void SampleExternal()
        {
            ReleaseExternalCorrection();EnsureExternalPreview();previewSampler.Sample(character,preview,externalTime);
            foreach(var bone in externalFrozenBones)RestoreTransform(bone,rest[bone]);
            if(externalRegion==BodyRegion.FullBody&&externalMotionAnchor!=null)StabilizeExternalOrientation();
            UpdateExternalClock();SceneView.RepaintAll();
        }
        void StabilizeExternalOrientation()
        {
            var root=character.transform;
            var sampled=(root.localPosition,root.localRotation);
            bool correctUp=preview.humanMotion&&Quaternion.Angle(externalUprightCorrection,Quaternion.identity)>.01f;
            if(correctUp)root.rotation=externalUprightCorrection*root.rotation;
            var heading=ExternalHipHeading();
            if(heading.sqrMagnitude<1e-8f)
                heading=Vector3.ProjectOnPlane(externalMotionAnchor.rotation*externalHeadingAxis,Vector3.up);
            var yaw=heading.sqrMagnitude>1e-8f?Vector3.SignedAngle(heading,externalHeadingStart,Vector3.up):0f;
            var pivot=externalMotionAnchor.position;
            var offset=ExternalInPlaceActive?Vector3.ProjectOnPlane(pivot-externalAnchorStart,Vector3.up):Vector3.zero;
            if(!correctUp&&Mathf.Abs(yaw)<.001f&&offset.sqrMagnitude<1e-10f)return;
            externalUncorrectedTransform=sampled;
            var correction=Quaternion.AngleAxis(yaw,Vector3.up);
            root.SetPositionAndRotation(pivot+correction*(root.position-pivot)-offset,correction*root.rotation);
        }
        void UpdateExternalClock()
        {
            externalTimeline?.SetValueWithoutNotify(externalTime);
            if(externalPlay!=null)externalPlay.text=L.Get(playing?"Ⅱ Пауза":"▶ Смотреть");
            if(externalClock!=null&&externalClip!=null)externalClock.text=L.Get(externalTime.ToString("0.00")+" / "+ExternalLength.ToString("0.00")+" s  ·  КАДР "+Mathf.RoundToInt(externalTime*Mathf.Max(1,externalClip.frameRate))+"  ·  ×"+externalSpeed.ToString("0.0"));
        }
        void TickExternal(float dt,double now)
        {
            if(!playing||EditorApplication.isPlayingOrWillChangePlaymode)return;
            try
            {
                if(externalClip==null||character==null){EndSession();return;}
                externalTime+=Mathf.Max(0,dt)*externalSpeed;float length=ExternalLength;
                if(externalTime>=length){if(externalInPlace||externalLoop)externalTime%=length;else{externalTime=length;playing=false;}}
                if(now>=nextExternalSample||!playing){nextExternalSample=now+1d/30;SampleExternal();}
            }
            catch(Exception error){EndSession();Message(error.Message);}
        }
    }
}

namespace EasyCharacterAnimation
{
    public sealed partial class CharacterWorkshop
    {
        [SerializeField] bool importedAutoKey=true,overwriteOriginalClip;
        bool importedPosePending;
        Transform[] importedChangedBones=Array.Empty<Transform>();
        readonly System.Collections.Generic.Dictionary<Transform,PoseLimb> importedIK=new System.Collections.Generic.Dictionary<Transform,PoseLimb>();
        bool ImportedTake=>tab==1&&take!=null&&take.sourceClip!=null;
        public static void EditImported(GameObject target,AnimationLibrary set,MotionRecipe recipe)
        {
            UseCharacter(target);var w=GetWindow<CharacterWorkshop>();
            w.take=ClipEditingTools.CreateDraft(target,set,recipe);w.library=set;w.tab=1;w.time=0;w.moveBones=false;w.overwriteOriginalClip=false;w.importedPosePending=false;
            w.CreateGUI();w.SampleTake();w.Message("Клип открыт для правки. Выбери кадр и кости; автоключ записывает изменения после перетаскивания.");
        }
        void ImportedEditingPanel()
        {
            if(!ImportedTake)return;
            Text(content,"КОРРЕКЦИЯ ГОТОВОГО КЛИПА","section");
            Text(content,"Перемотай кадр и исправь кости в 3D или Scene. Во время перетаскивания воспроизведение приостанавливается. Исходное движение остальных костей сохраняется.");
            var auto=new Toggle{text="Автоключ выбранных костей",value=importedAutoKey};content.Add(auto);auto.RegisterValueChangedCallback(e=>importedAutoKey=e.newValue);
            boneSummary=Text(content,"","rig-status");
            bonePosition=new Vector3Field("Цель / позиция в мире");content.Add(bonePosition);bonePosition.RegisterValueChangedCallback(e=>Guard(()=>{moveBones=true;boneTool?.SetValueWithoutNotify("Перемещение");ChangeBone(Bone.parent!=null?Bone.parent.InverseTransformPoint(e.newValue):e.newValue,Bone.localRotation);}));
            boneRotation=new Vector3Field("Поворот кости (лок.), град.");content.Add(boneRotation);boneRotation.RegisterValueChangedCallback(e=>Guard(()=>{moveBones=false;boneTool?.SetValueWithoutNotify("Вращение");ChangeBone(Bone.localPosition,Quaternion.Euler(e.newValue));}));RefreshBoneControls();
            Text(content,"Humanoid: вращение суставов; перемещение кисти/стопы решается через IK, таз перемещается целиком. Для остальных суставов меняй вращение. Ctrl + клик — несколько костей, Ctrl + Z — отмена.");
            Button(content,"● Записать выбранные кости",()=>RecordImportedSelection(selectedBones));
            var overwrite=new Toggle{text="Перезаписать исходный .anim с резервной копией",value=overwriteOriginalClip};content.Add(overwrite);
            string originalPath=AssetDatabase.GetAssetPath(take.originalClip);bool native=take.originalClip!=null&&!AssetDatabase.IsSubAsset(take.originalClip)&&originalPath.StartsWith("Assets/",StringComparison.Ordinal)&&originalPath.EndsWith(".anim",StringComparison.OrdinalIgnoreCase);
            overwrite.SetEnabled(native);if(!native)overwriteOriginalClip=false;overwrite.RegisterValueChangedCallback(e=>overwriteOriginalClip=e.newValue);
            Text(content,native?"При перезаписи сохраняется ссылка на .anim; резервная копия остаётся в EditedAnimations.":"Клип из FBX сохраняется отдельным .anim. В библиотеке заменяется действие, исходный FBX сохраняется.");
            Button(content,"Заменить действие и применить",()=>SaveImportedEdit(true),"primary").SetEnabled(take.editingLibrary!=null&&take.editingLibrary.motions.Any(m=>m.id==take.editingRecipeId));
            Button(content,"Сохранить новым действием и применить",()=>SaveImportedEdit(false));
            Text(content,"Сохранение применяет новый контроллер. Название, клавиша и слой заменяемого действия сохраняются. Черновик можно продолжить через поле Take.");
        }
        void RecordImportedSelection(System.Collections.Generic.IEnumerable<Transform> selected)
        {
            var changed=selected.Concat(importedPosePending?importedChangedBones:Array.Empty<Transform>()).Distinct().ToArray();ClipEditingTools.RecordSelected(character,take,changed,time);Undo.FlushUndoRecordObjects();importedPosePending=false;
            if(preview!=null)DestroyImmediate(preview);preview=null;SampleTake();RefreshKeys();RefreshBoneControls();viewport?.Invalidate();Message("Коррекция записана: "+time.ToString("0.00")+" сек. Костей: "+changed.Length);
        }
        void SaveImportedEdit(bool replace)
        {
            if(importedPosePending)RecordImportedSelection(importedChangedBones.Length>0?importedChangedBones:selectedBones.ToArray());
            var current=take;EndSession();string path=ClipEditingTools.Save(character,current,replace,overwriteOriginalClip);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(character.scene);BeginPose();BuildTab();SampleTake();Message("Сохранено и применено: "+path);
        }
        PoseLimb ImportedLimb(Transform bone)
        {
            if(character==null||!MotionBuilder.HasHuman(character))return null;var a=character.GetComponent<Animator>();
            foreach(bool left in new[]{true,false})foreach(bool arm in new[]{true,false})
            {
                string side=left?"Left":"Right";HumanBodyBones Role(string suffix)=>(HumanBodyBones)Enum.Parse(typeof(HumanBodyBones),side+suffix);
                if(a.GetBoneTransform(Role(arm?"Hand":"Foot"))==bone)return new PoseLimb{upper=a.GetBoneTransform(Role(arm?"UpperArm":"UpperLeg")),lower=a.GetBoneTransform(Role(arm?"LowerArm":"LowerLeg")),tip=bone,maxBend=170};
            }
            return null;
        }
        void ValidateImportedMove(Transform target)
        {
            if(!ImportedTake)return;ClipEditingTools.ValidateTarget(character,take);
            foreach(var bone in selectedBones.Contains(target)?selectedBones:new System.Collections.Generic.List<Transform>{target})
                if(!BodyRegionUtility.TransformIncluded(character,AnimationUtility.CalculateTransformPath(bone,character.transform),take.region))throw new InvalidOperationException("Эта кость вне области клипа. Выбери кость анимируемой части тела.");
            if(!moveBones||!take.humanoid)return;
            foreach(var bone in selectedBones.Contains(target)?selectedBones:new System.Collections.Generic.List<Transform>{target})
                if(bone!=character.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Hips)&&ImportedLimb(bone)==null)throw new InvalidOperationException("Перемещай кисть, стопу или таз. Для этого сустава выбери инструмент «Вращение».");
        }
        void BeginImportedEdit()
        {
            if(!ImportedTake)return;DisposeImportedIK();importedChangedBones=editingTargets;
            if(!moveBones||!take.humanoid)return;
            foreach(var bone in editingTargets)
            {
                var limb=ImportedLimb(bone);if(limb==null)continue;
                var goal=new GameObject("Clip IK preview"){hideFlags=HideFlags.HideAndDontSave};limb.target=goal.transform;goal.transform.SetPositionAndRotation(bone.position,bone.rotation);importedIK[bone]=limb;
                Undo.RegisterCompleteObjectUndo(new UnityEngine.Object[]{limb.upper,limb.lower},"IK-коррекция кадра");
            }
            importedChangedBones=editingTargets.Concat(importedIK.Values.SelectMany(l=>new[]{l.upper,l.lower,l.tip})).Distinct().ToArray();
        }
        bool MoveImportedIK(Vector3 movement)
        {
            if(!ImportedTake||!moveBones||!take.humanoid)return false;
            foreach(var limb in importedIK.Values)limb.target.SetPositionAndRotation(limb.tip.position+movement,limb.tip.rotation);
            foreach(var bone in editingTargets)if(!importedIK.ContainsKey(bone))bone.position+=movement;
            foreach(var limb in importedIK.Values)limb.Solve(1);return true;
        }
        void DisposeImportedIK(){foreach(var limb in importedIK.Values)if(limb.target!=null)DestroyImmediate(limb.target.gameObject);importedIK.Clear();}
    }
}
