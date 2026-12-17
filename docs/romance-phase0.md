# Dark Space — романтика с NPC и игроками: Phase 0 (ядро)

**Дата:** 2026-12-17
**Статус:** Phase 0 реализована изолированно в `src/Core/Romance/**`
(namespace `DarkSpace.Core.Romance`). В UI, сеть, `WorldSimulation`, снимок, golden,
`SaveGame`, диалоги, TTS и дневник **не интегрирована**; существующие файлы не менялись.
**Основание:** `ROADMAP.md` («Профессии, кукинг, романтика и хоррор» → «Романтика с NPC и игроками»),
`AGENT.md`, `docs/npc-interaction-phase0.md`, `docs/markov-reasoning-phase0.md`,
`docs/text-chat.md`.

---

## 1. Назначение и границы фазы

Phase 0 даёт автономное детерминированное ядро романтики:

1. **Отношения:** `RomanceProfile` и `RomanceRelationship` — 8 шкал (симпатия, влечение,
   доверие, уважение, ревность, обида, страсть, привязанность), 9 стадий
   (незнакомцы → знакомство → флирт → свидание → пара → помолвка → брак → разрыв/вдовство),
   совместимость по чертам/архетипу/культуре/вере/расе/профессии/репутации/темпу,
   динамика от поступков, времени, конфликтов, подарков и свиданий.
2. **Действия и подарки:** 12 действий (`Compliment, Flirt, Gift, Date, Help, Dance, Kiss,
   Propose, Breakup, Apology, Letter, Cohabit`) с требованиями, кулдаунами, шансами,
   эффектами и рисками; 10 категорий подарков с вкусом получателя, ценой, качеством и
   ослаблением повторов; 8 мест и 8 занятий для свиданий; письма и «сердечные» поручения.
3. **NPC-романтика:** реакции по вере (ортодоксы, реформисты, сектанты, племена, хранители,
   светские, рейдеры), чертам, настроению, свидетелям, розыску, репутации, расе и
   марковским мыслям/тону (`MarkovThoughtKind`, `MarkovTone`); последствия как данные для
   диалогов, миссий, цен, фракций, веры, розыска, СМИ и дневника; секреты, ревность, разрыв,
   брак, вдовство, совместный быт и «дети» только как флаг/заметка без откровенных сцен.
4. **Игрок-игрок (кооп):** только взаимное согласие — `RomanceCoopInvite`/`Accept`/`Decline`/
   `Block`, приватность (никто/друзья/экипаж/все), отказ без последствий, обмен подарками,
   общие достижения, парные титулы, разрыв, снимок данных для сервера (без протокола).
5. **Состояние:** `RomanceSaveState` schema 1, клампы, ремонт битых данных, детерминизм
   от сидов, без системных часов/ГПСЧ/глобальных идентификаторов/строковых хешей.

**В эту фазу НЕ входит:**

- UI-экраны романтики, HUD-сердечки, диалоговые окна, анимации, озвучка (TTS) и субтитры;
- сетевой протокол, серверные команды, синхронизация приглашений между клиентами;
- изменение диалогов, миссий, цен, фракций, религии, розыска, СМИ и дневника — только
  данные последствий (`RomanceConsequence`);
- снимок мира, golden, `SaveGame`, миграции сохранений;
- интеграция с `NpcInteractionState`, `MarkovState`, `ChatModel` и `DiaryState`;
- откровенный контент, принуждение, навязчивые предложения и любые механики давления.

---

## 2. Файлы и типы

| Файл | Основные типы |
|---|---|
| `RomanceEnums.cs` | `RomanceStat` (8), `RomanceStage` (9), `RomanceTargetKind`, `RomanceActionKind` (12), `RomanceOutcome` (9), `RomanceGiftKind` (10), `RomanceGiftTaste` (5), `RomanceVenueKind` (8), `RomanceActivityKind` (8), `RomanceLetterKind` (5), `RomanceQuestKind` (5), `RomanceFaithKind` (7), `RomanceCultureKind` (6), `RomanceProfessionKind` (12), `RomanceReactionKind` (6), `RomanceRiskKind` (6), `RomancePrivacy` (4), `RomanceSocialTie` (4), `RomanceInviteKind` (5), `RomanceInviteState` (6), `RomanceSource` (9), `RomanceConflictKind` (5), `RomanceBreakupReason` (6) |
| `RomanceSeeds.cs` | `RomanceSeedPurpose` (12), `RomanceSeeds` (`Root`, `For`, `Pair`, `Permille`, `Range`, `Mix`) |
| `RomanceJson.cs` | `RomanceJson` (`Options`, `NormalizeText`, `Clamp`, `IsDefined`, лимиты, версия схемы 1) |
| `RomanceStats.cs` | `RomanceStats` (8 шкал 0…1000, `Warmth`, `Spark`, `Tension`, `Apply`), `RomanceStatDelta`, `RomanceHistoryEntry`, `RomanceGiftRecord`, `RomanceDateRecord` |
| `RomanceProfile.cs` | `RomanceProfile`, `RomanceGenerationRequest`, `RomanceProfileGenerator`, `RomanceCompatibilityKind` (8), `RomanceCompatibilityFactor`, `RomanceCompatibilityResult`, `RomanceCompatibility` |
| `RomanceRelationship.cs` | `RomanceStageRules`, `RomanceCooldownEntry`, `RomanceRelationship`, `RomanceDynamics` (`Tick`, `ApplyConflict`, `Betroth`, `Marry`, `MarkWidowed`, `Breakup`) |
| `RomanceGifts.cs` | `RomanceGiftDefinition`, `RomanceGiftCatalog` (10), `RomanceInventoryItem`, `RomanceGiftRequest`, `RomanceGiftResult`, `RomanceGifts` (`Evaluate`, `TasteOf`, `TasteName`) |
| `RomanceActions.cs` | `RomanceActionDefinition`, `RomanceActionCatalog` (12), `RomanceActionRequest`, `RomanceActionResult`, `RomanceActionEvaluator` |
| `RomanceDates.cs` | `RomanceWeather` (4), `RomanceVenueDefinition`, `RomanceVenueCatalog` (8), `RomanceDateRequest`, `RomanceDateResult`, `RomanceDates` |
| `RomanceLetters.cs` | `RomanceLetterTone` (5), `RomanceLetterRequest`, `RomanceLetter`, `RomanceLetterWriter` |
| `RomanceQuests.cs` | `RomanceQuestDefinition`, `RomanceQuestCatalog` (5), `RomanceQuest`, `RomanceQuestResult`, `RomanceQuestService` |
| `RomanceNpcReactions.cs` | `RomanceConsequence`, `RomanceNpcContext`, `RomanceNpcReaction`, `RomanceNpcReactions` |
| `RomanceCoop.cs` | `RomanceCoopSettings`, `RomancePeerSettings`, `RomanceCoopInvite`, `RomancePair`, `RomanceCoopState`, `RomanceCoopDenial` (11), `RomanceCoopResult`, `RomancePairTitles`, `RomanceCoopService` |
| `RomanceSaveState.cs` | `RomanceSaveState` (schema 1, `ToJson`, `FromJson`, `TryFromJson`, `Clamped`, `Normalize`, `FindBond`, `GetOrCreateBond`) |

Тесты: `tests/UnitTests/RomanceTestKit.cs` и пять файлов `Romance*Tests.cs` — **73 теста**
(отношения/совместимость/динамика — 18, действия/подарки/свидания/письма/поручения — 18,
NPC-реакции — 12, кооп — 15, JSON/битые данные/детерминизм/запрещённые API — 10).

---

## 3. Отношения, стадии и совместимость

### 3.1. Шкалы

Все шкалы — целые `0…1000`, хранятся в `RomanceStats` (порядок `RomanceStat`).
`RomanceStatDelta` — дельты `−1000…+1000`, поддерживает `Merge` (с клампом) и `Scale`
(частичный успех). Производные: `Warmth = (Affection + Trust + Attachment) / 3`,
`Spark = (Attraction + Passion) / 2`, `Tension = (Jealousy + Grievance) / 2`.

### 3.2. Стадии (`RomanceStageRules.Resolve`)

Явные флаги важнее шкал:

1. `IsWidowed` → `Widowed`;
2. `IsBrokenUp` или `Grievance ≥ 700` → `Estranged`;
3. `IsMarried` → `Married`;
4. `IsBetrothed` → `Betrothed`;
5. `Affection ≥ 650 && Trust ≥ 500 && Attachment ≥ 400 && DateCount ≥ 3` → `Couple`;
6. `Affection ≥ 420 && Attraction ≥ 350 && Trust ≥ 260 && DateCount ≥ 1` → `Dating`;
7. `Affection ≥ 220 && Attraction ≥ 180 && Trust ≥ 120` → `Flirting`;
8. `Affection ≥ 60 || Trust ≥ 80 || InteractionCount > 0` → `Acquaintance`;
9. иначе `Stranger`.

`RomanceRelationship.Normalize` всегда пересчитывает стадию по шкалам и флагам, поэтому
битый JSON не может оставить «брак без флагов» или «пару с нулевыми шкалами».
Вдовство сильнее разрыва: память о погибшем партнёре не отменяется ссорой.

### 3.3. Совместимость (`RomanceCompatibility.Evaluate`)

Восемь факторов в стабильном порядке, веса в процентах:

| Фактор | Вес | Логика |
|---|---:|---|
| `Traits` | 28 | сходство 8 черт (`100 − |a−b|`), плюс средняя лояльность |
| `Faith` | 18 | одна вера +300 (сектанты +430, племена +340); ортодокс↔реформист +170; хранитель↔светский +90; сектант с чужаком −650; племя с иным −90; рейдер −230; иначе −110 |
| `Culture` | 10 | та же +270; мегаполис↔станция +160; фронтир↔кочевники +130; племя с иным −220; корпорация↔фронтир −160; иначе +20 |
| `Race` | 10 | та же раса +240; иная −140 − 5×средняя ксенофобия (до −900) |
| `Profession` | 10 | пилот↔механик, повар↔торговец, повар↔рудокоп, медик↔солдат, учёный↔инженер, священник↔медик +280; та же +120; контрабандист↔торговец −180 |
| `Archetype` | 10 | бармен↔торговец, священник↔паломник, охрана↔медик, инженер↔учёный, пират↔контрабандист, колонист↔курьер +250; та же +90; охрана↔пират, священник↔пират, торговец↔пират −330 |
| `Pace` | 8 | `(100 − |a−b| − 50) × 8` |
| `Reputation` | 6 | средняя репутация / 4 минус разница / 8, кламп −300…+300 |

Итог: `Score = clamp(500 + Σ(score × weight / 100) / 2, 0, 1000)`.
`IsViable` — `Score ≥ 250`. Сводка (`Summary`) называет сильнейший и слабейший фактор.

### 3.4. Профиль и генератор

`RomanceProfile` хранит веру, культуру, профессию, архетип `NpcArchetype`, фракцию
`FactionId`, `NpcTraits`, репутацию, сдержанность, склонность к ревности, темп,
любимые подарок/место/занятие, склонность к исключительности и короткий `Tagline`.
`RomanceProfileGenerator.Create(request)` детерминирован от
`(worldSeed, profileSeed, targetKind)` через `DeterministicRandom`;
явные переопределения запроса (`Faith`, `Culture`, `Profession`, `Archetype`, `Traits`,
`Name`, `RaceIndex`, `RaceName`) уважаются.

### 3.5. Динамика

- `RomanceDynamics.Tick(relationship, profile, second)` — первый вызов только ставит
  `LastTickSecond`; далее за каждый час (не более 720 часов за тик):
  привязанность растёт `1 + Trust/400` (до +60), страсть падает `−hours/2`,
  обида остывает `−hours`, симпатия растёт `hours/2` (до +30) начиная с `Flirting`.
  Ревность: если стадия ≥ `Couple` и прошло ≥ 3 суток без действий —
  `hours × (JealousyTendency + 20) / 400` (до +180), иначе медленно спадает.
- `ApplyConflict(kind, severity)` — 5 видов конфликтов (`Neglect, Jealousy, PublicScene,
  BrokenPromise, Rival`) с детерминированными дельтами и записью в историю.
- `Betroth`, `Marry`, `MarkWidowed`, `Breakup(reason)` — явные переходы с флагами и историей.

---

## 4. Действия (`RomanceActionCatalog`, `RomanceActionEvaluator`)

| Действие | Мин. стадия | Требования | Кулдаун, с | Успех, ‰ | Риск, ‰ | Успех (дельты) | Неудача |
|---|---|---|---:|---:|---:|---|---|
| `Compliment` | `Stranger` | — | 120 | 900 | 60 | Aff +18, Trust +6 | `Awkward`: Aff +2 |
| `Flirt` | `Acquaintance` | Trust ≥ 80 | 240 | 780 | 140 | Aff +28, Attr +34, Passion +12, Trust +4 | `Rejected`: Trust −10, Grievance +40 |
| `Gift` | `Stranger` | предмет | 300 | — | — | по вкусу (`RomanceGifts`) | `Rejected`/`Offended` |
| `Date` | `Flirting` | Trust ≥ 120 | 1800 | — | — | по качеству (`RomanceDates`) | `Awkward`/`Rejected` |
| `Help` | `Stranger` | — | 600 | 920 | 50 | Aff +20, Trust +40, Respect +30 | `Awkward`: Trust −10, Grievance +20 |
| `Dance` | `Flirting` | Trust ≥ 150 | 900 | 760 | 160 | Aff +15, Attr +25, Passion +20, Attach +8 | `Awkward`: Grievance +30, Trust −10 |
| `Kiss` | `Dating` | Trust ≥ 350, Attr ≥ 500 | 600 | 800 | 180 | Aff +20, Attr +30, Passion +45, Attach +35, Trust +10 | `Offended`: Trust −40, Respect −20, Grievance +120, Aff −20 |
| `Propose` | `Couple` | Trust ≥ 600, Aff ≥ 700, Attr ≥ 500 | 86400 (повтор) | 820 | 140 | Aff +40, Trust +30, Attach +50, Respect +20 → `Betrothed` | `Rejected`: Grievance +80, Trust −30, Aff −20 |
| `Breakup` | `Dating` | — | — | всегда | — | `Breakup` → `Estranged` | — |
| `Apology` | — (после разрыва) | обида ≥ 100 или разрыв | 900 | 850 | 100 | Grievance −250, Trust +20, Respect +10 | `Rejected`: Grievance +20, Trust −5 |
| `Letter` | `Acquaintance` | — | 240 | 950 | 40 | Aff +12, Attach +18, Trust +5 | `Awkward`: Aff +2 |
| `Cohabit` | `Couple` | Trust ≥ 600 | — | 880 | 80 | Aff +25, Attach +40, Trust +15 → `IsCohabiting` | `Rejected`: Grievance +40, Trust −20 |

Шанс успеха: `Base + Compatibility/10 + clamp((Affection−300)/20, −50, 50) + Trust/40`;
для публичных действий — `−Reservedness/4 − min(200, Witnesses×5)`; для интимных на
стадии ≥ `Couple` — `+50`; при наличии другого партнёра и исключительности — `−180`;
кламп `50…980`. Бросок: `Permille(For(seed, Action, Pair(owner,target), second, action))`.
`roll < success` — успех; `roll < success + risk` — `Partial` (дельты × 0.5);
иначе — исход неудачи. Риски (`Rejection`, `Jealousy`, `Scandal`, `Breakup`)
собираются в `result.Risks` как данные.

Особые правила: после `Widowed` действия недоступны; после разрыва разрешены только
`Apology`, `Letter` и `Breakup`; `Apology` при успехе и обиде < 200 снимает флаг разрыва;
`Propose` повторно — не раньше чем через сутки; `Cohabit` — один раз.

---

## 5. Подарки, свидания, письма и поручения

### 5.1. Подарки (`RomanceGifts`)

10 категорий: цветы, сладости, украшение, артефакт, книга/мануал, напиток, музыка,
ремесленная вещь, сувенир, провизия. Вкус (`Loves/Likes/Neutral/Dislikes/Hates`)
складывается из: любимой категории (+4), черт (жадность → украшения, любопытство →
артефакты/книги, юмор → музыка/сладости), веры (хранители/ортодоксы → книги, племена →
ремесло/провизия, сектанты не любят артефакты, рейдеры — книги/украшения), профессии
(повар/рудокоп → провизия), культуры (корпорации не любят ручную работу), цены
(жадные не любят дешёвое < 30) и качества ≥ 85. Эффекты: `Loves` +70 Aff / +35 Attr,
`Likes` +45/+20, `Neutral` +20/+5, `Dislikes` −10 Aff/−20 Trust/+25 Grievance,
`Hates` −40 Aff/−60 Trust/+90 Grievance (подарок не принимается). Бонус за цену
(до +60) и качество (до +10). Повторы ослабляются: `max(400, 1000 − 150×повторов
категории)`, затем `−300×повторов того же предмета`, минимум 250. Подарок ценой ≥ 1000
добавляет ревность и риск скандала; свидетели при исключительных отношениях — риск ревности.

### 5.2. Свидания (`RomanceDates`)

8 мест: бар, парк, каюта, поверхность планеты, корабль на орбите, рынок, храм,
смотровая палуба. 8 занятий: разговор, танец, звёзды, прогулка, ужин, музыка, игра,
тишина. Качество = база места (500…620) + 180 за подходящее занятие / −220 за
неподходящее + 120 за любимое место + 100 за любимое занятие + погода (от +40 до −260
для открытых мест) + `min(150, Budget/8)` + приватность + вера (храм: ортодоксы +120,
хранители +100, светские −220, рейдеры −260) − штрафы за публичность, свидетелей,
бар для ортодоксов, каюту до пары при сдержанности ≥ 70, другого партнёра +
`Compatibility/5 − 100` + детерминированный разброс −40…+40; кламп 0…1000.
Исход: ≥ 650 `Success`, ≥ 430 `Partial`, ≥ 250 `Awkward`, иначе `Rejected`.
Дельты масштабируются качеством; при неудаче добавляются обида и штраф доверия.
Стоимость: `BaseCost + Budget/2`. Риски: ревность/разрыв при другом партнёре, скандал
при публичности, `SecretExposure` для сектантов вне храма, `ReligiousOffense` для
светских/рейдеров в храме.

### 5.3. Письма и поручения

- `RomanceLetterWriter.Write` — детерминированные письма 5 видов (любовное, приглашение,
  извинение, стих, прощальное) с тоном по вере/характеру; текст ≤ 320 символов, безопасный,
  без откровенных сцен; отмечает действие `Letter` и добавляет симпатию/привязанность.
- `RomanceQuestCatalog` — 5 «сердечных» поручений (`GiftHunt, Dinner, Rescue, Secret,
  Blessing`) с сложностью, наградой и требованиями; `RomanceQuestService.Create`
  выбирает вид по вере/стадии/сиду, `Advance` двигает прогресс, `Complete` применяет
  награду.

---

## 6. Реакции NPC и последствия

`RomanceNpcReactions.Evaluate(context, action, relationship)` возвращает
`RomanceNpcReaction`: вид (`Delighted/Pleased/Flustered/Cautious/Offended/Refused`),
поправку к шансу −500…+500, жёсткий отказ, дополнительные дельты, риски, реплики и
`RomanceConsequence`.

Поправка складывается из:

- **Веры:** ортодоксы — +160 к формальному предложению/письму в храме и −220 к публичной
  нежности в храме/при свидетелях; реформисты — +60 за помощь, +20 за танец; сектанты —
  −300 чужаку, +60 «своему», +150 при репутации ≥ 600, −180 за публичность, −200 за
  поцелуй до `Dating`; племена — +180 танец, +120 подарок, +100 помощь, −80 письмо;
  хранители — +160 письмо, +120 формальность в храме, −120 публичность, −120 танец;
  светские — +60 свидание, −120 интимность в храме; рейдеры — +120 флирт, +100 танец,
  −100 письмо, −150 формальность в храме. В храме флирт/поцелуй дополнительно −200.
- **Марковских мыслей/тона:** `Love` +80, `Joy` +45, `Faith` +60 в храме / −40 вне,
  `Grief` −150, `Drunk` −100, `Aggression` −80, `Fear` −70; тон `Tender` +60, `Warm` +40,
  `Wry` +20, `Reverent` +30, `Aggressive` −120, `Fearful` −80, `Drunk` −60, `Dry` −20.
- **Настроения:** `Cheerful` +50, `Hopeful` +40, `Awed` +30, `Angry` −120, `Grieving` −160,
  `Afraid` −70, `Wary` −50, `Suspicious` −80, `Tired` −40 (масштабируется интенсивностью).
- **Социального:** сдержанность и свидетели при публичных действиях, камера (+риск
  скандала), розыск ≥ 3 (−120), розыск ≥ 5 и интимность — жёсткий отказ, репутация
  игрока (±100), отношение расы (−100…+60), отношение NPC (−100…+100), общая вера (+60),
  ревность при свидетелях.
- **Контекста:** похороны + публичное действие — жёсткий отказ и религиозное оскорбление;
  известный секрет при свидетелях — `SecretRevealed`.

`RomanceConsequence` — только данные: `TradeDiscountPermille` (0…500),
`MissionRewardPermille` (500…1800), `FactionStandingDelta` (−100…+100),
`FaithStandingDelta` (−100…+100), `WantedDelta` (−6…+6), `SpreadsRumor`, `ReachesMedia`,
`SecretRevealed`, `DiaryNote`, `MediaNote`; `Merge` берёт максимум скидок/наград,
складывает сдвиги и объединяет флаги с клампом.

---

## 7. Кооперативная романтика (игрок-игрок)

Только по взаимному согласию:

- **Приватность** (`RomanceCoopSettings`): `InvitePrivacy` и `GiftPrivacy` —
  `Nobody / Friends / Crew / Everyone`; `AllowPublicAffection` (по умолчанию `false`),
  `AllowPairTitles` (`true`), `ShareDiaryEntries` (`false`).
  `RomanceCoopSettings.Allows`: друзья — `Friend`/`Crew`, экипаж — только `Crew`, все —
  любой, никто — никому.
- **Приглашение** (`RomanceCoopService.Invite`): проверяет себя, блокировку, приватность,
  парный титул, существующую пару, кулдаун 120 с, лимит 3 ожидающих отправителя, дубликат
  вида; срок жизни 900 с; идентификатор/сид — детерминированно от участников, вида,
  секунды и счётчика; сообщения безопасные.
- **Ответ:** `Accept` — только получатель, только `Pending`, не истёкшее; для
  `Courtship/Date/PairTitle` создаётся `RomancePair` с детерминированным парным титулом
  (`RomancePairTitles.Create`). `Decline` — только получатель, без штрафов и без создания
  пары; `block: true` дополнительно блокирует отправителя. `Cancel` — только отправитель.
- **Блокировка:** `Block` помечает игрока и переводит его ожидающие приглашения в
  `Blocked`; `Unblock` снимает. Заблокированный не может приглашать.
- **Пара:** `SharedGiftCount`, `SharedAchievements` (до 8, без дубликатов), `PairedTitle`;
  `Breakup` — только участник пары, переводит `IsActive = false` и фиксирует секунду.
- **Данные для сервера:** `RomanceCoopService.Snapshot(state)` возвращает нормализованную
  независимую копию `RomanceCoopState` (без сетевого протокола); `RomanceCoopState`
  включает `OwnerId/OwnerName`, `Peers`, `Invites`, `Pairs`, `CurrentSecond` и
  нормализуется (лимиты 256/128/64, дубликаты и истёкшие приглашения чистятся).

Этика: отказ не влияет на статы, репутацию или достижения; блокировка всегда доступна;
настройки приватности по умолчанию — «друзья»; публичные проявления по умолчанию выключены;
обмен дневником — только по явному согласию.

---

## 8. Детерминизм и сиды

```
root = SeedHelper.Combine(worldSeed, FNV1a("romance"), contentVersion, rulesetVersion)
For(root, purpose, key, epoch, index) =
    Mix(root ^ Mix(purpose + G)) ^ ... Mix(key + G) ... Mix(epoch + G) ... Mix(index + G)
Pair(a, b) = SeedHelper.Combine(min(a,b), max(a,b), FNV1a("romance-pair"))
```

`G = 0x9E3779B97F4A7C15`, `Mix` — финализатор SplitMix64. Генератор профиля использует
`DeterministicRandom`; броски действий, подарков, свиданий, реакций, писем, поручений,
приглашений и парных титулов — только `RomanceSeeds`. В `src/Core/Romance/**` запрещены
и проверяются тестом: `DateTime`, `DateTimeOffset`, `System.Random`, `new Random(`,
`Random.Shared`, `Guid`, `GetHashCode`, `Godot`, `Console.WriteLine`, `Thread.Sleep`,
`Stopwatch`, `Environment.TickCount`, `CultureInfo.CurrentCulture`,
`CultureInfo.CurrentUICulture`. Вся текстовая арифметика — инвариантная (`InvariantCulture`
или интерполяция строк).

---

## 9. JSON-сохранение (schema 1)

`RomanceSaveState` содержит `schemaVersion: 1`, `contentVersion`, `rulesetVersion`,
`worldSeed`, `currentSecond`, счётчики (`totalActions/Gifts/Dates/Breakups/Marriages/Invites`),
`bonds` (`RomanceRelationship`, до 256) и `coop` (`RomanceCoopState`).

- `ToJson` — `System.Text.Json`, camelCase, строковые enum, индентация, без null-полей.
- `FromJson` бросает `InvalidDataException` на пустой/битый JSON, `null`, массив и
  неподдерживаемую `schemaVersion`; после чтения вызывает `Normalize`.
- `TryFromJson` не бросает и возвращает `false` для мусора.
- `Clamped` возвращает нормализованную копию.
- `Normalize` чинит null-коллекции, дубликаты связей по `(ownerId,targetId)`, связи с
  `targetId == 0`, отрицательные счётчики/секунды, клампит шкалы 0…1000, совместимость,
  историю (32), подарки (16), свидания (16), кулдауны (12, без дубликатов), флаги
  (вдовство сильнее разрыва, брак сильнее помолвки), коллекции кооп-состояния и срок
  приглашений.
- JSON культуронезависим и детерминирован (одинаковое состояние → одинаковая строка).

---

## 10. Безопасность, согласие и этика

- Контент — романтичный и безопасный: комплименты, письма, свидания, танец, поцелуй,
  брак и совместный быт описываются без откровенных сцен; «дети» и совместный быт
  ограничены флагом/заметкой и не моделируются физиологически.
- Никакого принуждения: жёсткий отказ NPC (`RefuseHard`) и отказ игрока всегда
  уважаются; отказ в коопе не имеет штрафов; блокировка прекращает любые предложения.
- Приватность по умолчанию: кооп-приглашения — только друзьям, публичные проявления
  выключены, дневник не расшаривается.
- Личные секреты не раскрываются автоматически: только риск `SecretExposure` и
  последствие-данные `SecretRevealed` при свидетелях.
- Никаких реальных оскорблений, откровенных описаний и запрещённых материалов; тексты
  проходят детерминированные шаблоны и ограничены по длине.

---

## 11. План интеграции (следующие фазы)

| Фаза | Что подключается |
|---|---|
| Phase 1 (Interaction) | `NpcChatInteraction` при намерениях-комплиментах/флирте вызывает `RomanceActionEvaluator` и `RomanceNpcReactions`; эффекты `NpcInteractionEffect` дополняются `RomanceConsequence` (доверие/уважение/скидка/розыск) |
| Phase 1 (Markov) | `MarkovSpeakerContext` и `ThoughtGenerator` передают `MarkovThoughtKind`/`MarkovTone` в `RomanceNpcContext`; любовные реплики и письма используют корпуса `Love` |
| Phase 1 (Chat/UI) | Чат и HUD показывают статус, приглашения, письма и реплики из `RomanceActionResult.Lines`/`RomanceNpcReaction.Lines`; экран отношений — только чтение состояния |
| Phase 1 (TTS) | `RomanceNpcReaction`/письма получают стиль и сид голоса через существующие `NpcInteractionLinks`/`VoiceStyle`, без нового синтеза |
| Phase 1 (Diary) | `RomanceConsequence.DiaryNote` и события `RomanceSource` передаются в `DiaryAutoWriter` как кандидаты; важность оценивает `DiaryInterestingnessModel` |
| Phase 2 (Simulation) | `WorldSimulation` хранит `RomanceSaveState` в `SaveGame`/снимке, применяет последствия к ценам, миссиям, фракциям, вере, розыску, СМИ; A-Life учитывает пары NPC и ревность |
| Phase 2 (Coop/Server) | `RomanceCoopState`/`Snapshot` становятся частью серверного состояния; хост валидирует приглашения, согласие и приватность, рассылает аддитивные сообщения |
| Phase 3 (Контент) | «Сердечные» квесты, письма, парные титулы, достижения, реакции фракций и религий, сюжетные последствия брака/вдовства |

---

## 12. Риски и ограничения

- Формулы Phase 0 — стартовый баланс; числа могут меняться при интеграции, но версия
  правил входит в корневой сид (`RulesetVersion`), поэтому старые сейвы не ломаются.
- Реакции NPC приближены к существующим `NpcTraits`/`MarkovTone`, но не заменяют
  полноценный `NpcChatInteraction`; возможны пересечения эффектов, которые нужно
  согласовать в Phase 1.
- Кооп-состояние локальное: серверная валидация, антиспам на уровне хоста и защита от
  подделки `FromId` появятся только с сетевым протоколом.
- Парные титулы и письма — процедурные шаблоны; художественные тексты и локализация —
  задача контентной фазы.
