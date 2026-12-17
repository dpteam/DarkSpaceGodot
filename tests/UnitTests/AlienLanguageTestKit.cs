using System;
using System.IO;
using DarkSpace.Core.Data;
using DarkSpace.Core.Language;

namespace DarkSpace.Tests.Unit;

/// <summary>Общие помощники тестов процедурных инопланетных языков.</summary>
internal static class AlienLanguageTestKit
{
    /// <summary>Мировой сид для тестов.</summary>
    public const ulong WorldSeed = 0xD4A7_5EED_0001UL;

    /// <summary>Сид языка для тестов.</summary>
    public const ulong LanguageSeed = 0x1A1E_0000_0042UL;

    /// <summary>Находит корень репозитория по файлу DarkSpace.sln.</summary>
    public static string FindRepositoryRoot()
    {
        string? directory = AppContext.BaseDirectory;
        while (!string.IsNullOrEmpty(directory))
        {
            if (File.Exists(Path.Combine(directory, "DarkSpace.sln")))
            {
                return directory;
            }

            directory = Directory.GetParent(directory)?.FullName;
        }

        throw new InvalidOperationException("Не найден корень репозитория (DarkSpace.sln).");
    }

    /// <summary>Генерирует эталонный язык для тестов.</summary>
    public static AlienLanguage SampleLanguage()
        => AlienLanguage.Generate(WorldSeed, LanguageSeed, RaceArchetype.Reptilian, 2);

    /// <summary>Ищет письменность с заданным направлением среди первых сидов.</summary>
    public static AlienScript ScriptWithDirection(AlienScriptDirection direction)
    {
        for (ulong seed = 1; seed <= 512; seed++)
        {
            AlienScript script = AlienScript.Generate(seed);
            if (script.Direction == direction)
            {
                return script;
            }
        }

        throw new InvalidOperationException($"Не найдено письмо с направлением {direction}.");
    }
}