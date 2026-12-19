using System;
using Godot;

namespace DarkSpace.UI.Gameplay.Minigames;

/// <summary>
/// Фабрика для подключения <see cref="ArcadePanel"/> из любой сцены/узла: создаёт панель,
/// при необходимости оборачивает её в собственный <see cref="CanvasLayer"/> и (в <see cref="Open"/>)
/// сразу открывает выбранную игру.
/// </summary>
/// <remarks>
/// Панель не зависит от хаба, экипажа, сети или снимка мира. Если переданный узел — это
/// <see cref="CanvasLayer"/>, панель добавляется прямо в него; иначе создаётся дочерний
/// <see cref="CanvasLayer"/> с указанным слоем. Возвращённую панель можно закрыть через
/// <see cref="ArcadePanel.Close"/> и удалить через <c>QueueFree()</c> по событию
/// <see cref="ArcadePanel.Closed"/>.
/// </remarks>
public static class ArcadePanelFactory
{
    /// <summary>Слой CanvasLayer по умолчанию (совпадает с UI-слоем панелей станционного хаба).</summary>
    public const int DefaultCanvasLayer = DarkSpace.Core.UI.HudLayerOrder.StationModal;

    /// <summary>
    /// Создаёт и добавляет панель-автомат к указанному узлу, не открывая её.
    /// </summary>
    /// <param name="host">Узел-владелец: <see cref="CanvasLayer"/> или любой <see cref="Node"/> в дереве сцены.</param>
    /// <param name="layer">Слой CanvasLayer, если хост не является CanvasLayer.</param>
    /// <param name="panelName">Имя узла панели.</param>
    /// <returns>Созданная панель (закрыта; откройте через <see cref="ArcadePanel.Open"/>).</returns>
    /// <exception cref="ArgumentNullException"><paramref name="host"/> равен <see langword="null"/>.</exception>
    public static ArcadePanel Attach(Node host, int layer = DefaultCanvasLayer, string panelName = "ArcadePanel")
    {
        ArgumentNullException.ThrowIfNull(host);
        var panel = new ArcadePanel
        {
            Name = string.IsNullOrWhiteSpace(panelName) ? "ArcadePanel" : panelName,
            ProcessMode = Node.ProcessModeEnum.Always,
        };

        if (host is CanvasLayer canvasLayer)
        {
            canvasLayer.AddChild(panel);
            return panel;
        }

        var layerNode = new CanvasLayer
        {
            Name = panel.Name + "Layer",
            Layer = layer,
        };
        host.AddChild(layerNode);
        layerNode.AddChild(panel);
        return panel;
    }

    /// <summary>
    /// Создаёт панель-автомат и сразу открывает её на выбранной игре.
    /// </summary>
    /// <param name="host">Узел-владелец (<see cref="CanvasLayer"/> или любой <see cref="Node"/>).</param>
    /// <param name="initialGame">Индекс начальной игры 0..2 (0 — змейка, 1 — дартс, 2 — очко 21).</param>
    /// <param name="seed">Корневой сид сессии; <see langword="null"/> — детерминированный сид по умолчанию.</param>
    /// <param name="layer">Слой CanvasLayer, если хост не является CanvasLayer.</param>
    /// <param name="panelName">Имя узла панели.</param>
    /// <returns>Открытая панель.</returns>
    public static ArcadePanel Open(
        Node host,
        int initialGame = 0,
        ulong? seed = null,
        int layer = DefaultCanvasLayer,
        string panelName = "ArcadePanel")
    {
        ArcadePanel panel = Attach(host, layer, panelName);
        panel.Open(initialGame, seed);
        return panel;
    }
}
