using System;
using System.Collections.Generic;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Social.DrawingBoard;

/// <summary>Личность критика-оценщика: NPC буфета и его шкалы характера (0..100).</summary>
/// <param name="NpcId">Стабильный id NPC (<c>bartender</c>, <c>passenger</c>, …).</param>
/// <param name="Name">Отображаемое имя критика.</param>
/// <param name="Humor">Юмор: любит хаос, плотность и абсурд.</param>
/// <param name="Discipline">Дисциплина: любит симметрию и аккуратность.</param>
/// <param name="Curiosity">Любопытство: любит разнообразие цветов.</param>
/// <param name="Aggression">Агрессия: терпит «кровь» и тёмные оттенки.</param>
/// <param name="Piety">Религиозность: любит центрированные «иконы».</param>
public sealed record DrawingBoardCriticProfile(
    string NpcId,
    string Name,
    int Humor,
    int Discipline,
    int Curiosity,
    int Aggression,
    int Piety);

/// <summary>Итог оценки рисунка NPC: балл 0..10, заголовок вердикта и шутливая реплика.</summary>
/// <param name="Score">Балл 0..10.</param>
/// <param name="NpcId">Стабильный id критика.</param>
/// <param name="CriticName">Имя критика.</param>
/// <param name="Headline">Короткий заголовок вердикта, например «СОЙДЁТ».</param>
/// <param name="Comment">Шутливая реплика критика.</param>
/// <param name="Seed">Детерминированный сид вердикта (мировой сид + NPC + хеш доски).</param>
public sealed record DrawingBoardReview(
    int Score,
    string NpcId,
    string CriticName,
    string Headline,
    string Comment,
    ulong Seed)
{
    /// <summary>Строка для UI: «Бармен: 7/10 · ШЕДЕВР».</summary>
    public string Summary => CriticName + ": " + Score.ToString(System.Globalization.CultureInfo.InvariantCulture) + "/10 · " + Headline;
}

/// <summary>
/// Детерминированный критик стенных рисунков: считает балл 0..10 из содержимого доски,
/// мирового сида и личности NPC.
/// </summary>
/// <remarks>
/// <para>
/// Никаких <see cref="System.Random"/> и системных часов: вердикт — чистая функция от
/// <see cref="DrawingBoardSnapshot"/>, <c>worldSeed</c> и id NPC. Один и тот же рисунок в той же
/// вселенной всегда получает один и тот же балл, реплику и заголовок.
/// </para>
/// <para>
/// Сигналы простые и объяснимые: заполнение, разнообразие цветов, симметрия, число мазков,
/// «кровь» (красные клетки) и центрированность. Личность NPC меняет вес сигналов, а хеш рисунка
/// даёт детерминированную «настроенческую» поправку — критик не машина, но и не бросок кубика.
/// </para>
/// </remarks>
public static class DrawingBoardCritic
{
    /// <summary>Id бармена буфета (критик по умолчанию).</summary>
    public const string BartenderId = "bartender";

    /// <summary>Id критика по умолчанию, если NPC не из буфета.</summary>
    public const string DefaultCriticId = "crew_critic";

    private const int MaxScore = 10;

    private static readonly string[] Headlines =
    {
        "ПУСТОТА",
        "МАЗНЯ",
        "ЭСКИЗ",
        "СОЙДЁТ",
        "ПРИЛИЧНО",
        "ХОРОШО",
        "ТАЛАНТЛИВО",
        "ШЕДЕВР",
        "ШЕДЕВР",
        "ИКОНА СМЕНЫ",
        "АРХИТЕКТОР ОДОБРЯЕТ",
    };

    private static readonly string[][] GenericBands =
    {
        new[]
        {
            "Это не рисунок, это диагностика пустоты.",
            "Холст девственный. Как совесть после смены.",
            "Тут рисовал только вакуум. Ему тоже зачтут.",
        },
        new[]
        {
            "Наскальная живопись, но без наскала.",
            "Я видел хуже. В протоколе аварии.",
            "Пять мазков, три цвета, ноль идей.",
        },
        new[]
        {
            "Кто-то пытался. Пытаться — тоже работа.",
            "Это эскиз к чему-то большему. Надеюсь.",
            "Повесим у туалета. Там не смотрят.",
        },
        new[]
        {
            "Сойдёт. За пиво — сойдёт точно.",
            "Не шедевр, но и не пятно на репутации.",
            "Уровень «нарисовал в детстве и горжусь».",
        },
        new[]
        {
            "Уже похоже на искусство. Уже страшно.",
            "Неплохо! Держи салфетку и продолжай.",
            "За такое на станциях дают второй компот.",
        },
        new[]
        {
            "Хорошо. Прям хорошо. Не порти.",
            "Такое вешают в баре. Такое переживёт смену.",
            "Гармония, цвет, композиция. Кто вы и что с вами?",
        },
        new[]
        {
            "Талантливо. Подозрительно талантливо.",
            "Ты уверен, что ты пилот, а не художник?",
            "Это не рисунок, это заявка на повышение.",
        },
        new[]
        {
            "Шедевр буфета. Рамку найдём.",
            "Такое снится Архитектору после удачной смены.",
            "Я бы повесил. Но сначала отдышусь.",
        },
        new[]
        {
            "Шедевр. Молча. Без комментариев. Всё.",
            "Станция теперь культурный центр. Кто бы мог.",
            "Это нужно показывать инспекции вместо отчётов.",
        },
        new[]
        {
            "Икона смены. Не трогать. Никому.",
            "Я видел Архитектора. Он был в восторге. Наверное.",
            "Так рисует только тот, кто не спал трое суток зря.",
        },
        new[]
        {
            "Архитектор одобряет. Я — нет. Я завидую.",
            "Это уже не рисунок. Это реликвия.",
            "Всё. Я увольняюсь в художники. Учи меня.",
        },
    };

    private static readonly Dictionary<string, string[]> NpcBands = new(StringComparer.Ordinal)
    {
        [BartenderId] = new[]
        {
            "Бар пустой, холст пустой. Иди нарисуй хоть кружку.",
            "Я такой мазнёй счёт за смену не закрою.",
            "Эскиз? Ну, повешу над бочкой. Никто не заметит.",
            "Сойдёт. За борщ — сойдёт. За компот — почти.",
            "Неплохо. Налей себе чай, художник.",
            "Хорошо! Рамка за мой счёт. Салфетку потом вернёшь.",
            "Талантливо. И не пьёшь, наверное, поэтому.",
            "Шедевр. Висит до первой драки. Дальше — я в сторонке.",
            "Икона. Только не проси за неё скидку.",
            "Архитектор одобряет. А я всё ещё считаю салфетки.",
            "Это лучше, чем моя жизнь. Не повторяй никому.",
        },
        ["passenger"] = new[]
        {
            "Пусто. Как мой чемодан после таможни.",
            "Это не рисунок, это опись утрат.",
            "Пять линий. Как у меня в маршрутном листе.",
            "Сойдёт, я всё равно дальше на перекладных.",
            "Прилично! У меня такого в блокноте нет.",
            "Хорошо! Возьму в дорогу, если не выкинут.",
            "Талантливо. Может, зря я в пассажиры пошёл.",
            "Шедевр! Заверну в пакет и не помну.",
            "Икона смены. Мама была бы довольна.",
            "Я такое видел в музее. Нас оттуда выгнали.",
            "Архитектор одобряет! А где багажная бирка?",
        },
        ["monk"] = new[]
        {
            "Пустота учит. Но не рисует.",
            "Грех мазни не в линиях, а в намерении.",
            "Покаяние начато. Продолжай линию.",
            "Сойдёт за послушание. Скромность — тоже талант.",
            "Прилично! Аккуратность — сестра веры.",
            "Хорошо! Линии прямые, помыслы тоже.",
            "Талантливо. Веди линию, как молитву.",
            "Шедевр. Не сотвори себе кумира… ладно, одного можно.",
            "Икона смены. Поставлю рядом с настоящей. Осторожно.",
            "Архитектор одобряет. Я — смиряюсь.",
            "Благодать. И ещё пара симметрий — и свято.",
        },
        ["clerk"] = new[]
        {
            "Бланк пуст. Отправляю в архив.",
            "Форма не соблюдена. Балл не проставлю.",
            "Эскиз зарегистрирован. Оценка: ноль.",
            "Сойдёт как черновик декларации.",
            "Прилично. Отсутствуют подписи и штамп.",
            "Хорошо! Почти по инструкции.",
            "Талантливо. Заявление принято.",
            "Шедевр. Внесите в опись. В трёх копиях.",
            "Икона смены. Хранить в сейфе, не в баре.",
            "Архитектор одобряет. Я подготовлю форму одобрения.",
            "Поразительная точность. Кто вы и почему без допуска?",
        },
        ["engineer"] = new[]
        {
            "Тут нечего чинить. И это худшее.",
            "Сварка ровнее. Не обижайся.",
            "Эскиз? Схема без допусков. Пальцы держу скрещенными.",
            "Сойдёт. Как временный хомут.",
            "Прилично! Нагрузку держит?",
            "Хорошо! Я бы даже подписал акт.",
            "Талантливо. Подай заявку на чертёжника.",
            "Шедевр! Допуски в норме, швы красивые.",
            "Икона смены. Заказываю такую же на корпус.",
            "Архитектор одобряет. Я выписал тебе наряд.",
            "Инженерно безупречно. Я молчу от уважения.",
        },
        ["fan"] = new[]
        {
            "Пустота? Это тоже ответ Архитектору.",
            "Это… ритуальный хаос. Я запишу.",
            "Эскиз, но с душой. Секта одобряет эксперименты.",
            "Сойдёт. Архитектор иногда тоже плещется.",
            "Прилично! Чувствуется рука фаната.",
            "Хорошо! Я видел это во сне. Ты подглядывал?",
            "Талантливо. Отдам в архив святынь.",
            "Шедевр! Я должен сообщить братьям.",
            "Икона смены. Паломничество откроем в среду.",
            "Архитектор одобряет! Он мне сам сказал. Мы давно знакомы.",
            "Это не рисунок. Это послание. Я плачу.",
        },
    };

    /// <summary>Профиль критика для NPC буфета (детерминированно варьируется мировым сидом).</summary>
    /// <param name="npcId">Стабильный id NPC.</param>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <returns>Личность с характером, сдвинутым псевдослучайно (но воспроизводимо) по сиду.</returns>
    public static DrawingBoardCriticProfile ProfileFor(string? npcId, ulong worldSeed)
    {
        string id = string.IsNullOrWhiteSpace(npcId) ? DefaultCriticId : npcId.Trim().ToLowerInvariant();
        DrawingBoardCriticProfile baseProfile = id switch
        {
            BartenderId => new DrawingBoardCriticProfile(BartenderId, "Бармен", 76, 38, 55, 44, 30),
            "passenger" => new DrawingBoardCriticProfile(id, "Пассажир с чемоданом", 62, 67, 48, 22, 56),
            "monk" => new DrawingBoardCriticProfile(id, "Монах-бухгалтер", 31, 89, 40, 12, 93),
            "clerk" => new DrawingBoardCriticProfile(id, "Клерк контрактов", 26, 84, 30, 35, 44),
            "engineer" => new DrawingBoardCriticProfile(id, "Инженер-снабженец", 49, 72, 78, 28, 25),
            "fan" => new DrawingBoardCriticProfile(id, "Фанат Архитектора", 58, 21, 88, 18, 96),
            _ => new DrawingBoardCriticProfile(DefaultCriticId, "Сменный критик", 50, 50, 50, 50, 50),
        };

        ulong noise = SeedHelper.Combine(worldSeed, "drawing-critic-profile", SeedHelper.FromString(id));
        return baseProfile with
        {
            Humor = Nudge(baseProfile.Humor, noise, 0),
            Discipline = Nudge(baseProfile.Discipline, noise, 1),
            Curiosity = Nudge(baseProfile.Curiosity, noise, 2),
            Aggression = Nudge(baseProfile.Aggression, noise, 3),
            Piety = Nudge(baseProfile.Piety, noise, 4),
        };
    }

    /// <summary>Считает вердикт критика по снимку доски.</summary>
    /// <param name="snapshot">Снимок доски (может быть пустым).</param>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="npcId">Стабильный id NPC-критика.</param>
    /// <returns>Балл 0..10, заголовок, реплика и сид вердикта.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="snapshot"/> равен <see langword="null"/>.</exception>
    public static DrawingBoardReview Review(DrawingBoardSnapshot snapshot, ulong worldSeed, string? npcId)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        DrawingBoardCriticProfile profile = ProfileFor(npcId, worldSeed);
        int score = ScoreFor(snapshot, worldSeed, profile, out ulong verdictSeed);
        string headline = Headlines[Math.Clamp(score, 0, Headlines.Length - 1)];
        string comment = PickComment(profile.NpcId, score, verdictSeed);
        return new DrawingBoardReview(score, profile.NpcId, profile.Name, headline, comment, verdictSeed);
    }

    /// <summary>
    /// Считает балл 0..10 для снимка и профиля критика (чистая функция).
    /// </summary>
    /// <param name="snapshot">Снимок доски.</param>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="profile">Личность критика.</param>
    /// <param name="verdictSeed">Детерминированный сид вердикта.</param>
    /// <returns>Балл 0..10.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="snapshot"/> или <paramref name="profile"/> равны <see langword="null"/>.</exception>
    public static int ScoreFor(
        DrawingBoardSnapshot snapshot,
        ulong worldSeed,
        DrawingBoardCriticProfile profile,
        out ulong verdictSeed)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(profile);
        verdictSeed = SeedHelper.Combine(
            worldSeed,
            SeedHelper.FromString(profile.NpcId),
            snapshot.Hash);

        int total = Math.Max(1, snapshot.Width * snapshot.Height);
        int inked = snapshot.InkedCells;
        if (inked == 0)
        {
            return 0;
        }

        double coverage = (double)inked / total;
        int[] colorCounts = new int[DrawingBoardPalette.InkCount];
        int redCells = 0;
        int centerInked = 0;
        int centerTotal = 0;
        int centerX0 = snapshot.Width / 4;
        int centerX1 = snapshot.Width - centerX0;
        int centerY0 = snapshot.Height / 4;
        int centerY1 = snapshot.Height - centerY0;
        for (int y = 0; y < snapshot.Height; y++)
        {
            for (int x = 0; x < snapshot.Width; x++)
            {
                int index = snapshot.CellAt(x, y);
                if (index == DrawingBoardPalette.EmptyIndex)
                {
                    continue;
                }

                colorCounts[index]++;
                if (index == 4)
                {
                    redCells++;
                }

                if (x >= centerX0 && x < centerX1 && y >= centerY0 && y < centerY1)
                {
                    centerInked++;
                }
            }
        }

        for (int y = centerY0; y < centerY1; y++)
        {
            for (int x = centerX0; x < centerX1; x++)
            {
                centerTotal++;
            }
        }

        int distinctColors = 0;
        for (int i = 1; i < colorCounts.Length; i++)
        {
            if (colorCounts[i] > 0)
            {
                distinctColors++;
            }
        }

        double symmetry = Symmetry01(snapshot);
        double fillScore = Math.Clamp(coverage / 0.30, 0.0, 1.0);
        double varietyScore = Math.Clamp(distinctColors / 5.0, 0.0, 1.0);
        double strokeScore = Math.Clamp(snapshot.StrokeCount / 24.0, 0.0, 1.0);
        double bloodRatio = (double)redCells / Math.Max(1, inked);
        double bloodScore = bloodRatio >= 0.10 ? Math.Clamp(bloodRatio * 2.0, 0.0, 1.0) : 0.0;
        double centerRatio = centerTotal == 0 ? 0.0 : (double)centerInked / centerTotal;
        double iconScore = Math.Clamp(centerRatio / 0.45, 0.0, 1.0);

        double raw = 2.0
            + (fillScore * 2.4)
            + (varietyScore * (1.2 + (profile.Curiosity / 250.0)))
            + (symmetry * (0.6 + (profile.Discipline / 200.0)))
            + (strokeScore * (0.4 + (profile.Humor / 250.0)))
            + (bloodScore * (0.5 * profile.Aggression / 100.0))
            + (iconScore * (0.4 * profile.Piety / 100.0));

        // Детерминированная «настроенческая» поправка: −0.7..+0.7 балла, без RNG и часов.
        double jitter = (((verdictSeed % 5) - 2) * 0.35);

        int score = (int)Math.Round(raw + jitter, MidpointRounding.AwayFromZero);
        return Math.Clamp(score, 0, MaxScore);
    }

    private static double Symmetry01(DrawingBoardSnapshot snapshot)
    {
        int width = snapshot.Width;
        int height = snapshot.Height;
        int same = 0;
        int inked = 0;
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < (width + 1) / 2; x++)
            {
                int left = snapshot.CellAt(x, y);
                int right = snapshot.CellAt(width - 1 - x, y);
                if (left != DrawingBoardPalette.EmptyIndex || right != DrawingBoardPalette.EmptyIndex)
                {
                    inked++;
                    if (left == right)
                    {
                        same++;
                    }
                }
            }
        }

        return inked == 0 ? 0.0 : (double)same / inked;
    }

    private static string PickComment(string npcId, int score, ulong seed)
    {
        string[] generic = GenericBands[Math.Clamp(score, 0, GenericBands.Length - 1)];
        string genericLine = generic[(int)(seed % (ulong)generic.Length)];
        if (NpcBands.TryGetValue(npcId, out string[]? banded) && banded.Length > 0)
        {
            // Две трети вердиктов — «характерные» реплики NPC, остальное — общие: критик не заедает.
            bool useNpcLine = ((seed >> 8) % 3UL) != 0UL;
            if (useNpcLine)
            {
                return banded[Math.Clamp(score, 0, banded.Length - 1)];
            }
        }

        return genericLine;
    }

    private static int Nudge(int value, ulong seed, int axis)
        => Math.Clamp(value + (int)(((seed >> (axis * 5)) % 17UL) - 8), 0, 100);
}