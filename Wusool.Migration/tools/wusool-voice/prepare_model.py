"""Download the OmniVoice checkpoint during first-time local setup."""
from huggingface_hub import snapshot_download

snapshot_download(repo_id="k2-fsa/OmniVoice")
print("OmniVoice checkpoint is ready in the local Hugging Face cache.")
