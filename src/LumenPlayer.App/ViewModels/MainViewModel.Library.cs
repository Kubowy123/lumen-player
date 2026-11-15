using System.Diagnostics;
using LumenPlayer.Core.Models;
using LumenPlayer.Core.Services;
using Microsoft.Win32;

namespace LumenPlayer.App.ViewModels;

public sealed partial class MainViewModel
{
    public IEnumerable<HistoryEntry> RecentHistory => HistoryItems.Take(6);

    private void LoadPlaylistFromDisk()
    {
        if (!Settings.RestorePlaylistOnStart)
        {
            return;
        }

        try
        {
            var state = _services.PlaylistStore.Load();
            foreach (var path in state.Paths.Where(p => !string.IsNullOrWhiteSpace(p)))
            {
                Playlist.Add(new PlaylistItem
                {
                    Path = path,
                    IsMissing = !File.Exists(path)
                });
            }

            _currentIndex = state.CurrentIndex >= 0 && state.CurrentIndex < Playlist.Count
                ? state.CurrentIndex
                : (Playlist.Count > 0 ? 0 : -1);
            if (_currentIndex >= 0)
            {
                _selectedPlaylistItem = Playlist[_currentIndex];
            }
        }
        catch (Exception ex)
        {
            _logger.Warn($"Nie udało się przywrócić playlisty: {ex.Message}");
        }
    }

    private void RestorePlaylistSelection()
    {
        if (Playlist.Count == 0) return;
        if (_currentIndex < 0 || _currentIndex >= Playlist.Count)
        {
            _currentIndex = 0;
        }

        _selectedPlaylistItem = Playlist[_currentIndex];
        OnPropertyChanged(nameof(SelectedPlaylistItem));
        OnPropertyChanged(nameof(RecentHistory));
    }

    private int EnsurePlaylistContains(string path)
    {
        var fullPath = Path.GetFullPath(path);
        for (var i = 0; i < Playlist.Count; i++)
        {
            if (string.Equals(Path.GetFullPath(Playlist[i].Path), fullPath, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        var item = new PlaylistItem { Path = fullPath };
        Playlist.Add(item);
        SelectedPlaylistItem = item;
        OnPlaylistChanged();
        return Playlist.Count - 1;
    }

    private void OnPlaylistChanged()
    {
        OnPropertyChanged(nameof(HasPlaylist));
        OnPropertyChanged(nameof(FilteredPlaylist));
        OnPropertyChanged(nameof(PlaylistCountText));

        try
        {
            var available = new HashSet<string>(
                Playlist.Select(p => p.Path),
                StringComparer.OrdinalIgnoreCase);
            _playbackHistory.Prune(available.Contains);
            if (IsShuffle)
            {
                SyncShuffleQueue();
            }
            else
            {
                _shuffleQueue.Clear();
            }
        }
        catch (Exception ex)
        {
            _logger.Warn($"Nie udało się zsynchronizować stanu nawigacji: {ex.Message}");
        }

        try
        {
            _services.PlaylistStore.Save(Playlist.Select(p => p.Path), _currentIndex);
        }
        catch (Exception ex)
        {
            _logger.Warn($"Nie udało się zapisać stanu playlisty: {ex.Message}");
        }
    }

    public async Task OpenFileDialogAsync()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Otwórz plik multimedialny",
            Filter = SupportedFormats.MediaFilter,
            Multiselect = true,
            InitialDirectory = Directory.Exists(Settings.LastDirectory)
                ? Settings.LastDirectory
                : Environment.GetFolderPath(Environment.SpecialFolder.MyVideos)
        };

        if (dialog.ShowDialog() != true) return;
        await AddPathsAsync(dialog.FileNames, playFirst: true, replace: false);
    }

    public async Task AddFilesDialogAsync()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Dodaj pliki do playlisty",
            Filter = SupportedFormats.MediaFilter,
            Multiselect = true,
            InitialDirectory = Directory.Exists(Settings.LastDirectory)
                ? Settings.LastDirectory
                : Environment.GetFolderPath(Environment.SpecialFolder.MyVideos)
        };

        if (dialog.ShowDialog() != true) return;
        await AddPathsAsync(dialog.FileNames, playFirst: false, replace: false);
    }

    public async Task AddFolderDialogAsync()
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Dodaj folder do playlisty",
            InitialDirectory = Directory.Exists(Settings.LastDirectory)
                ? Settings.LastDirectory
                : Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
            Multiselect = false
        };

        if (dialog.ShowDialog() != true) return;
        await AddPathsAsync([dialog.FolderName], playFirst: false, replace: false, expandFolders: true);
    }

    public async Task AddPathsAsync(IEnumerable<string> paths, bool playFirst, bool replace, bool expandFolders = false)
    {
        try
        {
            var files = new List<string>();
            foreach (var path in paths)
            {
                if (Directory.Exists(path))
                {
                    if (expandFolders || true)
                    {
                        files.AddRange(MediaFileEnumerator.EnumerateMediaFiles(path, recursive: true));
                    }
                }
                else if (File.Exists(path) && SupportedFormats.IsMediaFile(path))
                {
                    files.Add(path);
                }
            }

            var unique = files
                .Select(Path.GetFullPath)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (unique.Count == 0)
            {
                ShowToast("Nie znaleziono plików multimedialnych.", osd: false);
                return;
            }

            if (replace)
            {
                Playlist.Clear();
                _currentIndex = -1;
                SelectedPlaylistItem = null;
            }

            var existing = new HashSet<string>(Playlist.Select(p => p.Path), StringComparer.OrdinalIgnoreCase);
            PlaylistItem? firstAdded = null;
            foreach (var file in unique)
            {
                if (!existing.Add(file)) continue;
                var item = new PlaylistItem { Path = file };
                Playlist.Add(item);
                firstAdded ??= item;
            }

            OnPlaylistChanged();
            if (firstAdded is not null)
            {
                SelectedPlaylistItem = firstAdded;
                if (playFirst || !HasMedia)
                {
                    await PlayIndexAsync(Playlist.IndexOf(firstAdded));
                }
            }

            ShowToast($"Dodano {unique.Count} {(unique.Count == 1 ? "plik" : "plików")} do playlisty", osd: false);
        }
        catch (Exception ex)
        {
            _logger.Error("Nie udało się dodać plików do playlisty.", ex);
            ShowToast("Nie udało się dodać plików do playlisty.", osd: false);
        }
    }

    public async Task PlayPlaylistItemAsync(PlaylistItem? item)
    {
        if (item is null) return;
        var index = Playlist.IndexOf(item);
        if (index < 0) return;
        SelectedPlaylistItem = item;
        if (item.IsMissing || !File.Exists(item.Path))
        {
            item.IsMissing = true;
            ShowToast($"Plik nie istnieje: {item.FileName}", osd: false);
            return;
        }

        await PlayIndexAsync(index);
    }

    public async Task RemovePlaylistItemAsync(PlaylistItem? item)
    {
        if (item is null) return;
        var index = Playlist.IndexOf(item);
        if (index < 0) return;

        var wasCurrent = index == _currentIndex;
        Playlist.RemoveAt(index);
        if (wasCurrent)
        {
            await StopAsync();
            _currentIndex = -1;
        }
        else if (index < _currentIndex)
        {
            _currentIndex--;
        }

        SelectedPlaylistItem = Playlist.Count == 0
            ? null
            : Playlist[Math.Clamp(index, 0, Playlist.Count - 1)];
        OnPlaylistChanged();
    }

    public void MovePlaylistItem(int delta)
    {
        var item = SelectedPlaylistItem;
        if (item is null) return;
        var index = Playlist.IndexOf(item);
        var target = index + delta;
        if (index < 0 || target < 0 || target >= Playlist.Count) return;

        Playlist.Move(index, target);
        if (_currentIndex == index)
        {
            _currentIndex = target;
        }
        else if (_currentIndex == target)
        {
            _currentIndex = index;
        }

        SelectedPlaylistItem = item;
        OnPlaylistChanged();
    }

    public async Task ClearPlaylistAsync()
    {
        if (Playlist.Count == 0) return;
        Playlist.Clear();
        _currentIndex = -1;
        SelectedPlaylistItem = null;
        OnPlaylistChanged();
        if (HasMedia)
        {
            await StopAsync();
        }

        ShowToast("Playlista wyczyszczona", osd: false);
    }

    public async Task SavePlaylistDialogAsync()
    {
        if (Playlist.Count == 0)
        {
            ShowToast("Playlista jest pusta.", osd: false);
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = "Zapisz playlistę",
            Filter = SupportedFormats.PlaylistFilter,
            DefaultExt = ".lumenplaylist",
            FileName = "playlista.lumenplaylist"
        };

        if (dialog.ShowDialog() != true) return;
        try
        {
            PlaylistFileService.Save(dialog.FileName, Playlist);
            ShowToast($"Zapisano playlistę: {Path.GetFileName(dialog.FileName)}");
        }
        catch (Exception ex)
        {
            _logger.Error("Nie udało się zapisać playlisty.", ex);
            ShowToast("Nie udało się zapisać playlisty.", osd: false);
        }

        await Task.CompletedTask;
    }

    public async Task OpenPlaylistDialogAsync()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Otwórz playlistę",
            Filter = SupportedFormats.PlaylistFilter,
            Multiselect = false
        };

        if (dialog.ShowDialog() != true) return;
        try
        {
            var items = PlaylistFileService.Load(dialog.FileName);
            Playlist.Clear();
            foreach (var item in items)
            {
                Playlist.Add(item);
            }

            _currentIndex = -1;
            SelectedPlaylistItem = Playlist.FirstOrDefault();
            OnPlaylistChanged();
            ShowToast($"Wczytano playlistę ({Playlist.Count} pozycji)");
        }
        catch (Exception ex)
        {
            _logger.Error("Nie udało się wczytać playlisty.", ex);
            ShowToast("Nie udało się wczytać playlisty.", osd: false);
        }

        await Task.CompletedTask;
    }

    // ---------------- Historia ----------------

    public async Task RefreshHistoryAsync()
    {
        try
        {
            var items = await _services.History.GetRecentAsync(100);
            HistoryItems.Clear();
            foreach (var item in items)
            {
                HistoryItems.Add(item);
            }

            IsHistoryEmpty = HistoryItems.Count == 0;
            OnPropertyChanged(nameof(RecentHistory));
        }
        catch (Exception ex)
        {
            _logger.Warn($"Nie udało się odświeżyć historii: {ex.Message}");
        }
    }

    public async Task ResumeHistoryAsync(HistoryEntry? entry)
    {
        if (entry is null) return;
        if (!File.Exists(entry.Path))
        {
            ShowToast($"Plik nie istnieje: {entry.FileName}", osd: false);
            return;
        }

        await OpenPathAsync(entry.Path, entry.Position, autoPlay: true, allowResume: false);
    }

    public async Task RemoveHistoryAsync(HistoryEntry? entry)
    {
        if (entry is null) return;
        await _services.History.RemoveAsync(entry.Path);
        await RefreshHistoryAsync();
        ShowToast("Usunięto wpis z historii", osd: false);
    }

    public async Task ClearHistoryAsync()
    {
        await _services.History.ClearAsync();
        await RefreshHistoryAsync();
        ShowToast("Historia odtwarzania wyczyszczona", osd: false);
    }

    // ---------------- Zrzuty ekranu ----------------

    public void RefreshScreenshots()
    {
        try
        {
            var items = _services.Screenshots.GetEntries();
            Screenshots.Clear();
            foreach (var item in items)
            {
                Screenshots.Add(item);
            }

            IsScreenshotsEmpty = Screenshots.Count == 0;
        }
        catch (Exception ex)
        {
            _logger.Warn($"Nie udało się odświeżyć listy zrzutów: {ex.Message}");
        }
    }

    public void OpenScreenshot(ScreenshotEntry? entry)
    {
        if (entry is null) return;
        if (!File.Exists(entry.FilePath))
        {
            ShowToast("Plik zrzutu już nie istnieje.", osd: false);
            return;
        }

        OpenWithShell(entry.FilePath);
    }

    public void DeleteScreenshot(ScreenshotEntry? entry)
    {
        if (entry is null) return;
        try
        {
            if (File.Exists(entry.FilePath))
            {
                File.Delete(entry.FilePath);
            }

            _services.Screenshots.Remove(entry.FilePath);
            RefreshScreenshots();
            ShowToast("Usunięto zrzut ekranu", osd: false);
        }
        catch (Exception ex)
        {
            _logger.Warn($"Nie udało się usunąć zrzutu: {ex.Message}");
            ShowToast("Nie udało się usunąć zrzutu.", osd: false);
        }
    }

    public void OpenScreenshotsFolder()
    {
        var directory = string.IsNullOrWhiteSpace(Settings.ScreenshotDirectory)
            ? _services.Paths.DefaultScreenshotDirectory
            : Settings.ScreenshotDirectory;
        Directory.CreateDirectory(directory);
        OpenWithShell(directory);
    }

    public void OpenLogsFolder()
    {
        Directory.CreateDirectory(_services.Paths.LogsDirectory);
        OpenWithShell(_services.Paths.LogsDirectory);
    }

    public void OpenAppDataFolder()
    {
        Directory.CreateDirectory(_services.Paths.RootDirectory);
        OpenWithShell(_services.Paths.RootDirectory);
    }

    private void OpenWithShell(string path)
    {
        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            _logger.Warn($"Nie udało się otworzyć '{path}': {ex.Message}");
            ShowToast("Nie udało się otworzyć pliku/folderu.", osd: false);
        }
    }
}
