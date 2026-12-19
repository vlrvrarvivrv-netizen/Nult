import os,sys,math,mmap,struct,shutil,hashlib
from pathlib import Path
def check(ok):
 if not ok:raise ValueError('Несовместимый или повреждённый GGUF')
def parse(m):
 m.seek(0)
 def read(fmt):return struct.unpack('<'+fmt,m.read(struct.calcsize('<'+fmt)))
 def string():return m.read(read('Q')[0]).decode()
 def val(t):
  if t==8:return string()
  if t==9:
   k,n=read('IQ');check(n<10000000)
   for _ in range(n):val(k)
   return
  return read('BbhhIif??IQqd'.replace('Bbhh','BbHh')[t])[0]
 magic,v,n,k=read('4sIQQ');check(magic==b'GGUF' and v==3 and n<5000 and k<10000)
 meta={};pos={}
 for _ in range(k):
  key=string();t=read('I')[0];pos[key]=(m.tell(),t);meta[key]=val(t)
 header=bytearray(m[:m.tell()]);a=meta.get('general.alignment',32);check(a==32)
 ts={}
 for _ in range(n):
  name=string();d=read('I')[0];check(1<=d<=4)
  dims=read('Q'*d);typ,off=read('IQ')
  check(name not in ts and off%32==0)
  block,size={0:(1,4),1:(1,2),2:(32,18),8:(32,34),12:(256,144),13:(256,176),14:(256,210),30:(1,2)}[typ]
  check(dims[0]%block==0)
  ts[name]=(dims,typ,off,math.prod(dims)//block*size)
 start=(m.tell()+31)//32*32
 end=0
 for dims,t,o,l in sorted(ts.values(),key=lambda x:x[2]):
  check(o>=end and start+o+l<=len(m));end=o+l
 return header,meta,pos,ts,start
def count(ts):return sum(math.prod(x[0]) for x in ts.values())
def expand(src,dst):
 tmp=dst.with_suffix('.gguf.part')
 if dst.exists() or tmp.exists():raise FileExistsError('Результат или .part уже существует. Выбери другую папку.')
 with src.open('rb') as f,mmap.mmap(f.fileno(),0,access=mmap.ACCESS_READ) as m:
  h,meta,pos,ts,start=parse(m)
  key='qwen2.block_count'
  check(meta['general.architecture']=='qwen2' and meta[key]==36 and meta['qwen2.embedding_length']==2048 and meta['qwen2.feed_forward_length']==11008 and pos[key][1]==4)
  check(2.99e9<count(ts)<3.2e9)
  struct.pack_into('<I',h,pos[key][0],48)
  plan=[]
  for name in ts:
   if not name.startswith('blk.'):plan.append((name,name,False))
  required=set('attn_norm.weight attn_q.weight attn_k.weight attn_v.weight attn_q.bias attn_k.bias attn_v.bias attn_output.weight ffn_norm.weight ffn_gate.weight ffn_up.weight ffn_down.weight'.split())
  j=0
  for i in range(36):
   group={s.split('.',2)[2]:s for s in ts if s.startswith(f'blk.{i}.')}
   check(set(group)==required)
   for extra in range(1+int(i%3==1)):
    for suffix,s in group.items():
     plan.append((f'blk.{j}.'+suffix,s,bool(extra and suffix in ('attn_output.weight','ffn_down.weight'))))
    j+=1
  check(sum(not x[2] for x in plan)==len(ts)+120)
  struct.pack_into('<Q',h,8,len(plan));offset=0
  for name,s,zero in plan:
   dims,t,o,l=ts[s];b=name.encode()
   h+=struct.pack('<Q',len(b))+b+struct.pack('<I'+'Q'*len(dims)+'IQ',len(dims),*dims,t,offset)
   offset+=(l+31)//32*32
  h+=bytes(-len(h)%32)
  if shutil.disk_usage(dst.parent).free<len(h)+offset:raise OSError('Недостаточно места на диске')
  print('Создаю 48 блоков…',flush=True)
  with tmp.open('xb') as w:
   w.write(h)
   for name,s,zero in plan:
    _,_,o,l=ts[s];w.write(bytes(l) if zero else m[start+o:start+o+l]);w.write(bytes(-l%32))
   w.flush();os.fsync(w.fileno())
  print('Проверяю каждый тензор…',flush=True)
  with tmp.open('rb') as g,mmap.mmap(g.fileno(),0,access=mmap.ACCESS_READ) as out:
   _,md,_,new,base=parse(out)
   check(md[key]==48 and len(new)==len(plan) and 3.95e9<count(new)<4.1e9)
   for name,s,zero in plan:
    d,t,o,l=ts[s];nd,nt,no,nl=new[name]
    check((d,t,l)==(nd,nt,nl))
    for p in range(0,l,4194304):
     n=min(l-p,4194304)
     check(out[base+no+p:base+no+p+n]==(bytes(n) if zero else m[start+o+p:start+o+p+n]))
   print('Параметры',count(ts),'→',count(new))
  os.rename(tmp,dst)
  print('Готово',dst)
if __name__=='__main__':
 p=Path(sys.argv[1]) if len(sys.argv)>1 else Path(os.environ['LOCALAPPDATA'])/'NultData'/'coder.gguf'
 if not p.is_file():p=Path(input('Вставь путь к твоей Nult GGUF и нажми Enter — ').strip().strip('"'))
 expand(p,Path(__file__).resolve().parent/'Nult-4B.gguf')
