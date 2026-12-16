using System;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace DarkSpace.Core.Simulation;

/// <summary>Версионированный SHA-256 канонического представления наблюдаемого снимка.</summary>
/// <remarks>
/// Ключи JSON-объектов сортируются ordinal, порядок массивов сохраняется.
/// Числа округляются до <see cref="DecimalPlaces"/> знаков: разные libm (Windows/Linux) дают
/// расхождения в младших битах double, а digest должен быть одинаковым на поддерживаемых платформах.
/// Это не доказательство детерминизма на всех CPU/ОС и не hash скрытого состояния мира
/// (очереди команд, репутации, конфигурации интегратора).
/// </remarks>
public static class SnapshotDigest
{
    /// <summary>
    /// Идентификатор схемы канонизации; изменения формата требуют новой версии и review golden.
    /// v9: состояние вылазки <c>Expedition</c> (рюкзак, трюм, скафандр, прогулка и добыча).
    /// v8: поле буфета <c>Buffet</c> (<c>SpentCredits</c>, <c>OrdersHere</c>, <c>OrdersTakeaway</c>,
    /// <c>OrdersByItem</c>, <c>TakeawayItems</c>); по-прежнему 12 знаков после запятой (1e-12 AU ≈ 0.15 м).
    /// v7: поля систем полёта (<c>SpeedMode</c>, <c>CascadeDrive</c>, <c>AutoNav</c>); по-прежнему 12 знаков
    /// после запятой (1e-12 AU ≈ 0.15 м).
    /// v6: поля смены «Смена» (<c>Run</c>, <c>Mission</c>, <c>MissionOffers</c>, <c>Notices</c>,
    /// <c>Reputation</c>, <c>TradeCargoCapacity</c>); по-прежнему 12 знаков после запятой (1e-12 AU ≈ 0.15 м).
    /// v5: реалистичный масштаб AU/κ-сжатие, поле <c>Landing</c> в снимке, 12 знаков после запятой.
    /// </summary>
    public const string FormatVersion = "darkspace-snapshot-v9";

    /// <summary>
    /// Сколько знаков после запятой сохраняется у вещественных чисел снимка (12: квант 1e-12 AU ≈ 0.15 м).
    /// </summary>
    public const int DecimalPlaces = 12;

    /// <summary>Возвращает SHA-256 в hex нижнего регистра, независимо от культуры и порядка ключей словарей.</summary>
    /// <param name="snapshot">Снимок, не содержащий NaN/Infinity.</param>
    /// <exception cref="ArgumentNullException">Снимок равен null.</exception>
    /// <exception cref="ArgumentException">Снимок содержит NaN/Infinity.</exception>
    public static string Compute(SimulationSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var serializer = JsonSerializer.Create(new JsonSerializerSettings
        {
            Culture = CultureInfo.InvariantCulture,
            TypeNameHandling = TypeNameHandling.None,
        });
        JToken canonical = Canonicalize(JToken.FromObject(snapshot, serializer));
        byte[] bytes = Encoding.UTF8.GetBytes(FormatVersion + "\n" + canonical.ToString(Formatting.None));
        return Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    }

    private static JToken Canonicalize(JToken token)
    {
        if (token is JObject obj)
        {
            return new JObject(obj.Properties()
                .OrderBy(property => property.Name, StringComparer.Ordinal)
                .Select(property => new JProperty(property.Name, Canonicalize(property.Value))));
        }

        if (token is JArray array)
        {
            return new JArray(array.Select(Canonicalize));
        }

        if (token is JValue { Value: double number })
        {
            if (!double.IsFinite(number))
            {
                throw new ArgumentException("Cannot hash a snapshot containing NaN or Infinity.", "snapshot");
            }

            double rounded = Math.Round(number, DecimalPlaces, MidpointRounding.AwayFromZero);
            if (rounded == 0.0)
            {
                rounded = 0.0; // нормализуем -0.0
            }

            return new JValue(rounded);
        }

        return token.DeepClone();
    }
}
