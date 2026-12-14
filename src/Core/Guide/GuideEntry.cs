namespace DarkSpace.Core.Guide;

/// <summary>Статья «Путеводителя»: заголовок, абзацы и необязательные пометки.</summary>
/// <param name="Id">Уникальный идентификатор в kebab-case (например, <c>vacuum-sound</c>).</param>
/// <param name="Title">Заголовок статьи.</param>
/// <param name="Kind">Тип статьи: обычная, DLC-тизер или «данные изъяты».</param>
/// <param name="Body">Абзацы текста; пустые строки и строки длиннее 64 символов запрещены.</param>
/// <param name="DlcNote">Пометка о DLC; обязана быть непустой для <see cref="GuideEntryKind.Teaser"/>.</param>
/// <param name="Footer">Подпись внизу статьи (например, «Отдел пропаганды»).</param>
public sealed record GuideEntry(
    string Id,
    string Title,
    GuideEntryKind Kind,
    string[] Body,
    string? DlcNote = null,
    string? Footer = null);
