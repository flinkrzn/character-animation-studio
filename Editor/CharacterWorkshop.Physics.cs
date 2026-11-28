using System;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
namespace EasyCharacterAnimation
{
    public sealed partial class CharacterWorkshop
    {
        void PhysicsTab()
        {
            Text(content,"ФИЗИКА И ДЕФОРМАЦИИ","section");
            var rig=character.GetComponent<CharacterPhysicsRig>();
            if(rig==null)Button(content,"Создать физические тела Humanoid",()=>{RequireTarget();CharacterPhysicsTools.Create(character);BuildTab();},"primary");
            else
            {
                Text(content,"Выбери сегмент: коллайдер и сустав доступны ниже. Зелёные каркасы тел видны в Scene. Проверка падения и ударов — в Play.");
                var parts=rig.parts.Where(p=>p!=null&&p.bone!=null&&p.body!=null&&p.shape!=null).ToArray();
                if(parts.Length<rig.parts.Count||parts.Length==0)content.Add(new HelpBox("В физическом риге отсутствуют сегменты или коллайдеры.",HelpBoxMessageType.Warning));
                if(parts.Length>0)
                {
                    var choice=new WorkshopDropdown("Сегмент",parts.Select(p=>p.bone.name).ToList(),0,translateChoices:false);content.Add(choice);
                    var settings=new VisualElement();content.Add(settings);
                    void ShowPart(){settings.Clear();if(choice.index<0)return;var part=parts[choice.index];var collider=new Foldout{text="Форма коллайдера",value=true};collider.Add(new InspectorElement(part.shape));settings.Add(collider);var body=new Foldout{text="Масса и поведение тела",value=false};body.Add(new InspectorElement(part.body));settings.Add(body);if(part.joint!=null){var limits=new Foldout{text="Оси и ограничения сустава",value=false};limits.Add(new InspectorElement(part.joint));settings.Add(limits);}}
                    choice.RegisterValueChangedCallback(_=>{ShowPart();if(choice.index>=0)Selection.activeGameObject=parts[choice.index].body.gameObject;});ShowPart();
                }
                content.Add(ComponentSettings(rig));
            }
            Text(content,"ВТОРИЧНОЕ ДВИЖЕНИЕ","section");
            Text(content,"Выбери кость волос, ремня или рюкзака в списке сверху и добавь пружину. Нужны отдельные кости с весами либо прикреплённые предметы. Задай направление кончика, жёсткость, затухание и предел угла.");
            var secondary=character.GetComponent<SecondaryMotionRig>();
            Button(content,"Добавить пружину выбранной кости",()=>{RequireTarget();if(Bone==null)return;secondary=character.GetComponent<SecondaryMotionRig>()??Undo.AddComponent<SecondaryMotionRig>(character);Undo.RecordObject(secondary,"Добавить вторичное движение");if(!secondary.bones.Any(b=>b.bone==Bone))secondary.bones.Add(new SecondaryBone{bone=Bone});BuildTab();});
            if(secondary!=null)content.Add(ComponentSettings(secondary));
            Text(content,"КОРРЕКТИРУЮЩИЕ ФОРМЫ И МЫШЦЫ","section");
            Text(content,"Назначь готовую blend shape модели и сустав плеча, локтя или колена. Кривая связывает угол сустава с весом формы; Muscle Pulse задаёт дополнительную пульсацию. Изготовление самой скульптурной формы выполняется в 3D-редакторе.");
            foreach(var skin in character.GetComponentsInChildren<SkinnedMeshRenderer>())if(skin.sharedMesh!=null)Text(content,skin.name+": "+skin.sharedMesh.blendShapeCount+" форм"+(skin.sharedMesh.blendShapeCount>0?" · "+string.Join(", ",Enumerable.Range(0,skin.sharedMesh.blendShapeCount).Select(i=>skin.sharedMesh.GetBlendShapeName(i))):" · импортируй формы из 3D-редактора"));
            var deform=character.GetComponent<CorrectiveDeformationRig>();
            Button(content,"Добавить драйвер формы",()=>{RequireTarget();deform=character.GetComponent<CorrectiveDeformationRig>()??Undo.AddComponent<CorrectiveDeformationRig>(character);Undo.RecordObject(deform,"Добавить коррекцию формы");deform.shapes.Add(new CorrectiveShape{joint=Bone,reference=Bone!=null?Bone.localRotation:Quaternion.identity,skin=character.GetComponentsInChildren<SkinnedMeshRenderer>().FirstOrDefault(s=>s.sharedMesh!=null&&s.sharedMesh.blendShapeCount>0)});BuildTab();});
            if(deform!=null)content.Add(ComponentSettings(deform));
        }
        void PhysicsPlayTab()
        {
            Text(content,"ПРОВЕРКА ФИЗИКИ В PLAY","section");var rig=character!=null?character.GetComponent<CharacterPhysicsRig>():null;if(rig==null){Text(content,"Создай физический риг в режиме редактирования.");return;}
            Button(content,"Падение / ragdoll",rig.Fall,"primary");Button(content,"Восстановить анимацию / подъём",rig.Recover);
            AddSlider(content,"Вес физики",0,1,rig.physicsWeight,v=>rig.physicsWeight=v);
            AddSlider(content,"Активные мышцы",0,200,rig.muscleSpring,v=>rig.muscleSpring=v);
            var impulse=new Vector3Field("Импульс попадания"){value=new Vector3(0,0,8)};content.Add(impulse);
            var duration=new FloatField("Возврат после удара, с"){value=.8f};content.Add(duration);
            Button(content,"Ударить выбранную кость",()=>{var point=Bone!=null?Bone.position:character.transform.position+Vector3.up;rig.Hit(point,impulse.value,duration.value);});
            Text(content,"Get Up Front/Back State — имена готовых состояний подъёма в Animator. Без них выполняется плавный возврат к текущей анимации. Нужен пол с коллайдером.");
        }
        void PhysicsScene()
        {
            var rig=character!=null?character.GetComponent<CharacterPhysicsRig>():null;if(rig==null)return;
            Handles.color=new Color(.3f,1,.5f,.8f);
            foreach(var p in rig.parts)if(p.shape!=null){var t=p.shape.transform;var center=t.TransformPoint(p.shape.center);var axis=t.up;float r=p.shape.radius;float h=Mathf.Max(0,p.shape.height*.5f-r);Handles.DrawWireDisc(center+axis*h,axis,r);Handles.DrawWireDisc(center-axis*h,axis,r);foreach(var direction in new[]{t.right,t.forward,-t.right,-t.forward})Handles.DrawLine(center+axis*h+direction*r,center-axis*h+direction*r);}
        }
        System.Collections.Generic.IEnumerable<(Vector3,Vector3)> PhysicsSegments()
        {
            var rig=tab==9&&character!=null?character.GetComponent<CharacterPhysicsRig>():null;if(rig==null)yield break;
            foreach(var p in rig.parts)if(p.shape!=null)
            {
                var t=p.shape.transform;var c=t.TransformPoint(p.shape.center);float r=p.shape.radius,h=Mathf.Max(0,p.shape.height*.5f-r);
                for(int i=0;i<16;i++){float a=i*Mathf.PI/8,b=(i+1)*Mathf.PI/8;var from=(t.right*Mathf.Cos(a)+t.forward*Mathf.Sin(a))*r;var to=(t.right*Mathf.Cos(b)+t.forward*Mathf.Sin(b))*r;yield return(c+t.up*h+from,c+t.up*h+to);yield return(c-t.up*h+from,c-t.up*h+to);if(i%4==0)yield return(c+t.up*h+from,c-t.up*h+from);}
            }
        }
    }
}
