$ErrorActionPreference = "Stop"

[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$Repo = "DanielTsai0610/DeskMemoWallpaper"
$BaseUrl = "https://github.com/$Repo/releases/latest/download"
$InstallDir = Join-Path $env:LOCALAPPDATA "Programs\DeskMemoWallpaper"
$ExePath = Join-Path $InstallDir "DeskMemoWallpaper.exe"
$ConfigPath = Join-Path $InstallDir "DeskMemoWallpaper.exe.config"

Write-Host "Installing DeskMemoWallpaper to $InstallDir ..." -ForegroundColor Cyan

Get-Process DeskMemoWallpaper -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 300

if (!(Test-Path $InstallDir)) {
    New-Item -ItemType Directory -Path $InstallDir -Force | Out-Null
}

Invoke-WebRequest -Uri "$BaseUrl/DeskMemoWallpaper.exe" -OutFile $ExePath -UseBasicParsing
Invoke-WebRequest -Uri "$BaseUrl/DeskMemoWallpaper.exe.config" -OutFile $ConfigPath -UseBasicParsing

$UninstallKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\DeskMemoWallpaper"
New-Item -Path $UninstallKey -Force | Out-Null
Set-ItemProperty -Path $UninstallKey -Name "DisplayName" -Value "DeskMemoWallpaper"
Set-ItemProperty -Path $UninstallKey -Name "DisplayVersion" -Value "1.0.0"
Set-ItemProperty -Path $UninstallKey -Name "Publisher" -Value "DanielTsai0610"
Set-ItemProperty -Path $UninstallKey -Name "DisplayIcon" -Value "$ExePath,0"
Set-ItemProperty -Path $UninstallKey -Name "InstallLocation" -Value $InstallDir
Set-ItemProperty -Path $UninstallKey -Name "UninstallString" -Value "`"$ExePath`" --uninstall"
Set-ItemProperty -Path $UninstallKey -Name "NoModify" -Value 1 -Type DWord
Set-ItemProperty -Path $UninstallKey -Name "NoRepair" -Value 1 -Type DWord

$RunKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run"
if (Test-Path $RunKey) {
    Set-ItemProperty -Path $RunKey -Name "DeskMemoWallpaper" -Value "`"$ExePath`""
}

$pShort = Start-Process -FilePath $ExePath -ArgumentList "--install-shortcuts" -Wait -PassThru
if ($pShort.ExitCode -eq 0) {
    Write-Host "Desktop and Start Menu shortcuts created." -ForegroundColor Green
}

Start-Process explorer.exe -ArgumentList "`"$ExePath`""
Write-Host "DeskMemoWallpaper installed and launched! Press Ctrl+Alt+D anytime to restore it to the desktop." -ForegroundColor Green
