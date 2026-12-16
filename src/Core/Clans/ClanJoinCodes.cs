using System;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Clans;

/// <summary>Детерминированная генерация и нормализация кодов приглашения клана.</summary>
/// <remarks>
/// Код состоит из <see cref="ClanRules.JoinCodeLength"/> символов алфавита
/// <see cref="ClanRules.JoinCodeAlphabet"/> и зависит только от <c>(worldSeed, clanId, rotation, attempt)</c>.
/// Системные часы и встроенный ГПСЧ не используются.
/// </remarks>
public static class ClanJoinCodes
{
    /// <summary>Приводит ввод пользователя к верхнему регистру и убирает пробелы по краям.</summary>
    /// <param name="input">Исходный код.</param>
    /// <param name="normalized">Нормализованная строка или пустая.</param>
    public static bool TryNormalizeInput(string? input, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        normalized = input.Trim().ToUpperInvariant();
        return normalized.Length > 0;
    }

    /// <summary>Проверяет, что строка является корректным кодом приглашения (6 символов из алфавита).</summary>
    /// <param name="code">Проверяемый код.</param>
    public static bool IsValidCode(string? code)
    {
        if (string.IsNullOrEmpty(code) || code.Length != ClanRules.JoinCodeLength)
        {
            return false;
        }

        for (int i = 0; i < code.Length; i++)
        {
            if (ClanRules.JoinCodeAlphabet.IndexOf(code[i]) < 0)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Генерирует детерминированный код приглашения.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="clanId">Идентификатор клана.</param>
    /// <param name="rotation">Номер ротации кода.</param>
    /// <param name="attempt">Номер попытки при коллизии.</param>
    public static string Generate(ulong worldSeed, long clanId, int rotation, int attempt)
    {
        ulong realm = SeedHelper.Combine(worldSeed, "clan-join-code");
        ulong seed = SeedHelper.Combine(
            realm,
            unchecked((ulong)clanId),
            unchecked((ulong)(uint)Math.Max(0, rotation)),
            unchecked((ulong)(uint)Math.Max(0, attempt)));
        var random = new DeterministicRandom(seed);
        Span<char> chars = stackalloc char[ClanRules.JoinCodeLength];
        int alphabetLength = ClanRules.JoinCodeAlphabet.Length;
        for (int i = 0; i < chars.Length; i++)
        {
            chars[i] = ClanRules.JoinCodeAlphabet[random.NextInt(alphabetLength)];
        }

        return new string(chars);
    }
}
