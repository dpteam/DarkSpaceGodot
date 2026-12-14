namespace DarkSpace.Core.Guide;

/// <summary>Тип статьи встроенного «Путеводителя».</summary>
public enum GuideEntryKind
{
    /// <summary>Обычная статья: реальные знания, замешанные на лоре игры.</summary>
    Article,

    /// <summary>Тизер «будущего контента»: фейковая загрузка и предложение предзаказа.</summary>
    Teaser,

    /// <summary>Статья, данные которой «изъяты» (доступен только заголовок и заглушка).</summary>
    Redacted,
}
