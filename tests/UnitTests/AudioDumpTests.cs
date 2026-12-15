using System;
using System.IO;
using DarkSpace.Core.Audio;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Отладочный дамп WAV в каталог из переменной окружения <c>DARKSPACE_AUDIO_DUMP_DIR</c>
/// (только для офлайн-анализа ffmpeg; в обычном прогоне тестов ничего не пишет).
/// </summary>
public class AudioDumpTests
{
    [Fact]
    public void OptionalDump_DumpsWavFilesForOfflineAnalysis()
    {
        string? directory = Environment.GetEnvironmentVariable("DARKSPACE_AUDIO_DUMP_DIR");
        if (string.IsNullOrWhiteSpace(directory))
        {
            return;
        }

        Directory.CreateDirectory(directory);
        Dump(directory, "ui_hover", () => AudioBank.RenderUi(UiCue.Hover));
        Dump(directory, "ui_click", () => AudioBank.RenderUi(UiCue.Click));
        Dump(directory, "ui_confirm", () => AudioBank.RenderUi(UiCue.Confirm));
        Dump(directory, "ui_back", () => AudioBank.RenderUi(UiCue.Back));
        Dump(directory, "ui_denied", () => AudioBank.RenderUi(UiCue.Denied));
        Dump(directory, "ui_error", () => AudioBank.RenderUi(UiCue.Error));
        Dump(directory, "ui_type0", () => AudioBank.RenderUi(UiCue.Type, 0));
        Dump(directory, "ui_panel_open", () => AudioBank.RenderUi(UiCue.PanelOpen));
        Dump(directory, "ui_panel_close", () => AudioBank.RenderUi(UiCue.PanelClose));
        Dump(directory, "menu_ambience", () => AudioBank.RenderMenuAmbience());
        Dump(directory, "space_ambience", () => AudioBank.RenderSpaceLoop());
        Dump(directory, "plasma_whistler", () => AudioBank.RenderSpaceEvent(SfxCue.PlasmaWhistler, 0));
        Dump(directory, "plasma_chorus", () => AudioBank.RenderSpaceEvent(SfxCue.PlasmaChorus, 0));
        Dump(directory, "plasma_crackle", () => AudioBank.RenderSpaceEvent(SfxCue.PlasmaCrackle, 0));
        Dump(directory, "portal_absorb", () => AudioBank.RenderPortalAbsorb());
        Dump(directory, "portal_hold", () => AudioBank.RenderPortalHold());
        Dump(directory, "portal_impact", () => AudioBank.RenderPortalImpact());
        Dump(directory, "portal_release", () => AudioBank.RenderPortalRelease());
        Dump(directory, "cockpit_hum", () => AudioBank.RenderCockpitHum());
        Dump(directory, "engine_thrust_025", () => AudioBank.RenderEngineThrust(0.25f));
        Dump(directory, "engine_thrust_060", () => AudioBank.RenderEngineThrust(0.6f));
        Dump(directory, "engine_thrust_100", () => AudioBank.RenderEngineThrust(1.0f));
        Assert.True(true);
    }

    private static void Dump(string directory, string name, Func<PcmBuffer> factory)
    {
        PcmBuffer buffer = factory();
        string path = Path.Combine(directory, "zz_audioA_" + name + ".wav");
        File.WriteAllBytes(path, PcmWavWriter.ToWavBytes(buffer));
        Assert.True(new FileInfo(path).Length > 44);
    }
}
