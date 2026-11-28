using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace EasyCharacterAnimation
{
    public sealed partial class CharacterWorkshop
    {
        static readonly List<string> LiveStateNames = new List<string> { "Хват", "Бег", "Прицеливание" };
        static readonly List<string> LiveCopyDestinations = new List<string> { "Во все остальные", "Хват", "Бег", "Прицеливание" };
        static readonly List<string> LiveCopyScopes = new List<string> { "Все изменённые точки", "Только выбранная точка" };
        LiveWeaponPose liveWeapon;
        Transform liveSelection, liveDrag;
        DropdownField liveTargetField;
        Vector3Field livePosition, liveRotation;
        Toggle livePreserveChildren, liveGripLock;
        LiveWeaponState liveState;

        bool LiveWeaponActive => !showStart && EditorApplication.isPlaying && tab == 10 &&
            liveWeapon != null && liveWeapon.isActiveAndEnabled && liveWeapon.Animator != null;

        [MenuItem("Tools/Easy Character Animation/Живая правка оружия")]
        static void OpenLiveWeapon()
        {
            var window = GetWindow<CharacterWorkshop>();
            window.moveBones = true;
            window.SwitchSection(10);
            window.Show();
        }

        void DrawLiveWeaponPose()
        {
            Text(content, "ЖИВАЯ ПРАВКА С ОРУЖИЕМ", "section");

            var candidates = FindObjectsByType<LiveWeaponPose>().Where(p => p.isActiveAndEnabled && p.Animator != null).ToArray();
            if (liveWeapon == null || !candidates.Any(candidate => ReferenceEquals(candidate, liveWeapon)))
            {
                liveWeapon = candidates.FirstOrDefault();
                liveSelection = null;
                if (liveWeapon != null) liveState = liveWeapon.CurrentState;
            }
            if (liveWeapon == null)
            {
                Text(content, "В запущенной сцене нет персонажа с профилем живой позы.");
                return;
            }

            if (candidates.Length > 1)
            {
                var actor = new WorkshopDropdown("Игровой персонаж", candidates.Select(p => p.name).ToList(),
                    Array.IndexOf(candidates, liveWeapon), translateChoices:false);
                content.Add(actor);
                actor.RegisterValueChangedCallback(e =>
                {
                    liveWeapon.EndPreview();
                    liveWeapon = candidates[actor.index];
                    liveSelection = null;
                    liveState = liveWeapon.CurrentState;
                    BuildTab();
                    viewport?.Frame();
                });
            }

            Text(content, liveWeapon.name);
            Text(content, "В режиме «Перемещение» тяни кисть или стрелку оси. Плечо и локоть последуют за кистью. Для правки одного сустава используй «Только выбранная кость».");
            var state = new WorkshopDropdown("Состояние анимации", LiveStateNames, (int)liveState) { name = "live-weapon-state" };
            content.Add(state);
            Button copy = null;
            var destinations = new WorkshopDropdown("В состояние", LiveCopyDestinations, 0) { name = "live-copy-destination" };
            void UpdateCopyButton()=>copy?.SetEnabled(destinations.index==0||destinations.index-1!=(int)liveState);
            state.RegisterValueChangedCallback(e =>
            {
                liveState = (LiveWeaponState)state.index;
                liveWeapon.PreviewState = liveState;
                RefreshLiveWeaponFields();
                UpdateCopyButton();
            });
            var transport = Box(content, "row");
            Button(transport, "Показать состояние", () => { liveWeapon.PreviewState = liveState; viewport?.Frame(); });
            Button(transport, "Вернуть управление игре", () => { liveWeapon.EndPreview(); BuildTab(); });

            var paused = new Toggle("Пауза анимации") { value = liveWeapon.Paused, name = "live-weapon-pause" };
            paused.RegisterValueChangedCallback(e => { liveWeapon.PreviewState = liveState; liveWeapon.Paused = e.newValue; });
            content.Add(paused);
            liveGripLock = new Toggle("Кисти следуют за оружием") { value = liveWeapon.KeepGrip, name = "live-weapon-grip" };
            liveGripLock.RegisterValueChangedCallback(e => liveWeapon.KeepGrip = e.newValue);
            content.Add(liveGripLock);

            var targets = liveWeapon.Targets;
            if (targets.Length == 0) return;
            if (liveSelection == null || !targets.Contains(liveSelection)) liveSelection = targets[0];
            liveTargetField = new WorkshopDropdown("Кость или крепление", targets.Select(t => t.name).ToList(),
                Array.IndexOf(targets, liveSelection), translateChoices:false) { name = "live-weapon-target" };
            liveTargetField.RegisterValueChangedCallback(e => PickLiveWeaponTarget(targets[liveTargetField.index]));
            content.Add(liveTargetField);
            if(liveWeapon.LeftArmGoal!=null||liveWeapon.RightArmGoal!=null)
            {
                var armTools = Box(content, "row");
                if(liveWeapon.LeftArmGoal!=null)
                    Button(armTools, "Переместить левую руку", () => SelectLiveArmTool(liveWeapon.LeftArmGoal)).name = "live-move-left-arm";
                if(liveWeapon.RightArmGoal!=null)
                    Button(armTools, "Переместить правую руку", () => SelectLiveArmTool(liveWeapon.RightArmGoal)).name = "live-move-right-arm";
            }
            if(liveWeapon.Weapon!=null)
            {
                var weaponTools = Box(content, "row");
                Button(weaponTools, "Переместить оружие", () => SelectLiveWeaponTool(true)).name = "live-move-weapon";
                Button(weaponTools, "Повернуть оружие", () => SelectLiveWeaponTool(false)).name = "live-rotate-weapon";
            }
            livePreserveChildren = new Toggle("Только выбранная кость") { name = "live-preserve-children" };
            livePreserveChildren.tooltip = "Оставляет дочерние кости на месте. Когда выключено, за выбранной костью движется вся ветка.";
            livePreserveChildren.RegisterValueChangedCallback(e =>
            {
                if (e.newValue && liveWeapon.ArmMoveTarget(liveSelection)!=null)
                {
                    liveWeapon.KeepGrip = false;
                    liveGripLock?.SetValueWithoutNotify(false);
                }
                WriteLiveWeaponOffset(livePosition.value, liveRotation.value);
            });
            content.Add(livePreserveChildren);

            livePosition = new Vector3Field("Смещение (лок.)") { name = "live-weapon-position" };
            liveRotation = new Vector3Field("Поворот (град.)") { name = "live-weapon-rotation" };
            livePosition.RegisterValueChangedCallback(e => WriteLiveWeaponOffset(e.newValue, liveRotation.value));
            liveRotation.RegisterValueChangedCallback(e => WriteLiveWeaponOffset(livePosition.value, e.newValue));
            content.Add(livePosition);
            content.Add(liveRotation);
            RefreshLiveWeaponFields();

            var reset = Box(content, "row");
            Button(reset, "Сбросить выбранное", () =>
            {
                WriteLiveWeaponOffset(Vector3.zero, Vector3.zero);
                RefreshLiveWeaponFields();
            });
            Button(reset, "Вернуть сохранённое", () => { liveWeapon.Reload(); RefreshLiveWeaponFields(); });
            var save = Button(content, "Сохранить правки", SaveLiveWeaponPose, "primary");
            save.name = "live-weapon-save";
            save.SetEnabled(liveWeapon.Profile != null);

            Text(content, "ПЕРЕНОС ПРАВОК", "section");
            content.Add(destinations);
            var scope = new WorkshopDropdown("Что перенести", LiveCopyScopes, 0) { name = "live-copy-scope" };
            content.Add(scope);
            copy = Button(content, "Копировать правки", () => CopyLiveWeaponOffsets(destinations.index, scope.index==1));
            copy.name = "live-copy-apply";
            copy.tooltip = "Совпадающие точки получат новые смещения. Остальные правки в целевом состоянии сохранятся.";
            destinations.RegisterValueChangedCallback(_ => UpdateCopyButton());
            UpdateCopyButton();
        }

        bool PickLiveWeaponTarget(Transform target)
        {
            if (!LiveWeaponActive || target == null || !liveWeapon.Targets.Contains(target)) return false;
            if(liveSelection==target) return true;
            liveSelection = target;
            liveTargetField?.SetValueWithoutNotify(target.name);
            RefreshLiveWeaponFields();
            viewport?.Invalidate();
            return true;
        }

        void RefreshLiveWeaponFields()
        {
            if (!LiveWeaponActive || liveSelection == null) return;
            var offset = liveWeapon.GetOffset(liveSelection, liveState);
            livePosition?.SetValueWithoutNotify(offset.position);
            liveRotation?.SetValueWithoutNotify(offset.angles);
            bool hasChildren = liveSelection != liveWeapon.Weapon && liveSelection.childCount != 0;
            livePreserveChildren?.SetEnabled(hasChildren);
            livePreserveChildren?.SetValueWithoutNotify(hasChildren && offset.preserveChildren);
        }

        void SelectLiveWeaponTool(bool translate)
        {
            if(!PickLiveWeaponTarget(liveWeapon.Weapon)) return;
            SetLiveTransformTool(translate);
            Message("Перетащи оружие в 3D-окне.");
        }

        void SelectLiveArmTool(Transform goal)
        {
            if (!PickLiveWeaponTarget(goal)) return;
            liveWeapon.KeepGrip = true;
            liveGripLock?.SetValueWithoutNotify(true);
            SetLiveTransformTool(true);
            Message("Потяни кисть или цветную стрелку, чтобы переместить руку.");
        }

        void SetLiveTransformTool(bool translate)
        {
            moveBones = translate;
            boneTool?.SetValueWithoutNotify(translate ? "Перемещение" : "Вращение");
            liveWeapon.PreviewState = liveState;
            viewport?.Invalidate();
        }

        void CopyLiveWeaponOffsets(int destination, bool selectedOnly)
        {
            if (!LiveWeaponActive || selectedOnly && liveSelection==null) return;
            int count = 0;
            foreach (LiveWeaponState targetState in Enum.GetValues(typeof(LiveWeaponState)))
                if (targetState!=liveState && (destination==0 || destination==(int)targetState+1))
                    count += liveWeapon.CopyOffsets(liveState, targetState, selectedOnly ? liveSelection : null);
            Message(count!=0 ? WorkshopLocalization.Format("Перенесено правок: {0}.", count) : "В выбранном состоянии нет правок для переноса.");
        }

        void WriteLiveWeaponOffset(Vector3 position, Vector3 angles)
        {
            if (!LiveWeaponActive || liveSelection == null) return;
            liveWeapon.PreviewState = liveState;
            liveWeapon.SetOffset(liveSelection, liveState, position, angles,
                liveSelection!=liveWeapon.Weapon && livePreserveChildren?.value==true);
            viewport?.Invalidate();
        }

        void BeginLiveWeaponDrag(Transform target)
        {
            if (moveBones && liveWeapon.KeepGrip && livePreserveChildren?.value != true)
                target = liveWeapon.ArmMoveTarget(target) ?? target;
            if (PickLiveWeaponTarget(target)) liveDrag = target;
        }

        void DragLiveWeaponTarget(Vector3 movement, Quaternion rotation)
        {
            if (liveDrag == null || !LiveWeaponActive) return;
            var before = liveWeapon.GetOffset(liveDrag, liveState);
            var parent = liveDrag.parent;
            var translated = parent != null ? parent.InverseTransformVector(movement) : movement;
            var turned = parent != null ? Quaternion.Inverse(parent.rotation) * rotation * parent.rotation : rotation;
            var angles = (turned * Quaternion.Euler(before.angles)).eulerAngles;
            for (int i = 0; i < 3; i++) angles[i] = Mathf.DeltaAngle(0, angles[i]);
            WriteLiveWeaponOffset(before.position + translated, angles);
            RefreshLiveWeaponFields();
        }

        void SaveLiveWeaponPose()
        {
            var profile = liveWeapon.Profile;
            if (profile == null) throw new InvalidOperationException("Профиль живой позы не назначен.");
            Undo.RecordObject(profile, "Сохранить живую позу");
            profile.offsets = liveWeapon.Snapshot();
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssetIfDirty(profile);
            Message("Правки сохранены для следующих запусков.");
        }

        void StopLiveWeaponPreview()
        {
            liveDrag = null;
            if (liveWeapon != null && EditorApplication.isPlaying) liveWeapon.EndPreview();
        }
    }
}
