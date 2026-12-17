using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Cheats.SecretCodes;

/// <summary>
/// Каталог классических секретных кодов и комбинаций: определения, поиск и валидация.
/// </summary>
/// <remarks>
/// <para>
/// Каталог по умолчанию (<see cref="Default"/>) содержит коды всех четырёх типов ввода
/// (Sequence, TypedWord, Hold, Combo) и все виды эффектов-контрактов. Конструктор проверяет
/// каждое определение и бросает <see cref="ArgumentException"/>, если каталог противоречив
/// (дубликаты id, пустые шаги, некорректные тайминги, Combo с повторами и т.п.).
/// </para>
/// <para>
/// Каталог детерминирован: порядок определений фиксирован и используется как тай-брейкер
/// при одновременном совпадении нескольких кодов. Никаких сидов/случайности/часов здесь нет.
/// </para>
/// </remarks>
public sealed class SecretCodeCatalog
{
    /// <summary>Максимальная длина идентификатора кода/эффекта.</summary>
    public const int MaxIdLength = SecretCodesJson.MaxCodeIdLength;

    /// <summary>Максимальная длина названия кода.</summary>
    public const int MaxTitleLength = 80;

    /// <summary>Максимальная длина описания/подсказки.</summary>
    public const int MaxTextLength = 240;

    /// <summary>Максимальное число шагов в одном коде.</summary>
    public const int MaxSteps = 32;

    /// <summary>Сколько найденных кодов открывает общие подсказки для оставшихся.</summary>
    public const int HintRevealThreshold = 2;

    private static readonly SecretCodeCatalog DefaultCatalog = new(BuildDefaultDefinitions());

    private readonly SecretCodeDefinition[] _all;
    private readonly Dictionary<string, int> _indexById;
    private readonly string[] _canonicalIds;
    private readonly string[] _effectKeys;

    /// <summary>Каталог по умолчанию с классическими кодами Dark Space.</summary>
    public static SecretCodeCatalog Default => DefaultCatalog;

    /// <summary>Создаёт каталог из определений, проверяя их корректность и уникальность.</summary>
    /// <param name="definitions">Определения кодов в порядке приоритета.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="definitions"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Если какое-либо определение или каталог в целом некорректны.</exception>
    public SecretCodeCatalog(IEnumerable<SecretCodeDefinition> definitions)
    {
        ArgumentNullException.ThrowIfNull(definitions);

        var list = new List<SecretCodeDefinition>();
        var errors = new List<string>();
        foreach (SecretCodeDefinition? definition in definitions)
        {
            if (definition is null)
            {
                errors.Add("Определение кода не может быть null.");
                continue;
            }

            IReadOnlyList<string> definitionErrors = ValidateDefinition(definition);
            if (definitionErrors.Count > 0)
            {
                string id = string.IsNullOrWhiteSpace(definition.Id) ? "<без id>" : definition.Id;
                foreach (string error in definitionErrors)
                {
                    errors.Add(id + ": " + error);
                }

                continue;
            }

            list.Add(CloneDefinition(definition));
        }

        if (errors.Count > 0)
        {
            throw new ArgumentException("Некорректный каталог секретных кодов: " + string.Join("; ", errors));
        }

        _all = list.ToArray();
        _indexById = new Dictionary<string, int>(_all.Length, StringComparer.OrdinalIgnoreCase);
        _canonicalIds = new string[_all.Length];
        for (int i = 0; i < _all.Length; i++)
        {
            SecretCodeDefinition definition = _all[i];
            if (_indexById.ContainsKey(definition.Id))
            {
                throw new ArgumentException("Дублирующийся идентификатор секретного кода: " + definition.Id + ".");
            }

            _indexById[definition.Id] = i;
            _canonicalIds[i] = definition.Id;
        }

        var effectKeys = new List<string>();
        var seenEffects = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < _all.Length; i++)
        {
            string key = _all[i].Effect.Key;
            if (seenEffects.Add(key))
            {
                effectKeys.Add(key);
            }
        }

        _effectKeys = effectKeys.ToArray();
    }

    /// <summary>Все определения в порядке каталога.</summary>
    public IReadOnlyList<SecretCodeDefinition> All => _all;

    /// <summary>Канонические идентификаторы в порядке каталога.</summary>
    public IReadOnlyList<string> CanonicalIds => _canonicalIds;

    /// <summary>Уникальные ключи эффектов в порядке первого появления в каталоге.</summary>
    public IReadOnlyList<string> EffectKeys => _effectKeys;

    /// <summary>Число определений в каталоге.</summary>
    public int Count => _all.Length;

    /// <summary>Находит определение по идентификатору без учёта регистра и пробелов по краям.</summary>
    /// <param name="id">Идентификатор кода (может быть <see langword="null"/>).</param>
    /// <returns>Определение либо <see langword="null"/>.</returns>
    public SecretCodeDefinition? Find(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        return _indexById.TryGetValue(id.Trim(), out int index) ? _all[index] : null;
    }

    /// <summary>Возвращает определение по идентификатору или бросает исключение.</summary>
    /// <param name="id">Идентификатор кода.</param>
    /// <returns>Определение из каталога.</returns>
    /// <exception cref="KeyNotFoundException">Если код не найден.</exception>
    public SecretCodeDefinition Require(string? id)
    {
        SecretCodeDefinition? definition = Find(id);
        if (definition is null)
        {
            throw new KeyNotFoundException("Секретный код не найден в каталоге: " + (id ?? "<null>") + ".");
        }

        return definition;
    }

    /// <summary>Возвращает индекс определения в каталоге (или -1).</summary>
    /// <param name="id">Идентификатор кода (может быть <see langword="null"/>).</param>
    /// <returns>Индекс в <see cref="All"/> либо -1.</returns>
    public int IndexOf(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return -1;
        }

        return _indexById.TryGetValue(id.Trim(), out int index) ? index : -1;
    }

    /// <summary>Возвращает канонический идентификатор либо пустую строку для неизвестного кода.</summary>
    /// <param name="id">Исходный идентификатор (может быть <see langword="null"/>).</param>
    /// <returns>Канонический id из каталога либо <see cref="string.Empty"/>.</returns>
    public string NormalizeId(string? id)
    {
        int index = IndexOf(id);
        return index >= 0 ? _canonicalIds[index] : string.Empty;
    }

    /// <summary>Проверяет, есть ли код с таким идентификатором.</summary>
    /// <param name="id">Идентификатор кода (может быть <see langword="null"/>).</param>
    /// <returns><see langword="true"/>, если код есть в каталоге.</returns>
    public bool Contains(string? id) => IndexOf(id) >= 0;

    /// <summary>Возвращает определения указанного типа в порядке каталога.</summary>
    /// <param name="kind">Тип ввода.</param>
    /// <returns>Непустой или пустой список определений.</returns>
    public IReadOnlyList<SecretCodeDefinition> ForKind(SecretCodeKind kind)
    {
        var result = new List<SecretCodeDefinition>();
        for (int i = 0; i < _all.Length; i++)
        {
            if (_all[i].Kind == kind)
            {
                result.Add(_all[i]);
            }
        }

        return result;
    }

    /// <summary>Проверяет допустимость стабильного идентификатора кода/эффекта.</summary>
    /// <param name="id">Проверяемая строка.</param>
    /// <returns><see langword="true"/>, если строка непустая, не длиннее лимита и состоит из a-z, 0-9, '-', '_', '.'.</returns>
    public static bool IsValidId(string? id)
    {
        if (string.IsNullOrEmpty(id) || id.Length > MaxIdLength)
        {
            return false;
        }

        for (int i = 0; i < id.Length; i++)
        {
            char c = id[i];
            bool letter = c >= 'a' && c <= 'z';
            bool digit = c >= '0' && c <= '9';
            bool separator = c == '-' || c == '_' || c == '.';
            if (!letter && !digit && !separator)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Проверяет одно определение и возвращает список проблем (пустой — корректно).</summary>
    /// <param name="definition">Проверяемое определение.</param>
    /// <returns>Список текстовых описаний ошибок.</returns>
    public static IReadOnlyList<string> ValidateDefinition(SecretCodeDefinition? definition)
    {
        var errors = new List<string>();
        if (definition is null)
        {
            errors.Add("Определение не может быть null.");
            return errors;
        }

        if (!IsValidId(definition.Id))
        {
            errors.Add("Некорректный id кода (нужны a-z, 0-9, '-', '_', '.', не длиннее 64 символов).");
        }

        if (string.IsNullOrWhiteSpace(definition.Title) || definition.Title.Length > MaxTitleLength)
        {
            errors.Add("Название кода обязательно и не длиннее 80 символов.");
        }

        if (string.IsNullOrWhiteSpace(definition.Description) || definition.Description.Length > MaxTextLength)
        {
            errors.Add("Описание кода обязательно и не длиннее 240 символов.");
        }

        if (string.IsNullOrWhiteSpace(definition.Hint) || definition.Hint.Length > MaxTextLength)
        {
            errors.Add("Подсказка кода обязательна и не длиннее 240 символов.");
        }

        if (!Enum.IsDefined(typeof(SecretCodeKind), definition.Kind) || definition.Kind == SecretCodeKind.Unknown)
        {
            errors.Add("Неизвестный тип кода.");
        }

        if (definition.Effect is null)
        {
            errors.Add("Эффект кода не задан.");
        }
        else
        {
            if (!Enum.IsDefined(typeof(SecretEffectKind), definition.Effect.Kind)
                || definition.Effect.Kind == SecretEffectKind.None)
            {
                errors.Add("Неизвестный или пустой тип эффекта.");
            }

            if (!IsValidId(definition.Effect.Key))
            {
                errors.Add("Некорректный ключ эффекта.");
            }

            if (string.IsNullOrWhiteSpace(definition.Effect.Summary))
            {
                errors.Add("Описание эффекта обязательно.");
            }
        }

        if (!double.IsFinite(definition.CooldownSeconds) || definition.CooldownSeconds < 0.0)
        {
            errors.Add("Перезарядка должна быть конечной и неотрицательной.");
        }

        IReadOnlyList<SecretInputToken>? steps = definition.Steps;
        if (steps is null || steps.Count == 0)
        {
            errors.Add("Шаги кода не заданы.");
            return errors;
        }

        if (steps.Count > MaxSteps)
        {
            errors.Add("Слишком много шагов кода (максимум 32).");
        }

        for (int i = 0; i < steps.Count; i++)
        {
            if (!SecretInputTokens.IsDefined(steps[i]))
            {
                errors.Add("Шаг содержит некорректный токен.");
            }
        }

        switch (definition.Kind)
        {
            case SecretCodeKind.Sequence:
            case SecretCodeKind.TypedWord:
                if (steps.Count < 2)
                {
                    errors.Add("Последовательность/слово должны состоять минимум из двух шагов.");
                }

                if (definition.Kind == SecretCodeKind.TypedWord)
                {
                    for (int i = 0; i < steps.Count; i++)
                    {
                        if (!SecretInputTokens.IsLetter(steps[i]))
                        {
                            errors.Add("Текстовое слово может содержать только буквы A..Z.");
                            break;
                        }
                    }
                }

                if (!double.IsFinite(definition.MaxStepGapSeconds) || definition.MaxStepGapSeconds <= 0.0)
                {
                    errors.Add("Максимальная пауза между шагами должна быть положительной и конечной.");
                }

                if (!double.IsFinite(definition.OverallWindowSeconds) || definition.OverallWindowSeconds <= 0.0
                    || definition.OverallWindowSeconds < definition.MaxStepGapSeconds)
                {
                    errors.Add("Общее окно должно быть конечным, положительным и не меньше паузы между шагами.");
                }

                break;
            case SecretCodeKind.Hold:
                if (steps.Count != 1)
                {
                    errors.Add("Удержание должно содержать ровно одну кнопку.");
                }
                else if (SecretInputTokens.IsLetter(steps[0]))
                {
                    errors.Add("Удержание буквы не поддерживается: нужна кнопка/направление.");
                }

                if (!double.IsFinite(definition.HoldSeconds) || definition.HoldSeconds <= 0.0
                    || definition.HoldSeconds > 60.0)
                {
                    errors.Add("Время удержания должно быть в диапазоне (0, 60] секунд.");
                }

                break;
            case SecretCodeKind.Combo:
                if (steps.Count < 2)
                {
                    errors.Add("Комбинация должна содержать минимум две кнопки.");
                }

                for (int i = 0; i < steps.Count; i++)
                {
                    SecretInputToken token = steps[i];
                    if (SecretInputTokens.IsLetter(token))
                    {
                        errors.Add("Комбинация не может содержать буквы: только кнопки/направления.");
                        break;
                    }

                    for (int j = 0; j < i; j++)
                    {
                        if (steps[j] == token)
                        {
                            errors.Add("Комбинация не может содержать повторяющиеся кнопки.");
                            i = steps.Count;
                            break;
                        }
                    }
                }

                if (!double.IsFinite(definition.ComboWindowSeconds) || definition.ComboWindowSeconds <= 0.0
                    || definition.ComboWindowSeconds > 5.0)
                {
                    errors.Add("Окно комбинации должно быть в диапазоне (0, 5] секунд.");
                }

                break;
        }

        return errors;
    }

    private static SecretCodeDefinition CloneDefinition(SecretCodeDefinition source) => new()
    {
        Id = source.Id,
        Title = source.Title.Trim(),
        Description = source.Description.Trim(),
        Kind = source.Kind,
        Steps = SecretInputTokens.CopySteps(source.Steps),
        Effect = source.Effect with
        {
            Key = source.Effect.Key,
            Summary = source.Effect.Summary.Trim(),
        },
        Hint = source.Hint.Trim(),
        MaxStepGapSeconds = source.MaxStepGapSeconds,
        OverallWindowSeconds = source.OverallWindowSeconds,
        CooldownSeconds = source.CooldownSeconds,
        HoldSeconds = source.HoldSeconds,
        ComboWindowSeconds = source.ComboWindowSeconds,
    };

    private static SecretInputToken[] Letters(string word)
    {
        var tokens = new SecretInputToken[word.Length];
        for (int i = 0; i < word.Length; i++)
        {
            tokens[i] = SecretInputTokens.ForLetter(word[i]);
        }

        return tokens;
    }

    private static SecretCodeDefinition[] BuildDefaultDefinitions()
    {
        var one = new[]
        {
            SecretInputToken.Up,
            SecretInputToken.Up,
            SecretInputToken.Down,
            SecretInputToken.Down,
            SecretInputToken.Left,
            SecretInputToken.Right,
            SecretInputToken.Left,
            SecretInputToken.Right,
            SecretInputToken.Confirm,
            SecretInputToken.Cancel,
        };

        var downRightConfirm = new[]
        {
            SecretInputToken.Down,
            SecretInputToken.Right,
            SecretInputToken.Confirm,
        };

        var shoulderChord = new[]
        {
            SecretInputToken.ShoulderLeft,
            SecretInputToken.ShoulderRight,
        };

        var confirmCancel = new[]
        {
            SecretInputToken.Confirm,
            SecretInputToken.Cancel,
        };

        return new[]
        {
            new SecretCodeDefinition
            {
                Id = "konami",
                Title = "Код Конами",
                Description = "Классическая последовательность из старых игровых журналов.",
                Kind = SecretCodeKind.Sequence,
                Steps = one,
                Effect = new SecretEffectDefinition(
                    SecretEffectKind.UiTheme,
                    "theme_arcade_crt",
                    "Ретро-тема интерфейса «Аркадный CRT».",
                    DisablesAchievements: false),
                Hint = "↑ ↑ ↓ ↓ ← → ← → … а дальше — две кнопки, как в старых журналах.",
                MaxStepGapSeconds = 1.2,
                OverallWindowSeconds = 9.0,
                CooldownSeconds = 3.0,
            },
            new SecretCodeDefinition
            {
                Id = "missingno",
                Title = "MISSINGNO",
                Description = "Слово-глюк, которого не должно было быть в списке существ.",
                Kind = SecretCodeKind.TypedWord,
                Steps = Letters("MISSINGNO"),
                Effect = new SecretEffectDefinition(
                    SecretEffectKind.SpawnToy,
                    "toy_missingno",
                    "Игрушка-глюк для песочницы (контракт спавна).",
                    DisablesAchievements: true),
                Hint = "Девять букв, которых не должно было быть в списке существ.",
                MaxStepGapSeconds = 1.5,
                OverallWindowSeconds = 12.0,
                CooldownSeconds = 5.0,
            },
            new SecretCodeDefinition
            {
                Id = "iddqd",
                Title = "IDDQD",
                Description = "Четыре буквы, которые когда-то делали бессмертным.",
                Kind = SecretCodeKind.TypedWord,
                Steps = Letters("IDDQD"),
                Effect = new SecretEffectDefinition(
                    SecretEffectKind.DebugOverlayToggle,
                    "overlay_debug",
                    "Переключатель отладочного оверлея.",
                    DisablesAchievements: true),
                Hint = "Четыре буквы, которые когда-то делали бессмертным.",
                MaxStepGapSeconds = 1.5,
                OverallWindowSeconds = 8.0,
                CooldownSeconds = 2.0,
            },
            new SecretCodeDefinition
            {
                Id = "idkfa",
                Title = "IDKFA",
                Description = "Ещё четыре буквы с тем же началом: всё и сразу.",
                Kind = SecretCodeKind.TypedWord,
                Steps = Letters("IDKFA"),
                Effect = new SecretEffectDefinition(
                    SecretEffectKind.SandboxFlag,
                    "sandbox.full_kit",
                    "Флаг песочницы «полный набор» (контракт для песочницы).",
                    DisablesAchievements: true),
                Hint = "Ещё четыре буквы с тем же началом: всё и сразу.",
                MaxStepGapSeconds = 1.5,
                OverallWindowSeconds = 8.0,
                CooldownSeconds = 2.0,
            },
            new SecretCodeDefinition
            {
                Id = "xyzzy",
                Title = "XYZZY",
                Description = "Пять букв, которые говорят в пустой комнате.",
                Kind = SecretCodeKind.TypedWord,
                Steps = Letters("XYZZY"),
                Effect = new SecretEffectDefinition(
                    SecretEffectKind.SecretMessage,
                    "msg_xyzzy",
                    "«Ничего не происходит. Совсем ничего.»",
                    DisablesAchievements: false),
                Hint = "Пять букв, которые говорят в пустой комнате.",
                MaxStepGapSeconds = 1.5,
                OverallWindowSeconds = 8.0,
                CooldownSeconds = 2.0,
            },
            new SecretCodeDefinition
            {
                Id = "select_hold",
                Title = "Упрямый SELECT",
                Description = "Задержите SELECT, и терминал сделает вид, что так и было.",
                Kind = SecretCodeKind.Hold,
                Steps = new[] { SecretInputToken.Select },
                Effect = new SecretEffectDefinition(
                    SecretEffectKind.UiTheme,
                    "theme_amber_terminal",
                    "Тема интерфейса «Янтарный терминал».",
                    DisablesAchievements: false),
                Hint = "Задержите SELECT… говорят, терминал так и не выключается.",
                HoldSeconds = 2.0,
                CooldownSeconds = 4.0,
            },
            new SecretCodeDefinition
            {
                Id = "start_hold",
                Title = "Долгий старт",
                Description = "START, который никто не отпускает три секунды.",
                Kind = SecretCodeKind.Hold,
                Steps = new[] { SecretInputToken.Start },
                Effect = new SecretEffectDefinition(
                    SecretEffectKind.SandboxFlag,
                    "sandbox.toy_spawner",
                    "Флаг песочницы «спавнер игрушек» (контракт для песочницы).",
                    DisablesAchievements: true),
                Hint = "START, который никто не отпускает три секунды.",
                HoldSeconds = 3.0,
                CooldownSeconds = 5.0,
            },
            new SecretCodeDefinition
            {
                Id = "shoulder_chord",
                Title = "Хор плеч",
                Description = "Два плечевых рычага одновременно — и линзы ловят свет.",
                Kind = SecretCodeKind.Combo,
                Steps = shoulderChord,
                Effect = new SecretEffectDefinition(
                    SecretEffectKind.Cosmetic,
                    "secret_visor_moth",
                    "Косметика: визор мотылька (ключ каталога секретной косметики).",
                    DisablesAchievements: false),
                Hint = "Два плечевых рычага одновременно — и линзы ловят свет.",
                ComboWindowSeconds = 0.25,
                CooldownSeconds = 2.0,
            },
            new SecretCodeDefinition
            {
                Id = "down_right_confirm",
                Title = "Бросок вправо-вниз",
                Description = "Вниз, вправо, подтвердить — как бросок в старой аркаде.",
                Kind = SecretCodeKind.Sequence,
                Steps = downRightConfirm,
                Effect = new SecretEffectDefinition(
                    SecretEffectKind.SpawnToy,
                    "toy_paper_ship",
                    "Бумажный кораблик для песочницы (контракт спавна).",
                    DisablesAchievements: true),
                Hint = "Вниз, вправо, подтвердить — как бросок в старой аркаде.",
                MaxStepGapSeconds = 0.8,
                OverallWindowSeconds = 2.0,
                CooldownSeconds = 2.0,
            },
            new SecretCodeDefinition
            {
                Id = "confirm_cancel_combo",
                Title = "Да и нет",
                Description = "A и B нажаты одновременно. Древние не одобряют.",
                Kind = SecretCodeKind.Combo,
                Steps = confirmCancel,
                Effect = new SecretEffectDefinition(
                    SecretEffectKind.SecretMessage,
                    "msg_ab",
                    "«A и B нажаты одновременно. Древние не одобряют.»",
                    DisablesAchievements: false),
                Hint = "Согласие и отказ в один миг.",
                ComboWindowSeconds = 0.15,
                CooldownSeconds = 3.0,
            },
        };
    }
}
