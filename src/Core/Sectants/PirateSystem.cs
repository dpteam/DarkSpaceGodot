using System;

namespace DarkSpace.Core.Sectants;

/// <summary>Результат пиратской активности.</summary>
public readonly struct PirateRaidResult
{
    /// <summary>Создаёт результат активности.</summary>
    public PirateRaidResult(
        PirateActivityKind activity,
        bool success,
        long stolenCredits,
        int stolenSpiceUnits,
        int stolenArtifacts,
        int settlementDamage,
        int relationDelta,
        int tradeImpactPermille,
        int wantedRiskDelta,
        string message)
    {
        Activity = activity;
        Success = success;
        StolenCredits = stolenCredits;
        StolenSpiceUnits = stolenSpiceUnits;
        StolenArtifacts = stolenArtifacts;
        SettlementDamage = settlementDamage;
        RelationDelta = relationDelta;
        TradeImpactPermille = tradeImpactPermille;
        WantedRiskDelta = wantedRiskDelta;
        Message = message ?? string.Empty;
    }

    /// <summary>Тип активности.</summary>
    public PirateActivityKind Activity { get; }

    /// <summary>Активность удалась.</summary>
    public bool Success { get; }

    /// <summary>Украдено кредитов.</summary>
    public long StolenCredits { get; }

    /// <summary>Украдено единиц пряности.</summary>
    public int StolenSpiceUnits { get; }

    /// <summary>Украдено артефактов.</summary>
    public int StolenArtifacts { get; }

    /// <summary>Урон поселению.</summary>
    public int SettlementDamage { get; }

    /// <summary>Изменение отношений с фракциями.</summary>
    public int RelationDelta { get; }

    /// <summary>Влияние на торговлю в permille.</summary>
    public int TradeImpactPermille { get; }

    /// <summary>Прибавка к риску розыска.</summary>
    public int WantedRiskDelta { get; }

    /// <summary>Лорное сообщение.</summary>
    public string Message { get; }
}

/// <summary>Влияние пиратов на торговлю и розыск (данные).</summary>
public readonly struct PirateTradeImpact
{
    /// <summary>Создаёт описание влияния.</summary>
    public PirateTradeImpact(int priceBiasPermille, int availabilityPermille, bool blackMarketAvailable, int wantedRisk)
    {
        PriceBiasPermille = priceBiasPermille;
        AvailabilityPermille = availabilityPermille;
        BlackMarketAvailable = blackMarketAvailable;
        WantedRisk = wantedRisk;
    }

    /// <summary>Надбавка к ценам в permille (отрицательная — дефицит и грабёж).</summary>
    public int PriceBiasPermille { get; }

    /// <summary>Доступность товаров в permille.</summary>
    public int AvailabilityPermille { get; }

    /// <summary>Доступен чёрный рынок.</summary>
    public bool BlackMarketAvailable { get; }

    /// <summary>Дополнительный риск розыска.</summary>
    public int WantedRisk { get; }
}

/// <summary>
/// Детерминированная система пиратских остатков: мародёрство, чёрные рынки, миграция и респавн.
/// </summary>
/// <remarks>
/// Пиратов нельзя полностью уничтожить или сделать союзниками: сила флота всегда не меньше 1,
/// а после разгрома флот восстанавливается по таймеру. Влияние на торговлю и розыск выдаётся
/// как данные и не меняет реальные цены ядра.
/// </remarks>
public sealed class PirateSystem
{
    private readonly SectantConfig _config;
    private readonly ulong _root;
    private readonly PirateState _state;

    private PirateSystem(SectantConfig config, ulong root, PirateState state)
    {
        _config = config;
        _root = root;
        _state = state;
        _state.Normalize();
    }

    /// <summary>Создаёт систему с базовым пиратским флотом.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="config">Настройки или <see langword="null"/>.</param>
    public static PirateSystem Create(ulong worldSeed, SectantConfig? config = null)
    {
        SectantConfig safe = (config ?? new SectantConfig()).Normalize();
        ulong root = SectantSeeds.Root(worldSeed, safe.ContentVersion, safe.RulesetVersion);
        var state = new PirateState
        {
            FleetStrength = Math.Min(safe.PirateFleetMax, 6),
            BaseCount = safe.PirateBaseCount,
            BlackMarketCount = safe.PirateBlackMarketCount,
        };
        return new PirateSystem(safe, root, state);
    }

    /// <summary>Восстанавливает систему из состояния.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="state">Состояние пиратов.</param>
    /// <param name="config">Настройки или <see langword="null"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static PirateSystem FromState(ulong worldSeed, PirateState state, SectantConfig? config = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        SectantConfig safe = (config ?? new SectantConfig()).Normalize();
        ulong root = SectantSeeds.Root(worldSeed, safe.ContentVersion, safe.RulesetVersion);
        return new PirateSystem(safe, root, state.Clone());
    }

    /// <summary>Возвращает нормализованную копию состояния.</summary>
    public PirateState CaptureState() => _state.Clone();

    /// <summary>Пиратов нельзя полностью уничтожить.</summary>
    public bool CanBeDestroyed => PirateCatalog.CanBeDestroyed;

    /// <summary>С пиратами нельзя заключить союз.</summary>
    public bool CanAlly => PirateCatalog.CanAlly;

    /// <summary>Текущая сила флота.</summary>
    public int FleetStrength => _state.FleetStrength;

    /// <summary>Всего налётов.</summary>
    public int Raids => _state.Raids;

    /// <summary>Всего миграций.</summary>
    public int Migrations => _state.Migrations;

    /// <summary>Всего респавнов.</summary>
    public int Respawns => _state.Respawns;

    /// <summary>Украдено кредитов всего.</summary>
    public long StolenCredits => _state.StolenCredits;

    /// <summary>Украдено единиц пряности всего.</summary>
    public long StolenSpiceUnits => _state.StolenSpiceUnits;

    /// <summary>Украдено артефактов всего.</summary>
    public long StolenArtifacts => _state.StolenArtifacts;

    /// <summary>
    /// Выполняет пиратскую активность. Налёты грабят ресурсы, пряность и артефакты,
    /// чёрный рынок влияет на торговлю, миграция переносит базу, респавн восстанавливает флот.
    /// </summary>
    /// <param name="kind">Тип активности.</param>
    /// <param name="second">Игровая секунда.</param>
    /// <param name="targetKey">Ключ цели (поселение, склад, система).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если активность неизвестна.</exception>
    public PirateRaidResult Execute(PirateActivityKind kind, long second, ulong targetKey)
    {
        PirateActivityDefinition def = PirateCatalog.Get(kind);
        long safeSecond = Math.Max(0L, second);
        switch (kind)
        {
            case PirateActivityKind.Migration:
                _state.Migrations = Math.Min(int.MaxValue, _state.Migrations + 1);
                return new PirateRaidResult(
                    kind,
                    true,
                    0,
                    0,
                    0,
                    0,
                    0,
                    0,
                    0,
                    "Пиратская база ушла в другой сектор; ищите новый след.");
            case PirateActivityKind.Respawn:
                bool restored = TryRespawn(safeSecond);
                return new PirateRaidResult(
                    kind,
                    restored,
                    0,
                    0,
                    0,
                    0,
                    0,
                    0,
                    0,
                    restored ? "Пиратский флот вернулся из тени." : "Флот ещё не восстановился.");
        }

        if (kind == PirateActivityKind.BlackMarketTrade)
        {
            _state.LastTradeImpactPermille = def.TradeImpactPermille;
            _state.WantedRisk = Math.Clamp(_state.WantedRisk + def.WantedRiskDelta, 0, 5);
            return new PirateRaidResult(
                kind,
                true,
                0,
                0,
                0,
                0,
                0,
                def.TradeImpactPermille,
                def.WantedRiskDelta,
                "Сделка на чёрном рынке: товар ушёл без пошлины, но с риском.");
        }

        ulong hash = SectantSeeds.For(
            _root,
            SectantSeedPurpose.RaidRoll,
            targetKey,
            safeSecond,
            _state.Raids);
        bool success = SectantSeeds.Permille(hash) < 800;
        _state.Raids = Math.Min(int.MaxValue, _state.Raids + 1);
        _state.LastRaidSecond = safeSecond;
        _state.LastTradeImpactPermille = def.TradeImpactPermille;
        _state.WantedRisk = Math.Clamp(_state.WantedRisk + def.WantedRiskDelta, 0, 5);

        if (!success)
        {
            return new PirateRaidResult(
                kind,
                false,
                0,
                0,
                0,
                0,
                0,
                def.TradeImpactPermille,
                def.WantedRiskDelta,
                $"Пираты попытались устроить «{def.Name}», но ушли ни с чем.");
        }

        long credits = 0;
        int spice = 0;
        int artifacts = 0;
        int settlementDamage = 0;

        if (def.MaxCredits > 0)
        {
            ulong amountHash = SectantSeeds.For(
                _root,
                SectantSeedPurpose.RaidPick,
                targetKey,
                safeSecond,
                _state.Raids);
            credits = SectantSeeds.Range(amountHash, def.MinCredits, def.MaxCredits + 1);
            _state.StolenCredits = Math.Min(long.MaxValue / 2, _state.StolenCredits + credits);
        }

        if (def.MaxSpice > 0)
        {
            ulong spiceHash = SectantSeeds.For(
                _root,
                SectantSeedPurpose.RaidPick,
                targetKey,
                safeSecond,
                _state.Raids + 1);
            spice = SectantSeeds.Range(spiceHash, def.MinSpice, def.MaxSpice + 1);
            _state.StolenSpiceUnits = Math.Min(long.MaxValue / 2, _state.StolenSpiceUnits + spice);
        }

        if (def.ArtifactChancePermille > 0)
        {
            ulong artifactHash = SectantSeeds.For(
                _root,
                SectantSeedPurpose.ArtifactPick,
                targetKey,
                safeSecond,
                _state.Raids);
            if (SectantSeeds.Permille(artifactHash) < def.ArtifactChancePermille)
            {
                artifacts = 1;
                _state.StolenArtifacts = Math.Min(long.MaxValue, _state.StolenArtifacts + 1);
            }
        }

        if (def.MaxSettlementDamage > 0)
        {
            ulong damageHash = SectantSeeds.For(
                _root,
                SectantSeedPurpose.RaidPick,
                targetKey,
                safeSecond,
                _state.Raids + 2);
            settlementDamage = SectantSeeds.Range(
                damageHash,
                def.MinSettlementDamage,
                def.MaxSettlementDamage + 1);
        }

        return new PirateRaidResult(
            kind,
            true,
            credits,
            spice,
            artifacts,
            settlementDamage,
            def.RelationDelta,
            def.TradeImpactPermille,
            def.WantedRiskDelta,
            $"Пираты: «{def.Name}». Города горят, склады пусты, следы заметены.");
    }

    /// <summary>
    /// Наносит урон пиратскому флоту. Полностью уничтожить нельзя: сила всегда не меньше 1,
    /// а после разгрома флот восстанавливается по таймеру.
    /// </summary>
    /// <param name="damage">Нанесённый урон.</param>
    /// <param name="second">Игровая секунда.</param>
    /// <returns><see langword="true"/>, если флот временно подавлен и ушёл на респавн.</returns>
    public bool DefeatFleet(int damage, long second = 0)
    {
        if (damage <= 0)
        {
            return false;
        }

        long safeSecond = Math.Max(0L, second);
        if ((long)_state.FleetStrength - damage <= 0)
        {
            _state.FleetStrength = 1;
            _state.RespawnAtSecond = safeSecond + _config.PirateRespawnSeconds;
            _state.Respawns = Math.Min(int.MaxValue, _state.Respawns + 1);
            return true;
        }

        _state.FleetStrength = Math.Max(1, _state.FleetStrength - damage);
        return false;
    }

    /// <summary>Двигает время и восстанавливает пиратский флот по таймеру респавна.</summary>
    /// <param name="second">Игровая секунда.</param>
    /// <returns><see langword="true"/>, если флот восстановился.</returns>
    public bool AdvanceTo(long second)
    {
        long safeSecond = Math.Max(0L, second);
        if (_state.RespawnAtSecond > 0 && safeSecond >= _state.RespawnAtSecond)
        {
            _state.FleetStrength = Math.Min(
                _config.PirateFleetMax,
                _state.FleetStrength + 4);
            _state.RespawnAtSecond = 0L;
            return true;
        }

        return false;
    }

    /// <summary>Возвращает данные о влиянии пиратов на торговлю и розыск.</summary>
    public PirateTradeImpact GetTradeImpact()
    {
        int availability = Math.Clamp(1000 + _state.LastTradeImpactPermille, 0, 1000);
        return new PirateTradeImpact(
            _state.LastTradeImpactPermille,
            availability,
            _state.BlackMarketCount > 0,
            _state.WantedRisk);
    }

    /// <summary>Попытка полностью уничтожить пиратов всегда проваливается (данные-инвариант).</summary>
    /// <param name="reason">Причина отказа.</param>
    public bool TryDestroy(out string reason)
    {
        reason = "Пираты — остатки уничтоженных империй: их флоты мигрируют и респавнятся.";
        return PirateCatalog.CanBeDestroyed;
    }

    /// <summary>Попытка заключить союз с пиратами всегда проваливается (данные-инвариант).</summary>
    /// <param name="reason">Причина отказа.</param>
    public bool TryAlly(out string reason)
    {
        reason = "Пираты не заключают союзов: только сделки, дань и временное перемирие.";
        return PirateCatalog.CanAlly;
    }

    /// <summary>Возвращает описание активности пиратов.</summary>
    /// <param name="kind">Тип активности.</param>
    public static PirateActivityDefinition GetActivity(PirateActivityKind kind) => PirateCatalog.Get(kind);

    private bool TryRespawn(long second)
    {
        if (_state.RespawnAtSecond == 0L)
        {
            return false;
        }

        if (second < _state.RespawnAtSecond)
        {
            return false;
        }

        _state.FleetStrength = Math.Min(
            _config.PirateFleetMax,
            Math.Max(_state.FleetStrength, 1) + 4);
        _state.RespawnAtSecond = 0L;
        return true;
    }
}