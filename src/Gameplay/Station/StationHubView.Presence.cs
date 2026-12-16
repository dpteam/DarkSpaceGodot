using System.Collections.Generic;
using DarkSpace.Core.Emotes;
using DarkSpace.Core.PlayerEditor;
using DarkSpace.Core.Station;
using DarkSpace.Gameplay.Visuals;
using DarkSpace.UI.Menus;
using Godot;

namespace DarkSpace.Gameplay.Station;

// Кооп-присутствие в хабе станции: приём и отображение удалённых игроков («колобки» с никами,
// интерполяция, походка, эмоции) и отдача локальной позы/эмоции для сетевого транспорта.
public partial class StationHubView
{
    private sealed class RemotePlayerAvatar
    {
        public CrewRig Rig = null!;
        public Label3D NameLabel = null!;
    }

    private readonly HubPresenceRoster _remotePresence = new();
    private readonly Dictionary<int, RemotePlayerAvatar> _remotePlayerNodes = new();
    private Node3D? _remotePlayersRoot;

    /// <summary>
    /// Позиция локального игрока в координатах хаба станции (метры; <c>y = 0</c> — пол).
    /// Отправляется в сетевой транспорт как <c>x, y, z</c> для <see cref="UpsertRemotePlayer"/>.
    /// </summary>
    public Vector3 LocalPlayerPosition => _player != null ? _player.Position : Vector3.Zero;

    /// <summary>
    /// Рыскание модели локального игрока в радианах (совпадает с <c>Rotation.Y</c> рига и
    /// конвенцией <see cref="UpsertRemotePlayer"/>).
    /// </summary>
    public float LocalPlayerYaw => _playerFacingYaw;

    /// <summary>
    /// Идентификатор текущей эмоции локального игрока из <c>EmoteCatalog</c> (например, <c>wave</c>)
    /// или пустая строка, если эмоция не проигрывается. Готово для отправки как <c>anim</c>.
    /// </summary>
    public string LocalEmoteId => _activeEmoteId;

    /// <summary>Сколько удалённых игроков сейчас отображается в хабе.</summary>
    public int RemotePlayerCount => _remotePlayerNodes.Count;

    /// <summary>
    /// Текущая внешность локального игрока (<see cref="PlayerProfileStore.Current"/>) — готова
    /// для будущей передачи в <c>hub_presence</c> (JSON <see cref="PilotAppearance.ToJson"/>) и
    /// применения к ригам удалённых игроков через <see cref="PilotRigAppearance"/>.
    /// </summary>
    public PilotAppearance LocalPlayerAppearance => PlayerProfileStore.Current;

    private void BuildRemotePlayers()
    {
        if (_actors == null || _remotePlayersRoot != null)
        {
            return;
        }

        _remotePlayersRoot = new Node3D { Name = "RemotePlayers" };
        _actors.AddChild(_remotePlayersRoot);
    }

    /// <summary>
    /// Добавляет или обновляет удалённого игрока в хабе. Принимает те же координаты, что отдаёт
    /// <see cref="LocalPlayerPosition"/> / <see cref="LocalPlayerYaw"/> / <see cref="LocalEmoteId"/>.
    /// Новый игрок появляется сразу в целевой точке; последующие обновления сглаживаются, а скачок
    /// больше 3 м трактуется как телепорт. Вызовы вне активной прогулки игнорируются.
    /// </summary>
    /// <param name="playerId">Идентификатор игрока в сессии (по нему выбирается окрас и обновляется запись).</param>
    /// <param name="name">Ник для <see cref="Label3D"/> над головой; пустой заменяется на «ПИЛОТ &lt;id&gt;».</param>
    /// <param name="x">Координата X внутри станции, метры.</param>
    /// <param name="y">Высота над полом, метры.</param>
    /// <param name="z">Координата Z внутри станции, метры.</param>
    /// <param name="yaw">Рыскание модели в радианах.</param>
    /// <param name="anim">Идентификатор эмоции из <c>EmoteCatalog</c> или <see langword="null"/>/пусто.</param>
    public void UpsertRemotePlayer(int playerId, string name, float x, float y, float z, float yaw, string? anim = null)
    {
        if (!IsPlaying || _phase != HubPhase.Roam || _actors == null)
        {
            return;
        }

        BuildRemotePlayers();
        if (_remotePlayersRoot == null)
        {
            return;
        }

        var sample = new HubPresenceSample(playerId, name, x, y, z, yaw, anim);
        if (!_remotePresence.Upsert(sample, out HubPresenceAvatar? state) || state == null)
        {
            return;
        }

        if (!_remotePlayerNodes.TryGetValue(playerId, out RemotePlayerAvatar? nodes))
        {
            int slot = HubPresenceRoster.ColorSlot(playerId);
            CrewRig rig = BuildCrewRig(slot, $"RemotePlayer{playerId}", _remotePlayersRoot);
            var label = new Label3D
            {
                Name = "NameTag",
                Text = state.Name,
                FontSize = 36,
                PixelSize = 0.0032f,
                Modulate = CrewLooks[slot].SuitLight,
                OutlineSize = 8,
                OutlineModulate = new Color(0.02f, 0.03f, 0.06f, 0.95f),
                Shaded = false,
                DoubleSided = true,
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Width = 0.0f,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                Position = new Vector3(0.0f, 1.52f, 0.0f),
            };
            rig.Root.AddChild(label);
            rig.Root.Position = new Vector3(state.X, state.Y, state.Z);
            rig.Root.Rotation = new Vector3(0.0f, state.Yaw, 0.0f);
            nodes = new RemotePlayerAvatar { Rig = rig, NameLabel = label };
            _remotePlayerNodes.Add(playerId, nodes);
        }
        else if (nodes.NameLabel.Text != state.Name)
        {
            nodes.NameLabel.Text = state.Name;
        }
    }

    /// <summary>Удаляет удалённого игрока из хаба (выход из комнаты/игры).</summary>
    /// <param name="playerId">Идентификатор игрока.</param>
    public void RemoveRemotePlayer(int playerId)
    {
        _remotePresence.Remove(playerId);
        if (!_remotePlayerNodes.Remove(playerId, out RemotePlayerAvatar? nodes))
        {
            return;
        }

        if (GodotObject.IsInstanceValid(nodes.Rig.Root))
        {
            Node parent = nodes.Rig.Root.GetParent();
            parent?.RemoveChild(nodes.Rig.Root);
            nodes.Rig.Root.QueueFree();
        }
    }

    /// <summary>Убирает всех удалённых игроков (при закрытии/перезапуске хаба).</summary>
    public void ClearRemotePlayers()
    {
        _remotePresence.Clear();
        foreach (KeyValuePair<int, RemotePlayerAvatar> pair in _remotePlayerNodes)
        {
            if (GodotObject.IsInstanceValid(pair.Value.Rig.Root))
            {
                Node? parent = pair.Value.Rig.Root.GetParent();
                parent?.RemoveChild(pair.Value.Rig.Root);
                pair.Value.Rig.Root.QueueFree();
            }
        }

        _remotePlayerNodes.Clear();
    }

    private void UpdateRemotePlayers(float dt)
    {
        if (_remotePlayerNodes.Count == 0)
        {
            return;
        }

        _remotePresence.Advance(dt);
        foreach (KeyValuePair<int, RemotePlayerAvatar> pair in _remotePlayerNodes)
        {
            if (!_remotePresence.TryGet(pair.Key, out HubPresenceAvatar? state) || state == null
                || !GodotObject.IsInstanceValid(pair.Value.Rig.Root))
            {
                continue;
            }

            RemotePlayerAvatar nodes = pair.Value;
            Vector3 position = new(state.X, state.Y, state.Z);
            float phaseOffset = (pair.Key & 7) * 0.37f;
            PoseRig(nodes.Rig, position, state.Yaw, _elapsed + phaseOffset, state.WalkPhase, state.MoveBlend, true, 0.0f);

            if (state.AnimId.Length > 0)
            {
                EmoteDefinition? emote = EmoteCatalog.FindById(state.AnimId);
                if (emote != null && state.AnimDuration > 0.0f)
                {
                    float u = Mathf.Clamp(state.AnimElapsed / state.AnimDuration, 0.0f, 1.0f);
                    float weight = Mathf.Min(1.0f, u * 6.0f) * Mathf.Min(1.0f, (1.0f - u) * 4.0f);
                    ApplyEmotePoseCore(nodes.Rig, emote, state.AnimElapsed, weight);
                }
            }

            if (nodes.NameLabel.Text != state.Name)
            {
                nodes.NameLabel.Text = state.Name;
            }
        }
    }
}
