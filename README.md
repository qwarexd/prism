# Prism

Мод для Among Us, добавляющий маленьких плюшек и различные QoL фичи.
Использует только **BepInEx + IL2CPP**.

## Зависимости

| Пакет | Версия | Источник |
|-------|--------|----------|
| `AmongUs.GameLibs.Steam` | 2026.9.29 | nuget.bepinex.dev |
| `BepInEx.AutoPlugin` | 1.1.0 | nuget.bepinex.dev |
| `BepInEx.IL2CPP.MSBuild` | 2.1.0-rc.1 | nuget.bepinex.dev |
| `BepInEx.Unity.IL2CPP` | 6.0.0-be.735 | nuget.bepinex.dev |
| `Lib.Harmony` | 2.4.3 | nuget.org |

## Сборка

### Требования
- .NET SDK 6.0+ (проект на net6.0)
- Установленная Among Us (Steam версия)
- BepInEx 6.0+ (bleeding edge be.735+) установленный в игру

### Настройка путей

**Вариант 1: Переменная окружения (fish shell)**
```fish
set -x AmongUsGamePath "/home/$USER/.steam/steam/steamapps/common/Among Us"
```

**Вариант 2: Directory.Build.props** (скопируйте шаблон)
```bash
cp Directory.Build.props.template Directory.Build.props
# Отредактируйте путь к игре
```

Примеры путей:
- Linux (Steam): `/home/username/.steam/steam/steamapps/common/Among Us`
- Linux (Flatpak): `/var/lib/flatpak/app/com.innersloth.AmongUs/current/active/files/share/Among Us`
- Windows: `C:\Program Files (x86)\Steam\steamapps\common\Among Us`

### Команды сборки (используйте полный путь к dotnet если он не в PATH)

```bash
# Если dotnet в ~/.dotnet или другом месте:
/home/$USER/dotnet/dotnet restore
/home/$USER/dotnet/dotnet build

# Release сборка
/home/$USER/dotnet/dotnet build -c Release

# Очистка
/home/$USER/dotnet/dotnet clean
```

## Версия и релиз

Версия задаётся в одном месте: `<Version>` в `Prism.csproj`. Из неё берутся версия DLL и версия плагина в BepInEx (через `BepInEx.AutoPlugin`).

Релиз:
1. Поменять `<Version>` в `Prism.csproj` и закоммитить.
2. Поставить тег с той же версией и запушить: `git tag v1.2.3 && git push origin v1.2.3`.

Workflow `release.yml` проверит, что тег совпадает с `<Version>`, соберёт DLL и создаст GitHub Release с `Prism.dll`. Если версии не совпадают, релиз не создаётся.

`build.yml` собирает тестовые DLL для pull request и ручного запуска, артефакт хранится 1 день.

## Тестирование на Linux

### Проблема с консолью BepInEx
На Linux BepInEx показывает только последние XX строк консоли. Этот мод решает проблему **файловым логированием**.
> очень временно решение проблемы

### Логи
Логи пишутся в: `BepInEx/logs/Prism_YYYYMMDD_HHMMSS.log`

Можно читать в реальном времени:
```bash
tail -f "BepInEx/logs/Prism_*.log"
```

Или открыть файл любым редактором.

### Запуск игры с модами

```bash
cd "/path/to/Among Us"
./Among\ Us.exe --doorstop-enable true --doorstop-target-assembly BepInEx/core/BepInEx.Preloader.dll
```

Или через Steam launch options:
```
--doorstop-enable true --doorstop-target-assembly BepInEx/core/BepInEx.Preloader.dll %command%
```

## Проверка работоспособности

После запуска игры с модом проверьте лог файл. Вы должны увидеть:

```
=== Prism v1.0.0 Loading ===
GUID: com.prism.amongus
Log file: .../BepInEx/logs/Prism_20241219_120000.log
File logging initialized: .../BepInEx/logs/Prism_20241219_120000.log
=== Prism Loaded Successfully ===
```

При появлении игроков (PlayerControl.Awake) появятся:
```
[Patch] PlayerControl.Awake() for player 0
[Patch] PlayerControl.Awake() for player 1
...
```

При смене имени игрока:
```
[Patch] Player 0 name changed to: PlayerName
```

При отправке сообщения в чат (патч ChatBubble):
```
[Patch] ChatBubble.SetRight -> forced SetLeft (own message moved to left)
```

## Реализованные патчи

### 1. Chat Bubble - свои сообщения влево
**Файл:** `Prism.cs` → `ChatBubbleSetRightPatch`

Патчит `ChatBubble.SetRight` и принудительно вызывает `SetLeft()`, заставляя собственные сообщения появляться слева (как чужие), а не справа.

### 2. PlayerControl.Awake - тест загрузки
Логирует появление каждого игрока.

### 3. PlayerControl.RpcSetName - тест смены имени
Логирует смену имени игрока.

## Архитектура мода

### Файловое логирование (решает проблему Linux)
```csharp
// В Load() подписываемся на события логгера
LoggerInstance.LogEvent += OnLogEvent;

// Пишем в файл синхронно под локом
private static void WriteToLog(string message) { ... }
```

## Следующие шаги: Добавление плюшек

1. **Создать префаб плюшки** - AssetBundle или создавать runtime через GameObject
2. **Component для плюшки** - вешается на PlayerControl, хранит тип плюшки
3. **Синхронизация через RPC** - новый RPC для отправки выбранной плюшки другим
4. **UI в лобби** - меню выбора плюшки (можно через ImGui или Unity UI)

### Полезные типы из Among Us для плюшек
- `PlayerControl` - управление игроком
- `PlayerPhysics` - физика игрока (для прикрепления плюшки)
- `Hazel.Rpc` - RPC вызовы
- `CustomOption` - настройки в лобби (Reactor API не используем, делаем вручную)

## Полезные ссылки

- [BepInEx Documentation](https://docs.bepinex.dev/)
- [BepInEx NuGet Feed](https://nuget.bepinex.dev/)
- [Harmony Documentation](https://harmony.pardeike.net/)
- [Among Us Modding Wiki](https://github.com/AmongUsModding/AmongUsModdingWiki)
- [AmongUs.GameLibs.Steam](https://nuget.bepinex.dev/packages/AmongUs.GameLibs.Steam)
