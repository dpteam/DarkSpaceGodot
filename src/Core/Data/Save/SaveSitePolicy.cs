using System;
using System.Collections.Generic;
using DarkSpace.Core.PlayerEditor;

namespace DarkSpace.Core.Data.Save;

/// <summary>
/// Интерактивная точка сохранения в мире (станция/кубрик/храм): где игрок жмёт одно
/// взаимодействие и прогресс уходит в слот.
/// </summary>
public enum SaveSiteKind
{
    /// <summary>Точки нет (значение по умолчанию для <c>HubInteractable</c> и тестов).</summary>
    None,

    /// <summary>
    /// «Тихий угол» в храме: у носящего крестик — ритуал «Тихий груз» (свеча/исповедь),
    /// у «Атеиста» — тот же угол занят светским «чёрным ящиком» с записью телеметрии.
    /// </summary>
    RitualCorner,

    /// <summary>Терминал сохранения в зале ожидания: доступен всем без исключения.</summary>
    SaveTerminal,

    /// <summary>Койка в кубрике экипажа: «короткий сон» как повод записать смену, доступна всем.</summary>
    Bunk,
}

/// <summary>
/// Готовая точка сохранения: подпись промпта, причина записи в метаданных, фраза на экране
/// и «настроение» для «Полётного листа».
/// </summary>
/// <param name="Site">Тип точки.</param>
/// <param name="Label">Текст подсказки без клавиши (HUD сам дописывает <c>[E]</c>).</param>
/// <param name="Reason">Причина записи для <see cref="SaveMetadata.Reason"/> (видна в списке слотов).</param>
/// <param name="Banner">Короткая строка на экране после успешной записи.</param>
/// <param name="MoodLine">Строка настроения/запись в «Полётный лист» (тост-настроение).</param>
/// <param name="Ritual"><see langword="true"/> — храмовый ритуал (только у пилота с крестиком).</param>
public sealed record SaveSitePlan(
    SaveSiteKind Site,
    string Label,
    string Reason,
    string Banner,
    string MoodLine,
    bool Ritual);

/// <summary>
/// Чистая политика точек сохранения: какие места доступны, как они называются и что пишут
/// в метаданные в зависимости от нательного крестика пилота.
/// </summary>
/// <remarks>
/// <para>
/// Правило роадмапа: «Атеист» (без креста) сохраняется в других местах и по-другому, но
/// <b>ни один вариант не хуже другого по удобству</b>. Поэтому все три точки доступны обоим
/// вариантам, а крестик меняет только ритуал/подпись/настроение в «тихом углу»:
/// у носящего крестик там свеча и «Тихий груз», у «Атеиста» — «чёрный ящик» с телеметрией.
/// </para>
/// <para>
/// Каждая точка — одно взаимодействие (<see cref="InteractionsPerSave"/>): никакой мини-игры,
/// таймеров и кулдаунов. Политика не знает ни Godot, ни файловой системы и зависит только от
/// каталога крестиков ядра (<see cref="PilotCrossCatalog"/>).
/// </para>
/// </remarks>
public static class SaveSitePolicy
{
    /// <summary>Сколько взаимодействий нужно, чтобы записать слот в любой точке (одно).
    /// Все варианты (крестик/«Атеист») одинаково удобны.</summary>
    public const int InteractionsPerSave = 1;

    /// <summary>Название храмового ритуала для носящих крестик.</summary>
    public const string CrossRitualTitle = "Тихий груз";

    /// <summary>Название светской замены ритуала у «Атеиста».</summary>
    public const string AtheistRitualTitle = "Чёрный ящик";

    /// <summary>Причина записи в «тихом углу» у пилота с крестиком.</summary>
    public const string CrossRitualReason = "храм · Тихий груз";

    /// <summary>Причина записи в «тихом углу» у «Атеиста».</summary>
    public const string AtheistRitualReason = "храм · чёрный ящик (атеист)";

    /// <summary>Причина записи у терминала сохранения.</summary>
    public const string TerminalReason = "терминал сохранения";

    /// <summary>Причина записи у койки в кубрике.</summary>
    public const string BunkReason = "койка · короткий сон";

    /// <summary>Баннер и настроение ритуала с крестиком.</summary>
    public const string CrossRitualBanner = "ТИХИЙ ГРУЗ СНЯТ · СВЕЧА ГОРИТ";

    /// <summary>Баннер и настроение светской записи у «Атеиста».</summary>
    public const string AtheistRitualBanner = "ТЕЛЕМЕТРИЯ ЗАПИСАНА · ЧЁРНЫЙ ЯЩИК ЦЕЛ";

    /// <summary>Носит ли пилот крестик (любой вариант, кроме «Атеиста»).</summary>
    /// <param name="crossId">Идентификатор крестика из <see cref="PilotCrossCatalog"/> (может быть <see langword="null"/>).</param>
    /// <returns><see langword="true"/>, если крестик отрисовывается в 3D.</returns>
    public static bool HasCross(string? crossId) => PilotCrossCatalog.HasCross(crossId);

    /// <summary>Точка сохранения для пилота без крестика называется светски, но работает так же.</summary>
    /// <param name="hasCross">Есть ли у пилота крестик.</param>
    /// <returns>Готовая точка «тихого угла».</returns>
    public static SaveSitePlan RitualCorner(bool hasCross) => hasCross
        ? new SaveSitePlan(
            SaveSiteKind.RitualCorner,
            "Храм · " + CrossRitualTitle + " (свеча)",
            CrossRitualReason,
            CrossRitualBanner,
            "в полётном листе: тихий груз снят, свеча догорела до конца записи",
            Ritual: true)
        : new SaveSitePlan(
            SaveSiteKind.RitualCorner,
            "Тихий угол · " + AtheistRitualTitle + " (телеметрия)",
            AtheistRitualReason,
            AtheistRitualBanner,
            "в полётном листе: чёрный ящик исправен, телеметрия смены в целости",
            Ritual: false);

    /// <summary>Разрешает точку сохранения по её типу и наличию крестика.</summary>
    /// <param name="site">Тип точки.</param>
    /// <param name="hasCross">Есть ли у пилота крестик.</param>
    /// <returns>План точки (подпись, причина, баннер, настроение).</returns>
    /// <exception cref="ArgumentOutOfRangeException">Неизвестный тип точки.</exception>
    public static SaveSitePlan Resolve(SaveSiteKind site, bool hasCross) => site switch
    {
        SaveSiteKind.RitualCorner => RitualCorner(hasCross),
        SaveSiteKind.SaveTerminal => new SaveSitePlan(
            SaveSiteKind.SaveTerminal,
            "Терминал сохранения",
            TerminalReason,
            "ЗАПИСЬ ГОТОВА · ТЕРМИНАЛ СОХРАНИЛ СМЕНУ",
            "в полётном листе: смена записана на доковом терминале",
            Ritual: false),
        SaveSiteKind.Bunk => new SaveSitePlan(
            SaveSiteKind.Bunk,
            "Койка · лог смены",
            BunkReason,
            "ЛОГ СМЕНЫ ЗАКРЫТ · КОЙКА ЗАПИСАЛА СОН",
            "в полётном листе: короткий сон записан, подушка холодная",
            Ritual: false),
        _ => throw new ArgumentOutOfRangeException(nameof(site), site, "Неизвестная точка сохранения."),
    };

    /// <summary>Разрешает точку сохранения по идентификатору крестика из профиля пилота.</summary>
    /// <param name="site">Тип точки.</param>
    /// <param name="crossId">Идентификатор крестика (может быть <see langword="null"/> — «Атеист»).</param>
    /// <returns>План точки.</returns>
    public static SaveSitePlan ResolveForCross(SaveSiteKind site, string? crossId) => Resolve(site, HasCross(crossId));

    /// <summary>Все точки сохранения, доступные и с крестиком, и без него (порядок — как в мире).</summary>
    public static IReadOnlyList<SaveSiteKind> AllSites { get; } = new[]
    {
        SaveSiteKind.RitualCorner,
        SaveSiteKind.SaveTerminal,
        SaveSiteKind.Bunk,
    };
}