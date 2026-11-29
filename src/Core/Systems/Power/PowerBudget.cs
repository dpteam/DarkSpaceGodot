using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Systems.Power;

/// <summary>Тип энергоресурса корабля.</summary>
public enum EnergyType
{
    /// <summary>Топливо двигателей (масса).</summary>
    Fuel = 0,

    /// <summary>Заряд батарей: оружие, щиты, системы.</summary>
    Battery = 1,
}

/// <summary>
/// Энергетический контейнер: запас, максимум и скорость восстановления.
/// </summary>
/// <remarks>
/// Несколько контейнеров одного типа объединяются в общий бюджет и опустошаются
/// пропорционально своему запасу — так повреждённый бак не «обнуляется» первым.
/// </remarks>
public sealed class EnergyContainer
{
    /// <summary>Создаёт контейнер.</summary>
    /// <param name="type">Тип энергии.</param>
    /// <param name="capacity">Максимальный запас (&gt; 0).</param>
    /// <param name="rechargePerSecond">Восстановление в секунду (0 — не восстанавливается).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если ёмкость не положительна или восстановление отрицательно.</exception>
    public EnergyContainer(EnergyType type, double capacity, double rechargePerSecond = 0.0)
    {
        if (!double.IsFinite(capacity) || capacity <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "Ёмкость должна быть положительной.");
        }

        if (!double.IsFinite(rechargePerSecond) || rechargePerSecond < 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(rechargePerSecond), rechargePerSecond, "Восстановление не может быть отрицательным.");
        }

        Type = type;
        Capacity = capacity;
        Level = capacity;
        RechargePerSecond = rechargePerSecond;
    }

    /// <summary>Тип энергии.</summary>
    public EnergyType Type { get; }

    /// <summary>Максимальный запас.</summary>
    public double Capacity { get; }

    /// <summary>Восстановление в секунду.</summary>
    public double RechargePerSecond { get; }

    /// <summary>Текущий запас.</summary>
    public double Level { get; private set; }

    /// <summary>Доля запаса 0..1.</summary>
    public double Fraction => Capacity <= 0.0 ? 0.0 : Level / Capacity;

    /// <summary>Включает контейнер в общий бюджет.</summary>
    public bool Active { get; set; } = true;

    /// <summary>Списывает до <paramref name="amount"/>, возвращает фактически списанное.</summary>
    /// <param name="amount">Желаемое количество (отрицательное игнорируется).</param>
    public double Drain(double amount)
    {
        if (!double.IsFinite(amount) || amount <= 0.0)
        {
            return 0.0;
        }

        double drained = Math.Min(amount, Level);
        Level -= drained;
        return drained;
    }

    /// <summary>Заряжает до <paramref name="amount"/>, возвращает фактически добавленное.</summary>
    /// <param name="amount">Желаемое количество (отрицательное игнорируется).</param>
    public double Charge(double amount)
    {
        if (!double.IsFinite(amount) || amount <= 0.0)
        {
            return 0.0;
        }

        double added = Math.Min(amount, Capacity - Level);
        Level += added;
        return added;
    }

    /// <summary>Восстанавливает энергию за шаг времени.</summary>
    /// <param name="deltaSeconds">Шаг времени (&gt; 0).</param>
    public void Recharge(double deltaSeconds)
    {
        if (RechargePerSecond > 0.0 && double.IsFinite(deltaSeconds) && deltaSeconds > 0.0)
        {
            Charge(RechargePerSecond * deltaSeconds);
        }
    }
}

/// <summary>
/// Бюджет энергии корабля: заявки подсистем, пропорциональное списание и восстановление.
/// </summary>
/// <remarks>
/// <para>
/// Модель перенесена по мотивам `Aircraft.gd` / `EnergyContainer.gd` из
/// `refs/godot/simplified-flightsim` (MIT, © fbcosentino), переписана на C# и адаптирована
/// под детерминированный фиксированный шаг: заявки копятся в течение тика, списываются один раз
/// в <see cref="Commit"/>, поэтому результат не зависит от частоты кадров.
/// </para>
/// <para>
/// Заявка, которая не помещается в остаток бюджета, отклоняется целиком: подсистема получает
/// отказ и не может «частично выстрелить». Это осознанное игровое правило, а не приближение.
/// </para>
/// </remarks>
public sealed class PowerBudget
{
    private readonly List<EnergyContainer> _containers = new();
    private readonly Dictionary<EnergyType, double> _reserved = new();

    /// <summary>Добавляет контейнер в бюджет.</summary>
    /// <param name="container">Контейнер.</param>
    /// <exception cref="ArgumentNullException">Если контейнер равен null.</exception>
    public void Add(EnergyContainer container)
    {
        ArgumentNullException.ThrowIfNull(container);
        _containers.Add(container);
    }

    /// <summary>Все контейнеры (только чтение).</summary>
    public IReadOnlyList<EnergyContainer> Containers => _containers;

    /// <summary>Суммарный запас энергии данного типа по активным контейнерам.</summary>
    /// <param name="type">Тип энергии.</param>
    public double Available(EnergyType type)
    {
        double total = 0.0;
        foreach (EnergyContainer container in _containers)
        {
            if (container.Active && container.Type == type)
            {
                total += container.Level;
            }
        }

        return total;
    }

    /// <summary>Максимальный запас энергии данного типа по активным контейнерам.</summary>
    /// <param name="type">Тип энергии.</param>
    public double Capacity(EnergyType type)
    {
        double total = 0.0;
        foreach (EnergyContainer container in _containers)
        {
            if (container.Active && container.Type == type)
            {
                total += container.Capacity;
            }
        }

        return total;
    }

    /// <summary>Доля запаса 0..1 для HUD.</summary>
    /// <param name="type">Тип энергии.</param>
    public double Fraction(EnergyType type)
    {
        double capacity = Capacity(type);
        return capacity <= 0.0 ? 0.0 : Available(type) / capacity;
    }

    /// <summary>
    /// Заявляет расход на текущий тик. Возвращает <see langword="false"/>, если энергии не хватает;
    /// в этом случае заявка не учитывается.
    /// </summary>
    /// <param name="type">Тип энергии.</param>
    /// <param name="amount">Требуемое количество (&gt; 0).</param>
    public bool Request(EnergyType type, double amount)
    {
        if (!double.IsFinite(amount) || amount <= 0.0)
        {
            return false;
        }

        double alreadyReserved = _reserved.GetValueOrDefault(type);
        if (Available(type) - alreadyReserved < amount)
        {
            return false;
        }

        _reserved[type] = alreadyReserved + amount;
        return true;
    }

    /// <summary>Сколько зарезервировано на текущем тике.</summary>
    /// <param name="type">Тип энергии.</param>
    public double Reserved(EnergyType type) => _reserved.GetValueOrDefault(type);

    /// <summary>
    /// Списывает зарезервированное, распределяя расход пропорционально запасу контейнеров,
    /// и восстанавливает энергию за шаг. Вызывается один раз в конце тика.
    /// </summary>
    /// <param name="deltaSeconds">Шаг времени (&gt; 0).</param>
    public void Commit(double deltaSeconds)
    {
        foreach ((EnergyType type, double amount) in _reserved)
        {
            DrainProportionally(type, amount);
        }

        _reserved.Clear();

        foreach (EnergyContainer container in _containers)
        {
            container.Recharge(deltaSeconds);
        }
    }

    private void DrainProportionally(EnergyType type, double amount)
    {
        double available = Available(type);
        if (available <= 0.0 || amount <= 0.0)
        {
            return;
        }

        double remaining = Math.Min(amount, available);
        double drained = 0.0;
        EnergyContainer? largest = null;

        // Доля каждого контейнера от общего запаса — повреждённый бак не обнуляется первым.
        foreach (EnergyContainer container in _containers)
        {
            if (!container.Active || container.Type != type)
            {
                continue;
            }

            drained += container.Drain(remaining * (container.Level / available));
            if (largest is null || container.Level > largest.Level)
            {
                largest = container;
            }
        }

        // Досписываем погрешность округления с самого полного контейнера.
        double rounding = remaining - drained;
        if (rounding > 1e-12)
        {
            largest?.Drain(rounding);
        }
    }
}
