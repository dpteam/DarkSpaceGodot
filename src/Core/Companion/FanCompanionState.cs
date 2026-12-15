using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Companion;

/// <summary>
/// Тайник, в котором «Фанат Архитектора» прячется на станции: комната, описание и локальные
/// координаты (метры, пол на <c>y = 0</c>, как в 3D-хабе станции).
/// </summary>
/// <param name="Index">Индекс тайника в <see cref="FanCompanionState.Hideouts"/>.</param>
/// <param name="Id">Стабильный строковый идентификатор тайника.</param>
/// <param name="RoomId">Идентификатор зоны станции (<c>concourse</c>, <c>chapel</c>, <c>bar</c>, …).</param>
/// <param name="RoomTitle">Название комнаты для HUD/подсказок.</param>
/// <param name="SpotDescription">Короткое описание места («за музыкальным автоматом в буфете»).</param>
/// <param name="Position">Локальная позиция фаната на станции (пол, метры).</param>
/// <param name="YawRadians">Начальный поворот фаната (радианы, 0 — взгляд на +Z).</param>
public sealed record FanHideout(
    int Index,
    string Id,
    string RoomId,
    string RoomTitle,
    string SpotDescription,
    Vector3D Position,
    float YawRadians);

/// <summary>
/// Компактный снимок состояния фаната для сохранения/передачи между сценами.
/// </summary>
/// <param name="Found">Фанат уже найден игроком.</param>
/// <param name="Recruited">Фанат присоединился и ходит за игроком.</param>
/// <param name="FoundSystemIndex">Индекс системы, где фанат был найден (-1 — неизвестно).</param>
/// <param name="HideoutIndex">Индекс тайника в <see cref="FanCompanionState.Hideouts"/> (-1 — нет).</param>
public readonly record struct FanCompanionSnapshot(
    bool Found,
    bool Recruited,
    int FoundSystemIndex,
    int HideoutIndex);

/// <summary>
/// Состояние «Фаната Архитектора»: редкий детерминированный спавн на станции, скрытый тайник,
/// флаги «найден»/«завербован» и переносимое состояние для сохранения сессии.
/// </summary>
/// <remarks>
/// <para>
/// Класс не зависит от Godot и <c>GameContext</c>: интегратор создаёт один экземпляр на сессию
/// (или хранит <see cref="FanCompanionSnapshot"/> в сохранении) и вызывает
/// <see cref="TryFindAtStation"/> при входе игрока на станцию, а <see cref="Recruit"/>
/// при взаимодействии. Редкость: 1 шанс из <see cref="SpawnOneIn"/> (≈5.26%) на станцию,
/// детерминированно от <c>(worldSeed, systemIndex)</c>; тайник — детерминированно от той же пары.
/// </para>
/// <para>
/// Все методы детерминированы: <see cref="System.Random"/> и текущая культура не используются.
/// </para>
/// </remarks>
public sealed class FanCompanionState
{
    /// <summary>Редкость спавна: один шанс из <see cref="SpawnOneIn"/> (~5.26%).</summary>
    public const int SpawnOneIn = 19;

    /// <summary>Сколько систем по умолчанию просматривает <see cref="FindSpawnSystemIndex"/>.</summary>
    public const int DefaultTestSearch = 4096;

    /// <summary>Вероятность спавна на конкретной станции (1 / <see cref="SpawnOneIn"/>).</summary>
    public static double SpawnProbability => 1.0 / SpawnOneIn;

    /// <summary>Стабильная таблица тайников на станции (координаты — локальные метры 3D-хаба).</summary>
    public static IReadOnlyList<FanHideout> Hideouts { get; } = new FanHideout[]
    {
        new(0, "concourse_window", "concourse", "ЗАЛ ОЖИДАНИЯ", "за колонной у панорамного окна", new Vector3D(-5.2, 0.0, -6.15), 0.9f),
        new(1, "concourse_bench", "concourse", "ЗАЛ ОЖИДАНИЯ", "за скамьёй в юго-восточном углу зала", new Vector3D(5.25, 0.0, 4.25), -2.3f),
        new(2, "corridor_west_pipes", "corridor_west", "КОРИДОР · КАНЦЕЛЯРИЯ", "за трубами в конце западного коридора", new Vector3D(-8.95, 0.0, 0.55), 1.6f),
        new(3, "mission_filing", "mission_office", "КАНЦЕЛЯРИЯ КОНТРАКТОВ", "за картотекой в канцелярии", new Vector3D(-15.3, 0.0, 2.15), 0.7f),
        new(4, "corridor_chapel_poster", "corridor_chapel", "КОРИДОР · ХРАМ", "за плакатом в коридоре храма", new Vector3D(-4.95, 0.0, 7.8), 3.1f),
        new(5, "chapel_candles", "chapel", "ВСЕЛЕНСКОЕ ПРАВОСЛАВИЕ", "за свечами в северо-западном углу храма", new Vector3D(-8.75, 0.0, 14.05), 0.8f),
        new(6, "bar_jukebox", "bar", "БУФЕТ «УСТАЛЫЙ ШТОРМАН»", "за музыкальным автоматом в буфете", new Vector3D(9.65, 0.0, 13.15), -0.6f),
        new(7, "bar_barrels", "bar", "БУФЕТ «УСТАЛЫЙ ШТОРМАН»", "за бочками у стены буфета", new Vector3D(3.05, 0.0, 13.2), 2.4f),
        new(8, "corridor_east_niche", "corridor_east", "КОРИДОР · ШЛЮЗ 3", "в нише восточного коридора", new Vector3D(8.6, 0.0, -1.7), -1.6f),
        new(9, "gate_info_stand", "gate_hall", "ШЛЮЗ 3 · ПОСАДКА", "за информационной стойкой в шлюзе", new Vector3D(14.6, 0.0, 2.15), 2.2f),
        new(10, "crew_lockers", "crew_quarters", "КУБРИК ЭКИПАЖА", "за шкафчиками в кубрике экипажа", new Vector3D(17.65, 0.0, 6.15), -1.9f),
        new(11, "crew_bunks", "crew_quarters", "КУБРИК ЭКИПАЖА", "в углу кубрика за койками", new Vector3D(11.95, 0.0, 10.9), 0.6f),
    };

    /// <summary>Найден ли фанат игроком (тайник раскрыт).</summary>
    public bool Found { get; private set; }

    /// <summary>Присоединился ли фанат к игроку (ходит следом).</summary>
    public bool Recruited { get; private set; }

    /// <summary>Индекс системы, где фанат был найден (или <see langword="null"/>).</summary>
    public int? FoundSystemIndex { get; private set; }

    /// <summary>Тайник, где фанат ждёт игрока (или <see langword="null"/>, если ещё не найден).</summary>
    public FanHideout? Hideout { get; private set; }

    /// <summary>
    /// Детерминированная проверка спавна фаната на станции: <see langword="true"/> примерно
    /// в 1 случае из <see cref="SpawnOneIn"/>.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="systemIndex">Индекс системы (≥ 0).</param>
    /// <returns><see langword="true"/>, если в этой системе на станции спрятан фанат.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="systemIndex"/> отрицателен.</exception>
    public static bool IsSpawnStation(ulong worldSeed, int systemIndex)
    {
        ThrowIfNegativeSystemIndex(systemIndex);
        ulong hash = SeedHelper.Combine(
            worldSeed,
            SeedHelper.FromString("fan-companion-spawn"),
            unchecked((ulong)(uint)systemIndex));
        return hash % SpawnOneIn == 0;
    }

    /// <summary>
    /// Детерминированно вычисляет индекс тайника на станции для пары <c>(worldSeed, systemIndex)</c>.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="systemIndex">Индекс системы (≥ 0).</param>
    /// <returns>Индекс в <see cref="Hideouts"/> (0..<see cref="Hideouts"/>.Count - 1).</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="systemIndex"/> отрицателен.</exception>
    public static int ResolveHideoutIndex(ulong worldSeed, int systemIndex)
    {
        ThrowIfNegativeSystemIndex(systemIndex);
        ulong hash = SeedHelper.Combine(
            worldSeed,
            SeedHelper.FromString("fan-companion-hideout"),
            unchecked((ulong)(uint)systemIndex));
        return (int)(hash % (ulong)Hideouts.Count);
    }

    /// <summary>
    /// Возвращает тайник, где фанат прячется на станции (независимо от редкости спавна).
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="systemIndex">Индекс системы (≥ 0).</param>
    /// <returns>Описание тайника.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="systemIndex"/> отрицателен.</exception>
    public static FanHideout ResolveHideout(ulong worldSeed, int systemIndex)
        => Hideouts[ResolveHideoutIndex(worldSeed, systemIndex)];

    /// <summary>
    /// Ищет ближайшую систему начиная с <paramref name="startIndex"/>, где спавн фаната срабатывает.
    /// Удобный гарантированный помощник для тестов и демонстраций.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="startIndex">Первый проверяемый индекс системы (≥ 0).</param>
    /// <param name="maxAttempts">Сколько систем проверить (≥ 1).</param>
    /// <returns>Индекс системы или -1, если в диапазоне совпадений нет.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="startIndex"/> &lt; 0 или <paramref name="maxAttempts"/> &lt; 1.</exception>
    public static int FindSpawnSystemIndex(ulong worldSeed, int startIndex = 0, int maxAttempts = DefaultTestSearch)
    {
        if (startIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(startIndex), startIndex, "Индекс системы не может быть отрицательным.");
        }

        if (maxAttempts < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(maxAttempts), maxAttempts, "Нужно проверить хотя бы одну систему.");
        }

        for (int i = 0; i < maxAttempts; i++)
        {
            int index = startIndex + i;
            if (IsSpawnStation(worldSeed, index))
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>
    /// Помощник для тестов/демо: находит систему с гарантированным спавном и сразу создаёт
    /// состояние с раскрытым тайником (<see cref="Found"/>, но ещё не <see cref="Recruited"/>).
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="state">Созданное состояние (или новое пустое при неудаче).</param>
    /// <param name="systemIndex">Найденный индекс системы или -1.</param>
    /// <param name="startIndex">Первый проверяемый индекс системы.</param>
    /// <param name="maxAttempts">Сколько систем проверить.</param>
    /// <returns><see langword="true"/>, если система найдена и тайник раскрыт.</returns>
    public static bool TryCreateSpawnState(
        ulong worldSeed,
        out FanCompanionState state,
        out int systemIndex,
        int startIndex = 0,
        int maxAttempts = DefaultTestSearch)
    {
        state = new FanCompanionState();
        systemIndex = FindSpawnSystemIndex(worldSeed, startIndex, maxAttempts);
        if (systemIndex < 0)
        {
            return false;
        }

        return state.TryFindAtStation(worldSeed, systemIndex) != null;
    }

    /// <summary>
    /// Пытается найти фаната на станции. Если спавн не сработал (или фанат уже завербован) —
    /// <see langword="null"/>; иначе выставляет <see cref="Found"/>, запоминает систему и тайник
    /// и возвращает тайник. Повторный вызов для той же системы возвращает тот же тайник.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="systemIndex">Индекс системы (≥ 0).</param>
    /// <returns>Тайник фаната или <see langword="null"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="systemIndex"/> отрицателен.</exception>
    public FanHideout? TryFindAtStation(ulong worldSeed, int systemIndex)
    {
        ThrowIfNegativeSystemIndex(systemIndex);
        if (Recruited)
        {
            return null;
        }

        if (Found && Hideout != null)
        {
            return FoundSystemIndex == systemIndex ? Hideout : null;
        }

        if (!IsSpawnStation(worldSeed, systemIndex))
        {
            return null;
        }

        FanHideout hideout = ResolveHideout(worldSeed, systemIndex);
        Found = true;
        FoundSystemIndex = systemIndex;
        Hideout = hideout;
        return hideout;
    }

    /// <summary>
    /// Вербует найденного фаната: после успеха <see cref="Recruited"/> становится
    /// <see langword="true"/>, и он ходит за игроком. Без предварительного <see cref="Found"/>
    /// возвращает <see langword="false"/>.
    /// </summary>
    /// <returns><see langword="true"/>, если фанат теперь завербован.</returns>
    public bool Recruit()
    {
        if (!Found || Hideout == null || Recruited)
        {
            return false;
        }

        Recruited = true;
        return true;
    }

    /// <summary>Сбрасывает состояние (новая игра/выход в меню).</summary>
    public void Reset()
    {
        Found = false;
        Recruited = false;
        FoundSystemIndex = null;
        Hideout = null;
    }

    /// <summary>Возвращает компактный снимок состояния для сохранения.</summary>
    /// <returns>Снимок с флагами, системой и индексом тайника.</returns>
    public FanCompanionSnapshot ToSnapshot()
        => new(Found, Recruited, FoundSystemIndex ?? -1, Hideout?.Index ?? -1);

    /// <summary>
    /// Восстанавливает состояние из снимка. Некорректный индекс тайника или
    /// <c>Recruited = true</c> без <c>Found</c> безопасно нормализуются.
    /// </summary>
    /// <param name="snapshot">Ранее сохранённый снимок.</param>
    /// <returns>Восстановленное состояние.</returns>
    public static FanCompanionState FromSnapshot(FanCompanionSnapshot snapshot)
    {
        var state = new FanCompanionState();
        if (snapshot.HideoutIndex >= 0 && snapshot.HideoutIndex < Hideouts.Count)
        {
            state.Hideout = Hideouts[snapshot.HideoutIndex];
            state.Found = snapshot.Found || snapshot.Recruited;
            state.FoundSystemIndex = snapshot.FoundSystemIndex >= 0 ? snapshot.FoundSystemIndex : null;
            state.Recruited = snapshot.Recruited && state.Found;
        }

        return state;
    }

    private static void ThrowIfNegativeSystemIndex(int systemIndex)
    {
        if (systemIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(systemIndex), systemIndex, "Индекс системы не может быть отрицательным.");
        }
    }
}
