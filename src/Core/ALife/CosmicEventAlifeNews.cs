using System;
using System.Globalization;
using System.Text;
using DarkSpace.Core.CosmicEvents;

namespace DarkSpace.Core.ALife;

/// <summary>
/// Чистые правила перевода космического события в объявление и новость A-Life: канал доставки,
/// «хопы», важность и текст с точным адресом, временем, наблюдаемостью и последствиями.
/// </summary>
/// <remarks>
/// Класс не хранит состояние и не обращается к часам/ГПСЧ/культуре: результат зависит только от
/// события, наблюдения и настроек. Это позволяет тестировать раскладку новостей без директора.
/// </remarks>
public static class CosmicEventAlifeNews
{
    private const int ImportanceBase = 150;
    private const int ImportancePerRarity = 150;
    private const int ImportancePerDanger = 25;

    /// <summary>
    /// Строит объявление без публикации: канал, хопы, важность и текст уже вычислены,
    /// <see cref="CosmicEventAlifeAnnouncement.NewsId"/> равен 0.
    /// </summary>
    /// <param name="instance">Событие.</param>
    /// <param name="observation">Наблюдение события.</param>
    /// <param name="sourceSystem">Система-источник.</param>
    /// <param name="destinationSystem">Основная система-получатель.</param>
    /// <param name="config">Настройки слоя.</param>
    /// <exception cref="ArgumentNullException">Если обязательные аргументы равны <see langword="null"/>.</exception>
    public static CosmicEventAlifeAnnouncement Compose(
        CosmicEventInstance instance,
        CosmicEventObservation observation,
        SystemKey sourceSystem,
        SystemKey destinationSystem,
        CosmicEventAlifeConfig config)
    {
        ArgumentNullException.ThrowIfNull(instance);
        ArgumentNullException.ThrowIfNull(observation);
        ArgumentNullException.ThrowIfNull(config);
        config.Validate();

        NewsDeliveryChannel channel = ChooseChannel(
            observation,
            config.RegionalHopLy,
            config.MaxHopDistance,
            out int hops);
        CosmicEventConsequence consequence = CosmicEventConsequence.Build(instance);
        return new CosmicEventAlifeAnnouncement
        {
            EventId = instance.Id,
            TypeId = instance.TypeId,
            Title = instance.Title,
            Kind = instance.Kind,
            Category = instance.Category,
            Rarity = instance.Rarity,
            Scale = instance.Scale,
            Address = instance.Address,
            StartSecond = instance.StartSecond,
            PeakSecond = instance.PeakSecond,
            EndSecond = instance.EndSecond,
            ObservedSecond = instance.StartSecond,
            Channels = observation.Channels,
            DistanceLy = observation.DistanceLy,
            LightDelaySeconds = observation.LightDelaySeconds,
            DangerLevel = instance.DangerLevel,
            Consequence = consequence,
            NewsText = BuildNewsText(instance, observation, config.MaxNewsTextLength),
            SourceSystem = sourceSystem,
            DestinationSystem = destinationSystem,
            DeliveryChannel = channel,
            HopDistance = hops,
            Importance = ComputeImportance(instance),
        };
    }

    /// <summary>
    /// Выбирает канал доставки: локальный для своей системы, региональный для неба/приборов,
    /// галактический для слухов.
    /// </summary>
    /// <param name="observation">Наблюдение.</param>
    /// <param name="hopLy">Световых лет на «хоп» (≥ 0.001).</param>
    /// <param name="maxHops">Максимум «хопов» (≥ 1).</param>
    /// <param name="hops">Итоговое число «хопов».</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="observation"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если параметры вне диапазона.</exception>
    public static NewsDeliveryChannel ChooseChannel(
        CosmicEventObservation observation,
        double hopLy,
        int maxHops,
        out int hops)
    {
        ArgumentNullException.ThrowIfNull(observation);
        if (!double.IsFinite(hopLy) || hopLy < 0.001)
        {
            throw new ArgumentOutOfRangeException(nameof(hopLy), hopLy, "Размер хопа вне диапазона.");
        }

        if (maxHops < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(maxHops), maxHops, "Максимум хопов должен быть ≥ 1.");
        }

        if (observation.DistanceLy <= CosmicEventAlifeConfig.LocalDistanceLy)
        {
            hops = 0;
            return NewsDeliveryChannel.Local;
        }

        double rawHops = Math.Ceiling(observation.DistanceLy / hopLy);
        hops = (int)Math.Clamp(rawHops, 1.0, maxHops);
        bool directChannel = observation.FromSky || observation.FromInstruments;
        return directChannel ? NewsDeliveryChannel.Regional : NewsDeliveryChannel.Galactic;
    }

    /// <summary>
    /// Важность новости 0..1000: базовая + редкость + опасность.
    /// </summary>
    /// <param name="instance">Событие.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="instance"/> равен <see langword="null"/>.</exception>
    public static int ComputeImportance(CosmicEventInstance instance)
    {
        ArgumentNullException.ThrowIfNull(instance);
        int value = ImportanceBase
            + ((int)instance.Rarity * ImportancePerRarity)
            + (instance.DangerLevel * ImportancePerDanger);
        return Math.Clamp(value, 0, 1000);
    }

    /// <summary>
    /// Стабильный код шаблона новости вида <c>cosmic-supernova</c>.
    /// </summary>
    /// <param name="typeId">Идентификатор типа события.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="typeId"/> равен <see langword="null"/>.</exception>
    public static string BuildCode(string typeId)
    {
        ArgumentNullException.ThrowIfNull(typeId);
        return "cosmic-" + typeId.Trim();
    }

    /// <summary>
    /// Текст новости: название, полный адрес, время события, каналы, задержка света, последствия
    /// и опасность. Обрезается по границе символа до <paramref name="maxLength"/> с многоточием.
    /// </summary>
    /// <param name="instance">Событие.</param>
    /// <param name="observation">Наблюдение.</param>
    /// <param name="maxLength">Максимальная длина текста (≥ 32).</param>
    /// <exception cref="ArgumentNullException">Если аргументы равны <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если длина вне диапазона.</exception>
    public static string BuildNewsText(
        CosmicEventInstance instance,
        CosmicEventObservation observation,
        int maxLength)
    {
        ArgumentNullException.ThrowIfNull(instance);
        ArgumentNullException.ThrowIfNull(observation);
        if (maxLength < 32)
        {
            throw new ArgumentOutOfRangeException(nameof(maxLength), maxLength, "Длина текста должна быть ≥ 32.");
        }

        var builder = new StringBuilder(256);
        builder.Append(instance.Title);
        builder.Append(" · ");
        builder.Append(observation.AddressText);
        builder.Append(" · ");
        builder.Append(CosmicEventText.FormatGameTime(instance.StartSecond));
        builder.Append(" · каналы: ");
        builder.Append(CosmicEventText.ObservabilityLabel(observation.Channels));
        builder.Append(" · задержка ");
        builder.Append(CosmicEventText.FormatDuration(observation.LightDelaySeconds));
        builder.Append(" · последствия: ");
        builder.Append(CosmicEventText.ConsequenceLabel(instance.Consequences));
        builder.Append(" · опасность ");
        builder.Append(instance.DangerLevel.ToString(CultureInfo.InvariantCulture));
        builder.Append("/5");
        return Truncate(builder.ToString(), maxLength);
    }

    private static string Truncate(string text, int maxLength)
    {
        if (text.Length <= maxLength)
        {
            return text;
        }

        int cut = Math.Max(0, maxLength - 1);
        return text.Substring(0, cut) + "…";
    }
}