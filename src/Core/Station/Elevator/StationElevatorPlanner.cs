using System;
using System.Collections.Generic;
using DarkSpace.Core.Station.Mega;

namespace DarkSpace.Core.Station.Elevator;

/// <summary>
/// Строитель детерминированного плана лифта из мега-плана станции и его бесшовной привязки.
/// </summary>
/// <remarks>
/// <para>
/// Каждая палуба <c>MegaStationPlan.Decks</c> становится остановкой: код, название, тема,
/// высота пола (<c>deckIndex * DeckHeightMeters</c>), комнаты и якорь палубы из
/// <see cref="MegaStationSeamlessBinding"/>. Ничего не генерируется случайно, поэтому один и
/// тот же мега-план всегда даёт один и тот же лифт.
/// </para>
/// <para>
/// План — презентационно-производный: снимок симуляции и golden-хеш не меняются, потому что
/// лифт не входит в состояние мира и не трогает дефолты генерации.
/// </para>
/// </remarks>
public static class StationElevatorPlanner
{
    /// <summary>Высота палубы по умолчанию — шаг якорей палуб в бесшовной привязке, метры.</summary>
    public const double DefaultDeckHeightMeters = 4.0;

    /// <summary>Строит план лифта по мега-плану и (необязательно) его бесшовной привязке.</summary>
    /// <param name="plan">Мега-план станции.</param>
    /// <param name="binding">Бесшовная привязка того же плана; <see langword="null"/> — якоря будут пустыми.</param>
    /// <param name="options">Настройки; <see langword="null"/> — значения по умолчанию.</param>
    /// <returns>Детерминированный план лифта.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="plan"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">
    /// Если <paramref name="binding"/> построен для другого плана или в плане нет палуб.
    /// </exception>
    public static StationElevatorPlan Build(
        MegaStationPlan plan,
        MegaStationSeamlessBinding? binding = null,
        StationElevatorOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (plan.Decks.Count == 0)
        {
            throw new ArgumentException("Мега-план без палуб: лифт строить не из чего.", nameof(plan));
        }

        if (binding is not null && !ReferenceEquals(binding.Plan, plan))
        {
            throw new ArgumentException("Бесшовная привязка построена для другого мега-плана.", nameof(binding));
        }

        options ??= new StationElevatorOptions();
        double deckHeight = options.DeckHeightMeters > 0.0 ? options.DeckHeightMeters : DefaultDeckHeightMeters;
        var stops = new List<ElevatorDeckStop>(plan.Decks.Count);
        for (int i = 0; i < plan.Decks.Count; i++)
        {
            StationDeck deck = plan.Decks[i];
            var roomIds = new List<int>(deck.RoomIds.Count);
            var roomCodes = new List<string>(deck.RoomIds.Count);
            var roomLabels = new List<string>(5);
            int elevatorRoom = -1;
            for (int r = 0; r < deck.RoomIds.Count; r++)
            {
                int roomId = deck.RoomIds[r];
                if (roomId < 0 || roomId >= plan.Rooms.Count)
                {
                    continue;
                }

                StationRoom room = plan.Rooms[roomId];
                roomIds.Add(roomId);
                roomCodes.Add(room.Code);
                if (roomLabels.Count < 5)
                {
                    roomLabels.Add($"{room.Code} · {room.Name}");
                }

                // Лифтовой холл палубы — первый обычный TransitHub; иначе первая обычная комната.
                if (!room.IsSecret && elevatorRoom < 0 && room.Kind == MegaRoomKind.TransitHub)
                {
                    elevatorRoom = room.Id;
                }
            }

            if (elevatorRoom < 0)
            {
                for (int r = 0; r < roomIds.Count; r++)
                {
                    StationRoom room = plan.Rooms[roomIds[r]];
                    if (!room.IsSecret)
                    {
                        elevatorRoom = room.Id;
                        break;
                    }
                }
            }

            ulong anchorValue = 0UL;
            string anchorKey = string.Empty;
            if (binding is not null)
            {
                anchorValue = binding.DeckAnchorId(deck.Index).Value;
                anchorKey = binding.DeckAnchors[deck.Index].StableKey;
            }

            stops.Add(new ElevatorDeckStop
            {
                DeckIndex = deck.Index,
                Code = deck.Code,
                Name = deck.Name,
                Theme = deck.Theme,
                ThemeLabel = ThemeLabel(deck.Theme),
                Description = deck.Description,
                FloorY = deck.Index * deckHeight,
                IsSecret = deck.IsSecret,
                IsPhysicalHubTier = deck.Index <= 1,
                RoomIds = roomIds,
                RoomCodes = roomCodes,
                RoomLabels = roomLabels,
                ElevatorRoomId = elevatorRoom,
                AnchorValue = anchorValue,
                AnchorStableKey = anchorKey,
            });
        }

        double hold = options.DoorHoldSeconds > 0.0 ? options.DoorHoldSeconds : 9.0;
        double doorSeconds = options.DoorSeconds > 0.0 ? options.DoorSeconds : 0.55;
        if (options.LowSpec)
        {
            // LowSpec: кабина едет чуть медленнее (меньше нагрузка на кадр) и двери не «стоят» долго.
            hold = Math.Min(hold, 6.0);
        }

        return new StationElevatorPlan
        {
            ShaftId = options.ShaftId,
            ShaftCode = ShaftCode(plan, options.ShaftId),
            Decks = stops,
            StartDeckIndex = Math.Clamp(options.StartDeckIndex, 0, stops.Count - 1),
            DeckHeightMeters = deckHeight,
            CarSpeedMetersPerSecond = options.CarSpeedMetersPerSecond > 0.0 ? options.CarSpeedMetersPerSecond : 2.6,
            CarAccelerationMetersPerSecondSquared = options.CarAccelerationMetersPerSecondSquared > 0.0
                ? options.CarAccelerationMetersPerSecondSquared
                : 2.2,
            DoorSeconds = doorSeconds,
            DoorHoldSeconds = hold,
        };
    }

    /// <summary>Русская подпись темы палубы.</summary>
    /// <param name="theme">Тема палубы.</param>
    public static string ThemeLabel(StationDeckTheme theme) => theme switch
    {
        StationDeckTheme.Ground => "ГЛАВНАЯ",
        StationDeckTheme.Commercial => "ТОРГОВАЯ",
        StationDeckTheme.Residential => "ЖИЛАЯ",
        StationDeckTheme.Industrial => "ПРОМЫШЛЕННАЯ",
        StationDeckTheme.Engineering => "ИНЖЕНЕРНАЯ",
        StationDeckTheme.Command => "КОМАНДНАЯ",
        StationDeckTheme.Medical => "МЕДИЦИНСКАЯ",
        StationDeckTheme.Leisure => "ДОСУГ",
        StationDeckTheme.Sacred => "КУЛЬТОВАЯ",
        StationDeckTheme.Science => "НАУЧНАЯ",
        StationDeckTheme.Cargo => "ГРУЗОВАЯ",
        StationDeckTheme.Hydroponics => "ГИДРОПОНИКА",
        StationDeckTheme.Security => "ОХРАНА",
        _ => "ТЕХНИЧЕСКАЯ",
    };

    /// <summary>Детерминированный код шахты из регистрационного кода станции.</summary>
    private static string ShaftCode(MegaStationPlan plan, string shaftId)
    {
        string registry = string.IsNullOrWhiteSpace(plan.RegistryCode) ? "ST" : plan.RegistryCode;
        string suffix = string.IsNullOrWhiteSpace(shaftId) ? "M" : shaftId.ToUpperInvariant();
        return $"ЛИФТ {registry}-{suffix}";
    }
}