using System.Collections.Generic;
using System.Threading.Tasks;
using DarkSpace.Core.CharacterCreation;
using DarkSpace.Core.Data;
using DarkSpace.Core.Data.Save;
using DarkSpace.Core.Generation;
using DarkSpace.Core.ShipMarket;
using DarkSpace.Core.Utils.Logging;

namespace DarkSpace.Gameplay;

/// <summary>
/// Одна игровая сессия: хранит мировой сид и предоставляет доступ к генерации и сохранениям.
/// </summary>
/// <remarks>
/// Это тонкая «обёртка» над чистым ядром: сама логика генерации живёт в
/// <c>DarkSpace.Core.Generation</c> и не зависит от Godot. Слоты и автосохранения —
/// в <see cref="Slots"/> (<see cref="SaveSlotCatalog"/>).
/// </remarks>
public sealed class GameSession
{
    private SaveGame? _progress;

    /// <summary>Мировой сид текущей вселенной.</summary>
    public ulong WorldSeed { get; }

    /// <summary>Менеджер сохранений сессии.</summary>
    public SaveManager SaveManager { get; }

    /// <summary>Каталог слотов: ручные, быстрые и автосохранения.</summary>
    public SaveSlotCatalog Slots { get; }

    /// <summary>Снаряжение пилота для старта одиночного рейса после «Продолжить».</summary>
    public ExpeditionSaveState? InitialExpedition => _progress?.Expedition;

    /// <summary>Есть ли загруженный прогресс (для «Продолжить» и восстановления гаража).</summary>
    public bool HasProgress => _progress is not null;

    /// <summary>
    /// Настройки создания персонажа для старта (<see langword="null"/> у сети и сессий,
    /// созданных без выбора). У «Продолжить» заполняются из <c>SaveGame.StartSetup</c>.
    /// </summary>
    public NewGameSetup? Setup { get; }

    /// <summary>
    /// План старта (профессия, режим/песочница, ник и бонусы). У «Продолжить» восстанавливается
    /// из <c>SaveGame.StartSetup</c>, поэтому креатив снова включает права песочницы и её изоляцию.
    /// </summary>
    public NewGameStartPlan? StartPlan { get; }

    /// <summary>
    /// Гараж верфи из загруженного сохранения (<c>SaveGame.Shipyard</c>) или <see langword="null"/>
    /// у новой игры/старой версии сохранения.
    /// </summary>
    public ShipMarketSaveState? InitialShipyard => _progress?.Shipyard;

    /// <summary>
    /// Сохранённый розыск профиля (JSON модуля права) или <see langword="null"/>, если розыска нет.
    /// </summary>
    public string? InitialWantedJson => _progress?.Wanted;

    /// <summary>
    /// Розыск, который нужно записать вместе со следующим автосохранением вылазки
    /// (локальное presentation-состояние, аддитивный блок <c>SaveGame.Wanted</c>).
    /// </summary>
    internal string? PendingWantedJson { get; set; }

    /// <summary>
    /// Профиль путешествий из загруженного сохранения (JSON <c>TravelProgress</c>) или
    /// <see langword="null"/> у новой игры/старой версии сохранения.
    /// </summary>
    public string? InitialTravelJson => _progress?.Travel;

    /// <summary>
    /// Профиль путешествий, который нужно записать вместе со следующим автосохранением
    /// (аддитивный блок <c>SaveGame.Travel</c>).
    /// </summary>
    internal string? PendingTravelJson { get; set; }

    /// <summary>
    /// Слот, который нужно загрузить после возврата в главное меню (загрузка из паузы или F9).
    /// Читается главным меню и сбрасывается после успешной загрузки.
    /// </summary>
    public SaveSlotId? PendingLoadSlot { get; set; }

    internal void RestoreProgress(SaveGame save) => _progress = save;

    /// <summary>
    /// Собирает актуальное состояние для записи: инвентарь/скафандр и кредиты поверх
    /// ранее загруженного сейва, не теряя остальные поля.
    /// </summary>
    /// <param name="expedition">Снимок вылазки (рюкзак, трюм, скафандр, маски добычи).</param>
    /// <param name="credits">Текущие кредиты.</param>
    /// <param name="patch">
    /// Необязательное заполнение метаданных (система/планета/станция, смена, digest снимка).
    /// </param>
    /// <param name="shipyard">
    /// Гараж верфи на момент записи (<c>SaveGame.Shipyard</c>); <see langword="null"/> — оставить
    /// ранее записанный блок.
    /// </param>
    public SaveGame CaptureProgress(
        ExpeditionSaveState expedition,
        double credits,
        System.Action<SaveMetadata>? patch = null,
        ShipMarketSaveState? shipyard = null)
    {
        ArgumentNullException.ThrowIfNull(expedition);

        SaveGame save = _progress ?? SaveGame.CreateNew(Setup?.Nickname ?? "Пилот без имени", WorldSeed);
        save.Expedition = expedition;
        save.Player.Credits = credits;
        save.Player.Health = expedition.Inventory.Survival?.Health ?? save.Player.Health;
        // Розыск не затирается, если в этом вызове его не передали (например, сохранение без сессии).
        save.Wanted = PendingWantedJson ?? save.Wanted;
        // Профиль путешествий — аддитивный блок: без него «Продолжить» начинало с обычного прыжка.
        save.Travel = PendingTravelJson ?? save.Travel;
        // Гараж верфи — аддитивный блок: снимок передаёт слой игры, старый блок не затирается пустым.
        save.Shipyard = shipyard ?? save.Shipyard;
        // Режим старта (креатив/песочница) — аддитивный блок: без него «Продолжить» теряло креатив.
        save.StartSetup = StartSetupPersistence.Capture(StartPlan) ?? save.StartSetup;
        save.Metadata.Credits = credits;
        patch?.Invoke(save.Metadata);
        return save;
    }

    /// <summary>
    /// Сохраняет текущее состояние в ручной слот (или быстрое сохранение) и запоминает его как текущее.
    /// </summary>
    /// <param name="slot">Слот назначения.</param>
    /// <param name="save">Собранное состояние (<see cref="CaptureProgress"/>).</param>
    internal async Task<SaveSlotMetadata> SaveSlotAsync(SaveSlotId slot, SaveGame save)
    {
        ArgumentNullException.ThrowIfNull(save);

        SaveSlotMetadata meta = await Slots.SaveAsync(slot, save).ConfigureAwait(false);
        _progress = save;
        return meta;
    }

    /// <summary>Автосохранение с ротацией и зеркальной записью в прежний <c>savegame.json</c> нет.</summary>
    /// <param name="save">Собранное состояние.</param>
    /// <param name="reason">Причина записи для метаданных.</param>
    internal async Task<SaveSlotMetadata> AutoSaveAsync(SaveGame save, string reason)
    {
        ArgumentNullException.ThrowIfNull(save);

        bool newWorld = _progress is null;
        SaveSlotMetadata meta = await Slots.SaveAutoAsync(save, reason, archivePreviousWorld: newWorld).ConfigureAwait(false);
        _progress = save;
        return meta;
    }

    /// <summary>Быстрое сохранение (F5): один файл, перезаписывается.</summary>
    /// <param name="save">Собранное состояние.</param>
    internal async Task<SaveSlotMetadata> QuickSaveAsync(SaveGame save)
    {
        ArgumentNullException.ThrowIfNull(save);

        SaveSlotMetadata meta = await Slots.QuickSaveAsync(save).ConfigureAwait(false);
        _progress = save;
        return meta;
    }

    /// <summary>Загружает слот и делает его текущим прогрессом.</summary>
    /// <param name="slot">Слот для загрузки.</param>
    internal async Task<SaveLoadResult> LoadSlotAsync(SaveSlotId slot)
    {
        SaveLoadResult result = await Slots.LoadAsync(slot).ConfigureAwait(false);
        if (result.Save is { } save && result.Status is SaveLoadStatus.Loaded or SaveLoadStatus.Recovered)
        {
            _progress = save;
        }

        return result;
    }

    /// <summary>
    /// Создаёт новую игровую сессию.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="saveDirectory">Каталог сохранений (в слое движка — путь к <c>user://saves</c>).</param>
    /// <param name="maxBackups">Максимальное число хранимых бэкапов на слот.</param>
    /// <param name="setup">Настройки создания персонажа для новой игры (необязательно).</param>
    /// <param name="startPlan">План старта новой игры (необязательно, обычно вместе с <paramref name="setup"/>).</param>
    public GameSession(
        ulong worldSeed,
        string saveDirectory,
        int maxBackups = SaveBackupManager.DefaultMaxBackups,
        NewGameSetup? setup = null,
        NewGameStartPlan? startPlan = null)
    {
        WorldSeed = worldSeed;
        SaveManager = new SaveManager(saveDirectory, maxBackups);
        Slots = new SaveSlotCatalog(SaveManager);
        Setup = setup;
        StartPlan = startPlan;
    }

    /// <summary>Генерирует галактику по её индексу.</summary>
    public GalaxyData GetGalaxy(int galaxyIndex)
        => GalaxyGenerator.GenerateGalaxy(WorldSeed, galaxyIndex);

    /// <summary>Генерирует набор разумных рас для галактики.</summary>
    /// <param name="galaxy">Галактика.</param>
    public IReadOnlyList<RaceData> GetGalaxyRaces(GalaxyData galaxy)
    {
        ArgumentNullException.ThrowIfNull(galaxy);
        return RaceGenerator.GenerateGalaxyRaces(galaxy.Seed);
    }

    /// <summary>Генерирует корабль заданного класса по сиду галактики.</summary>
    /// <param name="galaxy">Галактика.</param>
    /// <param name="type">Класс корабля.</param>
    public ShipData GetShip(GalaxyData galaxy, ShipType type)
    {
        ArgumentNullException.ThrowIfNull(galaxy);
        return ShipGenerator.GenerateShip(galaxy.Seed, type);
    }

    /// <summary>Генерирует галактику, логируя результат.</summary>
    public GalaxyData GetGalaxyLogged(int galaxyIndex)
    {
        GalaxyData galaxy = GetGalaxy(galaxyIndex);
        Log.Info("Universe", $"Галактика #{galaxy.Index} «{galaxy.Name}»: {galaxy.Type}, " +
                             $"{galaxy.StarCount} систем, плотность {galaxy.Density:0.00}.");
        return galaxy;
    }
}