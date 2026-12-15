namespace DarkSpace.Core.Activities;

/// <summary>Правила и тайминги викторины «Катехизис Архитектора».</summary>
public static class ChatActivityRules
{
    /// <summary>Время на ответ на один вопрос, секунды.</summary>
    public const double QuestionSeconds = 15.0;

    /// <summary>Окно бонуса за скорость (ответ не позже этого времени от начала вопроса).</summary>
    public const double SpeedBonusWindowSeconds = 5.0;

    /// <summary>Пауза после раскрытия правильного ответа перед следующим вопросом, секунды.</summary>
    public const double RevealSeconds = 4.0;

    /// <summary>Сколько секунд показываются итоги викторины до возврата в ожидание.</summary>
    public const double ResultsSeconds = 12.0;

    /// <summary>Очки за правильный ответ.</summary>
    public const int CorrectPoints = 100;

    /// <summary>Бонус за правильный ответ в первые <see cref="SpeedBonusWindowSeconds"/> секунд.</summary>
    public const int SpeedBonusPoints = 50;

    /// <summary>Число вариантов ответа.</summary>
    public const int AnswerChoiceCount = QuizCatalog.ChoiceCount;
}
