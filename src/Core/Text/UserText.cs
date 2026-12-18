using System;
using System.Text;

namespace DarkSpace.Core.Text;

/// <summary>
/// Пользовательский или системный текст с состоянием модерации (порт <c>UserString</c> из
/// DarkSpaceXna). Модель чистая: без Godot, без сети и без зависимости от времени/случайности.
/// </summary>
/// <remarks>
/// <para>
/// Текст создаётся конструктором из строки и считается проверенным (системный/доверенный),
/// пользовательский ввод приходит через <see cref="SetUserString"/> и требует проверки.
/// Пока проверка идёт, <see cref="GetDisplayText"/> отдаёт заглушку; отцензурированный текст
/// не хранится и не сериализуется — вместо него тоже заглушка.
/// </para>
/// <para>
/// Сериализация: байт флагов (bit0 — проверено, bit1 — отцензурировано), затем UTF-8 текст,
/// если текст не отцензурирован. Для отцензурированного текста байтов текста нет.
/// </para>
/// </remarks>
public sealed class UserText
{
    /// <summary>Бит 0 флагов: текст проверен модерацией.</summary>
    public const byte VerifiedFlag = 1 << 0;

    /// <summary>Бит 1 флагов: текст отцензурирован и скрыт.</summary>
    public const byte CensoredFlag = 1 << 1;

    /// <summary>Заглушка вместо текста, пока идёт проверка.</summary>
    public const string PendingPlaceholder = "<проверяется>";

    /// <summary>Заглушка вместо отцензурированного текста.</summary>
    public const string CensoredPlaceholder = "<скрыто>";

    private readonly object _sync = new();
    private string _text;
    private ITextModerationChecker? _pendingChecker;

    // Номер версии проверки: ответ устаревшего запроса не должен менять новый текст.
    private int _checkVersion;

    /// <summary>
    /// Создаёт проверенный текст (системный или уже подтверждённый модерацией).
    /// </summary>
    /// <param name="text">Текст; <see langword="null"/> трактуется как пустая строка.</param>
    public UserText(string? text)
    {
        _text = text ?? string.Empty;
        IsVerified = true;
    }

    private UserText(string text, bool verified, bool censored)
    {
        _text = censored ? string.Empty : text;
        IsVerified = verified;
        IsCensored = censored;
    }

    /// <summary>
    /// Исходный текст без заглушек. У отцензурированного текста всегда пустой.
    /// </summary>
    public string Text
    {
        get
        {
            lock (_sync)
            {
                return _text;
            }
        }
    }

    /// <summary>Текст проверен модерацией (или создан как системный).</summary>
    public bool IsVerified { get; private set; }

    /// <summary>Текст отклонён модерацией: он стёрт и показывается заглушкой.</summary>
    public bool IsCensored { get; private set; }

    /// <summary>Идёт ли прямо сейчас асинхронная проверка.</summary>
    public bool IsCheckInProgress
    {
        get
        {
            lock (_sync)
            {
                return _pendingChecker is not null;
            }
        }
    }

    /// <summary>Флаги сериализации: bit0 — <see cref="IsVerified"/>, bit1 — <see cref="IsCensored"/>.</summary>
    public byte Flags
    {
        get
        {
            byte flags = 0;
            if (IsVerified)
            {
                flags |= VerifiedFlag;
            }

            if (IsCensored)
            {
                flags |= CensoredFlag;
            }

            return flags;
        }
    }

    /// <summary>
    /// Текст для записи в поток: у отцензурированного текста — пустая строка, чтобы содержимое
    /// не попадало в сейв/сеть.
    /// </summary>
    public string SerializedText => IsCensored ? string.Empty : Text;

    /// <summary>
    /// Задаёт пользовательский текст: он сбрасывает проверку и цензуру и требует модерации.
    /// </summary>
    /// <remarks>
    /// Пустой или пробельный текст модерировать нечего — он сразу считается проверенным.
    /// Незавершённая проверка прежнего текста отменяется.
    /// </remarks>
    /// <param name="text">Новый текст; <see langword="null"/> трактуется как пустая строка.</param>
    public void SetUserString(string? text)
    {
        string value = text ?? string.Empty;
        bool verified = string.IsNullOrWhiteSpace(value);
        ITextModerationChecker? pending = ReplaceText(value, verified);
        pending?.EndCheck(this);
    }

    /// <summary>
    /// Задаёт системный (доверенный) текст: он сразу проверен, цензура снимается.
    /// </summary>
    /// <param name="text">Новый текст; <see langword="null"/> трактуется как пустая строка.</param>
    public void SetSystemString(string? text)
    {
        ITextModerationChecker? pending = ReplaceText(text ?? string.Empty, verified: true);
        pending?.EndCheck(this);
    }

    /// <summary>
    /// Запускает асинхронную проверку пользовательского текста.
    /// </summary>
    /// <param name="checker">Проверяющий; <see langword="null"/> не допускается.</param>
    /// <returns>
    /// <see langword="true"/>, если проверка начата. <see langword="false"/>, если текст уже
    /// проверен/отцензурирован/пуст, проверка уже идёт или сервис офлайн.
    /// </returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="checker"/> равен <see langword="null"/>.</exception>
    public bool BeginCheck(ITextModerationChecker checker)
    {
        ArgumentNullException.ThrowIfNull(checker);

        int version;
        lock (_sync)
        {
            if (IsVerified || IsCensored || _text.Length == 0 || !checker.IsOnline || _pendingChecker is not null)
            {
                return false;
            }

            version = ++_checkVersion;
            _pendingChecker = checker;
        }

        // Callback может прийти из другого потока: результат применяется под замком.
        checker.BeginCheck(this, result => ApplyModerationResult(version, checker, result));
        return true;
    }

    /// <summary>
    /// Отменяет текущую проверку: поздний вердикт будет проигнорирован.
    /// </summary>
    public void EndCheck()
    {
        ITextModerationChecker? pending;
        lock (_sync)
        {
            pending = _pendingChecker;
            if (pending is null)
            {
                return;
            }

            _pendingChecker = null;
            _checkVersion++;
        }

        pending.EndCheck(this);
    }

    /// <summary>
    /// Текст для показа в UI: заглушка при цензуре и во время проверки, иначе сам текст.
    /// </summary>
    /// <returns>Текст или константная заглушка.</returns>
    public string GetDisplayText()
    {
        lock (_sync)
        {
            if (IsCensored)
            {
                return CensoredPlaceholder;
            }

            if (!IsVerified && _pendingChecker is not null)
            {
                return PendingPlaceholder;
            }

            return _text;
        }
    }

    /// <summary>
    /// Можно ли сейчас править текст.
    /// </summary>
    /// <remarks>
    /// Проверенный (системный) текст правится свободно, пользовательский — только пока модерация
    /// офлайн: при доступном сервисе правка блокируется до вердикта, чтобы не менять текст под
    /// проверкой. Отцензурированный текст не редактируется.
    /// </remarks>
    /// <param name="checker">
    /// Проверяющий, который будет запущен (необязателен): <see langword="null"/> или офлайн-проверяющий
    /// означают офлайн-режим.
    /// </param>
    public bool IsEditable(ITextModerationChecker? checker = null)
    {
        lock (_sync)
        {
            if (IsCensored)
            {
                return false;
            }

            if (IsVerified)
            {
                return true;
            }

            return _pendingChecker is null && checker is not { IsOnline: true };
        }
    }

    /// <summary>
    /// Восстанавливает модель из флагов и текста.
    /// </summary>
    /// <param name="flags">Флаги: bit0 — проверено, bit1 — отцензурировано; прочие биты игнорируются.</param>
    /// <param name="text">Текст; для отцензурированного игнорируется и не сохраняется.</param>
    /// <returns>Восстановленная модель.</returns>
    public static UserText FromFlags(byte flags, string? text)
    {
        bool censored = (flags & CensoredFlag) != 0;
        bool verified = (flags & VerifiedFlag) != 0;
        return new UserText(text ?? string.Empty, verified, censored);
    }

    /// <summary>
    /// Сериализует модель: байт флагов, затем UTF-8 текст (только если текст не отцензурирован).
    /// </summary>
    /// <returns>Байты в стабильном порядке; результат детерминирован.</returns>
    public byte[] ToBytes()
    {
        string payload = SerializedText;
        int length = Encoding.UTF8.GetByteCount(payload);
        var bytes = new byte[1 + length];
        bytes[0] = Flags;
        if (length > 0)
        {
            Encoding.UTF8.GetBytes(payload, 0, payload.Length, bytes, 1);
        }

        return bytes;
    }

    /// <summary>
    /// Читает модель, записанную <see cref="ToBytes"/>.
    /// </summary>
    /// <param name="data">Байты: минимум один байт флагов.</param>
    /// <returns>Восстановленная модель.</returns>
    /// <exception cref="ArgumentException">Если данных нет (пустой массив).</exception>
    public static UserText FromBytes(ReadOnlySpan<byte> data)
    {
        if (data.Length == 0)
        {
            throw new ArgumentException("Нужен хотя бы байт флагов.", nameof(data));
        }

        string text = data.Length == 1 ? string.Empty : Encoding.UTF8.GetString(data[1..]);
        return FromFlags(data[0], text);
    }

    /// <summary>Заменяет текст под замком и сбрасывает незавершённую проверку.</summary>
    private ITextModerationChecker? ReplaceText(string text, bool verified)
    {
        lock (_sync)
        {
            ITextModerationChecker? pending = _pendingChecker;
            _pendingChecker = null;
            _checkVersion++;
            _text = text;
            IsVerified = verified;
            IsCensored = false;
            return pending;
        }
    }

    private void ApplyModerationResult(int version, ITextModerationChecker checker, TextModerationResult result)
    {
        lock (_sync)
        {
            // Устаревший или отменённый ответ не должен трогать новый текст.
            if (version != _checkVersion || !ReferenceEquals(_pendingChecker, checker))
            {
                return;
            }

            _pendingChecker = null;
            if (result.Censored)
            {
                IsCensored = true;
                IsVerified = false;
                _text = string.Empty;
            }
            else if (result.Verified)
            {
                IsVerified = true;
            }
        }
    }
}
