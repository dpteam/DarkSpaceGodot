using System.Globalization;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

namespace DarkSpace.Core.Travel;

/// <summary>Единые настройки JSON для прогресса/гейтов путешествий (camelCase, инвариантная культура).</summary>
internal static class TravelJson
{
    /// <summary>Настройки сериализации модуля.</summary>
    internal static readonly JsonSerializerSettings Settings = new()
    {
        Formatting = Formatting.None,
        Culture = CultureInfo.InvariantCulture,
        TypeNameHandling = TypeNameHandling.None,
        NullValueHandling = NullValueHandling.Include,
        DateParseHandling = DateParseHandling.None,
        FloatParseHandling = FloatParseHandling.Double,
        ContractResolver = new CamelCasePropertyNamesContractResolver(),
    };
}