# Quick start / Быстрый старт

Screenshots show the real plugin in English (US) with a procedural demonstration character. Russian menu names below refer to the equivalent tools in the Russian interface. Change the language using the workshop's Interface menu.

## 1. Install and open / Установка

Install the Git URL from the README, or use Package Manager's **Install package from disk** with package.json. Open **Tools → Easy Character Animation → Открыть**.

![Main workshop](images/workshop.png)

Выбери свою модель в мастерской. Встроенный шарнирный демо-персонаж позволяет попробовать базовую работу с движениями; это не полноценный production-меш.

## 2. Prepare a rig / Скелет

Validate the Humanoid Avatar of a rigged model. For an unrigged humanoid, create a skeleton and fit joints in T- or A-pose.

![Skeleton fitting](images/skeleton-fitting.png)

В **Подгонке скелета** используй режим неподвижного тела для изменения исходных суставов. Ctrl + клик добавляет кости к выделению. Отключи зеркало для независимой правки сторон. Примени или отмени подгонку до запуска анимации. Проверь веса плеч, таза и коленей на копии модели.

## 3. Add motion / Импорт

Open **Библиотека клипов → Импорт папки / клипов…**, choose a Project folder and scan it. Humanoid clips require a valid Humanoid Avatar; Generic clips need matching bone paths. Legacy clips are not supported. Remove clip events if their external scripts are absent.

## 4. Refine / Правка

![Timeline](images/timeline.png)

Scrub or play a clip, select a body region and adjust bones. Use IK for hands and feet. Auto-key records edits after a drag when enabled.

Меню **⋯** дорожки удаляет ключи выбранной части; общее меню — всех частей. Просмотр не сохраняет результат автоматически: сохрани Take или клип.

## 5. Save / Сохранение

Save a new action for an independent variant or explicitly replace an existing action. FBX clips are edited through separate .anim assets. Save generated assets and the scene. Temporary Play Mode changes are not automatically permanent.

Для предметов настрой сокет, хват и IK-цели. Live-профили позволяют повторно использовать поправки, но каждый клип нужно визуально проверить.

## Troubleshooting

| Symptom | Check |
| --- | --- |
| Humanoid clip cannot play | Avatar validity and Humanoid importer |
| Generic clip has no effect | Matching object paths and reference pose |
| Body collapses after fitting | Finish/cancel fitting; check bind pose, scale, Avatar and weights |
| Runtime keys do not trigger | Input System/Both and component bindings |
| Styles or translations missing | Install as UPM with the original package identifier |
| Manny shortcut has no assets | Supply your own reference; it is not bundled |

[Detailed Russian manual](Manual.ru.md) · [Validation](Validation.md) · [Main page](../README.md)
