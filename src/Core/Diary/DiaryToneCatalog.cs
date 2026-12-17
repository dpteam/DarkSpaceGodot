using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Diary;

/// <summary>
/// Каталог тонов дневника: подписи, описание характера и шкалы сарказма/теплоты/формальности.
/// </summary>
/// <remarks>
/// Тон влияет только на текст автозаписей и выбранные шаблоны; он не меняет важность события,
/// отбор записей и данные мира. Каталог — данные, поэтому его можно расширять без правок
/// рассказчика (<see cref="DiaryNarrator"/>).
/// </remarks>
public sealed record DiaryToneProfile
{
    /// <summary>Тон.</summary>
    public required DiaryTone Tone { get; init; }

    /// <summary>Название для меню.</summary>
    public required string Label { get; init; }

    /// <summary>Короткое описание характера.</summary>
    public required string Description { get; init; }

    /// <summary>Сарказм 0…100.</summary>
    public required int Sarcasm { get; init; }

    /// <summary>Теплота 0…100.</summary>
    public required int Warmth { get; init; }

    /// <summary>Формальность 0…100.</summary>
    public required int Formality { get; init; }
}

/// <summary>Статический каталог шести тонов дневника.</summary>
public static class DiaryToneCatalog
{
    private static readonly DiaryToneProfile[] Catalog =
    {
        new()
        {
            Tone = DiaryTone.DryLog,
            Label = "Сухой бортовой журнал",
            Description = "Факты, невозмутимость и редкая издевка. Записи делаются ровно, как таймер.",
            Sarcasm = 35,
            Warmth = 10,
            Formality = 90,
        },
        new()
        {
            Tone = DiaryTone.TiredPilot,
            Label = "Дневник уставшего пилота",
            Description = "Самоирония, усталость и надежда дожить до следующей кружки.",
            Sarcasm = 55,
            Warmth = 45,
            Formality = 35,
        },
        new()
        {
            Tone = DiaryTone.Tabloid,
            Label = "Жёлтая газета",
            Description = "Сенсации, восклицания и преувеличения. Источник — сама редакция.",
            Sarcasm = 70,
            Warmth = 20,
            Formality = 25,
        },
        new()
        {
            Tone = DiaryTone.Propaganda,
            Label = "Пропаганда",
            Description = "Канцелярит, гордость и дисциплина. Критики нет — критиков нет.",
            Sarcasm = 15,
            Warmth = 25,
            Formality = 95,
        },
        new()
        {
            Tone = DiaryTone.Architect,
            Label = "Дневник Архитектора",
            Description = "Снисходительное величие и наблюдение свысока: смертные, их поступки и мелкие строки.",
            Sarcasm = 45,
            Warmth = 15,
            Formality = 85,
        },
        new()
        {
            Tone = DiaryTone.Pirate,
            Label = "Пиратский базар",
            Description = "Дерзость и грубоватый юмор без оскорблений. Свидетелей всё равно нет.",
            Sarcasm = 75,
            Warmth = 40,
            Formality = 15,
        },
    };

    /// <summary>Все профили тонов в порядке объявления.</summary>
    public static IReadOnlyList<DiaryToneProfile> Profiles => Catalog;

    /// <summary>Возвращает профиль тона.</summary>
    /// <param name="tone">Тон.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если тон неизвестен.</exception>
    public static DiaryToneProfile Get(DiaryTone tone)
    {
        for (int i = 0; i < Catalog.Length; i++)
        {
            if (Catalog[i].Tone == tone)
            {
                return Catalog[i];
            }
        }

        throw new ArgumentOutOfRangeException(nameof(tone), tone, "Неизвестный тон дневника.");
    }

    /// <summary>Пытается получить профиль тона.</summary>
    /// <param name="tone">Тон.</param>
    /// <param name="profile">Профиль или <see langword="null"/>.</param>
    public static bool TryGet(DiaryTone tone, out DiaryToneProfile? profile)
    {
        profile = null;
        for (int i = 0; i < Catalog.Length; i++)
        {
            if (Catalog[i].Tone == tone)
            {
                profile = Catalog[i];
                return true;
            }
        }

        return false;
    }
}