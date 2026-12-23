using System.Text;
using LumenPlayer.Core.Models;
using LumenPlayer.Core.Services;
using LumenPlayer.Engine.Mpv;

var failures = new List<string>();
var successes = new List<string>();

void Check(string name, bool condition, string? details = null)
{
    if (condition)
    {
        successes.Add(name);
        Console.WriteLine($"  OK   {name}{(details is null ? "" : $" — {details}")}");
    }
    else
    {
        failures.Add($"{name}{(details is null ? "" : $" — {details}")}");
        Console.WriteLine($"  FAIL {name}{(details is null ? "" : $" — {details}")}");
    }
}

void Section(string name) => Console.WriteLine($"\n== {name} ==");

var repoRoot = FindRepositoryRoot();
var mpvPath = Path.Combine(repoRoot, "runtime", "mpv", "mpv.exe");
if (!File.Exists(mpvPath))
{
    mpvPath = Path.Combine(repoRoot, "tools", "mpv.exe");
}

if (!File.Exists(mpvPath))
{
    Console.Error.WriteLine("BŁĄD: nie znaleziono mpv.exe. Uruchom scripts/fetch-mpv.ps1.");
    return 2;
}

var sample = args.Length > 0
    ? Path.GetFullPath(args[0])
    : Path.Combine(repoRoot, "tools", "sample-multiaudio.mkv");
if (!File.Exists(sample))
{
    Console.Error.WriteLine($"BŁĄD: brak pliku testowego {sample}.");
    return 2;
}

var tempRoot = Path.Combine(Path.GetTempPath(), "lumen-smoke-" + Guid.NewGuid().ToString("N"));
var logger = new FileLogger(Path.Combine(tempRoot, "logs"), "smoke");
Console.WriteLine($"Lumen Player — test silnika mpv\nmpv: {mpvPath}\nplik: {sample}\nlogi: {tempRoot}");
Console.WriteLine(new string('-', 78));

var engine = new MpvEngine(new MpvEngineOptions
{
    MpvPath = mpvPath,
    LogDirectory = Path.Combine(tempRoot, "logs"),
    Headless = true,
    HardwareDecoding = "no",
    Volume = 80,
    Speed = 1.0,
    ScreenshotDirectory = Path.Combine(tempRoot, "shots")
}, logger);

engine.LogMessage += (_, message) =>
{
    if (message.Contains("error", StringComparison.OrdinalIgnoreCase) ||
        message.Contains("warn", StringComparison.OrdinalIgnoreCase))
    {
        Console.WriteLine($"  mpv  {message}");
    }
};

try
{
    Section("Start silnika");
    await engine.StartAsync();
    Check("mpv uruchomiony i połączony przez IPC", engine.IsRunning);

    Section("Ładowanie pliku i metadane");
    var loaded = await engine.LoadFileAsync(sample, startSeconds: 2.0, autoPlay: true);
    Check("plik załadowany", loaded.Path == Path.GetFullPath(sample), loaded.Path);
    await Task.Delay(700);
    var tracks = await engine.GetTracksAsync();
    Check("3 ścieżki audio", tracks.Count(t => t.Kind == TrackKind.Audio) == 3, string.Join(", ", tracks.Where(t => t.Kind == TrackKind.Audio).Select(t => $"{t.Id}:{t.Language}")));
    Check("1 ścieżka wideo", tracks.Count(t => t.Kind == TrackKind.Video) == 1);
    var info = await engine.GetMediaInfoAsync();
    Check("czas trwania ~45 s", Math.Abs(info.Duration - 45) < 2, info.Duration.ToString("0.0"));
    Check("rozpoznane 1280x720 (demux)", info.VideoWidth == 1280 && info.VideoHeight == 720, $"{info.VideoWidth}x{info.VideoHeight}");
    Check("kodek audio = aac", info.AudioCodec == "aac", info.AudioCodec);
    Check("pozycja odtwarzania > 0", (await engine.GetTimePosAsync() ?? 0) > 0.5, (await engine.GetTimePosAsync())?.ToString("0.00"));

    Section("Sterowanie odtwarzaniem");
    await engine.PauseAsync();
    await Task.Delay(250);
    Check("pauza", await engine.GetPausedAsync() == true);
    await engine.PlayAsync();
    await Task.Delay(300);
    Check("wznowienie", await engine.GetPausedAsync() == false);
    await engine.SeekAsync(10);
    await Task.Delay(350);
    var position = await engine.GetTimePosAsync() ?? -1;
    Check("seek do 10 s", position is > 9 and < 12, position.ToString("0.00"));
    await engine.SetSpeedAsync(2.0);
    await Task.Delay(150);
    Check("prędkość 2x", MpvJson.ToDouble(await engine.GetPropertyAsync("speed")) is > 1.99 and < 2.01);
    await engine.SetSpeedAsync(1.0);
    await engine.SetVolumeAsync(65);
    Check("głośność 65", MpvJson.ToDouble(await engine.GetPropertyAsync("volume")) is > 64.5 and < 65.5);

    Section("Miksowanie wielu ścieżek audio");
    var graph = MpvAudioGraphBuilder.Build([
        new AudioMixTrack(1, 1.0),
        new AudioMixTrack(2, 0.8),
        new AudioMixTrack(3, 0.6)
    ]);
    Check("graf zawiera amix dla 3 wejść", graph is not null && graph.Contains("amix=inputs=3") && graph.Contains("[aid3]"), graph);
    if (graph is not null)
    {
        await engine.SetAudioGraphAsync(graph);
        await Task.Delay(500);
        var applied = MpvJson.ToStringValue(await engine.GetPropertyAsync("lavfi-complex"));
        Check("mpv przyjął graf miksowania", applied == graph);
        var activeTracks = await engine.GetTracksAsync();
        Check("3 ścieżki zaznaczone w mpv", activeTracks.Count(t => t.Kind == TrackKind.Audio && t.IsSelected) == 3,
            string.Join(",", activeTracks.Where(t => t.Kind == TrackKind.Audio).Select(t => $"{t.Id}:{t.IsSelected}")));
    }

    Section("Equalizer na zmiksowanym dźwięku");
    var eq = EqFilterBuilder.Build(3.0, [0, 2, -3, 0, 4, 0, 0, 0, 0, 0], EqPresetLibrary.DefaultFrequencies.ToList());
    Check("filtr EQ zbudowany", eq is not null && eq.Contains("equalizer=f=62.5") && eq.Contains("volume=3dB"), eq);
    var combinedGraph = MpvAudioGraphBuilder.Build(
        [new AudioMixTrack(1, 1.0), new AudioMixTrack(2, 0.8), new AudioMixTrack(3, 0.6)],
        eqPreampDb: 12.0,
        eqGains: [12, 12, 12, 12, 12, 12, 12, 12, 12, 12],
        eqFrequencies: EqPresetLibrary.DefaultFrequencies,
        volumePercent: 130);
    Check("jeden graf: miks, EQ i limitator",
        combinedGraph is not null && combinedGraph.Contains("amix=inputs=3") &&
        combinedGraph.Contains("equalizer=f=62.5") && combinedGraph.Contains("limit=0.4324"),
        combinedGraph);
    if (combinedGraph is not null)
    {
        await engine.SetAudioFilterAsync(null);
        await engine.SetAudioGraphAsync(combinedGraph);
        await engine.SetVolumeAsync(130);
        await Task.Delay(500);
        var appliedGraph = MpvJson.ToStringValue(await engine.GetPropertyAsync("lavfi-complex"));
        Check("mpv przyjął graf z EQ i limitatorem", appliedGraph == combinedGraph);
        var af = MpvJson.ToStringValue(await engine.GetPropertyAsync("af"));
        Check("af pozostaje puste", string.IsNullOrEmpty(af) || af == "[]", af);
        await engine.SetAudioFilterAsync(null);
        await engine.SetAudioGraphAsync(null);
        await engine.SetVolumeAsync(80);
    }

    Section("Filtry obrazu i zoom (właściwości mpv)");
    await engine.SetPropertyAsync("brightness", 12);
    await engine.SetPropertyAsync("contrast", 8);
    await engine.SetPropertyAsync("saturation", -5);
    await engine.SetPropertyAsync("gamma", 3);
    await engine.SetPropertyAsync("sharpen", 0.4);
    await engine.SetPropertyAsync("video-zoom", 0.5);
    await Task.Delay(200);
    Check("brightness", Math.Abs((MpvJson.ToDouble(await engine.GetPropertyAsync("brightness")) ?? 0) - 12) < 0.1);
    Check("contrast", Math.Abs((MpvJson.ToDouble(await engine.GetPropertyAsync("contrast")) ?? 0) - 8) < 0.1);
    Check("saturation", Math.Abs((MpvJson.ToDouble(await engine.GetPropertyAsync("saturation")) ?? 0) + 5) < 0.1);
    Check("gamma", Math.Abs((MpvJson.ToDouble(await engine.GetPropertyAsync("gamma")) ?? 0) - 3) < 0.1);
    Check("sharpen", Math.Abs((MpvJson.ToDouble(await engine.GetPropertyAsync("sharpen")) ?? 0) - 0.4) < 0.01);
    Check("zoom", Math.Abs((MpvJson.ToDouble(await engine.GetPropertyAsync("video-zoom")) ?? 0) - 0.5) < 0.01);
    await engine.SetPropertyAsync("video-zoom", 0);
    await engine.SetPropertyAsync("brightness", 0);
    await engine.SetPropertyAsync("contrast", 0);
    await engine.SetPropertyAsync("saturation", 0);
    await engine.SetPropertyAsync("gamma", 0);
    await engine.SetPropertyAsync("sharpen", 0);

    Section("Pętla A-B i opóźnienia");
    await engine.SetAbLoopAsync(5, 8);
    await Task.Delay(150);
    var a = MpvJson.ToDouble(await engine.GetPropertyAsync("ab-loop-a"));
    var b = MpvJson.ToDouble(await engine.GetPropertyAsync("ab-loop-b"));
    Check("A-B ustawione", a is >= 4.9 and <= 5.1 && b is >= 7.9 and <= 8.1, $"{a}–{b}");
    await engine.SetAbLoopAsync(null, null);
    await engine.SetAudioDelayAsync(0.25);
    Check("audio delay 250 ms", Math.Abs((MpvJson.ToDouble(await engine.GetPropertyAsync("audio-delay")) ?? 0) - 0.25) < 0.001);
    await engine.SetAudioDelayAsync(0);

    Section("Napisy zewnętrzne");
    var subtitlePath = Path.Combine(tempRoot, "sample-multiaudio.pl.srt");
    await File.WriteAllTextAsync(subtitlePath,
        "1\n00:00:01,000 --> 00:00:05,000\nTest napisów Lumen Player\n\n" +
        "2\n00:00:06,000 --> 00:00:10,000\nDruga linia\n", new UTF8Encoding(false));
    await engine.AddSubtitleAsync(subtitlePath, select: true, title: "Test PL", language: "pol");
    await Task.Delay(500);
    var withSubs = await engine.GetTracksAsync();
    Check("napisy dodane i widoczne", withSubs.Any(t => t.Kind == TrackKind.Subtitle && t.IsSelected),
        string.Join(", ", withSubs.Where(t => t.Kind == TrackKind.Subtitle).Select(t => $"{t.Title}:{t.IsSelected}")));

    Section("Powrót do pojedynczej ścieżki");
    await engine.SetAudioGraphAsync(null);
    await engine.SetAudioFilterAsync(null);
    await engine.SetAudioTrackAsync(2);
    await Task.Delay(300);
    Check("aktywna tylko ścieżka 2", MpvJson.ToStringValue(await engine.GetPropertyAsync("aid")) == "2");
    var singleTracks = await engine.GetTracksAsync();
    Check("jedna ścieżka zaznaczona", singleTracks.Count(t => t.Kind == TrackKind.Audio && t.IsSelected) == 1);

    Section("Zatrzymanie");
    await engine.StopPlaybackAsync();
    await Task.Delay(250);
    Check("silnik nadal działa po stop", engine.IsRunning);
    await engine.ShutdownAsync();
    Check("silnik zamknięty", !engine.IsRunning);
}
catch (Exception ex)
{
    failures.Add("wyjątek: " + ex);
    Console.Error.WriteLine(ex);
}
finally
{
    try { await engine.DisposeAsync(); } catch { /* ignore */ }
}

Console.WriteLine(new string('-', 78));
Console.WriteLine($"Wynik: {successes.Count} OK, {failures.Count} błędów.");
if (failures.Count > 0)
{
    Console.WriteLine("Błędy:");
    foreach (var failure in failures) Console.WriteLine(" - " + failure);
    Console.WriteLine($"Logi: {Path.Combine(tempRoot, "logs")}");
    return 1;
}

Console.WriteLine("Test silnika zakończony pomyślnie.");
return 0;

static string FindRepositoryRoot()
{
    var directory = new DirectoryInfo(AppContext.BaseDirectory);
    while (directory is not null)
    {
        if (File.Exists(Path.Combine(directory.FullName, "LumenPlayer.sln")))
        {
            return directory.FullName;
        }
        directory = directory.Parent!;
    }
    return Directory.GetCurrentDirectory();
}
