$ErrorActionPreference = "Stop"

$Root = Split-Path -Parent $MyInvocation.MyCommand.Path
$FxDir = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$Csc = Join-Path $FxDir "csc.exe"
$WpfDir = Join-Path $FxDir "WPF"
$OutDir = Join-Path $Root "dist"
$OutExe = Join-Path $OutDir "DeskMemoWallpaper.exe"

if (!(Test-Path $OutDir)) {
    New-Item -ItemType Directory -Path $OutDir | Out-Null
}

$Sources = Get-ChildItem -Path (Join-Path $Root "src") -Filter "*.cs" | ForEach-Object { $_.FullName }

$IconPath = Join-Path $Root "assets\app.ico"
$ManifestPath = Join-Path $Root "src\app.manifest"
$Ref1 = Join-Path $WpfDir "PresentationFramework.dll"
$Ref2 = Join-Path $WpfDir "PresentationCore.dll"
$Ref3 = Join-Path $WpfDir "WindowsBase.dll"
$Ref4 = Join-Path $FxDir "System.Xaml.dll"
$Ref5 = Join-Path $FxDir "System.Windows.Forms.dll"
$Ref6 = Join-Path $FxDir "System.Drawing.dll"
$Ref7 = Join-Path $FxDir "System.Web.Extensions.dll"

$ArgsList = @(
    "/nologo",
    "/target:winexe",
    "/optimize+",
    "/platform:anycpu",
    "/utf8output",
    "/out:$OutExe",
    "/win32icon:$IconPath",
    "/win32manifest:$ManifestPath",
    "/reference:$Ref1",
    "/reference:$Ref2",
    "/reference:$Ref3",
    "/reference:$Ref4",
    "/reference:$Ref5",
    "/reference:$Ref6",
    "/reference:$Ref7"
) + $Sources

Write-Host "Building DeskMemoWallpaper.exe..."
& $Csc @ArgsList
if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE"
}

$OutConfig = Join-Path $OutDir "DeskMemoWallpaper.exe.config"
$ConfigXml = @'
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <startup>
    <supportedRuntime version="v4.0" sku=".NETFramework,Version=v4.8" />
  </startup>
  <runtime>
    <AppContextSwitchOverrides value="Switch.System.Windows.DoNotScaleForDpiChanges=false" />
  </runtime>
</configuration>
'@
Set-Content -Path $OutConfig -Value $ConfigXml -Encoding UTF8

Write-Host "Build succeeded: $OutExe"

$SetupSrc = Join-Path $Root "installer\Setup.cs"
if (Test-Path $SetupSrc) {
    $SetupExe = Join-Path $OutDir "DeskMemoWallpaper-Setup.exe"
    $SetupArgs = @(
        "/nologo",
        "/target:winexe",
        "/optimize+",
        "/platform:anycpu",
        "/utf8output",
        "/out:$SetupExe",
        "/win32icon:$IconPath",
        "/win32manifest:$ManifestPath",
        "/reference:$Ref1",
        "/reference:$Ref2",
        "/reference:$Ref3",
        "/reference:$Ref4",
        "/reference:$Ref5",
        "/reference:$Ref6",
        "/resource:$OutExe,DeskMemoWallpaper.exe",
        "/resource:$OutConfig,DeskMemoWallpaper.exe.config",
        $SetupSrc
    )
    Write-Host "Building DeskMemoWallpaper-Setup.exe..."
    & $Csc @SetupArgs
    if ($LASTEXITCODE -ne 0) {
        throw "Setup compilation failed with exit code $LASTEXITCODE"
    }
    Write-Host "Setup build succeeded: $SetupExe"
}
