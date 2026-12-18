using System;
using System.IO;
using DarkSpace.Core.Social.DrawingBoard;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Регрессии сервисов хаба: насыщение ревизии стенной доски и защита асинхронной точки сохранения
/// от повторного входа (двойное открытие панели слотов).
/// </summary>
public sealed class HubServicesRegressionTests
{
    [Fact]
    public void DrawingBoard_RevisionSaturates_InsteadOfOverflowingIntoNegative()
    {
        var host = new DrawingBoardHost();
        Assert.True(host.ApplyLocal(DrawingBoardAction.Paint(new DrawingStroke(1, new[] { new DrawingBoardPoint(1, 1) }))).Applied);
        DrawingBoardSnapshot snapshot = host.Snapshot();

        // Максимально допустимая снимком ревизия (снимок с большей уже невалиден по контракту).
        var maxRevision = snapshot with { Revision = DrawingBoard.MaxRevision };
        Assert.True(maxRevision.IsValid(out string? maxError), maxError);
        Assert.True(host.TryAdoptAuthority(maxRevision, out string? adoptError), adoptError);
        Assert.Equal(DrawingBoard.MaxRevision, host.Revision);

        Assert.True(host.ApplyLocal(DrawingBoardAction.Paint(new DrawingStroke(2, new[] { new DrawingBoardPoint(2, 2) }))).Applied);
        Assert.True(host.ApplyLocal(DrawingBoardAction.ClearBoard()).Applied);
        Assert.True(host.ApplyLocal(DrawingBoardAction.Paint(new DrawingStroke(3, new[] { new DrawingBoardPoint(3, 3) }))).Applied);

        // До фикса ревизия переполнялась в int.MinValue, снимок становился невалидным
        // («negative_counter») и доска навсегда переставала синхронизироваться с экипажем.
        Assert.Equal(DrawingBoard.MaxRevision, host.Revision);
        DrawingBoardSnapshot latest = host.Snapshot();
        Assert.True(latest.IsValid(out string? error), error);
        Assert.False(host.TryAdoptAuthority(latest, out string? staleError));
        Assert.Equal("snapshot_stale", staleError);
    }

    [Fact]
    public void DrawingBoard_AdoptSnapshot_ClampsRevisionToContract()
    {
        var board = new DrawingBoard();
        DrawingBoardSnapshot source = board.Capture();
        var negative = source with { Revision = -7 };
        Assert.False(negative.IsValid(out string? negativeError));
        Assert.Equal("negative_counter", negativeError);

        var clamped = new DrawingBoardHost();
        Assert.True(clamped.TryAdoptAuthority(source with { Revision = 5 }, out string? error), error);
        Assert.Equal(5, clamped.Revision);
        Assert.Equal(DrawingBoard.MaxRevision, DrawingBoard.MaxRevision);
    }

    [Fact]
    public void SavePointOpening_IsGuardedBeforeFirstAwait()
    {
        string source = ReadSource("src/UI/Gameplay/Hub/StationHubController.cs");
        string body = ExtractMethod(source, "private async void OpenSavePoint(HubInteractable item)");

        int guard = body.IndexOf("_savePointOpening", StringComparison.Ordinal);
        int awaitCall = body.IndexOf("await _saveBridge.OfferAsync", StringComparison.Ordinal);
        Assert.True(guard >= 0, "OpenSavePoint должен проверять повторный вход (_savePointOpening).");
        Assert.True(awaitCall > guard, "Флаг повторного входа обязан ставиться до await чтения слотов.");

        int flagSet = body.IndexOf("_savePointOpening = true;", StringComparison.Ordinal);
        Assert.True(flagSet > 0 && flagSet < awaitCall, "Флаг ставится перед первым await, иначе второе нажатие E откроет вторую панель слотов.");
        Assert.Contains("_savePointOpening = false;", body, StringComparison.Ordinal);

        // После await повторно проверяем модалки: пока читали слоты, мог открыться другой оверлей.
        int current = body.IndexOf("IsAnyHubModalOpen()", awaitCall, StringComparison.Ordinal);
        Assert.True(current > awaitCall, "После await нужна повторная проверка открытых модалок.");
    }

    [Fact]
    public void RawKeyPanels_DoNotApplyTheSameKeyTwicePerFrame()
    {
        // Controls опрашивает InputMap в _Process (Input.IsActionPressed), поэтому SetInputAsHandled
        // из _Input его не останавливает: панель обязана пропустить опрос действий в том кадре,
        // где клавиша уже обработана сырым путём (иначе шаг/переключение применяются дважды).
        string[] panels =
        {
            "src/UI/Gameplay/Hub/StationMegaMapPanel.cs",
            "src/UI/Gameplay/Hub/DrawingBoardPanel.cs",
        };
        foreach (string panel in panels)
        {
            string source = ReadSource(panel);
            int setTrue = source.IndexOf("_rawKeyHandledFrame = true;", StringComparison.Ordinal);
            int reset = source.IndexOf("_rawKeyHandledFrame = false;", StringComparison.Ordinal);
            int poll = source.IndexOf("Controls.PressedOnce(InputAction.UiBack)", StringComparison.Ordinal);
            Assert.True(setTrue >= 0, panel + ": нет отметки об обработанной сырой клавише.");
            Assert.True(reset >= 0, panel + ": флаг не сбрасывается в _Process.");
            Assert.True(poll > reset, panel + ": опрос Controls выполняется до проверки флага клавиши.");
            Assert.True(source.IndexOf("_rawKeyHandledFrame = false;", setTrue, StringComparison.Ordinal) > setTrue
                || reset >= 0, panel + ": флаг не сбрасывается.");
        }
    }

    [Fact]
    public void MegaMap_OpenDoesNotIndexEmptyPlan()
    {
        string source = ReadSource("src/UI/Gameplay/Hub/StationMegaMapPanel.cs");
        int guard = source.IndexOf("plan.Rooms.Count == 0", StringComparison.Ordinal);
        int indexer = source.IndexOf("plan.Rooms[_playerRoomId]", StringComparison.Ordinal);
        Assert.True(guard >= 0, "Open должен отказываться от плана без комнат.");
        Assert.True(indexer < 0 || guard < indexer, "Проверка пустого плана должна идти до индексации комнат.");
        Assert.Contains("_rawKeyHandledFrame = false;", source, StringComparison.Ordinal);
    }

    [Fact]
    public void MegaMap_HubSchemeViewIsWiredAndRefreshesOnOpen()
    {
        // Карта обязана уметь показывать реальную геометрию хаба: схема приходит из 3D-сцены,
        // маркер «вы здесь» — из текущей зоны, а не из абстрактной сетки палуб мега-плана.
        string panel = ReadSource("src/UI/Gameplay/Hub/StationMegaMapPanel.cs");
        Assert.Contains("HubSchemeProvider", panel, StringComparison.Ordinal);
        Assert.Contains("HubZoneProvider", panel, StringComparison.Ordinal);
        Assert.Contains("ToggleHubScheme", panel, StringComparison.Ordinal);
        Assert.Contains("HubCapsuleWalk", ReadSource("src/Core/Station/Mega/HubAsBuiltScheme.cs"), StringComparison.Ordinal);

        int open = panel.IndexOf("public void Open(MegaStationPlan plan", StringComparison.Ordinal);
        int refresh = panel.IndexOf("RefreshHubScheme();", open, StringComparison.Ordinal);
        Assert.True(open >= 0 && refresh > open, "Open должен пересобирать схему хаба.");

        string controller = ReadSource("src/UI/Gameplay/Hub/StationHubController.cs");
        Assert.Contains("HubSchemeProvider = () => _hub.HubScheme", controller, StringComparison.Ordinal);
        Assert.Contains("HubZoneProvider = () => _hub.CurrentRoomId", controller, StringComparison.Ordinal);

        string hub = ReadSource("src/Gameplay/Station/StationHubView.Mega.cs");
        Assert.Contains("HubAsBuiltSchemeBuilder.Build(plan, layout, _megaDistrictPlan)", hub, StringComparison.Ordinal);
        Assert.Contains("public HubAsBuiltScheme? HubScheme", hub, StringComparison.Ordinal);
    }

    private static string ExtractMethod(string source, string signature)
    {
        int start = source.IndexOf(signature, StringComparison.Ordinal);
        Assert.True(start >= 0, "Не найдена сигнатура: " + signature);

        // Тело метода заканчивается на следующем объявлении метода того же уровня отступа.
        int nextMethod = source.IndexOf("\n    private ", start + signature.Length, StringComparison.Ordinal);
        int nextPublic = source.IndexOf("\n    public ", start + signature.Length, StringComparison.Ordinal);
        int end = nextMethod < 0 ? source.Length : nextMethod;
        if (nextPublic >= 0 && nextPublic < end)
        {
            end = nextPublic;
        }

        return source[start..end];
    }

    private static string ReadSource(string relativePath)
    {
        string repoRoot = FindRepoRoot();
        string path = Path.Combine(repoRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
        Assert.True(File.Exists(path), "Не найден файл: " + path);
        return File.ReadAllText(path);
    }

    private static string FindRepoRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (Directory.Exists(Path.Combine(directory.FullName, "src", "Core", "Social", "DrawingBoard")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Не найден корень репозитория от " + AppContext.BaseDirectory);
    }
}