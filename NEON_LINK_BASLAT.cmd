@echo off
setlocal
rem Konsol yerine baslaticinin durum penceresini ac.
set "NEON_PYTHON=%LOCALAPPDATA%\Programs\Python\Python312\pythonw.exe"
if not exist "%NEON_PYTHON%" (
    echo Python 3.12 bulunamadi. Python kurulumunu kontrol edin.
    pause
    exit /b 1
)
start "" "%NEON_PYTHON%" "%~dp0tools\project_launcher.py"
