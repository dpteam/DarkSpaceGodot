# Консолидация HUD: безопасные зоны 640×480

Модель раскладки живёт в `src/Core/UI/HudLayoutModel.cs` и не зависит от Godot:
`HudRect`, `HudLayoutZones`, `HudViewportTransform`, `HudLayoutModel` и `HudLayoutRules`.
Логическая сетка — 640×480 (PS1); на других разрешениях используется letterbox-преобразование
`min(viewport / 640×480)` с центрированием.

## Зоны полёта (не пересекаются)

| Зона | X | Y | Ш | В | Назначение |
|---|---:|---:|---:|---:|---|
| `TopBar` | 0 | 0 | 640 | 26 | строка смены `RunHudOverlay` |
| `LeftStatus` | 8 | 30 | 172 | 52 | статус полёта `ShipHud`/`Status` |
| `TopToast` | 184 | 30 | 272 | 46 | тост достижения |
| `RightTarget` | 460 | 30 | 172 | 54 | строка цели/сообщения |
| `LeftWanted` | 8 | 86 | 214 | 26 | индикатор розыска |
| `LeftCompass` | 8 | 116 | 280 | 38 | компас цели контракта |
| `LeftSystems` | 8 | 158 | 280 | 88 | режим/топливо/автонавигация/«Каскадёр» |
| `LeftOnboarding` | 8 | 250 | 280 | 46 | компактная карточка «Что дальше?» |
| `RightTracker` | 326 | 86 | 306 | 80 | трекер контракта |
| `RightFeed` | 326 | 170 | 306 | 126 | лента уведомлений смены |
| `BottomCenterPrompt` | 96 | 300 | 448 | 34 | один главный контекстный промпт (ведение / навигация / помощь) |
| `BottomLeftChat` | 8 | 338 | 196 | 36 | компактный чат и строка экипажа |
| `BottomCenterSubtitles` | 208 | 338 | 288 | 36 | субтитры TTS |
| `BottomRightInfo` | 500 | 338 | 132 | 36 | строка событий неба |
| `Dashboard` | 0 | 376 | 640 | 104 | приборная панель `ShipHud` |
| `FlightMarkerField` | 24 | 86 | 592 | 210 | безопасное поле пространственных маркеров/пингов |

## Приоритет и подавление

`HudLayoutRules.ResolvePromptOwner(context, stack)` выбирает единственного владельца зоны
`BottomCenterPrompt`:

1. модалка или развёрнутый чат (`OverlayStackModel.HasModal` / `BlocksBackgroundHud`) → `None`;
2. посадка → `Landing` (подсказка посадочного баннера);
3. поверхность → `Surface`;
4. хаб станции → `Station`;
5. строка шага «СДВГ» → `Guidance`;
6. навигация с карты → `Navigation`;
7. иначе → `Help`.

`ShowOnboardingCard` скрывает карточку онбординга, когда зоной уже владеют `Guidance` или
`Navigation` (не дублируем «следующий шаг»), а также при посадке/модалке. `ShowSubtitles`
и `ShowChatCompact` используют тот же стек: субтитры и тост достижения не рисуются при
заблокированном фоне, компактный чат — при открытой модалке.

`SystemFlightView.SyncHudPrimaryPrompt` применяет эти правила раз в кадр: скрывает `Status`,
`TargetInfo`, `Help` при модалке/развёрнутом чате, отдаёт зону промпта ведению или
навигации и suppresses вторичные оверлеи. `SyncHudOverlayPolicy` дополнительно очищает
навигацию/пинги/диковинки/ведение при заблокированном фоне.

## Поверхность и хаб

`HudLayoutZones` также содержит непересекающиеся зоны поверхности (`SurfaceStatus`,
`SurfaceAtmosphere`, `SurfaceLocator`, `SurfaceOnboarding`, `SurfaceToast`, `SurfacePrompt`,
`SurfaceHazard`, `SurfaceSuit`, `SurfaceJournal`, `SurfaceHint`) и хаба станции
(`StationTopBar`, `StationHint`, `StationOnboarding`, `StationInfo`, `StationBanner`,
`StationLife`, `StationHold`, `StationPrompt`, `StationBottomHint`, `StationLaunchCard`).
`HubOnboardingCompanion` продолжает использовать свои `PanelX/PanelY` для `OnboardingStage.StationHub`.

## Бесшовный мир и детерминизм

Модель — чистая презентационная раскладка поверх единого мира и тех же сцен/слоёв:
никаких новых сцен, загрузочных экранов, телепортов или изменений симуляции. Координаты
и решения не используют `System.Random`, `DateTime`, `Guid`, `GetHashCode`; golden-снимок
не затронут. UI остаётся LowSpec-дружелюбным: только прямоугольники и letterbox-масштаб,
без новых ассетов и шейдеров.
