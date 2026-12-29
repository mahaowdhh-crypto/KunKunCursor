param(
    [string]$Exe = (Join-Path $PSScriptRoot '..\坤坤鼠标.exe'),
    [string]$Baseline
)
$ErrorActionPreference = 'Stop'
$assets = Join-Path $PSScriptRoot '..\assets'
$changed = @('ask.wav', 'reverse.wav', 'wow.wav')

function Get-EmbeddedHashes([string]$Path) {
    $bytes = [IO.File]::ReadAllBytes((Get-Item -LiteralPath $Path).FullName)
    $assembly = [Reflection.Assembly]::Load($bytes)
    $hashes = @{}
    foreach ($name in $assembly.GetManifestResourceNames()) {
        $stream = $assembly.GetManifestResourceStream($name)
        try { $hashes[$name] = (Get-FileHash -InputStream $stream -Algorithm SHA256).Hash }
        finally { $stream.Dispose() }
    }
    return $hashes
}

$actual = Get-EmbeddedHashes $Exe
foreach ($name in ($changed + 'cluck.wav')) {
    $asset = Get-FileHash -LiteralPath (Join-Path $assets $name) -Algorithm SHA256
    if ($actual[$name] -ne $asset.Hash) { throw "Missing or stale resource $name" }
}
if ($actual['cluck.wav'] -ne '5CD8EC3B2A3D639C43F268C62BD89C2B3A86FEA88E438971E58AD05D4543B0EC') {
    throw 'Original cluck.wav changed'
}
if ($Baseline) {
    $old = Get-EmbeddedHashes $Baseline
    if (Compare-Object @($old.Keys) @($actual.Keys) -CaseSensitive) { throw 'Resource list changed' }
    foreach ($name in $old.Keys) {
        if (($actual[$name] -ne $old[$name]) -ne ($changed -contains $name)) {
            throw "Unexpected resource comparison for $name"
        }
    }
    Write-Output 'Only ask.wav, reverse.wav and wow.wav changed.'
}
Write-Output 'All four embedded sounds match the assets. Original cluck.wav verified.'
