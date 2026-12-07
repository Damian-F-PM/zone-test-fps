@echo off
rem Przeciagnij ZIP z rzutami (z tarkovbot.eu) na ten plik: powstanie <nazwa>_rzutnia.blend obok
rem i od razu otworzy sie w Blenderze. Blender nie musi byc w PATH: szukam go sam.
rem Inna sciezka Blendera: wpisz pelna sciezke do blender.exe w pliku blender_sciezka.txt obok.
setlocal
set "TU=%~dp0"
if "%~1"=="" (
  echo Przeciagnij plik ZIP z rzutami na zrob_rzutnie.bat.
  pause
  exit /b 1
)
set "BLENDER="
if exist "%TU%blender_sciezka.txt" set /p BLENDER=<"%TU%blender_sciezka.txt"
if not defined BLENDER for /f "usebackq delims=" %%B in (`powershell -NoProfile -ExecutionPolicy Bypass -File "%TU%znajdz_blender.ps1"`) do set "BLENDER=%%B"
if not defined BLENDER (
  echo Nie znalazlem Blendera. Wpisz pelna sciezke do blender.exe w pliku:
  echo   %TU%blender_sciezka.txt
  pause
  exit /b 1
)
echo Blender: %BLENDER%
"%BLENDER%" -b --factory-startup --python-exit-code 1 -P "%TU%zrob_rzutnie.py" -- "%~1" --otworz
if errorlevel 1 (
  echo Cos poszlo nie tak, szczegoly wyzej.
  pause
  exit /b 1
)
endlocal
