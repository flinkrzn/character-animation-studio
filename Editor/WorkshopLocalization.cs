using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace EasyCharacterAnimation
{
    internal sealed class WorkshopDropdown : DropdownField
    {
        public WorkshopDropdown(List<string> choices, int index) : this(null, choices, index) {}

        public WorkshopDropdown(string label, List<string> choices, int index, bool translateChoices = true, bool firstChoiceOnly = false)
            : base(WorkshopLocalization.Get(label), choices, index)
        {
            if (!translateChoices) return;
            Func<string, string> display = firstChoiceOnly
                ? value => choices.Count > 0 && value == choices[0] ? WorkshopLocalization.Get(value) : value
                : WorkshopLocalization.Get;
            formatSelectedValueCallback = display;
            formatListItemCallback = display;
        }
    }

    internal static class WorkshopLocalization
    {
        const string Preference = "ECA.Workshop.Language";
        const string TablePath = "Packages/com.vibecode.easy-character-animation/Editor/Localization/";
        static readonly (string Code, string Name)[] Languages =
        {
            ("ru", "Русский"), ("en-US", "English (US)"), ("en-GB", "English (UK)"),
            ("zh-Hans", "简体中文"), ("ja", "日本語"), ("ky", "Кыргызча"),
            ("kk", "Қазақша"), ("nl", "Nederlands")
        };
        static readonly Regex Placeholder = new Regex(@"\{(\d+)\}");
        static readonly Dictionary<string, Catalog> Catalogs = new Dictionary<string, Catalog>();
        static string language = ReadLanguage();

        [Serializable] sealed class Table
        {
            public Entry[] entries;
        }

        [Serializable] sealed class Entry
        {
            public string source;
            public string value;
        }

        sealed class Catalog
        {
            public readonly Dictionary<string, string> text = new Dictionary<string, string>(StringComparer.Ordinal);
            public readonly Dictionary<char, List<Template>> formats = new Dictionary<char, List<Template>>();
        }

        sealed class Template
        {
            public readonly string[] separators;
            readonly string value;

            public Template(string source, string translation)
            {
                separators = Regex.Split(source, @"\{\d+\}");
                value = translation;
            }

            public string Match(string text)
            {
                var prefix = separators[0];
                var suffix = separators[separators.Length - 1];
                int end = text.Length - suffix.Length;
                if (end < prefix.Length || !text.StartsWith(prefix, StringComparison.Ordinal)
                    || !text.EndsWith(suffix, StringComparison.Ordinal)) return null;

                int start = prefix.Length;
                var args = new object[separators.Length - 1];
                for (int i = 0; i < args.Length; i++)
                {
                    var next = separators[i + 1];
                    int stop = i == args.Length - 1 ? end : text.IndexOf(next, start, end - start, StringComparison.Ordinal);
                    if (stop < 0) return null;
                    args[i] = text.Substring(start, stop - start);
                    start = stop + next.Length;
                }
                return string.Format(CultureInfo.CurrentCulture, value, args);
            }
        }

        static string ReadLanguage()
        {
            var saved = EditorPrefs.GetString(Preference, "ru");
            return Languages.Any(item => item.Code == saved) ? saved : "ru";
        }

        internal static void AddLanguageMenu(ToolbarMenu appearance)
        {
            appearance.menu.AppendSeparator();
            var category = Get("Язык");
            foreach (var item in Languages)
            {
                var code = item.Code;
                appearance.menu.AppendAction(category + "/" + item.Name, _ => SetLanguage(code),
                    _ => language == code ? DropdownMenuAction.Status.Checked : DropdownMenuAction.Status.Normal);
            }
        }

        static void SetLanguage(string code)
        {
            if (language == code) return;
            language = code;
            EditorPrefs.SetString(Preference, code);
            foreach (var window in Resources.FindObjectsOfTypeAll<CharacterWorkshop>()) window.CreateGUI();
            foreach (var window in Resources.FindObjectsOfTypeAll<AnimationWindow>()) window.CreateGUI();
            foreach (var window in Resources.FindObjectsOfTypeAll<RiggingWindow>()) window.CreateGUI();
            foreach (var window in Resources.FindObjectsOfTypeAll<ExternalAnimationWindow>()) window.CreateGUI();
        }

        static Catalog Load(string code)
        {
            if (Catalogs.TryGetValue(code, out var catalog)) return catalog;
            var asset = AssetDatabase.LoadAssetAtPath<TextAsset>(TablePath + code + ".json");
            catalog = new Catalog();
            if (asset == null) return catalog;

            var table = JsonUtility.FromJson<Table>(asset.text);
            foreach (var entry in table.entries.OrderByDescending(row => row.source.Length))
            {
                catalog.text[entry.source] = entry.value;
                var slots = Placeholder.Matches(entry.source);
                if (slots.Count == 0 || entry.source.Length == 0 || !entry.source.Any(IsRussian)) continue;

                var template = new Template(entry.source, entry.value);
                if (template.separators.Skip(1).Take(slots.Count - 1).Any(string.IsNullOrEmpty)) continue;
                char first = slots[0].Index == 0 ? '\0' : entry.source[0];
                if (!catalog.formats.TryGetValue(first, out var formats))
                    catalog.formats[first] = formats = new List<Template>();
                formats.Add(template);
            }
            Catalogs[code] = catalog;
            return catalog;
        }

        internal static string Get(string text)
        {
            if (language == "ru" || string.IsNullOrEmpty(text)) return text;
            var catalog = Load(language);
            if (catalog.text.TryGetValue(text, out var exact)) return exact;
            bool hasRussian = text.Any(IsRussian);
            var formatted = hasRussian ? MatchFormat(catalog, text, text[0]) ?? MatchFormat(catalog, text, '\0') : null;
            if (formatted != null || language == "en-US") return formatted ?? text;
            var english = Load("en-US");
            if (english.text.TryGetValue(text, out var fallback)) return fallback;
            if (!hasRussian) return text;
            return MatchFormat(english, text, text[0]) ?? MatchFormat(english, text, '\0') ?? text;
        }

        static bool IsRussian(char c) => c >= 'А' && c <= 'я' || c == 'ё' || c == 'Ё';

        internal static string Format(string source, params object[] args) =>
            string.Format(CultureInfo.CurrentCulture, Get(source), args);

        static string MatchFormat(Catalog catalog, string text, char first)
        {
            if (!catalog.formats.TryGetValue(first, out var formats)) return null;
            foreach (var template in formats)
            {
                var match = template.Match(text);
                if (match != null) return match;
            }
            return null;
        }

        internal static void Apply(VisualElement root)
        {
            if (root == null || language == "ru") return;
            root.tooltip = Get(root.tooltip);
            switch (root)
            {
                case DropdownField _:
                    return;
                case ObjectField field:
                    field.label = Get(field.label);
                    return;
                case TextField _:
                    return;
                case Toggle toggle:
                    toggle.label = Get(toggle.label);
                    toggle.text = Get(toggle.text);
                    return;
                case ToolbarMenu menu:
                    menu.text = Get(menu.text);
                    return;
                case HelpBox help:
                    help.text = Get(help.text);
                    return;
                case Foldout foldout:
                    foldout.text = Get(foldout.text);
                    foreach (var child in foldout.Children()) Apply(child);
                    return;
                case Button button:
                    button.text = Get(button.text);
                    break;
                case TextElement text:
                    if (!text.ClassListContains("eca-literal-text"))
                        ((INotifyValueChanged<string>)text).SetValueWithoutNotify(Get(text.text));
                    break;
            }
            foreach (var child in root.hierarchy.Children()) Apply(child);
        }
    }
}
