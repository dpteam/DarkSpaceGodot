# Иконка DarkSpace.exe: причина, исправление, проверка

## Причина

В `export_presets.cfg` у единственного пресета `Windows Desktop` было:

```ini
application/modify_resources=false
application/icon=""
```

В Godot 4.7.2 (`EditorExportPlatformWindows::modify_template`) замена иконки и метаданных PE-ресурсов вызывается только при `application/modify_resources=true` (`_add_data` + `TemplateModifier`). При `false` экспорт просто копирует шаблонный exe, поэтому в `DarkSpace.exe` оставалась стандартная иконка Godot.

Поле `application/icon` умеет браться из `application/config/windows_native_icon`, затем из `application/config/icon` (`res://icon.svg`), но это не помогало, пока модификация ресурсов была выключена. Дополнительно документация Godot 4.7 предупреждает: если в ICO не хватает какого-либо из размеров 16/32/48/64/128/256, для него остаётся стандартная иконка Godot. Поэтому для exe используется явный ICO со всеми шестью размерами, а не только автоматическая конвертация `icon.svg` при экспорте.

## Исправление

- `icon.ico` (новый): многоразмерный PNG-сжатый ICO (16, 32, 48, 64, 128, 256; RGBA, 32 бита). Кадры отрендерены напрямую из текущего `icon.svg` («фрактальные врата») через Godot 4.7.2 `Image.load_svg_from_string` с масштабом под каждый размер, затем упакованы в контейнер ICO.
- `icon.png` (новый, опционально): растровый PNG 256×256 из того же `icon.svg` для документации и других платформ. Источник истины — `icon.svg`.
- `export_presets.cfg`: `application/modify_resources=true`, `application/icon="res://icon.ico"`. `application/console_wrapper_icon` оставлен пустым и наследует `application/icon` по фолбэку Godot. Остальные метаданные (`company_name`, `product_name`, `file_description`, версии из `project.godot`) не менялись.
- `project.godot`: добавлен только `config/windows_native_icon="res://icon.ico"` (нативная иконка окна/панели задач в Windows, подхватывается через `DisplayServer.set_native_icon()`). `config/icon="res://icon.svg"` сохранён; автозагрузки не затронуты.
- `.github/workflows/release.yml` не менялся: workflow экспортирует пресет `'Windows Desktop'` из этого же `export_presets.cfg` и не переопределяет опции иконки.

## Проверка

- `icon.ico`: 102 907 байт; заголовок ICO (`reserved=0`, `type=1`, 6 записей); размеры 16×16, 32×32, 48×48, 64×64, 128×128, 256×256; у всех записей `planes=1`, `bpp=32`, кадры — корректные PNG (8-bit RGBA, CRC и IEND проверены). Кадры побайтно совпадают с PNG, отрендеренными Godot.
- Windows API `PrivateExtractIcons` успешно извлекает из `icon.ico` иконки всех шести размеров, включая 256×256.
- Кадры извлечены из ICO и визуально проверены (контактный лист): эмблема «фрактальных врат» читается на всех размерах; на 16×16 детали упрощены, но силуэт, орбита и центр сохранены.
- Godot 4.7.2 headless (`-s` временного скрипта): `project.godot` загружается, `application/config/windows_native_icon` распознаётся как известная настройка, `export_presets.cfg` парсится `ConfigFile`, значения совпадают с ожидаемыми, оба пути `res://icon.ico` существуют; код выхода 0.
- Локальный тестовый экспорт exe **не выполнялся**: шаблоны экспорта Godot 4.7.2 .NET локально не установлены (`%APPDATA%\Godot\export_templates` пуст), а `dotnet build` намеренно не запускался из-за параллельных правок. Реальную вставку иконки в PE подтвердит CI/nightly-сборка тем же пресетом `Windows Desktop`.
