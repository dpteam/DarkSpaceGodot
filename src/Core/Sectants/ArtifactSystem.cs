using System;

namespace DarkSpace.Core.Sectants;

/// <summary>Сигнал радара «жёлтые радиоволны» над неисследованной планетой.</summary>
public readonly struct ArtifactSignal
{
    /// <summary>Создаёт сигнал радара.</summary>
    /// <param name="kind">Тип сигнала.</param>
    /// <param name="artifactId">Артефакт или инструмент (пусто для засады).</param>
    /// <param name="planetKey">Ключ планеты.</param>
    /// <param name="label">Подпись для UI/журнала.</param>
    /// <param name="jammingStrength">Сила радиопомех (0 — нет засады).</param>
    /// <param name="fleetSize">Размер пиратского флота засады.</param>
    public ArtifactSignal(
        RadarSignalKind kind,
        string artifactId,
        ulong planetKey,
        string label,
        int jammingStrength,
        int fleetSize)
    {
        Kind = kind;
        ArtifactId = artifactId ?? string.Empty;
        PlanetKey = planetKey;
        Label = label ?? string.Empty;
        JammingStrength = jammingStrength;
        FleetSize = fleetSize;
    }

    /// <summary>Тип сигнала.</summary>
    public RadarSignalKind Kind { get; }

    /// <summary>Идентификатор артефакта/инструмента.</summary>
    public string ArtifactId { get; }

    /// <summary>Ключ планеты.</summary>
    public ulong PlanetKey { get; }

    /// <summary>Подпись «жёлтых радиоволн».</summary>
    public string Label { get; }

    /// <summary>Сила радиопомех.</summary>
    public int JammingStrength { get; }

    /// <summary>Размер пиратского флота в засаде.</summary>
    public int FleetSize { get; }

    /// <summary>Сигнал оказался засадой пиратов.</summary>
    public bool IsAmbush => Kind == RadarSignalKind.PirateAmbush;

    /// <summary>Сигнал указывает на инструмент изменения поверхности.</summary>
    public bool IsSurfaceTool => Kind == RadarSignalKind.SurfaceTool;
}

/// <summary>Результат разбора сигнала радара.</summary>
public readonly struct ArtifactResolution
{
    /// <summary>Создаёт результат разбора сигнала.</summary>
    public ArtifactResolution(
        ArtifactSignal signal,
        string artifactId,
        bool ambush,
        int fleetSize,
        int jammingStrength,
        string message)
    {
        Signal = signal;
        ArtifactId = artifactId ?? string.Empty;
        IsAmbush = ambush;
        FleetSize = fleetSize;
        JammingStrength = jammingStrength;
        Message = message ?? string.Empty;
    }

    /// <summary>Исходный сигнал.</summary>
    public ArtifactSignal Signal { get; }

    /// <summary>Идентификатор полученного артефакта (пусто для засады).</summary>
    public string ArtifactId { get; }

    /// <summary>Разбор оказался засадой пиратов.</summary>
    public bool IsAmbush { get; }

    /// <summary>Размер флота засады.</summary>
    public int FleetSize { get; }

    /// <summary>Сила радиопомех.</summary>
    public int JammingStrength { get; }

    /// <summary>Лорное сообщение для журнала.</summary>
    public string Message { get; }
}

/// <summary>Результат кражи артефакта у владельца.</summary>
public readonly struct ArtifactTheftResult
{
    /// <summary>Создаёт результат кражи.</summary>
    public ArtifactTheftResult(
        bool success,
        string artifactId,
        ArtifactOwnerKind owner,
        int relationDelta,
        bool triggersShipAttack,
        string message)
    {
        Success = success;
        ArtifactId = artifactId ?? string.Empty;
        Owner = owner;
        RelationDelta = relationDelta;
        TriggersShipAttack = triggersShipAttack;
        Message = message ?? string.Empty;
    }

    /// <summary>Кража удалась.</summary>
    public bool Success { get; }

    /// <summary>Идентификатор артефакта.</summary>
    public string ArtifactId { get; }

    /// <summary>Владелец до кражи.</summary>
    public ArtifactOwnerKind Owner { get; }

    /// <summary>Изменение отношений с владельцем.</summary>
    public int RelationDelta { get; }

    /// <summary>Корабли владельца атакуют без объявления войны.</summary>
    public bool TriggersShipAttack { get; }

    /// <summary>Лорное сообщение.</summary>
    public string Message { get; }
}

/// <summary>Данные изменения поверхности инструментом.</summary>
public readonly struct SurfaceChange
{
    /// <summary>Создаёт описание изменения поверхности.</summary>
    public SurfaceChange(string artifactId, ulong planetKey, string colorHex, bool terraformed, string message)
    {
        ArtifactId = artifactId ?? string.Empty;
        PlanetKey = planetKey;
        ColorHex = colorHex ?? string.Empty;
        Terraformed = terraformed;
        Message = message ?? string.Empty;
    }

    /// <summary>Использованный инструмент.</summary>
    public string ArtifactId { get; }

    /// <summary>Ключ планеты.</summary>
    public ulong PlanetKey { get; }

    /// <summary>Цвет поверхности в формате #RRGGBB.</summary>
    public string ColorHex { get; }

    /// <summary>Инструмент терраформирует, а не только окрашивает.</summary>
    public bool Terraformed { get; }

    /// <summary>Лорное сообщение.</summary>
    public string Message { get; }
}

/// <summary>
/// Детерминированная система артефактов и «жёлтых радиоволн».
/// </summary>
/// <remarks>
/// Сигналы, засады, штрафы за кражу и цены продажи зависят только от мирового сида, ключа
/// планеты и каталога. Системные часы, глобальный ГПСЧ и <c>Guid</c> не используются.
/// </remarks>
public sealed class ArtifactSystem
{
    private readonly ulong _root;
    private readonly ArtifactState _state;

    private ArtifactSystem(ulong root, ArtifactState state)
    {
        _root = root;
        _state = state;
        _state.Normalize();
    }

    /// <summary>Создаёт систему с пустым состоянием.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="config">Настройки версий или <see langword="null"/>.</param>
    public static ArtifactSystem Create(ulong worldSeed, SectantConfig? config = null)
    {
        SectantConfig safe = (config ?? new SectantConfig()).Normalize();
        ulong root = SectantSeeds.Root(worldSeed, safe.ContentVersion, safe.RulesetVersion);
        return new ArtifactSystem(root, new ArtifactState());
    }

    /// <summary>Восстанавливает систему из состояния.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="state">Состояние артефактов.</param>
    /// <param name="config">Настройки версий или <see langword="null"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static ArtifactSystem FromState(ulong worldSeed, ArtifactState state, SectantConfig? config = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        SectantConfig safe = (config ?? new SectantConfig()).Normalize();
        ulong root = SectantSeeds.Root(worldSeed, safe.ContentVersion, safe.RulesetVersion);
        return new ArtifactSystem(root, state.Clone());
    }

    /// <summary>Возвращает нормализованную копию состояния.</summary>
    public ArtifactState CaptureState() => _state.Clone();

    /// <summary>Число записей об артефактах.</summary>
    public int RecordCount => _state.Records.Count;

    /// <summary>Всего украдено артефактов.</summary>
    public int StolenCount => _state.StolenCount;

    /// <summary>Всего выставлено трофеев.</summary>
    public int TrophyCount => _state.TrophyCount;

    /// <summary>Всего найдено засад.</summary>
    public int AmbushCount => _state.AmbushCount;

    /// <summary>
    /// Сканирует планету и возвращает сигнал «жёлтых радиоволн» или <see langword="null"/>,
    /// если планета уже исследована.
    /// </summary>
    /// <param name="planetKey">Ключ планеты (см. <see cref="SectantSeeds.PackPlanet"/>).</param>
    /// <param name="alreadyExplored">Планета уже исследована.</param>
    public ArtifactSignal? ScanPlanet(ulong planetKey, bool alreadyExplored)
    {
        if (alreadyExplored)
        {
            return null;
        }

        _state.ScanCount = Math.Min(int.MaxValue, _state.ScanCount + 1);
        ulong hash = SectantSeeds.For(_root, SectantSeedPurpose.RadarScan, planetKey, 0L, 0);
        int permille = SectantSeeds.Permille(hash);

        if (permille < ArtifactCatalog.ArtifactSignalPermille)
        {
            ArtifactDefinition artifact = PickArtifact(planetKey, surfaceTool: false);
            return new ArtifactSignal(
                RadarSignalKind.Artifact,
                artifact.Id,
                planetKey,
                $"{ArtifactCatalog.YellowWaveLabel}: артефакт",
                0,
                0);
        }

        if (permille < ArtifactCatalog.ToolSignalPermille)
        {
            ArtifactDefinition tool = PickArtifact(planetKey, surfaceTool: true);
            return new ArtifactSignal(
                RadarSignalKind.SurfaceTool,
                tool.Id,
                planetKey,
                $"{ArtifactCatalog.YellowWaveLabel}: инструмент",
                0,
                0);
        }

        ulong ambushHash = SectantSeeds.For(_root, SectantSeedPurpose.AmbushRoll, planetKey, 0L, 0);
        int jamming = SectantSeeds.Range(ambushHash, 40, 91);
        int fleet = SectantSeeds.Range(ambushHash >> 17, 2, 7);
        return new ArtifactSignal(
            RadarSignalKind.PirateAmbush,
            string.Empty,
            planetKey,
            $"{ArtifactCatalog.YellowWaveLabel}: радиопомехи",
            jamming,
            fleet);
    }

    /// <summary>Разбирает сигнал радара: выдаёт артефакт или запускает засаду.</summary>
    /// <param name="signal">Сигнал, полученный из <see cref="ScanPlanet"/>.</param>
    /// <param name="second">Игровая секунда.</param>
    public ArtifactResolution ResolveSignal(ArtifactSignal signal, long second = 0)
    {
        if (signal.IsAmbush)
        {
            _state.AmbushCount = Math.Min(int.MaxValue, _state.AmbushCount + 1);
            return new ArtifactResolution(
                signal,
                string.Empty,
                ambush: true,
                signal.FleetSize,
                signal.JammingStrength,
                "Радиопомехи оказались приманкой: пиратский флот уже рядом.");
        }

        if (ArtifactCatalog.Find(signal.ArtifactId) is null)
        {
            return new ArtifactResolution(signal, string.Empty, false, 0, 0, "Сигнал растворился в шуме.");
        }

        ArtifactRecord? existing = _state.Find(signal.ArtifactId);
        if (existing is null)
        {
            _state.Records.Add(new ArtifactRecord
            {
                ArtifactId = signal.ArtifactId,
                Owner = ArtifactOwnerKind.Neutral,
                DiscoveredSecond = Math.Max(0L, second),
            });
        }

        ArtifactDefinition def = ArtifactCatalog.Get(signal.ArtifactId);
        return new ArtifactResolution(
            signal,
            def.Id,
            ambush: false,
            0,
            0,
            $"Найден артефакт: {def.Name}.");
    }

    /// <summary>
    /// Крадёт артефакт у владельца. У Сектантов штраф фиксированный (−100), у остальных −3…−7;
    /// кража вызывает атаку кораблей владельца без объявления войны.
    /// </summary>
    /// <param name="artifactId">Идентификатор артефакта.</param>
    /// <param name="owner">Владелец.</param>
    /// <param name="planetKey">Ключ планеты/объекта кражи.</param>
    /// <param name="second">Игровая секунда.</param>
    public ArtifactTheftResult TrySteal(
        string artifactId,
        ArtifactOwnerKind owner,
        ulong planetKey,
        long second = 0)
    {
        ArtifactDefinition? def = ArtifactCatalog.Find(artifactId);
        if (def is null || !Enum.IsDefined(owner))
        {
            return new ArtifactTheftResult(false, artifactId, owner, 0, false, "Неизвестный артефакт.");
        }

        if (owner == ArtifactOwnerKind.Neutral)
        {
            return new ArtifactTheftResult(false, artifactId, owner, 0, false, "У ничейного артефакта нет владельца.");
        }

        int delta;
        if (owner == ArtifactOwnerKind.Sectants)
        {
            delta = ArtifactCatalog.SectantTheftPenalty;
        }
        else
        {
            ulong hash = SectantSeeds.For(
                _root,
                SectantSeedPurpose.TheftPenalty,
                planetKey,
                (long)owner,
                0);
            delta = -SectantSeeds.Range(hash, 3, 8);
        }

        ArtifactRecord? record = _state.Find(artifactId);
        if (record is null)
        {
            record = new ArtifactRecord
            {
                ArtifactId = artifactId,
                DiscoveredSecond = Math.Max(0L, second),
            };
            _state.Records.Add(record);
        }

        if (!record.IsStolen)
        {
            _state.StolenCount = Math.Min(int.MaxValue, _state.StolenCount + 1);
        }

        record.Owner = owner;
        record.IsStolen = true;
        record.IsSold = false;
        record.IsTrophy = false;
        record.ColonyId = string.Empty;
        record.DiscoveredSecond = Math.Max(0L, second);

        string ownerName = owner switch
        {
            ArtifactOwnerKind.Sectants => "Сектантов",
            ArtifactOwnerKind.Pirates => "пиратов",
            _ => "чужой империи",
        };

        return new ArtifactTheftResult(
            true,
            def.Id,
            owner,
            delta,
            triggersShipAttack: true,
            $"Артефакт «{def.Name}» украден у {ownerName}; корабли идут на перехват.");
    }

    /// <summary>Возвращает цену продажи артефакта указанной группе рас.</summary>
    /// <param name="artifactId">Идентификатор артефакта.</param>
    /// <param name="group">Группа рас.</param>
    public int GetSalePrice(string artifactId, RaceValuationGroup group)
        => ArtifactCatalog.GetSalePrice(artifactId, group);

    /// <summary>Продаёт артефакт и возвращает цену (0 — артефакта нет или он уже продан).</summary>
    /// <param name="artifactId">Идентификатор артефакта.</param>
    /// <param name="group">Группа рас.</param>
    public int Sell(string artifactId, RaceValuationGroup group)
    {
        ArtifactRecord? record = _state.Find(artifactId);
        if (record is null || record.IsSold)
        {
            return 0;
        }

        record.IsSold = true;
        record.IsTrophy = false;
        record.ColonyId = string.Empty;
        return ArtifactCatalog.GetSalePrice(artifactId, group);
    }

    /// <summary>Выставляет артефакт трофеем в колонии или на базе.</summary>
    /// <param name="artifactId">Идентификатор артефакта.</param>
    /// <param name="colonyId">Идентификатор колонии/базы.</param>
    public bool PlaceTrophy(string artifactId, string colonyId)
    {
        if (string.IsNullOrWhiteSpace(colonyId))
        {
            return false;
        }

        ArtifactRecord? record = _state.Find(artifactId);
        if (record is null || record.IsSold)
        {
            return false;
        }

        if (!record.IsTrophy)
        {
            _state.TrophyCount = Math.Min(int.MaxValue, _state.TrophyCount + 1);
        }

        record.IsTrophy = true;
        record.ColonyId = colonyId;
        return true;
    }

    /// <summary>Применяет инструмент окрашивания/терраформирования к планете.</summary>
    /// <param name="artifactId">Идентификатор инструмента.</param>
    /// <param name="planetKey">Ключ планеты.</param>
    /// <param name="colorHex">Цвет поверхности в формате #RRGGBB.</param>
    public SurfaceChange ApplySurfaceTool(string artifactId, ulong planetKey, string colorHex)
    {
        ArtifactDefinition? def = ArtifactCatalog.Find(artifactId);
        if (def is null || !def.IsSurfaceTool)
        {
            return new SurfaceChange(artifactId, planetKey, string.Empty, false, "Это не инструмент изменения.");
        }

        if (!IsValidColor(colorHex))
        {
            return new SurfaceChange(artifactId, planetKey, string.Empty, false, "Неверный цвет поверхности.");
        }

        bool terraformed = def.Kind == ArtifactKind.Terraformer;
        string message = terraformed
            ? "Терраформер перестроил климат планеты."
            : "Поверхность планеты окрашена в выбранный цвет.";
        return new SurfaceChange(def.Id, planetKey, colorHex, terraformed, message);
    }

    /// <summary>Проверяет формат цвета #RRGGBB.</summary>
    /// <param name="colorHex">Строка цвета.</param>
    public static bool IsValidColor(string? colorHex)
    {
        if (colorHex is null || colorHex.Length != 7 || colorHex[0] != '#')
        {
            return false;
        }

        for (int i = 1; i < colorHex.Length; i++)
        {
            char c = colorHex[i];
            bool hex = (c >= '0' && c <= '9')
                || (c >= 'a' && c <= 'f')
                || (c >= 'A' && c <= 'F');
            if (!hex)
            {
                return false;
            }
        }

        return true;
    }

    private ArtifactDefinition PickArtifact(ulong planetKey, bool surfaceTool)
    {
        int matches = 0;
        for (int i = 0; i < ArtifactCatalog.Count; i++)
        {
            if (ArtifactCatalog.All[i].IsSurfaceTool == surfaceTool)
            {
                matches++;
            }
        }

        if (matches == 0)
        {
            return ArtifactCatalog.All[0];
        }

        ulong hash = SectantSeeds.For(_root, SectantSeedPurpose.ArtifactPick, planetKey, 0L, 0);
        int pick = (int)(hash % (ulong)matches);
        int seen = 0;
        for (int i = 0; i < ArtifactCatalog.Count; i++)
        {
            ArtifactDefinition def = ArtifactCatalog.All[i];
            if (def.IsSurfaceTool != surfaceTool)
            {
                continue;
            }

            if (seen == pick)
            {
                return def;
            }

            seen++;
        }

        return ArtifactCatalog.All[0];
    }
}