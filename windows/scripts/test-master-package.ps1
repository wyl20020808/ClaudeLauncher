param([Parameter(Mandatory=$true)][string]$Package,[string]$BaselinePackage,[switch]$IsolationOnly,[switch]$RetainFixtureReport,[switch]$StartupSeries)
$ErrorActionPreference='Stop'
$source=(Resolve-Path -LiteralPath $Package).Path
$scratch=Join-Path ([IO.Path]::GetTempPath()) ('master-package-'+[Guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($scratch) | Out-Null
try {
    $baselineExe=$null
    if ($BaselinePackage) {
        $baselinePath=(Resolve-Path -LiteralPath $BaselinePackage).Path
        if ((Get-FileHash -LiteralPath $baselinePath -Algorithm SHA256).Hash -ine '748ca7388a88e7a0c8b807baf836e77250124401ed89260577770548e6ec8316') {throw 'Unexpected baseline ZIP'}
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $prior=[IO.Compression.ZipFile]::OpenRead($baselinePath)
        try {
            $entry=@($prior.Entries | Where-Object { $_.Name -ceq 'ClaudeNetworkObserver.exe' })
            if($entry.Count -ne 1){throw 'Baseline must contain exactly one previous observer'}
            $baselineDir=[IO.Directory]::CreateDirectory((Join-Path $scratch 'baseline')).FullName
            $baselineExe=Join-Path $baselineDir 'ClaudeNetworkObserver.exe'
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry[0],$baselineExe)
        } finally {$prior.Dispose()}
    }
    $names=@('ClaudeLauncher.exe','ClaudeNetworkObserver.exe')
    if([IO.Directory]::Exists($source)){
        foreach($name in $names){ [IO.File]::Copy((Join-Path $source $name),(Join-Path $scratch $name)) }
    }else{
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $zip=[IO.Compression.ZipFile]::OpenRead($source)
        try {
            foreach($name in $names){
                $entries=@($zip.Entries | Where-Object { $_.Name -ceq $name })
                if($entries.Count -ne 1){ throw "Package must contain exactly one $name" }
                [IO.Compression.ZipFileExtensions]::ExtractToFile($entries[0],(Join-Path $scratch $name))
            }
        } finally {$zip.Dispose()}
    }
    $framework=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
    if(-not [IO.File]::Exists((Join-Path $framework 'csc.exe'))){$framework=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319'}
    $testDir=Join-Path (Split-Path $PSScriptRoot -Parent) 'tests'
    $runner=Join-Path $scratch 'PackageChecks.exe'
    $refs=@('System.dll','System.Core.dll','System.Xaml.dll','System.Management.dll','System.Web.Extensions.dll',(Join-Path $scratch 'ClaudeLauncher.exe'))
    foreach($dll in @('WindowsBase','PresentationCore','PresentationFramework')){$refs+=Join-Path $framework ('WPF\'+$dll+'.dll')}
    $options=@('/nologo','/platform:anycpu',('/out:'+$runner))+@($refs | ForEach-Object {'/reference:'+$_})
    & (Join-Path $framework 'csc.exe') @options (Join-Path $testDir 'PackagedMasterChecks.cs') (Join-Path $testDir 'PackagedReportChecks.cs') (Join-Path $testDir 'ObserverPermissions.cs')
    if($LASTEXITCODE -ne 0){throw 'Package probe compile failed'}
    if($IsolationOnly) {& $runner --verify-isolation}
    else {
        $probeArgs=@()
        if($baselineExe){$probeArgs+=$baselineExe}
        if($RetainFixtureReport){$probeArgs+='--retain-fixture-report'}
        if($StartupSeries){$probeArgs+='--startup-series'}
        if([IO.File]::Exists($source) -and (Get-FileHash -LiteralPath $source).Hash -ieq '7cf14c46c267b23816a6afecfb39b3d9fe2c0cd71db40d8bc5f1648dd7dfe274') {
            $probeArgs+='--previous-report-format'
        } elseif([IO.File]::Exists($source) -and (Get-FileHash -LiteralPath $source).Hash -ieq '8a923ac759f599c59606e379625667ad432db08112645959115d6978ceda3798') {
            $probeArgs+='--previous-startup-format'
        }
        & $runner @probeArgs
    }
    if($LASTEXITCODE -ne 0){throw 'Package verification failed'}
    if($RetainFixtureReport -and !$IsolationOnly) {
        $project=Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
        $out=Join-Path $project 'build/fixture-export.txt'
        if(Test-Path -LiteralPath $out){$out=Join-Path $project ('build/fixture-export-'+[Guid]::NewGuid().ToString('N')+'.txt')}
        [IO.File]::Copy((Join-Path $scratch 'verified-fixture-export.txt'),$out)
        Write-Output "Verified fixture report: $out"
    }
} finally {
    $target=[IO.Path]::GetFullPath($scratch)
    if(([IO.Path]::GetDirectoryName($target)+'\') -ine ([IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd('\')+'\') -or
        [IO.Path]::GetFileName($target) -notmatch '^master-package-[0-9a-f]{32}$'){throw 'Unexpected cleanup target'}
    Remove-Item -LiteralPath $target -Recurse -Force
}
