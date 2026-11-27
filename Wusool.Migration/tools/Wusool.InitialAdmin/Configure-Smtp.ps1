$ErrorActionPreference = 'Stop'
if ([Console]::IsInputRedirected -or [Console]::IsOutputRedirected -or [Console]::IsErrorRedirected) {
    throw 'Run in your private local terminal; redirected credential input/output is not allowed.'
}
$taskWebProject = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../../src/Wusool.Web/Wusool.Web.csproj'))
$smtpHostValue = Read-Host 'Real SMTP hostname'
$smtpPortValue = Read-Host 'STARTTLS port (usually 587; not implicit TLS 465)'
$smtpUsernameValue = Read-Host 'SMTP username'
$smtpFromValue = Read-Host 'Authorized sender email'
$smtpPortNumber = 0
$mailbox = $null
try {
    $mailbox = New-Object System.Net.Mail.MailAddress -ArgumentList $smtpFromValue
} catch {
    $mailbox = $null
}
if ([string]::IsNullOrWhiteSpace($smtpHostValue) -or $smtpHostValue -match '\s' -or
    ![int]::TryParse($smtpPortValue, [ref]$smtpPortNumber) -or $smtpPortNumber -lt 1 -or $smtpPortNumber -gt 65535 -or $smtpPortNumber -eq 465 -or
    [string]::IsNullOrWhiteSpace($smtpUsernameValue) -or $null -eq $mailbox -or $mailbox.Address -ne $smtpFromValue) {
    throw 'Invalid SMTP configuration. No settings saved.'
}
$smtpPasswordValue = Read-Host 'Provider SMTP/app password (hidden)' -AsSecureString
if ($smtpPasswordValue.Length -eq 0) { throw 'Password is required. No settings saved.' }
$taskPasswordPointer = [IntPtr]::Zero
$taskSettings = $null
$taskJson = $null
try {
    $taskPasswordPointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($smtpPasswordValue)
    $taskSettings = @{
        'RegistrationEmail:Host' = $smtpHostValue
        'RegistrationEmail:Port' = $smtpPortNumber.ToString()
        'RegistrationEmail:Username' = $smtpUsernameValue
        'RegistrationEmail:Password' = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($taskPasswordPointer)
        'RegistrationEmail:From' = $smtpFromValue
        'RegistrationEmail:PublicOrigin' = 'https://localhost:7268'
    }
    # JSON goes through stdin, never command-line arguments, shell history or logs.
    $taskJson = $taskSettings | ConvertTo-Json -Compress
    $taskJson | & dotnet user-secrets set --project $taskWebProject | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'User Secrets update failed.' }
    Write-Host 'SMTP settings saved privately. No email sent and no authentication policy activated.'
} finally {
    if ($taskPasswordPointer -ne [IntPtr]::Zero) { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($taskPasswordPointer) }
    if ($taskSettings) { $taskSettings.Clear() }
    $taskJson = $null
    $smtpPasswordValue.Dispose()
}
