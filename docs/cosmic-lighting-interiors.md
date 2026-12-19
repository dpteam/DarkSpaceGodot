# Dark Space — космическое освещение: интерьеры и локальные источники (Phase 2)

**Дата:** 2026-12-19
**Статус:** presentation-only расширение Phase 1: та же модель `src/Core/Lighting/**` теперь
управляет не только орбитой/поверхностью, но и интерьерами (корабль/станция) и эмиссией лавы.
`SimulationSnapshot`, digest v9, golden `7dcd9848…`, физика, команды, сеть, сейвы и сцены не менялись.
**Основание:** `ROADMAP.md` → «Космическое освещение» (единая модель для орбиты, атмосферы,
поверхности и интерьеров), «Освещение поверхности по типу планеты» (лава); `AGENT.md` §3.2, §4.1;
`docs/cosmic-lighting-phase0.md` §8, `docs/cosmic-lighting-render.md` §6.

---

## 1. Что добавлено

| Слой | Файл | Что делает |
|---|---|---|
| Чистое ядро | `src/Core/Lighting/InteriorLightingPlan.cs` (**новый**) | `InteriorLightKind`, `InteriorLightSource`, `InteriorLightingPlan.From(RenderPlanetLighting, budget, docked)` — окно/ambient/tint/масштаб ламп по светилу, затмению, фазе, доку и тиру |
| Чистое ядро | `src/Core/Lighting/RenderLightPlan.cs` | `EmissiveNightScale(dayFactor01)` — ночью лава/эмиссия читается сильнее (×1.15), днём слабее (×0.85) |
| Представление | `src/Gameplay/Ship/ShipInteriorView.cs` | `ApplyInteriorLighting(plan)`: ambient кокпита/отсеков, свет из иллюминатора (Medium+), масштаб ламп по типу; `LastInteriorLighting` для QA |
| Представление | `src/Gameplay/Ship/SystemFlightView.Lighting.cs` | `BuildInteriorLighting`, `UpdateShipInteriorLighting` (троттлинг), `ApplyDockedHubLighting` |
| Представление | `src/Gameplay/Ship/SystemFlightView.Interior.cs` | Применение плана при входе и в каждом кадре прогулки по кораблю |
| Представление | `src/Gameplay/Ship/SystemFlightView.cs` | План для интерьера дока сразу после `Begin` хаба |
| Представление | `src/Gameplay/Station/StationHubView.World.cs` | `ApplyCosmicInteriorLighting(plan)`: ambient зала и окно-«PlanetShine» по цвету светила/дока |
| Представление | `src/Gameplay/Landing/SurfaceWorldView.cs` | Энергия лавовых `OmniLight3D` умножается на `EmissiveNightScale(DayFactor01)` |
| Тесты | `tests/UnitTests/InteriorLightingPlanTests.cs` (**новый**) | 10 тестов интерьерной модели и ночной эмиссии |

## 2. Модель интерьера

Вход — `RenderPlanetLighting` точки снаружи (та же выборка, что у планеты/корабля) и
`LightingRenderBudget`. Выход — **относительные** величины, чтобы не переписывать авторскую палитру
отсеков:

- `starlight = visibility · clamp(rel^0.25, 0, 1.5)` — сжатый «дневной» фактор (1 на 1 AU у G);
- `WindowEnergy = clamp(0.12 + 1.55·starlight, 0.12, 2.40)`, в доке `+0.45` и цвет подмешивается к
  тёплому станционному;
- `WindowColor` — цвет звезды, у терминатора с атмосферой смешан с закатным оттенком;
- `WindowGlow01 = clamp(0.18 + 0.82·starlight, 0.12, 1)` — яркость диска светила за окном;
- `AmbientTint/AmbientTintWeight01` (0.08…0.40) и `AmbientScale01` (0.62…1.20) — подмешивание
  цвета и лёгкая модуляция авторского ambient;
- лампы: `CabinScale01` (ночью до ×1.16), `ConsoleScale01`, `EmissiveScale01`, `AirlockScale01`
  (в доке ×1.15), `ScaleFor(kind)`;
- `WindowLightEnabled` — отдельный `OmniLight3D` из иллюминатора только на Medium+;
- `UpdatePeriodFrames` — 1 (High/Ultra) или 2 (LowSpec/PowerSaving).

## 3. Тиры

| Тир | Окно-источник | Сумерки за окном | Обновление интерьера | Ambient tint |
|---|---|---|---|---|
| Low (LowSpec) | нет (только ambient) | ×0.75 (широкий терминатор) | через кадр | ×0.75 |
| Medium | да | полный | каждый кадр | полный |
| High | да | полный | каждый кадр | полный |
| Ultra | да | полный | каждый кадр | полный |

Интерьер дока дополнительно получает тёплый свет станции (тот же `WindowEnergy`/`AirlockScale`).
Лава на поверхности: `EmissiveNightScale` — ×0.85 днём, ×1.15 ночью.

## 4. Бесшовность

- Корабль, кабина, отсеки и станция остаются объектами **одной сцены**: нет новых сцен,
  загрузочных экранов, шторок или телепортов; интерьер — узел в дереве полёта, как и раньше.
- Освещение интерьера считается из **тех же** `StarLightSource`/`ReflectedLightSource`, что орбита:
  смена звезды/системы (`SystemTravel`) и пересборка контекста не требуют отдельного кода интерьера.
- Троттлинг (`InteriorLightingRefreshSeconds = 0.35 c`, период 1–2 кадра) не влияет на симуляцию:
  позиции/физика/снимки идут своим тиком; план — только презентация.
- Детерминизм: модель — чистая математика от снимка/модели системы (без ГПСЧ, дат, `Guid`,
  `GetHashCode`), поэтому одинакова на клиенте и в реплее.

## 5. Проверки

| Проверка | Результат |
|---|---|
| `dotnet build DarkSpace.sln` | 0 предупреждений / 0 ошибок |
| `dotnet test tests/UnitTests/UnitTests.csproj` | 8551 тест (10 новых), все зелёные |
| `dotnet test tests/IntegrationTests/IntegrationTests.csproj` | 51 тест, golden v9/`7dcd9848…` не изменился |
| Headless `SystemFlightView.tscn --fixed-fps 30 --quit-after 150` | exit 0; `[CosmicLighting] профиль High`; без `SHADER/SCRIPT ERROR` |
| Headless `DARKSPACE_LOW_SPEC=1` | exit 0; `профиль Low … обновления 1/2` |
| Временный QA-стенд `ZzInteriorLightingQa` (удалён, в коммит не входит) | High: окно E 1.67, tint 0.30; Low+док: окно E 2.12, tint 0.32, ambient ×1.16; ошибок нет |

## 6. Ограничения

1. Интерьер станции получает план один раз при открытии дока (смена не «живёт» сотни секунд);
   при желании — обновлять по таймеру в `Process` хаба.
2. Модель не считает многократное рассеяние/отражения внутри отсеков: ambient — авторский +
   tint/scale, лампы — индивидуальные `OmniLight3D` с масштабом, без GI.
3. `WindowEnergy` — презентационная кривая, а не люксы: `LocalLightSource`/`CosmicLightingModel`
   остаются источником физики (см. `docs/cosmic-lighting-phase0.md` §3).
4. Лава по-прежнему presentation-источники поверхности (позиции вне системы координат ядра);
   общая модель задаёт только ночной/дневной масштаб эмиссии.
5. LowSpec убирает только дополнительный источник из окна и реже обновляет юниформы; авторские
   лампы отсеков не отключаются (иначе коридоры станут нечитаемыми).
6. `MEMORY.md`/`ROADMAP.md` не менялись по условиям задачи (обновит оркестратор при мерже).

## 7. Файлы, которые не менялись

`project.godot`, `src/Core/Simulation/**`, `SnapshotDigest`, `SaveGame`, сеть/хаб-контроллеры,
`assets/shaders/**`, `ROADMAP.md`, `README.md`, `MEMORY.md`, `docs/README.md`.