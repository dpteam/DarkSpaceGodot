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
| `tools\build-artifacts.cmd` | Локальная сборка релизных Windows-архивов (клиент + серверы) в `artifacts\` — зеркало `Release Build`, папка в `.gitignore`. Упаковка — через `tools/package-archive.ps1` (плоский корень, проверка на вложенные `.zip`/`dist`/`servers`). |
| `tools\package-archive.ps1` | Общий упаковщик/валидатор релизных архивов: `New-DarkSpaceArchive` (плоский корень, `/`-разделители, отказ при остатках в staging) и `Test-DarkSpaceArchive` (нет вложенных архивов, есть обязательные файлы). Используется `package-build.ps1` и шагом «Package zips» в `release.yml`. |
| `tools\run-servers.cmd` | Собирает при необходимости и запускает серверы (`--mode all`). |

Любые дополнительные аргументы пробрасываются в Godot: `tools\run-game.cmd --headless --quit-after 120`.

> **Если работаешь по RDP:** редактор/игра могут падать при рендере Forward+ (Vulkan) — это проблема окружения (RDP + драйвер NVIDIA, `nvcuda64.dll`), а не проекта. Запускай с `--rendering-method gl_compatibility` (OpenGL → ANGLE → Direct3D 11) через `tools/run-game.cmd` / `tools/open-editor.cmd`. Целевой рендер игры — **Forward+**, Compatibility используется только как обход. Подробности — `MEMORY.md` → «Известные проблемы» (ENV-001).

## Тесты и проверки

```bash
dotnet test tests/UnitTests/UnitTests.csproj
dotnet test tests/IntegrationTests/IntegrationTests.csproj
```

Текущий срез: **5939 unit + 44 integration** тестов (xUnit), сборка без предупреждений; golden-регрессия `darkspace-snapshot-v9` (`7dcd9848…`, см. [`simulation-replay.md`](simulation-replay.md)). Перед коммитом также полезно прогнать `git diff --check`.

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
| [`CI`](../.github/workflows/ci.yml) | push и pull request в `main`, вручную | Release-сборка solution, unit- и integration-тесты с TRX-отчётами, replay-регрессия на Windows, Godot 4.7.1 .NET headless import и smoke главной сцены; артефакты только с отчётами: `test-reports-<sha>`, `replay-windows-<sha>`, `godot-logs-<sha>` (хранятся 14 дней). Готовые к запуску архивы собирает только `Release Build`, чтобы коммит не билдился дважды ради одних и тех же артефактов |
| [`Release Build`](../.github/workflows/release.yml) | push в `main`, теги `v*`, ежедневный cron (страховка от устаревшего `nightly`), вручную | Три задания: `plan` (тег, тип релиза, пропуск лишних сборок), `windows-export` (экспорт Windows x64 через Godot 4.7.1 .NET и export templates, упаковка `DarkSpace-client-windows-x64.zip` + `DarkSpace-servers-win-x64.zip`, `SHA256SUMS.txt`, `build-info.txt`; артефакты `DarkSpace-client-windows-x64` + `DarkSpace-servers-win-x64` для nightly.link), `publish` (`contents: write`: создание/обновление релиза, загрузка всех ассетов одним вызовом, удаление устаревших `DarkSpace-*.zip`/`darkspace-*.zip`, перенос тега `nightly` на собранный коммит). `-alpha`/`-beta`/`-rc` и `nightly` — pre-release, `vX.Y.Z` — стабильный релиз |

`publish` начинается с `actions/checkout@v4` (`fetch-depth: 0`, `persist-credentials: false`): `gh release view/create/edit/upload/delete-asset` определяют репозиторий через git-remote, и без `.git` задание падало с `failed to run git: fatal: not a git repository`. Дополнительно в шаге публикации задан `GH_REPO`, поэтому `gh` не зависит от git вовсе; права остаются минимальными (`contents: write` только у этого задания). Перед загрузкой `publish` проверяет `SHA256SUMS.txt` и структуру архивов: клиентский архив обязан содержать `DarkSpace.exe` в корне и не содержать вложенных `.zip`, `dist/`, `servers/` (иначе сборка падает, а не публикует «zip в zip»), серверный — оставаться отдельным.

Артефакты доступны во вкладке **Actions → нужный workflow run → Artifacts**: `DarkSpace-client-windows-x64` (клиентский архив + `SHA256SUMS.txt` + `build-info.txt`) и `DarkSpace-servers-win-x64`. Готовый к запуску EXE — в релизе (`nightly` или теге `vX.Y.Z`): `releases/download/<tag>/DarkSpace-client-windows-x64.zip` и `DarkSpace-servers-win-x64.zip`.

Сами архивы всегда плоские: в корне клиентского лежат `DarkSpace.exe`, `DarkSpace.pck`, `data_DarkSpace_windows_x86_64/`, `README.txt`; в корне серверного — `DarkSpace.Servers.exe`, `DarkSpace.Servers.xml`, `README.md`. Вложенных `.zip`, папок `dist/`, `servers/`, `build/` внутри быть не может: упаковщик `tools/package-archive.ps1` (его используют и CI, и локальная сборка) падает, если в staging-каталоге остался предыдущий архив или чужая ветка сборки. Отдельно учтите: GitHub сам упаковывает артефакт в zip, поэтому скачанный из вкладки Actions `DarkSpace-client-windows-x64.zip` — это контейнер, внутри которого лежит `DarkSpace-client-windows-x64.zip` (уже с файлами игры) плюс контрольные суммы; в релизе архив один.

## Релизы и версии

- Версия хранится в едином источнике [`../src/Core/Versioning/GameVersion.cs`](../src/Core/Versioning/GameVersion.cs) и синхронизируется с `project.godot` и «Что нового».
- Схема — SemVer 2.0.0; релизные теги — `vX.Y.Z`, предрелизы — `-alpha.N`/`-beta.N`/`-rc.N`.
- Каждый push в `main` обновляет pre-release `nightly`: тег `nightly` переезжает на собранный коммит только после успешной загрузки и проверки ассетов, устаревшие ассеты удаляются, а сборка коммита, который уже не является вершиной `main`, не публикуется. Теги `v*` создают отдельный релиз: `vX.Y.Z` — стабильный, `-alpha`/`-beta`/`-rc` — pre-release.
- Локальная сборка тех же архивов без GitHub Actions: `tools\build-artifacts.cmd` (или `powershell -NoProfile -ExecutionPolicy Bypass -File tools\package-build.ps1`); результат — ровно два архива `artifacts\DarkSpace-client-windows-x64.zip` и `artifacts\DarkSpace-servers-win-x64.zip` (как в GitHub-релизе), `SHA256SUMS.txt`, `build-info.txt`. Версионированные копии `*-<version>.zip` — только с `-VersionedCopies`. Папка `artifacts/` в `.gitignore`. Если export templates ещё не установлены, скрипт через `tools/fetch-godot-templates.py` докачивает только Windows x86_64 release-шаблон (~36 МБ); `-DownloadTemplates` — запасной полный архив (~1.2 ГБ). Staging-каталоги (`build\windows`, `build\servers`) очищаются перед сборкой, а упаковка идёт через `tools/package-archive.ps1`: плоский корень архива, разделители `/`, обязательные файлы проверяются, наличие любого `.zip`/`dist`/`servers` в staging — ошибка сборки, а не «zip в zip» в релизе.
- Снимок (`darkspace-snapshot-v9`), сейв (`v2`) и сетевой протокол версионируются независимо.
- Полная политика и чек-лист релиза — [`versioning.md`](versioning.md).

## Вклад

- В репозитории одна ветка — **`main`**; работаем небольшими логическими коммитами по **Conventional Commits** (`feat:`, `fix:`, `docs:`, ...).
- Перед коммитом: `dotnet build DarkSpace.sln` без предупреждений, `dotnet test` зелёный, `git diff --check` чистый.
- В итогах изменений указываем, **что** сделано, **зачем** и **как проверено**.
- Стиль кода, архитектурные принципы, запреты и Definition of Done — в [`../AGENT.md`](../AGENT.md).
- Баги и предложения — [GitHub Issues](https://github.com/dpteam/DarkSpaceGodot/issues).
- Проектные OpenCode skills лежат в `.opencode/skills/` и подхватываются без установки внешних серверов: `darkspace-godot` (сцены, cockpit/HUD, процедурные визуалы, безопасный запуск по RDP) и `darkspace-replay` (детерминизм, physics-first, replay и проверки снапшотов).
