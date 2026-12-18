using System;
using System.IO;
using System.Text;
using DarkSpace.Core.Media;
using DarkSpace.Core.Media.Reader;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Набор данных для тестов панели чтения СМИ: небольшие сцены, перекраска статей, поиск корня
/// репозитория и вырезание комментариев для проверок запрещённых API.
/// </summary>
internal static class MediaReaderTestKit
{
    /// <summary>Строит сцену из двух изданий и трёх статей разных тем.</summary>
    /// <param name="tabloid">Таблоид.</param>
    /// <param name="science">Научный журнал.</param>
    /// <param name="cosmic">Космическая новость (важность 700).</param>
    /// <param name="crime">Криминальная новость (важность 400).</param>
    /// <param name="war">Военная новость (важность 900).</param>
    public static MediaState Scene(
        out MediaOutlet tabloid,
        out MediaOutlet science,
        out MediaArticle cosmic,
        out MediaArticle crime,
        out MediaArticle war)
    {
        tabloid = MediaTestKit.Outlet(MediaOutletKind.Tabloid, index: 0);
        science = MediaTestKit.Outlet(MediaOutletKind.ScienceJournal, index: 1);
        var state = new MediaState(MediaTestKit.WorldSeed, 30_000L);
        state.AddOutlets(new[] { tabloid, science });
        cosmic = MediaTestKit.Article(tabloid, MediaEventKind.Supernova, 11UL, 700);
        crime = MediaTestKit.Article(science, MediaEventKind.PlayerWanted, 12UL, 400);
        war = MediaTestKit.Article(tabloid, MediaEventKind.War, 13UL, 900);
        state.Feed.AddRange(new[] { cosmic, crime, war });
        state.AdvanceTo(LatestPublished(state) + 1L);
        return state;
    }

    /// <summary>Строит сцену, где два издания освещают одно событие (две версии).</summary>
    /// <param name="agency">Галактическое агентство.</param>
    /// <param name="tabloid">Таблоид.</param>
    /// <param name="agencyArticle">Версия агентства.</param>
    /// <param name="tabloidArticle">Версия таблоида.</param>
    public static MediaState VersionScene(
        out MediaOutlet agency,
        out MediaOutlet tabloid,
        out MediaArticle agencyArticle,
        out MediaArticle tabloidArticle)
    {
        agency = MediaTestKit.Outlet(MediaOutletKind.NewsAgency, index: 4);
        tabloid = MediaTestKit.Outlet(MediaOutletKind.Tabloid, index: 5);
        var state = new MediaState(MediaTestKit.WorldSeed, 30_000L);
        state.AddOutlets(new[] { agency, tabloid });
        MediaEventSignal signal = MediaTestKit.Signal(MediaEventKind.Supernova, 77UL, 800);
        agencyArticle = MediaTestKit.ArticleGenerator.Generate(agency, signal, MediaTestKit.Observer);
        tabloidArticle = MediaTestKit.ArticleGenerator.Generate(tabloid, signal, MediaTestKit.Observer);
        state.Feed.AddRange(new[] { agencyArticle, tabloidArticle });
        state.AdvanceTo(LatestPublished(state) + 1L);
        return state;
    }

    /// <summary>Меняет статус достоверности статьи, синхронизируя флаги слуха и опровержения.</summary>
    /// <param name="article">Статья.</param>
    /// <param name="verification">Новый статус.</param>
    public static MediaArticle WithVerification(MediaArticle article, MediaVerification verification)
    {
        MediaArticle changed = article with
        {
            Verification = verification,
            IsRumor = verification == MediaVerification.Rumor,
            IsRetraction = verification == MediaVerification.Retracted,
        };
        changed.Validate();
        return changed;
    }

    /// <summary>Самая поздняя секунда публикации в ленте.</summary>
    /// <param name="state">Состояние СМИ.</param>
    public static long LatestPublished(MediaState state)
    {
        MediaArticle[] articles = state.Feed.CaptureArticles();
        long latest = 0L;
        for (int i = 0; i < articles.Length; i++)
        {
            if (articles[i].PublishedSecond > latest)
            {
                latest = articles[i].PublishedSecond;
            }
        }

        return latest;
    }

    /// <summary>Находит корень репозитория по файлу решения.</summary>
    public static string RequireRepoRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory != null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "DarkSpace.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Не найден корень репозитория (DarkSpace.sln).");
    }

    /// <summary>Убирает строчные и блочные комментарии, чтобы проверять только код.</summary>
    /// <param name="code">Исходный текст.</param>
    public static string StripComments(string code)
    {
        var builder = new StringBuilder(code.Length);
        bool inLine = false;
        bool inBlock = false;
        bool inString = false;
        for (int i = 0; i < code.Length; i++)
        {
            char current = code[i];
            char next = i + 1 < code.Length ? code[i + 1] : '\0';
            if (inLine)
            {
                if (current == '\n')
                {
                    inLine = false;
                    builder.Append(current);
                }

                continue;
            }

            if (inBlock)
            {
                if (current == '*' && next == '/')
                {
                    inBlock = false;
                    i++;
                }

                continue;
            }

            if (inString)
            {
                builder.Append(current);
                if (current == '\\' && next != '\0')
                {
                    builder.Append(next);
                    i++;
                }
                else if (current == '"')
                {
                    inString = false;
                }

                continue;
            }

            if (current == '/' && next == '/')
            {
                inLine = true;
                i++;
                continue;
            }

            if (current == '/' && next == '*')
            {
                inBlock = true;
                i++;
                continue;
            }

            if (current == '"')
            {
                inString = true;
            }

            builder.Append(current);
        }

        return builder.ToString();
    }

    /// <summary>Снимок порядка строк для проверки детерминизма.</summary>
    /// <param name="model">Модель чтения.</param>
    public static string RowSignature(MediaReaderModel model)
    {
        var builder = new StringBuilder(model.Rows.Count * 24);
        builder.Append(model.Tab).Append('|').Append(model.Sort).Append('|').Append(model.TitleMode).Append('\n');
        for (int i = 0; i < model.Rows.Count; i++)
        {
            MediaReaderRow row = model.Rows[i];
            builder.Append(row.Index).Append(';')
                .Append(row.ArticleId.ToString("X16")).Append(';')
                .Append(row.Title).Append(';')
                .Append(row.BadgeLine).Append(';')
                .Append(row.IsSelected ? '1' : '0').Append(';')
                .Append(row.Meta).Append('\n');
        }

        if (model.Detail is { } detail)
        {
            builder.Append("detail;")
                .Append(detail.Title).Append(';')
                .Append(detail.AlienTitle).Append(';')
                .Append(detail.CoordinatesLine).Append(';')
                .Append(detail.ReadAlong.TotalDurationMs).Append(';')
                .Append(detail.VersionCount).Append('\n');
        }

        return builder.ToString();
    }
}
