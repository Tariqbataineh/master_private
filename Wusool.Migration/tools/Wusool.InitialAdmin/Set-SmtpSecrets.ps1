$ErrorActionPreference = 'Stop'
# Run privately in PowerShell. Never use Start-Transcript. No secret appears in argv/history.
$projectPath = Join-Path $PSScriptRoot '..\..\src\Wusool.Web\Wusool.Web.csproj'
$smtpSettings = @{}
foreach ($settingName in @('Host','Port','Username','Password','From','PublicOrigin')) {
    $privateValue = Read-Host "RegistrationEmail:$settingName" -AsSecureString
    $privatePointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($privateValue)
    try { $smtpSettings["RegistrationEmail:$settingName"] = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($privatePointer) }
    finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($privatePointer); $privateValue.Dispose() }
}
try {
    $smtpPort = 0
    if (-not [int]::TryParse($smtpSettings['RegistrationEmail:Port'], [ref]$smtpPort) -or $smtpPort -lt 1 -or $smtpPort -gt 65535 -or $smtpPort -eq 465) { throw 'Use the provider authenticated STARTTLS port (not implicit TLS/465).' }
    $smtpOrigin = $null
    if (-not [Uri]::TryCreate($smtpSettings['RegistrationEmail:PublicOrigin'], [UriKind]::Absolute, [ref]$smtpOrigin) -or $smtpOrigin.Scheme -ne 'https' -or $smtpOrigin.AbsolutePath -ne '/' -or $smtpOrigin.Query -or $smtpOrigin.Fragment -or $smtpOrigin.UserInfo) { throw 'PublicOrigin must be an HTTPS origin with no path, query, credentials or fragment.' }
    foreach ($smtpEntry in $smtpSettings.Values) { if ([string]::IsNullOrWhiteSpace($smtpEntry)) { throw 'All six settings are required; no placeholders are saved.' } }
    $smtpSettings | ConvertTo-Json -Compress | & dotnet user-secrets set --project $projectPath
    if ($LASTEXITCODE -ne 0) { throw 'User Secrets update failed.' }
    Write-Host 'Settings saved locally. No email sent. Run the initializer check next.'
} finally { $smtpSettings.Clear(); Remove-Variable privatePointer,privateValue -ErrorAction SilentlyContinue }
