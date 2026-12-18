using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using DarkSpace.Core.Audio;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Каталог и синтез процедурной музыки, детерминизм треков, модель проигрывателя,
/// сохранение/миграция настроек и отсутствие запрещённых API в новом ядре.
/// </summary>
public sealed class MusicPlayerTests
{
    [Fact]
    public void Catalog_IsStableAndCoversAllMoods()
    {
        Assert.Equal(4, MusicCatalog.Count);
        Assert.Equal(MusicTrackId.Menu, MusicCatalog.Get(0).Id);
        Assert.Equal(MusicTrackId.Hub, MusicCatalog.Get(1).Id);
        Assert.Equal(MusicTrackId.Flight, MusicCatalog.Get(2).Id);
        Assert.Equal(MusicTrackId.Alarm, MusicCatalog.Get(3).Id);
        Assert.Equal(MusicTrackId.Menu, MusicCatalog.Get(-4).Id);
        Assert.Equal(3, MusicCatalog.NormalizeIndex(-1));

        var ids = new HashSet<MusicTrackId>();
        var titles = new HashSet<string>(StringComparer.Ordinal);
        foreach (MusicTrackDefinition track in MusicCatalog.All)
        {
            Assert.True(ids.Add(track.Id), $"дубликат трека {track.Id}");
            Assert.True(titles.Add(track.Title), $"дубликат названия {track.Title}");
            Assert.False(string.IsNullOrWhiteSpace(track.Title));
            Assert.False(string.IsNullOrWhiteSpace(track.Mood));
            Assert.InRange(track.Bpm, 40, 200);
            Assert.True(track.Bars > 0);
            Assert.NotEmpty(track.Progression);
            Assert.InRange(track.RootMidi, 21, 96);
            Assert.InRange(track.TargetRmsDb, -40f, -12f);
            Assert.InRange(track.PeakCeilingDb, -18f, -3f);
        }

        Assert.Equal(MusicTrackId.Menu, MusicCatalog.ForState(AudioState.Menu));
        Assert.Equal(MusicTrackId.Menu, MusicCatalog.ForState(AudioState.None));
        Assert.Equal(MusicTrackId.Hub, MusicCatalog.ForState(AudioState.Docked));
        Assert.Equal(MusicTrackId.Flight, MusicCatalog.ForState(AudioState.Flight));
        Assert.Equal(MusicTrackId.Flight, MusicCatalog.ForState(AudioState.Planet));
        Assert.Equal(MusicTrackId.Flight, MusicCatalog.ForState(AudioState.Underwater));
        Assert.Equal(2, MusicCatalog.IndexOf(MusicTrackId.Flight));
        Assert.True(MusicCatalog.IsDefined(MusicTrackId.Alarm));
        Assert.False(MusicCatalog.IsDefined((MusicTrackId)42));
    }

    [Fact]
    public void Synth_EachTrack_IsDeterministic()
    {
        foreach (MusicTrackId track in Enum.GetValues<MusicTrackId>())
        {
            byte[] first = PcmEncoder.Encode16Le(MusicSynth.Render(track));
            byte[] second = PcmEncoder.Encode16Le(MusicSynth.Render(track));
            Assert.Equal(first, second);
            Assert.Equal(PcmEncoder.Encode16Le(AudioBank.RenderMusic(track)), first);
        }
    }

    [Fact]
    public void Synth_TracksDifferAndStayInLoopBudget()
    {
        var hashes = new HashSet<string>(StringComparer.Ordinal);
        foreach (MusicTrackDefinition definition in MusicCatalog.All)
        {
            PcmBuffer buffer = MusicSynth.Render(definition.Id);
            Assert.Equal(MusicSynth.SampleRate, buffer.SampleRate);
            Assert.Equal(2, buffer.Channels);

            double beat = 60.0 / definition.Bpm;
            int expectedFrames = (int)Math.Round(definition.Bars * MusicSynth.BeatsPerBar * beat * MusicSynth.SampleRate);
            Assert.Equal(expectedFrames, buffer.Frames);
            Assert.True(buffer.Frames > MusicSynth.SampleRate * 8, "трек короче 8 секунд");

            double rmsDb = PcmOps.ToDb(buffer.Rms());
            double peakDb = PcmOps.ToDb(buffer.Peak());
            Assert.InRange(rmsDb, definition.TargetRmsDb - 5.0, definition.TargetRmsDb + 1.5);
            Assert.True(peakDb <= definition.PeakCeilingDb + 0.2f, $"{definition.Id}: пик {peakDb} dBFS");
            Assert.True(peakDb <= -1.0, $"{definition.Id}: клиппинг {peakDb} dBFS");
            Assert.True(buffer.DcOffset() < 0.01f, $"{definition.Id}: DC {buffer.DcOffset()}");
            Assert.True(LoopTools.SeamDiscontinuity(buffer) < 0.05f, $"{definition.Id}: шов лупа");
            for (int i = 0; i < buffer.Frames; i++)
            {
                Assert.True(float.IsFinite(buffer.Left[i]), $"{definition.Id}: не-число слева");
                Assert.True(float.IsFinite(buffer.Right[i]), $"{definition.Id}: не-число справа");
            }

            hashes.Add(Convert.ToHexString(PcmEncoder.Encode16Le(buffer)));
        }

        Assert.Equal(MusicCatalog.Count, hashes.Count);
    }

    [Fact]
    public void PlayerModel_SelectsWrapsAndTracksContext()
    {
        var settings = new MusicSettings();
        var model = new MusicPlayerModel(settings);
        Assert.True(model.Settings.AutoByContext);
        Assert.True(model.IsPlaying);
        Assert.Equal(MusicTrackId.Menu, model.Current.Id);

        Assert.False(model.Select(MusicTrackId.Menu));
        Assert.False(settings.AutoByContext);

        Assert.True(model.Next());
        Assert.Equal(MusicTrackId.Hub, settings.Track);
        Assert.True(model.Previous());
        Assert.Equal(MusicTrackId.Menu, settings.Track);
        Assert.True(model.Previous());
        Assert.Equal(MusicTrackId.Alarm, settings.Track);
        Assert.True(model.SelectIndex(MusicCatalog.Count + 1));
        Assert.Equal(MusicTrackId.Hub, settings.Track);

        Assert.False(model.ApplyContext(AudioState.Docked));
        Assert.True(model.Select(MusicTrackId.Menu));
        Assert.True(model.SetAutoByContext(true));
        Assert.True(model.ApplyContext(AudioState.Docked));
        Assert.Equal(MusicTrackId.Hub, settings.Track);
        Assert.False(model.ApplyContext(AudioState.Docked));
        Assert.True(model.ApplyContext(AudioState.Flight));
        Assert.Equal(MusicTrackId.Flight, settings.Track);

        Assert.True(model.SetPlaying(false));
        Assert.False(model.IsPlaying);
        Assert.False(model.SetPlaying(false));
        Assert.True(model.TogglePlayback());
        Assert.True(model.SetEnabled(false));
        Assert.False(model.IsPlaying);
        Assert.False(model.SetEnabled(false));
    }

    [Fact]
    public void Settings_RoundTripAndNormalizeMusicSection()
    {
        var original = new GameSettings();
        Assert.True(original.Music.Enabled);
        Assert.True(original.Music.Playing);
        Assert.True(original.Music.AutoByContext);
        Assert.Equal(MusicTrackId.Menu, original.Music.Track);
        Assert.Equal(MusicSettings.DefaultCrossfadeSeconds, original.Music.CrossfadeSeconds);

        original.Music.Enabled = false;
        original.Music.Playing = false;
        original.Music.AutoByContext = false;
        original.Music.Track = MusicTrackId.Alarm;
        original.Music.CrossfadeSeconds = 2.7f;

        string json = original.ToJson();
        Assert.Contains("\"music\"", json, StringComparison.Ordinal);
        Assert.Contains("\"crossfadeSeconds\": 2.7", json, StringComparison.Ordinal);

        Assert.True(GameSettings.TryFromJson(json, out GameSettings parsed));
        Assert.False(parsed.Music.Enabled);
        Assert.False(parsed.Music.Playing);
        Assert.False(parsed.Music.AutoByContext);
        Assert.Equal(MusicTrackId.Alarm, parsed.Music.Track);
        Assert.Equal(2.7f, parsed.Music.CrossfadeSeconds, 4);

        GameSettings clone = original.Clone();
        clone.Music.Track = MusicTrackId.Hub;
        Assert.Equal(MusicTrackId.Alarm, original.Music.Track);
        Assert.Equal(MusicTrackId.Hub, clone.Music.Track);
    }

    [Fact]
    public void Settings_OldFileWithoutMusicSection_GetsDefaults()
    {
        const string legacy = "{\"masterVolume\": 0.5, \"spacePlasma\": false}";
        Assert.True(GameSettings.TryFromJson(legacy, out GameSettings parsed));
        Assert.True(parsed.Music.Enabled);
        Assert.True(parsed.Music.Playing);
        Assert.True(parsed.Music.AutoByContext);
        Assert.Equal(MusicTrackId.Menu, parsed.Music.Track);
        Assert.Equal(MusicSettings.DefaultCrossfadeSeconds, parsed.Music.CrossfadeSeconds);

        // Повреждённые значения внутри секции не ломают загрузку: трек и кроссфейд нормализуются.
        const string damaged = "{\"music\": {\"track\": 99, \"crossfadeSeconds\": 900}}";
        Assert.True(GameSettings.TryFromJson(damaged, out GameSettings normalized));
        Assert.Equal(MusicTrackId.Menu, normalized.Music.Track);
        Assert.Equal(MusicSettings.MaxCrossfadeSeconds, normalized.Music.CrossfadeSeconds);

        normalized.Music.CrossfadeSeconds = float.NaN;
        normalized.Normalize();
        Assert.Equal(MusicSettings.DefaultCrossfadeSeconds, normalized.Music.CrossfadeSeconds);
    }

    [Fact]
    public void CoreMusicSources_DoNotUseForbiddenApis()
    {
        string directory = Path.Combine(RequireRepoRoot(), "src", "Core", "Audio");
        string[] files =
        {
            Path.Combine(directory, "MusicCatalog.cs"),
            Path.Combine(directory, "MusicSettings.cs"),
            Path.Combine(directory, "MusicPlayerModel.cs"),
            Path.Combine(directory, "MusicSynth.cs"),
        };
        string[] forbidden =
        {
            "DateTime",
            "DateTimeOffset",
            "System.Random",
            "new Random(",
            "Random.Shared",
            "Guid",
            "GetHashCode",
            "Godot",
            "Console.WriteLine",
            "Thread.Sleep",
            "Stopwatch",
            "Environment.TickCount",
            "WorldSimulation",
            "SimulationSnapshot",
            "SnapshotDigest",
        };
        foreach (string file in files)
        {
            Assert.True(File.Exists(file), $"нет файла {file}");
            string code = StripComments(File.ReadAllText(file));
            foreach (string token in forbidden)
            {
                Assert.DoesNotContain(token, code, StringComparison.Ordinal);
            }
        }

        string synth = File.ReadAllText(Path.Combine(directory, "MusicSynth.cs"));
        Assert.Contains("DeterministicRandom", synth, StringComparison.Ordinal);
        Assert.Contains("AudioSeeds.Music", synth, StringComparison.Ordinal);
        string catalog = File.ReadAllText(Path.Combine(directory, "MusicCatalog.cs"));
        Assert.Contains("MusicTrackId.Alarm", catalog, StringComparison.Ordinal);
    }

    [Fact]
    public void SettingsPanel_WiresMusicPlayerWithoutSceneChanges()
    {
        string root = RequireRepoRoot();
        string panel = File.ReadAllText(Path.Combine(root, "src", "UI", "Menus", "SettingsPanel.cs"));
        Assert.Contains("SetupMusicRow()", panel, StringComparison.Ordinal);
        Assert.Contains("MusicPlayerButton", panel, StringComparison.Ordinal);
        Assert.Contains("new MusicPlayerPanel", panel, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(root, "src", "UI", "Menus", "MusicPlayerPanel.cs")));

        // Новых сцен нет: проигрыватель строится кодом, разметка настроек не менялась.
        string scene = File.ReadAllText(Path.Combine(root, "src", "UI", "Menus", "SettingsPanel.tscn"));
        Assert.DoesNotContain("MusicPlayer", scene, StringComparison.Ordinal);
        Assert.DoesNotContain("MusicPage", scene, StringComparison.Ordinal);
    }

    private static string RequireRepoRoot()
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

    private static string StripComments(string source)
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