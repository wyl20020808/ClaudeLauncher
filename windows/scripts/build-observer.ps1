param([Parameter(Mandatory=$true)][string]$OutputDirectory, [switch]$Test)
$ErrorActionPreference = 'Stop'
$bin = [IO.Directory]::CreateDirectory([IO.Path]::GetFullPath($OutputDirectory)).FullName
$module = Join-Path (Split-Path (Split-Path $PSScriptRoot -Parent) -Parent) 'observer'
Push-Location -LiteralPath $module
try {
    $env:GOTOOLCHAIN = 'local'
    $env:GOWORK = 'off'
    $env:CGO_ENABLED = '0'
    $env:GOOS = 'windows'
    if ($Test) {
        & go test ./...
        if ($LASTEXITCODE -ne 0) { throw 'Read-only observer tests failed.' }
    }
    $binary = Join-Path $bin 'ClaudeNetworkObserver.exe'
    # A console-subsystem process can require a console host during Windows loader initialization.
    # The observer has two explicit protocol pipes and is born with child process creation disabled.
    & go build -trimpath -ldflags '-s -w -H=windowsgui' -o $binary .
    if ($LASTEXITCODE -ne 0) { throw 'Read-only observer build failed.' }
    $sha = [Security.Cryptography.SHA256]::Create()
    $stream = [IO.File]::OpenRead($binary)
    try { $hash = [BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-', '') }
    finally { $stream.Dispose(); $sha.Dispose() }
    [IO.File]::WriteAllText((Join-Path $bin 'observer.sha256'), $hash)
} finally { Pop-Location }
