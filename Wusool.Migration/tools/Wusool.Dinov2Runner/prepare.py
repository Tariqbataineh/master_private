"""Prepare local artifact pins only; never downloads models, trains or touches SQL."""
import argparse,hashlib,json,pathlib,subprocess
ROOT=pathlib.Path(__file__).resolve().parents[2]
EXPECTED={'config.json':'12df51c069a2dc1305e34ba71ef58bc2407ea553b75f4722a1715c1bce3bbed0','preprocessor_config.json':'14e780d86fa1861f8751f868d7f45425b5feb55c38ca26f152ca5097ab30f828','model.safetensors':'399fba97a95f22c36834418bc69373364a99af3a1153da1c0fb31db567c92e23'}
def sha(path):
 h=hashlib.sha256()
 with path.open('rb') as stream:
  for chunk in iter(lambda:stream.read(8*1024*1024),b''):h.update(chunk)
 return h.hexdigest().upper()
def main():
 p=argparse.ArgumentParser();p.add_argument('--model-directory',default='C:/WusoolAI/models/dinov2-large');p.add_argument('--python',default=str(ROOT/'.runtime/dinov2/Scripts/python.exe'));p.add_argument('--device',choices=['auto','cpu','cuda'],default='auto');a=p.parse_args();model=pathlib.Path(a.model_directory).resolve(strict=True);python=pathlib.Path(a.python).resolve(strict=True);runner=ROOT/'tools/Wusool.Dinov2Runner/runner.py';files={n:sha(model/n) for n in EXPECTED}
 if any(files[n]!=EXPECTED[n].upper() for n in EXPECTED):raise ValueError('Downloaded files differ from reviewed official facebook/dinov2-large revision; do not silently repin unknown weights')
 packages=json.loads(subprocess.check_output([str(python),'-I','-c','import torch,transformers,PIL,safetensors,numpy,json;print(json.dumps(dict(torch=torch.__version__,transformers=transformers.__version__,pillow=PIL.__version__,safetensors=safetensors.__version__,numpy=numpy.__version__)))'],text=True))
 expected_packages={'torch':'2.7.1+cu118','transformers':'4.51.3','pillow':'11.2.1','safetensors':'0.5.3','numpy':'2.2.6'}
 if packages!=expected_packages:raise ValueError('Runtime versions differ from tested dependency lock')
 manifest={'protocol':'wusool-dinov2-ipc-v1','kind':'pretrained','architecture':'facebook/dinov2-large','officialRevision':'47b73eefe95e8d44ec3623f8890bd894b6ea2d6c','modelDirectory':str(model),'runnerSha256':sha(runner),'files':files,'packages':packages,'preprocessing':'EXIF-transpose/RGB; official BitImageProcessor slow/PIL bicubic shortest-edge 256; center-crop 224; rescale 1/255; mean 0.485,0.456,0.406; std 0.229,0.224,0.225; final normalized CLS; L2; FP32/eager; TF32 disabled','trainingSessions':[],'trainingMediaHashes':[]}
 output=ROOT/'compatibility/dinov2';output.mkdir(exist_ok=True);path=output/'runtime-manifest.json';path.write_text(json.dumps(manifest,indent=2)+'\n',encoding='utf-8');pins={'PythonExecutable':str(python),'PythonSha256':sha(python),'RunnerPath':str(runner),'RunnerSha256':sha(runner),'ManifestPath':str(path),'ManifestSha256':sha(path),'Device':a.device};(output/'development-pins.json').write_text(json.dumps(pins,indent=2)+'\n',encoding='utf-8');print('Verified official local files; generated model/preprocessing/runner pins. No configuration or SQL modified.')
if __name__=='__main__':main()
