"""Actual local model checks; never creates SQL records or training data."""
import argparse,base64,json,pathlib,statistics,subprocess,time,zipfile,sys
ROOT=pathlib.Path(__file__).resolve().parents[2]
def main():
 p=argparse.ArgumentParser();p.add_argument('--device',default='auto');a=p.parse_args();pins=json.loads((ROOT/'compatibility/dinov2/development-pins.json').read_text());archive=pathlib.Path.home()/'Desktop/Wusool_Original_Vision_Media.zip'
 with zipfile.ZipFile(archive) as z: images=[z.read('images/orange_home.jpg'),z.read('images/path_room.jpg')]
 command=[pins['PythonExecutable'],'-I','-u',pins['RunnerPath'],'--manifest',pins['ManifestPath'],'--device',a.device]
 process=subprocess.Popen(command,stdin=subprocess.PIPE,stdout=subprocess.PIPE,stderr=subprocess.PIPE,text=True,encoding='utf-8')
 try:
  started=time.perf_counter();ready=json.loads(process.stdout.readline());print(json.dumps(ready),flush=True)
  if ready.get('type')!='ready': raise RuntimeError('Actual initialization failed')
  def infer(raw,number):
   tick=time.perf_counter();process.stdin.write(json.dumps({'id':str(number),'protocol':'wusool-dinov2-ipc-v1','fingerprint':ready['fingerprint'],'contentType':'image/jpeg','image':base64.b64encode(raw).decode()})+'\n');process.stdin.flush();reply=json.loads(process.stdout.readline());return reply,(time.perf_counter()-tick)*1000
  first,first_ms=infer(images[0],0);assert first['type']=='embedding';vectors=[];times=[];model_times=[]
  for i in range(8):
   reply,ms=infer(images[0],i+1);assert reply['type']=='embedding';vectors.append(reply['vector']);times.append(ms);model_times.append(reply['inferenceMilliseconds'])
  other,other_ms=infer(images[1],99);assert other['type']=='embedding'
  max_difference=max(abs(x-y) for v in vectors for x,y in zip(first['vector'],v));cosine=sum(x*y for x,y in zip(first['vector'],other['vector']));assert len(first['vector'])==1024 and max_difference<1e-6 and cosine<.9999
  invalid,_=infer(b'not an image',100);assert invalid['type']=='error'
  def quantile(data,q):return sorted(data)[__import__('math').ceil(q*len(data))-1]
  result={'handshake':ready,'firstRoundTripMilliseconds':first_ms,'warmSamples':len(times),'warmRoundTripP50Milliseconds':quantile(times,.5),'warmRoundTripP95Milliseconds':quantile(times,.95),'warmRunnerP50Milliseconds':quantile(model_times,.5),'warmRunnerP95Milliseconds':quantile(model_times,.95),'maximumRepeatedComponentDifference':max_difference,'differentImagesCosine':cosine,'differentImageMilliseconds':other_ms,'invalidImageRejected':True,'embeddingDimensions':len(first['vector']),'buildingAccuracyMeasured':False,'sqlOperations':0}
  (ROOT/f'compatibility/dinov2/real-runner-{a.device}.json').write_text(json.dumps(result,indent=2));print(json.dumps(result,indent=2),flush=True)
 finally:
  process.stdin.close()
  try:process.wait(timeout=5)
  except subprocess.TimeoutExpired:process.kill();process.wait()
  error=process.stderr.read()
  if process.returncode:print('Runner diagnostic: '+error[:4000],file=sys.stderr)
if __name__=='__main__':main()
