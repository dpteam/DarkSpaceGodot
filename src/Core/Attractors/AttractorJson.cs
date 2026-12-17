using System.Globalization;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

namespace DarkSpace.Core.Attractors;

/// <summary>Единые настройки JSON для состояния Аттракторов (camelCase, инвариантная культура).</summary>
internal static class AttractorJson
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
