using System;
using System.IO;
using DarkSpace.Core.Utils;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты атомарной записи JSON-состояния (временный файл + замена).</summary>
public sealed class AtomicJsonFileTests : IDisposable
{
    private readonly string _directory;

    public AtomicJsonFileTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "darkspace-atomic-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public void Write_CreatesFile_ReplacesContent_AndLeavesNoTempFile()
    {
        string path = Path.Combine(_directory, "wallet.json");

        AtomicJsonFile.Write(path, "{\"balance\":1}");
        Assert.Equal("{\"balance\":1}", File.ReadAllText(path));
        Assert.False(File.Exists(AtomicJsonFile.TempPath(path)));

        // Замена поверх существующего файла не оставляет временных артефактов.
        AtomicJsonFile.Write(path, "{\"balance\":2}");
        Assert.Equal("{\"balance\":2}", File.ReadAllText(path));
        Assert.False(File.Exists(AtomicJsonFile.TempPath(path)));
        Assert.Single(Directory.GetFiles(_directory));
    }

    [Fact]
    public void Write_CreatesMissingDirectories()
    {
        string path = Path.Combine(_directory, "nested", "deeper", "state.json");
        AtomicJsonFile.Write(path, "{}");
        Assert.True(File.Exists(path));
        Assert.False(File.Exists(AtomicJsonFile.TempPath(path)));
    }

    [Fact]
    public void TryWrite_Failure_ReturnsFalseWithError_AndKeepsOriginalFile()
    {
        string path = Path.Combine(_directory, "wallet.json");
        AtomicJsonFile.Write(path, "{\"balance\":7}");

        // Целевой путь занят каталогом — замена невозможна.
        string blocked = Path.Combine(_directory, "blocked.json");
        Directory.CreateDirectory(blocked);
        Assert.False(AtomicJsonFile.TryWrite(blocked, "{}", out Exception? error));
        Assert.NotNull(error);
        Assert.False(File.Exists(AtomicJsonFile.TempPath(blocked)));

        // Исходный файл остался целым.
        Assert.Equal("{\"balance\":7}", File.ReadAllText(path));
    }

    [Fact]
    public void TryWrite_Success_ReturnsTrueWithoutError()
    {
        string path = Path.Combine(_directory, "ok.json");
        Assert.True(AtomicJsonFile.TryWrite(path, "{\"ok\":true}", out Exception? error));
        Assert.Null(error);
        Assert.Equal("{\"ok\":true}", File.ReadAllText(path));
    }

    [Fact]
    public void TempPath_IsSiblingOfTarget()
    {
        string path = Path.Combine(_directory, "file.json");
        Assert.Equal(path + AtomicJsonFile.TempSuffix, AtomicJsonFile.TempPath(path));
        Assert.Equal(_directory, Path.GetDirectoryName(AtomicJsonFile.TempPath(path)));
    }
}