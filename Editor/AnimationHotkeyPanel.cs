using L = EasyCharacterAnimation.WorkshopLocalization;
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace EasyCharacterAnimation
{
    public static class AnimationHotkeyPanel
    {
        public static void Build(VisualElement parent,AnimationLibrary library,GameObject character,Action<string> message,MotionRecipe only=null)
        {
            var hint=new Label("Назначь клавишу → примени клавиши → включи Play и щёлкни Game. Частичные действия запускаются на своих слоях.");hint.AddToClassList("muted");parent.Add(hint);
            if(library==null){parent.Add(new Label("Сначала выбери библиотеку анимаций."));return;}
            foreach(var motion in library.motions.Where(m=>only==null||m==only))
            {
                var row=new VisualElement();row.AddToClassList("hotkey-row");parent.Add(row);
                var label=new Label(motion.title);label.AddToClassList("hotkey-name");label.AddToClassList("eca-literal-text");row.Add(label);
                string Caption()=>motion.triggerKey==KeyCode.None?"Назначить…":motion.triggerKey.ToString();
                bool waiting=false;double suppressSubmitUntil=0;var key=new Button{text=Caption(),tooltip="Нажми и введи клавишу. Escape — отмена, Backspace — сброс."};key.AddToClassList("hotkey-capture");row.Add(key);
                key.clicked+=()=>{if(EditorApplication.timeSinceStartup<suppressSubmitUntil)return;waiting=true;key.text=L.Get("Нажми клавишу…");key.Focus();};
                key.RegisterCallback<FocusOutEvent>(e=>{waiting=false;key.text=L.Get(Caption());});
                key.RegisterCallback<KeyDownEvent>(e=>
                {
                    if(!waiting)return;e.StopImmediatePropagation();suppressSubmitUntil=EditorApplication.timeSinceStartup+.2;
                    if(e.keyCode==KeyCode.Escape){waiting=false;key.text=L.Get(Caption());return;}
                    var code=e.keyCode==KeyCode.Backspace?KeyCode.None:e.keyCode;
                    if(code!=KeyCode.None&&!AnimationKeyInput.Supported(code)){message?.Invoke("Эта клавиша не поддерживается. Выбери букву, цифру или функциональную клавишу.");return;}
                    var other=library.motions.FirstOrDefault(m=>m!=motion&&m.triggerKey==code&&code!=KeyCode.None);
                    if(other!=null){message?.Invoke("Клавиша "+code+" уже назначена: "+other.title);return;}
                    Undo.RecordObject(library,"Клавиша анимации");motion.triggerKey=code;EditorUtility.SetDirty(library);waiting=false;key.text=L.Get(Caption());message?.Invoke("Привязка сохранена в библиотеке. Нажми «Применить клавиши персонажу».");
                });
                var clear=new Button(()=>{Undo.RecordObject(library,"Сбросить клавишу");motion.triggerKey=KeyCode.None;EditorUtility.SetDirty(library);waiting=false;key.text=L.Get(Caption());}){text="×",tooltip="Убрать клавишу"};row.Add(clear);
            }
            var apply=new Button(()=>
            {
                try{int count=Apply(character,library);message?.Invoke("Применено привязок: "+count+". Сохрани сцену. Клавиши работают в Play с фокусом на Game.");}
                catch(Exception e){message?.Invoke(e.Message);}
            }){text="Применить клавиши персонажу"};parent.Add(apply);
        }
        public static int Apply(GameObject character,AnimationLibrary library)
        {
            if(Application.isPlaying)throw new InvalidOperationException("Выйди из Play перед сохранением привязок.");
            if(character==null||library==null)throw new InvalidOperationException("Выбери персонажа и библиотеку.");
            var player=character.GetComponent<CharacterAnimationPlayer>();
            if(player==null||player.actions==null||!player.actions.Any(a=>library.motions.Any(m=>m.id==a.id)))throw new InvalidOperationException("Сначала примени эту библиотеку в Studio, затем назначь клавиши.");
            var duplicate=library.motions.Where(m=>m.triggerKey!=KeyCode.None).GroupBy(m=>m.triggerKey).FirstOrDefault(g=>g.Count()>1);
            if(duplicate!=null)throw new InvalidOperationException("У нескольких анимаций одинаковая клавиша: "+duplicate.Key);
            Undo.RecordObject(player,"Назначить клавиши анимаций");int count=0;
            foreach(var action in player.actions){var motion=library.motions.FirstOrDefault(m=>m.id==action.id);if(motion==null)continue;action.triggerKey=motion.triggerKey;count++;}
            player.enableHotkeys=true;EditorUtility.SetDirty(player);PrefabUtility.RecordPrefabInstancePropertyModifications(player);UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(character.scene);if(AssetDatabase.Contains(library))AssetDatabase.SaveAssetIfDirty(library);return count;
        }
    }
}
