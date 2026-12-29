param([switch]$Test, [switch]$Render, [switch]$Stage)
$ErrorActionPreference = "Stop"
Set-Location -LiteralPath $PSScriptRoot
$framework = Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework csc.exe
$target = Join-Path $PSScriptRoot '坤坤鼠标.exe'
if ($Stage) {
    New-Item -ItemType Directory -Path build -Force | Out-Null
    $target = Join-Path $PSScriptRoot 'build\坤坤鼠标.exe'
}
if ($Render) {
    New-Item -ItemType Directory -Path build -Force | Out-Null
    & $compiler /nologo /utf8output /codepage:65001 /langversion:5 /r:System.Xaml.dll "/r:$framework\WPF\WindowsBase.dll" "/r:$framework\WPF\PresentationCore.dll" /out:build\Render.exe tools\Render.cs
    if ($LASTEXITCODE -ne 0) { throw 'Renderer compilation failed.' }
    & '.\build\Render.exe'
    if ($LASTEXITCODE -ne 0) { throw 'Frame rendering failed.' }
}
$flags = @('/nologo','/utf8output','/codepage:65001','/optimize+','/langversion:5','/warnaserror',
  '/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.Xaml.dll',
  "/r:$framework\WPF\WindowsBase.dll","/r:$framework\WPF\PresentationCore.dll",
  "/r:$framework\WPF\PresentationFramework.dll", '/win32manifest:src\app.manifest',
  '/win32icon:assets\dunk.ico', '/resource:assets\cluck.wav,cluck.wav',
  '/resource:assets\chick.png,chick.png', '/resource:assets\ball.png,ball.png',
  '/resource:assets\run.png,run.png', '/resource:assets\ask.wav,ask.wav',
  '/resource:assets\reverse.wav,reverse.wav', '/resource:assets\wow.wav,wow.wav',
  '/resource:src\Main.xaml,Main.xaml')
if (Test-Path -LiteralPath 'assets/song.wav') { $flags += '/resource:assets\song.wav,song.wav' }
function Invoke-Compiler([string[]]$Options, [switch]$Simulated) {
    $sources = Get-ChildItem -LiteralPath src -Filter *.cs | Where-Object { !$Simulated -or $_.Name -ne 'Native.cs' } | ForEach-Object { $_.FullName }
    & $compiler @flags @Options @sources
    if ($LASTEXITCODE -ne 0) { throw 'Compilation failed.' }
}
Invoke-Compiler @('/target:winexe',"/out:$target")
if ($Test) {
    New-Item -ItemType Directory -Path build -Force | Out-Null
    foreach ($testName in @('CustomArtTest','OverlayTest','PanelTest','FlowTest')) {
        Invoke-Compiler @('/target:exe',"/out:build\$testName.exe","/main:$testName","tests\$testName.cs") -Simulated:($testName -eq 'FlowTest')
        & ".\build\$testName.exe"
        if ($LASTEXITCODE -ne 0) { throw "$testName failed." }
    }
}
Get-Item -LiteralPath $target | Select-Object FullName,Length
