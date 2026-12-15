using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace DarkSpace.Core.ALife;

/// <summary>
/// Версионированный SHA-256 канонического представления меты мира A-Life.
/// </summary>
/// <remarks>
/// В мете только целые числа, строки, bool и массивы — нет double/libm, поэтому digest
/// кроссплатформен и не зависит от культуры. Ключи JSON-объектов сортируются ordinal,
/// порядок массивов сохраняется (массивы меты уже отсортированы детерминированно).
/// </remarks>
public static class WorldMetaDigest
{
    /// <summary>Идентификатор схемы канонизации меты Phase 0.</summary>
    public const string FormatVersion = "darkspace-alife-phase0-v1";

    /// <summary>Возвращает SHA-256 в hex нижнего регистра.</summary>
    /// <param name="snapshot">Мета-снимок мира.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="snapshot"/> равен <see langword="null"/>.</exception>
    public static string Compute(WorldMetaSnapshot snapshot)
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
            var properties = new List<JProperty>(obj.Count);
            var ordered = new List<JProperty>();
            foreach (JProperty property in obj.Properties())
            {
                ordered.Add(property);
            }

            ordered.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
            foreach (JProperty property in ordered)
            {
                properties.Add(new JProperty(property.Name, Canonicalize(property.Value)));
            }

            return new JObject(properties);
        }

        if (token is JArray array)
        {
            var items = new List<JToken>(array.Count);
            foreach (JToken item in array)
            {
                items.Add(Canonicalize(item));
            }

            return new JArray(items);
        }

        return token.DeepClone();
    }
}
