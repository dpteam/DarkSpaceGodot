using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Pets;

/// <summary>Эффект, порождённый способностью питомца за шаг (данные для боевой интеграции).</summary>
/// <param name="Kind">Вид эффекта.</param>
/// <param name="Target">Фактический получатель эффекта.</param>
/// <param name="TargetId">Идентификатор цели: 0 для <see cref="PetEffectTarget.Self"/>, <c>OwnerId</c> для хозяина, id угрозы для врага.</param>
/// <param name="Amount">Сила эффекта (урон/лечение/щит/доля замедления/метки).</param>
/// <param name="Duration">Длительность эффекта, с (0 — мгновенный).</param>
/// <param name="AbilityId">Идентификатор способности-источника.</param>
/// <param name="SourcePetId">Идентификатор питомца-источника.</param>
public sealed record PetEffect(
    PetEffectKind Kind,
    PetEffectTarget Target,
    int TargetId,
    double Amount,
    double Duration,
    string AbilityId,
    string SourcePetId);

/// <summary>Событие шага питомца (для журнала/HUD/звука).</summary>
/// <param name="Tick">Номер шага (значение <see cref="PetState.Tick"/> до инкремента).</param>
/// <param name="Type">Тип события.</param>
/// <param name="Message">Русское описание для ленты/HUD.</param>
/// <param name="TargetId">Идентификатор цели или 0.</param>
/// <param name="Amount">Урон/лечение/изменение или 0.</param>
/// <param name="Duration">Длительность эффекта или 0.</param>
/// <param name="AbilityId">Идентификатор способности или пустая строка.</param>
public sealed record PetEvent(
    long Tick,
    PetEventType Type,
    string Message,
    int TargetId = 0,
    double Amount = 0.0,
    double Duration = 0.0,
    string AbilityId = "");

/// <summary>Результат применения команды питомца.</summary>
/// <param name="Accepted">Команда принята.</param>
/// <param name="Reason">Причина отказа (<see cref="PetRejectReason.None"/> при успехе).</param>
/// <param name="Message">Русское сообщение для журнала/HUD.</param>
public sealed record PetCommandResult(bool Accepted, PetRejectReason Reason, string Message)
{
    /// <summary>Создаёт успешный результат команды.</summary>
    /// <param name="message">Сообщение.</param>
    public static PetCommandResult Ok(string message) => new(true, PetRejectReason.None, message);

    /// <summary>Создаёт отклонённый результат команды.</summary>
    /// <param name="reason">Причина отказа.</param>
    /// <param name="message">Сообщение.</param>
    public static PetCommandResult Rejected(PetRejectReason reason, string message) => new(false, reason, message);
}

/// <summary>Угроза (враг) в контексте шага питомца.</summary>
/// <param name="Id">Идентификатор угрозы (больше 0).</param>
/// <param name="Position">Позиция в мире (условные единицы Phase 0 — метры).</param>
/// <param name="Health">Остаток здоровья; значения ≤ 0 считаются мёртвой угрозой.</param>
public sealed record PetThreat(int Id, Vector3D Position, double Health = 100.0)
{
    /// <summary>Жива ли угроза (здоровье положительное и конечное).</summary>
    public bool IsAlive => Id > 0 && double.IsFinite(Health) && Health > 0.0;
}

/// <summary>Круговое препятствие в горизонтальной плоскости (вертикальный цилиндр) для упрощённого обхода.</summary>
/// <param name="Id">Идентификатор препятствия.</param>
/// <param name="Center">Центр препятствия (используются X и Z).</param>
/// <param name="Radius">Радиус препятствия, м (≤ 0 игнорируется).</param>
public sealed record PetObstacle(int Id, Vector3D Center, double Radius);

/// <summary>Контекст одного шага <see cref="PetAiModel.Step"/>: хозяин, команда, угрозы, препятствия и среда.</summary>
public sealed class PetContext
{
    /// <summary>Идентификатор хозяина (используется как <c>TargetId</c> эффектов на хозяина; по умолчанию 1).</summary>
    public int OwnerId { get; init; } = 1;

    /// <summary>Позиция хозяина в мире.</summary>
    public Vector3D OwnerPosition { get; init; } = Vector3D.Zero;

    /// <summary>Доля здоровья хозяина (0…1); влияет на автоматическое лечение в защите.</summary>
    public double OwnerHealthFraction { get; init; } = 1.0;

    /// <summary>Команда на этот шаг или <see langword="null"/>.</summary>
    public PetCommand? Command { get; init; }

    /// <summary>Идентификатор цели для команды <see cref="PetCommand.Attack"/> (0 — выбрать ближайшую угрозу в радиусе агрессии).</summary>
    public int CommandTargetId { get; init; }

    /// <summary>Есть ли еда для команды <see cref="PetCommand.Feed"/>.</summary>
    public bool FoodAvailable { get; init; }

    /// <summary>Есть ли рядом с хозяином другие питомцы (влияет на ревнивый характер).</summary>
    public bool OtherPetsNearOwner { get; init; }

    /// <summary>Живые и прочие угрозы вокруг (порядок не важен: выбор детерминирован по Id/расстоянию).</summary>
    public IReadOnlyList<PetThreat> Hostiles { get; init; } = Array.Empty<PetThreat>();

    /// <summary>Препятствия для упрощённого обхода.</summary>
    public IReadOnlyList<PetObstacle> Obstacles { get; init; } = Array.Empty<PetObstacle>();
}

/// <summary>Итог одного детерминированного шага питомца.</summary>
public sealed class PetStepResult
{
    /// <summary>Номер обработанного шага (значение <see cref="PetState.Tick"/> до инкремента).</summary>
    public required long Tick { get; init; }

    /// <summary>Результат команды или <see langword="null"/>, если команды не было.</summary>
    public PetCommandResult? CommandResult { get; init; }

    /// <summary>Порождённые эффекты в порядке возникновения.</summary>
    public IReadOnlyList<PetEffect> Effects { get; init; } = Array.Empty<PetEffect>();

    /// <summary>События шага в порядке возникновения.</summary>
    public IReadOnlyList<PetEvent> Events { get; init; } = Array.Empty<PetEvent>();

    /// <summary>Активна ли приманка/отвлечение после шага.</summary>
    public bool DecoyActive { get; init; }

    /// <summary>Позиция приманки (совпадает с позицией питомца на момент шага).</summary>
    public Vector3D DecoyPosition { get; init; }

    /// <summary>Остаток времени приманки, с.</summary>
    public double DecoyRemaining { get; init; }

    /// <summary>Текущая цель питомца (0 — нет).</summary>
    public int TargetId { get; init; }

    /// <summary>Режим поведения после шага.</summary>
    public PetAiMode Mode { get; init; }
}
