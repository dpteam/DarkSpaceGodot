using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Companion;

/// <summary>
/// Канонические теги событий и контекстов для реплик «Фаната Архитектора».
/// </summary>
/// <remarks>
/// Теги — стабильные строки в нижнем регистре; <see cref="Normalize"/> принимает алиасы и
/// приводит неизвестные/пустые значения к <see cref="Random"/>. Чистый C#, без зависимости
/// от Godot и текущей культуры.
/// </remarks>
public static class FanEventTags
{
    /// <summary>Игрок впервые нашёл фаната на станции (редкий спавн).</summary>
    public const string Found = "found";

    /// <summary>Фанат присоединился и пошёл следом за игроком.</summary>
    public const string Join = "join";

    /// <summary>Фанат догоняет/идёт следом (прогулка по станции, отставание).</summary>
    public const string Follow = "follow";

    /// <summary>Боевая тревога/опасность/пираты (в т.ч. задел под будущий бой).</summary>
    public const string Combat = "combat";

    /// <summary>Низкий уровень топлива.</summary>
    public const string FuelLow = "fuel_low";

    /// <summary>Полёт в суперкруизе.</summary>
    public const string Supercruise = "supercruise";

    /// <summary>Автопосадка «Каскадёр».</summary>
    public const string Cascade = "cascade";

    /// <summary>Посадка на планету.</summary>
    public const string Landing = "landing";

    /// <summary>Стыковка/станция/док.</summary>
    public const string Docked = "docked";

    /// <summary>Викторина/вопросы фаната.</summary>
    public const string Quiz = "quiz";

    /// <summary>Обычная болтовня без повода.</summary>
    public const string Random = "random";

    private static readonly string[] CanonicalTags =
    {
        Found,
        Join,
        Follow,
        Combat,
        FuelLow,
        Supercruise,
        Cascade,
        Landing,
        Docked,
        Quiz,
        Random,
    };

    private static readonly Dictionary<string, string> Aliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["found"] = Found,
        ["find"] = Found,
        ["discovery"] = Found,
        ["recruit"] = Join,
        ["recruited"] = Join,
        ["join"] = Join,
        ["together"] = Join,
        ["follow"] = Follow,
        ["move"] = Follow,
        ["walk"] = Follow,
        ["follow_me"] = Follow,
        ["combat"] = Combat,
        ["battle"] = Combat,
        ["danger"] = Combat,
        ["hit"] = Combat,
        ["pirate"] = Combat,
        ["pirates"] = Combat,
        ["fight"] = Combat,
        ["fuel_low"] = FuelLow,
        ["fuel-low"] = FuelLow,
        ["low-fuel"] = FuelLow,
        ["fuel"] = FuelLow,
        ["low_fuel"] = FuelLow,
        ["lowfuel"] = FuelLow,
        ["supercruise"] = Supercruise,
        ["super_cruise"] = Supercruise,
        ["cruise"] = Supercruise,
        ["cascade"] = Cascade,
        ["cascader"] = Cascade,
        ["cascade_drive"] = Cascade,
        ["landing"] = Landing,
        ["land"] = Landing,
        ["landed"] = Landing,
        ["planet"] = Landing,
        ["docked"] = Docked,
        ["dock"] = Docked,
        ["docking"] = Docked,
        ["station"] = Docked,
        ["quiz"] = Quiz,
        ["question"] = Quiz,
        ["riddle"] = Quiz,
        ["random"] = Random,
        ["chatter"] = Random,
        ["idle"] = Random,
        ["chat"] = Random,
        ["smalltalk"] = Random,
        ["bored"] = Random,
    };

    /// <summary>Все канонические теги в стабильном порядке.</summary>
    public static IReadOnlyList<string> All => CanonicalTags;

    /// <summary>
    /// Приводит тег события к каноническому виду; неизвестные, пустые и <see langword="null"/>
    /// значения превращаются в <see cref="Random"/>.
    /// </summary>
    /// <param name="tag">Тег события или его алиас (регистр и крайние пробелы не важны).</param>
    /// <returns>Канонический тег из <see cref="All"/>.</returns>
    public static string Normalize(string? tag)
    {
        if (string.IsNullOrWhiteSpace(tag))
        {
            return Random;
        }

        string trimmed = tag.Trim();
        return Aliases.TryGetValue(trimmed, out string? canonical) ? canonical : Random;
    }

    /// <summary>
    /// Проверяет, является ли тег известным (каноническим или алиасом).
    /// </summary>
    /// <param name="tag">Проверяемый тег.</param>
    /// <returns><see langword="true"/>, если тег распознан.</returns>
    public static bool IsKnown(string? tag)
    {
        if (string.IsNullOrWhiteSpace(tag))
        {
            return false;
        }

        return Aliases.ContainsKey(tag.Trim());
    }
}
