using L = EasyCharacterAnimation.WorkshopLocalization;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
namespace EasyCharacterAnimation
{
    public sealed class ExternalAnimationWindow : EditorWindow
    {
        [SerializeField] AnimationLibrary library;
        [SerializeField] GameObject character;
        [SerializeField] UnityEngine.Object source;
        [SerializeField] bool skipDuplicates=true,addIdleBase=true;
        [SerializeField] List<ExternalClipChoice> choices=new List<ExternalClipChoice>();
        Label status;
        VisualElement list;
        Button addOnly,addApply;
        static readonly List<string> Regions=new List<string>{"Всё тело","Верх тела","Обе руки","Левая рука","Правая рука","Ноги","Голова и шея","Пальцы левой руки","Пальцы правой руки"};
        [MenuItem("Tools/Easy Character Animation/Импорт анимаций")]
        public static void Open()=>GetWindow<ExternalAnimationWindow>(L.Get("Импорт анимаций")).Show();
        public static void Use(AnimationLibrary set,GameObject target){Open();var w=GetWindow<ExternalAnimationWindow>();w.library=set;w.character=target;w.CreateGUI();}
        public static void UseFolder(AnimationLibrary set,GameObject target,string folder){Use(set,target);var w=GetWindow<ExternalAnimationWindow>();w.source=AssetDatabase.LoadAssetAtPath<DefaultAsset>(folder);w.CreateGUI();w.Scan();}
        public static void UseCatalog(AnimationLibrary from,GameObject target)
        {
            Open();var window=GetWindow<ExternalAnimationWindow>();
            window.source=from;window.character=target;
            if(window.library==from)window.library=null;
            window.CreateGUI();window.Scan();
        }
        void Guard(Action action){try{action();}catch(Exception e){if(status!=null)status.text=L.Get(e.Message);}}
        Button Button(VisualElement parent,string text,Action action,string css=null){var b=new Button(()=>Guard(action)){text=text};if(css!=null)b.AddToClassList(css);parent.Add(b);return b;}
        public void CreateGUI()
        {
            titleContent=new GUIContent(L.Get("Импорт анимаций"));rootVisualElement.Clear();minSize=new Vector2(760,760);WorkshopTheme.Apply(rootVisualElement);
            var page=new VisualElement();page.AddToClassList("studio");page.AddToClassList("ws-shell");page.AddToClassList("ws-utility");rootVisualElement.Add(page);
            var title=new Label("Импорт анимаций");title.AddToClassList("title");page.Add(title);
            var help=new Foldout{text="Как добавить набор из папки",value=false};page.Add(help);help.Add(new HelpBox("Перетащи папку из Project в источник. FBX, .anim и клипы контроллеров собираются без повторов. Выбери персонажа: несовместимые клипы оружия не будут добавлены к телу. Для каждого клипа можно выбрать отдельную часть тела.",HelpBoxMessageType.Info));
            var row=new VisualElement();row.AddToClassList("row");page.Add(row);
            var libField=new ObjectField("Куда добавить"){name="transfer-destination",objectType=typeof(AnimationLibrary),allowSceneObjects=false,value=library,tooltip="Если поле пустое, создаётся новая библиотека."};libField.AddToClassList("grow");row.Add(libField);libField.RegisterValueChangedCallback(e=>{library=e.newValue as AnimationLibrary;UpdateButtons();});
            Button(row,"Новая библиотека",()=>{if(Application.isPlaying)throw new InvalidOperationException("Выйди из Play.");MotionBuilder.EnsureFolder();library=CreateInstance<AnimationLibrary>();AssetDatabase.CreateAsset(library,AssetDatabase.GenerateUniqueAssetPath(MotionBuilder.Output+"/ImportedLibrary.asset"));libField.SetValueWithoutNotify(library);UpdateButtons();});
            var characterField=new ObjectField("Персонаж в сцене"){objectType=typeof(GameObject),allowSceneObjects=true,value=character};page.Add(characterField);characterField.RegisterValueChangedCallback(e=>{character=e.newValue as GameObject;Recheck();Rows();});
            var catalog=ExternalAnimationImport.ProjectLibraries();
            var fromLibrary=new WorkshopDropdown("Из библиотеки",new[]{"Выбрать библиотеку…"}.Concat(catalog.Select(l=>ExternalAnimationImport.LibraryLabel(l,catalog))).ToList(),Array.IndexOf(catalog,source as AnimationLibrary)+1,firstChoiceOnly:true){name="transfer-source-library"};page.Add(fromLibrary);
            var sourceField=new ObjectField("Источник"){objectType=typeof(UnityEngine.Object),allowSceneObjects=false,value=source,tooltip="Библиотека, папка, .anim или FBX из Project."};page.Add(sourceField);
            sourceField.RegisterValueChangedCallback(e=>Guard(()=>{source=e.newValue;fromLibrary.SetValueWithoutNotify(fromLibrary.choices[Array.IndexOf(catalog,source as AnimationLibrary)+1]);Scan();}));
            fromLibrary.RegisterValueChangedCallback(_=>Guard(()=>{sourceField.value=fromLibrary.index>0?catalog[fromLibrary.index-1]:null;}));
            var tools=new VisualElement();tools.AddToClassList("row");page.Add(tools);
            Button(tools,"Папка из Project",()=>{var selected=Selection.activeObject;if(!AssetDatabase.IsValidFolder(AssetDatabase.GetAssetPath(selected)))throw new InvalidOperationException("Выбери папку в Project или перетащи её в источник.");sourceField.value=selected;});
            Button(tools,"Файл с диска…",()=>{var path=EditorUtility.OpenFilePanelWithFilters(L.Get("Добавить FBX или AnimationClip"),"",new[]{L.Get("Анимации FBX / AnimationClip"),"fbx,anim"});if(string.IsNullOrEmpty(path))return;sourceField.value=ExternalAnimationImport.CopyFile(path);});
            Button(tools,"FBX → Humanoid",PrepareHumanoids);Button(tools,"Сканировать",Scan);
            var selection=new VisualElement();selection.AddToClassList("row");page.Add(selection);Button(selection,"Выбрать совместимые",()=>{foreach(var c in choices)c.selected=string.IsNullOrEmpty(c.problem);Rows();});Button(selection,"Снять выбор",()=>{foreach(var c in choices)c.selected=false;Rows();});
            var skip=new Toggle{text="Пропускать повторные клипы и части тела",value=skipDuplicates};page.Add(skip);skip.RegisterValueChangedCallback(e=>skipDuplicates=e.newValue);
            var idle=new Toggle{text="Добавить ожидание для пустой библиотеки",value=addIdleBase};page.Add(idle);idle.RegisterValueChangedCallback(e=>addIdleBase=e.newValue);
            var bulk=new WorkshopDropdown("Область для всех",new[]{"Не менять"}.Concat(Regions).ToList(),0);page.Add(bulk);bulk.RegisterValueChangedCallback(e=>{if(bulk.index<1)return;foreach(var c in choices)c.region=(BodyRegion)(bulk.index-1);Rows();});
            var scroll=new ScrollView();scroll.AddToClassList("workshop-content");page.Add(scroll);list=scroll;
            var actions=new VisualElement();actions.AddToClassList("row");page.Add(actions);addOnly=Button(actions,"Добавить в библиотеку",()=>Import(false));addApply=Button(actions,"Добавить и применить",()=>Import(true),"primary");addApply.name="transfer-apply";
            Button(page,"Открыть библиотеку в мастерской",()=>{if(library==null)throw new InvalidOperationException("Выбери библиотеку.");if(character!=null)CharacterWorkshop.UseImportedLibrary(character,library);else AnimationWindow.UseLibrary(library,character);});
            status=new Label("Исходники не изменяются. Совместимость проверяется относительно выбранного персонажа.");status.AddToClassList("status");page.Add(status);Recheck();Rows();
            L.Apply(page);
        }
        void Scan()
        {
            if(source is AnimationLibrary from&&from!=null)
            {
                choices=from.motions.Where(m=>m.preset==MotionPreset.Imported&&m.source!=null).Select(m=>new ExternalClipChoice{
                    clip=m.source,title=m.title,selected=false,region=m.region,speed=m.speed,loop=m.loop,
                    holdLastPose=m.holdLastPose,removeSourceEvents=m.removeSourceEvents,sourceRecipeId=m.id,sourceRegion=m.region
                }).ToList();
                Recheck();Rows();status.text=L.Get($"Доступно для персонажа: {choices.Count(c=>string.IsNullOrEmpty(c.problem))} из {choices.Count}. Отметь один или несколько клипов.");
                return;
            }
            choices=ExternalAnimationImport.Discover(source).OrderBy(c=>c.name.Equals("Idle",StringComparison.OrdinalIgnoreCase)?0:1).Select(c=>new ExternalClipChoice{clip=c,title=c.name,holdLastPose=c.length<.05f&&c.name.StartsWith("Look",StringComparison.OrdinalIgnoreCase),region=c.name.StartsWith("Look",StringComparison.OrdinalIgnoreCase)?BodyRegion.Head:c.name.Equals("RightHandGunPose",StringComparison.OrdinalIgnoreCase)?BodyRegion.RightFingers:BodyRegion.FullBody,loop=AnimationUtility.GetAnimationClipSettings(c).loopTime||c.name.StartsWith("Look",StringComparison.OrdinalIgnoreCase)||c.name.Equals("RightHandGunPose",StringComparison.OrdinalIgnoreCase)}).ToList();Recheck();Rows();status.text=L.Get("Найдено: "+choices.Count+" · доступно для персонажа: "+choices.Count(c=>string.IsNullOrEmpty(c.problem))+(choices.Count==0?". В источнике нет клипов; проверь Import Animation у FBX.":". Выбери часть тела в карточках."));
        }
        void Recheck(){foreach(var c in choices){bool blocked=!string.IsNullOrEmpty(c.problem);c.problem=ExternalAnimationImport.Problem(c.clip,character);if(!string.IsNullOrEmpty(c.problem))c.selected=false;else if(blocked&&!(source is AnimationLibrary))c.selected=true;}}
        void PrepareHumanoids()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Выйди из Play.");var paths=choices.Where(c=>c.clip!=null&&!c.clip.humanMotion).Select(c=>AssetDatabase.GetAssetPath(c.clip)).Where(p=>p.EndsWith(".fbx",StringComparison.OrdinalIgnoreCase)).Distinct().ToArray();
            if(paths.Length==0)throw new InvalidOperationException("В списке нет Generic/Legacy FBX. Отдельному .anim без Humanoid нужен исходный FBX со скелетом.");
            var converted=new List<AnimationClip>();foreach(var path in paths)converted.AddRange(ExternalAnimationImport.Discover(ExternalAnimationImport.HumanoidCopy(AssetDatabase.LoadMainAssetAtPath(path))));
            var retained=choices.Where(c=>!paths.Contains(AssetDatabase.GetAssetPath(c.clip))).ToList();retained.AddRange(converted.Select(c=>new ExternalClipChoice{clip=c,title=c.name,loop=AnimationUtility.GetAnimationClipSettings(c).loopTime}));choices=retained;Recheck();Rows();status.text=L.Get("Подготовлены отдельные Humanoid-копии: "+paths.Length+". Исходники сохранены.");
        }
        void Import(bool apply)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Выйди из Play перед изменением библиотеки.");
            bool catalogTransfer=source is AnimationLibrary;
            if(catalogTransfer&&library!=null&&source==library)throw new InvalidOperationException("Выбери другую библиотеку назначения или оставь поле пустым.");
            if(apply)
            {
                CharacterWorkshop.UseCharacter(character);
                ManualRigTools.RequireScene(character);
            }

            bool newLibrary=library==null;
            if(newLibrary)
            {
                MotionBuilder.EnsureFolder();
                library=CreateInstance<AnimationLibrary>();
                AssetDatabase.CreateAsset(library,AssetDatabase.GenerateUniqueAssetPath(MotionBuilder.Output+"/ImportedLibrary.asset"));
            }

            int oldCount=library.motions.Count;
            int added,applied=0;
            try
            {
                added=ExternalAnimationImport.Add(library,choices.Where(c=>string.IsNullOrEmpty(c.problem)),apply?character:null,skipDuplicates,addIdleBase);
                if(apply&&catalogTransfer)
                {
                    var player=character.GetComponent<CharacterAnimationPlayer>();
                    var ids=player!=null&&player.generatedController==character.GetComponent<Animator>()?.runtimeAnimatorController&&player.actions!=null
                        ?player.actions.Select(a=>a.id).ToHashSet():new HashSet<string>();
                    var pending=library.motions.Skip(oldCount).Where(m=>m.preset==MotionPreset.Imported).ToList();
                    if(skipDuplicates)
                        pending.AddRange(library.motions.Take(oldCount).Where(m=>m.preset==MotionPreset.Imported&&
                            choices.Any(c=>c.selected&&string.IsNullOrEmpty(c.problem)&&c.clip==m.source&&c.region==m.region)));
                    var toApply=pending.Where(m=>!ids.Contains(m.id)).ToArray();
                    MotionBuilder.AppendActions(character,library,toApply);
                    applied=toApply.Count(m=>m.preset==MotionPreset.Imported);
                }
                else if(apply)MotionBuilder.Export(character,library,true);
            }
            catch
            {
                if(newLibrary)
                {
                    AssetDatabase.DeleteAsset(AssetDatabase.GetAssetPath(library));
                    library=null;
                }
                else if(library.motions.Count>oldCount)
                {
                    library.motions.RemoveRange(oldCount,library.motions.Count-oldCount);
                    EditorUtility.SetDirty(library);
                    AssetDatabase.SaveAssetIfDirty(library);
                }
                throw;
            }

            if(apply)CharacterWorkshop.UseImportedLibrary(character,library);
            CreateGUI();
            status.text=L.Get(catalogTransfer&&apply?$"Сохранено в библиотеку: {added}. Добавлено персонажу: {applied}.":
                "Добавлено клипов: "+added+(apply?". Библиотека применена. Сохрани сцену в мастерской.":". Библиотека сохранена."));
        }
        void Rows()
        {
            if(list==null)return;list.Clear();
            foreach(var choice in choices)
            {
                var card=new VisualElement();card.AddToClassList("import-card");list.Add(card);var use=new Toggle{text=(choice.clip!=null?choice.title:"Нет клипа")+" · "+(choice.clip!=null&&choice.clip.humanMotion?"Humanoid":"Generic")+" · "+(choice.clip!=null?choice.clip.length.ToString("0.00"):"0")+" с",value=choice.selected};card.Add(use);use.SetEnabled(string.IsNullOrEmpty(choice.problem));use.RegisterValueChangedCallback(e=>{choice.selected=e.newValue;UpdateButtons();});
                if(!string.IsNullOrEmpty(choice.problem)){card.Add(new HelpBox(choice.problem,HelpBoxMessageType.Warning));continue;}
                var name=new TextField(WorkshopLocalization.Get("Название")){value=choice.title};card.Add(name);name.RegisterValueChangedCallback(e=>choice.title=e.newValue);var region=new WorkshopDropdown("Часть тела",Regions,(int)choice.region);card.Add(region);region.RegisterValueChangedCallback(e=>choice.region=(BodyRegion)region.index);
                var speed=new Slider("Скорость",.1f,3){value=choice.speed,showInputField=true};card.Add(speed);speed.RegisterValueChangedCallback(e=>choice.speed=Mathf.Clamp(e.newValue,.1f,3));var loop=new Toggle{text="Зациклить",value=choice.loop};card.Add(loop);loop.RegisterValueChangedCallback(e=>choice.loop=e.newValue);
                var hold=new Toggle{text="Удерживать конечную позу",value=choice.holdLastPose};card.Add(hold);hold.RegisterValueChangedCallback(e=>choice.holdLastPose=e.newValue);
                if(choice.clip!=null&&AnimationUtility.GetAnimationEvents(choice.clip).Length>0)
                {
                    var events=new Toggle{text="Отключить события исходного клипа",value=choice.removeSourceEvents};card.Add(events);events.RegisterValueChangedCallback(e=>choice.removeSourceEvents=e.newValue);
                    card.Add(new Label("События требуют компонентов исходного набора. Отключение действует на экспортированную копию."));
                }
                Button(card,"Предпросмотр в 3D",()=>CharacterWorkshop.PreviewExternal(character,library,new MotionRecipe{title=choice.title,preset=MotionPreset.Imported,source=choice.clip,region=choice.region,speed=choice.speed,loop=choice.loop,holdLastPose=choice.holdLastPose}));
            }
            UpdateButtons();
            L.Apply(list);
        }
        void UpdateButtons(){bool ready=choices.Any(c=>c.selected&&string.IsNullOrEmpty(c.problem));addOnly?.SetEnabled(ready);addApply?.SetEnabled(ready&&character!=null&&!EditorUtility.IsPersistent(character));}
    }
}
