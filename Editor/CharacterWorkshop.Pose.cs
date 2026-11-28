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
        [SerializeField] Transform poseSelection;
        bool posePreview;
        double nextPoseTick;
        Dictionary<Transform,(Vector3,Quaternion)> fkPose;
        CharacterPoseRig PoseRig=>character!=null?character.GetComponent<CharacterPoseRig>():null;
        Transform PoseSelected=>poseSelection!=null&&character!=null&&poseSelection.IsChildOf(character.transform)?poseSelection:Bone;
        void PoseTab()
        {
            Text(content,"IK · ПОЗА ПЕРСОНАЖА","section");
            Text(content,"Розовые цели — кисти и стопы, жёлтые — локти и колени, зелёная — таз. Перемещай их в 3D или Scene. Сгиб управляется отдельной жёлтой целью.");
            var rig=PoseRig;
            if(rig==null){Button(content,"Создать IK-контролы",()=>{RequireTarget();var created=PoseRigTools.Create(character);poseSelection=created.bodyTarget;moveBones=true;CreateGUI();},"primary");return;}
            if(character.GetComponent<TwoHandWeaponIK>()!=null)Text(content,"Общий IK применяется после оружейного хвата. Для хвата оружия снизь вес соответствующей кисти здесь до 0 или отключи общий IK в игре.");
            var modes=Box(content,"row");
            Button(modes,"IK • без скачка",()=>{StartPose(true);BuildTab();},"primary");
            Button(modes,"FK • оставить позу",()=>{if(!posePreview)BeginPose();Undo.RecordObject(rig,"Перейти в FK");rig.SetIK(false,false);posePreview=true;CaptureFK();poseSelection=Bone;BuildTab();Message("Поза сохранена. Выбирай и вращай отдельные кости. Для IK нажми «IK • без скачка».");});
            Button(content,posePreview?"Остановить предпросмотр / вернуть исходную позу":"Предпросмотр сохранённых целей IK",()=>{if(posePreview)EndSession();else StartPose(false);BuildTab();});
            Text(content,posePreview?(rig.ikEnabled?"Режим: IK · предпросмотр включён":"Режим: FK · поза редактируется"):"Предпросмотр остановлен. Настройки целей сохраняются; в игре действует переключатель ниже.","rig-status");
            var runtime=new Toggle("Применять IK в игре"){value=rig.ikEnabled};content.Add(runtime);runtime.RegisterValueChangedCallback(e=>PoseSetting(rig,()=>rig.SetIK(e.newValue,false)));
            AddSlider(content,"Общий вес IK",0,1,rig.weight,v=>PoseSetting(rig,()=>rig.weight=v));
            AddSlider(content,"Вес таза",0,1,rig.bodyWeight,v=>PoseSetting(rig,()=>rig.bodyWeight=v));
            AddSlider(content,"Помощь всего тела",0,1,rig.reachAssist,v=>PoseSetting(rig,()=>rig.reachAssist=v));
            AddSlider(content,"Участие позвоночника",0,1,rig.torsoWeight,v=>PoseSetting(rig,()=>rig.torsoWeight=v));
            AddSlider(content,"Предел наклона звена °",0,45,rig.maxSpineAngle,v=>PoseSetting(rig,()=>rig.maxSpineAngle=v));
            var correction=new FloatField("Предел сдвига таза, м"){value=rig.maxBodyCorrection};content.Add(correction);correction.RegisterValueChangedCallback(e=>PoseSetting(rig,()=>rig.maxBodyCorrection=Mathf.Max(0,e.newValue)));
            AddSlider(content,"Переход IK/FK, сек.",0,1,rig.blendSeconds,v=>PoseSetting(rig,()=>rig.blendSeconds=v));
            Button(content,"Выбрать таз",()=>PickViewport(rig.bodyTarget));
            foreach(var limb in rig.limbs)
            {
                var box=new Foldout{text=limb.label,value=limb.target==PoseSelected||limb.hint==PoseSelected};content.Add(box);
                var row=Box(box,"row");Button(row,"Цель",()=>PickViewport(limb.target));Button(row,"Сгиб",()=>PickViewport(limb.hint));
                AddSlider(box,"Вес позиции",0,1,limb.positionWeight,v=>PoseSetting(rig,()=>limb.positionWeight=v));AddSlider(box,"Вес поворота",0,1,limb.rotationWeight,v=>PoseSetting(rig,()=>limb.rotationWeight=v));
                AddSlider(box,"Минимальный сгиб °",0,175,limb.minBend,v=>PoseSetting(rig,()=>limb.minBend=Mathf.Min(v,limb.maxBend)));AddSlider(box,"Максимальный сгиб °",0,175,limb.maxBend,v=>PoseSetting(rig,()=>limb.maxBend=Mathf.Max(v,limb.minBend)));
                var pin=new EnumField("Закрепление",limb.pin);box.Add(pin);pin.RegisterValueChangedCallback(e=>PoseSetting(rig,()=>{limb.pin=(PosePin)e.newValue;limb.CapturePin();}));
                var reference=new ObjectField("Опорный предмет"){objectType=typeof(Transform),allowSceneObjects=true,value=limb.reference};box.Add(reference);reference.RegisterValueChangedCallback(e=>PoseSetting(rig,()=>{var t=e.newValue as Transform;if(t!=null&&(t==character.transform||t.IsChildOf(character.transform)))throw new InvalidOperationException("Опорой выбери внешний предмет: стол, оружие другого объекта или платформу.");limb.reference=t;limb.CapturePin();}));
                Button(box,"Закрепить в текущей точке мира",()=>{PoseSetting(rig,()=>{limb.pin=PosePin.World;limb.CapturePin();});BuildTab();});
                Text(box,"Character — следует персонажу. World — остаётся в мире. Reference — следует опорному предмету. Недостижимая цель ограничена длиной конечности.");
            }
            if(PoseSelected!=null)
            {
                Text(content,"ВЫБРАНО: "+PoseSelected.name,"section");
                var p=new Vector3Field("Позиция в мире"){value=PoseSelected.position};content.Add(p);p.RegisterValueChangedCallback(e=>Guard(()=>{var t=PoseSelected;BeginViewportEdit(t);EditViewport(t,e.newValue-t.position,Quaternion.identity);EndViewportEdit(t);}));
                var r=new Vector3Field("Поворот в мире"){value=PoseSelected.eulerAngles};content.Add(r);r.RegisterValueChangedCallback(e=>Guard(()=>{var t=PoseSelected;BeginViewportEdit(t);EditViewport(t,Vector3.zero,Quaternion.Euler(e.newValue)*Quaternion.Inverse(t.rotation));EndViewportEdit(t);}));
            }
            PoseLimitsUI(rig);PoseConstraintsUI(rig);PoseRecordingUI();
        }
        void PoseLimitsUI(CharacterPoseRig rig)
        {
            var section=new Foldout{text="Локальные ограничения суставов",value=false};content.Add(section);
            Text(section,"Выбери кость голубой точкой или списком сверху, затем добавь ограничение. Углы задаются относительно сохранённой опорной позы. Ограничения могут уменьшать точность попадания в IK-цель.");
            Button(section,"Добавить ограничение выбранной кости",()=>{if(Bone==null)throw new InvalidOperationException("Выбери кость.");PoseSetting(rig,()=>{if(!rig.limits.Any(l=>l.bone==Bone))rig.limits.Add(new PoseJointLimit{bone=Bone,reference=Bone.localRotation});});BuildTab();});
            foreach(var limit in rig.limits.ToArray())
            {
                var box=new Foldout{text=limit.bone!=null?limit.bone.name:"Нет кости",value=false};section.Add(box);var enabled=new Toggle("Включено"){value=limit.enabled};box.Add(enabled);enabled.RegisterValueChangedCallback(e=>PoseSetting(rig,()=>limit.enabled=e.newValue));
                var min=new Vector3Field("Минимум XYZ °"){value=limit.min};box.Add(min);min.RegisterValueChangedCallback(e=>PoseSetting(rig,()=>limit.min=e.newValue));var max=new Vector3Field("Максимум XYZ °"){value=limit.max};box.Add(max);max.RegisterValueChangedCallback(e=>PoseSetting(rig,()=>limit.max=e.newValue));
                Button(box,"Взять текущую позу за ноль",()=>PoseSetting(rig,()=>{if(limit.bone!=null)limit.reference=limit.bone.localRotation;}));Button(box,"Удалить ограничение",()=>{PoseSetting(rig,()=>rig.limits.Remove(limit));BuildTab();});
            }
        }
        void PoseConstraintsUI(CharacterPoseRig rig)
        {
            var section=new Foldout{text="Взгляд, положение, вращение, следование",value=false};content.Add(section);
            Text(section,"Назначь кость и внешний объект-цель. Ограничения выполняются перед IK конечностей. Взгляд направляет выбранную локальную ось к цели.");
            Button(section,"Добавить ограничение",()=>{PoseSetting(rig,()=>rig.constraints.Add(new PoseConstraint{driven=Bone}));BuildTab();});
            foreach(var constraint in rig.constraints.ToArray())
            {
                var box=new Foldout{text=constraint.kind+" · "+(constraint.driven!=null?constraint.driven.name:"выбери кость"),value=true};section.Add(box);
                var enabled=new Toggle("Включено"){value=constraint.enabled};box.Add(enabled);enabled.RegisterValueChangedCallback(e=>PoseSetting(rig,()=>constraint.enabled=e.newValue));
                var kind=new EnumField("Тип",constraint.kind);box.Add(kind);kind.RegisterValueChangedCallback(e=>PoseSetting(rig,()=>constraint.kind=(PoseConstraintKind)e.newValue));
                var driven=new ObjectField("Управляемая кость"){objectType=typeof(Transform),allowSceneObjects=true,value=constraint.driven};box.Add(driven);driven.RegisterValueChangedCallback(e=>PoseSetting(rig,()=>{var t=e.newValue as Transform;if(t!=null&&!bones.Contains(t))throw new InvalidOperationException("Выбери кость этого персонажа.");constraint.driven=t;}));
                var target=new ObjectField("Цель"){objectType=typeof(Transform),allowSceneObjects=true,value=constraint.target};box.Add(target);target.RegisterValueChangedCallback(e=>PoseSetting(rig,()=>constraint.target=e.newValue as Transform));
                AddSlider(box,"Вес",0,1,constraint.weight,v=>PoseSetting(rig,()=>constraint.weight=v));
                var axis=new Vector3Field("Ось взгляда"){value=constraint.aimAxis};box.Add(axis);axis.RegisterValueChangedCallback(e=>PoseSetting(rig,()=>constraint.aimAxis=e.newValue));
                var offset=new Vector3Field("Смещение позиции"){value=constraint.positionOffset};box.Add(offset);offset.RegisterValueChangedCallback(e=>PoseSetting(rig,()=>constraint.positionOffset=e.newValue));
                var rotation=new Vector3Field("Смещение вращения °"){value=constraint.rotationOffset.eulerAngles};box.Add(rotation);rotation.RegisterValueChangedCallback(e=>PoseSetting(rig,()=>constraint.rotationOffset=Quaternion.Euler(e.newValue)));
                Button(box,"Сохранить текущее смещение",()=>PoseSetting(rig,constraint.CaptureOffset));Button(box,"Удалить",()=>{PoseSetting(rig,()=>rig.constraints.Remove(constraint));BuildTab();});
            }
        }
        void PoseRecordingUI()
        {
            var section=new Foldout{text="Записать IK-позу в анимацию",value=true};content.Add(section);
            var field=new ObjectField("Take"){objectType=typeof(AnimationTake),allowSceneObjects=false,value=take};section.Add(field);field.RegisterValueChangedCallback(e=>{take=e.newValue as AnimationTake;BuildTab();});
            Button(section,"Новый take для IK",()=>{MotionBuilder.EnsureFolder();take=CreateInstance<AnimationTake>();AssetDatabase.CreateAsset(take,AssetDatabase.GenerateUniqueAssetPath(MotionBuilder.Output+"/IKAnimation.asset"));time=0;BuildTab();});
            if(take==null)return;var region=new WorkshopDropdown("Записать область",Regions,(int)take.region);section.Add(region);region.RegisterValueChangedCallback(e=>{Undo.RecordObject(take,"Область IK-анимации");take.region=(BodyRegion)region.index;EditorUtility.SetDirty(take);});
            var frame=new FloatField("Время, сек."){value=time};section.Add(frame);frame.RegisterValueChangedCallback(e=>time=Mathf.Clamp(e.newValue,0,take.duration));
            Button(section,"Записать текущую позу",()=>{if(posePreview&&PoseRig.ikEnabled)SolvePose();AuthoringTools.Record(character,take,time);AssetDatabase.SaveAssets();Message("IK-поза записана в "+time.ToString("0.00")+" сек. Меняй время и цели, записывай следующие ключи.");},"primary");
            Button(section,"Экспортировать .anim",()=>ExportTake(false));Button(section,"Открыть таймлайн",()=>{EndSession();tab=1;CreateGUI();});
        }
        void PoseSetting(CharacterPoseRig rig,Action edit)
        {
            Guard(()=>{Undo.RecordObject(rig,"Настроить IK");edit();PrefabUtility.RecordPrefabInstancePropertyModifications(rig);EditorSceneManager.MarkSceneDirty(character.scene);viewport?.Invalidate();});
        }
        void CaptureFK(){fkPose=bones.ToDictionary(b=>b,b=>(b.localPosition,b.localRotation));}
        void StartPose(bool match)
        {
            RequireTarget();var rig=PoseRig;if(rig==null)throw new InvalidOperationException("Сначала создай IK-контролы.");BeginPose();
            Undo.RecordObject(rig,"Перейти в IK");Undo.RecordObjects(PoseRigTools.Controls(rig).Cast<UnityEngine.Object>().ToArray(),"Совместить IK-цели с позой");
            if(!posePreview||match)CaptureFK();if(match)rig.MatchTargets();rig.SetIK(true,false);posePreview=true;SolvePose();viewport?.Invalidate();SceneView.RepaintAll();
        }
        void SolvePose()
        {
            if(!posePreview||PoseRig==null||!PoseRig.ikEnabled)return;
            if(fkPose!=null)foreach(var b in fkPose)if(b.Key!=null){b.Key.localPosition=b.Value.Item1;b.Key.localRotation=b.Value.Item2;}
            PoseRig.Solve();character.GetComponent<SkeletonRigDefinition>()?.SolveTwist();
        }
        void TickPose(double now)
        {
            if(!posePreview||now<nextPoseTick||Application.isPlaying)return;nextPoseTick=now+.033;SolvePose();SceneView.RepaintAll();
        }
        void PoseScene(SceneView view)
        {
            var rig=PoseRig;if(rig==null)return;var old=Handles.zTest;Handles.zTest=UnityEngine.Rendering.CompareFunction.Always;
            foreach(var control in PoseRigTools.Controls(rig)){Handles.color=control==rig.bodyTarget?Color.green:control.GetComponent<PoseHandle>().hint?Color.yellow:Color.magenta;float size=HandleUtility.GetHandleSize(control.position)*.065f;if(Handles.Button(control.position,Quaternion.identity,size,size,Handles.CubeHandleCap))PickViewport(control);}
            foreach(var limb in rig.limbs)if(limb.Valid){Handles.color=Color.yellow;Handles.DrawDottedLine(limb.lower.position,limb.hint.position,4);}
            Handles.zTest=old;var target=PoseSelected;if(target==null)return;
            EditorGUI.BeginChangeCheck();var p=target.position;var frame=HandleOrientation(target,view.camera);var r=frame;if(moveBones)p=Handles.PositionHandle(p,frame);else r=Handles.RotationHandle(frame,p);
            if(EditorGUI.EndChangeCheck())Guard(()=>{if(!viewportEditing)BeginViewportEdit(target);EditViewport(target,p-target.position,r*Quaternion.Inverse(frame));});
            if(Event.current.rawType==EventType.MouseUp&&viewportEditing)EndViewportEdit(editingBone);
        }
    }
}
