using System;
using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.Network.Net;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Social.DrawingBoard;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Юнит-тесты стенной доски буфета: сетка, мазки/ластик, ревизии, JSON, детерминированный
/// рейтинг NPC, галерея, кодек и хост-авторитетная синхронизация через <see cref="RoomHost"/>.
/// </summary>
public sealed class DrawingBoardTests
{
    private const int Host = 1;
    private const int Bob = 2;
    private const int Ann = 3;

    [Fact]
    public void Board_StartsEmpty_AndGuardsBounds()
    {
        var board = new DrawingBoard();
        Assert.Equal(DrawingBoard.DefaultWidth, board.Width);
        Assert.Equal(DrawingBoard.DefaultHeight, board.Height);
        Assert.Equal(0, board.Revision);
        Assert.True(board.IsEmpty);
        Assert.Equal(0, board.InkedCells);
        Assert.Equal(DrawingBoardPalette.EmptyIndex, board.CellAt(0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => board.CellAt(-1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => board.CellAt(0, board.Height));
        Assert.Throws<ArgumentOutOfRangeException>(() => new DrawingBoard(4, 32));
        Assert.Throws<ArgumentOutOfRangeException>(() => new DrawingBoard(48, 200));

        var small = new DrawingBoard(16, 12);
        Assert.Equal(16, small.Width);
        Assert.Equal(12, small.Height);
        Assert.Equal(16 * 12, small.Capture().Rows.Length);
    }

    [Fact]
    public void Stroke_RasterizesLineBetweenSamples()
    {
        var board = new DrawingBoard(24, 16);
        var stroke = new DrawingStroke(1, new[] { new DrawingBoardPoint(2, 3), new DrawingBoardPoint(12, 3) });

        Assert.True(board.TryApplyStroke(stroke, out string? error));
        Assert.Null(error);
        Assert.Equal(1, board.Revision);
        Assert.Equal(11, board.InkedCells);
        for (int x = 2; x <= 12; x++)
        {
            Assert.Equal(1, board.CellAt(x, 3));
        }

        Assert.Equal(0, board.CellAt(1, 3));
        Assert.Equal(0, board.CellAt(13, 3));

        // Диагональ тоже сплошная (линия Брезенхема).
        Assert.True(board.TryApplyStroke(
            new DrawingStroke(2, new[] { new DrawingBoardPoint(0, 0), new DrawingBoardPoint(5, 5) }),
            out _));
        for (int i = 0; i <= 5; i++)
        {
            Assert.Equal(2, board.CellAt(i, i));
        }
    }

    [Fact]
    public void Eraser_RemovesInk_AndUndoRestoresCells()
    {
        var board = new DrawingBoard(20, 10);
        Assert.True(board.TryApplyStroke(
            new DrawingStroke(3, new[] { new DrawingBoardPoint(0, 5), new DrawingBoardPoint(10, 5) }),
            out _));
        int inkedBeforeErase = board.InkedCells;
        Assert.Equal(11, inkedBeforeErase);

        Assert.True(board.TryApplyStroke(
            new DrawingStroke(DrawingBoardPalette.EmptyIndex, new[] { new DrawingBoardPoint(4, 5), new DrawingBoardPoint(6, 5) }),
            out _));
        Assert.Equal(DrawingBoardPalette.EmptyIndex, board.CellAt(5, 5));
        Assert.Equal(inkedBeforeErase - 3, board.InkedCells);

        Assert.True(board.TryUndo(out string? error));
        Assert.Null(error);
        Assert.Equal(3, board.CellAt(5, 5));
        Assert.Equal(inkedBeforeErase, board.InkedCells);
    }

    [Fact]
    public void Undo_RestoresPreviousState_AndRevisionsAreMonotonic()
    {
        var board = new DrawingBoard(12, 8);
        var revisions = new List<int> { board.Revision };
        Assert.True(board.TryApplyStroke(new DrawingStroke(1, new[] { new DrawingBoardPoint(1, 1) }), out _));
        revisions.Add(board.Revision);
        Assert.True(board.TryApplyStroke(new DrawingStroke(2, new[] { new DrawingBoardPoint(2, 2) }), out _));
        revisions.Add(board.Revision);
        string afterTwoStrokes = board.RowsText;
        Assert.True(board.TryUndo(out _));
        revisions.Add(board.Revision);
        Assert.NotEqual(afterTwoStrokes, board.RowsText);
        Assert.True(board.TryUndo(out _));
        revisions.Add(board.Revision);
        Assert.True(board.IsEmpty);
        Assert.False(board.TryUndo(out string? error));
        Assert.Equal("nothing_to_undo", error);
        Assert.Equal(revisions.OrderBy(r => r), revisions);
        Assert.Equal(4, board.Revision);
    }

    [Fact]
    public void Clear_ResetsBoard_AndKeepsRevisionMonotonic()
    {
        var board = new DrawingBoard(12, 8);
        board.TryApplyStroke(new DrawingStroke(4, new[] { new DrawingBoardPoint(0, 0), new DrawingBoardPoint(11, 7) }), out _);
        int before = board.Revision;
        board.Clear();
        Assert.True(board.IsEmpty);
        Assert.Equal(0, board.StrokeCount);
        Assert.Equal(before + 1, board.Revision);
        Assert.Equal(DrawingBoardPalette.EmptyIndex, board.CellAt(0, 0));

        // Рисунок после очистки детерминирован: история не влияет на клетки.
        var fresh = new DrawingBoard(12, 8);
        foreach (DrawingBoard b in new[] { board, fresh })
        {
            b.TryApplyStroke(new DrawingStroke(5, new[] { new DrawingBoardPoint(3, 3), new DrawingBoardPoint(8, 6) }), out _);
        }

        Assert.Equal(fresh.RowsText, board.RowsText);
        Assert.Equal(fresh.ContentHash, board.ContentHash);
    }

    [Fact]
    public void Validation_RejectsBadInkPointsAndOversizedStrokes()
    {
        var board = new DrawingBoard(16, 16);
        Assert.False(board.TryApplyStroke(new DrawingStroke(99, new[] { new DrawingBoardPoint(1, 1) }), out string? inkError));
        Assert.Equal("ink_out_of_range", inkError);
        Assert.False(board.TryApplyStroke(new DrawingStroke(1, Array.Empty<DrawingBoardPoint>()), out string? emptyError));
        Assert.Equal("stroke_empty", emptyError);
        Assert.False(board.TryApplyStroke(new DrawingStroke(1, new[] { new DrawingBoardPoint(16, 1) }), out string? boundsError));
        Assert.Equal("point_out_of_bounds", boundsError);
        Assert.False(board.TryApplyStroke(new DrawingStroke(1, new[] { new DrawingBoardPoint(-1, 1) }), out _));

        var tooLong = new DrawingBoardPoint[DrawingBoard.MaxPointsPerStroke + 1];
        for (int i = 0; i < tooLong.Length; i++)
        {
            tooLong[i] = new DrawingBoardPoint(i % 16, 0);
        }

        Assert.False(board.TryApplyStroke(new DrawingStroke(1, tooLong), out string? lengthError));
        Assert.Equal("stroke_too_long", lengthError);
        Assert.Equal(0, board.Revision);
        Assert.True(board.IsEmpty);
    }

    [Fact]
    public void Codec_RoundTripsStrokeClearUndo_AndRejectsGarbage()
    {
        var stroke = new DrawingStroke(7, new[]
        {
            new DrawingBoardPoint(1, 2),
            new DrawingBoardPoint(3, 4),
            new DrawingBoardPoint(5, 6),
        });
        string wire = DrawingBoardActionCodec.Encode(DrawingBoardAction.Paint(stroke));
        Assert.Equal("s|7|1,2|3,4|5,6", wire);
        Assert.True(DrawingBoardActionCodec.TryDecode(wire, 48, 32, out DrawingBoardAction? decoded, out _));
        Assert.NotNull(decoded);
        Assert.Equal(DrawingBoardActionKind.Stroke, decoded!.Kind);
        Assert.Equal(7, decoded.Stroke!.InkIndex);
        Assert.Equal(stroke.Points, decoded.Stroke.Points);

        Assert.Equal("c", DrawingBoardActionCodec.Encode(DrawingBoardAction.ClearBoard()));
        Assert.True(DrawingBoardActionCodec.TryDecode("C", 48, 32, out DrawingBoardAction? clear, out _));
        Assert.Equal(DrawingBoardActionKind.Clear, clear!.Kind);
        Assert.Equal("u", DrawingBoardActionCodec.Encode(DrawingBoardAction.UndoLast()));
        Assert.True(DrawingBoardActionCodec.TryDecode("u", 48, 32, out DrawingBoardAction? undo, out _));
        Assert.Equal(DrawingBoardActionKind.Undo, undo!.Kind);

        Assert.False(DrawingBoardActionCodec.TryDecode(null, 48, 32, out _, out string? nullError));
        Assert.Equal("action_empty", nullError);
        Assert.False(DrawingBoardActionCodec.TryDecode("x|1|2,3", 48, 32, out _, out string? unknown));
        Assert.Equal("action_unknown", unknown);
        Assert.False(DrawingBoardActionCodec.TryDecode("s|99|2,3", 48, 32, out _, out string? ink));
        Assert.Equal("ink_out_of_range", ink);
        Assert.False(DrawingBoardActionCodec.TryDecode("s|1|300,3", 48, 32, out _, out string? bounds));
        Assert.Equal("point_out_of_bounds", bounds);
        Assert.False(DrawingBoardActionCodec.TryDecode("s|1|2", 48, 32, out _, out string? malformed));
        Assert.Equal("point_malformed", malformed);
        Assert.False(DrawingBoardActionCodec.TryDecode("s|1|" + new string('1', DrawingBoardActionCodec.MaxWireLength), 48, 32, out _, out string? longError));
        Assert.Equal("action_too_long", longError);
    }

    [Fact]
    public void Snapshot_JsonRoundTrip_AndValidation()
    {
        var board = new DrawingBoard(20, 12);
        board.TryApplyStroke(new DrawingStroke(3, new[] { new DrawingBoardPoint(2, 2), new DrawingBoardPoint(9, 8) }), out _);
        DrawingBoardSnapshot snapshot = board.Capture(lastAuthorId: Bob);

        Assert.Equal(20, snapshot.Width);
        Assert.Equal(12, snapshot.Height);
        Assert.Equal(1, snapshot.Revision);
        Assert.Equal(Bob, snapshot.LastAuthorId);
        Assert.False(snapshot.IsEmpty);
        Assert.True(snapshot.IsValid(out string? error));
        Assert.Null(error);
        Assert.Equal(board.RowsText, snapshot.Rows);
        Assert.Equal(board.ContentHash, snapshot.Hash);
        Assert.Equal(3, snapshot.CellAt(2, 2));
        Assert.Equal(20, snapshot.RowText(0).Length);
        Assert.Equal(string.Empty, snapshot.RowText(-1));
        Assert.Equal(0, snapshot.CellAt(-5, -5));

        string json = snapshot.ToJson();
        Assert.True(DrawingBoardSnapshot.TryFromJson(json, out DrawingBoardSnapshot? parsed, out string? jsonError));
        Assert.Null(jsonError);
        Assert.Equal(snapshot, parsed);

        DrawingBoardSnapshot corrupt = snapshot with { Hash = snapshot.Hash ^ 1 };
        Assert.False(corrupt.IsValid(out string? hashError));
        Assert.Equal("hash_mismatch", hashError);
        Assert.False(DrawingBoardSnapshot.TryFromJson("not json", out _, out string? parseError));
        Assert.Equal("json_invalid", parseError);
        Assert.False(DrawingBoardSnapshot.TryFromJson(string.Empty, out _, out string? emptyError));
        Assert.Equal("json_empty", emptyError);
        Assert.False(DrawingBoardSnapshot.TryFromJson(json.Replace("\"version\":1", "\"version\":9"), out _, out string? versionError));
        Assert.Equal("version_unsupported", versionError);
        string tamperedRows = json.Replace(snapshot.Rows, "Z" + snapshot.Rows[1..]);
        Assert.False(DrawingBoardSnapshot.TryFromJson(tamperedRows, out _, out string? rowsError));
        Assert.Equal("rows_character", rowsError);
    }

    [Fact]
    public void Snapshot_RejectsWrongSizesAndNegativeCounters()
    {
        var board = new DrawingBoard(8, 8);
        DrawingBoardSnapshot ok = board.Capture();
        Assert.False((ok with { Rows = ok.Rows[..10] }).IsValid(out string? rowsError));
        Assert.Equal("rows_mismatch", rowsError);
        Assert.False((ok with { Width = 4 }).IsValid(out string? sizeError));
        Assert.Equal("size_out_of_range", sizeError);
        Assert.False((ok with { Revision = -2 }).IsValid(out string? revError));
        Assert.Equal("negative_counter", revError);
    }

    [Fact]
    public void Critic_IsDeterministic_RangesZeroToTen_AndDependsOnSeedAndNpc()
    {
        var board = new DrawingBoard(32, 20);
        board.TryApplyStroke(new DrawingStroke(1, new[] { new DrawingBoardPoint(4, 4), new DrawingBoardPoint(27, 15) }), out _);
        board.TryApplyStroke(new DrawingStroke(5, new[] { new DrawingBoardPoint(28, 4), new DrawingBoardPoint(5, 15) }), out _);
        DrawingBoardSnapshot snapshot = board.Capture();

        DrawingBoardReview first = DrawingBoardCritic.Review(snapshot, 123UL, DrawingBoardCritic.BartenderId);
        DrawingBoardReview repeat = DrawingBoardCritic.Review(snapshot, 123UL, DrawingBoardCritic.BartenderId);
        Assert.Equal(first, repeat);
        Assert.InRange(first.Score, 0, 10);
        Assert.False(string.IsNullOrWhiteSpace(first.Comment));
        Assert.False(string.IsNullOrWhiteSpace(first.Headline));
        Assert.Equal("Бармен", first.CriticName);
        Assert.Contains("/10", first.Summary);

        DrawingBoardReview otherNpc = DrawingBoardCritic.Review(snapshot, 123UL, "monk");
        Assert.Equal("monk", otherNpc.NpcId);
        Assert.NotEqual(first.CriticName, otherNpc.CriticName);

        // Сид вселенной меняет вердикт хотя бы иногда (не обязательно на каждом хеше).
        var scores = new HashSet<int>();
        for (ulong seed = 0; seed < 40UL; seed++)
        {
            scores.Add(DrawingBoardCritic.Review(snapshot, seed, DrawingBoardCritic.BartenderId).Score);
        }

        Assert.True(scores.Count > 1);

        // Пустая доска — ноль без исключений.
        DrawingBoardReview empty = DrawingBoardCritic.Review(new DrawingBoard(16, 10).Capture(), 7UL, "engineer");
        Assert.Equal(0, empty.Score);
        Assert.False(string.IsNullOrWhiteSpace(empty.Comment));
    }

    [Fact]
    public void Critic_Profiles_AreDeterministicAndBounded()
    {
        DrawingBoardCriticProfile a = DrawingBoardCritic.ProfileFor("bartender", 42UL);
        DrawingBoardCriticProfile b = DrawingBoardCritic.ProfileFor(" BARTENDER ", 42UL);
        Assert.Equal(a, b);
        Assert.Equal(DrawingBoardCritic.BartenderId, a.NpcId);

        foreach (string id in new[] { "bartender", "passenger", "monk", "clerk", "engineer", "fan", "unknown" })
        {
            DrawingBoardCriticProfile profile = DrawingBoardCritic.ProfileFor(id, 9UL);
            foreach (int value in new[] { profile.Humor, profile.Discipline, profile.Curiosity, profile.Aggression, profile.Piety })
            {
                Assert.InRange(value, 0, 100);
            }
        }
    }

    [Fact]
    public void Host_ThrottlesAuthors_AppliesActions_AndGatesBroadcast()
    {
        var host = new DrawingBoardHost();
        DrawingBoardActionResult first = host.Apply(Host, DrawingBoardAction.Paint(
            new DrawingStroke(1, new[] { new DrawingBoardPoint(0, 0), new DrawingBoardPoint(5, 0) })), 0.0);
        Assert.True(first.Applied);
        Assert.Equal(1, first.Revision);
        Assert.True(host.ShouldBroadcast(0.0));

        // Повторное действие в том же тике — антиспам-троттлинг без ошибки протокола.
        DrawingBoardActionResult spam = host.Apply(Host, DrawingBoardAction.Paint(
            new DrawingStroke(2, new[] { new DrawingBoardPoint(0, 1) })), 0.0);
        Assert.False(spam.Applied);
        Assert.True(spam.Throttled);
        Assert.Null(spam.Error);
        Assert.Equal(1, host.Revision);

        // Другой автор имеет собственный кулдаун.
        Assert.True(host.Apply(Bob, DrawingBoardAction.Paint(
            new DrawingStroke(3, new[] { new DrawingBoardPoint(0, 2) })), 0.0).Applied);
        Assert.Equal(2, host.Revision);

        // Ошибки протокола.
        Assert.Equal("stroke_missing", host.ApplyLocal(new DrawingBoardAction(DrawingBoardActionKind.Stroke)).Error);

        host.MarkBroadcast(0.0);
        Assert.False(host.ShouldBroadcast(0.05));
        Assert.False(host.ShouldBroadcast(0.1));

        // Новое действие снова делает снимок нужным, но не раньше окна 10 Гц.
        host.ApplyLocal(DrawingBoardAction.Paint(
            new DrawingStroke(4, new[] { new DrawingBoardPoint(0, 3) })), authorId: Host);
        Assert.False(host.ShouldBroadcast(0.05));
        Assert.True(host.ShouldBroadcast(0.1));
        Assert.False(host.ShouldBroadcast(double.NaN));

        // Очистка и отмена меняют ревизию и содержимое.
        Assert.True(host.ApplyLocal(DrawingBoardAction.ClearBoard(), authorId: Host).Applied);
        Assert.True(host.Board.IsEmpty);
        Assert.False(host.ApplyLocal(DrawingBoardAction.UndoLast(), authorId: Host).Applied);
        Assert.True(host.ApplyLocal(DrawingBoardAction.Paint(
            new DrawingStroke(1, new[] { new DrawingBoardPoint(1, 1) })), authorId: Host).Applied);
        Assert.True(host.ApplyLocal(DrawingBoardAction.UndoLast(), authorId: Host).Applied);
        Assert.True(host.Board.IsEmpty);
    }

    [Fact]
    public void Host_AdoptsAuthority_ButIgnoresStaleAndCorruptSnapshots()
    {
        var host = new DrawingBoardHost(new DrawingBoard(16, 12));
        Assert.False(host.TryAdoptAuthority(null, out string? missing));
        Assert.Equal("snapshot_missing", missing);

        var source = new DrawingBoardHost(new DrawingBoard(16, 12));
        source.ApplyLocal(DrawingBoardAction.Paint(new DrawingStroke(4, new[] { new DrawingBoardPoint(1, 1), new DrawingBoardPoint(10, 4) })));
        DrawingBoardSnapshot revision1 = source.Snapshot();

        Assert.True(host.TryAdoptAuthority(revision1, out string? error));
        Assert.Null(error);
        Assert.Equal(revision1.Rows, host.Board.RowsText);
        Assert.False(host.TryAdoptAuthority(revision1, out string? stale));
        Assert.Equal("snapshot_stale", stale);

        source.ApplyLocal(DrawingBoardAction.Paint(new DrawingStroke(5, new[] { new DrawingBoardPoint(0, 0) })));
        DrawingBoardSnapshot revision2 = source.Snapshot();
        Assert.True(host.TryAdoptAuthority(revision2, out _));
        Assert.Equal(5, host.Board.CellAt(0, 0));

        // Битый снимок не принимается и не ломает текущую доску.
        Assert.False(host.TryAdoptAuthority(revision2 with { Rows = revision2.Rows[..5] }, out string? corrupt));
        Assert.Equal("rows_mismatch", corrupt);
        Assert.Equal(revision2.Rows, host.Board.RowsText);
    }

    [Fact]
    public void Gallery_KeepsNewest_AndSkipsEmpty()
    {
        var gallery = new DrawingBoardGallery(capacity: 2);
        var board = new DrawingBoard(12, 8);
        board.TryApplyStroke(new DrawingStroke(1, new[] { new DrawingBoardPoint(2, 2), new DrawingBoardPoint(8, 6) }), out _);
        DrawingBoardSnapshot snapshot = board.Capture();
        DrawingBoardReview review = DrawingBoardCritic.Review(snapshot, 5UL, DrawingBoardCritic.BartenderId);

        Assert.Null(gallery.Add(new DrawingBoard(12, 8).Capture(), review));
        Assert.Equal(0, gallery.Count);

        Assert.NotNull(gallery.Add(snapshot, review));
        Assert.NotNull(gallery.Add(snapshot with { Revision = 2 }, review));
        Assert.NotNull(gallery.Add(snapshot with { Revision = 3 }, review));
        Assert.Equal(2, gallery.Count);
        Assert.Equal(3, gallery.Latest!.Slot);
        Assert.Equal(2, gallery.Items[1].Slot);
        Assert.Contains("ЭКСПОНАТ", gallery.Latest.Caption);

        gallery.Clear();
        Assert.Equal(0, gallery.Count);
        Assert.Null(gallery.Latest);
    }

    [Fact]
    public void Codec_NetMessagesRoundTrip_WithCamelCaseState()
    {
        var board = new DrawingBoard(16, 10);
        board.TryApplyStroke(new DrawingStroke(6, new[] { new DrawingBoardPoint(1, 1), new DrawingBoardPoint(9, 6) }), out _);
        var state = new DrawingBoardStateMessage(Bob, "s|6|1,1|9,6", board.Capture(Bob));

        string json = NetMessageCodec.Encode(state);
        Assert.Contains("drawing_board_state", json);
        NetMessage decoded = NetMessageCodec.Decode(json);
        var stateRoundTrip = Assert.IsType<DrawingBoardStateMessage>(decoded);
        Assert.Equal(Bob, stateRoundTrip.PlayerId);
        Assert.Equal("s|6|1,1|9,6", stateRoundTrip.Action);
        Assert.NotNull(stateRoundTrip.State);
        Assert.Equal(board.RowsText, stateRoundTrip.State!.Rows);
        Assert.Equal(board.Revision, stateRoundTrip.State.Revision);
        Assert.True(stateRoundTrip.State.IsValid(out _));

        var submit = new DrawingBoardSubmitClientMessage("c", 3);
        var submitRoundTrip = Assert.IsType<DrawingBoardSubmitClientMessage>(
            NetMessageCodec.Decode(NetMessageCodec.Encode(submit)));
        Assert.Equal("c", submitRoundTrip.Action);
        Assert.Equal(3, submitRoundTrip.Revision);
    }

    [Fact]
    public void RoomHost_DrawingBoard_IsAuthoritative_AndBroadcastsToEveryone()
    {
        var host = new RoomHost(123UL, hostName: "Host", roomCode: "ABC123");
        var hostStates = new List<DrawingBoardStateMessage>();
        host.DrawingBoardStateBroadcast += hostStates.Add;
        FakeLink bob = Join(host, 1, "Bob");
        FakeLink ann = Join(host, 2, "Ann");

        // До старта игры доска недоступна.
        bob.Deliver(new DrawingBoardSubmitClientMessage("s|1|0,0|5,5"));
        Assert.Equal("not_started", LastError(bob));
        bob.Clear();

        Assert.True(host.StartGame());

        // Первый снимок доски уходит сразу после старта (экипаж видит текущую стену).
        Assert.Single(hostStates);
        Assert.True(hostStates[0].State!.IsEmpty);
        bob.Clear();
        ann.Clear();

        // Окно вещания 10 Гц: пропускаем 0.1+ с модельного времени.
        host.Step(0.2);
        host.Step(0.2);

        bob.Deliver(new DrawingBoardSubmitClientMessage("s|1|0,0|10,5", 0));
        DrawingBoardStateMessage first = hostStates[^1];
        Assert.Equal(Bob, first.PlayerId);
        Assert.Equal("s|1|0,0|10,5", first.Action);
        Assert.Equal(1, first.State!.Revision);
        Assert.Equal(1, first.State.CellAt(10, 5));
        Assert.Equal(host.DrawingBoardSnapshot.Rows, first.State.Rows);
        Assert.Single(bob.Messages().OfType<DrawingBoardStateMessage>());
        Assert.Single(ann.Messages().OfType<DrawingBoardStateMessage>());

        // Антиспам: второе действие в том же тике отбрасывается молча (без ошибки в чат).
        bob.Deliver(new DrawingBoardSubmitClientMessage("s|2|0,1|10,1"));
        Assert.Equal(string.Empty, LastError(bob));
        Assert.Equal(1, host.DrawingBoardSnapshot.Revision);

        // Через 2 тика кулдаун автора истёк, но 10 Гц окно вещания — ещё нет.
        host.StepFixed();
        host.StepFixed();
        bob.Deliver(new DrawingBoardSubmitClientMessage("s|2|0,1|10,1"));
        Assert.Equal(2, host.DrawingBoardSnapshot.Revision);
        Assert.Equal(2, hostStates.Count);

        // Остальные тики до 0.1 с — отложенный снимок уходит сам.
        for (int i = 0; i < 6; i++)
        {
            host.StepFixed();
        }

        Assert.Equal(3, hostStates.Count);
        Assert.Equal(2, hostStates[^1].State!.Revision);
        Assert.Single(bob.Messages().OfType<DrawingBoardStateMessage>(), m => m.State!.Revision == 2);
        Assert.Single(ann.Messages().OfType<DrawingBoardStateMessage>(), m => m.State!.Revision == 2);
        bob.Clear();

        // Ошибки протокола доски.
        bob.Deliver(new DrawingBoardSubmitClientMessage("s|99|1,1"));
        Assert.Equal("ink_out_of_range", LastError(bob));
        bob.Clear();
        bob.Deliver(new DrawingBoardSubmitClientMessage(string.Empty));
        Assert.Equal("action_empty", LastError(bob));
        bob.Clear();

        // Отмена снимает последний мазок журнала (ревизия растёт).
        bob.Deliver(new DrawingBoardSubmitClientMessage("u"));
        Assert.Equal(3, host.DrawingBoardSnapshot.Revision);
        Assert.Equal(0, host.DrawingBoardSnapshot.CellAt(10, 1));
        host.Step(0.2);
        host.Step(0.2);
        Assert.Contains(hostStates, m => m.State!.Revision == 3);

        // Действие хоста идёт тем же путём и видно клиентам.
        Assert.True(host.SubmitDrawingBoardAction("s|3|2,2|20,20").Applied);
        host.Step(0.2);
        host.Step(0.2);
        DrawingBoardStateMessage hostAction = hostStates[^1];
        Assert.Equal(Host, hostAction.PlayerId);
        Assert.Equal(4, hostAction.State!.Revision);
        Assert.Equal(3, hostAction.State.CellAt(20, 20));
        Assert.Single(bob.Messages().OfType<DrawingBoardStateMessage>(), m => m.State!.Revision == 4);

        // Очистка: ревизия растёт, клетки пустые, снимок доходит до всех.
        bob.Deliver(new DrawingBoardSubmitClientMessage("c"));
        host.Step(0.2);
        host.Step(0.2);
        Assert.True(hostStates[^1].State!.IsEmpty);
        Assert.Equal(5, hostStates[^1].State!.Revision);
        Assert.True(host.DrawingBoardSnapshot.IsEmpty);
        Assert.Single(ann.Messages().OfType<DrawingBoardStateMessage>(), m => m.State!.Revision == 5);

        // Симуляция мира не тронута доской: тики/время считаются только от Step/StepFixed,
// а доска (10 действий) не добавила ни одного тика и не отправила ни одной команды.
        Assert.Equal(48, host.LatestSnapshot!.Tick);
        Assert.Equal(48 * RoomHost.FixedDeltaSeconds, host.LatestSnapshot.SimTime, 6);
        Assert.Empty(bob.Messages().OfType<CommandMessage>());
        Assert.Empty(ann.Messages().OfType<CommandMessage>());
    }

    [Fact]
    public void RoomHost_DrawingBoard_RequestReturnsSnapshotOnlyToRequester()
    {
        var host = new RoomHost(77UL, hostName: "Host", roomCode: "ABC123");
        FakeLink bob = Join(host, 1, "Bob");
        FakeLink ann = Join(host, 2, "Ann");

        // До старта игры запрос отклоняется.
        bob.Deliver(new DrawingBoardRequestClientMessage());
        Assert.Equal("not_started", LastError(bob));
        bob.Clear();

        Assert.True(host.StartGame());
        bob.Clear();
        ann.Clear();
        host.Step(0.2);
        host.Step(0.2);
        Assert.True(host.SubmitDrawingBoardAction("s|4|1,1|8,8").Applied);
        host.Step(0.2);
        host.Step(0.2);
        bob.Clear();
        ann.Clear();

        // Панель клиента открылась позже — личный ответ с актуальным снимком, без вещания всем.
        bob.Deliver(new DrawingBoardRequestClientMessage());
        DrawingBoardStateMessage reply = Assert.Single(bob.Messages().OfType<DrawingBoardStateMessage>());
        Assert.Equal(0, reply.PlayerId);
        Assert.NotNull(reply.State);
        Assert.Equal(host.DrawingBoardSnapshot.Rows, reply.State!.Rows);
        Assert.Equal(host.DrawingBoardSnapshot.Revision, reply.State.Revision);
        Assert.Equal(4, reply.State.CellAt(8, 8));
        Assert.Empty(ann.Messages());

        // Контрольный снимок доски совпадает с тем, что увидит клиент после запроса.
        var adopted = new DrawingBoardHost(new DrawingBoard());
        Assert.True(adopted.TryAdoptAuthority(reply.State, out string? error));
        Assert.Null(error);
        Assert.Equal(host.DrawingBoardSnapshot.Rows, adopted.Board.RowsText);
    }

    private static FakeLink Join(RoomHost host, int peerId, string name)
    {
        var link = new FakeLink(peerId);
        host.AddPeer(link);
        link.Deliver(new HelloMessage(1, name, "ABC123"));
        return link;
    }

    private static string LastError(FakeLink link) =>
        link.Messages().OfType<ErrorMessage>().LastOrDefault()?.Message ?? string.Empty;

    private sealed class FakeLink : IPeerLink
    {
        private readonly List<string> _sent = new();

        public FakeLink(int peerId)
        {
            PeerId = peerId;
        }

        public int PeerId { get; }

        public bool IsConnected { get; private set; } = true;

        public event Action<IPeerLink, string>? FrameReceived;

        public event Action<IPeerLink, string?>? Closed;

        public void SendFrame(string frameJson) => _sent.Add(frameJson);

        public void Close(string? reason = null)
        {
            IsConnected = false;
            Closed?.Invoke(this, reason);
        }

        public void Deliver(NetMessage message) => FrameReceived?.Invoke(this, NetMessageCodec.Encode(message));

        public void Clear() => _sent.Clear();

        public List<NetMessage> Messages() => _sent.Select(NetMessageCodec.Decode).ToList();
    }
}