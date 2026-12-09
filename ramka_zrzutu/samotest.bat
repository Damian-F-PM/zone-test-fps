@echo off
rem Samotest: otwiera okno wzoru, dopasowuje ramke, robi zrzut i sprawdza piksele oraz schowek.
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File "%~dp0ramka.ps1" -Test
echo.
echo Kod wyjscia: %ERRORLEVEL% (0 = OK). Raport: samotest_wynik.txt
pause
