namespace DarkSpace.Core.Localization;

/// <summary>
/// Параметры проверки/подгонки текста под область 640×480.
/// </summary>
/// <param name="MaxWidthPx">Максимальная ширина строки в пикселях (&gt; 0).</param>
/// <param name="FontSize">Кегль в пикселях (1–128).</param>
/// <param name="MaxLines">Максимальное число строк (&gt;= 1).</param>
/// <param name="AllowWordWrap">Разрешать перенос по словам.</param>
/// <param name="Ellipsis">Маркер обрезки; по умолчанию <c>…</c>.</param>
public sealed record LocalizationTextFitOptions(
    float MaxWidthPx,
    int FontSize,
    int MaxLines = 1,
    bool AllowWordWrap = false,
    string Ellipsis = "…")
{
    /// <summary>Создаёт параметры из пресета вёрстки.</summary>
    /// <param name="preset">Пресет 640×480.</param>
    /// <returns>Параметры для <see cref="LocalizationTextFitter.Fit"/>.</returns>
    public static LocalizationTextFitOptions FromPreset(LocalizationLayoutPreset preset)
    {
        System.ArgumentNullException.ThrowIfNull(preset);
        return new LocalizationTextFitOptions(
            preset.MaxWidthPx,
            preset.FontSize,
            preset.MaxLines,
            preset.AllowWordWrap);
    }
}
