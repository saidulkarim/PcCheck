@echo off
REM Builds a single-file pcheck.exe (no .NET needed on the target PC)
dotnet publish src\PcCheck.Cli -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -o publish
echo.
echo Done. Copy publish\pcheck.exe to a USB drive.
pause
