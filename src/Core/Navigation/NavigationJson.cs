using System.Globalization;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

namespace DarkSpace.Core.Navigation;

/// <summary>Единые настройки JSON для навигации и посещённых мест (camelCase, инвариантная культура).</summary>
internal static class NavigationJson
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
