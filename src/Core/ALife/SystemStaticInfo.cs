using DarkSpace.Core.Data;

namespace DarkSpace.Core.ALife;

/// <summary>
/// Статическая (выводимая из сида) информация о системе, нужная для материализации клетки.
/// </summary>
/// <param name="Key">Ключ системы.</param>
/// <param name="Name">Процедурное имя системы.</param>
/// <param name="HasStation">Есть ли станция.</param>
/// <param name="Economy">Тип экономики.</param>
/// <param name="Faction">Контролирующая фракция.</param>
/// <param name="SystemSeed">Сид системы из <c>StarSystemGenerator</c> (для рынка QQ23).</param>
public sealed record SystemStaticInfo(
    SystemKey Key,
    string Name,
    bool HasStation,
    EconomyType Economy,
    FactionType Faction,
    ulong SystemSeed);
