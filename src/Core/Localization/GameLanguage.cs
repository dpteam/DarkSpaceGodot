namespace DarkSpace.Core.Localization;

/// <summary>
/// Поддерживаемые языки интерфейса и игровых текстов (Phase 1: RU / EN / LT / PL).
/// </summary>
public enum GameLanguage
{
    /// <summary>Русский язык.</summary>
    Ru = 0,

    /// <summary>Английский язык; язык по умолчанию и корень fallback-цепочки.</summary>
    En = 1,

    /// <summary>Литовский язык (латиница с диакритикой LT).</summary>
    Lt = 2,

    /// <summary>Польский язык (латиница с диакритикой PL).</summary>
    Pl = 3,
}
