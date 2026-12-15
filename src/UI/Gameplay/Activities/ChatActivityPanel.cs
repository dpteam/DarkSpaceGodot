using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Activities;
using DarkSpace.UI.Net;
using Godot;

namespace DarkSpace.UI.Gameplay.Activities;

/// <summary>
/// Панель активностей экипажа (PS1, 640×480): вопрос/ответы/таймер викторины «Катехизис
/// Архитектора», итоги и справка <c>/games</c>. Рисуется в правой колонке над лентой чата,
/// не перехватывает мышь и ввод; данные берёт из <see cref="ChatActivityController"/>.
/// </summary>
public partial class ChatActivityPanel : Control
{
    private const float PanelX = 326.0f;
    private const float PanelWidth = 306.0f;
    private const float PanelBottom = 264.0f;
    private const float Pad = 6.0f;
    private const float InnerWidth = PanelWidth - (Pad * 2.0f);
    private const float MinTop = 8.0f;

    private const int HeaderFont = 9;
    private const int TitleFont = 11;
    private const int BodyFont = 10;
    private const int SmallFont = 8;
    private const int ScoreFont = 9;

    private const float HeaderAdvance = 12.0f;
    private const float QuestionAdvance = 13.0f;
    private const float BodyAdvance = 12.0f;
    private const float ChoiceAdvance = 12.0f;
    private const float SmallAdvance = 10.0f;
    private const float ScoreAdvance = 11.0f;
    private const float FooterAdvance = 10.0f;

    private static readonly Color PanelBg = new(0.012f, 0.02f, 0.04f, 0.92f);
    private static readonly Color BorderCyan = new(0.0f, 0.85f, 0.85f, 0.55f);
    private static readonly Color BorderYellow = new(1.0f, 0.82f, 0.3f, 0.65f);
    private static readonly Color AccentGreen = new(0.49f, 0.99f, 0.0f);
    private static readonly Color AccentCyan = new(0.0f, 0.9f, 0.9f);
    private static readonly Color AccentYellow = new(1.0f, 0.82f, 0.3f);
    private static readonly Color AccentRed = new(1.0f, 0.38f, 0.32f);
    private static readonly Color TextMain = new(0.86f, 0.94f, 1.0f);
    private static readonly Color TextDim = new(0.52f, 0.62f, 0.74f);
    private static readonly Color CorrectBg = new(0.49f, 0.99f, 0.0f, 0.15f);

    private ChatActivityController? _controller;

    /// <summary>Привязывает панель к контроллеру активностей (вызывается один раз из <c>CrewOverlay</c>).</summary>
    /// <param name="controller">Контроллер активностей текущей сессии.</param>
    public void Initialize(ChatActivityController controller)
    {
        _controller = controller;
    }

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        ProcessMode = ProcessModeEnum.Always;
        SetProcess(true);
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        _ = delta;
        if (Visible)
        {
            QueueRedraw();
        }
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        Font? font = ThemeDB.FallbackFont;
        ChatActivityController? controller = _controller;
        if (font is null || controller is null)
        {
            return;
        }

        Vector2 size = Size;
        if (size.X < 1.0f || size.Y < 1.0f)
        {
            size = new Vector2(640.0f, 480.0f);
        }

        float scale = Mathf.Min(size.X / 640.0f, size.Y / 480.0f);
        if (scale <= 0.0001f)
        {
            return;
        }

        Vector2 offset = new(
            Mathf.Round((size.X - (640.0f * scale)) * 0.5f),
            Mathf.Round((size.Y - (480.0f * scale)) * 0.5f));
        DrawSetTransform(offset, 0.0f, new Vector2(scale, scale));

        if (controller.HelpVisible)
        {
            DrawHelp(font);
        }
        else if (controller.View.Phase != ActivityPhase.Idle)
        {
            DrawQuiz(font, controller);
        }
    }

    private void DrawHelp(Font font)
    {
        IReadOnlyList<string> helpLines = ChatActivityText.HelpLines;
        var wrapped = new List<string>();
        for (int i = 0; i < helpLines.Count; i++)
        {
            AddWrapped(font, helpLines[i], InnerWidth, SmallFont, 2, wrapped);
        }

        string footer = "Esc — закрыть · /games — открыть снова";
        float height = Pad + HeaderAdvance + 2.0f + (wrapped.Count * SmallAdvance) + 4.0f + FooterAdvance + Pad - 2.0f;
        float top = Mathf.Max(MinTop, PanelBottom - height);
        DrawRect(new Rect2(PanelX, top, PanelWidth, height), PanelBg);
        DrawRect(new Rect2(PanelX, top, PanelWidth, height), BorderYellow, false, 1.0f);

        float x = PanelX + Pad;
        float y = top + Pad + HeaderFont;
        DrawString(font, new Vector2(x, y), ChatActivityText.HelpTitle, HorizontalAlignment.Left, -1.0f, HeaderFont, AccentYellow);
        y += HeaderAdvance - 2.0f;

        for (int i = 0; i < wrapped.Count; i++)
        {
            DrawString(font, new Vector2(x, y), wrapped[i], HorizontalAlignment.Left, -1.0f, SmallFont, TextMain);
            y += SmallAdvance;
        }

        y += 4.0f;
        DrawString(font, new Vector2(x, y), footer, HorizontalAlignment.Left, -1.0f, SmallFont, TextDim);
    }

    private void DrawQuiz(Font font, ChatActivityController controller)
    {
        ChatActivityView view = controller.View;
        ActivityPhase phase = view.Phase;
        bool finished = phase == ActivityPhase.Finished;
        bool reveal = phase == ActivityPhase.Reveal;
        bool question = phase == ActivityPhase.Question;
        Color accent = finished ? AccentYellow : reveal ? AccentGreen : AccentCyan;

        string header;
        string timerText = string.Empty;
        if (finished)
        {
            header = view.Aborted ? "ВИКТОРИНА ОСТАНОВЛЕНА" : "ИТОГИ ВИКТОРИНЫ";
        }
        else if (reveal)
        {
            header = "ОТВЕТ · ВОПРОС " + Int(view.QuestionNumber) + "/" + Int(view.QuestionTotal);
            timerText = "далее " + Int(ChatActivityText.CeilSeconds(view.TimeRemaining)) + " с";
        }
        else
        {
            header = "КАТЕХИЗИС · ВОПРОС " + Int(view.QuestionNumber) + "/" + Int(view.QuestionTotal);
            timerText = Int(ChatActivityText.CeilSeconds(view.TimeRemaining)) + " с";
        }

        var questionLines = new List<string>();
        var choiceLines = new List<List<string>>();
        var correctFlags = new List<bool>();
        var explanations = new List<string>();
        var winnerLines = new List<string>();
        var resultRows = new List<string>();
        var resultColors = new List<Color>();
        string scoreText = string.Empty;
        string footer;

        IReadOnlyList<ActivityScoreEntry> entries = view.RankScores();
        if (finished)
        {
            AddWrapped(font, FormatWinnerLine(entries), InnerWidth, BodyFont, 2, winnerLines);
            for (int i = 0; i < entries.Count && i < 4; i++)
            {
                ActivityScoreEntry entry = entries[i];
                resultRows.Add(Int(i + 1) + ". " + entry.Name + " — " + Int(entry.Points));
                resultColors.Add(entry.Points > 0 && entries[0].Points > 0 ? AccentYellow : MultiplayerText.PlayerColor(entry.PlayerId));
            }

            footer = controller.IsHost ? "Хост: /quiz — ещё раз" : "Ждём хоста… (/quiz — новая партия)";
        }
        else
        {
            QuizQuestion? quizQuestion = view.CurrentQuestion;
            if (quizQuestion is not null)
            {
                AddWrapped(font, quizQuestion.Text, InnerWidth, TitleFont, 2, questionLines);
                for (int i = 0; i < quizQuestion.Choices.Count && i < ChatActivityRules.AnswerChoiceCount; i++)
                {
                    var lines = new List<string>();
                    AddWrapped(font, Int(i + 1) + ") " + quizQuestion.Choices[i], InnerWidth - 6.0f, BodyFont, 2, lines);
                    choiceLines.Add(lines);
                    correctFlags.Add(reveal && i == view.CorrectIndex);
                }

                if (reveal)
                {
                    AddWrapped(font, quizQuestion.Explanation, InnerWidth, SmallFont, 2, explanations);
                }
            }

            scoreText = "Счёт: " + ChatActivityText.FormatScoreList(entries);
            footer = question
                ? controller.IsHost ? "1–4 — ответ · Y — чат · /quiz next" : "1–4 — ответ · Y — чат"
                : controller.IsHost ? "Y — чат · /quiz next — дальше" : "Y — чат · далее автоматически";
        }

        // Подсчёт высоты панели.
        float height = Pad + HeaderAdvance;
        if (!finished)
        {
            height += 4.0f + 4.0f + 5.0f;
        }

        if (finished)
        {
            height += (winnerLines.Count * BodyAdvance) + 2.0f;
            height += (resultRows.Count * ChoiceAdvance) + 3.0f;
            height += ScoreAdvance;
            height += FooterAdvance;
        }
        else
        {
            height += (questionLines.Count * QuestionAdvance) + 2.0f;
            for (int i = 0; i < choiceLines.Count; i++)
            {
                height += (choiceLines[i].Count * ChoiceAdvance) + 2.0f;
            }

            if (explanations.Count > 0)
            {
                height += 2.0f + (explanations.Count * SmallAdvance) + 1.0f;
            }

            height += 3.0f + ScoreAdvance;
            height += FooterAdvance;
        }

        height += Pad - 2.0f;
        float top = Mathf.Max(MinTop, PanelBottom - height);
        DrawRect(new Rect2(PanelX, top, PanelWidth, height), PanelBg);
        DrawRect(new Rect2(PanelX, top, PanelWidth, height), finished ? BorderYellow : BorderCyan, false, 1.0f);

        float x = PanelX + Pad;
        float contentTop = top + Pad;
        float y = contentTop + HeaderFont;
        DrawString(font, new Vector2(x, y), header, HorizontalAlignment.Left, -1.0f, HeaderFont, accent);
        if (timerText.Length > 0)
        {
            Color timerColor = view.TimeRemaining <= 5.0 ? AccentRed : AccentCyan;
            DrawString(font, new Vector2(PanelX + PanelWidth - Pad - 100.0f, y), timerText, HorizontalAlignment.Right, 100.0f, HeaderFont, timerColor);
        }

        float cursor = contentTop + HeaderAdvance;

        if (!finished)
        {
            cursor += 4.0f;
            DrawRect(new Rect2(x, cursor, InnerWidth, 4.0f), new Color(0.1f, 0.14f, 0.22f, 1.0f));
            float duration = Mathf.Max(0.001f, (float)view.PhaseDuration);
            float fraction = Mathf.Clamp((float)(view.TimeRemaining / duration), 0.0f, 1.0f);
            Color barColor = question && view.TimeRemaining <= 5.0 ? AccentRed : accent;
            if (fraction > 0.0f)
            {
                DrawRect(new Rect2(x, cursor, InnerWidth * fraction, 4.0f), barColor);
            }

            cursor += 4.0f + 5.0f;
            for (int i = 0; i < questionLines.Count; i++)
            {
                DrawString(
                    font,
                    new Vector2(x, cursor + QuestionAdvance - 3.0f),
                    questionLines[i],
                    HorizontalAlignment.Left,
                    -1.0f,
                    TitleFont,
                    TextMain);
                cursor += QuestionAdvance;
            }

            cursor += 2.0f;

            for (int i = 0; i < choiceLines.Count; i++)
            {
                List<string> lines = choiceLines[i];
                bool correct = correctFlags[i];
                float blockHeight = lines.Count * ChoiceAdvance;
                if (correct)
                {
                    DrawRect(new Rect2(x - 2.0f, cursor - 1.0f, InnerWidth + 4.0f, blockHeight), CorrectBg);
                    DrawRect(new Rect2(x - 2.0f, cursor - 1.0f, 2.0f, blockHeight), AccentGreen);
                }

                Color choiceColor = correct ? AccentGreen : reveal ? TextDim : TextMain;
                for (int line = 0; line < lines.Count; line++)
                {
                    DrawString(
                        font,
                        new Vector2(x + 4.0f, cursor + ChoiceAdvance - 3.0f),
                        lines[line],
                        HorizontalAlignment.Left,
                        -1.0f,
                        BodyFont,
                        choiceColor);
                    cursor += ChoiceAdvance;
                }

                cursor += 2.0f;
            }

            if (explanations.Count > 0)
            {
                cursor += 2.0f;
                for (int i = 0; i < explanations.Count; i++)
                {
                    DrawString(
                        font,
                        new Vector2(x, cursor + SmallAdvance - 2.0f),
                        explanations[i],
                        HorizontalAlignment.Left,
                        -1.0f,
                        SmallFont,
                        AccentYellow);
                    cursor += SmallAdvance;
                }

                cursor += 1.0f;
            }

            cursor += 3.0f;
            DrawString(
                font,
                new Vector2(x, cursor + ScoreFont),
                FitText(font, scoreText, InnerWidth, ScoreFont),
                HorizontalAlignment.Left,
                -1.0f,
                ScoreFont,
                AccentCyan);
            cursor += ScoreAdvance;
            DrawString(
                font,
                new Vector2(x, cursor + SmallFont),
                FitText(font, footer, InnerWidth, SmallFont),
                HorizontalAlignment.Left,
                -1.0f,
                SmallFont,
                TextDim);
            return;
        }

        for (int i = 0; i < winnerLines.Count; i++)
        {
            DrawString(font, new Vector2(x, cursor + BodyAdvance - 3.0f), winnerLines[i], HorizontalAlignment.Left, -1.0f, BodyFont, accent);
            cursor += BodyAdvance;
        }

        cursor += 2.0f;
        for (int i = 0; i < resultRows.Count; i++)
        {
            DrawString(
                font,
                new Vector2(x, cursor + ChoiceAdvance - 3.0f),
                FitText(font, resultRows[i], InnerWidth, BodyFont),
                HorizontalAlignment.Left,
                -1.0f,
                BodyFont,
                resultColors[i]);
            cursor += ChoiceAdvance;
        }

        cursor += 3.0f;
        string timer = "скроется через " + Int(ChatActivityText.CeilSeconds(view.TimeRemaining)) + " с";
        DrawString(font, new Vector2(x, cursor + ScoreFont), timer, HorizontalAlignment.Left, -1.0f, ScoreFont, TextDim);
        cursor += ScoreAdvance;
        DrawString(
            font,
            new Vector2(x, cursor + SmallFont),
            FitText(font, footer, InnerWidth, SmallFont),
            HorizontalAlignment.Left,
            -1.0f,
            SmallFont,
            TextDim);
    }

    private static string FormatWinnerLine(IReadOnlyList<ActivityScoreEntry> entries)
    {
        if (entries.Count == 0)
        {
            return "Никто не участвовал — Архитектор записал это в блокнотик.";
        }

        int top = entries[0].Points;
        if (top <= 0)
        {
            return "Никто не набрал очков. Зачёт «мимо кассы» всему экипажу.";
        }

        int winnerCount = 0;
        var names = new System.Text.StringBuilder();
        for (int i = 0; i < entries.Count && entries[i].Points == top; i++)
        {
            if (winnerCount > 0)
            {
                names.Append(", ");
            }

            names.Append(entries[i].Name);
            winnerCount++;
        }

        if (winnerCount == entries.Count)
        {
            if (winnerCount == 1)
            {
                return "Победитель: " + entries[0].Name + " (" + Int(top) + ")";
            }

            return "Ничья: " + names + " (" + Int(top) + ")";
        }

        return (winnerCount == 1 ? "Победитель: " : "Победители: ") + names + " (" + Int(top) + ")";
    }

    private static void AddWrapped(Font font, string text, float maxWidth, int fontSize, int maxLines, List<string> output)
    {
        if (string.IsNullOrEmpty(text) || maxLines <= 0)
        {
            return;
        }

        var pending = new List<string>();
        string current = string.Empty;
        int start = 0;
        while (start < text.Length)
        {
            int space = text.IndexOf(' ', start);
            int end = space >= 0 ? space : text.Length;
            if (end > start)
            {
                string word = text[start..end];
                string candidate = current.Length == 0 ? word : current + " " + word;
                if (font.GetStringSize(candidate, HorizontalAlignment.Left, -1.0f, fontSize).X <= maxWidth)
                {
                    current = candidate;
                }
                else
                {
                    if (current.Length > 0)
                    {
                        pending.Add(current);
                    }

                    current = word;
                }
            }

            if (space < 0)
            {
                break;
            }

            start = space + 1;
        }

        if (current.Length > 0)
        {
            pending.Add(current);
        }

        if (pending.Count == 0)
        {
            return;
        }

        if (pending.Count <= maxLines)
        {
            for (int i = 0; i < pending.Count; i++)
            {
                output.Add(FitText(font, pending[i], maxWidth, fontSize));
            }

            return;
        }

        for (int i = 0; i < maxLines - 1; i++)
        {
            output.Add(FitText(font, pending[i], maxWidth, fontSize));
        }

        var rest = new System.Text.StringBuilder();
        for (int i = maxLines - 1; i < pending.Count; i++)
        {
            if (rest.Length > 0)
            {
                rest.Append(' ');
            }

            rest.Append(pending[i]);
        }

        output.Add(FitText(font, rest.ToString(), maxWidth, fontSize));
    }

    private static string FitText(Font font, string text, float maxWidth, int fontSize)
    {
        if (text.Length == 0)
        {
            return text;
        }

        if (font.GetStringSize(text, HorizontalAlignment.Left, -1.0f, fontSize).X <= maxWidth)
        {
            return text;
        }

        string trimmed = text;
        while (trimmed.Length > 1 && font.GetStringSize(trimmed + "…", HorizontalAlignment.Left, -1.0f, fontSize).X > maxWidth)
        {
            trimmed = trimmed[..^1];
        }

        return trimmed + "…";
    }

    private static string Int(int value) => value.ToString(CultureInfo.InvariantCulture);
}
