$ErrorActionPreference = "Stop"
# Builds .runtime\chatterbox: Python 3.11 (via uv), the pinned packages, the Chatterbox checkpoint and the CATT diacritizer.
$voiceDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$migrationRoot = (Resolve-Path (Join-Path $voiceDir "..\..")).Path
$runtime = Join-Path $migrationRoot ".runtime\chatterbox"
$venv = Join-Path $runtime "venv"
$python = Join-Path $venv "Scripts\python.exe"
$models = Join-Path $runtime "models"
New-Item -ItemType Directory -Force $runtime, $models | Out-Null

$uvHome = Join-Path $runtime "uvtool"
$uv = Join-Path $uvHome "Scripts\uv.exe"
if (-not (Test-Path $uv)) {
  py -3 -m venv $uvHome
  & (Join-Path $uvHome "Scripts\python.exe") -m pip install -q uv
}
$env:UV_PYTHON_INSTALL_DIR = Join-Path $runtime "python"
$env:UV_CACHE_DIR = Join-Path $runtime "uv-cache"
$env:UV_LINK_MODE = "copy"
& $uv python install 3.11 --no-bin
if (-not (Test-Path $python)) { & $uv venv --python 3.11 $venv }
& $uv pip install --python $python -r (Join-Path $voiceDir "requirements-chatterbox.txt") `
  --index-strategy unsafe-best-match --extra-index-url https://download.pytorch.org/whl/cu124
if ($LASTEXITCODE -ne 0) { throw "Package install failed." }

$files = "ve.pt", "t3_mtl23ls_v2.safetensors", "s3gen.pt", "grapheme_mtl_merged_expanded_v1.json", "conds.pt", "Cangjie5_TC.json"
foreach ($file in $files) {
  $target = Join-Path $models $file
  if (Test-Path $target) { continue }
  curl.exe -L -C - --retry 20 --retry-all-errors --retry-delay 5 -o "$target.part" "https://huggingface.co/ResembleAI/chatterbox/resolve/main/$file"
  if ($LASTEXITCODE -ne 0) { throw "Download failed: $file" }
  Move-Item "$target.part" $target
}
# Uses the CATT diacritizer weights shipped with the delivery, when present.
$shipped = Join-Path $migrationRoot "..\setup\catt-onnx"
if (Test-Path $shipped) {
  $onnx = Join-Path $venv "Lib\site-packages\catt_tashkeel\onnx_models"
  New-Item -ItemType Directory -Force $onnx | Out-Null
  Copy-Item (Join-Path $shipped "*") $onnx -Recurse -Force
}
# Fetches the CATT diacritizer weights once.
& $python -c "from catt_tashkeel import CATTEncoderDecoder; CATTEncoderDecoder()"
Write-Host "Wusool Chatterbox voice installed in $runtime"
