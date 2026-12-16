using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Disasters;

/// <summary>Расчёт метрик эскалации и тревог для HUD/журнала.</summary>
public static partial class DisasterSystem
{
    /// <summary>Вычисляет метрику эскалации активного экземпляра (чем больше, тем хуже).</summary>
    /// <param name="state">Состояние корабля.</param>
    /// <param name="instance">Экземпляр бедствия.</param>
    internal static double ComputeEscalationMetric(ShipSystemsState state, DisasterInstance instance)
    {
        switch (instance.Kind)
        {
            case DisasterKind.ReactorOverheat:
                return state.ReactorHeat;
            case DisasterKind.HullBreach:
                return 100.0 - state.GetCompartment(instance.Compartment).Pressure;
            case DisasterKind.GravityFailure:
                return 100.0 - state.GravityLevel;
            case DisasterKind.Fire:
                return state.GetCompartment(instance.Compartment).Fire;
            case DisasterKind.MeteorBarrage:
                return 100.0 - state.OverallHullIntegrity;
            case DisasterKind.RadiationFlash:
            {
                double maxRadiation = 0.0;
                for (int i = 0; i < state.CompartmentArray.Length; i++)
                {
                    double value = state.CompartmentArray[i].Radiation;
                    if (value > maxRadiation)
                    {
                        maxRadiation = value;
                    }
                }

                return maxRadiation;
            }
            default:
                return 0.0;
        }
    }

    /// <summary>Строит текущий список тревог по общекорабельным метрикам, отсекам и активным бедствиям.</summary>
    /// <param name="state">Состояние корабля.</param>
    /// <returns>Тревоги в стабильном порядке; пустой список при норме.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static IReadOnlyList<DisasterAlarm> BuildAlarms(ShipSystemsState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        DisasterConfig config = state.Config;
        var alarms = new List<DisasterAlarm>();

        double hullLoss = 100.0 - state.OverallHullIntegrity;
        AddHighBadAlarm(
            alarms,
            DisasterAlarmMetric.HullLoss,
            null,
            hullLoss,
            config.HullLossAlarmCaution,
            config.HullLossAlarmWarning,
            config.HullLossAlarmCritical,
            "hull.loss",
            $"Потеря прочности корпуса: {hullLoss:0.0}%.");

        AddHighBadAlarm(
            alarms,
            DisasterAlarmMetric.ReactorHeat,
            null,
            state.ReactorHeat,
            config.ReactorHeatAlarmCaution,
            config.ReactorHeatAlarmWarning,
            config.ReactorHeatAlarmCritical,
            "reactor.heat",
            $"Тепло реактора: {state.ReactorHeat:0.0}%.");

        double gravityLoss = 100.0 - state.GravityLevel;
        AddTwoLevelAlarm(
            alarms,
            DisasterAlarmMetric.GravityLoss,
            null,
            gravityLoss,
            config.GravityLossAlarmWarning,
            config.GravityLossAlarmCritical,
            "gravity.loss",
            $"Гравитация: {state.GravityLevel:0.0}%.");

        double powerLoss = 100.0 - state.ReactorPower;
        AddTwoLevelAlarm(
            alarms,
            DisasterAlarmMetric.PowerLoss,
            null,
            powerLoss,
            config.PowerLossAlarmWarning,
            config.PowerLossAlarmCritical,
            "power.loss",
            state.ReactorPower <= Epsilon ? "Энергия отсутствует: реактор заглушен или разрушен." : $"Мощность реактора: {state.ReactorPower:0.0}%.");

        CompartmentState[] compartments = state.CompartmentArray;
        for (int i = 0; i < compartments.Length; i++)
        {
            CompartmentState compartment = compartments[i];
            string compCode = DisasterCatalog.CompartmentCode(compartment.Kind);
            string compTitle = DisasterCatalog.CompartmentTitle(compartment.Kind);

            AddHighBadAlarm(
                alarms,
                DisasterAlarmMetric.Temperature,
                compartment.Kind,
                compartment.Temperature,
                config.TemperatureAlarmCaution,
                config.TemperatureAlarmWarning,
                config.TemperatureAlarmCritical,
                compCode + ".temperature",
                $"{compTitle}: температура {compartment.Temperature:0.0} °C.");

            double pressureLoss = 100.0 - compartment.Pressure;
            AddHighBadAlarm(
                alarms,
                DisasterAlarmMetric.PressureLoss,
                compartment.Kind,
                pressureLoss,
                100.0 - config.PressureAlarmCaution,
                100.0 - config.PressureAlarmWarning,
                100.0 - config.PressureAlarmCritical,
                compCode + ".pressure",
                $"{compTitle}: давление {compartment.Pressure:0.0}%.");

            double oxygenLoss = 100.0 - compartment.Oxygen;
            AddHighBadAlarm(
                alarms,
                DisasterAlarmMetric.OxygenLoss,
                compartment.Kind,
                oxygenLoss,
                100.0 - config.OxygenAlarmCaution,
                100.0 - config.OxygenAlarmWarning,
                100.0 - config.OxygenAlarmCritical,
                compCode + ".oxygen",
                $"{compTitle}: кислород {compartment.Oxygen:0.0}%.");

            AddHighBadAlarm(
                alarms,
                DisasterAlarmMetric.Fire,
                compartment.Kind,
                compartment.Fire,
                config.FireAlarmCaution,
                config.FireAlarmWarning,
                config.FireAlarmCritical,
                compCode + ".fire",
                $"{compTitle}: пожар {compartment.Fire:0.0}.");

            AddHighBadAlarm(
                alarms,
                DisasterAlarmMetric.Radiation,
                compartment.Kind,
                compartment.Radiation,
                config.RadiationAlarmCaution,
                config.RadiationAlarmWarning,
                config.RadiationAlarmCritical,
                compCode + ".radiation",
                $"{compTitle}: радиация {compartment.Radiation:0.0}.");
        }

        List<DisasterInstance> active = state.ActiveList;
        for (int i = 0; i < active.Count; i++)
        {
            DisasterInstance instance = active[i];
            if (!instance.IsActive)
            {
                continue;
            }

            DisasterDefinition definition = instance.Definition;
            double metric = ComputeEscalationMetric(state, instance);
            DisasterAlarmLevel level;
            double threshold;
            if (metric >= definition.CriticalThreshold - Epsilon)
            {
                level = DisasterAlarmLevel.Critical;
                threshold = definition.CriticalThreshold;
            }
            else if (metric >= definition.WarningThreshold - Epsilon)
            {
                level = DisasterAlarmLevel.Warning;
                threshold = definition.WarningThreshold;
            }
            else
            {
                continue;
            }

            alarms.Add(new DisasterAlarm(
                definition.AlarmMetric,
                level,
                instance.Compartment,
                metric,
                threshold,
                "disaster." + definition.Id,
                $"Бедствие «{definition.Title}»: {DisasterCatalog.CompartmentTitle(instance.Compartment)}."));
        }

        return alarms;
    }

    private static void AddHighBadAlarm(
        List<DisasterAlarm> alarms,
        DisasterAlarmMetric metric,
        ShipCompartmentKind? compartment,
        double value,
        double caution,
        double warning,
        double critical,
        string code,
        string message)
    {
        DisasterAlarmLevel level;
        double threshold;
        if (value >= critical - Epsilon)
        {
            level = DisasterAlarmLevel.Critical;
            threshold = critical;
        }
        else if (value >= warning - Epsilon)
        {
            level = DisasterAlarmLevel.Warning;
            threshold = warning;
        }
        else if (value >= caution - Epsilon)
        {
            level = DisasterAlarmLevel.Caution;
            threshold = caution;
        }
        else
        {
            return;
        }

        alarms.Add(new DisasterAlarm(metric, level, compartment, value, threshold, code, message));
    }

    private static void AddTwoLevelAlarm(
        List<DisasterAlarm> alarms,
        DisasterAlarmMetric metric,
        ShipCompartmentKind? compartment,
        double value,
        double warning,
        double critical,
        string code,
        string message)
    {
        DisasterAlarmLevel level;
        double threshold;
        if (value >= critical - Epsilon)
        {
            level = DisasterAlarmLevel.Critical;
            threshold = critical;
        }
        else if (value >= warning - Epsilon)
        {
            level = DisasterAlarmLevel.Warning;
            threshold = warning;
        }
        else
        {
            return;
        }

        alarms.Add(new DisasterAlarm(metric, level, compartment, value, threshold, code, message));
    }
}
