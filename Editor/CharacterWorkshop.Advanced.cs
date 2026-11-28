using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace EasyCharacterAnimation
{
    public sealed partial class CharacterWorkshop
    {
        [SerializeField] int advancedSpines=5,advancedTwists=1;
        [SerializeField] bool advancedFingers=true,mirrorRig=true;
        [SerializeField] bool mirrorFitting;
        bool MirrorEdits => tab == 0 ? mirrorFitting : mirrorRig;
        [SerializeField] RigNaming advancedNaming;
        [SerializeField] SkeletonRigProfile skeletonProfile;
        [SerializeField] HumanBodyBones landmarkRole=HumanBodyBones.Hips;
        [SerializeField] float landmarkDepth;
        [SerializeField] bool landmarkCenterDepth=true;
        AnatomicalPlacement anatomySurface;
        bool placingLandmark;
        GameObject EditRig=>SeparateFitting?fittingDraft:UsesManualRig?manualSkeleton:character;
        void AdvancedSkeletonTab()
        {
            Text(content,"РАСШИРЕННЫЙ HUMANOID","section");
            Text(content,"Создай независимый черновик, выставь суставы поверх модели, затем привяжи копию тела. Left — левая сторона персонажа; +Y вверх, +Z вперёд.");
            var naming=new EnumField("Профиль имён",advancedNaming);content.Add(naming);naming.RegisterValueChangedCallback(e=>{advancedNaming=(RigNaming)e.newValue;if(advancedNaming==RigNaming.MannyQuinn)advancedSpines=5;BuildTab();});
            var spine=new IntegerField("Суставы спины (1–8)"){value=advancedSpines};content.Add(spine);spine.RegisterValueChangedCallback(e=>advancedSpines=Mathf.Clamp(e.newValue,1,8));
            var fingers=new Toggle("Все пальцы (30 костей)"){value=advancedFingers};content.Add(fingers);fingers.RegisterValueChangedCallback(e=>advancedFingers=e.newValue);
            var twist=new IntegerField("Twist на сегмент (0–3)"){value=advancedTwists};content.Add(twist);twist.RegisterValueChangedCallback(e=>advancedTwists=Mathf.Clamp(e.newValue,0,3));
            Text(content,"Twist распределяется на плечах, предплечьях, бёдрах и голенях. Позвоночник сверх трёх костей сохраняется как дополнительные взвешиваемые суставы.");
            if(advancedNaming==RigNaming.MannyQuinn)content.Add(new HelpBox("Это профиль имён и Humanoid с пальцами/twist. Точную иерархию и корректирующие кости UE5 копируй из своего эталонного FBX через «Добавить Humanoid → UE5». Сам FBX Epic в плагин не включён.",HelpBoxMessageType.Info));
            Button(content,"Создать новый расширенный скелет",()=>{EndSession();manualSkeleton=AdvancedSkeletonTools.Create(character,advancedSpines,advancedFingers,advancedTwists,advancedNaming);moveBones=true;boneIndex=0;CreateGUI();viewport?.View(0,0);viewport?.Frame();Message("Черновик создан. Подгони суставы, затем создай привязанную копию.");},"primary");
            var root=new ObjectField("Черновик скелета"){objectType=typeof(GameObject),allowSceneObjects=true,value=manualSkeleton};content.Add(root);root.RegisterValueChangedCallback(e=>{EndSession();manualSkeleton=e.newValue as GameObject;ReloadBones();CreateGUI();});
            var profiles=new Foldout{text="Профили скелетов",value=true};content.Add(profiles);
            var profile=new ObjectField("Сохранённый профиль"){objectType=typeof(SkeletonRigProfile),allowSceneObjects=false,value=skeletonProfile};profiles.Add(profile);profile.RegisterValueChangedCallback(e=>skeletonProfile=e.newValue as SkeletonRigProfile);
            Button(profiles,"Сохранить черновик новым профилем",()=>{if(manualSkeleton==null)throw new InvalidOperationException("Выбери черновик.");MotionBuilder.EnsureFolder();skeletonProfile=AdvancedSkeletonTools.Capture(manualSkeleton,advancedNaming);AssetDatabase.CreateAsset(skeletonProfile,AssetDatabase.GenerateUniqueAssetPath(MotionBuilder.Output+"/SkeletonProfile.asset"));AssetDatabase.SaveAssets();BuildTab();EditorGUIUtility.PingObject(skeletonProfile);});
            Button(profiles,"Создать черновик из профиля",()=>{EndSession();manualSkeleton=AdvancedSkeletonTools.Instantiate(skeletonProfile,character);moveBones=true;CreateGUI();viewport?.Frame();});
            if(manualSkeleton==null)return;
            Text(content,"РАЗМЕЩЕНИЕ И ОСИ","section");
            MirrorToggle(content);
            var keep=new Toggle("Дочерние суставы на месте"){value=pinChildren};content.Add(keep);keep.RegisterValueChangedCallback(e=>pinChildren=e.newValue);
            boneSummary=Text(content,"","rig-status");bonePosition=new Vector3Field("Позиция сустава");boneRotation=new Vector3Field("Поворот сустава");content.Add(bonePosition);content.Add(boneRotation);
            bonePosition.RegisterValueChangedCallback(e=>Guard(()=>{if(Bone!=null)ChangeBone(e.newValue,Bone.localRotation);}));boneRotation.RegisterValueChangedCallback(e=>Guard(()=>{if(Bone!=null)ChangeBone(Bone.localPosition,Quaternion.Euler(e.newValue));}));RefreshBoneControls();
            var axis=new WorkshopDropdown("Ось вдоль кости",new List<string>{"+X","+Y","+Z","−X","−Y","−Z"},1);content.Add(axis);var roll=new FloatField("Поворот вокруг оси °");content.Add(roll);
            Button(content,"Направить ось на дочерний сустав",()=>{var a=new[]{Vector3.right,Vector3.up,Vector3.forward,Vector3.left,Vector3.down,Vector3.back}[axis.index];AdvancedSkeletonTools.AimAxis(manualSkeleton,Bone,a,roll.value);if(mirrorRig){RegisterMirrorUndo(Bone);AdvancedSkeletonTools.Mirror(manualSkeleton,Bone,true);}viewport?.Invalidate();RefreshBoneControls();});
            var map=manualSkeleton.GetComponent<HumanoidBoneMap>();var data=manualSkeleton.GetComponent<SkeletonRigDefinition>();
            var link=map?.bones.FirstOrDefault(b=>b.bone==Bone);
            if(link!=null&&data!=null&&(link.role.ToString().Contains("UpperArm")||link.role.ToString().Contains("UpperLeg")))
            {
                var bend=data.bends.FirstOrDefault(b=>b.role==link.role);var field=new Vector3Field("Направление сгиба"){value=bend?.direction??Vector3.forward};content.Add(field);
                field.RegisterValueChangedCallback(e=>{Undo.RecordObject(data,"Направление сгиба");if(bend==null){bend=new RigBend{role=link.role};data.bends.Add(bend);}bend.direction=e.newValue;var other=AdvancedSkeletonTools.Opposite(manualSkeleton,Bone);var otherLink=map.bones.FirstOrDefault(b=>b.bone==other);if(mirrorRig&&otherLink!=null){var ob=data.bends.FirstOrDefault(b=>b.role==otherLink.role);if(ob==null){ob=new RigBend{role=otherLink.role};data.bends.Add(ob);}ob.direction=new Vector3(-e.newValue.x,e.newValue.y,e.newValue.z);}EditorUtility.SetDirty(data);});
            }
            var landmarks=new Foldout{text="Подгонка по анатомическим точкам",value=true};content.Add(landmarks);
            Text(landmarks,"Выбери сустав и щёлкни по поверхности тела в 3D. Точки зелёные. После разметки нажми «Подогнать». Дочерние суставы без отметки сохранят своё положение.");
            var roleField=new EnumField("Отметить сустав",landmarkRole);landmarks.Add(roleField);roleField.RegisterValueChangedCallback(e=>landmarkRole=(HumanBodyBones)e.newValue);
            var center=new Toggle("Глубина по центру тела"){value=landmarkCenterDepth};landmarks.Add(center);center.RegisterValueChangedCallback(e=>landmarkCenterDepth=e.newValue);
            var depth=new FloatField("Сдвиг вглубь, м"){value=landmarkDepth};landmarks.Add(depth);depth.RegisterValueChangedCallback(e=>landmarkDepth=e.newValue);
            var marking=new Toggle("Ставить точки ЛКМ"){value=placingLandmark};landmarks.Add(marking);marking.RegisterValueChangedCallback(e=>Guard(()=>{placingLandmark=e.newValue;if(!placingLandmark){anatomySurface?.Dispose();anatomySurface=null;}}));
            Text(landmarks,"Отмечено: "+(character.GetComponent<AnatomicalLandmarks>()?.points.Count??0));
            Button(landmarks,"Подогнать скелет по точкам",()=>{int count=AnatomicalPlacement.Fit(character,manualSkeleton);viewport?.Invalidate();RefreshBoneControls();Message("Выставлено суставов: "+count+". Проверь сбоку и вручную уточни глубину.");});
            Button(landmarks,"Очистить точки",()=>{var points=character.GetComponent<AnatomicalLandmarks>();if(points!=null){Undo.RecordObject(points,"Очистить анатомические точки");points.points.Clear();}BuildTab();});
            Text(content,"ПРИМЕНИТЬ К МОДЕЛИ","section");
            Button(content,"Обновить Avatar черновика",()=>{EndSession();ManualRigTools.Apply(manualSkeleton);Message("Avatar обновлён. Можно привязать копию модели.");});
            Button(content,"Создать привязанную копию персонажа",BuildManualCharacter,"primary");
            Button(content,"Назначения и иерархия → Привязка",()=>{EndSession();tab=6;CreateGUI();});
        }
        void MirrorToggle(VisualElement parent)
        {
            bool fitting = tab == 0;
            var mode = new WorkshopDropdown("Стороны скелета",
                new List<string> { "По отдельности", "Зеркально" }, MirrorEdits ? 1 : 0)
            {
                name = "skeleton-side-mode",
                tooltip = "По отдельности меняются выбранные кости. Зеркально правка повторяется на противоположной стороне."
            };
            parent.Add(mode);
            mode.RegisterValueChangedCallback(_ =>
            {
                viewport?.EndInteraction();
                if (fitting) mirrorFitting = mode.index == 1;
                else mirrorRig = mode.index == 1;
            });
        }
        void RegisterMirrorUndo(Transform target)
        {
            if(!MirrorEdits||EditRig==null)return;var other=AdvancedSkeletonTools.Opposite(EditRig,target);if(other==null)return;
            Undo.RegisterCompleteObjectUndo(other.GetComponentsInChildren<Transform>(true).Cast<UnityEngine.Object>().ToArray(),"Зеркальное редактирование");
        }
        void PlaceLandmark(Ray ray)
        {
            Guard(()=>{
                if(landmarkRole==HumanBodyBones.LastBone)throw new InvalidOperationException("Выбери сустав вместо LastBone.");
                anatomySurface??=new AnatomicalPlacement(character);
                if(!anatomySurface.Raycast(ray,out var hit)){Message("Щёлкни по поверхности модели.");return;}
                var p=hit.point+ray.direction*landmarkDepth;
                if(landmarkCenterDepth){var center=ManualRigTools.ModelBounds(character).center;var forward=character.transform.forward;p-=forward*Vector3.Dot(p-center,forward);}
                AnatomicalPlacement.Set(character,landmarkRole,p,mirrorRig);viewport?.Invalidate();Message("Отмечено: "+ManualRigTools.Label(landmarkRole)+". Выбери следующий сустав.");SceneView.RepaintAll();
            });
        }
        IEnumerable<Vector3> LandmarkPositions()=>tab==7&&character!=null?character.GetComponent<AnatomicalLandmarks>()?.points.Select(p=>character.transform.TransformPoint(p.localPosition))??Enumerable.Empty<Vector3>():Enumerable.Empty<Vector3>();
    }
}
