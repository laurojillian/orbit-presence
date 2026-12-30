#Requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$ProtectedKey
)
# Windows release maintainers only. Input is a user-scoped DPAPI blob containing a PKCS#8 key.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $root 'artifacts\win-x64\OrbitPresence.exe'
$tag = 'v' + (Get-Item -LiteralPath $exe).VersionInfo.ProductVersion
$source = Get-Content -Raw -LiteralPath (Join-Path $root 'src\Updates.cs')
if (!$source.Contains('const string CurrentTag="'+$tag+'"')) { throw 'Unexpected release version' }
$keyPath = (Get-Item -LiteralPath $ProtectedKey).FullName
$hash = (Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash
$message = [Text.Encoding]::ASCII.GetBytes("OrbitPresence" + [char]10 + $tag + [char]10 + $hash + [char]10)
$rsa = [Security.Cryptography.RSA]::Create()
try {
    $secret = [Security.Cryptography.ProtectedData]::Unprotect([IO.File]::ReadAllBytes($keyPath),$null,[Security.Cryptography.DataProtectionScope]::CurrentUser)
    $used = 0
    $rsa.ImportPkcs8PrivateKey($secret,[ref]$used)
    if (!$source.Contains('const string Key="'+[Convert]::ToBase64String($rsa.ExportSubjectPublicKeyInfo())+'"')) { throw 'Unexpected signing key' }
    $signature = $rsa.SignData($message,[Security.Cryptography.HashAlgorithmName]::SHA256,[Security.Cryptography.RSASignaturePadding]::Pss)
    [IO.File]::WriteAllBytes("$exe.sig",$signature)
} finally {
    if ($secret) { [Array]::Clear($secret,0,$secret.Length) }
    $rsa.Dispose()
}
& (Join-Path $PSScriptRoot 'Verify-Release.ps1') -Executable $exe -Tag $tag
$lines = foreach ($path in $exe,"$exe.sig") {
    (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant() + '  ' + [IO.Path]::GetFileName($path)
}
[IO.File]::WriteAllLines((Join-Path (Split-Path -Parent $exe) 'SHA256SUMS.txt'),$lines,[Text.Encoding]::ASCII)
