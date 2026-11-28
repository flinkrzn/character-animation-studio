using L = EasyCharacterAnimation.WorkshopLocalization;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace EasyCharacterAnimation
{
    public sealed class CharacterTimeline : VisualElement
    {
        public float RequestedTime { get; private set; }
        readonly Action seek;
        readonly Action<int,float,int> moveKey;
        readonly Action<int?,float?,bool> delete;
        readonly List<VisualElement> cursors=new List<VisualElement>(),trackRows=new List<VisualElement>();
        readonly ScrollView rows;
        GameObject character;
        AnimationTake take;
        int? selectedGroup;
        float duration=1,currentTime;
        static readonly BodyRegion[] Areas={BodyRegion.LeftArm,BodyRegion.RightArm,BodyRegion.Legs,BodyRegion.Head,BodyRegion.FullBody};
        static readonly string[] Names={"Левая рука","Правая рука","Ноги","Голова / шея","Корпус / корень"};
        public static string GroupName(int group)=>Names[group];
        public CharacterTimeline(Action seek,Action<int?,float?,bool> delete=null,Action<int,float,int> moveKey=null)
        {
            this.seek=seek;this.delete=delete;this.moveKey=moveKey;focusable=true;AddToClassList("character-timeline");
            var header=new VisualElement();header.AddToClassList("track-header");Add(header);
            var title=new Label("ДОРОЖКИ ЧАСТЕЙ ТЕЛА · ПКМ по ключу");title.AddToClassList("track-heading");header.Add(title);
            if(delete!=null)
            {
                var menu=new ToolbarMenu{text="Удалить…",name="delete-all-tracks",tooltip="Удалить ключи всех частей тела в кадре или во всём клипе. Ctrl+Z — отмена."};menu.AddToClassList("track-delete-all");header.Add(menu);
                menu.menu.AppendAction(L.Get("Все части — текущий кадр"),_=>RequestDelete(null,currentTime,true),_=>Status(null,currentTime,true));
                menu.menu.AppendAction(L.Get("Все части — весь клип"),_=>RequestDelete(null,null,true),_=>Status(null,null,true));
                RegisterCallback<KeyDownEvent>(e=>{if(e.keyCode!=KeyCode.Delete&&e.keyCode!=KeyCode.Backspace)return;if(!e.shiftKey&&!selectedGroup.HasValue)return;RequestDelete(e.shiftKey?null:selectedGroup,currentTime,true);e.StopPropagation();});
            }
            rows=new ScrollView(ScrollViewMode.Vertical);rows.AddToClassList("track-scroll");Add(rows);
        }
        public static int Group(GameObject character,AuthoredChannel channel)
        {
            if(channel.muscle)
            {
                if(AuthoringTools.InRegion(BodyRegion.LeftFingers,channel.property))return 0;
                if(AuthoringTools.InRegion(BodyRegion.RightFingers,channel.property))return 1;
            }
            for(int i=0;i<Areas.Length-1;i++)
                if(channel.muscle?AuthoringTools.InRegion(Areas[i],channel.property):BodyRegionUtility.TransformIncluded(character,channel.path,Areas[i]))return i;
            return Areas.Length-1;
        }
        DropdownMenuAction.Status Status(int? group,float? time,bool frame)=>take!=null&&take.HasKeys(character,group,time,frame)?DropdownMenuAction.Status.Normal:DropdownMenuAction.Status.Disabled;
        void RequestDelete(int? group,float? time,bool frame)
        {
            if(delete==null||Status(group,time,frame)==DropdownMenuAction.Status.Disabled)return;
            delete(group,time,frame);Focus();
        }
        void SelectGroup(int group)
        {
            selectedGroup=group;for(int i=0;i<trackRows.Count;i++)trackRows[i].EnableInClassList("selected",i==group);Focus();
        }
        public void Refresh(GameObject character,AnimationTake take,float time)
        {
            this.character=character;this.take=take;currentTime=time;rows.Clear();cursors.Clear();trackRows.Clear();if(take==null)return;duration=Mathf.Max(.01f,take.duration);
            for(int i=0;i<Names.Length;i++)
            {
                int group=i;var channels=take.channels.Where(c=>Group(character,c)==group).ToArray();
                var row=new VisualElement{name="body-track-"+group};row.AddToClassList("track-row");row.EnableInClassList("selected",selectedGroup==group);rows.Add(row);trackRows.Add(row);
                var label=new Label(Names[i]);label.AddToClassList("track-name");row.Add(label);
                label.tooltip="Выбрать дорожку. Delete — ключи дорожки в кадре, Shift+Delete — ключи всех частей в кадре.";
                label.RegisterCallback<PointerDownEvent>(e=>{if(e.button!=0)return;SelectGroup(group);e.StopPropagation();});
                var lane=new VisualElement{name="track-lane-"+group};lane.AddToClassList("track-lane");row.Add(lane);
                lane.tooltip=channels.Length+" каналов. Щелчок — кадр; ПКМ по ромбу — удаление ключа.";
                if(delete!=null)
                {
                    var menu=new ToolbarMenu{text="⋯",name="delete-track-"+group,tooltip="Удаление: "+Names[i]};menu.AddToClassList("track-delete-menu");row.Add(menu);
                    menu.menu.AppendAction(L.Get("Эта часть — текущий кадр"),_=>{SelectGroup(group);RequestDelete(group,currentTime,true);},_=>Status(group,currentTime,true));
                    menu.menu.AppendAction(L.Get("Эта часть — вся дорожка"),_=>{SelectGroup(group);RequestDelete(group,null,true);},_=>Status(group,null,true));
                }
                for(int tick=0;tick<=4;tick++)
                {
                    var grid=new VisualElement{pickingMode=PickingMode.Ignore};grid.AddToClassList("track-grid");grid.style.left=Length.Percent(tick*25);lane.Add(grid);
                }
                foreach(float key in channels.SelectMany(c=>c.curve.keys.Select(k=>k.time)).Distinct())
                {
                    float t=key;var marker=new Label("◆"){tooltip=Names[i]+" · "+t.ToString("0.00")+" сек.\nПКМ — удалить ключи этой части или всех частей в этом кадре."};marker.AddToClassList("track-key");marker.style.left=Length.Percent(Mathf.Clamp01(t/duration)*100);lane.Add(marker);
                    marker.RegisterCallback<PointerDownEvent>(e=>{if(e.button!=0)return;SelectGroup(group);RequestedTime=t;seek();e.StopPropagation();});
                    if(delete!=null)marker.AddManipulator(new ContextualMenuManipulator(e=>
                    {
                        if(moveKey!=null)
                        {
                            e.menu.AppendAction(L.Get("Сдвинуть на кадр раньше"),_=>moveKey(group,t,-1));
                            e.menu.AppendAction(L.Get("Сдвинуть на кадр позже"),_=>moveKey(group,t,1));
                            e.menu.AppendSeparator();
                        }
                        e.menu.AppendAction(L.Get("Удалить ключи этой части"),_=>{SelectGroup(group);RequestDelete(group,t,false);},_=>Status(group,t,false));
                        e.menu.AppendAction(L.Get("Удалить ключи всех частей в этом кадре"),_=>RequestDelete(null,t,false),_=>Status(null,t,false));e.StopPropagation();
                    }));
                }
                var cursor=new VisualElement{pickingMode=PickingMode.Ignore};cursor.AddToClassList("track-cursor");lane.Add(cursor);cursors.Add(cursor);
                lane.RegisterCallback<PointerDownEvent>(e=>
                {
                    if(e.button!=0)return;SelectGroup(group);RequestedTime=Mathf.Clamp01(e.localPosition.x/Mathf.Max(1,lane.contentRect.width))*duration;seek();e.StopPropagation();
                });
            }
            SetTime(time);
            L.Apply(rows);
        }
        public void SetTime(float time){currentTime=time;foreach(var cursor in cursors)cursor.style.left=Length.Percent(Mathf.Clamp01(time/duration)*100);}
    }
}
