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
    public sealed class AnimationWindow : EditorWindow
    {
        static readonly List<string> Presets = new List<string> { "Ожидание • скелет", "Ходьба на месте • скелет", "Приветствие • скелет", "Покачивание", "Прыжок", "Поворот", "Готовый клип", "Поворот головы • скелет" };
        [SerializeField] AnimationLibrary library;
        [SerializeField] GameObject character;
        [SerializeField] int selected;
        [SerializeField] bool replaceController;
        VisualElement cards, detail;
        Label message, rigStatus, timeLabel;
        Slider timeline;
        AnimationClip previewClip;
        GameObject previewTarget;
        bool playing, ownsAnimationMode;
        Dictionary<Transform,(Vector3,Quaternion,Vector3)> previewReference;
        readonly AnimationPreviewSampler previewSampler=new AnimationPreviewSampler();
        double lastTick;
        float time;
        MotionRecipe Recipe => library != null && selected >= 0 && selected < library.motions.Count ? library.motions[selected] : null;

        [MenuItem("Tools/Easy Character Animation/Библиотека движений")]
        public static void Open()
        {
            var window = GetWindow<AnimationWindow>("Animation Studio");
            window.titleContent = new GUIContent(L.Get("Animation Studio"));
            window.minSize = new Vector2(780, 640);
            window.Show();
        }

        public static void UseCharacter(GameObject target)
        {
            Open();
            var window = GetWindow<AnimationWindow>();
            window.StopPreview(); window.character = target; window.CreateGUI();
        }

        public static void UseLibrary(AnimationLibrary set,GameObject target)
        {
            Open();var window=GetWindow<AnimationWindow>();window.StopPreview();window.library=set;
            if(target!=null)window.character=target;window.selected=set!=null?Mathf.Max(0,set.motions.Count-1):0;window.CreateGUI();
        }

        public void CreateGUI()
        {
            titleContent=new GUIContent(L.Get("Animation Studio"));
            rootVisualElement.Clear();
            minSize = new Vector2(780, 640);
            WorkshopTheme.Apply(rootVisualElement);
            var page = Box(rootVisualElement, "studio");
            page.AddToClassList("ws-shell");page.AddToClassList("ws-utility");
            var header = Box(page, "header");
            Text(header, "Студия движений", "title");
            Text(header, "CHARACTER STUDIO  /  0.17  /  Библиотека и готовые действия", "subtitle");
            var bar = Box(page, "toolbar");
            var target = new ObjectField("Персонаж") { objectType = typeof(GameObject), allowSceneObjects = true, value = character };
            target.AddToClassList("grow"); bar.Add(target);
            target.RegisterValueChangedCallback(e => { StopPreview(); character = e.newValue as GameObject; RefreshRig(); });
            Button(bar, "Из выделения", () => { StopPreview(); character = Selection.activeGameObject; target.SetValueWithoutNotify(character); RefreshRig(); });
            Button(bar, "Демо-персонаж", () => { CreateDemo(); target.SetValueWithoutNotify(character); RefreshRig(); });
            Button(bar, "Добавить скелет", RiggingWindow.Open);
            Button(bar, "Мастерская", ()=>CharacterWorkshop.UseCharacter(character));
            rigStatus = Text(page, "", "rig-status"); RefreshRig();
            var columns = Box(page, "columns");
            var left = Box(columns, "library-panel");
            Text(left, "01  БИБЛИОТЕКА", "section");
            var asset = new ObjectField("Набор") { objectType = typeof(AnimationLibrary), allowSceneObjects = false, value = library }; left.Add(asset);
            asset.RegisterValueChangedCallback(e => { StopPreview(); library = e.newValue as AnimationLibrary; selected = 0; RefreshCards(); RefreshDetail(); });
            var libraryTools = Box(left, "row");
            Button(libraryTools, "Новая", () => { CreateLibrary(); asset.SetValueWithoutNotify(library); RefreshCards(); RefreshDetail(); });
            Button(libraryTools, "Сохранить", () => { if (library == null) throw new InvalidOperationException("Сначала создай библиотеку."); AssetDatabase.SaveAssets(); SetMessage("Библиотека сохранена. После изменения настроек повторно примени набор."); });
            var list = new ScrollView(); list.AddToClassList("card-scroll"); left.Add(list); cards = list;
            Button(left, "+ Добавить действие", () => { EditLibrary(); library.motions.Add(new MotionRecipe { title = "Новое действие", preset = MotionPreset.Sway }); selected = library.motions.Count - 1; RefreshCards(); RefreshDetail(); });
            Button(left, "+ Сторонние анимации", ()=>ExternalAnimationWindow.Use(library,character));
            Text(left, "Первое действие — базовое. Одноразовые действия могут автоматически возвращаться к нему.", "muted");
            var rightScroll = new ScrollView(); rightScroll.AddToClassList("detail-panel"); columns.Add(rightScroll); detail = rightScroll;
            message = Text(page, "Создай библиотеку и демо-персонажа или выбери свою модель со скелетом.", "status");
            RefreshCards(); RefreshDetail();
            L.Apply(page);
        }

        static VisualElement Box(VisualElement parent, string css)
        {
            var result = new VisualElement(); result.AddToClassList(css); parent.Add(result); return result;
        }
        static Label Text(VisualElement parent, string value, string css)
        {
            var result = new Label(L.Get(value)); result.AddToClassList(css); parent.Add(result); return result;
        }
        Button Button(VisualElement parent, string title, Action action, string css = null)
        {
            var button = new Button(() => Guard(action)) { text = title };
            if (css != null) button.AddToClassList(css);
            parent.Add(button); return button;
        }
        void Guard(Action action)
        {
            try { action(); }
            catch (Exception error) { StopPreview(); SetMessage(error.Message); }
        }
        void SetMessage(string text) { if (message != null) message.text = L.Get(text); }
        void EditLibrary()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Редактируй библиотеку вне режима Play.");
            if (library == null) throw new InvalidOperationException("Сначала создай или выбери библиотеку.");
            StopPreview(); Undo.RecordObject(library, "Изменить библиотеку анимаций"); EditorUtility.SetDirty(library);
        }
        void RefreshRig()
        {
            if (rigStatus == null) return;
            rigStatus.text = L.Get(character == null ? "Персонаж не выбран" : character.name + "  /  " +
                (MotionBuilder.HasHuman(character) ? "Humanoid Avatar" : character.GetComponent<CharacterAnimationRig>() != null ? "Generic • суставы назначены" : "Без скелета • доступны движения целиком"));
        }
        void RefreshCards()
        {
            if (cards == null) return;
            cards.Clear();
            if (library == null) { Text(cards, "Сохраняй наборы движений как отдельные библиотеки и используй их повторно.", "muted"); return; }
            selected = Mathf.Clamp(selected, 0, Mathf.Max(0, library.motions.Count - 1));
            for (int i = 0; i < library.motions.Count; i++)
            {
                int index = i;
                var recipe = library.motions[i];
                string summary = RegionName(recipe.region)+"  ·  "+(recipe.loop ? "Цикл" : "Один раз") + "  ·  ×" + recipe.speed.ToString("0.0");
                var card = Button(cards, (i == 0 ? "БАЗОВОЕ  /  " : "") + recipe.title + "\n" + summary,
                    () => { StopPreview(); selected = index; RefreshCards(); RefreshDetail(); }, "motion-card");
                if (selected == i) card.AddToClassList("selected");
            }
            L.Apply(cards);
        }
        void RefreshDetail()
        {
            if (detail == null) return;
            detail.Clear(); timeline = null; timeLabel = null;
            var recipe = Recipe;
            if (recipe == null) { Text(detail, "Создай библиотеку, чтобы начать", "section"); return; }
            Text(detail, "02  НАСТРОЙКА ДВИЖЕНИЯ", "section");
            var title = new TextField(WorkshopLocalization.Get("Название")) { value = recipe.title }; detail.Add(title);
            title.RegisterValueChangedCallback(e => Guard(() => { EditLibrary(); recipe.title = string.IsNullOrWhiteSpace(e.newValue) ? "Действие" : e.newValue; RefreshCards(); }));
            var preset = new WorkshopDropdown("Шаблон", Presets, (int)recipe.preset); detail.Add(preset);
            preset.RegisterValueChangedCallback(e => Guard(() => { EditLibrary(); recipe.preset = (MotionPreset)Presets.IndexOf(e.newValue); RefreshDetail(); }));
            var regions = new List<string> { "Всё тело", "Верх тела", "Обе руки", "Левая рука", "Правая рука", "Ноги", "Голова и шея", "Пальцы левой руки", "Пальцы правой руки" };
            var region = new WorkshopDropdown("Часть тела", regions, (int)recipe.region); detail.Add(region);
            region.RegisterValueChangedCallback(e => Guard(() => { EditLibrary(); recipe.region = (BodyRegion)regions.IndexOf(e.newValue); }));
            Text(detail, "Частичное действие играет отдельным слоем поверх основного движения. Например: ходьба + правая рука + поворот головы.", "muted");
            var keys=new Foldout{text="Клавиша запуска",value=true};detail.Add(keys);AnimationHotkeyPanel.Build(keys,library,character,SetMessage,recipe);
            if (recipe.preset == MotionPreset.Imported)
            {
                var clip = new ObjectField("AnimationClip") { objectType = typeof(AnimationClip), allowSceneObjects = false, value = recipe.source }; detail.Add(clip);
                clip.RegisterValueChangedCallback(e => Guard(() => { EditLibrary(); recipe.source = e.newValue as AnimationClip; }));
                var hold=new Toggle("Удерживать конечную позу"){value=recipe.holdLastPose};detail.Add(hold);
                hold.RegisterValueChangedCallback(e=>Guard(()=>{EditLibrary();recipe.holdLastPose=e.newValue;}));
                var events=new Toggle("Отключить события исходного клипа"){value=recipe.removeSourceEvents};detail.Add(events);
                events.RegisterValueChangedCallback(e=>Guard(()=>{EditLibrary();recipe.removeSourceEvents=e.newValue;}));
                Button(detail,"Добавить клипы из FBX / файла",()=>ExternalAnimationWindow.Use(library,character));
                Button(detail,"Редактировать кости и ключи…",()=>{StopPreview();CharacterWorkshop.EditImported(character,library,recipe);},"primary");
                Text(detail, "Исходный клип остаётся неизменным. Скорость и цикл применяются к экспортированной копии.", "muted");
            }
            else
            {
                Slider(detail, "Длительность, сек.", .3f, 5, recipe.duration, value => recipe.duration = value);
                Slider(detail, "Амплитуда", .1f, 2, recipe.strength, value => recipe.strength = value);
                if (recipe.preset <= MotionPreset.Wave || recipe.preset == MotionPreset.HeadTurn) Text(detail, "Процедурная заготовка для Humanoid или Generic с CharacterAnimationRig. Ходьба на месте, без фиксации стоп.", "muted");
                else Text(detail, "Движение целиком. Координаты запоминаются при экспорте; после переноса модели примени набор заново.", "muted");
            }
            Slider(detail, "Скорость", .1f, 3, recipe.speed, value => recipe.speed = value);
            var loop = new Toggle("Зациклить") { value = recipe.loop }; detail.Add(loop);
            loop.RegisterValueChangedCallback(e => Guard(() => { EditLibrary(); recipe.loop = e.newValue; RefreshCards(); }));
            var manage = Box(detail, "row");
            Button(manage, "Сделать базовым", () => { EditLibrary(); library.motions.RemoveAt(selected); library.motions.Insert(0, recipe); selected = 0; RefreshCards(); RefreshDetail(); });
            Button(manage, "Удалить", () => { EditLibrary(); library.motions.RemoveAt(selected); selected = Mathf.Max(0, selected - 1); RefreshCards(); RefreshDetail(); });
            Text(detail, "03  ПРЕДПРОСМОТР В SCENE", "section");
            var playback = Box(detail, "row");
            if(recipe.preset==MotionPreset.Imported)Button(playback,"▶ В 3D плагина",()=>{StopPreview();CharacterWorkshop.PreviewExternal(character,library,recipe);},"primary");
            Button(playback, "▶ / Пауза", () => { if (previewClip == null) BeginPreview(); else playing = !playing; });
            Button(playback, "■ Восстановить позу", StopPreview);
            timeline = new Slider("Позиция", 0, 1) { value = 0, showInputField = true }; detail.Add(timeline);
            timeline.RegisterValueChangedCallback(e => Guard(() => { if (previewClip == null) BeginPreview(); playing = false; time = e.newValue * previewClip.length; Sample(); }));
            timeLabel = Text(detail, "0.00 сек.", "muted");
            Text(detail, "04  ПРИМЕНИТЬ НАБОР", "section");
            Slider(detail, "Переход, сек.", 0, 1, library.transition, value => library.transition = value);
            var returns = new Toggle("Возврат к базовому после одноразового действия") { value = library.returnToFirst }; detail.Add(returns);
            returns.RegisterValueChangedCallback(e => Guard(() => { EditLibrary(); library.returnToFirst = e.newValue; }));
            var replace = new Toggle("Заменить контроллер (старый файл сохранится)") { value = replaceController }; detail.Add(replace);
            replace.RegisterValueChangedCallback(e => replaceController = e.newValue);
            Button(detail, "Создать и применить весь набор", () =>
            {
                StopPreview(); var controller = MotionBuilder.Export(character, library, replaceController);
                EditorGUIUtility.PingObject(controller);
                SetMessage("Набор применён. Включи Play и нажимай действия ниже. Ctrl+Z отменяет назначение; экспортированные файлы сохраняются.");
            }, "primary");
            Text(detail, "ПЕРЕКЛЮЧЕНИЕ В PLAY MODE", "section");
            Text(detail, "Кнопки запускают последнюю применённую версию набора. Изменил библиотеку — примени её заново.", "muted");
            var runtime = Box(detail, "runtime-actions");
            Button(runtime, "Снять жесты", () =>
            {
                var player = character != null ? character.GetComponent<CharacterAnimationPlayer>() : null;
                if (player == null || !player.ClearOverlays()) throw new InvalidOperationException("Примени набор и включи Play.");
            });
            foreach (var motion in library.motions)
            {
                string id = motion.id;
                Button(runtime, motion.title, () =>
                {
                    var player = character != null ? character.GetComponent<CharacterAnimationPlayer>() : null;
                    if (player == null || !player.Play(id)) throw new InvalidOperationException("Примени набор, включи Play и выбери того же персонажа.");
                });
            }
            L.Apply(detail);
        }

        static string RegionName(BodyRegion region)
        {
            return new[]{"Всё тело","Верх тела","Обе руки","Левая рука","Правая рука","Ноги","Голова","Пальцы левой руки","Пальцы правой руки"}[(int)region];
        }
        void Slider(VisualElement parent, string title, float low, float high, float value, Action<float> setter)
        {
            var field = new Slider(title, low, high) { value = value, showInputField = true }; parent.Add(field);
            field.RegisterValueChangedCallback(e => Guard(() => { EditLibrary(); setter(Mathf.Clamp(e.newValue, low, high)); RefreshCards(); }));
        }

        void OnEnable()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += OnPlayMode;
            AssemblyReloadEvents.beforeAssemblyReload += StopPreview;
            EditorSceneManager.sceneSaving += OnSceneSaving;
            Undo.undoRedoPerformed += OnUndo;
        }
        void OnDisable()
        {
            StopPreview();
            EditorApplication.update -= Tick;
            EditorApplication.playModeStateChanged -= OnPlayMode;
            AssemblyReloadEvents.beforeAssemblyReload -= StopPreview;
            EditorSceneManager.sceneSaving -= OnSceneSaving;
            Undo.undoRedoPerformed -= OnUndo;
        }
        void OnUndo() { StopPreview(); RefreshCards(); RefreshDetail(); }
        void OnPlayMode(PlayModeStateChange state) => StopPreview();
        void OnSceneSaving(UnityEngine.SceneManagement.Scene scene, string path) => StopPreview();
        void BeginPreview()
        {
            StopPreview();
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Выйди из Play для предпросмотра. В Play используй кнопки переключения действий.");
            if (AnimationMode.InAnimationMode()) throw new InvalidOperationException("Сначала останови предпросмотр в окне Animation Unity.");
            MotionBuilder.Validate(character, Recipe);
            previewClip = MotionBuilder.Build(character, Recipe);
            AuthoringTools.PrepareHumanoidPreview(character,previewClip);
            previewReference=AuthoringTools.Bones(character).Append(character.transform).Distinct().ToDictionary(b=>b,b=>(b.localPosition,b.localRotation,b.localScale));
            previewTarget = character;
            AnimationMode.StartAnimationMode(); ownsAnimationMode = true;
            time = 0; playing = true; lastTick = EditorApplication.timeSinceStartup;
            try{Sample();}catch{StopPreview();throw;}
            SetMessage("Предпросмотр в Scene. Можно поставить паузу и двигать ползунок. «Восстановить позу» отменяет временные изменения.");
        }
        void Sample()
        {
            if (previewClip == null || previewTarget == null) return;
            previewSampler.Sample(previewTarget,previewClip,time);
            if(Recipe.region!=BodyRegion.FullBody&&previewReference!=null)
                foreach(var entry in previewReference)
                    if(entry.Key!=null&&!BodyRegionUtility.TransformIncluded(character,AnimationUtility.CalculateTransformPath(entry.Key,character.transform),Recipe.region))
                    {entry.Key.SetLocalPositionAndRotation(entry.Value.Item1,entry.Value.Item2);entry.Key.localScale=entry.Value.Item3;}
            if (timeline != null) timeline.SetValueWithoutNotify(time / Mathf.Max(.001f, previewClip.length));
            if (timeLabel != null) timeLabel.text = L.Get(time.ToString("0.00") + " / " + previewClip.length.ToString("0.00") + " сек.");
            SceneView.RepaintAll();
        }
        void Tick()
        {
            double now = EditorApplication.timeSinceStartup;
            float delta = (float)(now - lastTick); lastTick = now;
            if (previewClip == null) return;
            if (previewTarget == null || !AnimationMode.InAnimationMode()) { StopPreview(); return; }
            if (!playing) return;
            Guard(() =>
            {
                time += delta * Mathf.Clamp(Recipe.speed, .1f, 3);
                float length = Mathf.Max(.001f, previewClip.length);
                if (Recipe.loop) time %= length;
                else if (time >= length) { time = length; playing = false; }
                Sample();
            });
        }
        void StopPreview()
        {
            if (ownsAnimationMode && AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
            previewSampler.Dispose();
            ownsAnimationMode = false; playing = false;
            if (previewClip != null) DestroyImmediate(previewClip);
            previewClip = null; previewTarget = null;
            previewReference = null;
            if (timeline != null) timeline.SetValueWithoutNotify(0);
            if (timeLabel != null) timeLabel.text = L.Get("0.00 сек.");
            SceneView.RepaintAll();
        }
        void CreateLibrary()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Выйди из Play.");
            StopPreview(); MotionBuilder.EnsureFolder();
            library = CreateInstance<AnimationLibrary>();
            library.motions.Add(new MotionRecipe { title = "Ожидание", preset = MotionPreset.Idle });
            library.motions.Add(new MotionRecipe { title = "Ходьба", preset = MotionPreset.Walk, duration = 1 });
            library.motions.Add(new MotionRecipe { title = "Приветствие", preset = MotionPreset.Wave, duration = 2, loop = false });
            library.motions.Add(new MotionRecipe { title = "Прыжок", preset = MotionPreset.Jump, duration = .8f, loop = false });
            AssetDatabase.CreateAsset(library, AssetDatabase.GenerateUniqueAssetPath(MotionBuilder.Output + "/AnimationLibrary.asset"));
            AssetDatabase.SaveAssets(); selected = 0; SetMessage("Библиотека создана. Выбери персонажа и настрой действия.");
        }
        void CreateDemo()
        {
            StopPreview();
            if (Application.isPlaying) throw new InvalidOperationException("Сначала выйди из Play.");
            character = CreateDemoCharacter();
            Selection.activeGameObject = character;
            SceneView.lastActiveSceneView?.FrameSelected();
            SetMessage("Шарнирный персонаж готов. Создай библиотеку и примени набор.");
        }
        internal static GameObject CreateDemoCharacter()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Сначала выйди из Play.");
            var root = new GameObject("Studio Demo • шарнирный персонаж");
            var rig = root.AddComponent<CharacterAnimationRig>();
            Part(root.transform, "Тело", PrimitiveType.Capsule, new Vector3(0, 1.25f, 0), new Vector3(.65f, .48f, .45f));
            Part(root.transform, "Голова", PrimitiveType.Sphere, new Vector3(0, 1.95f, 0), Vector3.one * .5f);
            rig.head = root.transform.Find("Голова");
            rig.leftArm = Joint(root.transform, "LeftArm", new Vector3(-.48f, 1.65f, 0), new Vector3(.2f, .75f, .24f));
            rig.rightArm = Joint(root.transform, "RightArm", new Vector3(.48f, 1.65f, 0), new Vector3(.2f, .75f, .24f));
            rig.leftLeg = Joint(root.transform, "LeftLeg", new Vector3(-.2f, .85f, 0), new Vector3(.25f, .85f, .3f));
            rig.rightLeg = Joint(root.transform, "RightLeg", new Vector3(.2f, .85f, 0), new Vector3(.25f, .85f, .3f));
            Undo.RegisterCreatedObjectUndo(root, "Создать шарнирного персонажа");
            return root;
        }
        static Transform Joint(Transform parent, string name, Vector3 position, Vector3 scale)
        {
            var joint = new GameObject(name).transform; joint.SetParent(parent, false); joint.localPosition = position;
            Part(joint, "Mesh", PrimitiveType.Cube, new Vector3(0, -scale.y * .5f, 0), scale);
            return joint;
        }
        static void Part(Transform parent, string name, PrimitiveType type, Vector3 position, Vector3 scale)
        {
            var part = GameObject.CreatePrimitive(type); part.name = name;
            part.transform.SetParent(parent, false); part.transform.localPosition = position; part.transform.localScale = scale;
            DestroyImmediate(part.GetComponent<Collider>());
        }
    }
}
