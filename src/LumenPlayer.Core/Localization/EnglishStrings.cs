namespace LumenPlayer.Core.Localization;

/// <summary>
/// Tłumaczenia interfejsu na angielski. Kluczami są dokładne teksty polskie
/// używane w XAML i w kodzie. Brak wpisu oznacza bezpieczny powrót do polskiego.
/// </summary>
internal static class EnglishStrings
{
    public static readonly IReadOnlyDictionary<string, string> Translations =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            // ---------------- Pasek tytułowy, powitanie, aktualizacje ----------------
            ["Otwórz plik (Ctrl+O)"] = "Open file (Ctrl+O)",
            ["Otwórz"] = "Open",
            ["Dodaj pliki do playlisty"] = "Add files to playlist",
            ["Dodaj folder"] = "Add folder",
            ["Przywróć pełne okno"] = "Restore full window",
            ["Zawsze na wierzchu (Ctrl+T)"] = "Always on top (Ctrl+T)",
            ["Ustawienia (Ctrl+,)"] = "Settings (Ctrl+,)",
            ["Minimalizuj"] = "Minimize",
            ["Maksymalizuj"] = "Maximize",
            ["Zamknij"] = "Close",
            ["Dostępna aktualizacja"] = "Update available",
            ["Zainstaluj"] = "Install",
            ["Zainstaluj aktualizację"] = "Install update",
            ["Ukryj powiadomienie"] = "Hide notification",
            ["Ukryj powiadomienie o aktualizacji"] = "Hide update notification",
            ["Zaawansowany odtwarzacz multimedialny"] = "Advanced media player",
            ["Otwórz plik"] = "Open file",
            ["Otwórz playlistę"] = "Open playlist",
            ["Możesz też przeciągnąć pliki lub folder tutaj."] = "You can also drag files or a folder here.",
            ["Ostatnio odtwarzane"] = "Recently played",
            ["Zrzut ekranu (F12)"] = "Screenshot (F12)",
            ["Buforowanie…"] = "Buffering…",
            ["Przygotowywanie napisów"] = "Preparing subtitles",
            ["Lumen analizuje całe audio, aby odtwarzanie nie obciążało procesora i napisy nie miały opóźnień."] =
                "Lumen analyses the entire audio so playback does not tax the CPU and subtitles are not delayed.",
            ["Anuluj przygotowanie"] = "Cancel preparation",

            // ---------------- Panel boczny: playlista ----------------
            ["Playlista"] = "Playlist",
            ["Lista odtwarzania"] = "Playlist",
            ["Szybkie przełączanie playlist z biblioteki"] = "Quick playlist switching from the library",
            ["Odśwież playlistę: dodaj nowe pliki z folderu i usuń brakujące"] =
                "Refresh playlist: add new files from the folder and remove missing ones",
            ["Zapisz playlistę w bibliotece"] = "Save playlist to library",
            ["Szukaj w playliście…"] = "Search playlist…",
            ["Dodaj pliki"] = "Add files",
            ["Usuń z playlisty"] = "Remove from playlist",
            ["Playlista jest pusta"] = "Playlist is empty",
            ["Dodaj pliki lub folder, aby zacząć."] = "Add files or a folder to get started.",
            ["Wczytaj playlistę"] = "Load playlist",
            ["Zapisz playlistę"] = "Save playlist",
            ["Przesuń w górę"] = "Move up",
            ["Przesuń w dół"] = "Move down",
            ["Wyczyść playlistę"] = "Clear playlist",

            // ---------------- Panel boczny: obraz ----------------
            ["Obraz"] = "Video",
            ["Geometria obrazu"] = "Video geometry",
            ["Pomniejsz"] = "Zoom out",
            ["Powiększ"] = "Zoom in",
            ["Reset zoomu i przesunięcia"] = "Reset zoom and pan",
            ["Deinterlacing"] = "Deinterlacing",
            ["Kółko myszy nad obrazem powiększa w miejscu kursora. Przeciąganie lewym przyciskiem przesuwa obraz."] =
                "The mouse wheel over the video zooms at the cursor. Drag with the left button to pan.",
            ["Korekcja obrazu"] = "Image adjustment",
            ["Jasność"] = "Brightness",
            ["Kontrast"] = "Contrast",
            ["Nasycenie"] = "Saturation",
            ["Gamma"] = "Gamma",
            ["Ostrość"] = "Sharpness",
            ["Przywróć domyślne"] = "Restore defaults",

            // ---------------- Panel boczny: dźwięk ----------------
            ["Dźwięk"] = "Audio",
            ["Ścieżki audio"] = "Audio tracks",
            ["Brak ścieżek audio"] = "No audio tracks",
            ["Domyślny miks"] = "Default mix",
            ["Equalizer"] = "Equalizer",
            ["Włącz"] = "Enable",
            ["Zapisz preset"] = "Save preset",
            ["Usuń preset"] = "Delete preset",
            ["Preamp"] = "Preamp",
            ["Reset EQ"] = "Reset EQ",
            ["Opóźnienie dźwięku"] = "Audio delay",
            ["Dodatnie wartości opóźniają dźwięk względem obrazu."] =
                "Positive values delay audio relative to video.",

            // ---------------- Panel boczny: napisy i transkrypcja ----------------
            ["Napisy"] = "Subtitles",
            ["Ścieżka napisów"] = "Subtitle track",
            ["Wczytaj plik…"] = "Load file…",
            ["Odśwież listę napisów"] = "Refresh subtitle list",
            ["dodaj"] = "add",
            ["Wygląd"] = "Appearance",
            ["Pokazuj napisy"] = "Show subtitles",
            ["Rozmiar"] = "Size",
            ["Pozycja"] = "Position",
            ["Kolor"] = "Color",
            ["Model i język"] = "Model and language",
            ["Wspólne dla transkrypcji na żywo i napisów przygotowywanych przed odtwarzaniem."] =
                "Shared by live transcription and subtitles prepared before playback.",
            ["Język"] = "Language",
            ["Model"] = "Model",
            ["Pobierz model"] = "Download model",
            ["Folder modeli"] = "Models folder",
            ["Odśwież listę modeli"] = "Refresh model list",
            ["Ścieżka audio do transkrypcji"] = "Audio track for transcription",
            ["Wybór jest niezależny od aktywnego miksu odtwarzania."] =
                "The selection is independent of the active playback mix.",
            ["Napisy przed odtwarzaniem"] = "Subtitles before playback",
            ["Anuluj"] = "Cancel",
            ["Przygotuj ponownie"] = "Prepare again",
            ["Live Transcription"] = "Live Transcription",
            ["Transkrybuj mowę na żywo"] = "Transcribe speech live",
            ["Osobna ścieżka napisów „Live Transcription”. Nie zastępuje napisów wbudowanych ani plików użytkownika. Korzysta z modelu, języka i ścieżki audio ustawionych powyżej."] =
                "A separate “Live Transcription” subtitle track. It does not replace embedded subtitles or user files. It uses the model, language and audio track set above.",
            ["Zatrzymaj"] = "Stop",
            ["Zapisz transkrypcję jako SRT"] = "Save transcription as SRT",
            ["Zapisz transkrypcję jako VTT"] = "Save transcription as VTT",
            ["Zapisz transkrypcję jako TXT"] = "Save transcription as TXT",
            ["Opóźnienie napisów"] = "Subtitle delay",

            // ---------------- Panel boczny: informacje, historia, zrzuty ----------------
            ["Informacje"] = "Information",
            ["Odtwarzany plik"] = "Playing file",
            ["Czas"] = "Time",
            ["Klatki"] = "Frames",
            ["Kodek wideo"] = "Video codec",
            ["Kodek audio"] = "Audio codec",
            ["Format"] = "Format",
            ["Dekoder"] = "Decoder",
            ["Wydajność"] = "Performance",
            ["Metadane"] = "Metadata",
            ["Brak metadanych"] = "No metadata",
            ["Dane aplikacji"] = "Application data",
            ["Otwórz folder dzienników"] = "Open logs folder",
            ["Otwórz folder danych"] = "Open data folder",
            ["Historia"] = "History",
            ["Wznów"] = "Resume",
            ["Usuń wpis"] = "Remove entry",
            ["Historia jest pusta"] = "History is empty",
            ["Wyczyść historię"] = "Clear history",
            ["Zrzuty ekranu"] = "Screenshots",
            ["Usuń"] = "Delete",
            ["Brak zrzutów ekranu"] = "No screenshots",
            ["Naciśnij F12 podczas odtwarzania."] = "Press F12 during playback.",
            ["Otwórz folder zrzutów"] = "Open screenshots folder",
            ["Przygotowywanie napisów z całego materiału"] = "Preparing subtitles from the entire media",

            // ---------------- Pasek odtwarzania ----------------
            ["Pokaż / ukryj panel boczny (Ctrl+B)"] = "Show / hide side panel (Ctrl+B)",
            ["Napisy (V)"] = "Subtitles (V)",
            ["Odtwarzanie losowe"] = "Shuffle",
            ["Tryb powtarzania"] = "Repeat mode",
            ["Poprzedni materiał"] = "Previous media",
            ["Poprzedni (Ctrl+←)"] = "Previous (Ctrl+←)",
            ["Cofnij 5 s (←)"] = "Rewind 5 s (←)",
            ["Cofnij 5 sekund"] = "Rewind 5 seconds",
            ["Przewiń 5 s (→)"] = "Forward 5 s (→)",
            ["Przewiń 5 sekund"] = "Forward 5 seconds",
            ["Następny materiał"] = "Next media",
            ["Następny (Ctrl+→)"] = "Next (Ctrl+→)",
            ["Wycisz (M)"] = "Mute (M)",
            ["Prędkość odtwarzania"] = "Playback speed",
            ["Ustaw punkt A (A)"] = "Set point A (A)",
            ["Ustaw punkt B (B)"] = "Set point B (B)",
            ["Wyczyść pętlę A-B (C)"] = "Clear A-B loop (C)",
            ["Mini player (Ctrl+M)"] = "Mini player (Ctrl+M)",
            ["Pełny ekran (F11)"] = "Fullscreen (F11)",

            // ---------------- Ustawienia: ogólne i wygląd ----------------
            ["Ustawienia — Lumen Player"] = "Settings — Lumen Player",
            ["Ustawienia"] = "Settings",
            ["Odtwarzanie"] = "Playback",
            ["Odtwarzanie i zachowanie"] = "Playback and behavior",
            ["Wznawiaj odtwarzanie od zapisanej pozycji"] = "Resume playback from the saved position",
            ["Automatycznie odtwarzaj następny plik"] = "Automatically play the next file",
            ["Pamiętaj ustawienia ścieżek audio dla plików"] = "Remember audio track settings per file",
            ["Przywracaj playlistę przy starcie"] = "Restore playlist on startup",
            ["Domyślnie wyłączone: Lumen nie wczytuje playlisty ani ostatniego materiału przy starcie."] =
                "Off by default: Lumen does not load the playlist or the last media on startup.",
            ["Automatycznie wczytuj napisy z plików obok materiału"] =
                "Automatically load subtitles from files next to the media",
            ["Pokaż panel boczny przy starcie"] = "Show side panel on startup",
            ["Okno zawsze na wierzchu"] = "Always on top",
            ["Dekodowanie wideo"] = "Video decoding",
            ["Zmiana dekodera wymaga ponownego uruchomienia silnika; aplikacja zrobi to automatycznie i wznowi odtwarzanie."] =
                "Changing the decoder restarts the engine; the app does this automatically and resumes playback.",
            ["Motyw kolorystyczny"] = "Color theme",
            ["Paleta tła, paneli i obramowań. Zmiana jest widoczna od razu na podglądzie i w całym odtwarzaczu."] =
                "Background, panel and border palette. Changes are visible immediately in the preview and across the player.",
            ["podgląd palety"] = "palette preview",
            ["Kolor akcentu"] = "Accent color",
            ["Własny kolor"] = "Custom color",
            ["Wybierz kolor…"] = "Choose color…",
            ["Wizualny wybór koloru"] = "Visual color picker",
            ["Odcień"] = "Hue",
            ["Tło akcentu (%)"] = "Accent background (%)",
            ["Intensywność delikatnego tła pod zaznaczonymi elementami."] =
                "Intensity of the subtle background behind selected elements.",
            ["Czcionka interfejsu"] = "Interface font",
            ["Rodzina, rozmiar, pogrubienie i kursywa są stosowane od razu w całym odtwarzaczu."] =
                "Family, size, bold and italic are applied immediately across the player.",
            ["Rodzina"] = "Family",
            ["Pogrubienie"] = "Bold",
            ["Kursywa"] = "Italic",
            ["Ikony"] = "Icons",
            ["Pogrubienie ikon"] = "Bold icons",
            ["Kursywa ikon"] = "Italic icons",
            ["Ikony mają własny styl — zmiany czcionki tekstu nie zniekształcają glifów."] =
                "Icons have their own style — text font changes do not distort glyphs.",
            ["Podgląd czcionki — Lumen Player"] = "Font preview — Lumen Player",
            ["Napisy, panele i etykiety korzystają z tej samej rodziny."] =
                "Subtitles, panels and labels use the same family.",
            ["Kształt i pasek odtwarzania"] = "Shape and playback bar",
            ["Zaokrąglenie rogów"] = "Corner radius",
            ["Pokaż punkty A/B na pasku postępu"] = "Show A/B points on the progress bar",
            ["Delikatne znaczniki A i B na pasku, bez zasłaniania podglądu."] =
                "Subtle A and B markers on the bar without covering the preview.",
            ["Podświetl fragment pętli A–B"] = "Highlight the A–B loop region",
            ["Podgląd na żywo"] = "Live preview",
            ["Motyw, akcent i zaokrąglenia zmieniają się natychmiast."] =
                "Theme, accent and corner radius change instantly.",
            ["Akcent"] = "Accent",
            ["Przycisk"] = "Button",
            ["Rozmiar czcionki"] = "Font size",
            ["Pozycja (0–100)"] = "Position (0–100)",
            ["Opóźnienie (ms)"] = "Delay (ms)",
            ["Kolor (#AARRGGBB)"] = "Color (#AARRGGBB)",
            ["Napisy działają także dla plików z samym dźwiękiem — są rysowane nad okładką audio."] =
                "Subtitles also work for audio-only files — they are drawn over the audio cover.",
            ["Dołączaj napisy do zrzutów"] = "Include subtitles in screenshots",
            ["Zmień…"] = "Change…",
            ["Transkrypcja"] = "Transcription",
            ["Te ustawienia są wspólne dla transkrypcji na żywo i napisów przygotowywanych przed odtwarzaniem."] =
                "These settings are shared by live transcription and subtitles prepared before playback.",
            ["Przeglądaj…"] = "Browse…",
            ["Odśwież"] = "Refresh",
            ["Modele whisper.cpp (pliki ggml-*.bin) są wczytywane z wybranego folderu. Domyślnie: %APPDATA%\\LumenPlayer\\models."] =
                "whisper.cpp models (ggml-*.bin files) are loaded from the selected folder. Default: %APPDATA%\\LumenPlayer\\models.",
            ["Wydajność transkrypcji"] = "Transcription performance",
            ["Wątki CPU"] = "CPU threads",
            ["Priorytet procesu"] = "Process priority",
            ["0 wątków oznacza automatyczny dobór. Whisper działa w osobnym procesie, więc błąd transkrypcji nie zatrzymuje odtwarzania."] =
                "0 threads means automatic selection. Whisper runs in a separate process, so a transcription error does not stop playback.",
            ["Osobna ścieżka napisów tworzona podczas odtwarzania. Korzysta z modelu, języka i wydajności ustawionych powyżej."] =
                "A separate subtitle track created during playback. It uses the model, language and performance settings above.",
            ["Przygotuj napisy z całego materiału przed odtwarzaniem"] =
                "Prepare subtitles from the entire media before playback",
            ["Lumen najpierw analizuje całe audio i zapisuje gotowy plik SRT, a dopiero potem zaczyna odtwarzanie. Dzięki temu późniejsze odtwarzanie nie obciąża CPU i napisy nie mają opóźnień. Kolejne otwarcie tego samego pliku korzysta z gotowych napisów."] =
                "Lumen first analyses the entire audio and saves a ready SRT file, then starts playback. This keeps later playback light on the CPU and subtitles free of delays. Opening the same file again reuses the prepared subtitles.",
            ["Skróty"] = "Shortcuts",
            ["Skróty klawiszowe"] = "Keyboard shortcuts",
            ["Kliknij pole skrótu i naciśnij wybraną kombinację klawiszy."] =
                "Click a shortcut field and press the key combination you want.",
            ["O aplikacji"] = "About",
            ["Wersja"] = "Version",
            ["Silnik"] = "Engine",
            ["Plik mpv"] = "mpv file",
            ["Folder danych"] = "Data folder",
            ["Otwórz dzienniki"] = "Open logs",
            ["Lumen Player korzysta z mpv (GPLv2+) oraz bibliotek .NET. Pełne informacje o licencjach znajdują się w pliku THIRD-PARTY-NOTICES.md."] =
                "Lumen Player uses mpv (GPLv2+) and .NET libraries. Full license information is in THIRD-PARTY-NOTICES.md.",
            ["Aktualizacje"] = "Updates",
            ["Sprawdzaj aktualizacje przy uruchomieniu"] = "Check for updates on startup",
            ["Lumen sprawdza publiczne wydania na GitHubie i proponuje instalację nowszej wersji. Pobrany instalator jest weryfikowany sumą SHA-256."] =
                "Lumen checks public GitHub releases and offers to install a newer version. The downloaded installer is verified with a SHA-256 checksum.",
            ["Sprawdź aktualizacje"] = "Check for updates",
            ["Wygląd zmienia się na żywo. Pozostałe zmiany zapiszesz przyciskiem „Zapisz”."] =
                "Appearance changes live. Other changes are saved with “Save”.",
            ["Zapisz"] = "Save",
            ["Gotowe"] = "Done",
            ["A — 01:24    B — 02:40"] = "A — 01:24    B — 02:40",

            // ---------------- Język interfejsu ----------------
            ["Język interfejsu"] = "Interface language",
            ["Systemowy (eksperymentalny)"] = "System (experimental)",
            ["Polski"] = "Polish",
            ["English"] = "English",
            ["Wybierz język aplikacji. Zmiana zostanie zastosowana po zapisaniu ustawień."] =
                "Choose the application language. The change applies after saving settings.",
            ["Język interfejsu został zmieniony."] = "The interface language has been changed.",
            ["Polski (zalecany)"] = "Polish (recommended)",
            ["Angielski"] = "English",
            ["1 plik"] = "1 file",
            ["{0} plików"] = "{0} files",

            // ---------------- Komunikaty i błędy aplikacji ----------------
            ["Gotowy"] = "Ready",
            ["Otwieranie"] = "Opening",
            ["Silnik mpv: uruchamianie"] = "mpv engine: starting",
            ["Pauza (Spacja)"] = "Pause (Space)",
            ["Odtwórz (Spacja)"] = "Play (Space)",
            ["Plik audio"] = "Audio file",
            ["A-B: wyłączona"] = "A-B: off",
            ["EQ wyłączony"] = "EQ off",
            ["EQ aktywny · pasma płaskie"] = "EQ active · flat bands",
            ["EQ aktywny · {0} pasmo"] = "EQ active · {0} band",
            ["EQ aktywny · {0} pasma"] = "EQ active · {0} bands",
            ["{0} pozycja"] = "{0} item",
            ["{0} pozycji"] = "{0} items",
            ["{0} z {1}"] = "{0} of {1}",
            ["Odtwarzanie losowe: włączone"] = "Shuffle: on",
            ["Odtwarzanie losowe: wyłączone"] = "Shuffle: off",
            ["Powtarzanie: jeden materiał (kliknij, aby zmienić)"] =
                "Repeat: one item (click to change)",
            ["Powtarzanie: cała playlista (kliknij, aby zmienić)"] =
                "Repeat: entire playlist (click to change)",
            ["Powtarzanie: wyłączone (kliknij, aby włączyć)"] =
                "Repeat: off (click to enable)",
            ["losowo"] = "shuffle",
            ["powtarzanie playlisty"] = "repeat playlist",
            ["powtarzanie materiału"] = "repeat item",
            ["bez powtarzania"] = "no repeat",
            ["Wyłączono zawsze na wierzchu"] = "Always on top disabled",
            ["Kolor musi mieć format #AARRGGBB lub #RRGGBB."] =
                "Color must use #AARRGGBB or #RRGGBB format.",
            ["Ustawienia zapisane"] = "Settings saved",
            ["Nieprawidłowe ustawienia"] = "Invalid settings",
            ["Powtarzanie: cała playlista"] = "Repeat: entire playlist",
            ["Powtarzanie: bieżący materiał"] = "Repeat: current item",
            ["Powtarzanie: wyłączone"] = "Repeat: off",
            ["Własny"] = "Custom",
            ["Płaski"] = "Flat",
            ["Mój preset"] = "My preset",
            ["Podaj nazwę nowego presetu:"] = "Enter a name for the new preset:",
            ["Nie można usunąć wbudowanego presetu."] = "Built-in presets cannot be deleted.",
            ["Usunięto preset „{0}”"] = "Deleted preset “{0}”",
            ["Przywrócono domyślny miks audio"] = "Restored the default audio mix",
            ["Przywrócono domyślne ustawienia obrazu"] = "Restored default image settings",
            ["dźwięk wyłączony"] = "audio off",
            ["Napisy włączone"] = "Subtitles on",
            ["Napisy wyłączone"] = "Subtitles off",
            ["Zoom i przesunięcie zresetowane"] = "Zoom and pan reset",
            ["Wybierz plik napisów"] = "Choose a subtitle file",
            ["Głośność: {0}"] = "Volume: {0}",
            ["Prędkość: {0}"] = "Speed: {0}",
            ["Dźwięk włączony"] = "Audio on",
            ["Brak odtwarzanego materiału"] = "No media playing",
            ["To ostatni materiał na playliście"] = "This is the last item in the playlist",
            ["Brak wcześniejszych materiałów"] = "No previous media",
            ["To pierwszy materiał na playliście"] = "This is the first item in the playlist",
            ["Pętla A: {0}"] = "Loop A: {0}",
            ["Pętla B: {0}"] = "Loop B: {0}",
            ["Punkt B musi znajdować się po punkcie A."] = "Point B must be after point A.",
            ["Pętla A-B wyczyszczona"] = "A-B loop cleared",
            ["Opóźnienie dźwięku: {0}"] = "Audio delay: {0}",
            ["Opóźnienie napisów: {0}"] = "Subtitle delay: {0}",

            // ---------------- Biblioteka i historia ----------------
            ["Nie udało się przywrócić playlisty: {0}"] = "Failed to restore the playlist: {0}",
            ["Nie udało się odświeżyć biblioteki playlist: {0}"] =
                "Failed to refresh the playlist library: {0}",
            ["Wczytano playlistę: {0}"] = "Playlist loaded: {0}",
            ["Nie udało się wczytać playlisty '{0}'."] = "Failed to load playlist '{0}'.",
            ["Nie udało się wczytać playlisty."] = "Failed to load the playlist.",
            ["Nie udało się zapisać stanu playlisty: {0}"] = "Failed to save playlist state: {0}",
            ["Nie udało się zapisać playlisty: {0}"] = "Failed to save the playlist: {0}",
            ["Nie udało się zsynchronizować stanu nawigacji: {0}"] =
                "Failed to synchronize navigation state: {0}",
            ["Otwórz plik multimedialny"] = "Open media file",
            ["Nie udało się dodać playlisty folderu do biblioteki: {0}"] =
                "Failed to add the folder playlist to the library: {0}",
            ["Nie znaleziono plików multimedialnych."] = "No media files found.",
            ["Nie udało się dodać plików do playlisty."] = "Failed to add files to the playlist.",
            ["Zapisano playlistę: {0}"] = "Playlist saved: {0}",
            ["Nie udało się zapisać playlisty."] = "Failed to save the playlist.",
            ["Zapisano playlistę w bibliotece: {0}"] = "Playlist saved to the library: {0}",
            ["Nie udało się zapisać playlisty w bibliotece."] =
                "Failed to save the playlist to the library.",
            ["Ta playlista nie ma folderu źródłowego do odświeżenia."] =
                "This playlist has no source folder to refresh.",
            ["Brak folderów źródłowych do odświeżenia."] = "No source folders to refresh.",
            ["Odświeżono playlistę: +{0}, −{1}"] = "Playlist refreshed: +{0}, −{1}",
            ["Nie udało się odświeżyć playlisty."] = "Failed to refresh the playlist.",
            ["Wczytano playlistę ({0} pozycji)"] = "Playlist loaded ({0} items)",
            ["Nie udało się odświeżyć historii: {0}"] = "Failed to refresh history: {0}",
            ["Usunięto wpis z historii"] = "History entry removed",
            ["Nie udało się odświeżyć listy zrzutów: {0}"] =
                "Failed to refresh the screenshot list: {0}",
            ["Plik zrzutu już nie istnieje."] = "The screenshot file no longer exists.",
            ["Usunięto zrzut ekranu"] = "Screenshot deleted",
            ["Nie udało się usunąć zrzutu: {0}"] = "Failed to delete the screenshot: {0}",
            ["Nie udało się usunąć zrzutu."] = "Failed to delete the screenshot.",
            ["Nie udało się otworzyć '{0}': {1}"] = "Failed to open '{0}': {1}",
            ["Nie udało się otworzyć pliku/folderu."] = "Failed to open the file/folder.",

            // ---------------- Obraz, dźwięk, napisy: błędy ----------------
            ["Nie udało się ustawić właściwości mpv '{0}': {1}"] =
                "Failed to set mpv property '{0}': {1}",
            ["Nie udało się zastosować miksu ścieżek audio."] =
                "Failed to apply the audio track mix.",
            ["Nie udało się zmiksować ścieżek audio."] = "Failed to mix the audio tracks.",
            ["Nie udało się zastosować equalizera: {0}"] = "Failed to apply the equalizer: {0}",
            ["Nie udało się ustawić obrazu '{0}': {1}"] = "Failed to set image property '{0}': {1}",
            ["Nie udało się zastosować ustawień napisów: {0}"] =
                "Failed to apply subtitle settings: {0}",
            ["Nie udało się odświeżyć listy napisów: {0}"] =
                "Failed to refresh the subtitle list: {0}",
            ["Nie udało się zmienić ścieżki napisów."] = "Failed to change the subtitle track.",
            ["Nie udało się zmienić napisów."] = "Failed to change subtitles.",
            ["Nie udało się automatycznie dodać napisów: {0}"] =
                "Failed to add subtitles automatically: {0}",
            ["Plik napisów nie istnieje."] = "The subtitle file does not exist.",
            ["Nieobsługiwany format napisów."] = "Unsupported subtitle format.",
            ["Nie udało się dodać pliku napisów."] = "Failed to add the subtitle file.",
            ["Nie udało się dodać napisów: {0}"] = "Failed to add subtitles: {0}",

            // ---------------- Odtwarzanie: błędy i statusy ----------------
            ["Nie znaleziono mpv.exe — umieść go w folderze „mpv” obok aplikacji."] =
                "mpv.exe not found — place it in the “mpv” folder next to the application.",
            ["Nie udało się uruchomić silnika mpv."] = "Failed to start the mpv engine.",
            ["mpv: próba dekodowania programowego…"] = "mpv: trying software decoding…",
            ["Silnik mpv niedostępny"] = "mpv engine unavailable",
            ["Silnik mpv nie działa"] = "mpv engine is not running",
            ["Nie można uruchomić mpv: {0}"] = "Cannot start mpv: {0}",
            ["Błąd odtwarzania: {0}"] = "Playback error: {0}",
            ["Nie można odtworzyć pliku: {0}"] = "Cannot play the file: {0}",
            ["Zakończono odtwarzanie"] = "Playback finished",
            ["Nie udało się przejść do następnego pliku."] = "Failed to move to the next file.",
            ["Nie udało się odtworzyć następnego pliku."] = "Failed to play the next file.",
            ["Silnik mpv uległ awarii — restartuję odtwarzanie…"] =
                "The mpv engine crashed — restarting playback…",
            ["Nie udało się przywrócić silnika mpv"] = "Failed to restore the mpv engine",
            ["Nie udało się odzyskać odtwarzania po awarii mpv."] =
                "Failed to recover playback after the mpv crash.",
            ["Nie udało się przywrócić odtwarzania."] = "Failed to restore playback.",
            ["Błąd podczas zatrzymywania mpv: {0}"] = "Error while stopping mpv: {0}",
            ["Próba otwarcia nieistniejącego pliku: {0}"] =
                "Attempted to open a missing file: {0}",
            ["Nieobsługiwany format pliku."] = "Unsupported file format.",
            ["Silnik mpv nie jest dostępny."] = "The mpv engine is not available.",
            ["Nie można wznowić odtwarzania po przygotowaniu napisów: {0}"] =
                "Cannot resume playback after preparing subtitles: {0}",
            ["Nie można otworzyć pliku: {0}"] = "Cannot open the file: {0}",
            ["Nie udało się przełączyć pauzy: {0}"] = "Failed to toggle pause: {0}",
            ["Nie udało się zatrzymać odtwarzania: {0}"] = "Failed to stop playback: {0}",
            ["Nie udało się przewinąć: {0}"] = "Failed to seek: {0}",
            ["Nie udało się wrócić do początku materiału: {0}"] =
                "Failed to return to the beginning: {0}",
            ["Nie udało się przejść o klatkę: {0}"] = "Failed to step one frame: {0}",
            ["Nie udało się zapisać zrzutu ekranu."] = "Failed to save the screenshot.",
            ["Błąd zrzutu ekranu: {0}"] = "Screenshot error: {0}",
            ["Nie udało się ustawić pętli A-B: {0}"] = "Failed to set the A-B loop: {0}",
            ["mpv: dekodowanie programowe"] = "mpv: software decoding",
            ["mpv: gotowy"] = "mpv: ready",
            ["Brak pliku mpv.exe"] = "mpv.exe missing",

            // ---------------- Napisy wstępne ----------------
            ["Lumen — napisy wstępne"] = "Lumen — pre-prepared subtitles",
            ["Napisy z całego materiału można przygotować przed odtwarzaniem."] =
                "Subtitles for the entire media can be prepared before playback.",
            ["Przygotowywanie napisów…"] = "Preparing subtitles…",
            ["Błąd przygotowania"] = "Preparation error",
            ["Nie udało się przygotować napisów."] = "Failed to prepare subtitles.",
            ["Przygotowanie napisów zostało anulowane."] = "Subtitle preparation was cancelled.",
            ["{0} fragmentów"] = "{0} segments",
            ["Otwórz materiał, aby przygotować napisy."] = "Open media to prepare subtitles.",
            ["Napisy przygotowane i podpięte."] = "Subtitles prepared and attached.",
            ["Brak dźwięku"] = "No audio",
            ["Ten materiał nie zawiera ścieżki audio."] = "This media has no audio track.",
            ["Pobierz model whisper w panelu Napisy, aby przygotować napisy wcześniej."] =
                "Download a whisper model in the Subtitles panel to prepare subtitles in advance.",
            ["Nie znaleziono whisper.cpp lub ffmpeg — napisy zostaną przygotowane na żywo."] =
                "whisper.cpp or ffmpeg was not found — subtitles will be prepared live.",
            ["Transkrypcja wstępna: użyto gotowych napisów {0}."] =
                "Pre-transcription: reused prepared subtitles {0}.",
            ["Użyto gotowych napisów zapisanych przy poprzednim otwarciu."] =
                "Reused subtitles saved during a previous opening.",
            ["Gotowe napisy są zapisane, ale nie udało się ich podpiąć do odtwarzacza."] =
                "Prepared subtitles are saved, but could not be attached to the player.",
            ["Analizowanie całego materiału przed odtwarzaniem."] =
                "Analysing the entire media before playback.",
            ["{0} fragmentów · napisy podpięte do odtwarzania."] =
                "{0} segments · subtitles attached to playback.",
            ["{0} fragmentów · nie udało się podpiąć napisów."] =
                "{0} segments · failed to attach subtitles.",
            ["Odtwarzanie rozpocznie się bez gotowych napisów."] =
                "Playback will start without prepared subtitles.",
            ["Brak napisów"] = "No subtitles",
            ["Transkrypcja wstępna: {0}"] = "Pre-transcription: {0}",
            ["Transkrypcja wstępna: podpięto napisy {0}."] =
                "Pre-transcription: attached subtitles {0}.",
            ["Transkrypcja wstępna: nie można podpiąć napisów: {0}"] =
                "Pre-transcription: cannot attach subtitles: {0}",
            ["Transkrypcja wstępna: nie zakończyła się w czasie, przechodzę do nowego materiału."] =
                "Pre-transcription did not finish in time; moving to the new media.",
            ["Gotowe do przygotowania"] = "Ready to prepare",
            ["Brak modelu"] = "No model",
            ["Brak silnika"] = "No engine",
            ["Napisy gotowe"] = "Subtitles ready",
            ["Anulowano"] = "Cancelled",

            // ---------------- Transkrypcja na żywo ----------------
            ["Wyłączona"] = "Disabled",
            ["Transkrypcja mowy z odtwarzanego materiału."] =
                "Speech transcription from the playing media.",
            ["Tekst pojawi się tutaj podczas odtwarzania."] =
                "Text will appear here during playback.",
            ["brak fragmentów"] = "no segments",
            ["Język: {0} · zmiana zastosowana od kolejnego fragmentu."] =
                "Language: {0} · change applies from the next segment.",
            ["Nie można odczytać katalogu modeli: {0}"] =
                "Cannot read the models directory: {0}",
            ["Otwórz materiał, aby uruchomić transkrypcję."] =
                "Open media to start transcription.",
            ["Brak ścieżki audio"] = "No audio track",
            ["Ten materiał nie zawiera dźwięku, więc nie ma czego transkrybować."] =
                "This media has no audio, so there is nothing to transcribe.",
            ["Materiał nie ma ścieżki audio."] = "The media has no audio track.",
            ["Nasłuchiwanie…"] = "Listening…",
            ["Model: {0} · język: {1}"] = "Model: {0} · language: {1}",
            ["Live Transcription włączona"] = "Live Transcription enabled",
            ["Live Transcription: nie udało się uruchomić."] = "Live Transcription: failed to start.",
            ["Błąd"] = "Error",
            ["Nie udało się uruchomić transkrypcji: {0}"] = "Failed to start transcription: {0}",
            ["Live Transcription: błąd zatrzymywania: {0}"] =
                "Live Transcription: stop error: {0}",
            ["Live Transcription: nie można przywrócić napisów: {0}"] =
                "Live Transcription: cannot restore subtitles: {0}",
            ["Oczekiwanie na materiał"] = "Waiting for media",
            ["Transkrypcja wznowi się po otwarciu materiału."] =
                "Transcription will resume when media is opened.",
            ["materiał"] = "media",
            ["Live Transcription: nie można utworzyć pliku napisów: {0}"] =
                "Live Transcription: cannot create the subtitle file: {0}",
            ["Live Transcription: id ścieżki napisów mpv = {0}"] =
                "Live Transcription: mpv subtitle track id = {0}",
            ["Live Transcription: nie można dodać napisów do mpv: {0}"] =
                "Live Transcription: cannot add subtitles to mpv: {0}",
            ["Nie udało się dodać napisów Live Transcription."] =
                "Failed to add Live Transcription subtitles.",
            ["Nasłuchiwanie mowy…"] = "Listening to speech…",
            ["Zakończono materiał"] = "Media finished",
            ["Błąd transkrypcji"] = "Transcription error",
            ["Transkrypcja została zatrzymana."] = "Transcription was stopped.",
            ["Język: "] = "Language: ",
            [" · pominięte: "] = " · skipped: ",
            ["Opóźnienie napisów: {0} s"] = "Subtitle delay: {0} s",
            [" — analiza nie nadąża"] = " — analysis is falling behind",
            ["Zapisz transkrypcję"] = "Save transcription",
            ["Zapisano transkrypcję: {0}"] = "Transcription saved: {0}",
            ["Nie udało się zapisać transkrypcji."] = "Failed to save the transcription.",
            ["Nie udało się zapisać: {0}"] = "Failed to save: {0}",
            ["Model jest już pobrany."] = "The model is already downloaded.",
            ["Łączenie…"] = "Connecting…",
            ["Nie udało się pobrać modelu whisper."] = "Failed to download the whisper model.",
            ["Nie udało się pobrać modelu: {0}"] = "Failed to download the model: {0}",
            ["Nie można otworzyć folderu transkrypcji: {0}"] =
                "Cannot open the transcription folder: {0}",
            ["Nie można otworzyć folderu modeli: {0}"] = "Cannot open the models folder: {0}",
            ["Brak ffmpeg"] = "No ffmpeg",
            ["Uruchamianie"] = "Starting",

            // ---------------- Ustawienia: opcje ----------------
            ["Automatyczne (bezpieczne)"] = "Automatic (safe)",
            ["Najlepsza zgodność — mpv sam wybierze dekoder."] =
                "Best compatibility — mpv chooses the decoder automatically.",
            ["Automatyczne (agresywne)"] = "Automatic (aggressive)",
            ["Wymusza przyspieszenie sprzętowe, jeśli dostępne."] =
                "Forces hardware acceleration when available.",
            ["Dekodowanie przez Direct3D 11."] = "Decoding via Direct3D 11.",
            ["Starsze dekodowanie sprzętowe DirectX."] = "Legacy DirectX hardware decoding.",
            ["Programowe"] = "Software",
            ["Dekodowanie wyłącznie na CPU."] = "CPU-only decoding.",
            ["Format: #RRGGBB lub #AARRGGBB."] = "Format: #RRGGBB or #AARRGGBB.",
            ["Nieprawidłowy kolor — użyj np. #FFB454."] = "Invalid color — use e.g. #FFB454.",
            ["Bursztyn"] = "Amber",
            ["Pomarańcz"] = "Orange",
            ["Czerwień"] = "Red",
            ["Róż"] = "Pink",
            ["Fiolet"] = "Purple",
            ["Błękit"] = "Blue",
            ["Turkus"] = "Turquoise",
            ["Zieleń"] = "Green",
            ["Limonka"] = "Lime",
            ["Niższy niż normalny (zalecane)"] = "Below normal (recommended)",
            ["Najniższy"] = "Lowest",
            ["Normalny"] = "Normal",
            ["Kolor akcentu jest nieprawidłowy. Użyj formatu #RRGGBB lub #AARRGGBB."] =
                "The accent color is invalid. Use #RRGGBB or #AARRGGBB.",
            ["Wybierz motyw kolorystyczny."] = "Choose a color theme.",
            ["Wybierz rodzinę czcionki interfejsu."] = "Choose an interface font family.",
            ["Nieprawidłowy skrót"] = "Invalid shortcut",
            ["Skrót „{0}” jest nieprawidłowy."] = "Shortcut “{0}” is invalid.",
            ["Konflikt z „{0}”"] = "Conflict with “{0}”",
            ["Skrót {0} jest przypisany do kilku akcji."] =
                "Shortcut {0} is assigned to multiple actions.",
            ["Brak modeli whisper w folderze: {0}"] = "No whisper models in folder: {0}",
            ["{0} · {1} · gotowy"] = "{0} · {1} · ready",
            ["Brak pliku modelu: {0}"] = "Missing model file: {0}",
            ["Model {0} nie jest pobrany ({1})."] = "Model {0} is not downloaded ({1}).",
            ["Domyślny (granat)"] = "Default (navy)",
            ["Chłodny, ciemny motyw z delikatnym granatowym tłem."] =
                "Cool, dark theme with a subtle navy background.",
            ["Głęboka czerń"] = "Deep black",
            ["Idealny do ekranów OLED — tło całkowicie czarne."] =
                "Ideal for OLED screens — a completely black background.",
            ["Grafit"] = "Graphite",
            ["Neutralny grafit bez niebieskiego odcienia."] =
                "Neutral graphite without a blue tint.",
            ["Granat"] = "Navy",
            ["Głęboki granat z wyraźnym kontrastem paneli."] =
                "Deep navy with clear panel contrast.",
            ["Leśny"] = "Forest",
            ["Ciemna zieleń dla spokojniejszego wieczornego odtwarzania."] =
                "Dark green for calmer evening playback.",
            ["Nie znaleziono mpv.exe"] = "mpv.exe not found",
            ["Silnik mpv nie jest dostępny. Umieść mpv.exe w folderze „mpv” obok aplikacji."] =
                "The mpv engine is not available. Place mpv.exe in the “mpv” folder next to the application.",
            ["Silnik mpv jest gotowy."] = "The mpv engine is ready.",
            ["Zainstalowana wersja: {0}."] = "Installed version: {0}.",
            ["Wybierz folder zrzutów ekranu"] = "Choose the screenshots folder",
            ["Wybierz folder modeli whisper"] = "Choose the whisper models folder",
            ["Sprawdzanie aktualizacji…"] = "Checking for updates…",
            ["Masz najnowszą wersję ({0})."] = "You have the latest version ({0}).",
            ["Dostępna jest nowa wersja {0}. Zainstalowana: {1}."] =
                "A new version {0} is available. Installed: {1}.",
            ["Nie udało się sprawdzić aktualizacji: {0}"] = "Failed to check for updates: {0}",
            ["Nie udało się sprawdzić aktualizacji. Sprawdź połączenie z internetem i spróbuj ponownie."] =
                "Failed to check for updates. Check your internet connection and try again.",
            ["Pobieranie aktualizacji… Lumen uruchomi się ponownie po instalacji."] =
                "Downloading the update… Lumen will restart after installation.",
            ["Pobieranie aktualizacji… {0}"] = "Downloading update… {0}",
            ["Uruchamianie instalatora…"] = "Launching the installer…",
            ["Nie udało się zainstalować aktualizacji."] = "Failed to install the update.",
            ["Nie udało się pobrać lub uruchomić aktualizacji. Sprawdź połączenie z internetem i spróbuj ponownie."] =
                "Failed to download or launch the update. Check your internet connection and try again.",
            ["Skrót nie może być pusty"] = "Shortcut cannot be empty",
            ["Ustawienia są nieprawidłowe."] = "The settings are invalid.",
            ["Nie można utworzyć wybranego folderu zrzutów ekranu."] =
                "Cannot create the selected screenshots folder.",

            // ---------------- Okno główne: aktualizacje i błędy ----------------
            ["Dostępna aktualizacja {0}"] = "Update {0} available",
            ["Masz {0}. Kliknij „Zainstaluj” — Lumen uruchomi się ponownie."] =
                "You have {0}. Click “Install” — Lumen will restart.",
            ["Pobieranie aktualizacji {0}…"] = "Downloading update {0}…",
            ["Pobieranie…"] = "Downloading…",
            ["Pobieranie… {0}"] = "Downloading… {0}",
            ["Instalowanie aktualizacji…"] = "Installing update…",
            ["Lumen zostanie zamknięty i uruchomi się ponownie."] = "Lumen will close and restart.",
            ["Spróbuj ponownie"] = "Try again",
            ["Nie udało się pobrać aktualizacji"] = "Failed to download the update",
            ["Sprawdź połączenie z internetem i spróbuj ponownie."] =
                "Check your internet connection and try again.",
            ["Tryb mini playera — Ctrl+M przywraca pełne okno"] =
                "Mini player mode — Ctrl+M restores the full window",
            ["Przywróć"] = "Restore",
            ["Błąd podczas zamykania aplikacji: {0}"] =
                "Error while closing the application: {0}",
            ["Nie udało się sprawdzić aktualizacji przy starcie: {0}"] =
                "Failed to check for updates on startup: {0}",
            ["Nie można uruchomić aplikacji:\n{0}"] = "Cannot start the application:\n{0}",
            ["Wystąpił nieoczekiwany błąd:\n{0}\n\n"] = "An unexpected error occurred:\n{0}\n\n",
            ["Szczegóły zapisano w dzienniku aplikacji."] =
                "Details were written to the application log.",

            // ---------------- Skróty klawiszowe ----------------
            ["Pliki"] = "Files",
            ["Odtwórz / pauza"] = "Play / pause",
            ["Następny plik"] = "Next file",
            ["Poprzedni plik"] = "Previous file",
            ["Przewiń +5 s"] = "Seek +5 s",
            ["Przewiń -5 s"] = "Seek -5 s",
            ["Przewiń +30 s"] = "Seek +30 s",
            ["Przewiń -30 s"] = "Seek -30 s",
            ["Głośniej"] = "Volume up",
            ["Ciszej"] = "Volume down",
            ["Wycisz"] = "Mute",
            ["Szybciej"] = "Speed up",
            ["Wolniej"] = "Speed down",
            ["Prędkość 1×"] = "Speed 1×",
            ["Następna klatka"] = "Next frame",
            ["Poprzednia klatka"] = "Previous frame",
            ["Zrzut ekranu"] = "Screenshot",
            ["Reset zoomu"] = "Reset zoom",
            ["Interfejs"] = "Interface",
            ["Mini player"] = "Mini player",
            ["Zawsze na wierzchu"] = "Always on top",
            ["Pokaż / ukryj panel boczny"] = "Show / hide side panel",
            ["Włącz / wyłącz napisy"] = "Toggle subtitles",
            ["Ustaw punkt A"] = "Set point A",
            ["Ustaw punkt B"] = "Set point B",
            ["Wyczyść pętlę A-B"] = "Clear A-B loop",

            // ---------------- Języki transkrypcji ----------------
            ["Automatyczne wykrywanie"] = "Automatic detection",
            ["automatycznie"] = "automatically",
            ["polski"] = "Polish",
            ["angielski"] = "English",
            ["niemiecki"] = "German",
            ["czeski"] = "Czech",
            ["słowacki"] = "Slovak",
            ["ukraiński"] = "Ukrainian",
            ["rosyjski"] = "Russian",
            ["hiszpański"] = "Spanish",
            ["francuski"] = "French",
            ["włoski"] = "Italian",
            ["portugalski"] = "Portuguese",
            ["niderlandzki"] = "Dutch",
            ["szwedzki"] = "Swedish",
            ["norweski"] = "Norwegian",
            ["duński"] = "Danish",
            ["fiński"] = "Finnish",
            ["węgierski"] = "Hungarian",
            ["rumuński"] = "Romanian",
            ["turecki"] = "Turkish",
            ["grecki"] = "Greek",
            ["hebrajski"] = "Hebrew",
            ["arabski"] = "Arabic",
            ["japoński"] = "Japanese",
            ["koreański"] = "Korean",
            ["chiński"] = "Chinese",
            ["wietnamski"] = "Vietnamese",
            ["tajski"] = "Thai",
            ["indonezyjski"] = "Indonesian",

            // ---------------- Modele i ścieżki ----------------
            ["Tiny (wielojęzyczny)"] = "Tiny (multilingual)",
            ["Base (wielojęzyczny)"] = "Base (multilingual)",
            ["Small (wielojęzyczny)"] = "Small (multilingual)",
            ["Medium (wielojęzyczny)"] = "Medium (multilingual)",
            ["Large v3 (wielojęzyczny)"] = "Large v3 (multilingual)",
            ["Large v3 Turbo (wielojęzyczny)"] = "Large v3 Turbo (multilingual)",
            ["Model nieznany — wskaż plik .bin w folderze modeli."] =
                "Unknown model — point to a .bin file in the models folder.",
            ["nieznany rozmiar"] = "unknown size",
            ["nie pobrano"] = "not downloaded",
            ["Do pobrania: {0}"] = "Download: {0}",
            ["Ścieżka {0}"] = "Track {0}",
            ["{0} kanałów"] = "{0} channels",
            ["nieznany"] = "unknown",
            ["komentarz"] = "commentary",
            ["Inne"] = "Other",
            ["Strumień MPEG-TS"] = "MPEG-TS stream",
            ["|Dźwięk|"] = "|Audio|",
            ["dziś, {0}"] = "today, {0}",
            ["zewnętrzne"] = "external",
            ["wbudowane"] = "embedded",
            ["transkrypcja na żywo"] = "live transcription",
            ["plik zewnętrzny"] = "external file",
            ["plik zewnętrzny · {0}"] = "external file · {0}",
            ["napisy wyłączone"] = "subtitles off",
            ["domyślna"] = "default",

            // ---------------- Aktualizacje: błędy usługi ----------------
            ["Nieprawidłowa wersja: {0}"] = "Invalid version: {0}",
            ["Dostępna aktualizacja {0} (bieżąca {1})."] =
                "Update {0} available (current {1}).",
            ["Wydanie nie zawiera prawidłowej nazwy instalatora."] =
                "The release does not contain a valid installer name.",
            ["Nie można zweryfikować aktualizacji: wydanie nie zawiera sumy SHA-256 dla instalatora."] =
                "Cannot verify the update: the release has no SHA-256 checksum for the installer.",
            ["Pobrany instalator ma nieprawidłową sumę SHA-256. Aktualizacja została przerwana."] =
                "The downloaded installer has an invalid SHA-256 checksum. The update was aborted.",
            ["Pobrano i zweryfikowano aktualizację: {0}"] =
                "Update downloaded and verified: {0}",
            ["Nie udało się pobrać sumy SHA-256: {0}"] =
                "Failed to download the SHA-256 checksum: {0}",
            ["Nie można pobrać sumy SHA-256 aktualizacji. Spróbuj ponownie później."] =
                "Cannot download the update SHA-256 checksum. Try again later.",
            ["Nie znaleziono pobranego instalatora."] = "The downloaded installer was not found.",

            // ---------------- Inne komunikaty usług ----------------
            ["Katalog napisów nie może być pusty."] = "The subtitles directory cannot be empty.",
            ["Ścieżka materiału nie może być pusta."] = "The media path cannot be empty.",
            ["Nie udało się wczytać pliku {0}."] = "Failed to load file {0}.",
            ["Nie udało się zapisać pliku {0}."] = "Failed to save file {0}.",
            ["Nie udało się wczytać ustawień. Używam wartości domyślnych."] =
                "Failed to load settings. Using defaults.",
            ["Nie udało się odczytać biblioteki playlist: {0}"] =
                "Failed to read the playlist library: {0}",
            ["Nie udało się wczytać playlisty '{0}': {1}"] =
                "Failed to load playlist '{0}': {1}",
            ["Nie udało się usunąć playlisty '{0}': {1}"] =
                "Failed to delete playlist '{0}': {1}",
            ["Nie można utworzyć ProgID {0}."] = "Cannot create ProgID {0}.",
            ["Odtwórz w Lumen Player"] = "Play in Lumen Player",
            ["Zaawansowany odtwarzacz multimedialny (mpv + WPF) z transkrypcją mowy."] =
                "Advanced media player (mpv + WPF) with speech transcription.",

            // ---------------- Uzupełnienie: statusy, transkrypcja, miks audio ----------------
            ["Otwieranie…"] = "Opening…",
            ["Pauza"] = "Paused",
            ["Zatrzymano"] = "Stopped",
            ["Silnik mpv: uruchamianie…"] = "mpv engine: starting…",
            ["Nie znaleziono silnika mpv"] = "mpv engine not found",
            ["Restart silnika…"] = "Restarting engine…",
            ["Awaria silnika mpv"] = "mpv engine failure",
            ["Wyciszono"] = "Muted",
            ["nieznany błąd"] = "unknown error",
            ["Plik nie istnieje: {0}"] = "File does not exist: {0}",
            ["Zapisano zrzut: {0}"] = "Screenshot saved: {0}",
            ["A-B: {0} — {1}"] = "A-B: {0} — {1}",
            ["1 aktywna"] = "1 active",
            ["{0} aktywne (miks)"] = "{0} active (mix)",
            ["{0} (komentarz)"] = "{0} (commentary)",
            ["Silnik mpv nie jest gotowy."] = "The mpv engine is not ready.",
            ["Wybrano napisy: {0}"] = "Subtitles selected: {0}",
            ["Dodano napisy: {0}"] = "Subtitles added: {0}",
            ["Zapisz preset equalizera"] = "Save equalizer preset",
            ["Zapisano preset „{0}”"] = "Preset “{0}” saved",
            ["Equalizer zresetowany"] = "Equalizer reset",
            ["Dodaj folder do playlisty"] = "Add folder to playlist",
            ["Historia odtwarzania wyczyszczona"] = "Playback history cleared",
            ["Playlista jest pusta."] = "The playlist is empty.",
            ["czasu mowy"] = "of speech time",
            [" · kolejka: "] = " · queue: ",
            ["Analiza mowy…"] = "Analysing speech…",
            ["Uruchamianie…"] = "Starting…",
            ["Wczytywanie modelu whisper…"] = "Loading whisper model…",
            ["Pobrano model {0}"] = "Model {0} downloaded",
            ["Opóźnienie napisów: {0:0.0} s"] = "Subtitle delay: {0:0.0} s",
            ["Transkrypcja zatrzymana: {0}"] = "Transcription stopped: {0}",
            ["Brak rozpoznanego tekstu do zapisania."] = "No recognised text to save.",
            ["Napisy SRT (*.srt)|*.srt"] = "SRT subtitles (*.srt)|*.srt",
            ["Napisy WebVTT (*.vtt)|*.vtt"] = "WebVTT subtitles (*.vtt)|*.vtt",
            ["Tekst (*.txt)|*.txt"] = "Text (*.txt)|*.txt",
            ["Brak silnika whisper.cpp."] = "whisper.cpp engine is missing.",
            ["Brak ffmpeg do odczytu audio."] = "ffmpeg is missing; cannot read audio.",
            ["Brak modelu whisper — pobierz model w panelu Napisy."] =
                "No whisper model — download a model in the Subtitles panel.",
            ["Nie znaleziono runtime\\whisper\\lumen-whisper.exe. Uruchom scripts/fetch-whisper.ps1."] =
                "runtime\\whisper\\lumen-whisper.exe not found. Run scripts/fetch-whisper.ps1.",
            ["Nie znaleziono ffmpeg.exe (runtime\\ffmpeg lub tools\\ffmpeg.exe)."] =
                "ffmpeg.exe not found (runtime\\ffmpeg or tools\\ffmpeg.exe).",
            ["Domyślnie pokazuj napisy"] = "Show subtitles by default",

            // ---------------- Presety equalizera, skróty, daty ----------------
            ["Rock"] = "Rock",
            ["Klasyczna"] = "Classical",
            ["Basowy"] = "Bass",
            ["Wokal"] = "Vocal",
            ["Filmowy"] = "Cinematic",
            ["Elektroniczna"] = "Electronic",
            ["Cicha noc"] = "Silent night",
            ["Pełny ekran"] = "Fullscreen",
            ["wczoraj, {0}"] = "yesterday, {0}",
            ["Wystąpił nieoczekiwany błąd: {0}\n\nSzczegóły zapisano w dzienniku aplikacji."] =
                "An unexpected error occurred: {0}\n\nDetails were written to the application log."
        };
}
