using System;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace DarkSpace.Core.PlayerEditor;

/// <summary>
/// Склейка и разбор полного JSON профиля пилота: внешность остаётся корневым объектом, а блок
/// находок <c>secretCosmetics</c> добавляется отдельным аддитивным полем.
/// </summary>
/// <remarks>
/// Формат профиля не ломается: <see cref="PilotAppearance.TryFromJson"/> игнорирует незнакомые
/// поля, поэтому старые сборки читают новые файлы, а новые сборки читают старые файлы без блока
/// находок (пустая коллекция). Методы не бросают наружу ошибок JSON: при повреждении возвращается
/// исходная внешность без блока либо <see langword="null"/> для извлечения.
/// </remarks>
public static class PlayerProfileJson
{
    /// <summary>Имя аддитивного корневого поля с коллекцией находок.</summary>
    public const string SecretsPropertyName = "secretCosmetics";

    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true,
    };

    private static readonly JsonDocumentOptions ReadOptions = new()
    {
        AllowTrailingCommas = true,
        CommentHandling = JsonCommentHandling.Skip,
    };

    /// <summary>
    /// Добавляет блок находок к JSON внешности. Если блок пуст или его не удалось разобрать,
    /// возвращается исходная внешность без изменений.
    /// </summary>
    /// <param name="appearanceJson">JSON внешности пилота (корневой объект).</param>
    /// <param name="secretsJson">JSON блока находок (может быть <see langword="null"/>).</param>
    /// <returns>Полный JSON профиля.</returns>
    /// <exception cref="ArgumentException">Если <paramref name="appearanceJson"/> пуст.</exception>
    public static string Compose(string appearanceJson, string? secretsJson)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(appearanceJson);
        if (string.IsNullOrWhiteSpace(secretsJson))
        {
            return appearanceJson;
        }

        try
        {
            if (JsonNode.Parse(appearanceJson, nodeOptions: null, documentOptions: ReadOptions) is not JsonObject root)
            {
                return appearanceJson;
            }

            JsonNode? secrets = JsonNode.Parse(secretsJson, nodeOptions: null, documentOptions: ReadOptions);
            if (secrets is null)
            {
                return appearanceJson;
            }

            root[SecretsPropertyName] = secrets;
            return root.ToJsonString(WriteOptions);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or InvalidOperationException or ArgumentException)
        {
            return appearanceJson;
        }
    }

    /// <summary>Извлекает вложенный блок из JSON профиля как самостоятельный JSON.</summary>
    /// <param name="profileJson">Полный JSON профиля (может быть <see langword="null"/>).</param>
    /// <param name="propertyName">Имя корневого поля.</param>
    /// <returns>JSON блока либо <see langword="null"/>, если поля нет или JSON повреждён.</returns>
    public static string? ExtractProperty(string? profileJson, string propertyName)
    {
        if (string.IsNullOrWhiteSpace(profileJson) || string.IsNullOrWhiteSpace(propertyName))
        {
            return null;
        }

        try
        {
            if (JsonNode.Parse(profileJson, nodeOptions: null, documentOptions: ReadOptions) is not JsonObject root)
            {
                return null;
            }

            if (!root.TryGetPropertyValue(propertyName, out JsonNode? node) || node is null)
            {
                return null;
            }

            return node.ToJsonString(WriteOptions);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or InvalidOperationException)
        {
            return null;
        }
    }
}