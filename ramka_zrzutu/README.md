# Ramka zrzutu

Przezroczysta ramka na ekranie, zawsze na wierzchu. Zrzut obejmuje tylko wnętrze ramki (bez paska i obramowania): zapisuje PNG do folderu `zrzuty` i kopiuje obraz do schowka, więc od razu wklejasz go Ctrl+V (np. do Rzutni postaci).

Na komputerze: `C:\claude\ramka_zrzutu`. Bez instalacji: PowerShell kompiluje `ramka.cs` wbudowanym kompilatorem .NET przy starcie (1–3 s).

## Uruchomienie
- `ramka.bat`: start ramki (pozycja i rozmiar zapamiętują się przy zamknięciu).
- `samotest.bat`: sprawdzenie, czy wszystko działa (wynik w `samotest_wynik.txt`).

## Obsługa
- **Pasek u góry:** przeciągnij, żeby przesunąć. Krawędzie i rogi zmieniają rozmiar. Wnętrze jest przezroczyste i przepuszcza kliknięcia do aplikacji pod spodem.
- **Zrzut:** przycisk na pasku albo `Ctrl+Shift+F9` (działa globalnie, także przy ukrytej ramce).
- **Wskaż okno:** ramka chodzi za oknem pod kursorem (jak w Screenpresso), klik zatwierdza, Esc anuluje. Z wciśniętym Shift łapie element okna (np. sam obszar strony w przeglądarce, bez kart i paska adresu).
- `Ctrl+Shift+F10`: od razu dopasuj do okna pod kursorem; `Ctrl+Shift+F11`: do elementu pod kursorem; `Ctrl+Shift+F12`: pokaż/ukryj ramkę.
- Gdy ramka jest aktywna: strzałki przesuwają o 1 px (z Ctrl o 10), Shift+strzałki zmieniają rozmiar, Enter/spacja robi zrzut.
- Na pasku: wymiary obszaru w pikselach, Folder (otwiera zrzuty), ? (pomoc), × (zamknij).

## Ustawienia (`ramka.ini`, tworzy się przy pierwszym starcie)
Folder zrzutów, prefiks nazwy pliku i skróty. Ctrl+Alt+litera odpada, bo w polskim układzie to AltGr (ą, ę, ż…).

## Pliki
- `ramka.cs`: cały program (C#, WinForms).
- `ramka.ps1`: kompiluje i uruchamia; `-Test` robi samotest.
- `ramka.bat`, `samotest.bat`: skróty do uruchamiania.
