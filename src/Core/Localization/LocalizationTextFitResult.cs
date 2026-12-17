using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Localization;

/// <summary>
/// Результат проверки и подгонки текста под область 640×480.
/// </summary>
/// <param name="FittedText">Итоговый текст (с переносами и/или многоточием).</param>
/// <param name="Lines">Итоговые строки после переноса/обрезки.</param>
/// <param name="Fits">Поместился ли текст без обрезки.</param>
/// <param name="WasWrapped">Был ли текст разбит на несколько строк.</param>
/// <param name="WasTruncated">Была ли строка обрезана.</param>
/// <param name="WidestLinePx">Ширина самой длинной итоговой строки в пикселях.</param>
/// <param name="FailureReason">Причина невместимости или <see langword="null"/>.</param>
public sealed record LocalizationTextFitResult(
    string FittedText,
    IReadOnlyList<string> Lines,
    bool Fits,
    bool WasWrapped,
    bool WasTruncated,
    float WidestLinePx,
    string? FailureReason)
{
    /// <summary>Причина: текст шире доступной ширины и был обрезан.</summary>
    public const string TooWideReason = "too-wide";

    /// <summary>Причина: текст не поместился в допустимое число строк.</summary>
    public const string TooManyLinesReason = "too-many-lines";

    /// <summary>Число итоговых строк.</summary>
    public int LineCount => Lines.Count;
}
