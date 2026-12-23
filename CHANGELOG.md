# Historia zmian

Numeracja wydań: **ROK.UPDATE.FIX** (np. `26.4.0` = rok 2026, czwarta aktualizacja, bez poprawek).
Wcześniejsze wydania używały schematu `1.x.y`.

## 26.4.1

- Poprawione **przewijanie na pasku postępu** — naciśnięcie w dowolnym miejscu
  osi czasu od razu przewija materiał i przechwytuje wskaźnik, więc można od
  razu przeciągać i swobodnie szukać pozycji bez puszczania przycisku. Działa
  podczas odtwarzania, na pauzie i po zakończeniu materiału.
- Poprawiony **dźwięk przy ponownym odtworzeniu na maksymalnych ustawieniach**
  — equalizer, miks ścieżek i limitator trafiają teraz do jednego grafu
  `lavfi-complex`, a `af` pozostaje puste. Kończy to podwójne nakładanie filtrów
  po zakończeniu i ponownym wczytaniu pliku (EQ +12 dB, ścieżka 200%, głośność
  130%), które powodowało przesterowanie.
- **Limitator dopasowany do głośności** — powyżej 100% sufit jest obniżany
  proporcjonalnie do wzmocnienia mpv (przy 130% ok. 0,4324), a nowy graf jest
  ustawiany przed podniesieniem głośności. Nawet bez EQ wysoka głośność jest
  zabezpieczona przed twardym clippingiem.
- Poprawione **strzałki na listach rozwijanych** — gdy fokus ma lista wyboru
  (np. preset equalizera albo prędkość odtwarzania), klawisze strzałek zmieniają
  wybór na liście, zamiast zmieniać główną głośność lub przewijać materiał.
- Zaktualizowana wersja aplikacji.

## 26.4.0

- **Przełączanie języka interfejsu**: polski i angielski, wybierane z menu
  globusa na pasku tytułu albo z karty **Język interfejsu** w Ustawieniach.
- **Język systemowy (eksperymentalny)**: polski system → polski, pozostałe → angielski.
- Zmiana języka działa **bez restartu** — interfejs i komunikaty odświeżają się na żywo.
- Przetłumaczono panele, Ustawienia, odtwarzacz, napisy, transkrypcję, motywy,
  presety equalizera, skróty i komunikaty o aktualizacjach.
- **Instalator w ciemnym stylu Lumen Player** — dopasowuje motyw i akcent do
  ustawień aplikacji, ma ciemny pasek tytułu i zaokrąglone karty.
- **Dwujęzyczny instalator (PL/EN)** z przełącznikiem w nagłówku i automatycznym
  wyborem języka aplikacji lub systemu.
- Dodano **angielską wersję README** (`README.en.md`).

## 26.3.1

- Poprawione polskie znaki w opisie aktualizacji pobieranym z GitHuba.
- Nowy, dyskretny baner **Dostępna aktualizacja** w oknie głównym z przyciskiem
  instalacji i postępem pobierania — zamiast komunikatu na środku ekranu.
- Ustawienia otwierane z powiadomienia o aktualizacji od razu ją sprawdzają.
- Czytelniejszy opis zmian bez surowego Markdownu i komunikaty w procesie
  aktualizacji bez systemowych okien.
- Poprawki niezawodności pobierania i uruchamiania instalatora aktualizacji.

## 26.3.0

- Automatyczne sprawdzanie aktualizacji przy każdym uruchomieniu.
- Nowa karta **Aktualizacje** w Ustawieniach → O aplikacji: ręczne sprawdzanie,
  pobieranie z weryfikacją SHA-256 i instalacja nowej wersji.
- Możliwość wyłączenia automatycznego sprawdzania aktualizacji.
- Po instalacji aktualizacji Lumen Player uruchamia się ponownie i zachowuje
  ustawienia oraz historię odtwarzania.

## 26.2.2

- Model i język transkrypcji są wspólnym ustawieniem dla Live Transcription
  i napisów przygotowywanych przed odtwarzaniem.
- W panelu bocznym i w Ustawieniach wydzielono kartę **Model i język**;
  wydajność, Live Transcription i napisy przed odtwarzaniem mają osobne karty.
- Po świeżej instalacji napisy, automatyczne wczytywanie napisów
  i przygotowywanie napisów przed odtwarzaniem są domyślnie wyłączone.
  Zapisane ustawienia użytkownika nie są nadpisywane.
- Ikony mają własny styl (pogrubienie/kursywa), niezależny od czcionki tekstu.

## 26.2.1

- Wizualny wybór koloru akcentu (HSV) z podglądem na żywo.
- Przygotowywanie napisów z całego materiału przed odtwarzaniem, z możliwością
  anulowania i pamięcią gotowych napisów.
- Wybór czcionki interfejsu: rodzina, rozmiar, pogrubienie i kursywa.
- Etykiety A/B nad linią czasu i pasek przygotowania napisów.

## 26.2.0

- Motywy kolorystyczne, kolor akcentu, zaokrąglenia i podgląd wyglądu.
- Znaczniki pętli A-B na linii czasu.
- Napisy dla wybranej ścieżki audio.

## 26.1.6

- Skróty literowe (A/B/C, V, M itd.) i klik-to-seek na linii czasu.
- Otwieranie wielu plików jednocześnie.
- Dalsze poprawki napisów Live Transcription.

## 26.1.5

- Działający przycisk zrzutu ekranu (wcześniej tylko skrót F12).
- Wskaźnik CPU/RAM pokazuje łączne zużycie Lumen Playera, mpv i transkrypcji.

## 26.1.4

- „Odtwórz” po końcu materiału wznawia odtwarzanie, także po restarcie
  i z historii.
- Przewijanie po końcu materiału startuje od wybranego punktu.
- Poprawiona ikona zamykania Ustawień.

## 26.1.3

- Nowa numeracja wydań: `ROK.UPDATE.FIX`.
- Odtwarzanie od początku po zakończeniu materiału.
- Poprawki przewijania, historii i etykiety instalatora.

## 1.1.2

- Kursor w polu wyszukiwania playlisty nie nachodzi na podpowiedź.

## 1.1.1

- Poprawka zamykania instalatora.
- Przycisk czyszczenia pętli A-B.

## 1.1.0

- Live Transcription z whisper.cpp.

## 1.0.0

- Pierwsze wydanie: odtwarzacz, playlisty i biblioteka.
