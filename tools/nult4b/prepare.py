import hashlib, shutil, urllib.request, zipfile
from pathlib import Path
root=Path(__file__).resolve().parent
engine=root/'engine'
engine.mkdir(exist_ok=True)
data=root/'upload'
data.mkdir(exist_ok=True)
for p in (root.parents[1]/'upload').glob('*.jsonl'):
 shutil.copyfile(p,data/p.name)
from train import dataset
print(len(dataset()[0]))
url='https://github.com/ggml-org/llama.cpp/releases/download/b6500/llama-b6500-bin-win-vulkan-x64.zip'
archive=root/'runtime.zip'
urllib.request.urlretrieve(url,archive)
if hashlib.sha256(archive.read_bytes()).hexdigest()!='d485ce9cdda9967d2b27a054bb7e16b57a56a332a4b54b2f02964b95ee591548':
 raise ValueError('Runtime checksum mismatch')
with zipfile.ZipFile(archive) as z:
 for item in z.namelist():
  p=Path(item)
  if p.suffix.lower()=='.dll' or p.name.startswith('LICENSE'):
   (engine/p.name).write_bytes(z.read(item))
for name in ['llama.dll','ggml.dll','ggml-base.dll']:
 if not (engine/name).is_file():raise FileNotFoundError(name)
