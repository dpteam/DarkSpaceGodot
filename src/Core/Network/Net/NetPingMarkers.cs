using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Simulation;

namespace DarkSpace.Core.Network.Net;

/// <summary>Типы быстрых пингов экипажа («язык без микрофона»).</summary>
public enum PingMarkerKind
{
    /// <summary>«Сюда» — фиксированная точка позиции корабля в момент пинга.</summary>
    Here = 0,

    /// <summary>«Цель» — текущая выбранная цель корабля (тело или станция).</summary>
    Target = 1,

    /// <summary>«Опасность» — предупреждение экипажу.</summary>
    Danger = 2,

    /// <summary>«Нужна помощь» — срочный вызов экипажа.</summary>
    Help = 3,

    /// <summary>«Спасибо» — благодарность экипажу.</summary>
    Thanks = 4,

    /// <summary>«Есть» — подтверждение приёма команды.</summary>
    Ack = 5,
}

/// <summary>Описание одного типа пинга для колеса, маркера и подсказок.</summary>
/// <param name="Kind">Тип пинга.</param>
/// <param name="WireName">Сетевое имя (поле <c>kind</c> в JSON).</param>
/// <param name="Title">Короткое название для маркера/баннера (русский).</param>
/// <param name="ShortLabel">Подпись в секторе колеса (заглавными, до 10 символов).</param>
/// <param name="Description">Пояснение для центра колеса (русский).</param>
/// <param name="Rgb">Цвет сектора/маркера в формате 0xRRGGBB.</param>
public sealed record PingMarkerDefinition(
    PingMarkerKind Kind,
    string WireName,
    string Title,
    string ShortLabel,
    string Description,
    uint Rgb);

/// <summary>Каталог из шести быстрых пингов экипажа без зависимости от Godot и культуры.</summary>
public static class PingMarkerCatalog
{
    /// <summary>Количество типов пингов (секторов колеса).</summary>
    public const int Count = 6;

    /// <summary>Все определения по порядку секторов колеса (0 — верх, далее по часовой стрелке).</summary>
    public static readonly IReadOnlyList<PingMarkerDefinition> Items = new[]
    {
        new PingMarkerDefinition(
            PingMarkerKind.Here,
            "here",
            "Сюда",
            "СЮДА",
            "Соберитесь здесь — отметьте точку",
            0x35D6E8),
        new PingMarkerDefinition(
            PingMarkerKind.Target,
            "target",
            "Цель",
            "ЦЕЛЬ",
            "Текущая выбранная цель корабля",
            0xFFD23F),
        new PingMarkerDefinition(
            PingMarkerKind.Danger,
            "danger",
            "Опасность",
            "ОПАСНОСТЬ",
            "Угроза или помеха в этой точке",
            0xFF4D3D),
        new PingMarkerDefinition(
            PingMarkerKind.Help,
            "help",
            "Нужна помощь",
            "ПОМОЩЬ",
            "Срочно нужна поддержка экипажа",
            0xFF8A2A),
        new PingMarkerDefinition(
            PingMarkerKind.Thanks,
            "thanks",
            "Спасибо",
            "СПАСИБО",
            "Благодарность экипажу за работу",
            0x7BE05A),
        new PingMarkerDefinition(
            PingMarkerKind.Ack,
            "ack",
            "Есть",
            "ЕСТЬ",
            "Принято, подтверждаю приказ",
            0xB58CFF),
    };

    /// <summary>Возвращает определение по индексу сектора или <see langword="null"/> вне диапазона.</summary>
    /// <param name="index">Индекс сектора (0..5).</param>
    public static PingMarkerDefinition? Get(int index) =>
        index >= 0 && index < Items.Count ? Items[index] : null;

    /// <summary>Нормализует индекс сектора в диапазон 0..<see cref="Count"/>−1 (с зацикливанием).</summary>
    /// <param name="index">Произвольный индекс.</param>
    public static int NormalizeIndex(int index)
    {
        int wrapped = index % Count;
        return wrapped < 0 ? wrapped + Count : wrapped;
    }

    /// <summary>Индекс сектора для типа пинга (0..5).</summary>
    /// <param name="kind">Тип пинга.</param>
    public static int IndexOf(PingMarkerKind kind)
    {
        for (int i = 0; i < Items.Count; i++)
        {
            if (Items[i].Kind == kind)
            {
                return i;
            }
        }

        return 0;
    }

    /// <summary>Возвращает сетевое имя типа пинга (<c>here</c>, <c>target</c>, …).</summary>
    /// <param name="kind">Тип пинга.</param>
    public static string ToWire(PingMarkerKind kind) => Items[IndexOf(kind)].WireName;

    /// <summary>Строго разбирает сетевое имя пинга (без учёта регистра, с обрезкой пробелов).</summary>
    /// <param name="wire">Строковое имя поля <c>kind</c>.</param>
    /// <param name="kind">Разобранный тип.</param>
    /// <returns><see langword="true"/>, если тип известен.</returns>
    public static bool TryParseWire(string? wire, out PingMarkerKind kind)
    {
        kind = default;
        if (string.IsNullOrWhiteSpace(wire))
        {
            return false;
        }

        string trimmed = wire.Trim();
        for (int i = 0; i < Items.Count; i++)
        {
            if (string.Equals(Items[i].WireName, trimmed, StringComparison.OrdinalIgnoreCase))
            {
                kind = Items[i].Kind;
                return true;
            }
        }

        return false;
    }
}

/// <summary>Лимиты и чистые правила пинг-маркеров (общие для хоста, клиента и UI).</summary>
public static class PingMarkerRules
{
    /// <summary>Минимальный интервал между пингами одного игрока, секунды модельного времени.</summary>
    public const double CooldownSeconds = 0.5;

    /// <summary>Время жизни маркера на экране, секунды.</summary>
    public const double LifetimeSeconds = 5.0;

    /// <summary>Длительность плавного появления маркера, секунды.</summary>
    public const double FadeInSeconds = 0.15;

    /// <summary>Длительность плавного затухания в конце жизни, секунды.</summary>
    public const double FadeOutSeconds = 0.8;

    /// <summary>Индекс станции в поле цели (совпадает с <see cref="WorldSimulation.StationTargetIndex"/>).</summary>
    public const int StationTargetIndex = WorldSimulation.StationTargetIndex;

    /// <summary>Максимально допустимый индекс тела-цели (защита от абсурдных значений).</summary>
    public const int MaxBodyIndex = 1024;

    /// <summary>Предел модуля координаты позиции пинга в AU.</summary>
    public const double MaxAbsPositionAu = 1_000_000.0;

    /// <summary>Проверяет, что координаты конечны и лежат в допустимых пределах.</summary>
    /// <param name="x">Координата X в AU.</param>
    /// <param name="y">Координата Y в AU.</param>
    /// <param name="z">Координата Z в AU.</param>
    public static bool IsValidPosition(double x, double y, double z) =>
        double.IsFinite(x) && double.IsFinite(y) && double.IsFinite(z)
        && Math.Abs(x) <= MaxAbsPositionAu
        && Math.Abs(y) <= MaxAbsPositionAu
        && Math.Abs(z) <= MaxAbsPositionAu;

    /// <summary>Проверяет конечность и предел позиции в AU.</summary>
    /// <param name="position">Позиция в AU.</param>
    public static bool IsValidPosition(Vector3D position) =>
        IsValidPosition(position.X, position.Y, position.Z);

    /// <summary>
    /// Нормализует индекс цели: станция (<c>-2</c>) и тела <c>0..MaxBodyIndex</c> сохраняются,
    /// остальное трактуется как «нет цели» (<c>-1</c>).
    /// </summary>
    /// <param name="index">Индекс из сообщения/снимка.</param>
    public static int NormalizeTargetIndex(int index) =>
        index == StationTargetIndex || (index >= 0 && index <= MaxBodyIndex) ? index : -1;

    /// <summary>
    /// Проверяет, прошёл ли кулдаун пингов по модельному времени.
    /// </summary>
    /// <param name="lastSentSimTime">Время последнего принятого пинга игрока (<c>-∞</c> — ещё не было).</param>
    /// <param name="currentSimTime">Текущее модельное время хоста, секунды.</param>
    public static bool IsCooldownElapsed(double lastSentSimTime, double currentSimTime)
    {
        if (!double.IsFinite(currentSimTime) || currentSimTime < 0.0)
        {
            return false;
        }

        if (double.IsNegativeInfinity(lastSentSimTime))
        {
            return true;
        }

        if (!double.IsFinite(lastSentSimTime))
        {
            return false;
        }

        return currentSimTime - lastSentSimTime >= CooldownSeconds - 1e-9;
    }

    /// <summary>Прозрачность маркера по возрасту: плавное появление и затухание к концу срока жизни.</summary>
    /// <param name="ageSeconds">Возраст маркера с момента получения, секунды.</param>
    /// <returns>Значение 0..1 (0 — скрыт/просрочен).</returns>
    public static double ComputeAlpha(double ageSeconds)
    {
        if (!double.IsFinite(ageSeconds) || ageSeconds < 0.0 || ageSeconds >= LifetimeSeconds)
        {
            return 0.0;
        }

        double fadeIn = FadeInSeconds > 0.0 ? Math.Clamp(ageSeconds / FadeInSeconds, 0.0, 1.0) : 1.0;
        double remaining = LifetimeSeconds - ageSeconds;
        double fadeOut = FadeOutSeconds > 0.0 ? Math.Clamp(remaining / FadeOutSeconds, 0.0, 1.0) : 1.0;
        return Math.Min(fadeIn, fadeOut);
    }
}

/// <summary>Активный пинг-маркер на локальном экране (чистые данные без Godot).</summary>
public sealed class ActivePingMarker
{
    /// <summary>Создаёт запись активного маркера.</summary>
    /// <param name="message">Проверенное сообщение пинга.</param>
    /// <param name="kind">Разобранный тип пинга.</param>
    /// <param name="addedAt">Локальное время получения, секунды.</param>
    /// <param name="expireAt">Локальное время затухания, секунды.</param>
    public ActivePingMarker(PingMarkerMessage message, PingMarkerKind kind, double addedAt, double expireAt)
    {
        Message = message;
        Kind = kind;
        AddedAt = addedAt;
        ExpireAt = expireAt;
    }

    /// <summary>Исходное сообщение пинга.</summary>
    public PingMarkerMessage Message { get; }

    /// <summary>Разобранный тип пинга.</summary>
    public PingMarkerKind Kind { get; }

    /// <summary>Локальное время добавления, секунды.</summary>
    public double AddedAt { get; }

    /// <summary>Локальное время истечения, секунды.</summary>
    public double ExpireAt { get; }

    /// <summary>Возраст маркера на момент <paramref name="nowSeconds"/>.</summary>
    /// <param name="nowSeconds">Текущее локальное время, секунды.</param>
    public double Age(double nowSeconds) => Math.Max(0.0, nowSeconds - AddedAt);

    /// <summary>Прозрачность маркера на момент <paramref name="nowSeconds"/> (0..1).</summary>
    /// <param name="nowSeconds">Текущее локальное время, секунды.</param>
    public double Alpha(double nowSeconds) => PingMarkerRules.ComputeAlpha(nowSeconds - AddedAt);
}

/// <summary>
/// Набор активных пинг-маркеров: хранит последний пинг каждого игрока (новый заменяет старый),
/// истекает через <see cref="PingMarkerRules.LifetimeSeconds"/> и отбрасывает неизвестные типы.
/// </summary>
public sealed class PingMarkerBoard
{
    private readonly List<ActivePingMarker> _markers = new();

    /// <summary>Максимум одновременно показываемых маркеров (по числу игроков комнаты).</summary>
    public const int MaxMarkers = NetDefaults.MaxPlayers;

    /// <summary>Активные маркеры в порядке добавления.</summary>
    public IReadOnlyList<ActivePingMarker> Markers => _markers;

    /// <summary>Текущее число активных маркеров.</summary>
    public int Count => _markers.Count;

    /// <summary>
    /// Добавляет пинг на локальном времени <paramref name="nowSeconds"/>. Неизвестный тип,
    /// некорректная позиция или неверный PlayerId игнорируются. Пинг того же игрока заменяет старый.
    /// </summary>
    /// <param name="message">Сообщение пинга.</param>
    /// <param name="nowSeconds">Текущее локальное время, секунды.</param>
    /// <returns><see langword="true"/>, если маркер принят.</returns>
    public bool Add(PingMarkerMessage message, double nowSeconds)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (!double.IsFinite(nowSeconds) || message.PlayerId <= 0)
        {
            return false;
        }

        if (!PingMarkerCatalog.TryParseWire(message.Kind, out PingMarkerKind kind))
        {
            return false;
        }

        if (!PingMarkerRules.IsValidPosition(message.X, message.Y, message.Z))
        {
            return false;
        }

        _markers.RemoveAll(marker => marker.Message.PlayerId == message.PlayerId);
        while (_markers.Count >= MaxMarkers)
        {
            int oldestIndex = 0;
            for (int i = 1; i < _markers.Count; i++)
            {
                if (_markers[i].AddedAt < _markers[oldestIndex].AddedAt)
                {
                    oldestIndex = i;
                }
            }

            _markers.RemoveAt(oldestIndex);
        }

        _markers.Add(new ActivePingMarker(message, kind, nowSeconds, nowSeconds + PingMarkerRules.LifetimeSeconds));
        return true;
    }

    /// <summary>Удаляет истёкшие маркеры на локальном времени <paramref name="nowSeconds"/>.</summary>
    /// <param name="nowSeconds">Текущее локальное время, секунды.</param>
    /// <returns><see langword="true"/>, если хотя бы один маркер удалён.</returns>
    public bool Tick(double nowSeconds)
    {
        if (!double.IsFinite(nowSeconds))
        {
            return false;
        }

        int removed = _markers.RemoveAll(marker => nowSeconds >= marker.ExpireAt);
        return removed > 0;
    }

    /// <summary>Удаляет маркер указанного игрока (например, при выходе из комнаты).</summary>
    /// <param name="playerId">PlayerId игрока.</param>
    public bool RemovePlayer(int playerId) => _markers.RemoveAll(marker => marker.Message.PlayerId == playerId) > 0;

    /// <summary>Очищает все маркеры.</summary>
    public void Clear() => _markers.Clear();
}
