using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using DarkSpace.Core.Data;
using Newtonsoft.Json;

namespace DarkSpace.Core.Encounters;

/// <summary>
/// Неизменяемый снимок встречи для отображения, сети и будущего сейва.
/// </summary>
/// <remarks>
/// Содержит данные экземпляра, вычисленные на момент снимка позицию, курс, расстояние и LOD,
/// а также список вариантов выбора. Сериализуется в JSON инвариантной культуры и
/// восстанавливается с полной валидацией.
/// </remarks>
public sealed record EncounterSnapshot
{
    private static readonly JsonSerializerSettings JsonSettings = new()
    {
        Formatting = Formatting.None,
        Culture = CultureInfo.InvariantCulture,
        TypeNameHandling = TypeNameHandling.None,
        NullValueHandling = NullValueHandling.Include,
    };

    /// <summary>Стабильный детерминированный идентификатор экземпляра.</summary>
    public ulong Id { get; init; }

    /// <summary>Производный сид экземпляра.</summary>
    public ulong Seed { get; init; }

    /// <summary>Идентификатор типа из каталога.</summary>
    public string TypeId { get; init; } = string.Empty;

    /// <summary>Название типа на русском.</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>Тип встречи.</summary>
    public EncounterKind Kind { get; init; }

    /// <summary>Редкость.</summary>
    public EncounterRarity Rarity { get; init; }

    /// <summary>Связанная фракция.</summary>
    public EncounterFaction Faction { get; init; }

    /// <summary>Привязка в координатах системы.</summary>
    public EncounterAnchor Anchor { get; init; }

    /// <summary>Индекс галактики.</summary>
    public int GalaxyIndex { get; init; }

    /// <summary>Индекс системы внутри галактики.</summary>
    public int SystemIndex { get; init; }

    /// <summary>Индекс планеты-хозяина для привязки к телу; иначе −1.</summary>
    public int HostBodyIndex { get; init; } = -1;

    /// <summary>Позиция встречи на момент снимка, AU.</summary>
    public Vector3D PositionAu { get; init; }

    /// <summary>Единичный курс встречи на момент снимка.</summary>
    public Vector3D Heading { get; init; }

    /// <summary>Характерный радиус объекта/зоны, AU.</summary>
    public double RadiusAu { get; init; }

    /// <summary>Радиус обнаружения сигнала, AU.</summary>
    public double SignalRadiusAu { get; init; }

    /// <summary>Радиус сближения/взаимодействия, AU.</summary>
    public double InteractionRadiusAu { get; init; }

    /// <summary>Сила сигнатуры 0..100.</summary>
    public int Signature { get; init; }

    /// <summary>Текст завязки/телеграфа.</summary>
    public string TelegraphText { get; init; } = string.Empty;

    /// <summary>Игровая секунда появления.</summary>
    public long SpawnedAtSecond { get; init; }

    /// <summary>Игровая секунда истечения времени жизни.</summary>
    public long ExpiresAtSecond { get; init; }

    /// <summary>Уровень детализации относительно позиции игрока на момент снимка.</summary>
    public EncounterLod Lod { get; init; }

    /// <summary>Расстояние от игрока до встречи на момент снимка, AU.</summary>
    public double DistanceAu { get; init; }

    /// <summary>Истекло ли время жизни встречи на момент снимка.</summary>
    public bool Expired { get; init; }

    /// <summary>Варианты выбора игрока.</summary>
    public IReadOnlyList<EncounterChoice> Choices { get; init; } = Array.Empty<EncounterChoice>();

    /// <summary>Сериализует снимок в детерминированную JSON-строку (инвариантная культура).</summary>
    public string ToJson()
    {
        ValidateSnapshot(this);
        var dto = new SnapshotDto
        {
            Id = Id,
            Seed = Seed,
            TypeId = TypeId,
            Title = Title,
            Kind = Kind,
            Rarity = Rarity,
            Faction = Faction,
            Anchor = Anchor,
            GalaxyIndex = GalaxyIndex,
            SystemIndex = SystemIndex,
            HostBodyIndex = HostBodyIndex,
            PositionX = PositionAu.X,
            PositionY = PositionAu.Y,
            PositionZ = PositionAu.Z,
            HeadingX = Heading.X,
            HeadingY = Heading.Y,
            HeadingZ = Heading.Z,
            RadiusAu = RadiusAu,
            SignalRadiusAu = SignalRadiusAu,
            InteractionRadiusAu = InteractionRadiusAu,
            Signature = Signature,
            TelegraphText = TelegraphText,
            SpawnedAtSecond = SpawnedAtSecond,
            ExpiresAtSecond = ExpiresAtSecond,
            Lod = Lod,
            DistanceAu = DistanceAu,
            Expired = Expired,
            Choices = new List<ChoiceDto?>(Choices.Count),
        };
        for (int i = 0; i < Choices.Count; i++)
        {
            EncounterChoice choice = Choices[i];
            dto.Choices.Add(new ChoiceDto
            {
                Index = choice.Index,
                Id = choice.Id,
                Kind = choice.Kind,
                Text = choice.Text,
                RiskBasisPoints = choice.RiskBasisPoints,
            });
        }

        return JsonConvert.SerializeObject(dto, JsonSettings);
    }

    /// <summary>Десериализует снимок из JSON-строки с проверкой корректности данных.</summary>
    /// <param name="json">JSON, полученный из <see cref="ToJson"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён или данные снимка некорректны.</exception>
    public static EncounterSnapshot FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустой JSON снимка встречи.");
        }

        SnapshotDto? dto;
        try
        {
            dto = JsonConvert.DeserializeObject<SnapshotDto>(json, JsonSettings);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("JSON снимка встречи повреждён.", ex);
        }

        if (dto is null)
        {
            throw new InvalidDataException("JSON не содержит снимка встречи.");
        }

        if (dto.Choices is null)
        {
            throw new InvalidDataException("Снимок встречи не содержит списка выборов.");
        }

        var choices = new List<EncounterChoice>(dto.Choices.Count);
        for (int i = 0; i < dto.Choices.Count; i++)
        {
            ChoiceDto? choice = dto.Choices[i];
            if (choice is null)
            {
                throw new InvalidDataException("Вариант выбора снимка не может быть null.");
            }

            choices.Add(new EncounterChoice(choice.Index, choice.Id ?? string.Empty, choice.Kind, choice.Text ?? string.Empty, choice.RiskBasisPoints));
        }

        var snapshot = new EncounterSnapshot
        {
            Id = dto.Id,
            Seed = dto.Seed,
            TypeId = dto.TypeId ?? string.Empty,
            Title = dto.Title ?? string.Empty,
            Kind = dto.Kind,
            Rarity = dto.Rarity,
            Faction = dto.Faction,
            Anchor = dto.Anchor,
            GalaxyIndex = dto.GalaxyIndex,
            SystemIndex = dto.SystemIndex,
            HostBodyIndex = dto.HostBodyIndex,
            PositionAu = new Vector3D(dto.PositionX, dto.PositionY, dto.PositionZ),
            Heading = new Vector3D(dto.HeadingX, dto.HeadingY, dto.HeadingZ),
            RadiusAu = dto.RadiusAu,
            SignalRadiusAu = dto.SignalRadiusAu,
            InteractionRadiusAu = dto.InteractionRadiusAu,
            Signature = dto.Signature,
            TelegraphText = dto.TelegraphText ?? string.Empty,
            SpawnedAtSecond = dto.SpawnedAtSecond,
            ExpiresAtSecond = dto.ExpiresAtSecond,
            Lod = dto.Lod,
            DistanceAu = dto.DistanceAu,
            Expired = dto.Expired,
            Choices = choices.AsReadOnly(),
        };
        ValidateSnapshot(snapshot);
        return snapshot;
    }

    private static void ValidateSnapshot(EncounterSnapshot snapshot)
    {
        if (snapshot.Id == 0UL)
        {
            throw new InvalidDataException("Снимок встречи содержит нулевой идентификатор.");
        }

        if (string.IsNullOrWhiteSpace(snapshot.TypeId) || EncounterCatalog.FindById(snapshot.TypeId) is null)
        {
            throw new InvalidDataException("Снимок встречи ссылается на неизвестный тип.");
        }

        if (string.IsNullOrWhiteSpace(snapshot.Title) || string.IsNullOrWhiteSpace(snapshot.TelegraphText))
        {
            throw new InvalidDataException("Снимок встречи не содержит названия или телеграфа.");
        }

        if (!Enum.IsDefined(typeof(EncounterKind), snapshot.Kind)
            || !Enum.IsDefined(typeof(EncounterRarity), snapshot.Rarity)
            || !Enum.IsDefined(typeof(EncounterFaction), snapshot.Faction)
            || !Enum.IsDefined(typeof(EncounterAnchor), snapshot.Anchor)
            || !Enum.IsDefined(typeof(EncounterLod), snapshot.Lod))
        {
            throw new InvalidDataException("Снимок встречи содержит неизвестное значение перечисления.");
        }

        if (snapshot.GalaxyIndex < 0 || snapshot.GalaxyIndex >= 256 || snapshot.SystemIndex < 0)
        {
            throw new InvalidDataException("Снимок встречи содержит недопустимые индексы галактики/системы.");
        }

        if (!EncounterInstance.IsFiniteVector(snapshot.PositionAu) || !EncounterInstance.IsFiniteVector(snapshot.Heading))
        {
            throw new InvalidDataException("Снимок встречи содержит неконечные координаты или курс.");
        }

        if (!double.IsFinite(snapshot.RadiusAu) || snapshot.RadiusAu <= 0.0
            || !double.IsFinite(snapshot.SignalRadiusAu) || snapshot.SignalRadiusAu <= 0.0
            || !double.IsFinite(snapshot.InteractionRadiusAu) || snapshot.InteractionRadiusAu <= 0.0
            || snapshot.InteractionRadiusAu > snapshot.SignalRadiusAu)
        {
            throw new InvalidDataException("Снимок встречи содержит некорректные радиусы.");
        }

        if (snapshot.Signature is < 0 or > 100)
        {
            throw new InvalidDataException("Снимок встречи содержит сигнатуру вне 0..100.");
        }

        if (snapshot.SpawnedAtSecond < 0 || snapshot.ExpiresAtSecond <= snapshot.SpawnedAtSecond)
        {
            throw new InvalidDataException("Снимок встречи содержит некорректные временные границы.");
        }

        if (!double.IsFinite(snapshot.DistanceAu) || snapshot.DistanceAu < 0.0)
        {
            throw new InvalidDataException("Снимок встречи содержит некорректное расстояние.");
        }

        if (snapshot.Anchor == EncounterAnchor.PlanetBody && snapshot.HostBodyIndex < 0)
        {
            throw new InvalidDataException("Снимок встречи на планете не содержит индекса планеты-хозяина.");
        }

        if (snapshot.Anchor != EncounterAnchor.PlanetBody && snapshot.HostBodyIndex != -1)
        {
            throw new InvalidDataException("Снимок встречи содержит лишний индекс планеты-хозяина.");
        }

        if (snapshot.Choices is null || snapshot.Choices.Count < 2 || snapshot.Choices.Count > 4)
        {
            throw new InvalidDataException("Снимок встречи должен содержать 2–4 варианта выбора.");
        }

        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < snapshot.Choices.Count; i++)
        {
            EncounterChoice? choice = snapshot.Choices[i];
            if (choice is null)
            {
                throw new InvalidDataException("Вариант выбора снимка не может быть null.");
            }

            if (choice.Index != i)
            {
                throw new InvalidDataException("Индекс варианта выбора не совпадает с его позицией.");
            }

            if (string.IsNullOrWhiteSpace(choice.Id) || string.IsNullOrWhiteSpace(choice.Text) || !ids.Add(choice.Id))
            {
                throw new InvalidDataException("Снимок встречи содержит пустой или повторяющийся идентификатор выбора.");
            }

            if (!Enum.IsDefined(typeof(EncounterChoiceKind), choice.Kind)
                || choice.RiskBasisPoints is < 0 or > 10000)
            {
                throw new InvalidDataException("Снимок встречи содержит некорректный вариант выбора.");
            }
        }
    }

    private sealed class SnapshotDto
    {
        public ulong Id { get; set; }

        public ulong Seed { get; set; }

        public string? TypeId { get; set; }

        public string? Title { get; set; }

        public EncounterKind Kind { get; set; }

        public EncounterRarity Rarity { get; set; }

        public EncounterFaction Faction { get; set; }

        public EncounterAnchor Anchor { get; set; }

        public int GalaxyIndex { get; set; }

        public int SystemIndex { get; set; }

        public int HostBodyIndex { get; set; } = -1;

        public double PositionX { get; set; }

        public double PositionY { get; set; }

        public double PositionZ { get; set; }

        public double HeadingX { get; set; }

        public double HeadingY { get; set; }

        public double HeadingZ { get; set; }

        public double RadiusAu { get; set; }

        public double SignalRadiusAu { get; set; }

        public double InteractionRadiusAu { get; set; }

        public int Signature { get; set; }

        public string? TelegraphText { get; set; }

        public long SpawnedAtSecond { get; set; }

        public long ExpiresAtSecond { get; set; }

        public EncounterLod Lod { get; set; }

        public double DistanceAu { get; set; }

        public bool Expired { get; set; }

        public List<ChoiceDto?>? Choices { get; set; }
    }

    private sealed class ChoiceDto
    {
        public int Index { get; set; }

        public string? Id { get; set; }

        public EncounterChoiceKind Kind { get; set; }

        public string? Text { get; set; }

        public int RiskBasisPoints { get; set; }
    }
}
