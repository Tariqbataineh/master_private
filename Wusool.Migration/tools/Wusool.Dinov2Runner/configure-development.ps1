param([string]$ModelDirectory='C:\WusoolAI\models\dinov2-large',[ValidateSet('auto','cpu','cuda')][string]$Device='auto')
$ErrorActionPreference='Stop'
$repositoryRoot=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..'))
$pythonExecutable=Join-Path $repositoryRoot '.runtime\dinov2\Scripts\python.exe'
if(-not (Test-Path -LiteralPath $pythonExecutable)){throw 'Install the documented isolated pinned Python environment first.'}
& $pythonExecutable (Join-Path $PSScriptRoot 'prepare.py') --model-directory $ModelDirectory --python $pythonExecutable --device $Device
if($LASTEXITCODE -ne 0){throw 'Artifact validation failed; configuration remains unchanged.'}
$artifactPins=Get-Content -LiteralPath (Join-Path $repositoryRoot 'compatibility\dinov2\development-pins.json') -Raw | ConvertFrom-Json
$webProject=Join-Path $repositoryRoot 'src\Wusool.Web'
foreach($property in $artifactPins.PSObject.Properties){dotnet user-secrets set ('Localization:Dinov2:'+$property.Name) $property.Value --project $webProject;if($LASTEXITCODE -ne 0){throw 'Failed to configure an artifact pin; do not start until all pins are correct.'}}
dotnet user-secrets set 'Localization:Provider' 'Dinov2' --project $webProject
if($LASTEXITCODE -ne 0){throw 'Failed to enable the development provider.'}
Write-Output 'DINOv2 development provider configured; no production settings, Identity, database or model files changed.'
