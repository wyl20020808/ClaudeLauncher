$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
[xml]$manifest = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'LauncherSources.props'))
$seen = @{}
foreach ($item in $manifest.Project.ItemGroup.Compile) {
    $name = $item.Include
    if ($name -notmatch '^src\\[\w.-]+\.cs$' -or $seen.ContainsKey($name)) {
        throw "Invalid or duplicate launcher source: $name"
    }
    $seen[$name] = $true
    $path = Join-Path $root $name
    if (-not [IO.File]::Exists($path)) { throw "Missing launcher source: $name" }
    $path
}
if (-not $seen.Count) { throw 'Empty launcher source list' }
