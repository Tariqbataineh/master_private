"""Private newline-JSON IPC worker. Never binds a network socket or loads uploaded code/models."""
import os
os.environ.update(HF_HUB_OFFLINE="1",TRANSFORMERS_OFFLINE="1",HF_HUB_DISABLE_TELEMETRY="1",TOKENIZERS_PARALLELISM="false",CUBLAS_WORKSPACE_CONFIG=":4096:8")
import argparse,base64,hashlib,io,json,math,pathlib,sys,time,warnings
PROTOCOL="wusool-dinov2-ipc-v1"
MAX_IMAGE=8*1024*1024
MAX_LINE=12*1024*1024

def digest(path):
    h=hashlib.sha256()
    with open(path,"rb") as f:
        for b in iter(lambda:f.read(8*1024*1024),b""): h.update(b)
    return h.hexdigest().upper()

def safe_path(value):
    p=pathlib.Path(value)
    if not p.is_absolute() or not p.exists(): raise ValueError("Missing absolute artifact path")
    for part in [p,*p.parents]:
        if part.is_symlink() or getattr(part.stat(),"st_file_attributes",0)&0x400: raise ValueError("Artifact links are forbidden")
    return p

def emit(value):
    sys.stdout.write(json.dumps(value,separators=(",",":"),allow_nan=False)+"\n");sys.stdout.flush()

def main():
    started=time.perf_counter()
    parser=argparse.ArgumentParser();parser.add_argument("--manifest",required=True);parser.add_argument("--device",choices=["auto","cpu","cuda"],default="auto");args=parser.parse_args()
    manifest_path=safe_path(args.manifest)
    manifest=json.loads(manifest_path.read_text(encoding="utf-8-sig"))
    if manifest["protocol"]!=PROTOCOL or manifest["kind"]!="pretrained" or manifest["architecture"]!="facebook/dinov2-large": raise ValueError("Unreviewed model protocol/architecture")
    root=safe_path(manifest["modelDirectory"])
    actual={}
    for name in ["config.json","preprocessor_config.json","model.safetensors"]:
        path=safe_path(root/name);actual[name]=digest(path)
        if actual[name]!=manifest["files"][name].upper(): raise ValueError("Pinned artifact hash mismatch")
    if digest(__file__)!=manifest["runnerSha256"].upper(): raise ValueError("Runner hash mismatch")
    config=json.loads((root/"config.json").read_text());processor_config=json.loads((root/"preprocessor_config.json").read_text())
    if (config.get("model_type"),config.get("hidden_size"),config.get("num_hidden_layers"),config.get("patch_size"))!=("dinov2",1024,24,14): raise ValueError("Not DINOv2 Large")
    expected={"do_center_crop":True,"do_convert_rgb":True,"do_normalize":True,"do_rescale":True,"do_resize":True,"crop_size":{"height":224,"width":224},"size":{"shortest_edge":256},"resample":3,"image_mean":[.485,.456,.406],"image_std":[.229,.224,.225]}
    if any(processor_config.get(k)!=v for k,v in expected.items()) or abs(processor_config["rescale_factor"]-1/255)>1e-12: raise ValueError("Unexpected official preprocessing")
    import torch,transformers,PIL,safetensors,numpy
    from PIL import Image,ImageOps
    from transformers import AutoImageProcessor,Dinov2Model
    packages={"torch":torch.__version__,"transformers":transformers.__version__,"pillow":PIL.__version__,"safetensors":safetensors.__version__,"numpy":numpy.__version__}
    if packages!=manifest["packages"]: raise ValueError("Runtime package versions differ from reviewed manifest")
    torch.set_num_threads(min(8,os.cpu_count() or 1));torch.set_num_interop_threads(1);torch.manual_seed(0);torch.use_deterministic_algorithms(True);torch.backends.cudnn.benchmark=False;torch.backends.cudnn.allow_tf32=False;torch.backends.cuda.matmul.allow_tf32=False
    Image.MAX_IMAGE_PIXELS=24_000_000;warnings.simplefilter("error",Image.DecompressionBombWarning)
    device="cpu";fallback=None
    if args.device!="cpu":
        if torch.cuda.is_available():
            free,total=torch.cuda.mem_get_info()
            if free>=2500*1024*1024: device="cuda"
            elif args.device=="cuda":raise ValueError("Insufficient free VRAM; Ollama remains untouched")
            else:fallback="Insufficient free VRAM for reviewed FP32 model budget"
        elif args.device=="cuda":raise ValueError("CUDA unavailable")
        else:fallback="CUDA unavailable"
    processor=AutoImageProcessor.from_pretrained(str(root),local_files_only=True,trust_remote_code=False,use_fast=False)
    load_started=time.perf_counter()
    model,loading=Dinov2Model.from_pretrained(str(root),local_files_only=True,trust_remote_code=False,use_safetensors=True,attn_implementation="eager",output_loading_info=True)
    if any(loading.get(k) for k in ["missing_keys","unexpected_keys","mismatched_keys","error_msgs"]): raise ValueError("Incomplete or mismatched official weight load")
    model.eval()
    try:
        model.to(device=device,dtype=torch.float32)
        with torch.inference_mode():
            probe=model(pixel_values=torch.zeros(1,3,224,224,device=device)).last_hidden_state[:,0,:]
            if probe.shape!=(1,1024) or not torch.isfinite(probe).all():raise ValueError("Initialization health check failed")
        if device=="cuda":torch.cuda.synchronize()
    except RuntimeError:
        if args.device!="auto" or device!="cuda":raise
        device="cpu";fallback="CUDA initialization health check failed; using explicit FP32 CPU fingerprint";model.to("cpu");torch.cuda.empty_cache()
        with torch.inference_mode():
            probe=model(pixel_values=torch.zeros(1,3,224,224)).last_hidden_state[:,0,:]
            if not torch.isfinite(probe).all():raise ValueError("CPU initialization health check failed")
    identity={"protocol":PROTOCOL,"manifestSha256":digest(manifest_path),"files":actual,"packages":packages,"feature":"last_hidden_state.CLS.L2.float32","preprocessing":manifest["preprocessing"],"device":device,"cuda":torch.version.cuda if device=="cuda" else None,"gpu":torch.cuda.get_device_name(0) if device=="cuda" else None,"dtype":"float32"}
    fingerprint=hashlib.sha256(json.dumps(identity,sort_keys=True,separators=(",",":")).encode()).hexdigest().upper()
    emit({"type":"ready","protocol":PROTOCOL,"fingerprint":fingerprint,"dimensions":1024,"device":device,"fallbackReason":fallback,"modelLoadMilliseconds":(time.perf_counter()-load_started)*1000,"initializationMilliseconds":(time.perf_counter()-started)*1000,"identity":identity,"parameterCount":sum(p.numel() for p in model.parameters())})
    while True:
        line=sys.stdin.readline(MAX_LINE+1)
        if not line:break
        if len(line)>MAX_LINE or not line.endswith("\n"):raise ValueError("IPC request size limit")
        request_id=None
        try:
            request=json.loads(line);request_id=request.get("id")
            if set(request)!={"id","protocol","fingerprint","contentType","image"} or request["protocol"]!=PROTOCOL or request["fingerprint"]!=fingerprint or not isinstance(request_id,str) or len(request_id)>64:raise ValueError("Invalid private inference envelope")
            raw=base64.b64decode(request["image"],validate=True)
            if not 0<len(raw)<=MAX_IMAGE:raise ValueError("Image byte limit")
            expected_format={"image/jpeg":"JPEG","image/png":"PNG","image/webp":"WEBP"}.get(request["contentType"])
            if expected_format is None:raise ValueError("Unsupported MIME")
            tick=time.perf_counter()
            with Image.open(io.BytesIO(raw)) as image:
                if image.format!=expected_format or image.width>8192 or image.height>8192 or image.width*image.height>24_000_000 or getattr(image,"n_frames",1)!=1:raise ValueError("Image format/dimension/frame limit")
                image.verify()
            with Image.open(io.BytesIO(raw)) as original:
                image=ImageOps.exif_transpose(original).convert("RGB")
                inputs=processor(images=image,return_tensors="pt")
            if tuple(inputs["pixel_values"].shape)!=(1,3,224,224):raise ValueError("Unexpected preprocessed dimensions")
            inputs={k:v.to(device) for k,v in inputs.items()}
            with torch.inference_mode():
                vector=model(**inputs).last_hidden_state[:,0,:].float()
                norm=torch.linalg.vector_norm(vector,dim=1,keepdim=True)
                if not torch.isfinite(vector).all() or not torch.isfinite(norm).all() or (norm<=0).any():raise ValueError("Nonfinite/zero DINOv2 output")
                values=(vector/norm).cpu().numpy()[0].tolist()
            if device=="cuda":torch.cuda.synchronize()
            if len(values)!=1024 or any(not math.isfinite(v) for v in values):raise ValueError("Invalid actual embedding")
            # DINOv2 is not OCR/object detection: do not fabricate signs, kinds or calibrated quality labels.
            emit({"type":"embedding","id":request_id,"fingerprint":fingerprint,"vector":values,"signs":[],"kinds":[],"conditions":[],"inferenceMilliseconds":(time.perf_counter()-tick)*1000,"dimensions":1024,"device":device})
        except Exception as error:
            emit({"type":"error","id":request_id,"code":"INVALID_IMAGE_OR_INFERENCE","errorType":type(error).__name__})
if __name__=="__main__":
    try:main()
    except Exception as error:
        emit({"type":"fatal","code":"DINO_INITIALIZATION_FAILED","errorType":type(error).__name__});sys.exit(1)
