using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Labs;

/// <summary>Описание научной лаборатории для выбора, подсказок и наград.</summary>
public sealed class LabInfo
{
    /// <summary>Вид лаборатории.</summary>
    public LabKind Kind { get; init; }

    /// <summary>Строковый слаг для сидов и сохранений.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Название лаборатории.</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>Короткий подзаголовок.</summary>
    public string Subtitle { get; init; } = string.Empty;

    /// <summary>Описание задачи и физики.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>Подпись основного действия.</summary>
    public string PrimaryLabel { get; init; } = string.Empty;

    /// <summary>Подпись дополнительного действия.</summary>
    public string SecondaryLabel { get; init; } = string.Empty;

    /// <summary>Подсказка по управлению (стрелки/действия).</summary>
    public string ControlsHint { get; init; } = string.Empty;

    /// <summary>Рекомендация для LowSpec-режима (без частиц/шума, только графики и числа).</summary>
    public string LowSpecHint { get; init; } = string.Empty;

    /// <summary>Идентификатор разблокировки (чертежа) за успех.</summary>
    public string UnlockId { get; init; } = string.Empty;

    /// <summary>Название разблокировки за успех.</summary>
    public string UnlockTitle { get; init; } = string.Empty;

    /// <summary>Идентификатор улучшенной разблокировки за успех со счётом ≥ 900.</summary>
    public string Tier2UnlockId { get; init; } = string.Empty;

    /// <summary>Название улучшенной разблокировки.</summary>
    public string Tier2UnlockTitle { get; init; } = string.Empty;

    /// <summary>Идентификатор достижения за первый успех.</summary>
    public string AchievementId { get; init; } = string.Empty;

    /// <summary>Название достижения за первый успех.</summary>
    public string AchievementTitle { get; init; } = string.Empty;
}

/// <summary>Статический каталог четырёх научных лабораторий и их наград.</summary>
public static class LabCatalog
{
    private const int LabCount = 4;

    private static readonly LabInfo[] Labs =
    {
        new LabInfo
        {
            Kind = LabKind.ParticleAccelerator,
            Id = "particle_accelerator",
            Title = "Ускоритель частиц",
            Subtitle = "ВЧ-разгон, квадрупольная фокусировка, столкновение",
            Description = "Разгоните пучок до целевой энергии, удержите поперечный разброс в допуске и столкните частицы. " +
                "Кулоновское расталкивание растёт с током пучка, а перефокусировка перегревает пучок.",
            PrimaryLabel = "Столкнуть",
            SecondaryLabel = "Сброс ВЧ",
            ControlsHint = "Вверх/Вниз — ВЧ-напряжение · Влево/Вправо — фокус · Enter — столкнуть · R — сброс ВЧ",
            LowSpecHint = "LowSpec: только числовые шкалы энергии/разброса и кольцо пучка без эффектов.",
            UnlockId = "unlock_acc_focus_magnet",
            UnlockTitle = "Чертёж: квадрупольный фокусировщик",
            Tier2UnlockId = "unlock_acc_superconducting_rf",
            Tier2UnlockTitle = "Чертёж: сверхпроводящая ВЧ-камера",
            AchievementId = "ach_lab_accelerator_first",
            AchievementTitle = "Достижение: Первый разгон",
        },
        new LabInfo
        {
            Kind = LabKind.Spectrometer,
            Id = "spectrometer",
            Title = "Спектрометр",
            Subtitle = "Калибровка по эталонной лампе и определение элемента",
            Description = "Совместите пик эталонной лампы с её известной длиной волны, затем выберите элемент, чьи линии " +
                "совпадают с исправленным спектром образца. Шум измерения снижается повторными сканами.",
            PrimaryLabel = "Подтвердить элемент",
            SecondaryLabel = "Скан (×3)",
            ControlsHint = "Влево/Вправо — калибровка · Вверх/Вниз — элемент · Enter — подтвердить · R — скан",
            LowSpecHint = "LowSpec: линейка длин волн и штрихи линий без анимации и шума.",
            UnlockId = "unlock_spec_calibration_chart",
            UnlockTitle = "Чертёж: калибровочная карта спектров",
            Tier2UnlockId = "unlock_spec_high_res_slit",
            Tier2UnlockTitle = "Чертёж: щель высокого разрешения",
            AchievementId = "ach_lab_spectrometer_first",
            AchievementTitle = "Достижение: Первый спектр",
        },
        new LabInfo
        {
            Kind = LabKind.ChemistryTitration,
            Id = "chemistry_titration",
            Title = "Химия: титрование",
            Subtitle = "Бюретка, pH-метр и поиск эквивалентного объёма",
            Description = "Оттитруйте аналит гидроксидом натрия, наблюдая pH и окраску индикатора. Остановите подачу " +
                "как можно ближе к эквивалентному объёму: быстрый поток легко проскакивает скачок pH.",
            PrimaryLabel = "Стоп: завершить титрование",
            SecondaryLabel = "Капля 0.05 мл",
            ControlsHint = "Вверх/Вниз — кран (0–4) · Enter — стоп · R — капля",
            LowSpecHint = "LowSpec: цифры pH/объёма и простая полоса индикатора без графика и анимации жидкости.",
            UnlockId = "unlock_chem_microburette",
            UnlockTitle = "Чертёж: микробюретка",
            Tier2UnlockId = "unlock_chem_auto_indicator",
            Tier2UnlockTitle = "Чертёж: автоиндикатор точки эквивалентности",
            AchievementId = "ach_lab_chemistry_first",
            AchievementTitle = "Достижение: Первое титрование",
        },
        new LabInfo
        {
            Kind = LabKind.TelescopeAstrometry,
            Id = "telescope_astrometry",
            Title = "Телескоп: астрометрия",
            Subtitle = "Кривая блеска, период и глубина транзита",
            Description = "Наблюдайте периодические транзиты экзопланеты и подберите период (расстояние между минимумами) " +
                "и глубину (1 − поток в минимуме). Ускорение времени помогает накопить больше транзитов.",
            PrimaryLabel = "Подтвердить измерение",
            SecondaryLabel = "Скорость времени",
            ControlsHint = "Вверх/Вниз — период · Влево/Вправо — глубина · Enter — подтвердить · R — темп времени",
            LowSpecHint = "LowSpec: только ломаная кривой блеска и сетка осей без заливок и сглаживания.",
            UnlockId = "unlock_astro_adaptive_optics",
            UnlockTitle = "Чертёж: адаптивная оптика",
            Tier2UnlockId = "unlock_astro_deep_survey",
            Tier2UnlockTitle = "Чертёж: программа глубокого обзора",
            AchievementId = "ach_lab_telescope_first",
            AchievementTitle = "Достижение: Первый транзит",
        },
    };

    /// <summary>Все лаборатории в порядке <see cref="LabKind"/>.</summary>
    public static IReadOnlyList<LabInfo> All => Labs;

    /// <summary>Число лабораторий в каталоге.</summary>
    public static int Count => LabCount;

    /// <summary>Возвращает описание лаборатории по виду.</summary>
    /// <param name="kind">Вид лаборатории; неизвестные значения дают описание ускорителя.</param>
    public static LabInfo Get(LabKind kind)
    {
        int index = (int)kind;
        if (index < 0 || index >= Labs.Length)
        {
            return Labs[0];
        }

        return Labs[index];
    }

    /// <summary>Возвращает слаг лаборатории для сидов.</summary>
    /// <param name="kind">Вид лаборатории.</param>
    public static string Slug(LabKind kind) => Get(kind).Id;

    /// <summary>Проверяет, является ли идентификатор известной разблокировкой/достижением каталога.</summary>
    /// <param name="id">Идентификатор.</param>
    public static bool IsKnownUnlock(string? id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return false;
        }

        for (int i = 0; i < Labs.Length; i++)
        {
            LabInfo info = Labs[i];
            if (string.Equals(info.UnlockId, id, StringComparison.Ordinal)
                || string.Equals(info.Tier2UnlockId, id, StringComparison.Ordinal)
                || string.Equals(info.AchievementId, id, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Возвращает человекочитаемое название разблокировки/достижения или пустую строку.</summary>
    /// <param name="id">Идентификатор.</param>
    public static string UnlockTitle(string? id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return string.Empty;
        }

        for (int i = 0; i < Labs.Length; i++)
        {
            LabInfo info = Labs[i];
            if (string.Equals(info.UnlockId, id, StringComparison.Ordinal))
            {
                return info.UnlockTitle;
            }

            if (string.Equals(info.Tier2UnlockId, id, StringComparison.Ordinal))
            {
                return info.Tier2UnlockTitle;
            }

            if (string.Equals(info.AchievementId, id, StringComparison.Ordinal))
            {
                return info.AchievementTitle;
            }
        }

        return string.Empty;
    }
}

/// <summary>Описание научного открытия, которое можно совершить в лаборатории.</summary>
public sealed class LabDiscovery
{
    /// <summary>Идентификатор открытия.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Лаборатория, в которой совершается открытие.</summary>
    public LabKind Kind { get; init; }

    /// <summary>Название открытия.</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>Краткое описание открытия.</summary>
    public string Description { get; init; } = string.Empty;
}

/// <summary>Статический каталог открытий лабораторий.</summary>
public static class LabDiscoveryCatalog
{
    private static readonly LabDiscovery[] Entries =
    {
        new LabDiscovery
        {
            Id = "acc_quark_gluon",
            Kind = LabKind.ParticleAccelerator,
            Title = "Кварк-глюонная плазма",
            Description = "В столкновении зарегистрирована деконфайнментная материя.",
        },
        new LabDiscovery
        {
            Id = "acc_heavy_resonance",
            Kind = LabKind.ParticleAccelerator,
            Title = "Тяжёлый резонанс",
            Description = "В инвариантной массе продуктов виден новый пик.",
        },
        new LabDiscovery
        {
            Id = "acc_exotic_meson",
            Kind = LabKind.ParticleAccelerator,
            Title = "Экзотический мезон",
            Description = "Мультиплет с необычным кварковым составом.",
        },
        new LabDiscovery
        {
            Id = "acc_rare_decay",
            Kind = LabKind.ParticleAccelerator,
            Title = "Редкий распад",
            Description = "Событие с чистыми треками и малым временем жизни.",
        },
        new LabDiscovery
        {
            Id = "spec_hydrogen",
            Kind = LabKind.Spectrometer,
            Title = "Спектр: водород",
            Description = "Серия Бальмера уверенно опознана в пробе.",
        },
        new LabDiscovery
        {
            Id = "spec_helium",
            Kind = LabKind.Spectrometer,
            Title = "Спектр: гелий",
            Description = "Характерные линии гелия подтверждены калибровкой.",
        },
        new LabDiscovery
        {
            Id = "spec_sodium",
            Kind = LabKind.Spectrometer,
            Title = "Спектр: натрий",
            Description = "Дублет натрия и сопутствующие линии в пробе.",
        },
        new LabDiscovery
        {
            Id = "spec_neon",
            Kind = LabKind.Spectrometer,
            Title = "Спектр: неон",
            Description = "Плотный набор линий неона опознан по эталону.",
        },
        new LabDiscovery
        {
            Id = "spec_mercury",
            Kind = LabKind.Spectrometer,
            Title = "Спектр: ртуть",
            Description = "Линии ртути совпали с табличными длинами волн.",
        },
        new LabDiscovery
        {
            Id = "spec_lithium",
            Kind = LabKind.Spectrometer,
            Title = "Спектр: литий",
            Description = "Красная и синяя линии лития подтверждены.",
        },
        new LabDiscovery
        {
            Id = "spec_argon",
            Kind = LabKind.Spectrometer,
            Title = "Спектр: аргон",
            Description = "Линии аргона в красной области опознаны.",
        },
        new LabDiscovery
        {
            Id = "spec_calcium",
            Kind = LabKind.Spectrometer,
            Title = "Спектр: кальций",
            Description = "Группа линий кальция идентифицирована.",
        },
        new LabDiscovery
        {
            Id = "chem_hcl",
            Kind = LabKind.ChemistryTitration,
            Title = "Титрование: соляная кислота",
            Description = "Концентрация HCl определена с высокой точностью.",
        },
        new LabDiscovery
        {
            Id = "chem_hno3",
            Kind = LabKind.ChemistryTitration,
            Title = "Титрование: азотная кислота",
            Description = "Концентрация HNO3 определена с высокой точностью.",
        },
        new LabDiscovery
        {
            Id = "chem_acetic",
            Kind = LabKind.ChemistryTitration,
            Title = "Титрование: уксусная кислота",
            Description = "Слабая кислота оттитрована до эквивалентного объёма.",
        },
        new LabDiscovery
        {
            Id = "chem_formic",
            Kind = LabKind.ChemistryTitration,
            Title = "Титрование: муравьиная кислота",
            Description = "Концентрация HCOOH определена по скачку pH.",
        },
        new LabDiscovery
        {
            Id = "chem_lactic",
            Kind = LabKind.ChemistryTitration,
            Title = "Титрование: молочная кислота",
            Description = "Концентрация молочной кислоты установлена.",
        },
        new LabDiscovery
        {
            Id = "chem_benzoic",
            Kind = LabKind.ChemistryTitration,
            Title = "Титрование: бензойная кислота",
            Description = "Концентрация бензойной кислоты установлена.",
        },
        new LabDiscovery
        {
            Id = "astro_super_earth",
            Kind = LabKind.TelescopeAstrometry,
            Title = "Экзопланета: сверхземля",
            Description = "Компактная планета с радиусом меньше 6.5 земных.",
        },
        new LabDiscovery
        {
            Id = "astro_warm_neptune",
            Kind = LabKind.TelescopeAstrometry,
            Title = "Экзопланета: тёплый нептун",
            Description = "Газовый гигант промежуточного размера на короткой орбите.",
        },
        new LabDiscovery
        {
            Id = "astro_hot_jupiter",
            Kind = LabKind.TelescopeAstrometry,
            Title = "Экзопланета: горячий юпитер",
            Description = "Крупный газовый гигант вблизи звезды.",
        },
    };

    /// <summary>Все открытия каталога.</summary>
    public static IReadOnlyList<LabDiscovery> All => Entries;

    /// <summary>Ищет открытие по идентификатору.</summary>
    /// <param name="id">Идентификатор открытия.</param>
    /// <param name="discovery">Найденное описание или <see langword="null"/>.</param>
    public static bool TryGet(string? id, out LabDiscovery? discovery)
    {
        discovery = null;
        if (string.IsNullOrEmpty(id))
        {
            return false;
        }

        for (int i = 0; i < Entries.Length; i++)
        {
            if (string.Equals(Entries[i].Id, id, StringComparison.Ordinal))
            {
                discovery = Entries[i];
                return true;
            }
        }

        return false;
    }

    /// <summary>Возвращает открытия указанной лаборатории.</summary>
    /// <param name="kind">Вид лаборатории.</param>
    public static IReadOnlyList<LabDiscovery> ForKind(LabKind kind)
    {
        var result = new List<LabDiscovery>();
        for (int i = 0; i < Entries.Length; i++)
        {
            if (Entries[i].Kind == kind)
            {
                result.Add(Entries[i]);
            }
        }

        return result;
    }

    /// <summary>Возвращает название открытия по идентификатору (или сам идентификатор, если он неизвестен).</summary>
    /// <param name="id">Идентификатор открытия.</param>
    public static string Title(string id)
        => TryGet(id, out LabDiscovery? discovery) && discovery is not null ? discovery.Title : id;
}
