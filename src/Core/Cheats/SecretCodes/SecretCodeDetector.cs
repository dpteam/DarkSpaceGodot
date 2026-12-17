using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Cheats.SecretCodes;

/// <summary>Настройки детектора секретных кодов: таймаут буфера и его размер.</summary>
public sealed record SecretCodeDetectorOptions
{
    /// <summary>Сколько секунд без ввода хранится буфер до сброса.</summary>
    public double BufferTimeoutSeconds { get; init; } = 2.0;

    /// <summary>Максимальное число записей в буфере ввода.</summary>
    public int MaxBufferEntries { get; init; } = 64;

    /// <summary>Настройки по умолчанию: таймаут 2 с, буфер 64 записи.</summary>
    public static SecretCodeDetectorOptions Default { get; } = new();
}

/// <summary>Запись буфера ввода: токен и игровое время нажатия.</summary>
/// <param name="Token">Устройство-независимый токен.</param>
/// <param name="GameSeconds">Игровое время нажатия, с.</param>
public readonly record struct SecretInputBufferEntry(SecretInputToken Token, double GameSeconds);

/// <summary>Результат обнаружения кода детектором.</summary>
/// <param name="Code">Определение сработавшего кода.</param>
/// <param name="GameSeconds">Игровое время срабатывания, с.</param>
/// <param name="MatchedTokens">Токены сработавшего кода.</param>
/// <param name="SuppressedByCooldown">
/// Код совпал, но ещё был на перезарядке: ввод потреблён, повторного срабатывания нет.
/// </param>
public sealed record SecretCodeDetection(
    SecretCodeDefinition Code,
    double GameSeconds,
    IReadOnlyList<SecretInputToken> MatchedTokens,
    bool SuppressedByCooldown);

/// <summary>
/// Детерминированный детектор секретных кодов: буфер ввода, таймаут, окна, перезарядки.
/// </summary>
/// <remarks>
/// <para>
/// Детектор не знает про движок, устройства, состояние мира и игрока: он принимает
/// устройство-независимые токены и явное игровое время (<see cref="double"/>, секунды) и
/// возвращает найденные совпадения. Никаких системных часов, случайности и культуры.
/// </para>
/// <para>
/// Время должно быть неубывающим. Если время идёт назад, всё runtime-состояние (буфер,
/// зажатые кнопки, защёлки, перезарядки) сбрасывается — детектор снова начинает с чистого листа.
/// </para>
/// <para>
/// Таймаут буфера: при паузе больше <see cref="SecretCodeDetectorOptions.BufferTimeoutSeconds"/>
/// старые записи выбрасываются, поэтому недонабранная последовательность не «доживает» до
/// следующего ввода. Дополнительно для каждого кода проверяются <see cref="SecretCodeDefinition.MaxStepGapSeconds"/>
/// и <see cref="SecretCodeDefinition.OverallWindowSeconds"/>.
/// </para>
/// <para>
/// Перекрывающиеся коды: если на одном нажатии совпало несколько кодов, выбирается самый длинный
/// (при равенстве — раньше стоящий в каталоге), срабатывает ровно один. После срабатывания
/// последовательности её токены потребляются, но самый длинный собственный суффикс, являющийся
/// началом другого кода, остаётся в буфере — так работают пересекающиеся комбинации.
/// </para>
/// <para>
/// Перезарядка: совпадение во время перезарядки потребляет ввод и возвращает обнаружение с
/// <see cref="SecretCodeDetection.SuppressedByCooldown"/> = <see langword="true"/>, не продлевая перезарядку.
/// </para>
/// <para>
/// Удержания и комбинации: <see cref="Press"/> запоминает момент нажатия; <see cref="Update"/>
/// проверяет удержания (срабатывание в момент достижения порога, один раз до <see cref="Release"/>);
/// комбинации проверяются при нажатии, когда все нужные кнопки зажаты в пределах окна.
/// Повторное нажатие уже зажатой кнопки игнорируется (защита от автоповтора).
/// </para>
/// </remarks>
public sealed class SecretCodeDetector
{
    private readonly SecretCodeCatalog _catalog;
    private readonly SecretCodeDetectorOptions _options;
    private readonly List<SecretInputBufferEntry> _buffer = new();
    private readonly Dictionary<SecretInputToken, double> _held = new();
    private readonly HashSet<string> _latchedCombos = new(StringComparer.Ordinal);
    private readonly HashSet<string> _latchedHolds = new(StringComparer.Ordinal);
    private readonly Dictionary<string, double> _lastTriggered = new(StringComparer.Ordinal);
    private double _lastTime = double.NegativeInfinity;

    /// <summary>Создаёт детектор для каталога и настроек.</summary>
    /// <param name="catalog">Каталог кодов; по умолчанию <see cref="SecretCodeCatalog.Default"/>.</param>
    /// <param name="options">Настройки буфера; по умолчанию <see cref="SecretCodeDetectorOptions.Default"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если настройки буфера некорректны.</exception>
    public SecretCodeDetector(SecretCodeCatalog? catalog = null, SecretCodeDetectorOptions? options = null)
    {
        _catalog = catalog ?? SecretCodeCatalog.Default;
        _options = options ?? SecretCodeDetectorOptions.Default;
        if (!double.IsFinite(_options.BufferTimeoutSeconds) || _options.BufferTimeoutSeconds <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "Таймаут буфера должен быть положительным и конечным.");
        }

        if (_options.MaxBufferEntries < 4 || _options.MaxBufferEntries > 1024)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "Размер буфера должен быть в диапазоне 4..1024.");
        }
    }

    /// <summary>Каталог, с которым работает детектор.</summary>
    public SecretCodeCatalog Catalog => _catalog;

    /// <summary>Настройки детектора.</summary>
    public SecretCodeDetectorOptions Options => _options;

    /// <summary>Текущее число записей в буфере ввода.</summary>
    public int BufferCount => _buffer.Count;

    /// <summary>Возвращает копию буфера ввода (для интерфейса и тестов).</summary>
    /// <returns>Записи буфера от старых к новым.</returns>
    public IReadOnlyList<SecretInputBufferEntry> BufferSnapshot()
    {
        var copy = new List<SecretInputBufferEntry>(_buffer.Count);
        for (int i = 0; i < _buffer.Count; i++)
        {
            copy.Add(_buffer[i]);
        }

        return copy;
    }

    /// <summary>Возвращает список зажатых сейчас кнопок в порядке перечисления токенов.</summary>
    /// <returns>Зажатые кнопки/направления (буквы не удерживаются).</returns>
    public IReadOnlyList<SecretInputToken> HeldTokensSnapshot()
    {
        var result = new List<SecretInputToken>(_held.Count);
        for (SecretInputToken token = SecretInputToken.Up; token <= SecretInputToken.ShoulderRight; token++)
        {
            if (_held.ContainsKey(token))
            {
                result.Add(token);
            }
        }

        return result;
    }

    /// <summary>
    /// Обрабатывает нажатие токена (для букв — символ текста) в игровое время.
    /// </summary>
    /// <param name="token">Токен ввода.</param>
    /// <param name="gameSeconds">Игровое время, с (конечное, неотрицательное, неубывающее).</param>
    /// <returns>Обнаруженный код либо <see langword="null"/>, если совпадения нет или ввод некорректен.</returns>
    public SecretCodeDetection? Press(SecretInputToken token, double gameSeconds)
    {
        if (!SecretCodesJson.IsValidSeconds(gameSeconds) || !SecretInputTokens.IsDefined(token))
        {
            return null;
        }

        if (double.IsFinite(_lastTime) && gameSeconds < _lastTime)
        {
            ResetRuntime();
        }

        _lastTime = gameSeconds;
        PruneBuffer(gameSeconds);

        if (SecretInputTokens.IsLetter(token))
        {
            AppendBuffer(token, gameSeconds);
            return EvaluatePress(gameSeconds);
        }

        if (_held.ContainsKey(token))
        {
            // Автоповтор удерживаемой кнопки не должен ни заполнять буфер, ни сбрасывать момент нажатия.
            return null;
        }

        _held[token] = gameSeconds;
        AppendBuffer(token, gameSeconds);
        return EvaluatePress(gameSeconds);
    }

    /// <summary>
    /// Обрабатывает отпускание кнопки/направления в игровое время. Буквы не удерживаются и игнорируются.
    /// </summary>
    /// <param name="token">Токен ввода.</param>
    /// <param name="gameSeconds">Игровое время, с.</param>
    public void Release(SecretInputToken token, double gameSeconds)
    {
        if (!SecretCodesJson.IsValidSeconds(gameSeconds) || !SecretInputTokens.IsDefined(token))
        {
            return;
        }

        if (SecretInputTokens.IsLetter(token) || !_held.ContainsKey(token))
        {
            return;
        }

        if (double.IsFinite(_lastTime) && gameSeconds < _lastTime)
        {
            ResetRuntime();
            return;
        }

        _lastTime = gameSeconds;
        PruneBuffer(gameSeconds);
        _held.Remove(token);
        ClearLatchesFor(token);
    }

    /// <summary>
    /// Продвигает игровое время: выбрасывает устаревший буфер и проверяет удержания.
    /// </summary>
    /// <param name="gameSeconds">Игровое время, с.</param>
    /// <returns>Список сработавших удержаний в порядке каталога (может быть пустым).</returns>
    public IReadOnlyList<SecretCodeDetection> Update(double gameSeconds)
    {
        if (!SecretCodesJson.IsValidSeconds(gameSeconds))
        {
            return Array.Empty<SecretCodeDetection>();
        }

        if (double.IsFinite(_lastTime) && gameSeconds < _lastTime)
        {
            ResetRuntime();
        }

        _lastTime = gameSeconds;
        PruneBuffer(gameSeconds);

        List<SecretCodeDetection>? results = null;
        for (int i = 0; i < _catalog.All.Count; i++)
        {
            SecretCodeDefinition definition = _catalog.All[i];
            if (definition.Kind != SecretCodeKind.Hold)
            {
                continue;
            }

            SecretInputToken token = definition.Steps[0];
            if (!_held.TryGetValue(token, out double pressTime))
            {
                continue;
            }

            if (_latchedHolds.Contains(definition.Id))
            {
                continue;
            }

            if (gameSeconds - pressTime < definition.HoldSeconds)
            {
                continue;
            }

            _latchedHolds.Add(definition.Id);
            SecretCodeDetection detection = Trigger(definition, gameSeconds);
            results ??= new List<SecretCodeDetection>();
            results.Add(detection);
        }

        return results ?? (IReadOnlyList<SecretCodeDetection>)Array.Empty<SecretCodeDetection>();
    }

    /// <summary>Сбрасывает всё runtime-состояние детектора: буфер, зажатые кнопки, защёлки, перезарядки.</summary>
    public void Reset() => ResetRuntime();

    /// <summary>
    /// Восстанавливает перезарядки из сохранённого состояния на момент игрового времени
    /// (например, после загрузки сейва), чтобы повторный ввод не сработал раньше срока.
    /// </summary>
    /// <param name="state">Состояние секретных кодов.</param>
    /// <param name="gameSeconds">Текущее игровое время, с.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public void RestoreCooldowns(SecretCodesState state, double gameSeconds)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!SecretCodesJson.IsValidSeconds(gameSeconds) || state.Codes is null)
        {
            return;
        }

        for (int i = 0; i < state.Codes.Count; i++)
        {
            SecretCodeStateEntry? entry = state.Codes[i];
            if (entry is null || !double.IsFinite(entry.LastRedeemedAtSeconds))
            {
                continue;
            }

            SecretCodeDefinition? definition = _catalog.Find(entry.CodeId);
            if (definition is null || definition.CooldownSeconds <= 0.0)
            {
                continue;
            }

            double elapsed = gameSeconds - entry.LastRedeemedAtSeconds;
            if (elapsed >= 0.0 && elapsed < definition.CooldownSeconds)
            {
                _lastTriggered[definition.Id] = entry.LastRedeemedAtSeconds;
            }
        }
    }

    private void ResetRuntime()
    {
        _buffer.Clear();
        _held.Clear();
        _latchedCombos.Clear();
        _latchedHolds.Clear();
        _lastTriggered.Clear();
        _lastTime = double.NegativeInfinity;
    }

    private void PruneBuffer(double gameSeconds)
    {
        int remove = 0;
        while (remove < _buffer.Count
            && gameSeconds - _buffer[remove].GameSeconds > _options.BufferTimeoutSeconds)
        {
            remove++;
        }

        if (remove > 0)
        {
            _buffer.RemoveRange(0, remove);
        }
    }

    private void AppendBuffer(SecretInputToken token, double gameSeconds)
    {
        _buffer.Add(new SecretInputBufferEntry(token, gameSeconds));
        int overflow = _buffer.Count - _options.MaxBufferEntries;
        if (overflow > 0)
        {
            _buffer.RemoveRange(0, overflow);
        }
    }

    private SecretCodeDetection? EvaluatePress(double gameSeconds)
    {
        SecretCodeDefinition? best = null;
        int bestIndex = int.MaxValue;
        int bestLength = -1;

        for (int i = 0; i < _catalog.All.Count; i++)
        {
            SecretCodeDefinition definition = _catalog.All[i];
            bool matched = definition.Kind switch
            {
                SecretCodeKind.Sequence or SecretCodeKind.TypedWord => MatchesSequence(definition),
                SecretCodeKind.Combo => MatchesCombo(definition),
                _ => false,
            };

            if (!matched)
            {
                continue;
            }

            int length = definition.Steps.Count;
            if (length > bestLength || (length == bestLength && i < bestIndex))
            {
                best = definition;
                bestIndex = i;
                bestLength = length;
            }
        }

        if (best is null)
        {
            return null;
        }

        if (best.Kind == SecretCodeKind.Combo)
        {
            _latchedCombos.Add(best.Id);
            return Trigger(best, gameSeconds);
        }

        ConsumeMatchedSequence(best);
        return Trigger(best, gameSeconds);
    }

    private bool MatchesSequence(SecretCodeDefinition definition)
    {
        int count = definition.Steps.Count;
        if (_buffer.Count < count)
        {
            return false;
        }

        int start = _buffer.Count - count;
        double firstTime = _buffer[start].GameSeconds;
        double previousTime = firstTime;
        for (int i = 0; i < count; i++)
        {
            SecretInputBufferEntry entry = _buffer[start + i];
            if (entry.Token != definition.Steps[i])
            {
                return false;
            }

            if (i > 0)
            {
                double gap = entry.GameSeconds - previousTime;
                if (gap > definition.MaxStepGapSeconds)
                {
                    return false;
                }

                previousTime = entry.GameSeconds;
            }
        }

        double span = previousTime - firstTime;
        return span >= 0.0 && span <= definition.OverallWindowSeconds;
    }

    private bool MatchesCombo(SecretCodeDefinition definition)
    {
        if (_latchedCombos.Contains(definition.Id))
        {
            return false;
        }

        double minTime = double.PositiveInfinity;
        double maxTime = double.NegativeInfinity;
        for (int i = 0; i < definition.Steps.Count; i++)
        {
            if (!_held.TryGetValue(definition.Steps[i], out double pressTime))
            {
                return false;
            }

            if (pressTime < minTime)
            {
                minTime = pressTime;
            }

            if (pressTime > maxTime)
            {
                maxTime = pressTime;
            }
        }

        return maxTime - minTime <= definition.ComboWindowSeconds;
    }

    private void ConsumeMatchedSequence(SecretCodeDefinition definition)
    {
        int count = definition.Steps.Count;
        int start = _buffer.Count - count;
        var matched = new SecretInputBufferEntry[count];
        for (int i = 0; i < count; i++)
        {
            matched[i] = _buffer[start + i];
        }

        _buffer.RemoveRange(start, count);

        // Оставляем в буфере самый длинный собственный суффикс, который является началом
        // другого кода каталога: так пересекающиеся последовательности продолжают работать.
        int overlap = LongestOverlap(definition);
        if (overlap > 0)
        {
            for (int i = count - overlap; i < count; i++)
            {
                _buffer.Add(matched[i]);
            }

            int overflow = _buffer.Count - _options.MaxBufferEntries;
            if (overflow > 0)
            {
                _buffer.RemoveRange(0, overflow);
            }
        }
    }

    private int LongestOverlap(SecretCodeDefinition matched)
    {
        int count = matched.Steps.Count;
        for (int overlap = count - 1; overlap >= 1; overlap--)
        {
            for (int c = 0; c < _catalog.All.Count; c++)
            {
                SecretCodeDefinition candidate = _catalog.All[c];
                if (ReferenceEquals(candidate, matched))
                {
                    continue;
                }

                if (candidate.Kind != SecretCodeKind.Sequence && candidate.Kind != SecretCodeKind.TypedWord)
                {
                    continue;
                }

                if (candidate.Steps.Count <= overlap)
                {
                    continue;
                }

                bool same = true;
                for (int j = 0; j < overlap; j++)
                {
                    if (matched.Steps[count - overlap + j] != candidate.Steps[j])
                    {
                        same = false;
                        break;
                    }
                }

                if (same)
                {
                    return overlap;
                }
            }
        }

        return 0;
    }

    private SecretCodeDetection Trigger(SecretCodeDefinition definition, double gameSeconds)
    {
        bool suppressed = false;
        if (definition.CooldownSeconds > 0.0
            && _lastTriggered.TryGetValue(definition.Id, out double last)
            && gameSeconds - last < definition.CooldownSeconds)
        {
            suppressed = true;
        }
        else
        {
            _lastTriggered[definition.Id] = gameSeconds;
        }

        return new SecretCodeDetection(
            definition,
            gameSeconds,
            SecretInputTokens.CopySteps(definition.Steps),
            suppressed);
    }

    private void ClearLatchesFor(SecretInputToken token)
    {
        for (int i = 0; i < _catalog.All.Count; i++)
        {
            SecretCodeDefinition definition = _catalog.All[i];
            if (definition.Kind == SecretCodeKind.Combo)
            {
                if (ContainsToken(definition.Steps, token))
                {
                    _latchedCombos.Remove(definition.Id);
                }
            }
            else if (definition.Kind == SecretCodeKind.Hold && definition.Steps[0] == token)
            {
                _latchedHolds.Remove(definition.Id);
            }
        }
    }

    private static bool ContainsToken(IReadOnlyList<SecretInputToken> steps, SecretInputToken token)
    {
        for (int i = 0; i < steps.Count; i++)
        {
            if (steps[i] == token)
            {
                return true;
            }
        }

        return false;
    }
}
