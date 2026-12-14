namespace DarkSpace.Core.Guide;

/// <summary>Раздел «Путеводителя»: заголовок и список статей.</summary>
/// <param name="Id">Уникальный идентификатор раздела в kebab-case.</param>
/// <param name="Title">Название раздела.</param>
/// <param name="Entries">Статьи раздела; должны быть непустыми.</param>
public sealed record GuideSection(
    string Id,
    string Title,
    GuideEntry[] Entries);
