using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
namespace EasyCharacterAnimation
{
    public sealed partial class CharacterWorkshop
    {
        void ShooterTab()
        {
            Text(content,"Для живой правки костей и хвата открой этот раздел в Play Mode.");
            Text(content,"ИНСТРУМЕНТЫ ШУТЕРА","section");var rig=character!=null?character.GetComponent<ShooterAnimationRig>():null;
            if(rig==null){Button(content,"Добавить модуль шутера",()=>{RequireTarget();ShooterRigTools.Create(character);BuildTab();},"primary");return;}
            Text(content,"Назначь проигрыватели двух моделей с одинаковыми названиями действий. Для прицеливания укажи цель взгляда и влияние прицела. Отдача, дыхание и покачивание применяются к отдельному родителю оружия. Проверяй движения в Play.");
            content.Add(ComponentSettings(rig));
            if(EditorApplication.isPlaying){Button(content,"Выстрел / отдача",()=>rig.Fire());Button(content,"Перезарядить",rig.BeginReload);Button(content,"Отменить перезарядку",rig.CancelReload);Button(content,"Граната",rig.ThrowGrenade);Button(content,"Ближний бой",rig.Melee);}
            else
            {
                Button(content,"Создать профиль перезарядки",()=>{MotionBuilder.EnsureFolder();var sequence=CreateInstance<ShooterReloadSequence>();AssetDatabase.CreateAsset(sequence,AssetDatabase.GenerateUniqueAssetPath(MotionBuilder.Output+"/ReloadSequence.asset"));Undo.RecordObject(rig,"Назначить перезарядку");rig.reload=sequence;BuildTab();});
                if(rig.reload!=null){Text(content,"ШАГИ ПЕРЕЗАРЯДКИ","section");Text(content,"Укажи время события, деталь и опору. Позиция и поворот задаются относительно опоры. «Сохранить мировую позу» оставляет деталь на месте при смене опоры. Действие тела запускает клип на обоих персонажах.");content.Add(ComponentSettings(rig.reload));}
                Button(content,"Подогнать пальцы к коллайдерам оружия",()=>{RequireTarget();BeginPose();int count=ShooterRigTools.FitFingers(character,rig.weapon!=null?rig.weapon.gameObject:null);Message(count>0?"Настроено суставов: "+count+". Запиши позу во вкладке таймлайна; проверь большой палец вручную.":"У этого персонажа нет назначенных суставов пальцев. Сначала привяжи расширенный риг с пальцами.");});
            }
            var transfers=Box(content,"row");Button(transfers,"Оружие → левая",()=>{if(rig.weapon==null||rig.leftHand==null)throw new System.InvalidOperationException("Назначь оружие и кисть выше.");if(!Application.isPlaying){Undo.RecordObject(rig.weapon,"Перенести оружие");if(rig.weapon!=null)Undo.SetTransformParent(rig.weapon,rig.leftHand,"Оружие в левую руку");}else rig.TransferWeapon(rig.leftHand);});Button(transfers,"Оружие → правая",()=>{if(rig.weapon==null||rig.rightHand==null)throw new System.InvalidOperationException("Назначь оружие и кисть выше.");if(!Application.isPlaying){if(rig.weapon!=null)Undo.SetTransformParent(rig.weapon,rig.rightHand,"Оружие в правую руку");}else rig.TransferWeapon(rig.rightHand);});
            Text(content,"Граната и ближний бой запускают назначенные анимации. Создание снаряда, урона и проверка доступности укрытия подключаются игровым контроллером. Подгонка пальцев — геометрическая начальная поза по коллайдерам; точность зависит от осей костей и формы рукоятки.");
        }
    }
}
