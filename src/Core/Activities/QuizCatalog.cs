using System;
using System.Collections.Generic;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Activities;

/// <summary>Вопрос викторины «Катехизис Архитектора» с четырьмя вариантами ответа.</summary>
/// <param name="Id">Стабильный строковый идентификатор вопроса.</param>
/// <param name="Category">Короткая категория (догматы, «Смена», полёт, лор).</param>
/// <param name="Text">Текст вопроса.</param>
/// <param name="Choices">Ровно четыре варианта ответа.</param>
/// <param name="CorrectIndex">Индекс правильного варианта (0..3).</param>
/// <param name="Explanation">Короткий шутливый разбор ответа.</param>
public sealed record QuizQuestion(
    string Id,
    string Category,
    string Text,
    IReadOnlyList<string> Choices,
    int CorrectIndex,
    string Explanation);

/// <summary>
/// Встроенный пул вопросов «Катехизиса Архитектора» и детерминированная выборка колоды по сиду.
/// </summary>
/// <remarks>
/// Вопросы охватывают лор (<c>SCENARIO.md</c>), «Смену», управление полётом и бортовые системы.
/// Выборка зависит только от <c>(seed, serial)</c>: одинаковые аргументы всегда дают одинаковую
/// последовательность вопросов без повторов; <see cref="System.Random"/> не используется.
/// </remarks>
public static class QuizCatalog
{
    /// <summary>Сколько вопросов в одной партии по умолчанию.</summary>
    public const int DefaultQuestionCount = 8;

    /// <summary>Минимальное число вопросов в партии.</summary>
    public const int MinQuestionCount = 1;

    /// <summary>Максимальное число вопросов в партии.</summary>
    public const int MaxQuestionCount = 10;

    /// <summary>Число вариантов ответа у каждого вопроса.</summary>
    public const int ChoiceCount = 4;

    private const string SeedSalt = "activity-quiz";

    private static readonly QuizQuestion[] Questions =
    {
        new(
            "architect-vacation",
            "Догматы",
            "Куда ушёл Великий Архитектор, создав Вселенную?",
            new[] { "В бессрочный отпуск", "В бухгалтерию Ордена", "На пенсию в Odyalutai", "В соседнюю галактику" },
            0,
            "Запрос о статусе тикета так и остался без ответа."),
        new(
            "holy-texts",
            "Догматы",
            "Как называются священные тексты Вселенского Православия?",
            new[] { "Кодекс Архитектора", "Технические Мануалы", "Свитки Разрыва", "Логи Сервера" },
            1,
            "Написаны на древнем языке, которого никто не понимает."),
        new(
            "death-backup",
            "Догматы",
            "Чем, по вере Вселенского Православия, является смерть?",
            new[] { "Перезагрузкой роутера", "Штрафом Синдиката", "Плановым завершением сессии", "Потерей багажа" },
            2,
            "Бэкап души сделают. Когда — не сообщается."),
        new(
            "confession-diff",
            "Догматы",
            "В чём суть «Исповеди в Оффлайне»?",
            new[] { "Сжечь список грехов", "Отправить грехи в Орден", "Заплатить десятину", "Удалить лог грехов — бог увидит diff" },
            3,
            "Считается, что diff читается внимательнее, чем сам лог."),
        new(
            "data-communion",
            "Догматы",
            "Что делают во время обряда «Причастие Данными»?",
            new[] { "Загружают священные файлы", "Читают Мануалы вслух", "Скачивают топливо", "Молятся в тишине" },
            0,
            "Чем больше файлов, тем святее. Файлы всё равно никто не читает."),
        new(
            "soul-calibration",
            "Догматы",
            "«Калибровка Души» — это…",
            new[] { "Проверка щитов", "Медитация «на частоту Архитектора»", "Настройка гироскопа", "Пересчёт десятины" },
            1,
            "На практике — просто сидит в тишине и надеется."),
        new(
            "alien-name",
            "Догматы",
            "Как инопланетяне называют Великого Архитектора?",
            new[] { "Святой Администратор", "Отец-Основатель", "Великий Планировщик Ресурсов", "Хранитель Мануалов" },
            2,
            "Вселенское Православие у всех звучит почти одинаково."),
        new(
            "dark-rift",
            "Лор",
            "Что такое «Тёмный Разрыв»?",
            new[] { "Тишина, оборвавшая связь между галактиками", "Запретная зона у станции", "Сбой бортового ПК", "Название гипердвигателя" },
            0,
            "Пространство между галактиками просто «зашумело»."),
        new(
            "galaxy-256",
            "Лор",
            "Какая галактика официально «не существует»?",
            new[] { "Галактика #1 Sol", "Галактика #42", "Галактика #255", "Галактика #256 Odyalutai" },
            3,
            "Неофициально туда ведут порталы. Читерам Архитектор записывает в блокнотик."),
        new(
            "galaxy-count",
            "Лор",
            "Сколько галактик в известной вселенной Dark Space?",
            new[] { "256", "64", "1024", "42" },
            0,
            "От цветущих колоний до развалин с забытыми войнами."),
        new(
            "factions-order",
            "Лор",
            "Кому принадлежит девиз «Знание — это грех на максималках»?",
            new[] { "Империи Зари", "Синдикату Пустоты", "Ордену Хранителей", "Свободным Кланам" },
            2,
            "Орден хранит Мануалы и не даёт никому их читать."),
        new(
            "void-syndicate",
            "Лор",
            "Чем промышляет Синдикат Пустоты?",
            new[] { "Парадами и налогами", "Свободным перемещением чужих грузов", "Сбором десятины", "Выращиванием компота" },
            1,
            "«Пират? Нет-нет, я независимый предприниматель»."),
        new(
            "run-time",
            "Смена",
            "Сколько длится смена в M0 «Смена»?",
            new[] { "5 минут", "30 минут", "15 минут (900 с)", "До первого греха" },
            2,
            "900 секунд — и «Ещё рейс»."),
        new(
            "run-quota",
            "Смена",
            "Какая квота смены по кредитам?",
            new[] { "2500 кр.", "500 кр.", "10 000 кр.", "2500 грехов" },
            0,
            "Квота закрывается только контрактами."),
        new(
            "run-contracts",
            "Смена",
            "Сколько типов контрактов доступно в «Смене»?",
            new[] { "Один", "Три: доставка, разведка, снабжение", "Семь", "Семнадцать" },
            1,
            "Один активный контракт за раз — как одна исповедь."),
        new(
            "trade-goods",
            "Смена",
            "Сколько товаров на станционном рынке?",
            new[] { "9", "50", "256", "17" },
            3,
            "Классический рынок из 17 товаров."),
        new(
            "cargo-capacity",
            "Смена",
            "Какова вместимость трюма корабля в единицах товара?",
            new[] { "25", "100", "50", "Безлимит, как наглость Синдиката" },
            2,
            "50 единиц. Торт особой важности считается отдельно."),
        new(
            "refuel-price",
            "Смена",
            "Сколько стоит единица топлива при заправке на станции?",
            new[] { "3 кр.", "1 кр.", "10 кр.", "Бесплатно по молитве" },
            0,
            "Заправка по R — 3 кредита за единицу."),
        new(
            "cascade-key",
            "Полёт",
            "Какой клавишей активируется гипердвигатель «Каскадёр»?",
            new[] { "N", "J", "X", "G" },
            1,
            "J — «Каскадёр», N — автонавигация, X — суперкруиз, G — стыковка."),
        new(
            "cascade-stages",
            "Полёт",
            "Сколько каскадов в прыжке «Каскадёра»?",
            new[] { "1", "2", "3", "7" },
            2,
            "Три каскада, зарядка 3.5 с, кулдаун 10 с."),
        new(
            "autonav-key",
            "Полёт",
            "Какая клавиша включает автонавигацию к выбранной цели?",
            new[] { "J", "T", "F", "N" },
            3,
            "N ведёт корабль к цели, пока не вмешается реальность."),
        new(
            "gas-giant",
            "Полёт",
            "Что нельзя сделать с газовым гигантом?",
            new[] { "Увидеть на карте", "Приземлиться на него", "Пролететь рядом", "Назвать его грустно" },
            1,
            "Газовые гиганты не сажаются — только любоваться."),
        new(
            "ship-computer",
            "Борт",
            "Как называется бортовой ПК с 16-битной ВМ?",
            new[] { "«Архитектор-16»", "«Каскадёр-256»", "«Бэкап-88»", "«Компот-ПК»" },
            0,
            "Экран 32×12 и три встроенные прошивки."),
        new(
            "races-insects",
            "Лор",
            "Кто говорит: «Личность — это баг. Мы это исправили»?",
            new[] { "Рептилоиды", "Киборги", "Насекомообразные", "Люди" },
            2,
            "Коллективизм, ульи и эффективность ради роя."),
        new(
            "station-bar",
            "Станция",
            "Как называется буфет на станции?",
            new[] { "«Тихий груз»", "«Последний бэкап»", "«Утренняя Звезда»", "«Усталый штурман»" },
            3,
            "Там же стоит автомат «Хиты смены»."),
        new(
            "station-monk",
            "Станция",
            "Чем занят монах-бухгалтер в храме станции?",
            new[] { "Продажей топлива", "Приёмом грехов", "Проверкой билетов", "Караоке" },
            1,
            "Кто-то же должен считать грехи."),
        new(
            "reputation-range",
            "Лор",
            "В каком диапазоне находится репутация фракций?",
            new[] { "От −1000 до +1000", "От 0 до 100", "От −100 до +100", "От 0 до 2500" },
            0,
            "Влияет на цены, квесты и на то, поздоровается ли NPC."),
        new(
            "dock-key",
            "Полёт",
            "Какая клавиша отвечает за стыковку с целью?",
            new[] { "F", "X", "M", "G" },
            3,
            "G — стыковка, F — посадка/взлёт, M — рынок."),
    };

    /// <summary>Все вопросы пула в фиксированном порядке.</summary>
    public static IReadOnlyList<QuizQuestion> All => Questions;

    /// <summary>
    /// Детерминированно выбирает колоду вопросов без повторов по сиду комнаты и номеру партии.
    /// </summary>
    /// <param name="seed">Сидовый источник (обычно мировой сид комнаты).</param>
    /// <param name="count">Число вопросов в колоде (1..<see cref="MaxQuestionCount"/>, не больше размера пула).</param>
    /// <param name="serial">Номер партии в комнате (0, 1, 2…), чтобы следующие викторины отличались.</param>
    /// <returns>Колода вопросов; одинаковые аргументы всегда дают одинаковый результат.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Если <paramref name="count"/> вне допустимого диапазона или <paramref name="serial"/> отрицателен.
    /// </exception>
    public static IReadOnlyList<QuizQuestion> BuildDeck(ulong seed, int count = DefaultQuestionCount, int serial = 0)
    {
        int maxCount = Math.Min(MaxQuestionCount, Questions.Length);
        if (count < MinQuestionCount || count > maxCount)
        {
            throw new ArgumentOutOfRangeException(nameof(count), count, $"Число вопросов должно быть в диапазоне {MinQuestionCount}..{maxCount}.");
        }

        if (serial < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(serial), serial, "Номер партии не может быть отрицательным.");
        }

        var rng = new DeterministicRandom(SeedHelper.Combine(seed, SeedSalt, (ulong)(uint)serial));
        var indices = new List<int>(Questions.Length);
        for (int i = 0; i < Questions.Length; i++)
        {
            indices.Add(i);
        }

        rng.Shuffle(indices);
        var deck = new List<QuizQuestion>(count);
        for (int i = 0; i < count; i++)
        {
            deck.Add(Questions[indices[i]]);
        }

        return deck;
    }

    /// <summary>Возвращает индекс вопроса в <see cref="All"/> по его <see cref="QuizQuestion.Id"/> или -1.</summary>
    /// <param name="id">Идентификатор вопроса.</param>
    public static int IndexOfId(string? id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return -1;
        }

        for (int i = 0; i < Questions.Length; i++)
        {
            if (string.Equals(Questions[i].Id, id, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Проверяет целостность встроенного пула вопросов (уникальные id, 4 варианта, корректный индекс).</summary>
    /// <returns>Список найденных ошибок; пустой список — пул корректен.</returns>
    public static IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < Questions.Length; i++)
        {
            QuizQuestion q = Questions[i];
            if (string.IsNullOrWhiteSpace(q.Id) || !seen.Add(q.Id))
            {
                errors.Add($"Вопрос #{i}: пустой или повторяющийся id «{q.Id}».");
            }

            if (string.IsNullOrWhiteSpace(q.Text))
            {
                errors.Add($"Вопрос «{q.Id}»: пустой текст.");
            }

            if (q.Choices is null || q.Choices.Count != ChoiceCount)
            {
                errors.Add($"Вопрос «{q.Id}»: должно быть ровно {ChoiceCount} варианта.");
            }
            else
            {
                for (int c = 0; c < q.Choices.Count; c++)
                {
                    if (string.IsNullOrWhiteSpace(q.Choices[c]))
                    {
                        errors.Add($"Вопрос «{q.Id}»: пустой вариант #{c + 1}.");
                    }
                }

                if (q.CorrectIndex < 0 || q.CorrectIndex >= q.Choices.Count)
                {
                    errors.Add($"Вопрос «{q.Id}»: CorrectIndex {q.CorrectIndex} вне диапазона.");
                }
            }

            if (string.IsNullOrWhiteSpace(q.Explanation))
            {
                errors.Add($"Вопрос «{q.Id}»: пустой разбор.");
            }
        }

        // Проверяем, что правильные ответы распределены по всем четырём позициям.
        var usedPositions = new bool[ChoiceCount];
        foreach (QuizQuestion q in Questions)
        {
            if (q.CorrectIndex >= 0 && q.CorrectIndex < ChoiceCount)
            {
                usedPositions[q.CorrectIndex] = true;
            }
        }

        for (int i = 0; i < usedPositions.Length; i++)
        {
            if (!usedPositions[i])
            {
                errors.Add($"Правильный ответ ни разу не стоит на позиции {i + 1}.");
            }
        }

        return errors;
    }
}
