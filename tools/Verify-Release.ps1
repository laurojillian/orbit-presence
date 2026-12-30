#Requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Executable,
    [Parameter(Mandatory)][string]$Tag
)
$ErrorActionPreference = 'Stop'
if ($Tag -cnotmatch '^v\d+\.\d+\.\d+(-beta\.[1-9]\d*)?$') { throw 'Expected an Orbit release tag' }
$exe = (Get-Item -LiteralPath $Executable).FullName
$source = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '..\src\Updates.cs')
if ($source -cnotmatch 'const string Key="([a-zA-Z0-9+/=]+)"') { throw 'No public key found' }
$key = [Convert]::FromBase64String($Matches[1])
$signature = [IO.File]::ReadAllBytes("$exe.sig")
$hash = (Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash
$message = [Text.Encoding]::ASCII.GetBytes("OrbitPresence" + [char]10 + $Tag + [char]10 + $hash + [char]10)
$rsa = [Security.Cryptography.RSA]::Create()
try {
    $used = 0
    $rsa.ImportSubjectPublicKeyInfo($key,[ref]$used)
    if (!$rsa.VerifyData($message,$signature,[Security.Cryptography.HashAlgorithmName]::SHA256,[Security.Cryptography.RSASignaturePadding]::Pss)) {
        throw 'Invalid release signature'
    }
    Write-Output "Verified $Tag $hash"
} finally {
    $rsa.Dispose()
}
