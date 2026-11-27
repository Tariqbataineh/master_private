#Requires -Version 7.4
param(
    [Parameter(Mandatory)][string]$InputPath,
    [Parameter(Mandatory)][string]$KeyFile,
    [Parameter(Mandatory)][string]$OutputPath
)
$ErrorActionPreference = 'Stop'
if (Test-Path -LiteralPath $OutputPath) { throw 'The output file already exists.' }
$sealed = [IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $InputPath).Path)
$magic = [Text.Encoding]::ASCII.GetBytes('WUSOOLBAK1')
if ($sealed.Length -le 38 -or [Text.Encoding]::ASCII.GetString($sealed, 0, 10) -cne 'WUSOOLBAK1') {
    throw 'Unexpected backup format.'
}
$key = [Convert]::FromBase64String([IO.File]::ReadAllText((Resolve-Path -LiteralPath $KeyFile).Path).Trim())
$nonce = [byte[]]($sealed[10..21])
$tag = [byte[]]($sealed[22..37])
$ciphertext = [byte[]]::new($sealed.Length - 38)
[Array]::Copy($sealed, 38, $ciphertext, 0, $ciphertext.Length)
$plain = [byte[]]::new($ciphertext.Length)
$aes = [Security.Cryptography.AesGcm]::new($key, 16)
try {
    $aes.Decrypt($nonce, $ciphertext, $tag, $plain, $magic)
    $stream = [IO.File]::Open($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputPath), [IO.FileMode]::CreateNew)
    try { $stream.Write($plain, 0, $plain.Length) } finally { $stream.Dispose() }
} finally {
    $aes.Dispose()
    [Array]::Clear($key)
    [Array]::Clear($plain)
}
