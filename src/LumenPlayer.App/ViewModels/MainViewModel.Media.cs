using System.Windows;
using System.Windows.Threading;
using LumenPlayer.Core.Localization;
using LumenPlayer.Core.Models;
using LumenPlayer.Core.Services;
using LumenPlayer.Engine.Mpv;

namespace LumenPlayer.App.ViewModels;

public sealed partial class MainViewModel
{
    private string _audioTrackSummary = LocalizationService.Instance.T("Brak ścieżek audio");
    private bool _applyingPreset;
    private double _panDragBaseX;
    private double _panDragBaseY;
    private double _panDragAccumX;
    private double _panDragAccumY;
    private Size _panViewport = new(1280, 720);
    private readonly SemaphoreSlim _audioGraphGate = new(1, 1);
    private double _lastAudioGraphVolume = 100;

    public string AudioTrackSummary
    {
        get => _audioTrackSummary;
        private set => SetProperty(ref _audioTrackSummary, value);
    }

    public bool HasAudioTracks => AudioTracks.Count > 0;

    private void OnMixTimerTick(object? sender, EventArgs e)
    {
        _mixTimer.Stop();
        Observe(ApplyAudioMixAsync(save: true));
    }

    private void OnEqTimerTick(object? sender, EventArgs e)
    {
        _eqTimer.Stop();
        Observe(ApplyEqAsync());
    }

    private void OnVideoTimerTick(object? sender, EventArgs e)
    {
        _videoTimer.Stop();
        if (_engine is not { IsRunning: true } || _pendingProperties.Count == 0)
        {
            return;
        }

        var pending = new Dictionary<string, object>(_pendingProperties, StringComparer.Ordinal);
        _pendingProperties.Clear();
        _ = FlushPropertiesAsync(pending);
    }

    private async Task FlushPropertiesAsync(Dictionary<string, object> properties)
    {
        if (_engine is not { IsRunning: true }) return;
        foreach (var (name, value) in properties)
        {
            try
            {
                await _engine.SetPropertyAsync(name, value);
            }
            catch (Exception ex)
            {
                _logger.Warn($"Nie udało się ustawić właściwości mpv '{name}': {ex.Message}");
                return;
            }
        }
    }

    private void QueueProperty(string name, object value)
    {
        if (_engine is not { IsRunning: true })
        {
            return;
        }

        _pendingProperties[name] = value;
        _videoTimer.Stop();
        _videoTimer.Start();
    }

    // ---------------- Ścieżki audio i miks ----------------

    private async Task RefreshAudioTracksAsync()
    {
        if (_engine is not { IsRunning: true }) return;

        var tracks = await _engine.GetTracksAsync();
        var audio = tracks.Where(t => t.Kind == TrackKind.Audio).ToList();
        var configuration = Settings.RememberAudioTracks && _currentPath is not null
            ? _services.AudioTracks.Get(_currentPath)
            : null;
        var anyDefault = audio.Any(t => t.IsDefault);

        var newTracks = new List<AudioTrackViewModel>(audio.Count);
        var first = true;
        foreach (var track in audio)
        {
            var preference = configuration?.Tracks.FirstOrDefault(p => p.TrackId == track.Id);
            var enabled = preference?.Enabled ?? (track.IsDefault || (!anyDefault && first));
            var volume = preference?.Volume ?? 1.0;
            var viewModel = new AudioTrackViewModel(
                track.Id,
                track.DisplayTitle,
                track.Language ?? string.Empty,
                track.Codec ?? string.Empty,
                track.ChannelsDisplay,
                track.IsDefault,
                track.IsCommentary,
                OnAudioTrackChanged);
            viewModel.Initialize(enabled, volume);
            newTracks.Add(viewModel);
            first = false;
        }

        AudioTracks.Clear();
        foreach (var track in newTracks)
        {
            AudioTracks.Add(track);
        }

        OnPropertyChanged(nameof(HasAudioTracks));
        UpdateAudioSummary();
        UpdateTranscriptionAudioChoices(audio);
    }

    private void OnAudioTrackChanged(AudioTrackViewModel track)
    {
        UpdateAudioSummary();
        _mixTimer.Stop();
        _mixTimer.Start();
    }

    private void UpdateAudioSummary()
    {
        if (AudioTracks.Count == 0)
        {
            AudioTrackSummary = LocalizationService.Instance.T("Brak ścieżek audio");
            return;
        }

        var enabled = AudioTracks.Count(t => t.IsEnabled);
        var suffix = enabled switch
        {
            0 => LocalizationService.Instance.T("dźwięk wyłączony"),
            1 => LocalizationService.Instance.T("1 aktywna"),
            _ => LocalizationService.Instance.F("{0} aktywne (miks)", enabled)
        };
        AudioTrackSummary = LocalizationService.Instance.F(
            AudioTracks.Count == 1 ? "{0} ścieżka audio · {1}" : "{0} ścieżki audio · {1}",
            AudioTracks.Count, suffix);
        OnPropertyChanged(nameof(HasAudioTracks));
    }

    private async Task ApplyAudioGraphAsync()
    {
        if (_engine is not { IsRunning: true }) return;

        await _audioGraphGate.WaitAsync();
        try
        {
            if (_engine is not { IsRunning: true }) return;

            var enabled = AudioTracks.Where(t => t.IsEnabled).ToList();
            if (enabled.Count == 0)
            {
                await _engine.SetAudioFilterAsync(null);
                await _engine.SetAudioGraphAsync(null);
                await _engine.SetAudioTrackAsync(null);
            }
            else
            {
                var gains = EqEnabled ? EqBands.Select(b => b.Gain).ToArray() : null;
                var frequencies = EqEnabled ? EqBands.Select(b => b.Frequency).ToArray() : null;
                var graph = MpvAudioGraphBuilder.Build(
                    enabled.Select(t => new AudioMixTrack(t.TrackId, t.Volume)),
                    EqEnabled ? EqPreamp : 0,
                    gains,
                    frequencies,
                    Volume);

                // Najpierw czyścimy ewentualny stary łańcuch af, żeby mpv nigdy nie
                // zestawił jednocześnie af i lavfi-complex z tymi samymi filtrami.
                await _engine.SetAudioFilterAsync(null);
                await _engine.SetAudioGraphAsync(graph);
                if (graph is null)
                {
                    await _engine.SetAudioTrackAsync(enabled[0].TrackId);
                }
            }

            // Głośność ustawiamy dopiero po grafie z aktualnym sufitem limitatora.
            // Dzięki temu podnoszenie głośności powyżej 100% nigdy nie trafia na
            // chwilę ze starym, zbyt wysoko ustawionym sufitem.
            await _engine.SetVolumeAsync(Volume);
            _lastAudioGraphVolume = Volume;
        }
        finally
        {
            _audioGraphGate.Release();
        }
    }

    private async Task ApplyAudioMixAsync(bool save)
    {
        if (_engine is not { IsRunning: true }) return;

        try
        {
            await ApplyAudioGraphAsync();

            if (save && Settings.RememberAudioTracks && _currentPath is not null)
            {
                _services.AudioTracks.Save(
                    _currentPath,
                    AudioTracks.Select(t => new AudioTrackPreference
                    {
                        TrackId = t.TrackId,
                        Title = t.Title,
                        Language = t.Language,
                        Enabled = t.IsEnabled,
                        Volume = t.Volume
                    }));
            }

            UpdateAudioSummary();
        }
        catch (Exception ex)
        {
            _logger.Error("Nie udało się zastosować miksu ścieżek audio.", ex);
            ShowToast(LocalizationService.Instance.T("Nie udało się zmiksować ścieżek audio."));
        }
    }

    public async Task ResetAudioMixAsync()
    {
        if (AudioTracks.Count == 0) return;
        var defaultTrack = AudioTracks.FirstOrDefault(t => t.IsDefault) ?? AudioTracks[0];
        foreach (var track in AudioTracks)
        {
            track.Initialize(ReferenceEquals(track, defaultTrack), 1.0);
        }

        UpdateAudioSummary();
        await ApplyAudioMixAsync(save: true);
        ShowToast(LocalizationService.Instance.T("Przywrócono domyślny miks audio"));
    }

    // ---------------- Equalizer ----------------

    private void CreateEqBands(AppSettings settings)
    {
        for (var i = 0; i < EqPresetLibrary.BandCount; i++)
        {
            var frequency = settings.EqFrequencies.Length > i
                ? settings.EqFrequencies[i]
                : EqPresetLibrary.DefaultFrequencies[i];
            var gain = settings.EqGains.Length > i ? settings.EqGains[i] : 0;
            EqBands.Add(new EqBandViewModel(i, frequency, gain, OnEqBandChanged));
        }
    }

    private void OnEqBandChanged()
    {
        OnPropertyChanged(nameof(EqStatusText));
        ScheduleEqApply();
    }

    private void ScheduleEqApply()
    {
        _eqTimer.Stop();
        _eqTimer.Start();
    }

    private async Task ApplyEqAsync()
    {
        if (_engine is not { IsRunning: true }) return;

        try
        {
            Settings.EqEnabled = EqEnabled;
            Settings.EqPreampDb = EqPreamp;
            Settings.EqGains = EqBands.Select(b => b.Gain).ToArray();
            Settings.EqFrequencies = EqBands.Select(b => b.Frequency).ToArray();
            Settings.EqPresetName = SelectedEqPreset?.Name ?? "Własny";
            await ApplyAudioGraphAsync();
            ScheduleSave();
        }
        catch (Exception ex)
        {
            _logger.Warn($"Nie udało się zastosować equalizera: {ex.Message}");
        }
    }

    private void RefreshEqPresets(string? selectedName)
    {
        EqPresets.Clear();
        foreach (var preset in EqPresetLibrary.BuiltInPresets)
        {
            EqPresets.Add(preset.Clone());
        }

        foreach (var preset in Settings.CustomEqPresets)
        {
            EqPresets.Add(preset.Clone());
        }

        var selected = EqPresets.FirstOrDefault(p =>
                           string.Equals(p.Name, selectedName, StringComparison.OrdinalIgnoreCase))
                       ?? EqPresets.First();
        _selectedEqPreset = selected;
        OnPropertyChanged(nameof(SelectedEqPreset));
    }

    private void ApplyEqPreset(EqPreset preset)
    {
        _applyingPreset = true;
        try
        {
            for (var i = 0; i < EqBands.Count; i++)
            {
                var gain = i < preset.Gains.Length ? preset.Gains[i] : 0;
                var frequency = i < preset.Frequencies.Length
                    ? preset.Frequencies[i]
                    : EqPresetLibrary.DefaultFrequencies[i];
                EqBands[i].SetValues(gain, frequency);
            }

            _eqPreamp = Math.Clamp(preset.PreampDb, -12, 12);
            OnPropertyChanged(nameof(EqPreamp));
            OnPropertyChanged(nameof(EqPreampText));
            Settings.EqPreampDb = _eqPreamp;
            Settings.EqPresetName = preset.Name;
            OnPropertyChanged(nameof(EqStatusText));
        }
        finally
        {
            _applyingPreset = false;
        }

        ScheduleEqApply();
        ScheduleSave();
    }

    public void ResetEq()
    {
        foreach (var band in EqBands)
        {
            band.SetValues(0, band.Frequency);
        }

        _eqPreamp = 0;
        OnPropertyChanged(nameof(EqPreamp));
        OnPropertyChanged(nameof(EqPreampText));
        var flat = EqPresets.FirstOrDefault(p => p.Name == "Płaski");
        if (flat is not null)
        {
            _selectedEqPreset = flat;
            OnPropertyChanged(nameof(SelectedEqPreset));
        }

        OnPropertyChanged(nameof(EqStatusText));
        ScheduleEqApply();
        ShowToast(LocalizationService.Instance.T("Equalizer zresetowany"));
    }

    public void SaveEqPreset()
    {
        var name = Views.PromptDialog.Ask(
            Application.Current?.MainWindow,
            LocalizationService.Instance.T("Zapisz preset equalizera"),
            LocalizationService.Instance.T("Podaj nazwę nowego presetu:"),
            LocalizationService.Instance.T("Mój preset"));

        if (string.IsNullOrWhiteSpace(name)) return;
        name = name.Trim();

        var preset = new EqPreset
        {
            Name = name,
            PreampDb = EqPreamp,
            Gains = EqBands.Select(b => b.Gain).ToArray(),
            Frequencies = EqBands.Select(b => b.Frequency).ToArray(),
            IsBuiltIn = false
        };

        Settings.CustomEqPresets.RemoveAll(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
        Settings.CustomEqPresets.Add(preset);
        RefreshEqPresets(name);
        SaveState();
        ShowToast(LocalizationService.Instance.F("Zapisano preset „{0}”", name));
    }

    public void DeleteEqPreset()
    {
        if (SelectedEqPreset is null) return;
        if (SelectedEqPreset.IsBuiltIn || !Settings.CustomEqPresets.Any(p =>
                string.Equals(p.Name, SelectedEqPreset.Name, StringComparison.OrdinalIgnoreCase)))
        {
            ShowToast(LocalizationService.Instance.T("Nie można usunąć wbudowanego presetu."), osd: false);
            return;
        }

        var name = SelectedEqPreset.Name;
        Settings.CustomEqPresets.RemoveAll(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
        RefreshEqPresets("Płaski");
        SaveState();
        ShowToast(LocalizationService.Instance.F("Usunięto preset „{0}”", name));
    }

    // ---------------- Obraz ----------------

    private async Task ApplyVideoPropertiesAsync()
    {
        if (_engine is not { IsRunning: true }) return;

        var properties = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            [MpvProperties.Brightness] = Brightness,
            [MpvProperties.Contrast] = Contrast,
            [MpvProperties.Saturation] = Saturation,
            [MpvProperties.Gamma] = Gamma,
            [MpvProperties.Sharpness] = Sharpen,
            [MpvProperties.VideoZoom] = ZoomLog2,
            [MpvProperties.VideoPanX] = PanX,
            [MpvProperties.VideoPanY] = PanY,
            [MpvProperties.VideoAspectOverride] = SelectedAspectRatio?.Value ?? "no",
            [MpvProperties.Deinterlace] = Deinterlace ? "yes" : "no"
        };

        foreach (var (name, value) in properties)
        {
            try
            {
                await _engine.SetPropertyAsync(name, value);
            }
            catch (Exception ex)
            {
                _logger.Warn($"Nie udało się ustawić obrazu '{name}': {ex.Message}");
            }
        }
    }

    public void ResetVideoAdjustments()
    {
        _brightness = 0;
        _contrast = 0;
        _saturation = 0;
        _gamma = 0;
        _sharpen = 0;
        _zoomLog2 = 0;
        _panX = 0;
        _panY = 0;
        _deinterlace = false;

        OnPropertyChanged(nameof(Brightness));
        OnPropertyChanged(nameof(Contrast));
        OnPropertyChanged(nameof(Saturation));
        OnPropertyChanged(nameof(Gamma));
        OnPropertyChanged(nameof(Sharpen));
        OnPropertyChanged(nameof(ZoomLog2));
        OnPropertyChanged(nameof(ZoomText));
        OnPropertyChanged(nameof(PanX));
        OnPropertyChanged(nameof(PanY));
        OnPropertyChanged(nameof(Deinterlace));

        _suppressAspect = true;
        _selectedAspectRatio = AspectRatios[0];
        OnPropertyChanged(nameof(SelectedAspectRatio));
        _suppressAspect = false;

        if (_engine is { IsRunning: true })
        {
            Observe(ApplyVideoPropertiesAsync());
        }

        Settings.VideoBrightness = 0;
        Settings.VideoContrast = 0;
        Settings.VideoSaturation = 0;
        Settings.VideoGamma = 0;
        Settings.VideoSharpen = 0;
        Settings.VideoZoomLog2 = 0;
        Settings.VideoAspectRatio = "no";
        Settings.Deinterlace = false;
        ScheduleSave();
        ShowToast(LocalizationService.Instance.T("Przywrócono domyślne ustawienia obrazu"));
    }

    public void ZoomBy(double delta)
    {
        if (!HasMedia) return;
        var target = Math.Clamp(ZoomLog2 + delta, -3, 3);
        if (Math.Abs(target - ZoomLog2) < 0.0001) return;
        ZoomLog2 = target;
        ShowToast($"Zoom: {ZoomText}");
    }

    public void ZoomAtCursor(int wheelDelta, Point clientPoint, Size viewport)
    {
        if (!HasMedia || viewport.Width <= 0 || viewport.Height <= 0) return;
        var step = wheelDelta > 0 ? 0.18 : -0.18;
        var oldZoom = _zoomLog2;
        var newZoom = Math.Clamp(oldZoom + step, -3, 3);
        if (Math.Abs(newZoom - oldZoom) < 0.0001) return;

        var aspect = GetActiveAspect();
        var (baseWidth, baseHeight) = FitVideo(viewport.Width, viewport.Height, aspect);
        if (baseWidth <= 0 || baseHeight <= 0) return;

        var u = 2 * clientPoint.X / viewport.Width - 1;
        var v = 2 * clientPoint.Y / viewport.Height - 1;
        var scaledOldX = baseWidth * Math.Pow(2, oldZoom);
        var scaledNewX = baseWidth * Math.Pow(2, newZoom);
        var scaledOldY = baseHeight * Math.Pow(2, oldZoom);
        var scaledNewY = baseHeight * Math.Pow(2, newZoom);

        var panX = _panX + (u * viewport.Width / 2) * (1 / scaledNewX - 1 / scaledOldX);
        var panY = _panY + (v * viewport.Height / 2) * (1 / scaledNewY - 1 / scaledOldY);

        _panX = Math.Clamp(panX, -3, 3);
        _panY = Math.Clamp(panY, -3, 3);
        _zoomLog2 = newZoom;
        OnPropertyChanged(nameof(PanX));
        OnPropertyChanged(nameof(PanY));
        OnPropertyChanged(nameof(ZoomLog2));
        OnPropertyChanged(nameof(ZoomText));

        QueueProperty(MpvProperties.VideoPanX, _panX);
        QueueProperty(MpvProperties.VideoPanY, _panY);
        QueueProperty(MpvProperties.VideoZoom, _zoomLog2);
        Settings.VideoZoomLog2 = _zoomLog2;
        ScheduleSave();
    }

    public void BeginPan(Size viewport)
    {
        _panDragBaseX = _panX;
        _panDragBaseY = _panY;
        _panDragAccumX = 0;
        _panDragAccumY = 0;
        _panViewport = viewport;
    }

    public void PanBy(double deltaX, double deltaY, Size viewport)
    {
        if (!HasMedia) return;
        _panViewport = viewport;
        _panDragAccumX += deltaX;
        _panDragAccumY += deltaY;
        var aspect = GetActiveAspect();
        var (baseWidth, baseHeight) = FitVideo(viewport.Width, viewport.Height, aspect);
        var scale = Math.Pow(2, _zoomLog2);
        if (baseWidth <= 0 || baseHeight <= 0) return;

        _panX = Math.Clamp(_panDragBaseX + _panDragAccumX / (baseWidth * scale), -3, 3);
        _panY = Math.Clamp(_panDragBaseY + _panDragAccumY / (baseHeight * scale), -3, 3);
        OnPropertyChanged(nameof(PanX));
        OnPropertyChanged(nameof(PanY));
        QueueProperty(MpvProperties.VideoPanX, _panX);
        QueueProperty(MpvProperties.VideoPanY, _panY);
    }

    private double GetActiveAspect()
    {
        var value = SelectedAspectRatio?.Value;
        if (!string.IsNullOrWhiteSpace(value) && value != "no")
        {
            if (value.Contains(':'))
            {
                var parts = value.Split(':');
                if (parts.Length == 2 &&
                    double.TryParse(parts[0], System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out var w) &&
                    double.TryParse(parts[1], System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out var h) && h > 0)
                {
                    return w / h;
                }
            }
            else if (double.TryParse(value, System.Globalization.NumberStyles.Float,
                         System.Globalization.CultureInfo.InvariantCulture, out var ratio) && ratio > 0)
            {
                return ratio;
            }
        }

        if (MediaInfo?.VideoWidth is > 0 && MediaInfo.VideoHeight is > 0)
        {
            return (double)MediaInfo.VideoWidth.Value / MediaInfo.VideoHeight.Value;
        }

        return 16.0 / 9.0;
    }

    private static (double Width, double Height) FitVideo(double viewportWidth, double viewportHeight, double aspect)
    {
        if (viewportWidth <= 0 || viewportHeight <= 0) return (0, 0);
        if (aspect <= 0) aspect = 16.0 / 9.0;
        if (viewportWidth / viewportHeight > aspect)
        {
            var height = viewportHeight;
            return (height * aspect, height);
        }

        var width = viewportWidth;
        return (width, width / aspect);
    }

    // ---------------- Napisy ----------------

    private async Task ApplySubtitleSettingsAsync()
    {
        if (_engine is not { IsRunning: true }) return;
        try
        {
            await _engine.SetSubtitleFontSizeAsync(SubtitleFontSize);
            await _engine.SetSubtitleColorAsync(SubtitleColor);
            await _engine.SetSubtitlePositionAsync(SubtitlePosition);
            await _engine.SetSubtitleVisibilityAsync(SubtitlesVisible);
            await _engine.SetSubtitleDelayAsync(SubtitleDelaySeconds);
        }
        catch (Exception ex)
        {
            _logger.Warn($"Nie udało się zastosować ustawień napisów: {ex.Message}");
        }
    }

    private async Task RefreshSubtitleOptionsAsync(bool keepSelection)
    {
        if (_engine is not { IsRunning: true } || _currentPath is null)
        {
            SubtitleOptions.Clear();
            return;
        }

        try
        {
            var tracks = await _engine.GetTracksAsync();
            var subtitleTracks = tracks.Where(t => t.Kind == TrackKind.Subtitle).ToList();
            var sid = MpvJson.ToInt(await _engine.GetPropertyAsync(MpvProperties.Sid));
            var previous = SelectedSubtitleOption;
            var options = new List<SubtitleOptionViewModel> { SubtitleOptionViewModel.None() };
            var liveFileName = _liveSubtitlePath is null ? null : Path.GetFileName(_liveSubtitlePath);
            options.AddRange(subtitleTracks.Select(t =>
                (_liveSubtitleTrackId is { } liveId && t.Id == liveId) ||
                (t.IsExternal && liveFileName is not null &&
                 string.Equals(t.Title, liveFileName, StringComparison.OrdinalIgnoreCase))
                    ? SubtitleOptionViewModel.FromLiveTrack(t)
                    : SubtitleOptionViewModel.FromTrack(t)));

            var candidates = SubtitleFinder.FindExternalCandidates(_currentPath);
            ExternalSubtitleCandidates.Clear();
            foreach (var candidate in candidates)
            {
                var alreadyLoaded = subtitleTracks.Any(t =>
                    t.IsExternal &&
                    string.Equals(t.Title, Path.GetFileName(candidate.Path), StringComparison.OrdinalIgnoreCase));
                if (!alreadyLoaded)
                {
                    ExternalSubtitleCandidates.Add(candidate);
                    options.Add(SubtitleOptionViewModel.FromCandidate(candidate));
                }
            }

            SubtitleOptions.Clear();
            foreach (var option in options)
            {
                SubtitleOptions.Add(option);
            }

            var keepId = keepSelection && previous is { Kind: not SubtitleOptionKind.ExternalFile }
                ? previous.TrackId
                : sid ?? 0;
            var selected = options.FirstOrDefault(o => o.Kind != SubtitleOptionKind.ExternalFile && o.TrackId == keepId);
            if (selected is null && keepSelection && previous is not null)
            {
                // mpv potrafi chwilowo nie zwrócić "sid" (np. podczas sub-reload),
                // więc wtedy utrzymujemy poprzedni wybór zamiast przełączać na "Brak napisów".
                selected = options.FirstOrDefault(o => o.Kind == previous.Kind && o.TrackId == previous.TrackId);
            }

            selected ??= options[0];
            _suppressSubtitleSelection = true;
            SelectedSubtitleOption = selected;
            OnPropertyChanged(nameof(SelectedSubtitleOption));
            _suppressSubtitleSelection = false;
        }
        catch (Exception ex)
        {
            _logger.Warn($"Nie udało się odświeżyć listy napisów: {ex.Message}");
        }
    }

    private async Task ApplySubtitleOptionAsync(SubtitleOptionViewModel option)
    {
        if (_engine is not { IsRunning: true }) return;
        try
        {
            switch (option.Kind)
            {
                case SubtitleOptionKind.None:
                    await _engine.SetSubtitleTrackAsync(null);
                    ShowToast(LocalizationService.Instance.T("Napisy wyłączone"));
                    break;
                case SubtitleOptionKind.ExternalFile:
                    if (option.FilePath is not null && File.Exists(option.FilePath))
                    {
                        await _engine.AddSubtitleAsync(
                            option.FilePath,
                            select: true,
                            title: Path.GetFileName(option.FilePath),
                            language: SubtitleFinder.GuessLanguage(Path.GetFileNameWithoutExtension(option.FilePath)));
                        await RefreshSubtitleOptionsAsync(keepSelection: false);
                        ShowToast($"Dodano napisy: {option.Label}");
                    }
                    break;
                default:
                    await _engine.SetSubtitleTrackAsync(option.TrackId);
                    ShowToast(LocalizationService.Instance.F("Wybrano napisy: {0}", option.Label));
                    break;
            }
        }
        catch (Exception ex)
        {
            _logger.Error("Nie udało się zmienić ścieżki napisów.", ex);
            ShowToast(LocalizationService.Instance.T("Nie udało się zmienić napisów."));
        }
    }

    private async Task AutoLoadExternalSubtitlesAsync()
    {
        if (_currentPath is null || _engine is not { IsRunning: true }) return;
        if (!Settings.AutoLoadSubtitles) return;
        if (string.Equals(_autoSubtitlesPath, _currentPath, StringComparison.OrdinalIgnoreCase)) return;
        _autoSubtitlesPath = _currentPath;

        try
        {
            var candidates = SubtitleFinder.FindExternalCandidates(_currentPath)
                .Where(c => c.IsExactMatch)
                .Take(3)
                .ToList();
            if (candidates.Count == 0) return;

            for (var i = 0; i < candidates.Count; i++)
            {
                await _engine.AddSubtitleAsync(
                    candidates[i].Path,
                    select: i == 0,
                    title: Path.GetFileName(candidates[i].Path),
                    language: candidates[i].Language);
            }

            await RefreshSubtitleOptionsAsync(keepSelection: false);
            ShowToast($"Automatycznie dodano napisy ({candidates.Count})");
        }
        catch (Exception ex)
        {
            _logger.Warn($"Nie udało się automatycznie dodać napisów: {ex.Message}");
        }
    }

    public async Task AddSubtitleFileAsync(string path)
    {
        if (!File.Exists(path))
        {
            ShowToast(LocalizationService.Instance.T("Plik napisów nie istnieje."), osd: false);
            return;
        }

        if (!SupportedFormats.IsSubtitleFile(path))
        {
            ShowToast(LocalizationService.Instance.T("Nieobsługiwany format napisów."), osd: false);
            return;
        }

        if (_engine is not { IsRunning: true })
        {
            ShowToast(LocalizationService.Instance.T("Silnik mpv nie jest gotowy."), osd: false);
            return;
        }

        try
        {
            await _engine.AddSubtitleAsync(
                path,
                select: true,
                title: Path.GetFileName(path),
                language: SubtitleFinder.GuessLanguage(Path.GetFileNameWithoutExtension(path)));
            await RefreshSubtitleOptionsAsync(keepSelection: false);
            ShowToast(LocalizationService.Instance.F("Dodano napisy: {0}", Path.GetFileName(path)));
        }
        catch (Exception ex)
        {
            _logger.Error("Nie udało się dodać pliku napisów.", ex);
            ShowToast(LocalizationService.Instance.F("Nie udało się dodać napisów: {0}", ex.Message));
        }
    }

    public async Task AddExternalSubtitleAsync(ExternalSubtitleCandidate candidate)
    {
        await AddSubtitleFileAsync(candidate.Path);
    }

    private string BuildVideoInfoText(string? hardwareDecoderOverride = null)
    {
        var info = MediaInfo;
        if (info is null) return "—";
        var parts = new List<string>(5);
        if (info.VideoWidth is > 0 && info.VideoHeight is > 0)
        {
            parts.Add($"{info.VideoWidth}×{info.VideoHeight}");
        }

        if (info.Fps is > 0)
        {
            parts.Add($"{info.Fps:0.##} fps");
        }

        var hardware = hardwareDecoderOverride ?? info.HardwareDecoder;
        if (!string.IsNullOrWhiteSpace(hardware))
        {
            parts.Add(hardware == "no" ? "dekoder programowy" : hardware!);
        }

        return parts.Count == 0 ? "—" : string.Join(" · ", parts);
    }
}
