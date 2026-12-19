# Атмосфера → визуал: состав, шейдеры и тиры качества

> Связка «состав атмосферы → картинка» без изменения снимка мира: чистый вывод в ядре
> (`AtmosphereVisuals`) + тонкий слой представления (`AtmosphereShaderBinding`).

## Что добавлено

- `src/Core/Atmosphere/Visuals/AtmosphereVisuals.cs` — детерминированный вывод
  `AtmosphereShaderLook` из `AtmosphereEnvironment`:
  - небо: зенит, горизонт, тёплый терминатор/закат;
  - дымка: цвет и плотность `1 − exp(−τ)`, видимость, затенение солнца;
  - облака: химия, цвет, покрытие, плотность, число октав, скорость дрейфа;
  - осадки: тип (кислота/вода/метан/снег/пепел), цвет, интенсивность, доля, долетающая до поверхности;
  - ореол планеты: интенсивность и плотность газа;
  - визуальный архетип: `Airless / Earthlike / Acidic / Methane / Dusty / Icy / Volcanic / GasGiant / Chlorine / MetalVapor / Radioactive / Thin`.
- `src/Core/Landing/LandingAtmosphereVisuals.cs` — адаптер из уже посчитанного
  `LandingAtmosphereLook` (без повторного запуска генератора атмосферы).
- `src/Gameplay/Visuals/AtmosphereShaderBinding.cs` — раскладка облика по юниформам
  `surface_sky.gdshader`, `seamless_planet.gdshader`, `planet_atmosphere.gdshader`.
- `tests/UnitTests/AtmosphereVisualsTests.cs` — маппинг пресетов, кислотный/метановый/пылевой/хлорный
  миры, тиры, детерминизм и согласованность адаптера.

## Куда подключено

| Представление | Что берёт из состава |
|---|---|
| `SurfaceWorldView` (небо поверхности) | дымка, терминатор, оттенок облаков, штрихи осадков |
| `SeamlessSystemView` (диск планеты и оболочка) | цвет/плотность облаков, терминатор, ореол и его сила |
| `ProceduralPlanetView` (меню/станция/интерьер) | ореол, закат/терминатор, дымка |
| `SystemFlightView` (полёт) | ореол и терминатор; свет звезды смешивается с химией, а не стирает её |

Архетип определяется по химии/облакам (а для стандартных пресетов — по самому пресету), поэтому
кислотный, метановый и пылевой мир читаются и на нестандартном составе.

## Тиры качества

`AtmosphereVisualTier` (`Low/Medium/High`) меняет только стоимость: число октав облачного шума
(1/2/3). Цвет, плотность, покрытие и осадки от тира не зависят — LowSpec видит ту же планету.

Отображение качества: `AtmosphereVisuals.TierFromAtmosphereQuality(0…3)`
(0–1 → Low, 2 → Medium, 3+ → High). Меню/станция используют качество шейдера планеты
(`ProceduralPlanetView.TierForQuality`), полёт — `FlightQuality.LowSpecShaders`,
бесшовная сцена — `SeamlessRenderSettings.AtmosphereQuality`.

## Детерминизм и golden

Всё перечисленное — presentation/read-only: симуляция, `SimulationSnapshot`, digest v9 и
golden `darkspace-snapshot-v9` (`7dcd9848…`) не затрагиваются. Генератор атмосферы уже
детерминирован от `(worldSeed, planetSeed, type, biome)`; новых сидов и случайности нет.

## Проверки

- `dotnet build DarkSpace.sln` — 0 ошибок / 0 предупреждений.
- `dotnet test tests/UnitTests/UnitTests.csproj` — 8567 тестов (включая golden).
- `dotnet test tests/IntegrationTests/IntegrationTests.csproj` — 51 тест.
- Headless: главное меню, `SeamlessSystemView.tscn`; шейдеры дополнительно скомпилированы
  в реальном GL/ANGLE-контексте (временный скрипт проверки удалён).