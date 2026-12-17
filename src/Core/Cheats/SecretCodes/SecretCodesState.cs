using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.Cheats.SecretCodes;

/// <summary>Запись состояния об одном найденном/использованном секретном коде.</summary>
public sealed class SecretCodeStateEntry
{
    /// <summary>Канонический идентификатор кода из каталога.</summary>
    public string CodeId { get; set; } = string.Empty;

    /// <summary>Сколько раз код был успешно применён (>= 1).</summary>
    public int RedeemCount { get; set; }

    /// <summary>Игровое время первого успешного применения, с.</summary>
    public double FirstRedeemedAtSeconds { get; set; }

    /// <summary>Игровое время последнего успешного применения, с.</summary>
    public double LastRedeemedAtSeconds { get; set; }
}

/// <summary>Результат применения кода к состоянию (до нормализации).</summary>
/// <param name="FirstDiscovery">Код найден впервые.</param>
/// <param name="ToggleEnabled">Новое состояние переключателя (true для непереключаемых эффектов).</param>
public readonly record struct SecretCodeStateUpdate(bool FirstDiscovery, bool ToggleEnabled);

/// <summary>
/// Состояние секретных кодов: найденные коды, открытые эффекты, активные переключатели,
/// флаг «без достижений» и журнал аудита. JSON schema 1.
/// </summary>
/// <remarks>
/// <para>
/// Класс не зависит от движка, сети и системных часов: время передаётся вызывающим слоем.
/// Состояние хранит только разблокировки и аудит; оно не содержит мировых объектов и не
/// мутирует мир. Применение эффекта — ответственность внешнего слоя, получающего
/// <see cref="SecretEffectIntent"/>.
/// </para>
/// <para>
/// <see cref="AchievementsDisabled"/> — отдельный флаг «без достижений/без влияния на прогресс»:
/// он выводится из найденных кодов, чьи эффекты помечены <see cref="SecretEffectDefinition.DisablesAchievements"/>.
/// </para>
/// <para>
/// При загрузке схема 0 (legacy-поле <c>discoveredCodes</c> со списком id) мигрирует в схему 1;
/// более новые версии отвергаются. <see cref="Normalize"/> отбрасывает неизвестные/битые записи,
/// сортирует коды в порядке каталога и пересобирает производные списки.
/// </para>
/// </remarks>
public sealed class SecretCodesState
{
    /// <summary>Текущая версия схемы состояния.</summary>
    public const int CurrentSchemaVersion = SecretCodesJson.CurrentSchemaVersion;

    /// <summary>Версия схемы.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Мировой сид, для которого применялись коды (0 — ещё не задан).</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Флаг «без достижений/без влияния на прогресс» (выставляется кодами с таким эффектом).</summary>
    public bool AchievementsDisabled { get; set; }

    /// <summary>Суммарное число успешных применений кодов.</summary>
    public int RedeemedCount { get; set; }

    /// <summary>Найденные коды в порядке каталога.</summary>
    public List<SecretCodeStateEntry> Codes { get; set; } = new();

    /// <summary>Открытые ключи эффектов в порядке каталога.</summary>
    public List<string> UnlockedEffects { get; set; } = new();

    /// <summary>Активные переключаемые эффекты (отладочные оверлеи) в порядке каталога.</summary>
    public List<string> ActiveToggles { get; set; } = new();

    /// <summary>Журнал аудита попыток ввода кодов.</summary>
    public SecretCodeAuditLog Audit { get; set; } = new();

    /// <summary>
    /// Legacy-поле схемы 0: плоский список найденных id. Используется только при миграции
    /// и очищается (<see langword="null"/>) в нормализованном состоянии.
    /// </summary>
    [JsonPropertyName("discoveredCodes")]
    public List<string>? DiscoveredCodes { get; set; }

    /// <summary>Сколько кодов найдено.</summary>
    [JsonIgnore]
    public int DiscoveredCount => Codes?.Count ?? 0;

    /// <summary>Ищет запись о коде по идентификатору (без учёта регистра).</summary>
    /// <param name="codeId">Идентификатор кода (может быть <see langword="null"/>).</param>
    /// <param name="catalog">Каталог для канонизации; по умолчанию <see cref="SecretCodeCatalog.Default"/>.</param>
    /// <returns>Запись состояния либо <see langword="null"/>.</returns>
    public SecretCodeStateEntry? Find(string? codeId, SecretCodeCatalog? catalog = null)
    {
        string canonical = (catalog ?? SecretCodeCatalog.Default).NormalizeId(codeId);
        if (canonical.Length == 0 || Codes is null)
        {
            return null;
        }

        for (int i = 0; i < Codes.Count; i++)
        {
            SecretCodeStateEntry? entry = Codes[i];
            if (entry is not null && string.Equals(entry.CodeId, canonical, StringComparison.Ordinal))
            {
                return entry;
            }
        }

        return null;
    }

    /// <summary>Проверяет, найден ли код.</summary>
    /// <param name="codeId">Идентификатор кода.</param>
    /// <param name="catalog">Каталог для канонизации (по умолчанию <see cref="SecretCodeCatalog.Default"/>).</param>
    /// <returns><see langword="true"/>, если код найден.</returns>
    public bool IsDiscovered(string? codeId, SecretCodeCatalog? catalog = null)
        => Find(codeId, catalog) is not null;

    /// <summary>Проверяет, открыт ли ключ эффекта (когда-либо разблокирован).</summary>
    /// <param name="effectKey">Ключ эффекта.</param>
    /// <returns><see langword="true"/>, если эффект открыт.</returns>
    public bool IsEffectUnlocked(string? effectKey)
    {
        if (string.IsNullOrWhiteSpace(effectKey) || UnlockedEffects is null)
        {
            return false;
        }

        string normalized = effectKey.Trim();
        for (int i = 0; i < UnlockedEffects.Count; i++)
        {
            if (string.Equals(UnlockedEffects[i], normalized, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Проверяет, активен ли переключаемый эффект (например, отладочный оверлей).</summary>
    /// <param name="effectKey">Ключ эффекта.</param>
    /// <returns><see langword="true"/>, если переключатель включён.</returns>
    public bool IsEffectActive(string? effectKey)
    {
        if (string.IsNullOrWhiteSpace(effectKey) || ActiveToggles is null)
        {
            return false;
        }

        string normalized = effectKey.Trim();
        for (int i = 0; i < ActiveToggles.Count; i++)
        {
            if (string.Equals(ActiveToggles[i], normalized, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Применяет успешное срабатывание кода к состоянию (без нормализации).
    /// </summary>
    /// <param name="code">Определение кода.</param>
    /// <param name="gameSeconds">Игровое время срабатывания, с.</param>
    /// <param name="worldSeed">Мировой сид контекста.</param>
    /// <param name="toggleOn">Новое состояние переключателя для переключаемых эффектов.</param>
    /// <returns>Признак первого открытия и новое состояние переключателя.</returns>
    /// <remarks>
    /// После вызова контроллер нормализует состояние (<see cref="Normalize"/>), чтобы порядок
    /// списков и производные поля оставались каноническими и детерминированными.
    /// </remarks>
    public SecretCodeStateUpdate ApplyRedemption(
        SecretCodeDefinition code,
        double gameSeconds,
        ulong worldSeed,
        bool toggleOn)
    {
        ArgumentNullException.ThrowIfNull(code);
        Codes ??= new List<SecretCodeStateEntry>();
        UnlockedEffects ??= new List<string>();
        ActiveToggles ??= new List<string>();

        double time = SecretCodesJson.SanitizeSeconds(gameSeconds);
        SecretCodeStateEntry? entry = null;
        for (int i = 0; i < Codes.Count; i++)
        {
            SecretCodeStateEntry? candidate = Codes[i];
            if (candidate is not null && string.Equals(candidate.CodeId, code.Id, StringComparison.Ordinal))
            {
                entry = candidate;
                break;
            }
        }

        bool first = entry is null;
        if (entry is null)
        {
            entry = new SecretCodeStateEntry
            {
                CodeId = code.Id,
                RedeemCount = 1,
                FirstRedeemedAtSeconds = time,
                LastRedeemedAtSeconds = time,
            };
            Codes.Add(entry);
        }
        else
        {
            entry.RedeemCount = entry.RedeemCount >= int.MaxValue ? int.MaxValue : Math.Max(1, entry.RedeemCount) + 1;
            entry.FirstRedeemedAtSeconds = SecretCodesJson.SanitizeSeconds(entry.FirstRedeemedAtSeconds);
            entry.LastRedeemedAtSeconds = Math.Max(entry.LastRedeemedAtSeconds, time);
        }

        WorldSeed = worldSeed;
        RedeemedCount = RedeemedCount >= int.MaxValue ? int.MaxValue : Math.Max(0, RedeemedCount) + 1;
        string effectKey = code.Effect.Key;
        if (!ContainsOrdinal(UnlockedEffects, effectKey))
        {
            UnlockedEffects.Add(effectKey);
        }

        if (code.Effect.IsToggle)
        {
            if (toggleOn)
            {
                if (!ContainsOrdinal(ActiveToggles, effectKey))
                {
                    ActiveToggles.Add(effectKey);
                }
            }
            else
            {
                ActiveToggles.RemoveAll(key => string.Equals(key, effectKey, StringComparison.Ordinal));
            }
        }

        if (code.Effect.DisablesAchievements)
        {
            AchievementsDisabled = true;
        }

        return new SecretCodeStateUpdate(first, code.Effect.IsToggle ? toggleOn : true);
    }

    /// <summary>Создаёт глубокую копию состояния.</summary>
    /// <returns>Независимая копия состояния.</returns>
    public SecretCodesState Clone()
    {
        var copy = new SecretCodesState
        {
            SchemaVersion = SchemaVersion,
            WorldSeed = WorldSeed,
            AchievementsDisabled = AchievementsDisabled,
            RedeemedCount = RedeemedCount,
            Codes = new List<SecretCodeStateEntry>(Codes?.Count ?? 0),
            UnlockedEffects = UnlockedEffects is null ? new List<string>() : new List<string>(UnlockedEffects),
            ActiveToggles = ActiveToggles is null ? new List<string>() : new List<string>(ActiveToggles),
            Audit = Audit?.Clone() ?? new SecretCodeAuditLog(),
            DiscoveredCodes = DiscoveredCodes is null ? null : new List<string>(DiscoveredCodes),
        };

        if (Codes is not null)
        {
            for (int i = 0; i < Codes.Count; i++)
            {
                SecretCodeStateEntry? entry = Codes[i];
                if (entry is null)
                {
                    continue;
                }

                copy.Codes.Add(new SecretCodeStateEntry
                {
                    CodeId = entry.CodeId,
                    RedeemCount = entry.RedeemCount,
                    FirstRedeemedAtSeconds = entry.FirstRedeemedAtSeconds,
                    LastRedeemedAtSeconds = entry.LastRedeemedAtSeconds,
                });
            }
        }

        return copy;
    }

    /// <summary>
    /// Нормализует состояние: мигрирует/чинит коллекции, отбрасывает неизвестные коды и битые
    /// записи, сортирует списки в порядке каталога и пересобирает производные поля.
    /// </summary>
    /// <param name="catalog">Каталог для канонизации; по умолчанию <see cref="SecretCodeCatalog.Default"/>.</param>
    public void Normalize(SecretCodeCatalog? catalog = null)
    {
        SecretCodeCatalog target = catalog ?? SecretCodeCatalog.Default;
        SchemaVersion = CurrentSchemaVersion;

        var merged = new Dictionary<string, SecretCodeStateEntry>(StringComparer.Ordinal);
        if (Codes is not null)
        {
            for (int i = 0; i < Codes.Count; i++)
            {
                SecretCodeStateEntry? raw = Codes[i];
                if (raw is null)
                {
                    continue;
                }

                string canonical = target.NormalizeId(raw.CodeId);
                if (canonical.Length == 0)
                {
                    continue;
                }

                double first = SecretCodesJson.SanitizeSeconds(raw.FirstRedeemedAtSeconds);
                double last = SecretCodesJson.SanitizeSeconds(raw.LastRedeemedAtSeconds);
                if (last < first)
                {
                    last = first;
                }

                int count = raw.RedeemCount <= 0 ? 1 : raw.RedeemCount;
                if (merged.TryGetValue(canonical, out SecretCodeStateEntry? existing))
                {
                    existing.RedeemCount = SaturatingAdd(existing.RedeemCount, count);
                    existing.FirstRedeemedAtSeconds = Math.Min(existing.FirstRedeemedAtSeconds, first);
                    existing.LastRedeemedAtSeconds = Math.Max(existing.LastRedeemedAtSeconds, last);
                }
                else
                {
                    merged[canonical] = new SecretCodeStateEntry
                    {
                        CodeId = canonical,
                        RedeemCount = count,
                        FirstRedeemedAtSeconds = first,
                        LastRedeemedAtSeconds = last,
                    };
                }
            }
        }

        var normalizedCodes = new List<SecretCodeStateEntry>(merged.Count);
        var unlocked = new List<string>();
        var unlockedSet = new HashSet<string>(StringComparer.Ordinal);
        var toggleCandidates = new List<string>();
        var toggleCandidateSet = new HashSet<string>(StringComparer.Ordinal);
        bool achievementsDisabled = false;
        int totalRedeems = 0;

        for (int i = 0; i < target.All.Count; i++)
        {
            SecretCodeDefinition definition = target.All[i];
            if (!merged.TryGetValue(definition.Id, out SecretCodeStateEntry? entry))
            {
                continue;
            }

            normalizedCodes.Add(entry);
            totalRedeems = SaturatingAdd(totalRedeems, entry.RedeemCount);
            if (unlockedSet.Add(definition.Effect.Key))
            {
                unlocked.Add(definition.Effect.Key);
            }

            if (definition.Effect.IsToggle && toggleCandidateSet.Add(definition.Effect.Key))
            {
                toggleCandidates.Add(definition.Effect.Key);
            }

            if (definition.Effect.DisablesAchievements)
            {
                achievementsDisabled = true;
            }
        }

        Codes = normalizedCodes;
        UnlockedEffects = unlocked;
        AchievementsDisabled = achievementsDisabled;
        RedeemedCount = totalRedeems;

        var activeSet = new HashSet<string>(StringComparer.Ordinal);
        if (ActiveToggles is not null)
        {
            for (int i = 0; i < ActiveToggles.Count; i++)
            {
                string key = SecretCodesJson.NormalizeText(ActiveToggles[i], SecretCodesJson.MaxCodeIdLength);
                if (key.Length > 0 && toggleCandidateSet.Contains(key))
                {
                    activeSet.Add(key);
                }
            }
        }

        var normalizedToggles = new List<string>(activeSet.Count);
        for (int i = 0; i < toggleCandidates.Count; i++)
        {
            if (activeSet.Contains(toggleCandidates[i]))
            {
                normalizedToggles.Add(toggleCandidates[i]);
            }
        }

        ActiveToggles = normalizedToggles;
        Audit ??= new SecretCodeAuditLog();
        Audit.Normalize();
        DiscoveredCodes = null;
    }

    /// <summary>Возвращает список проблем состояния; пустой список означает корректность.</summary>
    /// <param name="catalog">Каталог для проверки; по умолчанию <see cref="SecretCodeCatalog.Default"/>.</param>
    /// <returns>Текстовые описания проблем.</returns>
    public IReadOnlyList<string> Validate(SecretCodeCatalog? catalog = null)
    {
        SecretCodeCatalog target = catalog ?? SecretCodeCatalog.Default;
        var issues = new List<string>();

        if (SchemaVersion != CurrentSchemaVersion)
        {
            issues.Add("Несовместимая версия схемы состояния секретных кодов.");
        }

        if (DiscoveredCodes is not null)
        {
            issues.Add("Legacy-поле discoveredCodes должно быть очищено после миграции.");
        }

        if (Codes is null)
        {
            issues.Add("Список найденных кодов отсутствует.");
            return issues;
        }

        if (UnlockedEffects is null)
        {
            issues.Add("Список открытых эффектов отсутствует.");
            return issues;
        }

        if (ActiveToggles is null)
        {
            issues.Add("Список активных переключателей отсутствует.");
            return issues;
        }

        if (Audit is null)
        {
            issues.Add("Журнал аудита отсутствует.");
        }
        else
        {
            issues.AddRange(Audit.Validate());
        }

        var discovered = new HashSet<string>(StringComparer.Ordinal);
        var expectedUnlocked = new List<string>();
        var expectedUnlockedSet = new HashSet<string>(StringComparer.Ordinal);
        var toggleCandidates = new List<string>();
        var toggleCandidateSet = new HashSet<string>(StringComparer.Ordinal);
        bool expectedAchievementsDisabled = false;
        int totalRedeems = 0;
        int lastIndex = -1;

        for (int i = 0; i < Codes.Count; i++)
        {
            SecretCodeStateEntry? entry = Codes[i];
            if (entry is null)
            {
                issues.Add("Список найденных кодов содержит пустую запись.");
                continue;
            }

            string canonical = target.NormalizeId(entry.CodeId);
            if (canonical.Length == 0)
            {
                issues.Add("Найден неизвестный код: " + entry.CodeId + ".");
                continue;
            }

            if (!string.Equals(canonical, entry.CodeId, StringComparison.Ordinal))
            {
                issues.Add("Идентификатор кода не канонизирован: " + entry.CodeId + ".");
            }

            if (!discovered.Add(canonical))
            {
                issues.Add("Дублирующаяся запись найденного кода: " + canonical + ".");
                continue;
            }

            int index = target.IndexOf(canonical);
            if (index <= lastIndex)
            {
                issues.Add("Найденные коды не упорядочены по каталогу.");
            }

            lastIndex = index;
            SecretCodeDefinition definition = target.Require(canonical);

            if (entry.RedeemCount < 1)
            {
                issues.Add("Число применений кода должно быть не меньше 1: " + canonical + ".");
            }

            if (!double.IsFinite(entry.FirstRedeemedAtSeconds) || entry.FirstRedeemedAtSeconds < 0.0)
            {
                issues.Add("Некорректное время первого применения кода: " + canonical + ".");
            }

            if (!double.IsFinite(entry.LastRedeemedAtSeconds) || entry.LastRedeemedAtSeconds < 0.0)
            {
                issues.Add("Некорректное время последнего применения кода: " + canonical + ".");
            }

            if (double.IsFinite(entry.FirstRedeemedAtSeconds) && double.IsFinite(entry.LastRedeemedAtSeconds)
                && entry.LastRedeemedAtSeconds < entry.FirstRedeemedAtSeconds)
            {
                issues.Add("Время последнего применения раньше первого: " + canonical + ".");
            }

            totalRedeems = SaturatingAdd(totalRedeems, Math.Max(0, entry.RedeemCount));
            if (expectedUnlockedSet.Add(definition.Effect.Key))
            {
                expectedUnlocked.Add(definition.Effect.Key);
            }

            if (definition.Effect.IsToggle && toggleCandidateSet.Add(definition.Effect.Key))
            {
                toggleCandidates.Add(definition.Effect.Key);
            }

            if (definition.Effect.DisablesAchievements)
            {
                expectedAchievementsDisabled = true;
            }
        }

        if (RedeemedCount != totalRedeems)
        {
            issues.Add("Суммарное число применений не согласовано с записями кодов.");
        }

        if (AchievementsDisabled != expectedAchievementsDisabled)
        {
            issues.Add("Флаг «без достижений» не согласован с найденными кодами.");
        }

        if (!SequenceEqual(UnlockedEffects, expectedUnlocked))
        {
            issues.Add("Список открытых эффектов не согласован с найденными кодами.");
        }

        var activeSet = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < ActiveToggles.Count; i++)
        {
            string? key = ActiveToggles[i];
            if (string.IsNullOrWhiteSpace(key) || !toggleCandidateSet.Contains(key))
            {
                issues.Add("Активный переключатель не относится к открытому отладочному эффекту: " + (key ?? "<null>") + ".");
                continue;
            }

            if (!activeSet.Add(key))
            {
                issues.Add("Дублирующийся активный переключатель: " + key + ".");
            }
        }

        var expectedActive = new List<string>();
        for (int i = 0; i < toggleCandidates.Count; i++)
        {
            if (activeSet.Contains(toggleCandidates[i]))
            {
                expectedActive.Add(toggleCandidates[i]);
            }
        }

        if (!SequenceEqual(ActiveToggles, expectedActive))
        {
            issues.Add("Активные переключатели не упорядочены по каталогу.");
        }

        return issues;
    }

    /// <summary>Сериализует состояние в детерминированный JSON camelCase.</summary>
    /// <param name="state">Состояние секретных кодов.</param>
    /// <returns>JSON-строка.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static string ToJson(SecretCodesState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return JsonSerializer.Serialize(state.Clone(), SecretCodesJson.Options);
    }

    /// <summary>Разбирает, мигрирует и нормализует JSON состояния секретных кодов.</summary>
    /// <param name="json">JSON схемы 0 или 1.</param>
    /// <param name="catalog">Каталог для канонизации; по умолчанию <see cref="SecretCodeCatalog.Default"/>.</param>
    /// <returns>Нормализованное состояние.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён или версия схемы новее поддерживаемой.</exception>
    public static SecretCodesState FromJson(string json, SecretCodeCatalog? catalog = null)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустое состояние секретных кодов.");
        }

        SecretCodeCatalog target = catalog ?? SecretCodeCatalog.Default;
        try
        {
            SecretCodesState? state = JsonSerializer.Deserialize<SecretCodesState>(json, SecretCodesJson.Options);
            if (state is null)
            {
                throw new InvalidDataException("Состояние секретных кодов не содержит данных.");
            }

            if (state.SchemaVersion < 0 || state.SchemaVersion > CurrentSchemaVersion)
            {
                throw new InvalidDataException(string.Create(
                    CultureInfo.InvariantCulture,
                    $"Несовместимая версия схемы состояния секретных кодов: {state.SchemaVersion}."));
            }

            if (state.SchemaVersion == 0)
            {
                MigrateFromV0(state, target);
            }

            state.Normalize(target);
            return state;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Состояние секретных кодов повреждено.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException("Состояние секретных кодов имеет неподдерживаемый формат.", ex);
        }
    }

    /// <summary>Пытается разобрать JSON состояния секретных кодов без исключения.</summary>
    /// <param name="json">JSON состояния (может быть <see langword="null"/>).</param>
    /// <param name="state">Нормализованное состояние или <see langword="null"/> при ошибке.</param>
    /// <param name="catalog">Каталог для канонизации; по умолчанию <see cref="SecretCodeCatalog.Default"/>.</param>
    /// <returns><see langword="true"/> при успехе.</returns>
    public static bool TryFromJson(string? json, out SecretCodesState? state, SecretCodeCatalog? catalog = null)
    {
        state = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            state = FromJson(json, catalog);
            return true;
        }
        catch (InvalidDataException)
        {
            return false;
        }
        catch (ArgumentNullException)
        {
            return false;
        }
    }

    private static void MigrateFromV0(SecretCodesState state, SecretCodeCatalog catalog)
    {
        state.SchemaVersion = CurrentSchemaVersion;
        state.Codes ??= new List<SecretCodeStateEntry>();
        if (state.DiscoveredCodes is null)
        {
            return;
        }

        var known = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < state.Codes.Count; i++)
        {
            SecretCodeStateEntry? entry = state.Codes[i];
            if (entry is not null)
            {
                string canonical = catalog.NormalizeId(entry.CodeId);
                if (canonical.Length > 0)
                {
                    known.Add(canonical);
                }
            }
        }

        for (int i = 0; i < state.DiscoveredCodes.Count; i++)
        {
            string canonical = catalog.NormalizeId(state.DiscoveredCodes[i]);
            if (canonical.Length == 0 || !known.Add(canonical))
            {
                continue;
            }

            state.Codes.Add(new SecretCodeStateEntry
            {
                CodeId = canonical,
                RedeemCount = 1,
                FirstRedeemedAtSeconds = 0.0,
                LastRedeemedAtSeconds = 0.0,
            });
        }

        state.DiscoveredCodes = null;
    }

    private static bool ContainsOrdinal(List<string> values, string key)
    {
        for (int i = 0; i < values.Count; i++)
        {
            if (string.Equals(values[i], key, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static bool SequenceEqual(List<string> actual, List<string> expected)
    {
        if (actual.Count != expected.Count)
        {
            return false;
        }

        for (int i = 0; i < actual.Count; i++)
        {
            if (!string.Equals(actual[i], expected[i], StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    private static int SaturatingAdd(int left, int right)
    {
        long sum = (long)Math.Max(0, left) + Math.Max(0, right);
        return sum >= int.MaxValue ? int.MaxValue : (int)sum;
    }
}
