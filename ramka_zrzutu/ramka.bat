@echo off
rem Uruchamia ramke zrzutu (bez okna konsoli).
start "" powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -WindowStyle Hidden -File "%~dp0ramka.ps1"
