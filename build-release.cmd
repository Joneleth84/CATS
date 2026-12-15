@echo off
rem Builds the standalone EXE at .\publish\CATS.exe
setlocal
cd /d "%~dp0"
dotnet build src\Cats\Cats.csproj -c Release -nologo || exit /b 1
if not exist publish mkdir publish
copy /y src\Cats\bin\Release\net462\CATS.exe publish\ >nul
if errorlevel 1 (
  echo ERROR: publish\CATS.exe could not be replaced - is CATS still running?
  exit /b 1
)
echo.
echo DONE: %~dp0publish\CATS.exe
