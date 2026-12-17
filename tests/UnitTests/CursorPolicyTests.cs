using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Правила формы указателя: «рука» только на доступных кликабельных элементах, стрелка на
/// disabled и на фоне, родная форма (I-beam) в текстовых полях, сброс при занятом указателе.
/// </summary>
public sealed class CursorPolicyTests
{
    [Fact]
    public void EmptyArea_IsArrow()
    {
        Assert.Equal(CursorIntent.Arrow, CursorPolicy.Resolve(CursorContext.None));
    }

    [Fact]
    public void ClickableButton_IsHand()
    {
        var context = new CursorContext(HasTarget: true, Clickable: true, Disabled: false, TextInput: false, PointerBlocked: false);

        Assert.Equal(CursorIntent.Hand, CursorPolicy.Resolve(context));
        Assert.True(CursorPolicy.WantsHand(context));
    }

    [Fact]
    public void DisabledButton_IsArrow()
    {
        var context = new CursorContext(HasTarget: true, Clickable: true, Disabled: true, TextInput: false, PointerBlocked: false);

        Assert.Equal(CursorIntent.Arrow, CursorPolicy.Resolve(context));
        Assert.False(CursorPolicy.WantsHand(context));
    }

    [Fact]
    public void NonClickableBackground_IsArrow()
    {
        var context = new CursorContext(HasTarget: true, Clickable: false, Disabled: false, TextInput: false, PointerBlocked: false);

        Assert.Equal(CursorIntent.Arrow, CursorPolicy.Resolve(context));
    }

    [Fact]
    public void TextInput_KeepsNativeShape()
    {
        var context = new CursorContext(HasTarget: true, Clickable: false, Disabled: false, TextInput: true, PointerBlocked: false);

        Assert.Equal(CursorIntent.Native, CursorPolicy.Resolve(context));
        Assert.True(CursorPolicy.KeepsNativeShape(context));
        Assert.False(CursorPolicy.WantsHand(context));
    }

    [Fact]
    public void ClickableTextInput_StillKeepsNativeShape()
    {
        // Клик в текстовое поле что-то делает, но «рука» там сбивает каретку и I-beam.
        var context = new CursorContext(HasTarget: true, Clickable: true, Disabled: false, TextInput: true, PointerBlocked: false);

        Assert.Equal(CursorIntent.Native, CursorPolicy.Resolve(context));
    }

    [Fact]
    public void CapturedPointer_ResetsHandToArrow()
    {
        // Полёт с захваченной мышью: под курсором осталась кнопка закрытой панели.
        var context = new CursorContext(HasTarget: true, Clickable: true, Disabled: false, TextInput: false, PointerBlocked: true);

        Assert.Equal(CursorIntent.Arrow, CursorPolicy.Resolve(context));
    }

    [Fact]
    public void CapturedPointer_WithoutTarget_IsArrow()
    {
        var context = new CursorContext(HasTarget: false, Clickable: false, Disabled: false, TextInput: false, PointerBlocked: true);

        Assert.Equal(CursorIntent.Arrow, CursorPolicy.Resolve(context));
    }

    [Fact]
    public void BlockedPointer_WinsOverTextInput()
    {
        var context = new CursorContext(HasTarget: true, Clickable: true, Disabled: false, TextInput: true, PointerBlocked: true);

        Assert.Equal(CursorIntent.Arrow, CursorPolicy.Resolve(context));
    }

    [Fact]
    public void DisabledAndBlocked_IsArrow()
    {
        var context = new CursorContext(HasTarget: true, Clickable: true, Disabled: true, TextInput: false, PointerBlocked: true);

        Assert.Equal(CursorIntent.Arrow, CursorPolicy.Resolve(context));
    }

    [Fact]
    public void HoverOverrideOnCustomRow_IsHand()
    {
        // Кастомные панели и 3D-хаб сообщают «под курсором строка» сами:
        // для политики это обычная доступная кликабельная цель.
        var context = new CursorContext(HasTarget: true, Clickable: true, Disabled: false, TextInput: false, PointerBlocked: false);

        Assert.True(CursorPolicy.WantsHand(context));
    }

    [Fact]
    public void Resolve_IsStableForSameContext()
    {
        var context = new CursorContext(HasTarget: true, Clickable: true, Disabled: false, TextInput: false, PointerBlocked: false);

        Assert.Equal(CursorPolicy.Resolve(context), CursorPolicy.Resolve(context));
    }
}