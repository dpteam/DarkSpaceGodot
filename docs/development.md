# Разработка и сборка Dark Space

> Практическое руководство для разработчика: требования, запуск, тесты, CI, серверы и вклад. Архитектура и поток данных — в [`architecture.md`](architecture.md), скрипты — в [`../tools/README.md`](../tools/README.md), серверы — в [`../servers/README.md`](../servers/README.md).

## Требования

- **Godot 4.7.1 stable .NET / Mono** — обязательно `.NET`-сборка (в имени файла есть `mono`), обычная не подойдёт. На 4.7.1 также работает порт для Anbernic H700 / PortMaster.
- **.NET 8 SDK** — для сборки C#-проекта и тестов. Более новый SDK (например, .NET 9) тоже соберёт `net8.0` при наличии рантайма или roll-forward.
- ОС: Windows (основная среда разработки и готовые `.cmd`-скрипты); ядро и серверы собираются и на Linux/macOS.

### Путь к Godot для скриптов

Скрипты `tools\*.cmd` ищут исполняемый файл Godot по порядку:

1. `tools/godot-path.txt` — локальный файл (в git не попадает);
2. переменная окружения `DARKSPACE_GODOT`;
3. `godot.exe` в `PATH`.

```bat
copy tools\godot-path.txt.example tools\godot-path.txt
rem откройте godot-path.txt и впишите полный путь к Godot_..._mono_win64.exe
```

## Клонирование и сборка

```bash
git clone https://github.com/dpteam/DarkSpaceGodot.git
cd DarkSpaceGodot
dotnet build DarkSpace.sln
```

### Запуск

1. Открой **Godot 4.7.1 stable (.NET)** → `Project → Open` → выбери `project.godot` в корне репозитория.
2. Дождись сборки C# (Godot вызовет `dotnet build` автоматически) и нажми **F5**.

Или из командной строки:

```bash
# Открыть редактор
godot --path . -e

# Запустить игру
godot --path .
```

Готовые скрипты (Windows):

| Скрипт | Что делает |
|---|---|
| `tools\run-game.cmd` | Запускает игру с `--rendering-method gl_compatibility`. |
| `tools\open-editor.cmd` | Открывает редактор с compatibility-рендером. |
| `tools\build-and-test.cmd` | `dotnet build DarkSpace.sln` + unit- и integration-тесты (headless-friendly). |
| `tools\build-artifacts.cmd` | Локальная сборка релизных Windows-архивов (клиент + серверы) в `artifacts\` — зеркало `Release Build`, папка в `.gitignore`. |
| `tools\run-servers.cmd` | Собирает при необходимости и запускает серверы (`--mode all`). |

Любые дополнительные аргументы пробрасываются в Godot: `tools\run-game.cmd --headless --quit-after 120`.

> **Если работаешь по RDP:** редактор/игра могут падать при рендере Forward+ (Vulkan) — это проблема окружения (RDP + драйвер NVIDIA, `nvcuda64.dll`), а не проекта. Запускай с `--rendering-method gl_compatibility` (OpenGL → ANGLE → Direct3D 11) через `tools/run-game.cmd` / `tools/open-editor.cmd`. Целевой рендер игры — **Forward+**, Compatibility используется только как обход. Подробности — `MEMORY.md` → «Известные проблемы» (ENV-001).

## Тесты и проверки

```bash
dotnet test tests/UnitTests/UnitTests.csproj
dotnet test tests/IntegrationTests/IntegrationTests.csproj
```

Текущий срез: **5268 unit + 44 integration** тестов (xUnit), сборка без предупреждений; golden-регрессия `darkspace-snapshot-v9` (`7dcd9848…`, см. [`simulation-replay.md`](simulation-replay.md)). Перед коммитом также полезно прогнать `git diff --check`.

## Серверы для мультиплеера

`servers/DarkSpace.Servers` — отдельный кроссплатформенный консольный процесс .NET 8: HTTP-мастер комнат и TCP-relay в одном процессе (`--mode all`).

```powershell
# Локально: мастер (HTTP 27500) + relay (TCP 27501)
tools\run-servers.cmd

# Напрямую
dotnet run --project servers/DarkSpace.Servers -c Release

# С публичным хостом
tools\run-servers.cmd --public-host play.example.com --verbose
```

| Назначение | Порт | Кто слушает |
|---|---:|---|
| Мастер (HTTP REST + `/healthz`) | **27500** | процесс серверов (`all`/`master`) |
| Relay (TCP-туннель JSON-кадров) | **27501** | процесс серверов (`all`/`relay`) |
| Прямой хост игры (`directPort`) | **27502** | игра-хост (не серверы) |

- Публичный сервер проекта: `http://play.dartpower.xyz:27500` (мастер + relay, `servers/restart-server.ps1` поднимает его в фоне с `--public-host play.dartpower.xyz`).
- Брандмауэр Windows: `servers\allow-firewall-ports.cmd` / `servers\remove-firewall-ports.cmd` (правило для TCP 27500–27502).
- В `--mode all` relay проверяет `relayToken` по общему реестру комнат; `--mode relay` доверяет регистрации (см. [`../servers/README.md`](../servers/README.md)).
- Проверка: `curl.exe http://127.0.0.1:27500/healthz`, `dotnet run --project servers/DarkSpace.Servers -c Release -- --selftest`, `powershell -File servers\test-servers.ps1`.
- VPS/systemd, HTTPS reverse proxy, REST API и лимиты — [`../servers/README.md`](../servers/README.md), [`multiplayer-servers.md`](multiplayer-servers.md).

## GitHub Actions

| Workflow | Когда запускается | Что делает |
|---|---|---|
| [`CI`](../.github/workflows/ci.yml) | push и pull request в `main`, вручную | Release-сборка solution, unit- и integration-тесты с TRX-отчётами, replay-регрессия на Windows, Godot 4.7.1 .NET headless import и smoke главной сцены; артефакты `darkspace-build-<sha>`, `test-reports-<sha>`, `replay-windows-<sha>`, `godot-logs-<sha>` (хранятся 14 дней) |
| [`Release Build`](../.github/workflows/release.yml) | push в `main`, теги `v*`, вручную | Экспорт Windows x64 через Godot 4.7.1 .NET и export templates, упаковка `DarkSpace-client-windows-x64.zip` + `DarkSpace-servers-win-x64.zip`, обновление **pre-release** `nightly` (или релиза тега) с прямыми ссылками на ассеты, удаление устаревших `DarkSpace-*.zip` из релиза и перенос тега `nightly` на собранный коммит, раздельные артефакты `darkspace-client-windows-x64-<sha>` / `darkspace-servers-win-x64-<sha>`, стабильные артефакты для nightly.link (`DarkSpace-client-windows-x64`, `DarkSpace-servers-win-x64`) |

Артефакты доступны во вкладке **Actions → нужный workflow run → Artifacts**. `darkspace-build-<sha>` содержит сборки C# и метаданные; готовый к запуску EXE — в релизе `nightly` (архив `client`) или в артефакте `darkspace-client-windows-x64-<sha>`; серверы — `DarkSpace-servers-win-x64.zip` / `darkspace-servers-win-x64-<sha>`.

## Релизы и версии

- Версия хранится в едином источнике [`../src/Core/Versioning/GameVersion.cs`](../src/Core/Versioning/GameVersion.cs) и синхронизируется с `project.godot` и «Что нового».
- Схема — SemVer 2.0.0; релизные теги — `vX.Y.Z`, предрелизы — `-alpha.N`/`-beta.N`/`-rc.N`.
- Каждый push в `main` обновляет pre-release `nightly` (тег `nightly` переезжает на новый коммит, лишние старые ассеты удаляются); теги `v*` создают отдельный релиз, а `-alpha`/`-beta`/`-rc` помечаются как pre-release.
- Локальная сборка тех же архивов без GitHub Actions: `tools\build-artifacts.cmd` (или `powershell -NoProfile -ExecutionPolicy Bypass -File tools\package-build.ps1`); результат — ровно два архива `artifacts\DarkSpace-client-windows-x64.zip` и `artifacts\DarkSpace-servers-win-x64.zip` (как в GitHub-релизе), `SHA256SUMS.txt`, `build-info.txt`. Версионированные копии `*-<version>.zip` — только с `-VersionedCopies`. Папка `artifacts/` в `.gitignore`. Если export templates ещё не установлены, скрипт через `tools/fetch-godot-templates.py` докачивает только Windows x86_64 release-шаблон (~36 МБ); `-DownloadTemplates` — запасной полный архив (~1.2 ГБ).
- Снимок (`darkspace-snapshot-v9`), сейв (`v2`) и сетевой протокол версионируются независимо.
- Полная политика и чек-лист релиза — [`versioning.md`](versioning.md).

## Вклад

- В репозитории одна ветка — **`main`**; работаем небольшими логическими коммитами по **Conventional Commits** (`feat:`, `fix:`, `docs:`, ...).
- Перед коммитом: `dotnet build DarkSpace.sln` без предупреждений, `dotnet test` зелёный, `git diff --check` чистый.
- В итогах изменений указываем, **что** сделано, **зачем** и **как проверено**.
- Стиль кода, архитектурные принципы, запреты и Definition of Done — в [`../AGENT.md`](../AGENT.md).
- Баги и предложения — [GitHub Issues](https://github.com/dpteam/DarkSpaceGodot/issues).
- Проектные OpenCode skills лежат в `.opencode/skills/` и подхватываются без установки внешних серверов: `darkspace-godot` (сцены, cockpit/HUD, процедурные визуалы, безопасный запуск по RDP) и `darkspace-replay` (детерминизм, physics-first, replay и проверки снапшотов).
