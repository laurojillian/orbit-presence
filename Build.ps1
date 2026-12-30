[CmdletBinding()]
param([switch]$Test)
$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot 'src\Orbit.csproj'
$out = Join-Path $PSScriptRoot 'artifacts\win-x64'
$exe = Join-Path $out 'OrbitPresence.exe'
$version = ([xml](Get-Content -LiteralPath $project -Raw)).Project.PropertyGroup.Version
# Never leave a signature or checksum from a previous build next to a fresh binary.
foreach ($file in 'OrbitPresence.exe.sig','SHA256SUMS.txt') {
    $previous = Join-Path $out $file
    if (Test-Path -LiteralPath $previous -PathType Leaf) { Remove-Item -LiteralPath $previous }
}
# Keep the release version identical in Git checkouts and source archives.
& dotnet publish $project -c Release -o $out -p:EnableSourceControlManagerQueries=false -p:IncludeSourceRevisionInInformationalVersion=false
if ($LASTEXITCODE) { throw 'Publish failed' }
if ((Get-Item -LiteralPath $exe).VersionInfo.ProductVersion -ne $version) { throw 'Version mismatch' }
foreach ($name in 'LICENSE','docs\notices\DOTNET-LICENSE.TXT','docs\notices\DOTNET-THIRD-PARTY-NOTICES.TXT','src\ThirdPartyNotices.txt') {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot $name) -Destination $out -Force
}
if ($Test) {
    $run = New-Item -ItemType Directory -Path (Join-Path $PSScriptRoot ('artifacts\test-' + [guid]::NewGuid().ToString('N')))
    $report = Join-Path $run.FullName 'orbit-test.txt'
    & $exe --test $report | Out-Null
    if ($LASTEXITCODE -or !(Test-Path -LiteralPath $report)) { throw "Tests failed. Inspect $run locally." }
    $checks = @(Get-Content -LiteralPath $report | Where-Object { $_ -cnotlike 'LIVE db=*' }).Count
    if ($checks -eq 0) { throw 'Empty test report' }
    Write-Output "$checks checks passed. Keep the report private."
}
Write-Output "Orbit Presence $version"
Get-FileHash -LiteralPath $exe -Algorithm SHA256 | Format-List Hash,Path
