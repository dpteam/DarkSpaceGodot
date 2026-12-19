using System;

namespace DarkSpace.Core.Population;

/// <summary>Пределы адресуемых слотов населения (жителей) на одно место.</summary>
/// <remarks>
/// Плотность населения может давать десятки тысяч жителей; слот — это индекс жителя,
/// которого можно детерминированно материализовать по <c>(plan, slot)</c>. Предел держит
/// адресацию в <see cref="int"/> и защищает кэши/состояния от мусорных значений.
/// </remarks>
public static class PopulationSlotLimits
{
    /// <summary>Максимальный адресуемый номер слота (включительно).</summary>
    public const int MaxSlot = 65_535;

    /// <summary>Максимальное число адресуемых слотов (жителей) одного места.</summary>
    public const int MaxSlots = MaxSlot + 1;
}

/// <summary>
/// Детерминированная плотность населения: сколько жителей в месте по размеру и «тиру»
/// (богатство/торговля/технологии/миграция), без сидов и системных данных.
/// </summary>
/// <remarks>
/// <para>
/// Базовое число «опорных» слотов — 24/48/96 для Small/Medium/Large (историческая шкала).
/// Множитель <see cref="DefaultMultiplier"/> = 200 превращает состав в сотни/тысячи жителей:
/// крупная станция получает ~19 000 адресуемых жителей, которые не хранятся в памяти —
/// материализуются по слоту через LOD/стриминг (<see cref="PopulationPlanner"/>).
/// </para>
/// <para>
/// Режим <see cref="LegacyMultiplier"/> = 1 фиксирует прежние 24/48/96 слотов без тирового
/// множителя: он нужен для совместимости с существующими сохранениями/QA и точечных тестов
/// генератора, а не для геймплея по умолчанию.
/// </para>
/// <para>
/// Формула чисто арифметическая (без бросков): одинаковый запрос всегда даёт одинаковое число
/// жителей, поэтому golden-снимок мира и <c>WorldSimulation</c> не затрагиваются.
/// </para>
/// </remarks>
public static class PopulationDensity
{
    /// <summary>Множитель по умолчанию (~200× к прежнему составу).</summary>
    public const int DefaultMultiplier = 200;

    /// <summary>Множитель legacy-режима: ровно прежние 24/48/96 слотов.</summary>
    public const int LegacyMultiplier = 1;

    /// <summary>Минимальный допустимый множитель.</summary>
    public const int MinMultiplier = 1;

    /// <summary>Максимальный допустимый множитель (защита от абсурдных запросов).</summary>
    public const int MaxMultiplier = 512;

    /// <summary>Базовые слоты малого места (поселение/аванпост/караван).</summary>
    public const int SmallBaseSlots = 24;

    /// <summary>Базовые слоты среднего места.</summary>
    public const int MediumBaseSlots = 48;

    /// <summary>Базовые слоты крупного места (станция/город/столица).</summary>
    public const int LargeBaseSlots = 96;

    /// <summary>Нижняя граница тирового множителя (промилле): бедное/закрытое место.</summary>
    public const int MinTierPermille = 700;

    /// <summary>Верхняя граница тирового множителя (промилле): богатый оживлённый хаб.</summary>
    public const int MaxTierPermille = 1750;

    /// <summary>Базовые слоты размера места до умножения на плотность.</summary>
    /// <param name="size">Класс размера места.</param>
    public static int BaseSlotCount(PopulationSizeClass size) => size switch
    {
        PopulationSizeClass.Large => LargeBaseSlots,
        PopulationSizeClass.Medium => MediumBaseSlots,
        _ => SmallBaseSlots,
    };

    /// <summary>Нормализует множитель плотности: 0/отрицательное — значение по умолчанию.</summary>
    /// <param name="multiplier">Запрошенный множитель.</param>
    public static int NormalizeMultiplier(int multiplier)
    {
        if (multiplier <= 0)
        {
            return DefaultMultiplier;
        }

        return Math.Clamp(multiplier, MinMultiplier, MaxMultiplier);
    }

    /// <summary>
    /// Тировый множитель в промилле по богатству, торговле, технологиям и миграции.
    /// </summary>
    /// <param name="request">Нормализованный запрос места.</param>
    public static int TierPermille(PopulationSiteRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        int score = (request.Wealth * 3) + (request.Trade * 2) + (request.TechLevel * 10) + request.Migration;
        int permille = MinTierPermille + (score / 2);
        if (request.IsClosed)
        {
            permille = (permille * 85) / 100;
        }

        return Math.Clamp(permille, MinTierPermille, MaxTierPermille);
    }

    /// <summary>
    /// Вычисляет число жителей (адресуемых слотов) места по размеру, множителю и тиру.
    /// </summary>
    /// <param name="size">Класс размера места.</param>
    /// <param name="multiplier">Нормализованный множитель плотности.</param>
    /// <param name="tierPermille">Тировый множитель в промилле.</param>
    public static int ResidentCount(PopulationSizeClass size, int multiplier, int tierPermille)
    {
        int baseSlots = BaseSlotCount(size);
        int safeMultiplier = NormalizeMultiplier(multiplier);
        if (safeMultiplier == LegacyMultiplier)
        {
            // Legacy-режим: ровно прежние 24/48/96, без тирового множителя.
            return baseSlots;
        }

        int safeTier = Math.Clamp(tierPermille, MinTierPermille, MaxTierPermille);
        long raw = ((long)baseSlots * safeMultiplier * safeTier) / 1000L;
        int minimum = Math.Max(1, (baseSlots * safeMultiplier * MinTierPermille) / 1000);
        return (int)Math.Clamp(raw, minimum, PopulationSlotLimits.MaxSlots);
    }

    /// <summary>
    /// Число жителей по запросу места: множитель из запроса (0 — по умолчанию) и тировый множитель.
    /// </summary>
    /// <param name="size">Класс размера места.</param>
    /// <param name="request">Нормализованный запрос места.</param>
    public static int ResidentCount(PopulationSizeClass size, PopulationSiteRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return ResidentCount(size, NormalizeMultiplier(request.ResidentMultiplier), TierPermille(request));
    }
}