# Prepares this delivery on a Windows machine: Python environments, local settings and (if missing) the database.
# Needs internet on first run. Run from this folder:  powershell -ExecutionPolicy Bypass -File .\Setup.ps1
param(
  [string]$SqlServer = "lpc:.",
  [string]$Database = "Wusool_Dev"
)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$app = Join-Path $root "Wusool.Migration"
$runtime = Join-Path $app ".runtime"
$setup = Join-Path $root "setup"

function Assert-Ok([string]$What) { if ($LASTEXITCODE -ne 0) { throw "$What failed (exit $LASTEXITCODE)." } }

foreach ($tool in "dotnet", "py", "nvidia-smi", "ffmpeg") {
  if (-not (Get-Command $tool -ErrorAction SilentlyContinue)) { throw "Missing prerequisite on PATH: $tool (see README-AR.md)." }
}
& py -3.13 -c "pass"; Assert-Ok "Python 3.13"

function New-Venv([string]$Path, [string]$Requirements, [string]$TorchIndex) {
  $python = Join-Path $Path "Scripts\python.exe"
  if (-not (Test-Path $python)) { & py -3.13 -m venv $Path; Assert-Ok "venv $Path" }
  $pipArgs = @("-m", "pip", "install", "-r", (Join-Path $setup "requirements\$Requirements"))
  if ($TorchIndex) { $pipArgs += @("--extra-index-url", "https://download.pytorch.org/whl/$TorchIndex") }
  & $python @pipArgs; Assert-Ok "packages from $Requirements"
  return
}

Write-Host "== 1/6 Voice (Chatterbox)"
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $app "tools\wusool-voice\Install-Chatterbox.ps1"); Assert-Ok "Chatterbox"

Write-Host "== 2/6 Assistant (speech recognition + language model)"
$stt = Join-Path $runtime "wusool-stt"
New-Venv $stt "stt.txt" ""
$llama = Get-ChildItem (Join-Path $setup "wheels\llama_cpp_python-*.whl") | Select-Object -First 1
& (Join-Path $stt "Scripts\python.exe") -m pip install --no-deps $llama.FullName; Assert-Ok "llama-cpp-python (CUDA)"

Write-Host "== 3/6 Image models"
$dino = Join-Path $runtime "dinov2"
New-Venv $dino "dino.txt" "cu118"
New-Venv (Join-Path $root "accessibility-detector\.venv") "vision.txt" "cu128"

Write-Host "== 4/6 Indoor guide"
$guide = Join-Path $runtime "guide"
New-Venv $guide "guide.txt" ""

Write-Host "== 5/6 Local settings"
$utf8 = New-Object System.Text.UTF8Encoding($false)
$manifest = Join-Path $app "compatibility\dinov2\runtime-manifest.json"
$runner = Join-Path $app "tools\Wusool.Dinov2Runner\runner.py"
$model = Join-Path $runtime "dinov2-large"
$dinoPython = Join-Path $dino "Scripts\python.exe"
$text = [IO.File]::ReadAllText($manifest)
$escaped = $model.Replace("\", "\\")
$text = [regex]::Replace($text, '("modelDirectory"\s*:\s*")[^"]*(")', { param($m) $m.Groups[1].Value + $escaped + $m.Groups[2].Value })
[IO.File]::WriteAllText($manifest, $text, $utf8)
function Get-Sha([string]$Path) { (Get-FileHash $Path -Algorithm SHA256).Hash }
$pins = [ordered]@{
  PythonExecutable = $dinoPython; PythonSha256 = Get-Sha $dinoPython
  RunnerPath = $runner; RunnerSha256 = Get-Sha $runner
  ManifestPath = $manifest; ManifestSha256 = Get-Sha $manifest
  Device = "auto"
}
[IO.File]::WriteAllText((Join-Path $app "compatibility\dinov2\development-pins.json"), ($pins | ConvertTo-Json), $utf8)
[IO.File]::WriteAllText((Join-Path $app "tools\orange-irbid-guide\config.json"),
  ([ordered]@{ dino_python = $dinoPython; dino_model = $model } | ConvertTo-Json), $utf8)

$connection = "Server=$SqlServer;Database=$Database;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Application Name=Wusool.Web"
$values = [ordered]@{
  "ConnectionStrings__Wusool" = $connection
  "Localization__Provider" = "Dinov2"
  "Vision__FFmpegPath" = (Get-Command ffmpeg).Source
  "OrangeGuide__Python" = (Join-Path $guide "Scripts\python.exe")
}
foreach ($key in $pins.Keys) { $values["Localization__Dinov2__$key"] = $pins[$key] }
$lines = $values.Keys | ForEach-Object { "`$env:$_ = '" + ([string]$values[$_]).Replace("'", "''") + "'" }
[IO.File]::WriteAllLines((Join-Path $root "local-settings.ps1"), [string[]]$lines, (New-Object System.Text.UTF8Encoding($true)))

Write-Host "== 6/6 Database and HTTPS certificate"
$sql = New-Object System.Data.SqlClient.SqlConnection("Server=$SqlServer;Database=master;Integrated Security=True;TrustServerCertificate=True")
$sql.Open()
$query = $sql.CreateCommand()
$query.CommandText = "SELECT COUNT(*) FROM sys.databases WHERE name=@name"
[void]$query.Parameters.AddWithValue("@name", $Database)
$exists = [int]$query.ExecuteScalar() -gt 0
$sql.Close()
Push-Location $app
try {
  & dotnet build Wusool.slnx; Assert-Ok "build"
} finally { Pop-Location }
if ($exists) {
  Write-Host "Database $Database already exists: left untouched."
} else {
  # The database ships as a backup: the migrations only run against the original database, not an empty one.
  $backup = Join-Path $setup "db\Wusool_Dev.bak"
  $sql = New-Object System.Data.SqlClient.SqlConnection("Server=$SqlServer;Database=master;Integrated Security=True;TrustServerCertificate=True")
  $sql.Open()
  function Get-Scalar([string]$Text) { $c = $sql.CreateCommand(); $c.CommandText = $Text; [string]$c.ExecuteScalar() }
  $account = Get-Scalar "SELECT TOP 1 service_account FROM sys.dm_server_services WHERE servicename LIKE 'SQL Server (%'"
  if ($account) { & icacls (Join-Path $setup "db") /grant "${account}:(OI)(CI)RX" | Out-Null }
  $data = Get-Scalar "SELECT SERVERPROPERTY('InstanceDefaultDataPath')"
  $restore = $sql.CreateCommand()
  $restore.CommandTimeout = 600
  $restore.CommandText = "RESTORE DATABASE [$Database] FROM DISK=N'$($backup.Replace("'","''"))' WITH CHECKSUM, MOVE N'Wusool_Dev' TO N'$data$Database.mdf', MOVE N'Wusool_Dev_log' TO N'$data${Database}_log.ldf'"
  [void]$restore.ExecuteNonQuery()
  $sql.Close()
}
& dotnet dev-certs https --trust
Write-Host "Done. Start the site with .\Start-Wusool.ps1"
