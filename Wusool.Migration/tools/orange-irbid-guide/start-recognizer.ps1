# Starts the standalone guide and photo API without contacting a package registry.
# Use -Phones with a certificate trusted by the phone to open the live camera over Wi-Fi.
param([switch]$Phones, [string]$Certificate, [string]$PrivateKey)

$cliArguments = @()
$scheme = 'http'
if ([bool]$Certificate -ne [bool]$PrivateKey) {
  throw 'Provide both -Certificate and -PrivateKey.'
}
if ($Certificate) {
  $cliArguments += @('--certificate', (Resolve-Path -LiteralPath $Certificate).Path,
                      '--private-key', (Resolve-Path -LiteralPath $PrivateKey).Path)
  $scheme = 'https'
}
if ($Phones) {
  $cliArguments += @('--host', '0.0.0.0')
  $ip = (Get-NetIPAddress -AddressFamily IPv4 | Where-Object { $_.IPAddress -like '192.168.*' -or $_.IPAddress -like '10.*' -or $_.IPAddress -like '172.1[6-9].*' -or $_.IPAddress -like '172.2?.*' -or $_.IPAddress -like '172.3[01].*' } | Select-Object -First 1).IPAddress
  if ($ip) {
    if ($Certificate) { Write-Host "Live camera: $($scheme)://$($ip):8780/" }
    Write-Host "Photo guide: $($scheme)://$($ip):8780/photo"
    Write-Host "Accuracy: $($scheme)://$($ip):8780/accuracy"
  }
} else {
  Write-Host "Live camera: $($scheme)://localhost:8780/"
}

Push-Location $PSScriptRoot
try {
  python server.py @cliArguments
} finally {
  Pop-Location
}
