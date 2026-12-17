using System.Collections.Generic;
using DarkSpace.Core.Commands;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты разбора команд: кавычки, типы, диапазоны, ошибки и локализация.</summary>
public sealed class CommandParserTests
{
    [Fact]
    public void Parse_KnownCommandWithoutArguments()
    {
        CommandParseResult parse = CommandParser.Parse("/listSpecies");
        Assert.True(parse.IsCommand);
        Assert.True(parse.IsValid);
        Assert.Equal("listSpecies", parse.Key);
        Assert.Empty(parse.Arguments);
        Assert.Empty(parse.Errors);
    }

    [Fact]
    public void Parse_QuotedTextPreservesSpaces()
    {
        CommandParseResult parse = CommandParser.Parse("/rename star \"Солнце-2\"");
        Assert.True(parse.IsValid);
        Assert.Equal("star", parse.GetArgument("target")!.Normalized);
        Assert.Equal("Солнце-2", parse.GetArgument("name")!.Raw);
    }

    [Fact]
    public void Parse_UnterminatedQuoteReportsError()
    {
        CommandParseResult parse = CommandParser.Parse("/rename star \"Солнце");
        Assert.False(parse.IsValid);
        Assert.Equal(CommandDenialReason.InvalidArgument, parse.Errors[0].Reason);
        Assert.Contains("кавычка", parse.Error);
    }

    [Fact]
    public void Parse_UnknownCommandSuggestsClosestNames()
    {
        CommandParseResult parse = CommandParser.Parse("/flyt");
        Assert.True(parse.IsCommand);
        Assert.False(parse.IsValid);
        Assert.Equal(CommandDenialReason.UnknownCommand, parse.Errors[0].Reason);
        Assert.Contains(parse.Suggestions, suggestion => suggestion.Key == "flyto");
    }

    [Fact]
    public void Parse_IntegerRangeIsValidated()
    {
        CommandParseResult tooSmall = CommandParser.Parse("/day 0");
        CommandParseResult valid = CommandParser.Parse("/day 86400");
        Assert.False(tooSmall.IsValid);
        Assert.Equal(CommandDenialReason.ArgumentOutOfRange, tooSmall.Errors[0].Reason);
        Assert.True(valid.IsValid);
        Assert.True(valid.TryGetInteger("seconds", out long seconds));
        Assert.Equal(86400L, seconds);
    }

    [Fact]
    public void Parse_EnumAliasesAreLocalized()
    {
        CommandParseResult blackHole = CommandParser.Parse("/flyto чд");
        CommandParseResult warrior = CommandParser.Parse("/setArchetype воин");
        Assert.True(blackHole.IsValid);
        Assert.Equal("bh", blackHole.GetArgument("target")!.Normalized);
        Assert.True(warrior.IsValid);
        Assert.Equal("warrior", warrior.GetArgument("personality")!.Normalized);
    }

    [Fact]
    public void Parse_BooleanAliasesAreLocalized()
    {
        CommandParseResult on = CommandParser.Parse("/forceAdventure вкл");
        CommandParseResult off = CommandParser.Parse("/forceAdventure 0");
        Assert.True(on.IsValid);
        Assert.True(on.GetArgument("state")!.Boolean);
        Assert.Equal("on", on.GetArgument("state")!.Normalized);
        Assert.True(off.IsValid);
        Assert.False(off.GetArgument("state")!.Boolean);
        Assert.Equal("off", off.GetArgument("state")!.Normalized);
    }

    [Fact]
    public void Parse_MissingRequiredArgument()
    {
        CommandParseResult money = CommandParser.Parse("/money");
        CommandParseResult rename = CommandParser.Parse("/rename star");
        Assert.False(money.IsValid);
        Assert.Equal(CommandDenialReason.MissingArgument, money.Errors[0].Reason);
        Assert.Equal("value", money.Errors[0].Argument);
        Assert.False(rename.IsValid);
        Assert.Equal(CommandDenialReason.MissingArgument, rename.Errors[0].Reason);
        Assert.Equal("name", rename.Errors[0].Argument);
    }

    [Fact]
    public void Parse_UnexpectedArgumentIsRejected()
    {
        CommandParseResult parse = CommandParser.Parse("/listSpecies extra");
        Assert.False(parse.IsValid);
        Assert.Equal(CommandDenialReason.UnexpectedArgument, parse.Errors[0].Reason);
    }

    [Fact]
    public void Parse_OptionalArgumentUsesDefault()
    {
        CommandParseResult parse = CommandParser.Parse("/addCargo rare");
        Assert.True(parse.IsValid);
        CommandArgumentValue count = parse.GetArgument("count")!;
        Assert.False(count.IsPresent);
        Assert.True(count.IsValid);
        Assert.Equal(1L, count.Integer);
    }

    [Fact]
    public void Parse_FlyToStarRequiresName()
    {
        CommandParseResult missing = CommandParser.Parse("/flyto star");
        CommandParseResult valid = CommandParser.Parse("/flyto star \"Солнце\"");
        Assert.False(missing.IsValid);
        Assert.Equal(CommandDenialReason.MissingArgument, missing.Errors[0].Reason);
        Assert.Equal("name", missing.Errors[0].Argument);
        Assert.True(valid.IsValid);
        Assert.Equal("Солнце", valid.GetArgument("name")!.Raw);
    }

    [Fact]
    public void Parse_PlainTextIsNotCommand()
    {
        CommandParseResult parse = CommandParser.Parse("просто сообщение");
        Assert.False(parse.IsCommand);
        Assert.False(parse.IsValid);
        Assert.Empty(parse.Errors);
        Assert.Null(parse.Definition);
    }

    [Fact]
    public void Tokenize_HandlesQuotesAndEscapes()
    {
        IReadOnlyList<string> tokens = CommandParser.Tokenize("a \"b \\\"c\\\" d\" e", out bool unclosed);
        Assert.False(unclosed);
        Assert.Equal(3, tokens.Count);
        Assert.Equal("a", tokens[0]);
        Assert.Equal("b \"c\" d", tokens[1]);
        Assert.Equal("e", tokens[2]);
    }

    [Fact]
    public void Parse_DecimalMoney()
    {
        CommandParseResult parse = CommandParser.Parse("/money 1500.5");
        Assert.True(parse.IsValid);
        Assert.True(parse.TryGetDecimal("value", out double value));
        Assert.Equal(1500.5, value, 3);
    }
}