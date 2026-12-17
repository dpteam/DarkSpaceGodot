using System;
using System.IO;
using System.Text;

namespace DarkSpace.Tests.Unit;

internal static class MultiStarTestKit
{
    public static string RequireRepoRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "DarkSpace.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Не найден корень репозитория (DarkSpace.sln).");
    }

    public static string StripComments(string source)
    {
        var builder = new StringBuilder(source.Length);
        string[] lines = source.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        foreach (string line in lines)
        {
            string trimmed = line.TrimStart();
            if (trimmed.StartsWith("//", StringComparison.Ordinal))
            {
                continue;
            }

            int comment = line.IndexOf("//", StringComparison.Ordinal);
            if (comment >= 0)
            {
                builder.Append(line, 0, comment);
            }
            else
            {
                builder.Append(line);
            }

            builder.Append('\n');
        }

        return builder.ToString();
    }
}
