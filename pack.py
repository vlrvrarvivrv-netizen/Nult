from pathlib import Path
import hashlib,shutil,subprocess,sys
files=list(map(Path,['payload/nult-core-v2.gguf','payload/nult-vision-f16.gguf','Nult-Inner.exe']))
def digest(p):
 with p.open('rb') as f:return hashlib.file_digest(f,'sha256').hexdigest()
compact='--compact' in sys.argv
if compact:files=[Path('payload/nult-core-IQ3_XS.gguf'),files[-1]]
hashes=list(map(digest,files))
if compact and hashes[0]!='07e7d4e3cccc53cd4d407e0fa836162e35f4f234727097f75ea28664304b621e':
 raise ValueError('SHA-256 mismatch: compact model')
if not compact and hashes[:2]!=['9789bbc02e77bf3b9cfe7b54a6b212a1e8904ffc77df61243353a05fcb203167','3aedbce332390ff9c4bac496d76490d8c27e4c86b57bed9039d584853a7bfa78']:
 raise ValueError('SHA-256 mismatch: model or projector')
Path('Bundle.cs').write_text('static class Bundle {public static readonly long[] Sizes={'+','.join(str(p.stat().st_size)+'L' for p in files)+'};public static readonly string[] Hashes={"'+'","'.join(hashes)+'"};}')
if sys.platform=='win32':
 subprocess.run([sys.argv[1],'/codepage:65001','/platform:x64','/target:winexe','/win32icon:nult.ico','/out:Stub.exe','/r:System.Windows.Forms.dll','/r:System.Drawing.dll','Offline.cs','Bundle.cs'],check=True)
else:subprocess.run(['bash','mcc','-win32icon:nult.ico','-out:Stub.exe','Offline.cs','Bundle.cs'],check=True)
out=Path('Nult-2.1-Setup.exe' if compact else 'Nult-2.1-Full.exe')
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
if compact and out.stat().st_size>=2**31:raise ValueError('GitHub asset size exceeded: '+str(out.stat().st_size))
sha=digest(out)
out.with_suffix('.sha256').write_text(sha+'  '+out.name+'\n',encoding='ascii')
print(out.stat().st_size,sha)
