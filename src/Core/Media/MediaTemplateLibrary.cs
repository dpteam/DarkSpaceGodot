using System;

namespace DarkSpace.Core.Media;

/// <summary>
/// Библиотека русских шаблонов заголовков, лидов и абзацев для инопланетных СМИ.
/// </summary>
/// <remarks>
/// <para>
/// Шаблоны содержат только именованные плейсхолдеры (<c>{subject}</c>, <c>{address}</c>,
/// <c>{distance}</c>, <c>{direction}</c>, <c>{date}</c> и другие). Подстановку выполняет
/// <see cref="MediaArticleGenerator"/>; сама библиотека не зависит от культуры, времени и
/// состояния мира.
/// </para>
/// <para>
/// Тексты намеренно не содержат реальных оскорблений, политических имён и отсылок к
/// праздничным шуткам: юмор остаётся в рамках вымышленных фракций и ситуаций.
/// </para>
/// </remarks>
public static class MediaTemplateLibrary
{
    /// <summary>Возвращает стилевую группу тона.</summary>
    /// <param name="tone">Тон издания.</param>
    public static MediaStyleGroup StyleGroupOf(MediaTone tone) => tone switch
    {
        MediaTone.Official or MediaTone.Corporate or MediaTone.Military => MediaStyleGroup.Official,
        MediaTone.Sensational or MediaTone.Gossip or MediaTone.Satirical => MediaStyleGroup.Sensational,
        MediaTone.Academic => MediaStyleGroup.Academic,
        MediaTone.Religious => MediaStyleGroup.Religious,
        MediaTone.Pirate => MediaStyleGroup.Pirate,
        _ => MediaStyleGroup.Neutral,
    };

    /// <summary>Заголовок по тону и варианту.</summary>
    /// <param name="tone">Тон издания.</param>
    /// <param name="variant">Номер варианта (может быть любым целым).</param>
    public static string Title(MediaTone tone, int variant)
    {
        string[] templates = StyleGroupOf(tone) switch
        {
            MediaStyleGroup.Official => new[]
            {
                "Официально: {subject} — {place}",
                "Сводка: {subject} в {place}",
                "{subject}: официальное сообщение из {place}",
            },
            MediaStyleGroup.Sensational => new[]
            {
                "ШОК! {subject} В {place}!",
                "{subject}: то, о чём молчат в {place}",
                "Только у нас: {subject} — {place}",
            },
            MediaStyleGroup.Academic => new[]
            {
                "{subject} в {place}: предварительный анализ",
                "Наблюдение «{subject}» в {place}: данные приборов",
                "{subject}: что известно науке о {place}",
            },
            MediaStyleGroup.Religious => new[]
            {
                "Знамение: {subject} в {place}",
                "{subject} — воля бездны в {place}",
                "Братья и сёстры: {subject} в {place}",
            },
            MediaStyleGroup.Pirate => new[]
            {
                "Эфир: {subject} в {place}",
                "Не пропустите: {subject} — {place}",
                "Без цензуры: {subject} в {place}",
            },
            _ => new[]
            {
                "{subject} — {place}",
                "В {place}: {subject}",
                "{subject}: сводка из {place}",
            },
        };
        return Pick(templates, variant);
    }

    /// <summary>Лид статьи по тону и варианту.</summary>
    /// <param name="tone">Тон издания.</param>
    /// <param name="variant">Номер варианта.</param>
    public static string Lead(MediaTone tone, int variant)
    {
        string[] templates = StyleGroupOf(tone) switch
        {
            MediaStyleGroup.Official => new[]
            {
                "Официальная сводка: {subject}. Район: {address}. Дистанция {distance}, направление {direction}; отметка {date}.",
                "Подтверждаем: {subject}. Место — {address}; расстояние {distance}, направление {direction}, время {date}.",
            },
            MediaStyleGroup.Sensational => new[]
            {
                "СЕНСАЦИЯ! {subject} — прямо в {address}! До цели {distance}, направление {direction}. Время: {date}.",
                "Вы это пропустили: {subject} в {address}. Всего {distance} от вас, направление {direction}, дата {date}.",
            },
            MediaStyleGroup.Academic => new[]
            {
                "В {address} зарегистрировано событие: {subject}. Дистанция {distance}, направление {direction}, отметка времени {date}.",
                "Наблюдение: {subject}. Координаты — {address}; расстояние {distance}, направление {direction}, дата {date}.",
            },
            MediaStyleGroup.Religious => new[]
            {
                "Братья и сёстры, знамение: {subject} в {address}. Небо указало направление {direction}, дистанция {distance}, час {date}.",
                "Слушайте: {subject}. Святое место — {address}; путь лежит {direction}, расстояние {distance}, время {date}.",
            },
            MediaStyleGroup.Pirate => new[]
            {
                "Не верьте официальным сводкам: {subject}. Координаты: {address}. Дистанция {distance}, направление {direction}, время {date}.",
                "В эфире: {subject}. Адрес — {address}; до места {distance}, направление {direction}, отметка {date}.",
            },
            _ => new[]
            {
                "{subject} — {address}. Дистанция: {distance}, направление: {direction}, время: {date}.",
                "Событие в {address}: {subject}. Расстояние {distance}, направление {direction}, дата {date}.",
            },
        };
        return Pick(templates, variant);
    }

    /// <summary>Контекстный абзац по семейству события.</summary>
    /// <param name="family">Семейство события.</param>
    /// <param name="variant">Номер варианта.</param>
    public static string Context(MediaEventFamily family, int variant)
    {
        string[] templates = family switch
        {
            MediaEventFamily.BlackHole => new[]
            {
                "Приборы зафиксировали гравитационный сигнал в {address}. Отметка времени — {date}; наблюдатели советуют держаться подальше от эпицентра.",
                "В {address} два компактных объекта слились в один. На {date} регистрируется всплеск гравитационных волн и перестройка ближайших орбит.",
            },
            MediaEventFamily.Stellar => new[]
            {
                "В {address} звезда вошла в неспокойную фазу. Событие отмечено {date}; радиационный фон в окрестностях может меняться.",
                "Светило в {address} выдало вспышку. На {date} приборы фиксируют рост излучения и перебои в каналах связи.",
            },
            MediaEventFamily.Collision => new[]
            {
                "Орбиты в {address} больше не выглядят прежними. {date} — точка, после которой траектории тел придётся пересчитать.",
                "В {address} зафиксировано столкновение или захват тела. На {date} в районе события растёт количество обломков.",
            },
            MediaEventFamily.Civilization => new[]
            {
                "В {address} нарушена обычная работа станции или поселения. Сводка на {date} подтверждает: инфраструктура повреждена.",
                "Из {address} приходят тревожные сообщения. На {date} местные службы просят помощи и ограничивают доступ в район.",
            },
            MediaEventFamily.Social => new[]
            {
                "В {address} растёт напряжение. На {date} власть и улица обмениваются заявлениями, а патрули — приказами.",
                "В {address} меняется расстановка сил. На {date} наблюдатели отмечают бунты, смену правителя или открытый конфликт.",
            },
            MediaEventFamily.Crime => new[]
            {
                "В {address} ищут подозреваемого или обсуждают контракт. По состоянию на {date} официальных подробностей мало.",
                "В {address} объявлен розыск или заключена сделка. На {date} известны только приметы и сумма, но не все имена.",
            },
            MediaEventFamily.Science => new[]
            {
                "В {address} приборы видят то, чего не должно быть. Отметка {date}; научные группы сверяют показания и спорят о природе явления.",
                "В {address} обнаружен объект или эффект, меняющий привычную картину. На {date} исследователи публикуют только предварительные данные.",
            },
            MediaEventFamily.Silence => new[]
            {
                "Из {address} перестал приходить сигнал. Последняя отметка — {date}; причины неизвестны, официальные каналы молчат.",
                "В {address} наступила тишина: связь пропала, а автоматические буи не отвечают. На {date} район объявлен подозрительным.",
            },
            MediaEventFamily.Disaster => new[]
            {
                "В {address} произошла катастрофа. На {date} известно о разрушениях и пострадавших; подробности уточняются.",
                "В {address} объявлено бедствие. На {date} спасатели не успевают отвечать на все запросы, а рынок региона лихорадит.",
            },
            _ => new[]
            {
                "Событие в {address} привлекло внимание. Отметка времени — {date}; подробности пока скудны.",
                "В {address} произошло нечто заметное. На {date} источники расходятся в оценках, но координаты совпадают.",
            },
        };
        return Pick(templates, variant);
    }

    /// <summary>Абзац о последствиях по семейству события.</summary>
    /// <param name="family">Семейство события.</param>
    /// <param name="variant">Номер варианта.</param>
    public static string Consequence(MediaEventFamily family, int variant)
    {
        string[] templates = family switch
        {
            MediaEventFamily.BlackHole => new[]
            {
                "Орбиты соседних тел дрогнут, а гравитационные волны дойдут до приборов. Опасность оценивается в {danger} из 5.",
                "Район станет опаснее для навигации: приливные силы и обломки перепишут карту окрестностей. Уровень угрозы — {danger}/5.",
            },
            MediaEventFamily.Stellar => new[]
            {
                "Ударная волна и излучение изменят фон; возможны перебои связи и рост цен на защиту. Опасность — {danger}/5.",
                "Светило может выбросить ещё несколько вспышек. Навигация и связь в регионе будут нестабильны; уровень угрозы {danger}/5.",
            },
            MediaEventFamily.Collision => new[]
            {
                "Пояс обломков и новые траектории изменят маршруты. Опасность — {danger}/5; сканерам придётся чаще пересчитывать курс.",
                "Падение и захват тел меняют орбитальную картину. Район может стать источником лута и опасности; уровень {danger}/5.",
            },
            MediaEventFamily.Civilization => new[]
            {
                "Население и снабжение региона почувствуют это первыми. Опасность — {danger}/5; возможны беженцы и рост цен.",
                "Станциям и поселениям потребуется ремонт и помощь. Уровень угрозы {danger}/5; торговые маршруты могут сместиться.",
            },
            MediaEventFamily.Social => new[]
            {
                "Цены, границы и репутация фракций могут измениться. Опасность — {danger}/5; патрули уже перестраивают маршруты.",
                "Конфликт затронет контракты и доступы. Уровень угрозы {danger}/5; часть капитанов предпочтёт обойти регион.",
            },
            MediaEventFamily.Crime => new[]
            {
                "Розыск или контракт затронет капитанов и станции. Опасность — {danger}/5; награда может привлечь лишних охотников.",
                "Сделка или преступление изменит расстановку сил на рынке. Уровень угрозы {danger}/5; подробности скрывают обе стороны.",
            },
            MediaEventFamily.Science => new[]
            {
                "Маршруты и приборы получат новые данные, а карта — новые отметки. Опасность — {danger}/5.",
                "Открытие может открыть новый коридор или новую проблему. Уровень угрозы {danger}/5; исследования продолжаются.",
            },
            MediaEventFamily.Silence => new[]
            {
                "Связь восстанавливается медленно; слухи опережают официальные сводки. Опасность — {danger}/5.",
                "Район тишины может скрывать что угодно. Уровень угрозы {danger}/5; спасательные группы ждут разрешения.",
            },
            MediaEventFamily.Disaster => new[]
            {
                "Региону нужны помощь, ремонт и новые поставки. Опасность — {danger}/5; цены на медикаменты и топливо уже растут.",
                "Последствия катастрофы растянутся на дни. Уровень угрозы {danger}/5; часть маршрутов закрыта.",
            },
            _ => new[]
            {
                "Событие может изменить планы в регионе. Опасность — {danger}/5; подробности уточняются.",
                "Наблюдатели советуют следить за обновлениями. Уровень угрозы {danger}/5.",
            },
        };
        return Pick(templates, variant);
    }

    /// <summary>Абзац с точной дистанцией, направлением и координатами.</summary>
    /// <param name="variant">Номер варианта.</param>
    public static string Position(int variant)
    {
        string[] templates =
        {
            "Дистанция от наблюдателя — {distance}, направление — {direction}. Точные координаты: {address}.",
            "До места {distance}; курс — {direction}. Полный адрес: {address}.",
        };
        return Pick(templates, variant);
    }

    /// <summary>Абзац с подробностями события; подставляется только при наличии текста.</summary>
    /// <param name="variant">Номер варианта.</param>
    public static string Detail(int variant)
    {
        string[] templates =
        {
            "Подробности: {detail}",
            "Дополнительно: {detail}",
        };
        return Pick(templates, variant);
    }

    /// <summary>Абзац об акторе события.</summary>
    /// <param name="variant">Номер варианта.</param>
    public static string Actor(int variant)
    {
        string[] templates =
        {
            "В центре события: {actor}.",
            "Отдельно упоминается {actor}.",
        };
        return Pick(templates, variant);
    }

    /// <summary>Строка источника и владельца.</summary>
    public static string Source() => "Источник: {outlet}; владелец — {owner}.";

    /// <summary>Пометка о достоверности.</summary>
    /// <param name="verification">Статус достоверности.</param>
    public static string VerificationNote(MediaVerification verification) => verification switch
    {
        MediaVerification.Confirmed => "Подтверждено: данные совпадают у нескольких независимых источников.",
        MediaVerification.Unconfirmed => "Не подтверждено: информация требует проверки.",
        MediaVerification.Rumor => "Слух: источник не назван, редакция не гарантирует точность.",
        MediaVerification.Disputed => "Оспорено: другие издания и официальные лица не согласны с версией.",
        _ => "Опровергнуто: публикация отозвана, первоначальная версия признана ошибочной.",
    };

    /// <summary>Цитата по тону и варианту.</summary>
    /// <param name="tone">Тон издания.</param>
    /// <param name="variant">Номер варианта.</param>
    public static string Quote(MediaTone tone, int variant)
    {
        string[] templates = StyleGroupOf(tone) switch
        {
            MediaStyleGroup.Official => new[]
            {
                "«Ситуация под контролем», — заявил представитель ведомства.",
                "«Приказ выполняется», — коротко ответил офицер связи.",
            },
            MediaStyleGroup.Sensational => new[]
            {
                "«Это только начало», — сказал человек, попросивший не называть его имя.",
                "«Об этом говорили в кулуарах», — подтвердил источник, пожелавший остаться на орбите.",
            },
            MediaStyleGroup.Academic => new[]
            {
                "«Погрешность велика, но сигнал устойчив», — отметил научный консультант.",
                "«Нужны независимые измерения», — считает исследовательская группа.",
            },
            MediaStyleGroup.Religious => new[]
            {
                "«Так было предсказано», — сказал проповедник, не уточнив, где именно.",
                "«Бездна ответила», — передали из храма.",
            },
            MediaStyleGroup.Pirate => new[]
            {
                "«Официальным сводкам верить нельзя», — передал голос из эфира.",
                "«Мы были там первыми», — утверждает капитан без позывного.",
            },
            _ => new[]
            {
                "«Мы фиксируем сигнал и сверяем данные», — источник в обсерватории.",
                "«Пока рано делать выводы», — сообщил дежурный диспетчер.",
            },
        };
        return Pick(templates, variant);
    }

    /// <summary>Мнение редакции по предвзятости и варианту.</summary>
    /// <param name="bias">Предвзятость.</param>
    /// <param name="variant">Номер варианта.</param>
    public static string Opinion(MediaBias bias, int variant)
    {
        string[] templates = bias switch
        {
            MediaBias.Objective => new[]
            {
                "Редакция не делает выводов: данных пока достаточно только для проверяемых фактов.",
                "Мнение редакции: сначала независимая проверка, потом громкие слова.",
            },
            MediaBias.Sensational => new[]
            {
                "По мнению редакции, официальные цифры занижены, а масштаб события явно больше.",
                "Редакция уверена: самое интересное ещё впереди, и молчать об этом нельзя.",
            },
            MediaBias.Propaganda => new[]
            {
                "Официальная позиция неизменна: ситуация под контролем, паника не требуется.",
                "Редакция напоминает: доверяйте только проверенным каналам и не распространяйте слухи.",
            },
            _ => new[]
            {
                "Власти, как обычно, сообщают только то, что удобно; остальное придётся выяснять самим.",
                "Редакция считает: чем громче официальные заверения, тем внимательнее стоит читать мелкий шрифт.",
            },
        };
        return Pick(templates, variant);
    }

    /// <summary>Дополнительная фраза для сенсационного преувеличения.</summary>
    /// <param name="variant">Номер варианта.</param>
    public static string Exaggeration(int variant)
    {
        string[] templates =
        {
            "По оценке редакции, реальный масштаб может быть вдвое больше официальных данных.",
            "Наши источники намекают, что цифры в сводках занижены, а последствия — серьёзнее.",
        };
        return Pick(templates, variant);
    }

    private static string Pick(string[] values, int variant)
    {
        int index = variant % values.Length;
        if (index < 0)
        {
            index += values.Length;
        }

        return values[index];
    }
}