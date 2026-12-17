using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using DarkSpace.Core.Professions;

namespace DarkSpace.Core.CharacterCreation;

/// <summary>Краткая сводка выбора для итогового экрана и лога.</summary>
/// <param name="Nickname">Нормализованный ник.</param>
/// <param name="ProfessionTitle">Название профессии.</param>
/// <param name="ProfessionRole">Короткая роль профессии.</param>
/// <param name="ModeTitle">Название режима.</param>
/// <param name="ModeSubtitle">Подзаголовок режима.</param>
/// <param name="DifficultyTitle">Название запланированной сложности.</param>
/// <param name="DifficultyStatus">Статус сложности («В ПЛАНАХ»).</param>
/// <param name="IsCreative">Выбран ли креатив-песочница.</param>
/// <param name="DifficultyApplied">Применяются ли эффекты сложности (в Phase 1 всегда false).</param>
/// <param name="NicknameHint">Сообщение нормализации ника.</param>
/// <param name="BonusText">Текст про бонус за особый ник.</param>
/// <param name="CreativeWarning">Предупреждение о последствиях креатива.</param>
public sealed record NewGameSummary(
    string Nickname,
    string ProfessionTitle,
    string ProfessionRole,
    string ModeTitle,
    string ModeSubtitle,
    string DifficultyTitle,
    string DifficultyStatus,
    bool IsCreative,
    bool DifficultyApplied,
    string NicknameHint,
    string BonusText,
    string CreativeWarning);

/// <summary>
/// Выбор игрока на экране создания персонажа: ник, профессия, режим (дефолт/креатив) и
/// заготовка сложности. Внешность сюда не входит — она остаётся в профиле редактора пилота.
/// </summary>
/// <remarks>
/// Чистые данные без движка: нормализуются через <see cref="Normalize"/>, сериализуются
/// <see cref="CharacterCreationJson"/> (schema 1) и превращаются в план старта
/// <see cref="CharacterCreationService.BuildStartPlan"/>. Особое предложение по нику
/// <c>DartPower</c> никогда не меняет профессию само: бонус включается только явным флагом
/// <see cref="AcceptNicknameBonus"/> и только для предложенной профессии.
/// </remarks>
public sealed class NewGameSetup
{
    /// <summary>Текущая версия схемы JSON.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Версия схемы JSON.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Ник пилота после нормализации.</summary>
    public string Nickname { get; set; } = NicknameRules.DefaultNickname;

    /// <summary>Выбранная профессия.</summary>
    public ProfessionKind Profession { get; set; } = ProfessionKind.Pilot;

    /// <summary>Выбранный режим: обычная игра или креатив-песочница.</summary>
    public NewGameMode Mode { get; set; } = NewGameMode.Default;

    /// <summary>Заготовка сложности (в планах; на игру пока не влияет).</summary>
    public PlannedDifficulty Difficulty { get; set; } = DifficultyCatalog.Default;

    /// <summary>Игрок явно принял бонусный набор за особый ник (только для предложенной профессии).</summary>
    public bool AcceptNicknameBonus { get; set; }

    /// <summary>Карточка выбранной профессии для экрана создания.</summary>
    [JsonIgnore]
    public ProfessionCreationInfo ProfessionInfo => CharacterCreationCatalog.Get(Profession);

    /// <summary>Описание выбранного режима.</summary>
    [JsonIgnore]
    public NewGameModeInfo ModeInfo => NewGameModeCatalog.Get(Mode);

    /// <summary>Описание запланированной сложности.</summary>
    [JsonIgnore]
    public PlannedDifficultyInfo DifficultyInfo => DifficultyCatalog.Get(Difficulty);

    /// <summary>Выбран креатив-песочница.</summary>
    [JsonIgnore]
    public bool IsCreative => Mode == NewGameMode.Creative;

    /// <summary>Режим включает песочницу.</summary>
    [JsonIgnore]
    public bool IsSandbox => ModeInfo.IsSandbox;

    /// <summary>Особое предложение профессий по текущему нику или <see langword="null"/>.</summary>
    [JsonIgnore]
    public NicknameSuggestion? NicknameSuggestion => NicknameRules.SuggestionFor(Nickname);

    /// <summary>Можно ли принять бонус за ник для выбранной профессии.</summary>
    [JsonIgnore]
    public bool CanAcceptNicknameBonus
    {
        get
        {
            NicknameSuggestion? suggestion = NicknameSuggestion;
            if (suggestion is null)
            {
                return false;
            }

            for (int i = 0; i < suggestion.Professions.Count; i++)
            {
                if (suggestion.Professions[i] == Profession)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Бонусный набор за особый ник, если он явно принят и допустим для профессии.</summary>
    [JsonIgnore]
    public IReadOnlyList<ProfessionItem> BonusEquipment
        => AcceptNicknameBonus && CanAcceptNicknameBonus
            ? NicknameEasterEgg.BonusEquipmentFor(Profession)
            : Array.Empty<ProfessionItem>();

    /// <summary>Создаёт настройки по умолчанию: ник «Пилот», профессия Пилот, режим Дефолт.</summary>
    public static NewGameSetup CreateDefault()
    {
        var setup = new NewGameSetup();
        setup.Normalize();
        return setup;
    }

    /// <summary>Создаёт глубокую копию настроек.</summary>
    public NewGameSetup Clone() => new()
    {
        SchemaVersion = SchemaVersion,
        Nickname = Nickname,
        Profession = Profession,
        Mode = Mode,
        Difficulty = Difficulty,
        AcceptNicknameBonus = AcceptNicknameBonus,
    };

    /// <summary>
    /// Нормализует поля: чинит ник, неизвестные перечисления, сбрасывает недопустимый бонус
    /// за ник и поднимает версию схемы.
    /// </summary>
    public void Normalize()
    {
        SchemaVersion = CurrentSchemaVersion;
        Nickname = NicknameRules.Normalize(Nickname).Normalized;
        if (!ProfessionCatalog.Contains(Profession))
        {
            Profession = ProfessionKind.Pilot;
        }

        if (!Enum.IsDefined(Mode))
        {
            Mode = NewGameMode.Default;
        }

        if (!Enum.IsDefined(Difficulty))
        {
            Difficulty = DifficultyCatalog.Default;
        }

        if (AcceptNicknameBonus && !CanAcceptNicknameBonus)
        {
            AcceptNicknameBonus = false;
        }
    }

    /// <summary>Проверяет инварианты настроек; пустой список — всё корректно.</summary>
    public IReadOnlyList<string> Validate()
    {
        var issues = new List<string>();
        if (SchemaVersion != CurrentSchemaVersion)
        {
            issues.Add($"Версия схемы настроек {SchemaVersion} вместо {CurrentSchemaVersion}.");
        }

        NicknameNormalization nickname = NicknameRules.Normalize(Nickname);
        if (!string.Equals(nickname.Normalized, Nickname, StringComparison.Ordinal))
        {
            issues.Add("Ник не нормализован.");
        }

        if (Nickname.Length == 0 || Nickname.Length > NicknameRules.MaxLength)
        {
            issues.Add($"Длина ника вне 1..{NicknameRules.MaxLength}.");
        }

        if (!ProfessionCatalog.Contains(Profession))
        {
            issues.Add("Профессия отсутствует в каталоге.");
        }

        if (!Enum.IsDefined(Mode))
        {
            issues.Add("Неизвестный режим игры.");
        }

        if (!Enum.IsDefined(Difficulty))
        {
            issues.Add("Неизвестная запланированная сложность.");
        }

        if (AcceptNicknameBonus && !CanAcceptNicknameBonus)
        {
            issues.Add("Бонус за ник включён без подходящего особого ника и профессии.");
        }

        return issues;
    }

    /// <summary>Устанавливает ник с нормализацией и возвращает подробный результат.</summary>
    /// <param name="raw">Исходный ввод ника.</param>
    public NicknameNormalization SetNickname(string? raw)
    {
        NicknameNormalization result = NicknameRules.Normalize(raw);
        Nickname = result.Normalized;
        if (AcceptNicknameBonus && !CanAcceptNicknameBonus)
        {
            AcceptNicknameBonus = false;
        }

        return result;
    }

    /// <summary>Выбирает профессию; неизвестная профессия игнорируется.</summary>
    /// <param name="kind">Профессия.</param>
    /// <returns><see langword="true"/>, если профессия установлена.</returns>
    public bool SelectProfession(ProfessionKind kind)
    {
        if (!ProfessionCatalog.Contains(kind))
        {
            return false;
        }

        Profession = kind;
        if (AcceptNicknameBonus && !CanAcceptNicknameBonus)
        {
            AcceptNicknameBonus = false;
        }

        return true;
    }

    /// <summary>Переключает профессию по кругу каталога создания.</summary>
    /// <param name="direction">Направление: -1 — назад, +1 — вперёд.</param>
    public void CycleProfession(int direction)
    {
        IReadOnlyList<ProfessionCreationInfo> all = CharacterCreationCatalog.All;
        int current = 0;
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i].Kind == Profession)
            {
                current = i;
                break;
            }
        }

        int next = ((current + direction) % all.Count + all.Count) % all.Count;
        SelectProfession(all[next].Kind);
    }

    /// <summary>Выбирает режим игры; неизвестный режим игнорируется.</summary>
    /// <param name="mode">Режим.</param>
    /// <returns><see langword="true"/>, если режим установлен.</returns>
    public bool SelectMode(NewGameMode mode)
    {
        if (!Enum.IsDefined(mode))
        {
            return false;
        }

        Mode = mode;
        return true;
    }

    /// <summary>Переключает режим по кругу: Дефолт ↔ Креатив.</summary>
    /// <param name="direction">Направление (любое ненулевое переключает).</param>
    public void CycleMode(int direction)
    {
        if (direction == 0)
        {
            return;
        }

        Mode = Mode == NewGameMode.Default ? NewGameMode.Creative : NewGameMode.Default;
    }

    /// <summary>
    /// Отмечает запланированную сложность (только для будущего выбора; эффекты не применяются).
    /// </summary>
    /// <param name="difficulty">Запланированная сложность.</param>
    /// <returns><see langword="true"/>, если значение известно каталогу.</returns>
    public bool SelectDifficulty(PlannedDifficulty difficulty)
    {
        if (!Enum.IsDefined(difficulty))
        {
            return false;
        }

        Difficulty = difficulty;
        return true;
    }

    /// <summary>Включает или выключает бонус за особый ник; без подходящей профессии не включается.</summary>
    /// <param name="accept">Новое значение флага.</param>
    /// <returns>Итоговое значение флага.</returns>
    public bool SetNicknameBonus(bool accept)
    {
        AcceptNicknameBonus = accept && CanAcceptNicknameBonus;
        return AcceptNicknameBonus;
    }

    /// <summary>Переключает бонус за особый ник, если он доступен.</summary>
    /// <returns>Итоговое значение флага.</returns>
    public bool ToggleNicknameBonus() => SetNicknameBonus(!AcceptNicknameBonus);

    /// <summary>Строит краткую сводку выбора для итогового блока и лога.</summary>
    public NewGameSummary BuildSummary()
    {
        NewGameSetup copy = Clone();
        copy.Normalize();
        NicknameNormalization nickname = NicknameRules.Normalize(copy.Nickname);
        string bonusText;
        if (copy.NicknameSuggestion is null)
        {
            bonusText = "Особых бонусов нет.";
        }
        else if (!copy.CanAcceptNicknameBonus)
        {
            bonusText = "Для этого ника предлагаются Механик или Повар — выберите одну из них, чтобы принять бонус.";
        }
        else
        {
            bonusText = copy.AcceptNicknameBonus
                ? "Бонусный набор за ник принят."
                : "Доступен бонусный набор за ник (по желанию).";
        }

        return new NewGameSummary(
            copy.Nickname,
            copy.ProfessionInfo.DisplayName,
            copy.ProfessionInfo.Role,
            copy.ModeInfo.Title,
            copy.ModeInfo.Subtitle,
            copy.DifficultyInfo.Title,
            copy.DifficultyInfo.StatusLabel,
            copy.IsCreative,
            DifficultyApplied: false,
            nickname.Message,
            bonusText,
            copy.ModeInfo.Warning);
    }
}
