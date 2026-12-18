using System;
using System.Collections.Generic;
using System.Globalization;

namespace DarkSpace.Core.Wonders;

/// <summary>Вкладка журнала маленьких чудес.</summary>
public enum SmallWonderTab
{
    /// <summary>Все находки.</summary>
    All = 0,

    /// <summary>Только космос.</summary>
    Space = 1,

    /// <summary>Только станция.</summary>
    Station = 2,

    /// <summary>Только поверхность.</summary>
    Surface = 3,
}

/// <summary>Смысл строки в карточке чуда: панель сама выбирает шрифт и цвет.</summary>
public enum SmallWonderDetailKind
{
    /// <summary>Каталожный номер, место и редкость.</summary>
    Meta = 0,

    /// <summary>Заголовок.</summary>
    Title = 1,

    /// <summary>Запись журнала.</summary>
    Journal = 2,

    /// <summary>Пояснение поведения.</summary>
    Behavior = 3,

    /// <summary>Шутливая пометка.</summary>
    Humor = 4,

    /// <summary>Награда.</summary>
    Reward = 5,

    /// <summary>Время и счётчик.</summary>
    Time = 6,
}

/// <summary>Готовая строка карточки чуда.</summary>
public sealed class SmallWonderDetailLine
{
    /// <summary>Создаёт строку карточки.</summary>
    /// <param name="text">Текст строки.</param>
    /// <param name="kind">Смысл строки.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="text"/> равен <see langword="null"/>.</exception>
    public SmallWonderDetailLine(string text, SmallWonderDetailKind kind)
    {
        Text = text ?? throw new ArgumentNullException(nameof(text));
        Kind = kind;
    }

    /// <summary>Текст строки.</summary>
    public string Text { get; }

    /// <summary>Смысл строки.</summary>
    public SmallWonderDetailKind Kind { get; }
}

/// <summary>Элемент очереди тостов маленьких чудес.</summary>
public sealed class SmallWonderToastItem
{
    /// <summary>Создаёт элемент тоста из успешного срабатывания.</summary>
    /// <param name="definition">Описание чуда.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="definition"/> равен <see langword="null"/>.</exception>
    public SmallWonderToastItem(SmallWonderDefinition definition)
    {
        Definition = definition ?? throw new ArgumentNullException(nameof(definition));
    }

    /// <summary>Описание чуда.</summary>
    public SmallWonderDefinition Definition { get; }

    /// <summary>Идентификатор чуда.</summary>
    public string WonderId => Definition.Id;

    /// <summary>Заголовок тоста.</summary>
    public string Title => Definition.Title;

    /// <summary>Короткая запись журнала для тоста.</summary>
    public string Line => Definition.JournalLine;

    /// <summary>Строка награды для тоста.</summary>
    public string RewardLine => SmallWonderUiText.RewardLine(Definition);
}

/// <summary>
/// Детерминированная очередь тостов маленьких чудес: одна находка за раз, пауза между ними.
/// </summary>
/// <remarks>
/// Модель не использует часы: время приходит через <see cref="Tick"/> из игрового цикла.
/// Дубликаты по идентификатору чуда не ставятся в очередь, а переполнение тихо отбрасывает
/// новые тосты — чудо не должно превращаться в поток уведомлений.
/// </remarks>
public sealed class SmallWonderToastModel
{
    /// <summary>Сколько секунд тост висит на экране.</summary>
    public const double ToastSeconds = 4.2;

    /// <summary>Длительность появления, секунды.</summary>
    public const double FadeInSeconds = 0.22;

    /// <summary>Длительность исчезновения, секунды.</summary>
    public const double FadeOutSeconds = 0.45;

    /// <summary>Пауза между тостами, секунды.</summary>
    public const double GapSeconds = 0.25;

    /// <summary>Максимальная длина очереди (не считая текущего тоста).</summary>
    public const int MaxQueue = 4;

    private readonly Queue<SmallWonderToastItem> _queue = new();
    private SmallWonderToastItem? _current;
    private double _elapsed;
    private double _idle;

    /// <summary>Текущий тост или <see langword="null"/>.</summary>
    public SmallWonderToastItem? Current => _current;

    /// <summary>Сколько тостов ждёт в очереди.</summary>
    public int QueuedCount => _queue.Count;

    /// <summary>Показывается ли тост прямо сейчас.</summary>
    public bool IsShowing => _current is not null;

    /// <summary>Сколько секунд текущий тост уже висит.</summary>
    public double ElapsedSeconds => _elapsed;

    /// <summary>Сколько секунд текущему тосту осталось.</summary>
    public double RemainingSeconds => _current is null ? 0.0 : Math.Max(0.0, ToastSeconds - _elapsed);

    /// <summary>Прозрачность текущего тоста 0–1 (плавное появление и исчезновение).</summary>
    public float Alpha01
    {
        get
        {
            if (_current is null)
            {
                return 0f;
            }

            double fadeIn = FadeInSeconds <= 0.0 ? 1.0 : _elapsed / FadeInSeconds;
            double fadeOut = FadeOutSeconds <= 0.0 ? 1.0 : (ToastSeconds - _elapsed) / FadeOutSeconds;
            double alpha = Math.Min(fadeIn, fadeOut);
            return (float)Math.Clamp(alpha, 0.0, 1.0);
        }
    }

    /// <summary>
    /// Пытается поставить успешное первое открытие в очередь. Награда и повторные срабатывания
    /// тост не порождают.
    /// </summary>
    /// <param name="result">Результат срабатывания.</param>
    /// <returns>Истина, если тост принят в очередь или показан сразу.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="result"/> равен <see langword="null"/>.</exception>
    public bool Enqueue(SmallWonderTriggerResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (!result.IsSuccess || !result.JournalEntryCreated || result.Definition is null)
        {
            return false;
        }

        string id = result.Definition.Id;
        if (_current is not null && string.Equals(_current.WonderId, id, StringComparison.Ordinal))
        {
            return false;
        }

        foreach (SmallWonderToastItem queued in _queue)
        {
            if (string.Equals(queued.WonderId, id, StringComparison.Ordinal))
            {
                return false;
            }
        }

        var item = new SmallWonderToastItem(result.Definition);
        if (_current is null)
        {
            _current = item;
            _elapsed = 0.0;
            _idle = 0.0;
            return true;
        }

        if (_queue.Count >= MaxQueue)
        {
            return false;
        }

        _queue.Enqueue(item);
        return true;
    }

    /// <summary>Продвигает таймеры тостов на игровую дельту (секунды).</summary>
    /// <param name="delta">Дельта времени; отрицательные и нечисловые значения считаются нулём.</param>
    public void Tick(double delta)
    {
        double dt = double.IsFinite(delta) ? Math.Clamp(delta, 0.0, 0.25) : 0.0;
        if (_current is not null)
        {
            _elapsed += dt;
            if (_elapsed >= ToastSeconds)
            {
                _current = null;
                _elapsed = 0.0;
                _idle = 0.0;
            }

            return;
        }

        _idle += dt;
        if (_idle >= GapSeconds && _queue.Count > 0)
        {
            _current = _queue.Dequeue();
            _elapsed = 0.0;
            _idle = 0.0;
        }
    }

    /// <summary>Очищает текущий тост и очередь.</summary>
    public void Clear()
    {
        _current = null;
        _queue.Clear();
        _elapsed = 0.0;
        _idle = 0.0;
    }
}

/// <summary>
/// Модель журнала маленьких чудес для PS1-панели: вкладки, выбор, строки карточки.
/// </summary>
/// <remarks>
/// Модель чистая и не знает о Godot. Панель вызывает <see cref="Bind"/> после смены журнала
/// (например, после загрузки сейва) и рисует строки из <see cref="Rows"/> и
/// <see cref="BuildDetailLines"/>.
/// </remarks>
public sealed class SmallWonderJournalModel
{
    private SmallWonderJournal _journal;

    /// <summary>Создаёт модель для журнала.</summary>
    /// <param name="journal">Журнал; <see langword="null"/> заменяется пустым.</param>
    public SmallWonderJournalModel(SmallWonderJournal? journal = null)
    {
        _journal = journal ?? new SmallWonderJournal();
    }

    /// <summary>Текущая вкладка.</summary>
    public SmallWonderTab Tab { get; private set; } = SmallWonderTab.All;

    /// <summary>Индекс выбранной строки в <see cref="Rows"/>; −1, если строк нет.</summary>
    public int SelectedIndex { get; private set; }

    /// <summary>Текущий журнал.</summary>
    public SmallWonderJournal Journal => _journal;

    /// <summary>Привязывает модель к новому журналу и сбрасывает выбор.</summary>
    /// <param name="journal">Новый журнал.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="journal"/> равен <see langword="null"/>.</exception>
    public void Bind(SmallWonderJournal journal)
    {
        _journal = journal ?? throw new ArgumentNullException(nameof(journal));
        SelectedIndex = 0;
    }

    /// <summary>Переключает вкладку и сбрасывает выбор.</summary>
    /// <param name="tab">Новая вкладка.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если вкладка неизвестна.</exception>
    public void SetTab(SmallWonderTab tab)
    {
        if (!Enum.IsDefined(typeof(SmallWonderTab), tab))
        {
            throw new ArgumentOutOfRangeException(nameof(tab), tab, "Неизвестная вкладка журнала маленьких чудес.");
        }

        Tab = tab;
        SelectedIndex = 0;
    }

    /// <summary>Возвращает строки журнала для текущей вкладки: сначала редкие, затем по номеру.</summary>
    public IReadOnlyList<SmallWonderRecord> Rows
    {
        get
        {
            var rows = new List<SmallWonderRecord>();
            foreach (SmallWonderRecord record in _journal.Records)
            {
                SmallWonderDefinition? definition = SmallWonderCatalog.Find(record.Id);
                if (MatchesTab(definition?.Realm, Tab))
                {
                    rows.Add(record);
                }
            }

            rows.Sort(CompareRows);
            return rows;
        }
    }

    /// <summary>Выбранная запись или <see langword="null"/>, если строк нет.</summary>
    public SmallWonderRecord? SelectedRecord
    {
        get
        {
            IReadOnlyList<SmallWonderRecord> rows = Rows;
            if (rows.Count == 0)
            {
                return null;
            }

            int index = Math.Clamp(SelectedIndex, 0, rows.Count - 1);
            return rows[index];
        }
    }

    /// <summary>Сдвигает выбор по кругу.</summary>
    /// <param name="delta">Сдвиг; положительный — вниз, отрицательный — вверх.</param>
    public void MoveSelection(int delta)
    {
        IReadOnlyList<SmallWonderRecord> rows = Rows;
        if (rows.Count == 0)
        {
            SelectedIndex = 0;
            return;
        }

        int count = rows.Count;
        int next = (SelectedIndex + (delta % count) + count) % count;
        SelectedIndex = next;
    }

    /// <summary>Выбирает строку по индексу (с приведением к допустимому диапазону).</summary>
    /// <param name="index">Индекс строки.</param>
    public void SelectRow(int index)
    {
        IReadOnlyList<SmallWonderRecord> rows = Rows;
        SelectedIndex = rows.Count == 0 ? 0 : Math.Clamp(index, 0, rows.Count - 1);
    }

    /// <summary>Число записей на вкладке без построения полного списка.</summary>
    /// <param name="tab">Вкладка.</param>
    public int CountFor(SmallWonderTab tab)
    {
        int count = 0;
        foreach (SmallWonderRecord record in _journal.Records)
        {
            SmallWonderDefinition? definition = SmallWonderCatalog.Find(record.Id);
            if (MatchesTab(definition?.Realm, tab))
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>Строка состояния над списком: сколько найдено и сколько редких наград.</summary>
    public string HeaderLine
    {
        get
        {
            int rare = 0;
            foreach (SmallWonderRecord record in _journal.Records)
            {
                SmallWonderDefinition? definition = SmallWonderCatalog.Find(record.Id);
                if (definition is not null && definition.HasRareReward && record.RewardClaimed)
                {
                    rare++;
                }
            }

            return string.Create(
                CultureInfo.InvariantCulture,
                $"Найдено {_journal.Count} из {SmallWonderCatalog.TotalCount} · редких наград: {rare}");
        }
    }

    /// <summary>Строит строки карточки выбранной записи.</summary>
    /// <param name="record">Запись журнала.</param>
    /// <returns>Строки карточки в порядке отображения.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="record"/> равен <see langword="null"/>.</exception>
    public IReadOnlyList<SmallWonderDetailLine> BuildDetailLines(SmallWonderRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        SmallWonderDefinition? definition = SmallWonderCatalog.Find(record.Id);
        if (definition is null)
        {
            return new[]
            {
                new SmallWonderDetailLine("Неизвестное чудо · " + record.Id, SmallWonderDetailKind.Meta),
                new SmallWonderDetailLine("Каталог изменился, но запись сохранена.", SmallWonderDetailKind.Journal),
            };
        }

        string meta = string.Create(
            CultureInfo.InvariantCulture,
            $"{definition.CatalogId} · {SmallWonderUiText.RealmLabel(definition.Realm)} · {SmallWonderUiText.RarityLabel(definition.Rarity)}");
        string time = string.Create(
            CultureInfo.InvariantCulture,
            $"Впервые: {SmallWonderTime.Clock(record.FirstSeenSecond)} · срабатываний: {record.DiscoveredCount}");

        return new[]
        {
            new SmallWonderDetailLine(meta, SmallWonderDetailKind.Meta),
            new SmallWonderDetailLine(definition.Title, SmallWonderDetailKind.Title),
            new SmallWonderDetailLine(definition.JournalLine, SmallWonderDetailKind.Journal),
            new SmallWonderDetailLine(definition.BehaviorLine, SmallWonderDetailKind.Behavior),
            new SmallWonderDetailLine(definition.HumorLine, SmallWonderDetailKind.Humor),
            new SmallWonderDetailLine(SmallWonderUiText.RewardLine(definition), SmallWonderDetailKind.Reward),
            new SmallWonderDetailLine(time, SmallWonderDetailKind.Time),
        };
    }

    private static bool MatchesTab(SmallWonderRealm? realm, SmallWonderTab tab) => tab switch
    {
        SmallWonderTab.All => true,
        SmallWonderTab.Space => realm == SmallWonderRealm.Space,
        SmallWonderTab.Station => realm == SmallWonderRealm.Station,
        SmallWonderTab.Surface => realm == SmallWonderRealm.Surface,
        _ => false,
    };

    private static int CompareRows(SmallWonderRecord a, SmallWonderRecord b)
    {
        SmallWonderDefinition? definitionA = SmallWonderCatalog.Find(a.Id);
        SmallWonderDefinition? definitionB = SmallWonderCatalog.Find(b.Id);
        int rarityA = definitionA is null ? -1 : (int)definitionA.Rarity;
        int rarityB = definitionB is null ? -1 : (int)definitionB.Rarity;
        int byRarity = rarityB.CompareTo(rarityA);
        if (byRarity != 0)
        {
            return byRarity;
        }

        string catalogA = definitionA?.CatalogId ?? a.Id;
        string catalogB = definitionB?.CatalogId ?? b.Id;
        int byCatalog = string.CompareOrdinal(catalogA, catalogB);
        return byCatalog != 0 ? byCatalog : string.CompareOrdinal(a.Id, b.Id);
    }
}

/// <summary>Чистое форматирование подписей маленьких чудес для HUD, тостов и панели.</summary>
public static class SmallWonderUiText
{
    /// <summary>Русская подпись пространства.</summary>
    /// <param name="realm">Пространство.</param>
    public static string RealmLabel(SmallWonderRealm realm) => realm switch
    {
        SmallWonderRealm.Space => "КОСМОС",
        SmallWonderRealm.Station => "СТАНЦИЯ",
        SmallWonderRealm.Surface => "ПОВЕРХНОСТЬ",
        _ => "НЕИЗВЕСТНО",
    };

    /// <summary>Русская подпись редкости в нижнем регистре.</summary>
    /// <param name="rarity">Редкость.</param>
    public static string RarityLabel(SmallWonderRarity rarity) => rarity switch
    {
        SmallWonderRarity.Common => "обычное",
        SmallWonderRarity.Uncommon => "необычное",
        SmallWonderRarity.Rare => "редкое",
        SmallWonderRarity.Legendary => "легендарное",
        _ => "неизвестное",
    };

    /// <summary>Короткая подсказка, как найти чудо.</summary>
    /// <param name="trigger">Способ обнаружения.</param>
    public static string TriggerHint(SmallWonderTriggerKind trigger) => trigger switch
    {
        SmallWonderTriggerKind.Proximity => "рядом",
        SmallWonderTriggerKind.Scan => "сканер",
        SmallWonderTriggerKind.Observation => "наблюдение",
        _ => "неизвестно",
    };

    /// <summary>Строка награды для карточки и тоста.</summary>
    /// <param name="definition">Описание чуда.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="definition"/> равен <see langword="null"/>.</exception>
    public static string RewardLine(SmallWonderDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        string rare = definition.HasRareReward ? " · редкая" : string.Empty;
        return "Награда: " + definition.Reward.Title + rare;
    }

    /// <summary>Заголовок тоста: редкость и пространство.</summary>
    /// <param name="definition">Описание чуда.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="definition"/> равен <see langword="null"/>.</exception>
    public static string ToastTitle(SmallWonderDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"ЧУДО · {RarityLabel(definition.Rarity)} · {RealmLabel(definition.Realm)}");
    }

    /// <summary>Подпись остатка кулдауна для отладки и журнала.</summary>
    /// <param name="seconds">Остаток, секунды.</param>
    public static string CooldownLabel(double seconds)
    {
        if (!double.IsFinite(seconds) || seconds <= 0.0)
        {
            return "готово";
        }

        long whole = (long)Math.Ceiling(seconds);
        return string.Create(CultureInfo.InvariantCulture, $"ещё {whole} с");
    }

    /// <summary>Обрезает строку по границе символов и добавляет многоточие.</summary>
    /// <param name="text">Исходный текст.</param>
    /// <param name="maxLength">Максимальная длина результата (не меньше 2).</param>
    /// <returns>Короткая строка, всегда не длиннее <paramref name="maxLength"/>.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="text"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="maxLength"/> меньше 2.</exception>
    public static string Fit(string text, int maxLength)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (maxLength < 2)
        {
            throw new ArgumentOutOfRangeException(nameof(maxLength), maxLength, "Максимальная длина должна быть не меньше 2.");
        }

        if (text.Length <= maxLength)
        {
            return text;
        }

        return text[..(maxLength - 1)].TrimEnd() + "…";
    }
}
