using System;
using System.Globalization;
using System.IO;
using System.Text.Json;

namespace DarkSpace.Core.Economy.Currencies;

/// <summary>
/// Миграции сохранений валютного модуля. Схема 0 — плоский legacy-формат
/// <c>{ "schemaVersion": 0, "worldSeed": N, "credits": X, "archicoin": Y }</c>
/// с кредитами в крупных единицах и Архикоином в целых монетах.
/// </summary>
/// <remarks>
/// Миграция создаёт обычное состояние схемы 1: детерминированный каталог мира, кольцевую
/// сеть торговых связей, генезис Архикоина и кошелёк <c>player</c>. Кредиты переводятся в
/// минорные единицы с точностью 2 знака, Архикоин — на кошелёк как валюта <c>ARC</c>
/// (on-chain реестр стартует с чистого генезиса без премайна). Отрицательные и
/// переполняющие значения отклоняются через <see cref="InvalidDataException"/>.
/// </remarks>
public static class CurrencySaveMigrations
{
    /// <summary>Версия legacy-схемы, которую понимает миграция.</summary>
    public const int LegacySchemaVersion = 0;

    /// <summary>Идентификатор кошелька, создаваемого миграцией.</summary>
    public const string MigratedWalletId = "player";

    /// <summary>Мигрирует legacy-сохранение схемы 0 в нормализованное состояние схемы 1.</summary>
    /// <param name="json">JSON legacy-сохранения.</param>
    /// <returns>Состояние схемы 1 с созданным кошельком и записями журнала о переносе.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON повреждён, версия не 0 или значения некорректны.</exception>
    public static CurrencySaveState MigrateV0ToV1(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустое legacy-сохранение валют.");
        }

        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidDataException("Legacy-сохранение валют не содержит объекта.");
            }

            if (TryGetProperty(root, "schemaVersion", out JsonElement versionElement))
            {
                int version = ReadInt(versionElement, "schemaVersion");
                if (version != LegacySchemaVersion)
                {
                    throw new InvalidDataException(string.Create(
                        CultureInfo.InvariantCulture,
                        $"Миграция поддерживает только схему 0, получена {version}."));
                }
            }

            ulong worldSeed = 0UL;
            if (TryGetProperty(root, "worldSeed", out JsonElement seedElement))
            {
                worldSeed = ReadUlong(seedElement, "worldSeed");
            }

            decimal credits = 0m;
            if (TryGetProperty(root, "credits", out JsonElement creditsElement))
            {
                credits = ReadDecimal(creditsElement, "credits");
                if (credits < 0m)
                {
                    throw new InvalidDataException("Legacy-кредиты не могут быть отрицательными.");
                }
            }

            decimal archicoin = 0m;
            if (TryGetProperty(root, "archicoin", out JsonElement archicoinElement))
            {
                archicoin = ReadDecimal(archicoinElement, "archicoin");
                if (archicoin < 0m)
                {
                    throw new InvalidDataException("Legacy-Архикоин не может быть отрицательным.");
                }
            }

            long creditsMinor;
            long archicoinMinor;
            try
            {
                creditsMinor = CurrencyMath.MajorToMinor(credits, 2);
                archicoinMinor = CurrencyMath.MajorToMinor(archicoin, 8);
            }
            catch (OverflowException ex)
            {
                throw new InvalidDataException("Суммы legacy-сохранения переполняют допустимый диапазон.", ex);
            }

            if (creditsMinor > CurrencyLimits.MaxAmountMinor || archicoinMinor > CurrencyLimits.MaxAmountMinor)
            {
                throw new InvalidDataException("Суммы legacy-сохранения превышают лимит валютного модуля.");
            }

            CurrencyWorldState world = CurrencyWorldState.Create(worldSeed);
            CurrencyWallet wallet = CurrencyWallet.Create(MigratedWalletId);
            CurrencyExchangeService service = world.CreateExchangeService();
            if (creditsMinor > 0)
            {
                CurrencyResult<GrantReceipt> creditGrant = service.Grant(
                    wallet, CurrencyCatalog.CreditsCode, creditsMinor, 0L, "migration:v0->v1");
                if (!creditGrant.Success)
                {
                    throw new InvalidDataException("Не удалось перенести кредиты: " + creditGrant.Message);
                }
            }

            if (archicoinMinor > 0)
            {
                CurrencyResult<GrantReceipt> archicoinGrant = service.Grant(
                    wallet, CurrencyCatalog.ArchicoinCode, archicoinMinor, 0L, "migration:v0->v1");
                if (!archicoinGrant.Success)
                {
                    throw new InvalidDataException("Не удалось перенести Архикоин: " + archicoinGrant.Message);
                }
            }

            CurrencyResult<CurrencyWallet> added = world.AddWallet(wallet);
            if (!added.Success)
            {
                throw new InvalidDataException("Не удалось создать кошелёк миграции: " + added.Message);
            }

            return CurrencySaveState.FromState(world);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Legacy-сохранение валют повреждено.", ex);
        }
    }

    private static bool TryGetProperty(JsonElement root, string name, out JsonElement value)
    {
        foreach (JsonProperty property in root.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                value = property.Value;
                return true;
            }
        }

        value = default;
        return false;
    }

    private static int ReadInt(JsonElement element, string name)
    {
        if (element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out int number))
        {
            return number;
        }

        if (element.ValueKind == JsonValueKind.String
            && int.TryParse(element.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
        {
            return parsed;
        }

        throw new InvalidDataException("Поле legacy-сохранения '" + name + "' должно быть целым числом.");
    }

    private static ulong ReadUlong(JsonElement element, string name)
    {
        if (element.ValueKind == JsonValueKind.Number && element.TryGetUInt64(out ulong number))
        {
            return number;
        }

        if (element.ValueKind == JsonValueKind.String
            && ulong.TryParse(element.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out ulong parsed))
        {
            return parsed;
        }

        throw new InvalidDataException("Поле legacy-сохранения '" + name + "' должно быть неотрицательным целым.");
    }

    private static decimal ReadDecimal(JsonElement element, string name)
    {
        if (element.ValueKind == JsonValueKind.Number && element.TryGetDecimal(out decimal number))
        {
            return number;
        }

        if (element.ValueKind == JsonValueKind.String
            && decimal.TryParse(
                element.GetString(),
                NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent,
                CultureInfo.InvariantCulture,
                out decimal parsed))
        {
            return parsed;
        }

        throw new InvalidDataException("Поле legacy-сохранения '" + name + "' должно быть конечным числом.");
    }
}
