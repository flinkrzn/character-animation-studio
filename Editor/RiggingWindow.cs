using L = EasyCharacterAnimation.WorkshopLocalization;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace EasyCharacterAnimation
{
    public sealed class RiggingWindow : EditorWindow
    {
        internal const string MannyReferencePath = "Assets/UE5Manny/SKM_Manny.fbx";
        internal const string MannyRetargetLibraryPath = "Assets/UE5Manny/Manny_Humanoid.asset";
        GameObject source;
        GameObject lastResult;
        readonly AutoRigBuilder.Settings settings = new AutoRigBuilder.Settings { fitUnrealToHumanoid=true,fitUnrealToMesh=true,detectArmPose=true };
        Label status;
        [MenuItem("Tools/Easy Character Animation/Добавить скелет")]
        public static void Open() => GetWindow<RiggingWindow>(L.Get("Подготовка персонажа")).Show();
        [MenuItem("Tools/Easy Character Animation/Подогнать Manny под модель")]
        static void OpenManny()=>UseMannyReference(Selection.activeGameObject);
        internal static void UseModel(GameObject model)
        {
            var window = GetWindow<RiggingWindow>(L.Get("Подготовка персонажа"));
            window.source = model;
            window.Show();
            window.CreateGUI();
        }

        internal static void UseMannyReference(GameObject model)
        {
            var reference = AssetDatabase.LoadAssetAtPath<GameObject>(MannyReferencePath);
            var window = GetWindow<RiggingWindow>(L.Get("Подготовка персонажа"));
            window.source = model;
            window.settings.unreal5 = true;
            window.settings.reference = reference;
            window.settings.rebindSkinnedCopy = true;
            window.settings.fitUnrealToHumanoid = true;
            window.settings.binding.preserveExisting = true;
            window.settings.hideOriginal = false;
            window.Show();
            window.CreateGUI();
        }

        public void CreateGUI()
        {
            titleContent = new GUIContent(L.Get("Подготовка персонажа"));
            rootVisualElement.Clear(); minSize = new Vector2(540, 600);
            WorkshopTheme.Apply(rootVisualElement);
            var page = new ScrollView(); page.AddToClassList("studio"); rootVisualElement.Add(page);
            page.AddToClassList("ws-shell");page.AddToClassList("ws-utility");
            var title = new Label("ПЕРСОНАЖ → СКЕЛЕТ"); title.AddToClassList("title"); page.Add(title);
            var intro = new HelpBox("Начальная автоматическая привязка для стоящего человека в T/A-позе: Y вверх, лицо вдоль +Z. Руки должны быть отделены от корпуса, ноги — друг от друга. Модели из разных сервисов сначала импортируй в Unity. Произвольные существа и сложная одежда не поддерживаются автоматически.", HelpBoxMessageType.Info); page.Add(intro);
            var field = new ObjectField("Модель / prefab / FBX") { name="rig-source", objectType = typeof(GameObject), allowSceneObjects = true, value = source }; page.Add(field);
            page.Add(new Button(() => field.value=Selection.activeGameObject) { text = "Взять выделенную модель" });
            var standard = new WorkshopDropdown("Стандарт скелета", new System.Collections.Generic.List<string> { "Unity Humanoid", "UE5 Manny / Quinn • эталон" }, settings.unreal5 ? 1 : 0){name="rig-standard"}; page.Add(standard);
            var reference = new ObjectField("Эталон UE5 • FBX") { objectType = typeof(GameObject), allowSceneObjects = false, value = settings.reference }; page.Add(reference);
            reference.SetEnabled(settings.unreal5);
            reference.RegisterValueChangedCallback(e => settings.reference = e.newValue as GameObject);
            var fitToggle=new Toggle("Подогнать суставы по Humanoid") { value=settings.fitUnrealToHumanoid }; page.Add(fitToggle);
            var referenceHelp = new HelpBox("", HelpBoxMessageType.Info) { name="rig-fit-hint" }; page.Add(referenceHelp);
            var proportions = new VisualElement(); page.Add(proportions);
            var unityTemplate = new ObjectField("Свой Humanoid-шаблон") { objectType = typeof(GameObject), allowSceneObjects = true, value = settings.unityTemplate }; page.Add(unityTemplate);
            page.Add(new HelpBox("Для ручной подгонки создай шаблон без меша в Мастерской, совмести его с моделью в Scene, настрой суставы и выбери этот объект здесь. Положение и масштаб шаблона используются при привязке. Без шаблона скелет строится автоматически.", HelpBoxMessageType.Info));
            var pose = new WorkshopDropdown("Исходная поза", new System.Collections.Generic.List<string> { "Авто по форме меша", "T-поза • руки в стороны", "A-поза • руки опущены" },settings.detectArmPose?0:settings.armAngle<12?1:2){name="rig-input-pose"}; proportions.Add(pose);
            var armAngle = AddSlider(proportions, "Угол рук, градусы", 0, 60, settings.armAngle, v => settings.armAngle = v);
            armAngle.SetEnabled(pose.index==2);
            pose.RegisterValueChangedCallback(_ =>
            {
                settings.detectArmPose=pose.index==0;
                settings.armAngle=pose.index==2?35:0;
                armAngle.SetValueWithoutNotify(settings.armAngle);armAngle.SetEnabled(pose.index==2);
            });
            AddSlider(proportions, "Высота плеч / рост", .7f, .86f, settings.shoulderHeight, v => settings.shoulderHeight = v);
            AddSlider(proportions, "Высота таза / рост", .42f, .6f, settings.hipHeight, v => settings.hipHeight = v);
            AddSlider(proportions, "Полуширина плеч / рост", .07f, .2f, settings.shoulderWidth, v => settings.shoulderWidth = v);
            unityTemplate.SetEnabled(!settings.unreal5);
            void RefreshMannyMode()
            {
                bool existingHumanoid=settings.unreal5&&settings.fitUnrealToHumanoid&&UnrealRigTemplate.FindHumanoid(source)!=null;
                proportions.SetEnabled(settings.unreal5?!existingHumanoid:settings.unityTemplate==null);
                fitToggle.style.display=settings.unreal5?DisplayStyle.Flex:DisplayStyle.None;
                referenceHelp.style.display=fitToggle.style.display;
                if(!settings.unreal5)return;
                if(settings.reference==null)
                    referenceHelp.text=L.Get("Выбери эталонный FBX Manny или Quinn с полным скелетом.");
                else if(source==null)
                    referenceHelp.text=L.Get("Выбери корень своего 3D-персонажа. Подойдут объект сцены, prefab или FBX из Project.");
                else if(existingHumanoid)
                    referenceHelp.text=L.Get("Humanoid найден. Скелет Manny подстроится по суставам твоей модели. В режиме «Сохранить существующие веса» привязка переносится по ролям костей.");
                else
                    referenceHelp.text=L.Get("Суставы Manny будут выставлены по размеру меша и выбранной T/A-позе. Авто оценивает наклон рук по геометрии. Для сложной одежды лучше проверить локти и кисти вручную.");
            }
            unityTemplate.RegisterValueChangedCallback(e=>{settings.unityTemplate=e.newValue as GameObject;RefreshMannyMode();});
            field.RegisterValueChangedCallback(e=>{source=e.newValue as GameObject;RefreshMannyMode();});
            reference.RegisterValueChangedCallback(_=>RefreshMannyMode());
            fitToggle.RegisterValueChangedCallback(e=>{settings.fitUnrealToHumanoid=e.newValue;RefreshMannyMode();});
            standard.RegisterValueChangedCallback(e =>
            {
                settings.unreal5=standard.index==1;
                settings.rebindSkinnedCopy=settings.unreal5;
                if(settings.unreal5&&settings.reference==null)reference.value=AssetDatabase.LoadAssetAtPath<GameObject>(MannyReferencePath);
                reference.SetEnabled(settings.unreal5);unityTemplate.SetEnabled(!settings.unreal5);
                RefreshMannyMode();
            });
            RefreshMannyMode();
            SkinBindingTools.SettingsUI(page,settings.binding);
            var hide = new Toggle("Скрыть исходную модель после создания") { value = settings.hideOriginal }; page.Add(hide);
            hide.RegisterValueChangedCallback(e => settings.hideOriginal = e.newValue);
            var warning = new HelpBox("Веса распределяются по цепочкам костей и сглаживаются по поверхности. Проверь плечи, таз, кисти и одежду в движении. Для независимого сгибания пальцев нужны кости пальцев и подходящий шаблон. Каждый запуск создаёт новую копию и файлы; исходный меш не меняется.", HelpBoxMessageType.Warning); page.Add(warning);
            var build = new Button(() =>
            {
                try
                {
                    var result = AutoRigBuilder.Build(source, settings);
                    lastResult = result;
                    status.text = L.Get("Готово: создан скелет, веса, Humanoid Avatar и prefab. В Studio создай библиотеку и примени набор. Для анимации отдельных частей выбери «Часть тела». Ctrl+Z отменяет создание в сцене; файлы сохраняются.");
                    var mannyLibrary = settings.unreal5 && AssetDatabase.GetAssetPath(settings.reference) == MannyReferencePath
                        ? AssetDatabase.LoadAssetAtPath<AnimationLibrary>(MannyRetargetLibraryPath) : null;
                    if (mannyLibrary != null)
                    {
                        MotionBuilder.Export(result, mannyLibrary, true);
                        if (PrefabUtility.IsAnyPrefabInstanceRoot(result))
                            PrefabUtility.ApplyPrefabInstance(result, InteractionMode.AutomatedAction);
                        CharacterWorkshop.UseImportedLibrary(result, mannyLibrary);
                        status.text = L.Get($"Готово. Копия модели привязана к Manny. В Мастерской доступны клипы ({mannyLibrary.motions.Count}).");
                    }
                    else AnimationWindow.UseCharacter(result);
                }
                catch (System.Exception error) { status.text = L.Get(error.Message); }
            }) { name="rig-build", text = "Создать скелет и привязать копию модели" }; build.AddToClassList("primary"); page.Add(build);
            page.Add(new Button(() =>
            {
                if (source == null || EditorUtility.IsPersistent(source)) { status.text = L.Get("Перетащи модель со скелетом в сцену и выбери объект с Animator."); return; }
                var animator = source.GetComponentInChildren<Animator>();
                AnimationWindow.UseCharacter(animator != null ? animator.gameObject : source);
            }) { text = "Скелет уже есть → открыть в Studio" });
            page.Add(new Button(() =>
            {
                try { status.text = L.Get("Модель и скелет экспортированы: " + CharacterFbxExport.Export(lastResult != null ? lastResult : Selection.activeGameObject) + ". Импорт в Unreal и материалы проверь отдельно."); }
                catch (System.Exception error) { status.text = L.Get(error.Message); }
            }) { text = "Экспорт модели и скелета в FBX" });
            status = new Label("Выбери корневой объект только персонажа — без пола, камеры и окружения."); status.AddToClassList("status"); page.Add(status);
            L.Apply(page);
        }
        static Slider AddSlider(VisualElement parent, string label, float min, float max, float value, System.Action<float> change)
        {
            var slider = new Slider(label, min, max) { value = value, showInputField = true }; parent.Add(slider);
            slider.RegisterValueChangedCallback(e => change(Mathf.Clamp(e.newValue, min, max)));
            return slider;
        }
    }
}
