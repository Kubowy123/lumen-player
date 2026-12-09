using System.Diagnostics;
using LumenPlayer.Core.Localization;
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
            foreach (var path in (state.Paths ?? []).Where(p => !string.IsNullOrWhiteSpace(p)))
            {
                Playlist.Add(new PlaylistItem
                {
                    Path = path,
                    IsMissing = !File.Exists(path)
                });
            }

            _activePlaylistPath = string.IsNullOrWhiteSpace(state.PlaylistPath)
                ? null
                : state.PlaylistPath;
            _activePlaylistName = string.IsNullOrWhiteSpace(state.PlaylistName)
                ? "Playlista"
                : state.PlaylistName!;
            SetPlaylistSources(state.Sources, notify: false);
            _lastPlayedPath = state.LastPlayedPath;

            var restoredIndex = FindPlaylistIndex(_lastPlayedPath);
            if (restoredIndex < 0)
            {
                restoredIndex = state.CurrentIndex >= 0 && state.CurrentIndex < Playlist.Count
                    ? state.CurrentIndex
                    : (Playlist.Count > 0 ? 0 : -1);
            }

            _currentIndex = restoredIndex;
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

    private void RefreshPlaylistLibrary()
    {
        try
        {
            var entries = _services.PlaylistLibrary.List();
            _suppressLibrarySelection = true;
            try
            {
                LibraryPlaylists.Clear();
                foreach (var entry in entries)
                {
                    LibraryPlaylists.Add(entry);
                }

                _selectedLibraryPlaylist = _activePlaylistPath is null
                    ? null
                    : LibraryPlaylists.FirstOrDefault(e => SamePath(e.FilePath, _activePlaylistPath));
                OnPropertyChanged(nameof(SelectedLibraryPlaylist));
                OnPropertyChanged(nameof(HasLibraryPlaylists));
                OnPropertyChanged(nameof(ActivePlaylistName));
            }
            finally
            {
                _suppressLibrarySelection = false;
            }
        }
        catch (Exception ex)
        {
            _logger.Warn($"Nie udało się odświeżyć biblioteki playlist: {ex.Message}");
        }
    }

    private async Task OpenLibraryPlaylistAsync(PlaylistLibraryEntry entry)
    {
        try
        {
            var document = PlaylistFileService.LoadDocument(entry.FilePath);
            var loaded = await LoadPlaylistDocumentAsync(document, entry.FilePath, autoResume: true);
            if (loaded)
            {
                ShowToast(LocalizationService.Instance.F("Wczytano playlistę: {0}", entry.Name));
            }
        }
        catch (Exception ex)
        {
            _logger.Error($"Nie udało się wczytać playlisty '{entry.Name}'.", ex);
            ShowToast(LocalizationService.Instance.T("Nie udało się wczytać playlisty."), osd: false);
        }
    }

    /// <summary>
    /// Wczytuje playlistę i — jeżeli wcześniej odtwarzano materiał z tej listy —
    /// wraca do niego oraz do zapisanej pozycji odtwarzania.
    /// </summary>
    private async Task<bool> LoadPlaylistDocumentAsync(
        PlaylistDocumentData document,
        string? libraryPath,
        bool autoResume)
    {
        var targetPath = document.LastPlayedPath;
        if (string.IsNullOrWhiteSpace(targetPath) || !File.Exists(targetPath))
        {
            targetPath = document.CurrentIndex >= 0 && document.CurrentIndex < document.Items.Count
                ? document.Items[document.CurrentIndex].Path
                : null;
        }

        // Jeżeli właśnie odtwarzany materiał należy do wczytywanej playlisty,
        // nie przerywaj go — bieżąca pozycja jest wtedy „ostatnio odtwarzaną”.
        var playingIndex = HasMedia ? IndexOfPath(document.Items, _currentPath) : -1;
        if (playingIndex >= 0)
        {
            targetPath = _currentPath;
        }

        var targetIndex = playingIndex >= 0
            ? playingIndex
            : IndexOfPath(document.Items, targetPath);
        if (targetIndex < 0 && document.CurrentIndex >= 0 && document.CurrentIndex < document.Items.Count)
        {
            targetIndex = document.CurrentIndex;
        }

        var samePlaylist = libraryPath is not null &&
                           SamePath(libraryPath, _activePlaylistPath) &&
                           PlaylistMatches(document.Items);

        // Jeżeli aktualnie odtwarzany materiał nie należy do nowej playlisty,
        // zatrzymaj go, aby lista i odtwarzanie pozostały spójne.
        if (HasMedia && !string.IsNullOrWhiteSpace(_currentPath) &&
            IndexOfPath(document.Items, _currentPath) < 0)
        {
            await StopAsync();
        }

        if (!string.IsNullOrWhiteSpace(libraryPath))
        {
            _activePlaylistPath = libraryPath;
        }

        if (!string.IsNullOrWhiteSpace(document.Name))
        {
            _activePlaylistName = document.Name;
        }

        SetPlaylistSources(document.Sources, notify: true);
        _lastPlayedPath = targetPath;

        if (!samePlaylist)
        {
            Playlist.Clear();
            foreach (var item in document.Items)
            {
                Playlist.Add(item);
            }
        }

        _currentIndex = targetIndex;
        SelectedPlaylistItem = targetIndex >= 0 ? Playlist[targetIndex] : null;
        OnPlaylistChanged();
        RefreshPlaylistLibrary();

        if (!autoResume || targetIndex < 0)
        {
            return true;
        }

        var targetItem = Playlist[targetIndex];
        if (targetItem.IsMissing || !File.Exists(targetItem.Path))
        {
            targetItem.IsMissing = true;
            ShowToast($"Brak pliku: {targetItem.FileName}", osd: false);
            return true;
        }

        // Ten sam materiał jest już otwarty — nie przeładowuj go od nowa.
        if (SamePath(_currentPath, targetItem.Path))
        {
            return true;
        }

        // Wczytaj ostatni materiał zatrzymany w zapisanym miejscu — użytkownik
        // wznawia odtwarzanie dopiero przyciskiem play/pauza.
        await PlayIndexAsync(targetIndex, allowResume: true, autoPlay: false);
        return true;
    }

    private bool PlaylistMatches(IReadOnlyList<PlaylistItem> items)
    {
        if (Playlist.Count != items.Count)
        {
            return false;
        }

        for (var i = 0; i < items.Count; i++)
        {
            if (!SamePath(Playlist[i].Path, items[i].Path))
            {
                return false;
            }
        }

        return true;
    }

    private static int IndexOfPath(IReadOnlyList<PlaylistItem> items, string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return -1;
        }

        for (var i = 0; i < items.Count; i++)
        {
            if (SamePath(items[i].Path, path))
            {
                return i;
            }
        }

        return -1;
    }

    private static bool SamePath(string? left, string? right)
    {
        if (string.IsNullOrWhiteSpace(left) || string.IsNullOrWhiteSpace(right))
        {
            return false;
        }

        return string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
    }

    private void SetPlaylistSources(IEnumerable<string>? sources, bool notify)
    {
        _playlistSources.Clear();
        if (sources is not null)
        {
            foreach (var source in sources)
            {
                AddPlaylistSource(source, notify: false);
            }
        }

        if (notify)
        {
            OnPropertyChanged(nameof(HasPlaylistSources));
        }
    }

    private bool AddPlaylistSource(string? directory, bool notify = true)
    {
        if (string.IsNullOrWhiteSpace(directory))
        {
            return false;
        }

        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(directory);
        }
        catch
        {
            return false;
        }

        if (_playlistSources.Contains(fullPath, StringComparer.OrdinalIgnoreCase))
        {
            return false;
        }

        _playlistSources.Add(fullPath);
        if (notify)
        {
            OnPropertyChanged(nameof(HasPlaylistSources));
        }

        return true;
    }

    private void SavePlaylistState()
    {
        try
        {
            _services.PlaylistStore.Save(new CurrentPlaylistState
            {
                Paths = Playlist.Select(p => p.Path).ToList(),
                CurrentIndex = _currentIndex,
                PlaylistPath = _activePlaylistPath,
                PlaylistName = _activePlaylistName,
                Sources = _playlistSources.ToList(),
                LastPlayedPath = _lastPlayedPath
            });
        }
        catch (Exception ex)
        {
            _logger.Warn($"Nie udało się zapisać stanu playlisty: {ex.Message}");
        }
    }

    private void PersistActivePlaylistDocument()
    {
        if (string.IsNullOrWhiteSpace(_activePlaylistPath) ||
            !_activePlaylistPath.EndsWith(PlaylistLibraryService.Extension, StringComparison.OrdinalIgnoreCase) ||
            !_services.PlaylistLibrary.IsLibraryFile(_activePlaylistPath))
        {
            return;
        }

        try
        {
            _services.PlaylistLibrary.SaveToFile(
                _activePlaylistPath,
                _activePlaylistName,
                Playlist,
                _playlistSources,
                _currentIndex,
                _lastPlayedPath);
        }
        catch (Exception ex)
        {
            _logger.Warn($"Nie udało się zapisać playlisty: {ex.Message}");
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
        OnPropertyChanged(nameof(ActivePlaylistName));
        OnPropertyChanged(nameof(HasPlaylistSources));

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

        SavePlaylistState();
        PersistActivePlaylistDocument();
    }

    public async Task OpenFileDialogAsync()
    {
        var dialog = new OpenFileDialog
        {
            Title = LocalizationService.Instance.T("Otwórz plik multimedialny"),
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
            Title = LocalizationService.Instance.T("Dodaj pliki do playlisty"),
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
            Title = LocalizationService.Instance.T("Dodaj folder do playlisty"),
            InitialDirectory = Directory.Exists(Settings.LastDirectory)
                ? Settings.LastDirectory
                : Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
            Multiselect = false
        };

        if (dialog.ShowDialog() != true) return;
        var folder = dialog.FolderName;
        var wasEmpty = Playlist.Count == 0 && string.IsNullOrWhiteSpace(_activePlaylistPath);
        await AddPathsAsync([folder], playFirst: false, replace: false, expandFolders: true);

        // Playlista utworzona od zera z folderu trafia od razu do biblioteki,
        // dzięki czemu można ją później szybko przełączyć i odświeżyć.
        if (wasEmpty && string.IsNullOrWhiteSpace(_activePlaylistPath) && Playlist.Count > 0)
        {
            try
            {
                var name = Path.GetFileName(folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                if (string.IsNullOrWhiteSpace(name))
                {
                    name = "Playlista";
                }

                _activePlaylistPath = _services.PlaylistLibrary.SaveUnique(
                    name,
                    Playlist,
                    _playlistSources,
                    _currentIndex,
                    _lastPlayedPath);
                _activePlaylistName = Path.GetFileNameWithoutExtension(_activePlaylistPath);
                SavePlaylistState();
                PersistActivePlaylistDocument();
                RefreshPlaylistLibrary();
                OnPropertyChanged(nameof(ActivePlaylistName));
            }
            catch (Exception ex)
            {
                _logger.Warn($"Nie udało się dodać playlisty folderu do biblioteki: {ex.Message}");
            }
        }
    }

    public async Task AddPathsAsync(IEnumerable<string> paths, bool playFirst, bool replace, bool expandFolders = false)
    {
        try
        {
            var files = new List<string>();
            var sourceDirectories = new List<string>();
            foreach (var path in paths)
            {
                if (Directory.Exists(path))
                {
                    sourceDirectories.Add(path);
                    files.AddRange(MediaFileEnumerator.EnumerateMediaFiles(path, recursive: true));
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
                ShowToast(LocalizationService.Instance.T("Nie znaleziono plików multimedialnych."), osd: false);
                return;
            }

            if (replace)
            {
                Playlist.Clear();
                _currentIndex = -1;
                SelectedPlaylistItem = null;
                _activePlaylistPath = null;
                _activePlaylistName = "Playlista";
                _lastPlayedPath = null;
                SetPlaylistSources(null, notify: true);
            }

            foreach (var directory in sourceDirectories)
            {
                AddPlaylistSource(directory);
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

            ShowToast(LocalizationService.Instance.F(
                unique.Count == 1 ? "Dodano {0} plik do playlisty" : "Dodano {0} plików do playlisty",
                unique.Count), osd: false);
        }
        catch (Exception ex)
        {
            _logger.Error("Nie udało się dodać plików do playlisty.", ex);
            ShowToast(LocalizationService.Instance.T("Nie udało się dodać plików do playlisty."), osd: false);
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
        _lastPlayedPath = null;
        _activePlaylistPath = null;
        _activePlaylistName = "Playlista";
        SetPlaylistSources(null, notify: true);
        SelectedPlaylistItem = null;
        OnPlaylistChanged();
        RefreshPlaylistLibrary();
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
            ShowToast(LocalizationService.Instance.T("Playlista jest pusta."), osd: false);
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = LocalizationService.Instance.T("Zapisz playlistę"),
            Filter = SupportedFormats.PlaylistFilter,
            DefaultExt = ".lumenplaylist",
            InitialDirectory = _services.Paths.PlaylistsDirectory,
            FileName = PlaylistLibraryService.SanitizeFileName(_activePlaylistName) + ".lumenplaylist"
        };

        if (dialog.ShowDialog() != true) return;
        try
        {
            var name = Path.GetFileNameWithoutExtension(dialog.FileName);
            PlaylistFileService.Save(
                dialog.FileName,
                Playlist,
                name,
                _playlistSources,
                _currentIndex,
                _lastPlayedPath);

            if (_services.PlaylistLibrary.IsLibraryFile(dialog.FileName) &&
                dialog.FileName.EndsWith(PlaylistLibraryService.Extension, StringComparison.OrdinalIgnoreCase))
            {
                _activePlaylistPath = dialog.FileName;
                _activePlaylistName = name;
                SavePlaylistState();
                RefreshPlaylistLibrary();
                OnPropertyChanged(nameof(ActivePlaylistName));
            }

            ShowToast(LocalizationService.Instance.F("Zapisano playlistę: {0}", Path.GetFileName(dialog.FileName)));
        }
        catch (Exception ex)
        {
            _logger.Error("Nie udało się zapisać playlisty.", ex);
            ShowToast(LocalizationService.Instance.T("Nie udało się zapisać playlisty."), osd: false);
        }

        await Task.CompletedTask;
    }

    public async Task SavePlaylistToLibraryAsync()
    {
        if (Playlist.Count == 0)
        {
            ShowToast(LocalizationService.Instance.T("Playlista jest pusta."), osd: false);
            return;
        }

        var name = Views.PromptDialog.Ask(
            null,
            "Zapisz w bibliotece",
            "Nazwa playlisty:",
            string.IsNullOrWhiteSpace(_activePlaylistName) ? "Playlista" : _activePlaylistName);
        if (name is null)
        {
            return;
        }

        try
        {
            _activePlaylistPath = _services.PlaylistLibrary.Save(
                name,
                Playlist,
                _playlistSources,
                _currentIndex,
                _lastPlayedPath);
            _activePlaylistName = name;
            SavePlaylistState();
            PersistActivePlaylistDocument();
            RefreshPlaylistLibrary();
            OnPropertyChanged(nameof(ActivePlaylistName));
            ShowToast(LocalizationService.Instance.F("Zapisano playlistę w bibliotece: {0}", name));
        }
        catch (Exception ex)
        {
            _logger.Error("Nie udało się zapisać playlisty w bibliotece.", ex);
            ShowToast(LocalizationService.Instance.T("Nie udało się zapisać playlisty w bibliotece."), osd: false);
        }

        await Task.CompletedTask;
    }

    public async Task RefreshPlaylistAsync()
    {
        if (_playlistSources.Count == 0)
        {
            ShowToast(LocalizationService.Instance.T("Ta playlista nie ma folderu źródłowego do odświeżenia."), osd: false);
            return;
        }

        try
        {
            var result = PlaylistSourceRefresher.Refresh(Playlist, _playlistSources);
            if (!result.HasSources)
            {
                ShowToast(LocalizationService.Instance.T("Brak folderów źródłowych do odświeżenia."), osd: false);
                return;
            }

            var currentPath = _currentPath ?? _lastPlayedPath;
            Playlist.Clear();
            foreach (var item in result.Items)
            {
                Playlist.Add(item);
            }

            _currentIndex = FindPlaylistIndex(currentPath);
            SelectedPlaylistItem = _currentIndex >= 0
                ? Playlist[_currentIndex]
                : Playlist.FirstOrDefault(i => !i.IsMissing) ?? Playlist.FirstOrDefault();

            OnPlaylistChanged();
            ShowToast(LocalizationService.Instance.F("Odświeżono playlistę: +{0}, −{1}", result.Added, result.Removed));
        }
        catch (Exception ex)
        {
            _logger.Error("Nie udało się odświeżyć playlisty.", ex);
            ShowToast(LocalizationService.Instance.T("Nie udało się odświeżyć playlisty."), osd: false);
        }

        await Task.CompletedTask;
    }

    public async Task OpenPlaylistDialogAsync()
    {
        var dialog = new OpenFileDialog
        {
            Title = LocalizationService.Instance.T("Otwórz playlistę"),
            Filter = SupportedFormats.PlaylistFilter,
            Multiselect = false,
            InitialDirectory = Directory.Exists(Settings.LastDirectory)
                ? Settings.LastDirectory
                : _services.Paths.PlaylistsDirectory
        };

        if (dialog.ShowDialog() != true) return;
        try
        {
            var document = PlaylistFileService.LoadDocument(dialog.FileName);
            var libraryPath = _services.PlaylistLibrary.Import(dialog.FileName, document);
            var libraryDocument = _services.PlaylistLibrary.IsLibraryFile(libraryPath)
                ? PlaylistFileService.LoadDocument(libraryPath)
                : document;
            await LoadPlaylistDocumentAsync(libraryDocument, libraryPath, autoResume: true);
            ShowToast(LocalizationService.Instance.F("Wczytano playlistę ({0} pozycji)", Playlist.Count));
        }
        catch (Exception ex)
        {
            _logger.Error("Nie udało się wczytać playlisty.", ex);
            ShowToast(LocalizationService.Instance.T("Nie udało się wczytać playlisty."), osd: false);
        }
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

        var position = entry.CanResume ? entry.Position : 0;
        await OpenPathAsync(entry.Path, position, autoPlay: true, allowResume: false);
    }

    public async Task RemoveHistoryAsync(HistoryEntry? entry)
    {
        if (entry is null) return;
        await _services.History.RemoveAsync(entry.Path);
        await RefreshHistoryAsync();
        ShowToast(LocalizationService.Instance.T("Usunięto wpis z historii"), osd: false);
    }

    public async Task ClearHistoryAsync()
    {
        await _services.History.ClearAsync();
        await RefreshHistoryAsync();
        ShowToast(LocalizationService.Instance.T("Historia odtwarzania wyczyszczona"), osd: false);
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
            OnPropertyChanged(nameof(ScreenshotsCountText));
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
            ShowToast(LocalizationService.Instance.T("Plik zrzutu już nie istnieje."), osd: false);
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
            ShowToast(LocalizationService.Instance.T("Usunięto zrzut ekranu"), osd: false);
        }
        catch (Exception ex)
        {
            _logger.Warn($"Nie udało się usunąć zrzutu: {ex.Message}");
            ShowToast(LocalizationService.Instance.T("Nie udało się usunąć zrzutu."), osd: false);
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
            ShowToast(LocalizationService.Instance.T("Nie udało się otworzyć pliku/folderu."), osd: false);
        }
    }
}
