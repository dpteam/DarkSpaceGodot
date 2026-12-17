using System;
using System.Globalization;

namespace DarkSpace.Core.Versioning;

/// <summary>
/// Единый источник версии игры по схеме Semantic Versioning 2.0.0.
/// </summary>
/// <remarks>
/// <para>
/// Версия хранится в одном месте — здесь — и обязана совпадать с
/// <c>project.godot → application/config/version</c> и
/// <see cref="DarkSpace.Core.UI.WhatsNewCatalog.DefaultVersion"/> (это проверяет unit-тест).
/// </para>
/// <para>
/// Правила инкремента:
/// <list type="bullet">
/// <item><description>MAJOR — несовместимые изменения формата снимка, сейва или сетевого протокола;</description></item>
/// <item><description>MINOR — новые возможности, ядра и интеграции без поломки совместимости;</description></item>
/// <item><description>PATCH — только исправления и текст без новых возможностей.</description></item>
/// </list>
/// Предрелизы обозначаются суффиксом <c>-alpha.N</c>/<c>-beta.N</c>/<c>-rc.N</c>,
/// метаданные сборки — <c>+&lt;короткий SHA&gt;</c> (в самом номере версии не хранятся).
/// </para>
/// </remarks>
public static class GameVersion
{
    /// <summary>Текущая версия игры (SemVer 2.0.0, без префикса <c>v</c>).</summary>
    public const string Version = "0.3.0";

    /// <summary>Тег git-релиза для текущей версии.</summary>
    public const string Tag = "v0.3.0";

    /// <summary>Основной номер версии.</summary>
    public const int Major = 0;

    /// <summary>Дополнительный номер версии.</summary>
    public const int Minor = 3;

    /// <summary>Номер исправления.</summary>
    public const int Patch = 0;

    /// <summary>Версия схемы снимка симуляции (ведётся отдельно от версии игры).</summary>
    public const string SnapshotSchema = "darkspace-snapshot-v9";

    /// <summary>Версия схемы сохранений игрового прогресса.</summary>
    public const int SaveSchema = 2;

    /// <summary>Версия протокола сетевой комнаты (ведётся отдельно).</summary>
    public const int ProtocolVersion = 1;

    /// <summary>Строка для бейджа в углу меню.</summary>
    public static string Badge => Tag;

    /// <summary>Строка версии для диагностики и логов.</summary>
    public static string Display => Version + " (" + Tag + ")";

    /// <summary>
    /// Разбирает строку SemVer в структуру. Поддерживает префикс <c>v</c>,
    /// предрелиз и метаданные сборки.
    /// </summary>
    /// <param name="raw">Строка вида <c>0.3.0</c>, <c>v0.3.0-rc.1</c> или <c>0.3.0+abcdef1</c>.</param>
    /// <param name="value">Разобранная версия.</param>
    /// <returns><see langword="true"/>, если строка корректна.</returns>
    public static bool TryParse(string? raw, out SemanticVersion value)
    {
        value = default;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        string text = raw.Trim();
        if (text.Length > 1 && (text[0] == 'v' || text[0] == 'V'))
        {
            text = text[1..];
        }

        int plus = text.IndexOf('+');
        string metadata = string.Empty;
        if (plus >= 0)
        {
            metadata = text[(plus + 1)..];
            text = text[..plus];
            if (!IsIdentifierRun(metadata, allowDots: true))
            {
                return false;
            }
        }

        int dash = text.IndexOf('-');
        string prerelease = string.Empty;
        if (dash >= 0)
        {
            prerelease = text[(dash + 1)..];
            text = text[..dash];
            if (!IsIdentifierRun(prerelease, allowDots: true))
            {
                return false;
            }
        }

        string[] parts = text.Split('.');
        if (parts.Length != 3)
        {
            return false;
        }

        if (!TryParsePart(parts[0], out int major)
            || !TryParsePart(parts[1], out int minor)
            || !TryParsePart(parts[2], out int patch))
        {
            return false;
        }

        value = new SemanticVersion(major, minor, patch, prerelease, metadata);
        return true;
    }

    /// <summary>Проверяет, является ли строка корректной версией SemVer 2.0.0.</summary>
    /// <param name="raw">Проверяемая строка.</param>
    /// <returns><see langword="true"/> для корректной версии.</returns>
    public static bool IsValid(string? raw) => TryParse(raw, out _);

    /// <summary>
    /// Сравнивает две версии по правилам SemVer: сначала числа, затем предрелиз
    /// (версия без предрелиза считается старше, чем с ним).
    /// </summary>
    /// <param name="left">Левая версия.</param>
    /// <param name="right">Правая версия.</param>
    /// <returns>Отрицательное, нулевое или положительное число.</returns>
    public static int Compare(string left, string right)
    {
        if (!TryParse(left, out SemanticVersion a))
        {
            throw new ArgumentException("Некорректная версия.", nameof(left));
        }

        if (!TryParse(right, out SemanticVersion b))
        {
            throw new ArgumentException("Некорректная версия.", nameof(right));
        }

        return a.CompareTo(b);
    }

    private static bool TryParsePart(string part, out int number)
    {
        number = 0;
        if (part.Length == 0 || (part.Length > 1 && part[0] == '0'))
        {
            return false;
        }

        return int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out number) && number >= 0;
    }

    private static bool IsIdentifierRun(string text, bool allowDots)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        if (allowDots)
        {
            foreach (string part in text.Split('.'))
            {
                if (part.Length == 0)
                {
                    return false;
                }
            }
        }

        foreach (char c in text)
        {
            bool valid = char.IsAsciiLetterOrDigit(c) || c == '-';
            if (!valid && (!allowDots || c != '.'))
            {
                return false;
            }
        }

        return true;
    }
}

/// <summary>Разобранная версия SemVer 2.0.0.</summary>
public readonly record struct SemanticVersion(
    int Major,
    int Minor,
    int Patch,
    string Prerelease,
    string BuildMetadata) : IComparable<SemanticVersion>
{
    /// <summary>Есть ли предрелизный суффикс.</summary>
    public bool IsPrerelease => !string.IsNullOrEmpty(Prerelease);

    /// <inheritdoc />
    public int CompareTo(SemanticVersion other)
    {
        int result = Major.CompareTo(other.Major);
        if (result != 0)
        {
            return result;
        }

        result = Minor.CompareTo(other.Minor);
        if (result != 0)
        {
            return result;
        }

        result = Patch.CompareTo(other.Patch);
        if (result != 0)
        {
            return result;
        }

        if (IsPrerelease != other.IsPrerelease)
        {
            return IsPrerelease ? -1 : 1;
        }

        return string.CompareOrdinal(Prerelease, other.Prerelease);
    }

    /// <inheritdoc />
    public override string ToString()
    {
        string text = Major.ToString(CultureInfo.InvariantCulture) + "." +
                      Minor.ToString(CultureInfo.InvariantCulture) + "." +
                      Patch.ToString(CultureInfo.InvariantCulture);
        if (IsPrerelease)
        {
            text += "-" + Prerelease;
        }

        if (!string.IsNullOrEmpty(BuildMetadata))
        {
            text += "+" + BuildMetadata;
        }

        return text;
    }
}