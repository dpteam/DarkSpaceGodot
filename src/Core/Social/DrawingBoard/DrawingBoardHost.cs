using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Social.DrawingBoard;

/// <summary>Итог действия над доской на хост-авторитетном слое.</summary>
/// <param name="Applied">Действие принято и применено к доске.</param>
/// <param name="Error">Причина отказа (<c>null</c> при успехе или троттлинге).</param>
/// <param name="Throttled">Действие отброшено антиспам-кулдауном автора (не ошибка протокола).</param>
/// <param name="Revision">Ревизия доски после обработки.</param>
/// <param name="AuthorId">PlayerId автора действия.</param>
public readonly record struct DrawingBoardActionResult(
    bool Applied,
    string? Error,
    bool Throttled,
    int Revision,
    int AuthorId);

/// <summary>
/// Хост-авторитетный слой доски: применяет действия экипажа, проверяет вход, троттлит авторов
/// и решает, когда отправлять широковещательный снимок.
/// </summary>
/// <remarks>
/// <para>
/// В одиночной игре этот же класс — «хост на месте»: панель вызывает
/// <see cref="ApplyLocal"/> без сети. В мультиплеере <c>RoomHost</c> держит один экземпляр и
/// передаёт действия через <see cref="Apply"/> с PlayerId сессии.
/// </para>
/// <para>
/// Ревизия монотонна и принадлежит хосту; клиенты рисуют оптимистично, но принимают только
/// возрастающие снимки хоста (<see cref="TryAdoptAuthority"/>). Время — модельное, без таймеров
/// и системных часов, поэтому троттлинг воспроизводим в тестах.
/// </para>
/// </remarks>
public sealed class DrawingBoardHost
{
    private readonly DrawingBoard _board;
    private readonly Dictionary<int, double> _lastActionSimTime = new();
    private double _lastBroadcastSimTime = double.NegativeInfinity;
    private int _lastBroadcastRevision = -1;
    private int _lastAcceptedAuthorityRevision = -1;

    /// <summary>Создаёт хост-слой над доской (по умолчанию 48×32).</summary>
    /// <param name="board">Готовая доска; <see langword="null"/> — новая 48×32.</param>
    public DrawingBoardHost(DrawingBoard? board = null)
    {
        _board = board ?? new DrawingBoard();
    }

    /// <summary>Доска, которой владеет хост.</summary>
    public DrawingBoard Board => _board;

    /// <summary>Текущий снимок доски.</summary>
    /// <returns>Снимок с ревизией и автором последнего мазка.</returns>
    public DrawingBoardSnapshot Snapshot() => _board.Capture();

    /// <summary>Строка кодирования сетки для сетевого сообщения (клетки 48×32).</summary>
    public int Revision => _board.Revision;

    /// <summary>
    /// Применяет действие игрока с проверкой троттлинга и содержимого.
    /// </summary>
    /// <param name="playerId">PlayerId автора (1 — хост).</param>
    /// <param name="action">Действие (мазок/очистка/отмена).</param>
    /// <param name="simTime">Текущее модельное время хоста, секунды.</param>
    /// <returns>Итог: применено, отброшено троттлингом или отклонено с причиной.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="action"/> равен <see langword="null"/>.</exception>
    public DrawingBoardActionResult Apply(int playerId, DrawingBoardAction action, double simTime)
    {
        ArgumentNullException.ThrowIfNull(action);
        if (!double.IsFinite(simTime) || simTime < 0.0)
        {
            return Fail(playerId, "sim_time_invalid");
        }

        if (_lastActionSimTime.TryGetValue(playerId, out double last)
            && simTime - last < DrawingBoardRules.MinActionIntervalSeconds - 1e-9)
        {
            return new DrawingBoardActionResult(false, null, true, _board.Revision, playerId);
        }

        DrawingBoardActionResult result = ApplyCore(playerId, action);
        if (result.Throttled)
        {
            return result;
        }

        if (result.Applied)
        {
            _lastActionSimTime[playerId] = simTime;
        }

        return result;
    }

    /// <summary>
    /// Применяет действие без сетевого троттлинга (локальный хост/одиночная игра).
    /// </summary>
    /// <param name="action">Действие.</param>
    /// <param name="authorId">PlayerId автора (по умолчанию 1 — локальный игрок).</param>
    /// <returns>Итог применения.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="action"/> равен <see langword="null"/>.</exception>
    public DrawingBoardActionResult ApplyLocal(DrawingBoardAction action, int authorId = 1)
        => ApplyCore(authorId, action ?? throw new ArgumentNullException(nameof(action)));

    /// <summary>
    /// Принимает хост-авторитетный снимок (сторона клиента или локальная синхронизация).
    /// Старые и повторные ревизии игнорируются, чтобы не откатывать оптимистичный рисунок назад.
    /// </summary>
    /// <param name="snapshot">Снимок хоста.</param>
    /// <param name="error">Причина отказа или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если снимок новее принятого и корректен.</returns>
    public bool TryAdoptAuthority(DrawingBoardSnapshot? snapshot, out string? error)
    {
        if (snapshot is null)
        {
            error = "snapshot_missing";
            return false;
        }

        if (!snapshot.IsValid(out error))
        {
            return false;
        }

        if (snapshot.Revision <= _lastAcceptedAuthorityRevision)
        {
            error = "snapshot_stale";
            return false;
        }

        if (!_board.TryAdoptSnapshot(snapshot, out error))
        {
            return false;
        }

        _lastAcceptedAuthorityRevision = snapshot.Revision;
        return true;
    }

    /// <summary>Сбрасывает историю троттлинга и принятых ревизий (новый сеанс/подключение).</summary>
    public void ResetAuthority()
    {
        _lastActionSimTime.Clear();
        _lastBroadcastRevision = -1;
        _lastBroadcastSimTime = double.NegativeInfinity;
        _lastAcceptedAuthorityRevision = -1;
    }

    /// <summary>
    /// Пора ли отправлять снимок экипажу: доска изменилась с прошлой отправки и прошёл
    /// интервал <see cref="DrawingBoardRules.MinBroadcastIntervalSeconds"/>.
    /// </summary>
    /// <param name="simTime">Текущее модельное время хоста, секунды.</param>
    /// <returns><see langword="true"/>, если снимок стоит разослать.</returns>
    public bool ShouldBroadcast(double simTime)
    {
        if (!double.IsFinite(simTime) || simTime < 0.0)
        {
            return false;
        }

        if (_board.Revision == _lastBroadcastRevision)
        {
            return false;
        }

        return double.IsNegativeInfinity(_lastBroadcastSimTime)
            || simTime - _lastBroadcastSimTime >= DrawingBoardRules.MinBroadcastIntervalSeconds - 1e-9;
    }

    /// <summary>Фиксирует факт отправки снимка (для троттлинга широковещания).</summary>
    /// <param name="simTime">Модельное время хоста на момент отправки, секунды.</param>
    public void MarkBroadcast(double simTime)
    {
        _lastBroadcastSimTime = double.IsFinite(simTime) && simTime >= 0.0 ? simTime : _lastBroadcastSimTime;
        _lastBroadcastRevision = _board.Revision;
    }

    /// <summary>Сбрасывает доску в пустое состояние (ревизия растёт, как у обычной очистки).</summary>
    public void Clear() => _board.Clear();

    private DrawingBoardActionResult ApplyCore(int playerId, DrawingBoardAction action)
    {
        int author = Math.Max(0, playerId);
        switch (action.Kind)
        {
            case DrawingBoardActionKind.Stroke:
                DrawingStroke? stroke = action.Stroke;
                if (stroke is null)
                {
                    return Fail(playerId, "stroke_missing");
                }

                // Автор всегда берётся из доверенного источника (сессии), а не из строки действия.
                var authored = new DrawingStroke(stroke.InkIndex, stroke.Points, author);
                if (!_board.TryApplyStroke(authored, out string? strokeError))
                {
                    return Fail(playerId, strokeError ?? "stroke_rejected");
                }

                return new DrawingBoardActionResult(true, null, false, _board.Revision, author);

            case DrawingBoardActionKind.Undo:
                if (!_board.TryUndo(out string? undoError))
                {
                    return Fail(playerId, undoError ?? "nothing_to_undo");
                }

                return new DrawingBoardActionResult(true, null, false, _board.Revision, author);

            case DrawingBoardActionKind.Clear:
                _board.Clear();
                return new DrawingBoardActionResult(true, null, false, _board.Revision, author);

            default:
                return Fail(playerId, "action_unknown");
        }
    }

    private DrawingBoardActionResult Fail(int playerId, string error)
        => new(false, error, false, _board.Revision, Math.Max(0, playerId));
}