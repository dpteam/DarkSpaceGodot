# Быстрые выигрыши станции, волна 1: буфет «здесь или с собой», память NPC, исповедь-diff, голосовые блипы

**Дата:** 2026-12-15
**Статус:** ядро, UI хаба и тесты реализованы; предрейсовый хаб работает без правок `MainMenu`;
доковый хаб требует одной строки-проброса `orderBar` в `SystemFlightView` и переноса предрейсового
кошелька в `StartLocalHost` (см. §5 — зона R1/родителя).
**Основание:** `ROADMAP.md` (Волна 1: буфет, память и голос NPC, исповедь-diff),
`docs/current-features-improvements-ideas.md` §2 (A1/A2/A6), §3 (B1/B2/B8/A8).

---

## 1. Что сделано

1. **Буфет «Усталый штурман» — «здесь или с собой» (A1/A2).**
   - Ядро: каталог `BarMenu` (5 позиций), правила `BarOrderRules`, учёт `BarLedger`, снимок
     `BuffetSnapshot` последним полем `SimulationSnapshot` (схема **`darkspace-snapshot-v8`**),
     команда `BarOrderCommand(PlayerId, Sequence, ItemId, Takeaway)`.
   - «Здесь»: списание кредитов, счётчики смены (`OrdersHere`, `OrdersByItem`, `SpentCredits`),
     уведомление с репликой бармена; после 5-й позиции «здесь» за смену — шуточная реплика
     `bar-order-fifth` (один раз за смену).
   - «С собой»: то же списание, позиция кладётся в личный запас `TakeawayItems` (id 0..4).
     Запас переносится между сменами (`NextRun`), продажи еды обратно нет (антикапвот).
     Борщ «Орбита» навынос недоступен (`bar-order-denied`).
   - Отказы без молчания: не в доке, смена закрыта, корабль уничтожен, неизвестная позиция,
     запрет навыноса, нехватка кредитов (`bar-order-credits` с суммой и ценой).
   - Предрейсовый хаб (до старта полёта): кошелёк `GameContext.HubCredits` (1000 кр.) и
     `GameContext.TryBuyHubBuffet` / `HubBuffet`; всё переносится в ядро через аддитивные
     параметры `startingCredits` и `initialBuffet` у `WorldSimulation`/`GameServer`.
2. **UI заказа `BuffetOrderPanel` (640×480, PS1).** Новый файл `src/UI/Gameplay/Hub/BuffetOrderPanel.cs`:
   5 строк меню с ценой, описанием и бейджем режима; у выбранной строки — кнопки
   `[ЗДЕСЬ]`/`[С СОБОЙ]` (у борща — `[НЕЛЬЗЯ]`); строка «Здесь · С собой · Потрачено · В запасе»;
   блок реплики бармена/отказа; подсказки. Ввод: `W/S`/`↑/↓`, `A/D`/`←/→`, `Enter/Space/E`,
   `Esc`, `1–5`, мышь (наведение, клик по строке/кнопке режима, ПКМ — назад).
3. **Память NPC (B1).** `StationNpcCatalog.WithMemory(npc, NpcMemory)` + счётчики сессии в
   `StationHubController`: повторный визит меняет последнюю реплику корневого узла (бармен помнит
   последний заказ «здесь», клерк — число оформленных заявок, монах — печать, инженер, пассажир,
   проповедник, распорядитель). Память живёт в контроллере (сессия хаба), в снимок не пишется,
   сбрасывается при новом контроллере/новой игре; детерминирована.
4. **Исповедь 2.0: diff грехов (A6).** `StationNpcCatalog.WithConfessionDiff(npc, ConfessionSummary)`:
   узел `monk.confess` показывает `+сдано / −расторгнуто / −просрочено`, сожжённое топливо,
   заправку, траты в буфете и итог «к списанию». В предрейсовом хабе — «Смена ещё не открыта:
   в журнале ноль грехов». Только текст/косметика, баланс не меняется.
5. **Голосовые блипы диалога (B2).** `Core.Audio.VoiceBlipKind` (человек, киборг, рептилоид,
   насекомоид, энергосущность), `UiSynth.RenderVoiceBlip` (4 детерминированных варианта на вид,
   пик −21 dBFS, 30–55 мс), `AudioDirector.PlayVoiceBlip` (шина UI, анти-спам 45 мс на тембр,
   ленивый бейк и кэш). `StationDialoguePanel.TextBlip` поднимается каждые ~3 символа печати;
   контроллер выбирает тембр по `CurrentNpc.Species`.
6. **Штамп клерка (A8, минимум).** При принятии контракта в хабе строка уведомления доски:
   «ЗАЯВКА №N · ПЕЧАТЬ ПОСТАВЛЕНА…» + звук печати (`UiCue.Type`) и подтверждения.
7. **Путеводитель.** Новая статья `station-buffet` (раздел «Смена и полёт», 13 статей, всего 67);
   `GuideCatalogTests` обновлён под лимит 13.

---

## 2. Меню буфета (`BarMenu`, `DarkSpace.Core.Simulation.Buffet`)

| Id | Позиция | Цена | С собой | Реплика «здесь» (сокращённо) |
|---:|---|---:|---|---|
| 0 | Чай «Калибровка Души» | 8 кр. | да | «Второй глоток — как молитва, третий — как незакрытый тикет.» |
| 1 | Компот «Тёмный Разрыв» | 6 кр. | да | «Двадцать лет выдержки в вакууме. Кредиты списаны, совесть — нет.» |
| 2 | Кофе «Доп» | 10 кр. | да | «Два глотка — и ты снова похож на единицу учёта.» |
| 3 | Рационы «Валидол» | 12 кр. | да | «Сухпаёк сухой, зато настроение сытое.» |
| 4 | Борщ «Орбита» | 15 кр. | **нет** | «Только здесь: в скафандре борщ — это уже подвиг.» |

Реплики «с собой»: чай — «Крышка закручена, надежда — тоже. В инвентарь — после обновления.»;
компот — «Не открывай в шлюзе: вакуум обидится.»; кофе — «Термокружка держит тепло дольше, чем
Архитектор — обещания.»; рационы — «Вскроешь на планете — вспомнишь буфет добрым словом.»

**Коды уведомлений ядра:**

| Код | Kind | Когда |
|---|---|---|
| `bar-order-here` | Success | заказ «здесь» оплачен |
| `bar-order-takeaway` | Success | заказ «с собой» оплачен и добавлен в `TakeawayItems` |
| `bar-order-fifth` | Info | 5-я позиция «здесь» за смену (реплика про сон и койки) |
| `bar-order-denied` | Warning | не в доке / смена закрыта / корабль уничтожен / нет позиции / борщ навынос |
| `bar-order-credits` | Warning | не хватает кредитов (текст содержит цену и остаток) |

---

## 3. Ядро: API и семантика

### 3.1. Команда и сеть

```csharp
public sealed record BarOrderCommand(int PlayerId, long Sequence, int ItemId, bool Takeaway) : IGameCommand;
// CommandType.BarOrder — добавлен в конец enum.
// CommandCodec: поля "itemId" (int) и "takeaway" (bool).
// NetCommandHelper.WithPlayerId — копия с подменой PlayerId.
// RolePolicy: CommandType.BarOrder разрешён роли Quartermaster (хост/freeAccess — как обычно).
```

Условия ядра (`WorldSimulation.ApplyBarOrder`): `Destroyed == false`, `RunStatus == Active`,
`DockedStation == true`; затем `BarOrderRules.Evaluate(itemId, takeaway, Credits)`. При успехе
`Credits -= Price`, счётчики пишутся в `BarLedger`, уведомление добавляется в ленту.

### 3.2. Снимок v8

```csharp
public sealed record BuffetSnapshot(
    double SpentCredits,
    int OrdersHere,
    int OrdersTakeaway,
    IReadOnlyDictionary<int, int> OrdersByItem,   // ключи 0..4 всегда присутствуют
    IReadOnlyDictionary<int, int> TakeawayItems); // ключи 0..4 всегда присутствуют
```

- `SimulationSnapshot` — последнее поле `BuffetSnapshot Buffet`; `SnapshotDigest.FormatVersion =
  "darkspace-snapshot-v8"`, `DecimalPlaces = 12`.
- `WorldSimulation(ulong worldSeed, ShipPhysicsProfile? profile = null, int runIndex = 0,
  int? initialMissionOfferIndex = null, double? startingCredits = null, BuffetSnapshot? initialBuffet = null)`.
  `startingCredits` — конечный неотрицательный (иначе `ArgumentOutOfRangeException`);
  `initialBuffet` валидируется `BarLedger.Restore` (`ArgumentException` на отрицательные значения,
  неизвестные id, борщ в `TakeawayItems`). `null` во всех новых параметрах — прежнее поведение и
  прежний снимок (кроме версии схемы v8).
- `GameServer(ulong worldSeed, int runIndex = 0, int? initialMissionOfferIndex = null,
  double? startingCredits = null, BuffetSnapshot? initialBuffet = null)` — пробрасывает всё в
  `WorldSimulation`.
- `WorldSimulation.Buffet` — свойство-копия `BuffetSnapshot` (удобно для тестов/UI).
- `NextRun`: счётчики смены (`SpentCredits`, `OrdersHere`, `OrdersTakeaway`, `OrdersByItem`)
  сбрасываются, `TakeawayItems` сохраняется, кредиты возвращаются к `StartingCredits` (1000).
- `BarMenu`/`BarOrderRules`/`BarLedger` — чистый C# без Godot и без текущей культуры.

### 3.3. `GameContext` (предрейсовый хаб)

```csharp
double GameContext.HubCredits { get; }          // старт 1000, уменьшается покупками в хабе
BuffetSnapshot GameContext.HubBuffet { get; }   // счётчики + запас «с собой»
BarOrderOutcome GameContext.TryBuyHubBuffet(int itemId, bool takeaway);
void GameContext.ResetHubBuffet();              // вызывается в StartNew/Reset и Consume*
PreRunHubState GameContext.PeekHubStateForFlight();
PreRunHubState GameContext.ConsumeHubStateForFlight(); // отдаёт и сбрасывает
public sealed record PreRunHubState(double Credits, BuffetSnapshot Buffet);
```

`OpenMissionBoard` в предрейсовом хабе теперь показывает `GameContext.HubCredits` (а не 1000),
`BuildStatusLine` — тоже.

---

## 4. UI хаба: API и интеграция

### 4.1. `BuffetOrderPanel`

```csharp
public sealed record BarOrderRequest(int ItemId, bool Takeaway);

public partial class BuffetOrderPanel : Control
{
    public event Action<BarOrderRequest>? OrderRequested;
    public event Action? Closed;
    public bool IsOpen { get; } public int SelectedIndex { get; } public bool TakeawaySelected { get; }
    public double Credits { get; } public BuffetSnapshot Buffet { get; }
    public string Notice { get; } public bool NoticeWarning { get; }
    public void Open(double credits, BuffetSnapshot? buffet = null, string? notice = null, bool noticeWarning = false);
    public void Close();
    public void UpdateState(double credits, BuffetSnapshot? buffet, string? notice = null, bool noticeWarning = false);
    public void SetNotice(string? text, bool warning = false);
    public void Select(int index); SelectNext(); SelectPrevious();
    public void ToggleTakeaway(); SetTakeaway(bool takeaway);
    public bool Confirm();                       // поднимает OrderRequested, панель остаётся открытой
    public void HandleKey(Key key); HandleAction(InputAction action);
}
```

### 4.2. `StationNpcCatalog`

- `StationNpcAction.BarOrder` — выбор `bartender.order` в узлах `drink`, `kompot`, `tea`
  («Сделать заказ (здесь или с собой)»); `kompot`/`tea` теперь платные (6/8 кр.).
- `StationNpcCatalog.WithMemory(StationNpc, NpcMemory)` — реплика-колбэк в `root`.
- `StationNpcCatalog.WithConfessionDiff(StationNpc, ConfessionSummary)` — узел `confess`.
- `StationNpcCatalog.PreRunConfession` — пустая сводка для предрейсового хаба.
- `Validate()` остаётся зелёным (проверено на 12 комбинациях сид×планета, 0 ошибок).

### 4.3. `StationHubController`

Новый необязательный **последний** параметр конструктора:

```csharp
Action<BarOrderRequest>? orderBar = null
```

- `dockedMode: false` (главное меню): `orderBar` не нужен. Диалог бармена → `BarOrder` →
  `StationDialoguePanel.Close()` (без разблокировки хаба) → `BuffetOrderPanel.Open(...)`.
  Заказ идёт через `GameContext.TryBuyHubBuffet` синхронно; панель обновляется сразу; `Esc`
  закрывает панель и возвращает управление хабу (инфо-плашка и ввод разблокируются).
- `dockedMode: true` (док поверх полёта): `orderBar` вызывается с `BarOrderRequest`; контроллер
  запоминает запрос, а на следующем `Refresh()` читает свежий снимок: обновляет кредиты/счётчики
  и показывает текст последнего уведомления `bar-order-*` (Success/Warning) в панели. Если
  `orderBar == null`, панель показывает честный отказ «Касса буфета не подключена к ядру…».
- `StationDialoguePanel.TextBlip` → `AudioDirector.PlayVoiceBlip(kind, variant)` по виду NPC.
- Память NPC и счётчики сессии — поля контроллера; сброс при новом контроллере/новой игре.
- При открытии `monk` контроллер всегда подставляет `WithConfessionDiff` по текущему снимку
  (или `PreRunConfession` до старта полёта).

---

## 5. Что осталось подключить (зона R1/родителя: `MainMenu`/`SystemFlightView`)

**Предрейсовый хаб (`MainMenu`) уже работает без изменений:** `StationHubController` в
`dockedMode: false` сам ведёт кошелёк и буфет через `GameContext`.

**Доковый хаб (`SystemFlightView`)** — две аддитивные вставки:

1. В `StartLocalHost` перед созданием `GameServer`:

```csharp
PreRunHubState hubState = GameContext.ConsumeHubStateForFlight();
bool hasHubState = hubState.Credits < WorldSimulation.StartingCredits - 1e-9
    || hubState.Buffet.OrdersHere + hubState.Buffet.OrdersTakeaway > 0;
bool initialInConstructor = pendingOfferIndex.HasValue && systemIndex == 0;
_server = initialInConstructor
    ? new GameServer(worldSeed, runIndex: 0, initialMissionOfferIndex: pendingOfferIndex,
        startingCredits: hasHubState ? hubState.Credits : null,
        initialBuffet: hasHubState ? hubState.Buffet : null)
    : new GameServer(worldSeed, runIndex: 0,
        startingCredits: hasHubState ? hubState.Credits : null,
        initialBuffet: hasHubState ? hubState.Buffet : null);
```

2. В создании `StationHubController` (док, строка ~1435) добавить в конец:

```csharp
orderBar: request =>
{
    if (_dockedHubOpen)
    {
        SendCommand(new BarOrderCommand(1, _commandSequence++, request.ItemId, request.Takeaway));
    }
});
```

После этого доковый хаб получит полноценный буфет: кредиты/счётчики из снимка ядра, уведомления
в ленте, исповедь-diff по реальным грехам смены и память NPC. Если `hasHubState == false`,
передача `null` сохраняет прежний старт (1000 кр., пустой буфет); golden-сценарий не затрагивается.

---

## 6. Проверка

- `dotnet build DarkSpace.sln -v q` — 0 предупреждений / 0 ошибок (после стабилизации правок R1).
- `dotnet test` — **855 unit + 22 integration**, все зелёные (было 829 + 22; +26 unit-тестов:
  `BuffetTests` 10, `DigestV8Tests` 3, `VoiceBlipTests` 7, `CommandCodecTests` +4 (3 round-trip
  кейса `BarOrderCommand` + 1 факт), плюс новые проверки в `NetRolePolicyTests` и
  `SimulationReplayTests` в рамках существующих тестов).
- Golden: сценарий `EliteFlight_MatchesReviewedGolden` (сид `0x51A7`, 660 тиков) — физика и
  значения не изменились (`Speed = 0.0010601398425966898`, `Fuel = 45.0`, позиция прежняя,
  `Run`/`Mission`/`Notices`/`SpeedMode`/`CascadeDrive`/`AutoNav` прежние), добавлены только
  нулевые поля `Buffet`. Хеш: старый v7 `a9b15dfb14e5fa1c3eea929a6ac37e9374a2b0fd60c234e8b2bed73589a1a34e`
  → новый v8 `e22b044975092f42910b974caf54bef9d3a665074022e46d7114488a0fda2492`;
  `docs/simulation-replay.md` обновлён (v8, история v7).
- Валидация каталога NPC (`StationNpcCatalog.Validate()`) на 12 комбинациях (сиды `0, 1, 42,
  0xDEADBEEFCAFE` × `Desert/GasGiant/Oceanic`, `systemIndex=1, runIndex=2`) — 0 ошибок; реплики
  памяти и исповеди ≤ 74 символов, культура `ru-RU` не влияет на числа и тексты.
- Оконный smoke (ANGLE/D3D11, `gl_compatibility`, Movie Maker 30 fps, 1280×960 → 640×480,
  временный `zz_qw2_Harness.*`, 370 кадров, удалён): **24/24 проверок OK, `DONE failures=0`**,
  0 `SHADER ERROR` / `SCRIPT ERROR` / `ERROR` (только штатное предупреждение о переходе на ANGLE).
  Сценарий: предрейсовый хаб (реальный `StationHubView` + `StationHubController`) → `E` у бармена →
  диалог → «Что посоветуешь выпить?» → «Сделать заказ» → панель буфета: чай «здесь» (1000→992),
  чай «с собой» (→984, запас чай ×1), компот «с собой» (→978, запас чай ×1, компот ×1), отказ
  борщу навынос (красная строка), борщ «здесь» (→963) → `Esc` → хаб (кредиты 963 в плашке) →
  второй визит к бармену: «Как обычно? Борщ „Орбита“ — 15 кр. Здесь или с собой?» → монах:
  предрейсовый diff «Смена ещё не открыта: в журнале ноль грехов…». Доковый путь: контроллер с
  `dockedMode: true`, снимком и колбэком `orderBar`, отправляющим `BarOrderCommand` в
  `WorldSimulation`: кофе «с собой» (1000→990 в ядре и в панели, уведомление ядра в панели) →
  исповедь-diff «…буфет 10 кр. / К списанию: 2 грех(ов)…» → второй визит: «С прошлого раза помню:
  Кофе „Доп“ с собой. Повторим?». Голосовые блипы звучали при печати (ошибок аудио нет).
- Кадры просмотрены: панель буфета читаема на 640×480 (заголовок, цены, кнопки «ЗДЕСЬ/С СОБОЙ»,
  «ТОЛЬКО ЗДЕСЬ/НЕЛЬЗЯ», строка «Здесь · С собой · Потрачено · В запасе», реплика бармена/отказ,
  подсказки), диалоги и diff-исповедь помещаются в рамку без обрезки.

---

## 7. Ограничения и заметки

- **«С собой» — задел под инвентарь:** пока это счётчики `BuffetSnapshot.TakeawayItems` (id 0..4),
  без веса/слотов/эффектов выживания. При появлении инвентаря (P0.7) позиции 0..3 мапятся в
  предметы еды/воды; id 14/15 `ItemCatalog` не переиспользуются.
- **Эффекты «здесь»** пока косметические: списание кредитов, счётчики, реплика бармена; сытость/
  энергия/баффы не меняются, квота/репутация не затрагиваются.
- **Память NPC** локальна для сессии хаба (не сохраняется в снимок/сейв): при повторном входе в
  доковый хаб счётчики визитов начинаются заново; это осознанное упрощение B1.
- **Продажа еды обратно** отсутствует намеренно (нет арбитража/дыр в кредитах).
- **Доковый хаб без проброса `orderBar`** показывает отказ «касса не подключена к ядру» — после
  вставки из §5 всё работает; предрейсовый хаб полноценен уже сейчас.
- **Звук блипов** использует существующую шину UI и настройки громкости/«Без звука»; отдельного
  тумблера в настройках пока нет.
