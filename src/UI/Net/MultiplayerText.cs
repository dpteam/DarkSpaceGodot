using System;
using DarkSpace.Core.Network.Net;
using Godot;

namespace DarkSpace.UI.Net;

/// <summary>
/// Русские подписи и цвета сетевого UI: роли, режимы, причины разрыва, цвета игроков.
/// </summary>
public static class MultiplayerText
{
    /// <summary>Цвета слотов 1..4 (по PlayerId), различимые на PS1-палитре.</summary>
    private static readonly Color[] PlayerColors =
    {
        new(0.49f, 0.99f, 0.0f),
        new(0.0f, 0.9f, 0.9f),
        new(1.0f, 0.78f, 0.25f),
        new(0.78f, 0.55f, 1.0f),
    };

    /// <summary>Русская подпись роли по wire-строке.</summary>
    /// <param name="role">Строка <c>pilot</c>/<c>navigator</c>/<c>quartermaster</c>/<c>crew</c>.</param>
    public static string RoleLabel(string? role) => RoleLabel(ParseRole(role));

    /// <summary>Русская подпись роли.</summary>
    /// <param name="role">Роль сетевого слоя.</param>
    public static string RoleLabel(NetRole role) => role switch
    {
        NetRole.Pilot => "Пилот",
        NetRole.Navigator => "Штурман",
        NetRole.Quartermaster => "Квартирмейстер",
        _ => "Экипаж",
    };

    /// <summary>Короткая подпись роли для компактного HUD.</summary>
    /// <param name="role">Роль сетевого слоя.</param>
    public static string RoleShort(NetRole role) => role switch
    {
        NetRole.Pilot => "ПИЛ",
        NetRole.Navigator => "ШТУ",
        NetRole.Quartermaster => "КВА",
        _ => "ЭКП",
    };

    /// <summary>Разбирает wire-строку роли (при ошибке — <see cref="NetRole.Crew"/>).</summary>
    /// <param name="role">Строка роли.</param>
    public static NetRole ParseRole(string? role) => NetRoleParser.TryParse(role, out NetRole parsed) ? parsed : NetRole.Crew;

    /// <summary>Следующая роль в цикле Пилот → Штурман → Квартирмейстер → Экипаж → Пилот.</summary>
    /// <param name="role">Текущая роль.</param>
    public static NetRole NextRole(NetRole role) => role switch
    {
        NetRole.Pilot => NetRole.Navigator,
        NetRole.Navigator => NetRole.Quartermaster,
        NetRole.Quartermaster => NetRole.Crew,
        _ => NetRole.Pilot,
    };

    /// <summary>Цвет игрока по PlayerId (1..4).</summary>
    /// <param name="playerId">Идентификатор игрока.</param>
    public static Color PlayerColor(int playerId)
        => PlayerColors[Math.Clamp(playerId - 1, 0, PlayerColors.Length - 1)];

    /// <summary>Русская подпись режима сессии.</summary>
    /// <param name="mode">Режим сетевой сессии.</param>
    public static string ModeLabel(NetSessionMode mode) => mode switch
    {
        NetSessionMode.HostingRelay => "Хост (через мастер/relay)",
        NetSessionMode.HostingDirect => "Хост (прямое подключение)",
        NetSessionMode.Client => "Клиент",
        _ => "Сеть выключена",
    };

    /// <summary>Понятный русский текст причины разрыва.</summary>
    /// <param name="reason">Причина из Core/сети.</param>
    public static string DisconnectReason(string? reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            return "Соединение потеряно.";
        }

        if (reason.StartsWith("rejected:", StringComparison.Ordinal))
        {
            return reason["rejected:".Length..] switch
            {
                "full" => "Комната заполнена (максимум 4 игрока).",
                "version" => "Версия игры не совпадает с хостом.",
                "lobby_full" => "Игра уже началась — late join в этой версии запрещён.",
                "name" => "Хост отклонил имя пилота.",
                _ => "Хост отклонил подключение.",
            };
        }

        return reason switch
        {
            "host_closed" => "Хост закрыл комнату.",
            "timeout" => "Истекло время ожидания ответа хоста.",
            "local_close" => "Соединение закрыто локально.",
            "closed" => "Соединение закрыто.",
            _ => $"Соединение потеряно ({reason}).",
        };
    }
}
