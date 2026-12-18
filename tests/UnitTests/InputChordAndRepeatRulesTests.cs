using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using DarkSpace.Core.Input;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Аккорды Shift+клавиша: Godot матчит нажатие с лишним модификатором и к привязке без
/// модификатора, поэтому «обычные» действия на клавише с Shift-привязкой обязаны уступать аккорду.
/// </summary>
public sealed class KeyboardChordRulesTests
{
    [Fact]
    public void ShiftTab_YieldsPlainTabActions()
    {
        // Shift+Tab — «назад/слой мироздания». Всё, что висит на обычном Tab, уступает.
        Assert.True(KeyboardChordRules.IsShadowedByShift(InputAction.UiTabNext));
        Assert.True(KeyboardChordRules.IsShadowedByShift(InputAction.MapToggle));
        Assert.False(KeyboardChordRules.IsShadowedByShift(InputAction.UiTabPrev));
    }

    [Fact]
    public void OtherActions_AreNotShadowed()
    {
        foreach (InputAction action in new[]
                 {
                     InputAction.UiConfirm,
                     InputAction.UiBack,
                     InputAction.UiPause,
                     InputAction.Sprint,
                     InputAction.FlightThrustForward,
                     InputAction.FlightPitchUp,
                     InputAction.PaletteOpen,
                     InputAction.GuideToggle,
                 })
        {
            Assert.False(KeyboardChordRules.IsShadowedByShift(action), $"{action} не делит клавишу с Shift-привязкой");
        }
    }

    [Fact]
    public void EveryPlainBindingOnAShiftedKey_YieldsToTheChord()
    {
        // Инвариант, а не список: если появится новая Shift-привязка (например, Shift+E),
        // её «соседи» по клавише обязаны автоматически попасть в теневой набор.
        var shiftedCodes = new HashSet<int>();
        foreach (InputAction action in Enum.GetValues<InputAction>())
        {
            foreach (Binding binding in BindingTable.GetDeviceDefaults(InputDeviceKind.KeyboardMouse, action))
            {
                if (binding.Device == BindingDevice.Keyboard && binding.Shift)
                {
                    shiftedCodes.Add(binding.Code);
                }
            }
        }

        Assert.NotEmpty(shiftedCodes);

        int shadowedBindings = 0;
        foreach (InputAction action in Enum.GetValues<InputAction>())
        {
            foreach (Binding binding in BindingTable.GetDeviceDefaults(InputDeviceKind.KeyboardMouse, action))
            {
                if (binding.Device != BindingDevice.Keyboard || binding.Shift || !shiftedCodes.Contains(binding.Code))
                {
                    continue;
                }

                shadowedBindings++;
                Assert.True(
                    KeyboardChordRules.IsShadowedByShift(action),
                    $"{action}: обычная клавиша #{binding.Code} должна уступать Shift-аккорду");
            }
        }

        Assert.True(shadowedBindings >= 2);
    }

    [Fact]
    public void ShadowedSet_IsDeterministicAndOrdered()
    {
        IReadOnlyList<InputAction> first = KeyboardChordRules.ShadowedByShift;
        IReadOnlyList<InputAction> second = KeyboardChordRules.ShadowedByShift;

        Assert.Equal(first.Count, second.Count);
        for (int i = 0; i < first.Count; i++)
        {
            Assert.Equal(first[i], second[i]);
            Assert.True(KeyboardChordRules.IsShadowedByShift(first[i]));
        }
    }
}

/// <summary>
/// Автоповтор списков: набор действий в ядре должен покрывать всё, для чего панели реально
/// вызывают <c>Controls.RepeatPressed</c> — иначе удержание кнопки молча превращается в один шаг.
/// </summary>
public sealed class InputRepeatRulesTests
{
    [Fact]
    public void RepeatableSet_CoversNavigationAndPageKeys()
    {
        foreach (InputAction action in new[]
                 {
                     InputAction.UiUp,
                     InputAction.UiDown,
                     InputAction.UiLeft,
                     InputAction.UiRight,
                     InputAction.UiPageUp,
                     InputAction.UiPageDown,
                 })
        {
            Assert.True(InputRepeatRules.IsRepeatable(action), $"{action} должен повторяться при удержании");
        }

        foreach (InputAction action in new[]
                 {
                     InputAction.UiConfirm,
                     InputAction.UiBack,
                     InputAction.UiTabNext,
                     InputAction.UiTabPrev,
                     InputAction.FlightThrustForward,
                 })
        {
            Assert.False(InputRepeatRules.IsRepeatable(action), $"{action} не должен повторяться");
        }
    }

    [Fact]
    public void EveryRepeatPressedCallSite_UsesARepeatableAction()
    {
        // Регрессия: карта станции просила RepeatPressed(UiPageUp/Down) для LT/RT, но этих
        // действий не было в наборе — удержание триггера не листало список.
        var pattern = new Regex(@"RepeatPressed\(\s*InputAction\.(\w+)", RegexOptions.Compiled);
        string sourceRoot = Path.Combine(FindRepoRoot(), "src");
        var offenders = new List<string>();

        foreach (string file in Directory.EnumerateFiles(sourceRoot, "*.cs", SearchOption.AllDirectories))
        {
            string source = File.ReadAllText(file);
            foreach (Match match in pattern.Matches(source))
            {
                string name = match.Groups[1].Value;
                if (!Enum.TryParse(name, out InputAction action))
                {
                    offenders.Add($"{Path.GetFileName(file)}: неизвестное действие {name}");
                    continue;
                }

                if (!InputRepeatRules.IsRepeatable(action))
                {
                    offenders.Add($"{Path.GetFileName(file)}: {action} без автоповтора");
                }
            }
        }

        Assert.Empty(offenders);
    }

    private static string FindRepoRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "DarkSpace.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Не найден корень репозитория (DarkSpace.sln).");
    }
}