from pathlib import Path
import hashlib,shutil,subprocess,sys
files=list(map(Path,['payload/nult-core-v2.gguf','payload/nult-vision-f16.gguf','Nult-Inner.exe']))
def digest(p):
 with p.open('rb') as f:return hashlib.file_digest(f,'sha256').hexdigest()
hashes=list(map(digest,files))
if hashes[:2]!=['9789bbc02e77bf3b9cfe7b54a6b212a1e8904ffc77df61243353a05fcb203167','3aedbce332390ff9c4bac496d76490d8c27e4c86b57bed9039d584853a7bfa78']:
 raise ValueError('SHA-256 mismatch: model or projector')
Path('Bundle.cs').write_text('static class Bundle {public static readonly long[] Sizes={'+','.join(str(p.stat().st_size)+'L' for p in files)+'};public static readonly string[] Hashes={"'+'","'.join(hashes)+'"};}')
if sys.platform=='win32':
 subprocess.run([sys.argv[1],'/codepage:65001','/platform:x64','/target:winexe','/win32icon:nult.ico','/out:Stub.exe','/r:System.Windows.Forms.dll','/r:System.Drawing.dll','Offline.cs','Bundle.cs'],check=True)
else:subprocess.run(['bash','mcc','-win32icon:nult.ico','-out:Stub.exe','Offline.cs','Bundle.cs'],check=True)
out=Path('Nult-Core-2.0-Offline.exe')
with out.open('wb') as f:
 for p in [Path('Stub.exe')]+files:
  with p.open('rb') as src:shutil.copyfileobj(src,f,2**20)
with out.open('rb') as f:
 f.seek(Path('Stub.exe').stat().st_size)
 for p,h in zip(files,hashes):
  sha=hashlib.sha256();left=p.stat().st_size
  while left:
   b=f.read(min(left,2**20))
   if not b:raise EOFError(str(p))
   sha.update(b);left-=len(b)
  if sha.hexdigest()!=h:raise ValueError('SHA-256 mismatch: '+str(p))
 if f.read(1):raise ValueError('Unexpected trailing data')
print(out.stat().st_size,digest(out))
