using System;
using System.Collections.Generic;
using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты чистой политики HUD-оверлеев: модальная панель скрывает чат/сетевой бейдж/ведение/тосты,
/// а развёрнутый чат затеняет фон, но не скрывает сам себя; при закрытии всё возвращается.
/// </summary>
public sealed class HudOverlayPolicyTests
{
    [Fact]
    public void EmptyStack_AllowsAmbientHudAndCrewChrome()
    {
        var stack = new OverlayStackModel();

        Assert.False(stack.HasModal);
        Assert.False(stack.BlocksBackgroundHud);
        Assert.True(HudOverlayPolicy.AmbientHudVisible(stack));
        Assert.True(HudOverlayPolicy.AchievementToastVisible(stack));
        Assert.True(HudOverlayPolicy.CrewChromeVisible(stack));
        Assert.True(HudOverlayPolicy.FlightMarkersVisible(stack));
        Assert.Null(stack.Top);
    }

    [Theory]
    [InlineData(HudOverlayKind.Guide)]
    [InlineData(HudOverlayKind.Settings)]
    [InlineData(HudOverlayKind.Achievements)]
    [InlineData(HudOverlayKind.Wanted)]
    [InlineData(HudOverlayKind.SaveSlots)]
    [InlineData(HudOverlayKind.PauseMenu)]
    [InlineData(HudOverlayKind.UniverseMap)]
    [InlineData(HudOverlayKind.RunSummary)]
    [InlineData(HudOverlayKind.PhotoMode)]
    [InlineData(HudOverlayKind.DockedHub)]
    [InlineData(HudOverlayKind.ShipInterior)]
    [InlineData(HudOverlayKind.Dialogue)]
    [InlineData(HudOverlayKind.DisconnectModal)]
    public void ModalPanel_BlocksAmbientHudAndCrewChrome(HudOverlayKind kind)
    {
        var stack = new OverlayStackModel();
        stack.Push(kind);

        Assert.True(HudOverlayPolicy.IsModal(kind));
        Assert.True(stack.HasModal);
        Assert.True(stack.BlocksBackgroundHud);
        Assert.False(HudOverlayPolicy.AmbientHudVisible(stack));
        Assert.False(HudOverlayPolicy.AchievementToastVisible(stack));
        Assert.False(HudOverlayPolicy.CrewChromeVisible(stack));
        Assert.False(HudOverlayPolicy.FlightMarkersVisible(stack));
    }

    [Fact]
    public void ExpandedChat_BlocksOtherAmbientHudButKeepsOwnPanelVisible()
    {
        var stack = new OverlayStackModel();
        stack.Push(HudOverlayKind.Chat);

        Assert.False(HudOverlayPolicy.IsModal(HudOverlayKind.Chat));
        Assert.False(stack.HasModal);
        Assert.True(stack.BlocksBackgroundHud);
        Assert.False(HudOverlayPolicy.AmbientHudVisible(stack));
        Assert.False(HudOverlayPolicy.AchievementToastVisible(stack));
        // Развёрнутый чат — это и есть панель экипажа; его собственный оверлей не прячем.
        Assert.True(HudOverlayPolicy.CrewChromeVisible(stack));
    }

    [Fact]
    public void ClosingPanel_RestoresAmbientHudWithoutLosingChatState()
    {
        var stack = new OverlayStackModel();
        stack.Push(HudOverlayKind.Chat);
        stack.Push(HudOverlayKind.Guide);

        Assert.False(HudOverlayPolicy.CrewChromeVisible(stack));
        Assert.False(HudOverlayPolicy.AmbientHudVisible(stack));

        Assert.True(stack.Remove(HudOverlayKind.Guide));

        Assert.False(stack.HasModal);
        Assert.True(HudOverlayPolicy.CrewChromeVisible(stack));
        Assert.False(HudOverlayPolicy.AmbientHudVisible(stack));
        Assert.True(stack.IsOpen(HudOverlayKind.Chat));

        Assert.True(stack.Remove(HudOverlayKind.Chat));
        Assert.True(HudOverlayPolicy.AmbientHudVisible(stack));
    }

    [Fact]
    public void SetOpen_SortsByPriorityAndDropsDuplicates()
    {
        var stack = new OverlayStackModel();
        stack.SetOpen(new[]
        {
            HudOverlayKind.PauseMenu,
            HudOverlayKind.Guide,
            HudOverlayKind.Market,
            HudOverlayKind.Guide,
            HudOverlayKind.Chat,
        });

        Assert.Equal(4, stack.Count);
        Assert.Equal(HudOverlayKind.Chat, stack.Open[0]);
        Assert.Equal(HudOverlayKind.Market, stack.Open[1]);
        Assert.Equal(HudOverlayKind.PauseMenu, stack.Open[2]);
        Assert.Equal(HudOverlayKind.Guide, stack.Top);
    }

    [Fact]
    public void SetOpen_EmptyListClearsStack()
    {
        var stack = new OverlayStackModel();
        stack.Push(HudOverlayKind.Guide);

        stack.SetOpen(Array.Empty<HudOverlayKind>());

        Assert.Equal(0, stack.Count);
        Assert.True(HudOverlayPolicy.AmbientHudVisible(stack));
    }

    [Fact]
    public void Push_ReordersExistingKindAndDoesNotDuplicate()
    {
        var stack = new OverlayStackModel();
        stack.Push(HudOverlayKind.Guide);
        stack.Push(HudOverlayKind.PauseMenu);
        stack.Push(HudOverlayKind.Guide);

        Assert.Equal(2, stack.Count);
        Assert.Equal(HudOverlayKind.PauseMenu, stack.Open[0]);
        Assert.Equal(HudOverlayKind.Guide, stack.Top);
    }

    [Fact]
    public void DisconnectModal_OutranksGuideAndPause()
    {
        var stack = new OverlayStackModel();
        stack.Push(HudOverlayKind.PauseMenu);
        stack.Push(HudOverlayKind.Guide);
        stack.Push(HudOverlayKind.DisconnectModal);

        Assert.Equal(HudOverlayKind.DisconnectModal, stack.Top);
        Assert.True(HudOverlayPolicy.DrawPriority(HudOverlayKind.DisconnectModal)
            > HudOverlayPolicy.DrawPriority(HudOverlayKind.Guide));
        Assert.True(stack.Remove(HudOverlayKind.DisconnectModal));
        Assert.Equal(HudOverlayKind.Guide, stack.Top);
    }

    [Fact]
    public void Remove_UnknownKindIsNoOp()
    {
        var stack = new OverlayStackModel();
        stack.Push(HudOverlayKind.Guide);

        Assert.False(stack.Remove(HudOverlayKind.Chat));
        Assert.Equal(1, stack.Count);
    }

    [Fact]
    public void PauseWithGuide_KeepsGuideOnTopAndAmbientHudHidden()
    {
        // Путеводитель, открытый из паузы, — верхний слой: обе панели модальные, поэтому
        // подсказки/чат/тосты скрыты и после закрытия путеводителя (пауза ещё открыта).
        var stack = new OverlayStackModel();
        stack.SetOpen(new[] { HudOverlayKind.PauseMenu, HudOverlayKind.Guide });

        Assert.True(HudOverlayPolicy.IsModal(HudOverlayKind.PauseMenu));
        Assert.True(HudOverlayPolicy.IsModal(HudOverlayKind.Guide));
        Assert.Equal(HudOverlayKind.Guide, stack.Top);
        Assert.False(HudOverlayPolicy.AmbientHudVisible(stack));
        Assert.False(HudOverlayPolicy.CrewChromeVisible(stack));

        stack.Remove(HudOverlayKind.Guide);

        Assert.Equal(HudOverlayKind.PauseMenu, stack.Top);
        Assert.False(HudOverlayPolicy.AmbientHudVisible(stack));

        stack.Clear();

        Assert.True(HudOverlayPolicy.AmbientHudVisible(stack));
        Assert.True(HudOverlayPolicy.CrewChromeVisible(stack));
    }

    [Fact]
    public void AmbientKinds_AreNotClassifiedAsModal()
    {
        var ambient = new[]
        {
            HudOverlayKind.Guidance,
            HudOverlayKind.Chat,
            HudOverlayKind.NetworkBadge,
            HudOverlayKind.PingMarkers,
            HudOverlayKind.CuriosityMarkers,
            HudOverlayKind.AchievementToast,
        };

        foreach (HudOverlayKind kind in ambient)
        {
            Assert.True(HudOverlayPolicy.IsAmbient(kind), kind.ToString());
            Assert.False(HudOverlayPolicy.IsModal(kind), kind.ToString());
        }
    }

    [Fact]
    public void DialogueModal_HidesHubAmbientHud_UntilClosed()
    {
        // Диалог NPC в хабе — такая же модалка, как путеводитель: шапка/подсказки/карточки
        // скрыты, а после закрытия возвращаются без сброса остальных слоёв.
        var stack = new OverlayStackModel();
        Assert.True(stack.Push(HudOverlayKind.Dialogue));
        Assert.True(HudOverlayPolicy.IsModal(HudOverlayKind.Dialogue));
        Assert.False(HudOverlayPolicy.AmbientHudVisible(stack));
        Assert.False(HudOverlayPolicy.FlightMarkersVisible(stack));

        Assert.True(stack.Remove(HudOverlayKind.Dialogue));
        Assert.True(HudOverlayPolicy.AmbientHudVisible(stack));
        Assert.Equal(0, stack.Count);
    }

    [Fact]
    public void SetOpen_NullThrows()
    {
        var stack = new OverlayStackModel();

        Assert.Throws<ArgumentNullException>(() => stack.SetOpen(null!));
    }
}