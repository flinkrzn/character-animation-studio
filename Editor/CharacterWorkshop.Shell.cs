using L = EasyCharacterAnimation.WorkshopLocalization;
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
        static readonly string[] SectionTitles={"Подгонка скелета","Редактор анимации","Веса и деформации","Предметы и оружие","Управление с клавиатуры","Библиотека клипов","Привязка модели","Конструктор рига","Поза и IK","Физика персонажа","Инструменты шутера"};
        static readonly string[] SectionHints={
            "Подгони суставы, проверь опорную позу и сохрани готового персонажа.",
            "Поставь время, измени позу и запиши ключевой кадр.",
            "Выбери кость и настрой её влияние на поверхность тела.",
            "Прикрепляй предметы к костям и настраивай двуручный хват.",
            "Назначь клавиши для готовых действий персонажа.",
            "Добавляй сторонние анимации и просматривай их на персонаже.",
            "Назначь роли костей и привяжи модель к своему скелету.",
            "Создай позвоночник, пальцы и twist-кости. Подгони риг под модель.",
            "Двигай цели кистей, стоп и таза. Записывай результат в анимацию.",
            "Настрой физические тела, реакции на попадания и вторичное движение.",
            "Настрой прицеливание, отдачу, хват и события перезарядки."};
        static readonly string[] SectionKeywords={"скелет t поза prefab","таймлайн ключи анимация запись","skin weight кисть веса","socket weapon grip оружие предметы","hotkey клавиши кнопки","fbx anim mixamo импорт клипы","rig bind скелет mesh модель","пальцы twist spine unity unreal manny quinn профиль","inverse kinematics руки ноги цели ограничения","ragdoll rigidbody коллайдер волосы мышцы формы","fps tps reload перезарядка магазин отдача прицеливание"};
        Label sectionTitle,sectionHint,sectionContext;
        Button saveSceneButton;
        readonly List<(VisualElement element,string text)> navEntries=new List<(VisualElement,string)>();
        readonly List<(VisualElement element,List<VisualElement> entries)> navGroups=new List<(VisualElement,List<VisualElement>)>();
        [SerializeField] float inspectorWidth=375;
        void SwitchSection(int index)
        {
            EndSession();showStart=false;tab=index;if(index==0||index==6||index==7||index==8)moveBones=true;if(index==1)moveBones=false;CreateGUI();
        }
        void ShellHeader(VisualElement page)
        {
            var header=Box(page,"ws-header");Text(header,"CA","ws-mark");var brand=Box(header,"ws-brand-copy");Text(brand,"Character Studio","ws-brand");Text(brand,"МАСТЕРСКАЯ ПЕРСОНАЖА","ws-brand-subtitle");Box(header,"ws-spacer");Text(header,"0.23","ws-version");
            var appearance=new ToolbarMenu{text="Интерфейс",name="workshop-interface"};header.Add(appearance);
            string[] sizes={"Обычный масштаб","Крупный масштаб","Очень крупный масштаб"};
            for(int i=0;i<sizes.Length;i++){int size=i;appearance.menu.AppendAction(L.Get(sizes[i]),_=>{EditorPrefs.SetInt("ECA.Workshop.UiSize",size);page.EnableInClassList("ui-large",size==1);page.EnableInClassList("ui-xl",size==2);},_=>EditorPrefs.GetInt("ECA.Workshop.UiSize",0)==size?DropdownMenuAction.Status.Checked:DropdownMenuAction.Status.Normal);}
            L.AddLanguageMenu(appearance);
            saveSceneButton=Button(header,"Сохранить сцену",()=>{EndSession();var target=SeparateFitting?EditRig:character;ManualRigTools.RequireScene(target);if(EditorSceneManager.SaveScene(target.scene))Message("Сцена сохранена.");},"primary");saveSceneButton.AddToClassList("ws-save");
            var modelBar=Box(page,"ws-model-bar");var target=new ObjectField("Персонаж"){name="characterSource",objectType=typeof(GameObject),allowSceneObjects=true,value=character,tooltip="Перетащи сюда корень персонажа из Hierarchy или модель из Project."};modelBar.Add(target);
            modelBar.Add(ModelPicker("workshop-model-picker",ChooseModel));
            target.RegisterValueChangedCallback(e=>Guard(()=>{SetCharacterTarget(e.newValue as GameObject);CreateGUI();}));
            Button(modelBar,"Из Hierarchy",()=>{var go=Selection.activeGameObject;var a=go!=null?go.GetComponentInParent<Animator>():null;SetCharacterTarget(a!=null?a.gameObject:go);CreateGUI();});
            if(character!=null&&EditorUtility.IsPersistent(character))Button(modelBar,"Добавить в сцену",()=>ChooseModel(character));
            var add=new ToolbarMenu{text="Добавить…"};modelBar.Add(add);add.menu.AppendAction(L.Get("Риг для модели…"),_=>RiggingWindow.Open());add.menu.AppendAction(L.Get("Пустой Humanoid"),_=>Guard(()=>{EndSession();character=HumanoidTemplate.Create();ReloadBones();CreateGUI();}));
        }
        void ShellNavigation(VisualElement parent)
        {
            navEntries.Clear();navGroups.Clear();var sidebar=Box(parent,"ws-sidebar");sidebar.name="workshopNavigation";
            var start=Button(sidebar,"Быстрый старт",()=>{EndSession();showStart=true;CreateGUI();}, "ws-nav-entry");
            start.name="quick-start";
            start.EnableInClassList("selected",showStart);
            var search=new TextField(WorkshopLocalization.Get("Поиск")){name="toolSearch",tooltip="Найти инструмент по названию или задаче: пальцы, перезарядка, веса…"};search.AddToClassList("ws-search");sidebar.Add(search);
            var scroll=new ScrollView(ScrollViewMode.Vertical){horizontalScrollerVisibility=ScrollerVisibility.Hidden};scroll.AddToClassList("ws-nav-scroll");sidebar.Add(scroll);
            NavGroup(scroll,"ПОДГОТОВКА",new[]{7,6,0,2});NavGroup(scroll,"АНИМАЦИЯ",new[]{1,5,8});NavGroup(scroll,"ИГРОВОЙ ПЕРСОНАЖ",new[]{3,4,9,10});
            var noResults=Text(scroll,"Ничего не найдено. Попробуй другое название.","muted");noResults.AddToClassList("is-hidden");
            search.RegisterValueChangedCallback(e=>{var query=(e.newValue??"").Trim();foreach(var entry in navEntries)entry.element.EnableInClassList("is-hidden",query.Length>0&&entry.text.IndexOf(query,StringComparison.OrdinalIgnoreCase)<0);foreach(var group in navGroups)group.element.EnableInClassList("is-hidden",group.entries.All(el=>el.ClassListContains("is-hidden")));noResults.EnableInClassList("is-hidden",navEntries.Any(entry=>!entry.element.ClassListContains("is-hidden")));});
            search.RegisterCallback<KeyDownEvent>(e=>{if(e.keyCode==KeyCode.Escape){search.value="";e.StopPropagation();}});
            Text(sidebar,"Ctrl + клик — несколько костей\nCtrl + Z — отмена","ws-nav-footer");
        }
        void NavGroup(VisualElement parent,string heading,int[] indices)
        {
            var group=Box(parent,"ws-nav-group");Text(group,heading,"ws-nav-heading");var entries=new List<VisualElement>();
            foreach(int index in indices)
            {
                int n=index;var button=new Button(()=>Guard(()=>SwitchSection(n))){name="section-"+n,tooltip=SectionHints[n]};button.AddToClassList("ws-nav-entry");button.EnableInClassList("selected",!showStart&&tab==n);group.Add(button);var number=Text(button,(n+1).ToString("00"),"ws-nav-number");number.pickingMode=PickingMode.Ignore;var title=Text(button,SectionTitles[n],"ws-nav-name");title.pickingMode=PickingMode.Ignore;entries.Add(button);navEntries.Add((button,L.Get(SectionTitles[n])+" "+L.Get(SectionHints[n])+" "+SectionTitles[n]+" "+SectionHints[n]+" "+SectionKeywords[n]));
            }
            navGroups.Add((group,entries));
        }
        VisualElement ShellStage(VisualElement parent)
        {
            var stage=Box(parent,"ws-stage");var heading=Box(stage,"ws-section-header");var copy=Box(heading,"ws-section-copy");sectionTitle=Text(copy,SectionTitles[tab],"ws-section-title");sectionHint=Text(copy,SectionHints[tab],"ws-section-description");sectionContext=Text(heading,"","ws-context");return stage;
        }
        void UpdateShell()
        {
            var target=SeparateFitting?EditRig:character;
            saveSceneButton?.SetEnabled(target!=null&&!EditorUtility.IsPersistent(target)&&!EditorApplication.isPlayingOrWillChangePlaymode);
            if(sectionTitle!=null)sectionTitle.text=L.Get(showStart?"Быстрый старт":SectionTitles[tab]);if(sectionHint!=null)sectionHint.text=L.Get(showStart?"Подготовь персонажа, посмотри движение и сохрани результат.":SectionHints[tab]);
            if(sectionContext!=null)sectionContext.text=target==null?L.Get("Модель не выбрана"):bones.Length>0?L.Format("{0} костей · {1}",bones.Length,EditorApplication.isPlaying?"Play Mode":EditorUtility.IsPersistent(target)?"Project":L.Get("Редактор")):L.Get("Без скелета");
        }
        void StartTab()
        {
            Text(content,"1. ВЫБЕРИ ПЕРСОНАЖА","section");
            if (character == null)
            {
                Text(content,"Перетащи модель из Project или персонажа из Hierarchy в поле сверху.");
            }
            else if (EditorUtility.IsPersistent(character))
            {
                Text(content,"Модель выбрана. Нажми «Добавить в сцену» над персонажем, чтобы начать работу.");
            }
            else if (!character.activeInHierarchy)
            {
                Text(content,"Модель выключена в Hierarchy. Включи её, чтобы двигать кости и смотреть клипы.");
            }
            else if (RigFittingTools.Pending(character))
            {
                Text(content,"Суставы уже подгоняются. Примени новую привязку или отмени подгонку перед анимацией.");
                Button(content,"Продолжить подгонку",()=>SwitchSection(0),"primary");
            }
            else if (bones.Length == 0)
            {
                Text(content,"У модели нет доступных костей. Начни с автоматической привязки модели в нейтральной позе или расставь суставы вручную.");
                Button(content,"Добавить скелет автоматически",()=>RiggingWindow.UseModel(character),"primary");
                Button(content,"Подогнать скелет вручную",()=>SwitchSection(6));
            }
            else
            {
                Text(content,MotionBuilder.HasHuman(character)?"Гуманоид готов к клипам Humanoid.":"Кости доступны. Используй клипы с той же иерархией или проверь назначение Humanoid.");
                Button(content,"Импортировать клипы…",()=>{EndSession();ExternalAnimationWindow.Use(library,character);},"primary");
                Button(content,"Открыть библиотеку клипов",()=>SwitchSection(5));
                Button(content,"Создать анимацию ключами",()=>SwitchSection(1));
                Button(content,"Подогнать суставы под меш",()=>SwitchSection(0));
            }

            Text(content,"2. ПОПРОБУЙ БЕЗ СВОЕЙ МОДЕЛИ","section");
            Text(content,"Шарнирный персонаж покажет ходьбу прямо в этом окне. Демо можно отменить через Ctrl+Z.");
            Button(content,"Показать демо ходьбы",OpenWalkDemo);
            if (AssetDatabase.LoadAssetAtPath<GameObject>(RiggingWindow.MannyReferencePath) != null)
            {
                Button(content,"Открыть UE5 Manny в сцене", OpenMannyDemo);
                if(AssetDatabase.LoadAssetAtPath<SceneAsset>(MeshyMannyDemoPath)!=null)
                    Button(content,"Открыть Meshy со скелетом Manny",()=>OpenRigDemo(MeshyMannyDemoPath,RiggingWindow.MannyRetargetLibraryPath));
                Button(content,"Подогнать Manny под мою модель…", () =>
                {
                    EndSession();
                    var model = character != null && character.scene.path != MannyDemoPath ? character : null;
                    RiggingWindow.UseMannyReference(model);
                });
            }

            Text(content,"3. СОХРАНИ РЕЗУЛЬТАТ","section");
            Text(content,"«Добавить и применить» назначает действия персонажу. Для ручных ключей сохрани черновик или экспортируй клип. Затем нажми «Сохранить сцену».");
        }

        const string MannyDemoPath = "Assets/UE5Manny/MannyDemo.unity";
        const string MannyPrefabPath = "Assets/UE5Manny/Manny.prefab";
        const string MeshyMannyDemoPath = "Assets/EasyCharacterAnimation/MeshyManny/Meshy_Manny.unity";

        void OpenMannyDemo()=>OpenRigDemo(MannyDemoPath,"Assets/UE5Manny/Manny_Original.asset");

        void OpenRigDemo(string scenePath,string libraryPath)
        {
            EndSession();
            var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(scenePath);
            if (!scene.isLoaded) scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
            var actor = scene.GetRootGameObjects().FirstOrDefault(root => root.GetComponent<CharacterAnimationPlayer>() != null&&
                (scenePath!=MannyDemoPath||PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(root)==MannyPrefabPath));
            if(actor==null&&scenePath==MannyDemoPath)
            {
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(MannyPrefabPath);
                if(prefab!=null)
                {
                    actor=PrefabUtility.InstantiatePrefab(prefab,scene) as GameObject;
                    if(actor!=null)Undo.RegisterCreatedObjectUndo(actor,"Добавить Manny с родным скелетом");
                }
            }
            if (actor == null) throw new InvalidOperationException("В сцене демо отсутствует персонаж.");
            var set = AssetDatabase.LoadAssetAtPath<AnimationLibrary>(libraryPath);
            UseImportedLibrary(actor, set);
            Selection.activeGameObject=actor;
        }

        void OpenWalkDemo()
        {
            EndSession();
            if (AnimationMode.InAnimationMode())
                throw new InvalidOperationException("Останови предпросмотр в другом окне Unity.");
            var demo = AnimationWindow.CreateDemoCharacter();
            var previous = character;
            int previousTab = tab;
            try
            {
                var walk = MotionBuilder.Build(demo,new MotionRecipe
                {
                    title="Демо ходьбы", preset=MotionPreset.Walk, duration=1, loop=true
                });
                walk.hideFlags=HideFlags.HideAndDontSave;
                var recipe=new MotionRecipe { title=walk.name, preset=MotionPreset.Imported, source=walk };
                character=demo;
                showStart=false;
                tab=5;
                UseExternalRecipe(recipe);
                demoPreviewClip=walk;
                CreateGUI();
                ToggleExternalPlayback();
            }
            catch
            {
                EndSession();
                DestroyImmediate(demo);
                character=previous;
                tab=previousTab;
                showStart=true;
                CreateGUI();
                throw;
            }
        }
        void EmptyCharacter()
        {
            Text(content,"Добавьте персонажа","ws-empty-title");Text(content,"Перетащи модель в поле «Персонаж» сверху или выбери объект в Hierarchy и нажми «Из Hierarchy». Затем выбери инструмент слева.");
            Button(content,"Открыть настройку Humanoid",RiggingWindow.Open,"primary");
        }
        void FinishInspector()
        {
            foreach(var toggle in content.Query<Toggle>().ToList())if(!string.IsNullOrEmpty(toggle.label)&&string.IsNullOrEmpty(toggle.text)){toggle.text=toggle.label;toggle.label="";}
            var container=content.contentContainer;var elements=container.Children().ToArray();VisualElement current=container;Foldout help=null;
            foreach(var element in elements)
            {
                if(element is Label heading&&heading.ClassListContains("section"))
                {
                    var key="ECA.UI.Section."+tab+"."+heading.text;var card=new Foldout{text=heading.text,value=EditorPrefs.GetBool(key,true)};card.AddToClassList("ws-inspector-card");card.RegisterValueChangedCallback(e=>{if(e.target==card)EditorPrefs.SetBool(key,e.newValue);});heading.RemoveFromHierarchy();container.Add(card);current=card;help=null;
                }
                else if(element is Label note&&note.ClassListContains("muted")&&note.text.Length>160)
                {
                    if(help==null){help=new Foldout{text="Как это работает",value=false};help.AddToClassList("ws-help");current.Add(help);}help.Add(element);
                }
                else if(current!=container)current.Add(element);
            }
            L.Apply(content);
            L.Apply(timelineDock);
        }
        void EmptyRig()
        {
            Text(content,"Нужен скелет персонажа","ws-empty-title");Text(content,"Создай новый риг или назначь роли уже существующим костям. После привязки здесь появятся инструменты выбранного раздела.");
            Button(content,"Создать скелет",()=>SwitchSection(7),"primary");Button(content,"Уже есть кости — назначить роли",()=>SwitchSection(6));
        }
        static VisualElement ComponentSettings(UnityEngine.Object target)
        {
            var holder=new VisualElement();var serialized=new SerializedObject(target);var property=serialized.GetIterator();bool enter=true;
            bool translationPending=false;
            void TranslateLater()
            {
                if(translationPending)return;translationPending=true;
                holder.schedule.Execute(()=>{translationPending=false;if(target==null)return;foreach(var field in holder.Query<PropertyField>().ToList()){if(string.IsNullOrEmpty(field.bindingPath))continue;var label=PropertyLabel(target.GetType(),field.bindingPath);if(label!=null&&field.label!=label)field.label=label;}}).ExecuteLater(0);
            }
            holder.RegisterCallback<AttachToPanelEvent>(_=>TranslateLater());holder.RegisterCallback<ChangeEvent<bool>>(_=>TranslateLater());holder.RegisterCallback<ChangeEvent<int>>(_=>TranslateLater());
            while(property.NextVisible(enter)){enter=false;if(property.name=="m_Script")continue;holder.Add(new PropertyField(property.Copy(),PropertyLabel(target.GetType(),property.propertyPath)??property.displayName));}
            holder.Bind(serialized);return holder;
        }
        static string PropertyLabel(Type type,string path)
        {
            if(path.EndsWith("]",StringComparison.Ordinal)){int start=path.LastIndexOf('[');if(start>=0&&int.TryParse(path.Substring(start+1,path.Length-start-2),out int index))return L.Get("Элемент "+(index+1));}
            System.Reflection.FieldInfo field=null;
            foreach(var part in path.Split('.'))
            {
                if(part=="Array")continue;
                if(part.StartsWith("data[",StringComparison.Ordinal)){type=type.IsArray?type.GetElementType():type.IsGenericType?type.GetGenericArguments()[0]:type;continue;}
                field=type.GetField(part,System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic);if(field==null)return null;type=field.FieldType;
            }
            return L.Get(field?.GetCustomAttributes(typeof(InspectorNameAttribute),true).Cast<InspectorNameAttribute>().FirstOrDefault()?.displayName);
        }
    }
}
