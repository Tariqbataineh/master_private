# Private DINOv2 Large runner

ASP.NET Core owns one persistent stdin/stdout worker; no HTTP server, shell execution, uploaded models/scripts, SQL store or automatic route publication.

## Local development setup
Use an isolated Python 3.13 environment (tested Windows x64):

```powershell
python -m venv .runtime/dinov2
.runtime/dinov2/Scripts/python.exe -m pip install torch==2.7.1+cu118 --index-url https://download.pytorch.org/whl/cu118
.runtime/dinov2/Scripts/python.exe -m pip install transformers==4.51.3 safetensors==0.5.3 pillow==11.2.1 numpy==2.2.6
powershell -NoProfile -File tools/Wusool.Dinov2Runner/configure-development.ps1
```

requirements.lock.txt records the tested full environment. No model download in setup: official files must already exist in C:/WusoolAI/models/dinov2-large. prepare.py verifies known official SHA-256 files before producing pins. Helpers never write weights or SQL. Device auto uses CUDA only when available with a conservative free-VRAM budget and successful actual health check; CPU otherwise. Provider changes produce different fingerprints. Existing calibration cannot silently carry across execution providers.

The first real encoder request initializes (~11 seconds backend here); subsequent requests reuse the loaded model (~115 ms median here). Startup capped at 120 seconds, warm operation 15 seconds, one active request, no backlog. Failed/ambiguous responses do not produce embeddings. Model/runtime pins are Development user secrets; configure Production separately with a dedicated reviewed runtime identity/paths, never arbitrary upload paths. Do not globally install dependencies or change drivers to copy these instructions.

## Verify

```powershell
.runtime/dinov2/Scripts/python.exe tools/Wusool.Dinov2Runner/verify.py --device auto
.runtime/dinov2/Scripts/python.exe tools/Wusool.Dinov2Runner/verify.py --device cpu
dotnet test tests/Wusool.IntegrationTests -c Release --filter FullyQualifiedName~Dinov2RealIntegrationTests
```

Actual provider integration tests require the local manifest/pins/model and the owner's existing Wusool_Original_Vision_Media.zip on Desktop, or WUSOOL_VISION_REFERENCE_ARCHIVE. They use no real SQL accounts/records. The real backend test also verifies actual Ollama semantic inference co-resident with DINOv2. No mock model or training results.

DINOv2 is not OCR/detection. The runner intentionally returns empty signs/kinds/conditions. Never copy gallery labels into query observations or reinterpret cosine similarity as confidence. Collect and independently verify real building data and semantic corroboration before calibration/publication. No automatic AI navigation is enabled here.
