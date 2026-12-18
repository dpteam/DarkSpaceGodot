using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Audio;

/// <summary>Именованные сиды и соли аудио-рецептов (только <see cref="SeedHelper"/> и константы).</summary>
public static class AudioSeeds
{
    /// <summary>Корневой сид UI-звуков (не зависит от мира).</summary>
    public const ulong UiRoot = 0x5549_0001UL;

    /// <summary>Корневой сид меню.</summary>
    public const ulong MenuRoot = 0x4D45_4E55UL;

    /// <summary>Корневой сид портала.</summary>
    public const ulong PortalRoot = 0x504F_5254UL;

    /// <summary>Корневой сид космического эмбиента.</summary>
    public const ulong SpaceRoot = 0x5350_4143UL;

    /// <summary>Корневой сид полёта/кабины.</summary>
    public const ulong FlightRoot = 0x464C_4947UL;

    /// <summary>Сид UI-кью по имени кью и номеру варианта.</summary>
    /// <param name="cueName">Имя кью (например, "hover").</param>
    /// <param name="variant">Номер варианта.</param>
    public static ulong Ui(string cueName, ulong variant = 0) => SeedHelper.Combine(UiRoot, "audio.ui." + cueName, variant);

    /// <summary>Сид события космического эмбиента по типу и номеру.</summary>
    /// <param name="kind">Тип события (whistler/chorus/crackle).</param>
    /// <param name="index">Номер варианта/события.</param>
    public static ulong SpaceEvent(string kind, ulong index) => SeedHelper.Combine(SpaceRoot, "audio.space." + kind, index);

    /// <summary>Сид меню-эмбиента (от сида мира/планеты).</summary>
    /// <param name="seed">Сид мира или планеты; 0 — корневой сид меню.</param>
    public static ulong Menu(ulong seed = 0) => SeedHelper.Combine(seed == 0 ? MenuRoot : seed, "audio.menu.ambience", 0);

    /// <summary>Сид процедурного музыкального трека (каталог проигрывателя).</summary>
    /// <param name="track">Идентификатор трека.</param>
    /// <param name="seed">Дополнительный сид (0 — корневой сид каталога).</param>
    public static ulong Music(MusicTrackId track, ulong seed = 0)
        => SeedHelper.Combine(
            SeedHelper.Combine(seed == 0 ? MusicCatalog.RootSeed : seed, "audio.music.catalog", 0),
            track.ToString().ToLowerInvariant(),
            0);

    /// <summary>Сид космического эмбиента (от сида мира; 0 — корневой).</summary>
    /// <param name="seed">Сид мира; 0 — корневой сид космоса.</param>
    public static ulong Space(ulong seed = 0) => SeedHelper.Combine(seed == 0 ? SpaceRoot : seed, "audio.space.ambience", 0);
}
