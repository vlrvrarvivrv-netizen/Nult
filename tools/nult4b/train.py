import os,sys,math,hashlib,mmap,struct,random,json,shutil
from pathlib import Path
import numpy as np
import torch as T
import core as c
from expand import parse,check
R=Path(__file__).resolve().parent
W=R/'progress';W.mkdir(exist_ok=True)
layers=range(2,48,4)
def digest(p):
 with p.open('rb') as f:return hashlib.file_digest(f,'sha256').hexdigest()
def dataset():
 docs=[];sig=''
 for p in sorted((R/'upload').glob('*.jsonl')):
  sig+=digest(p)
  for l in p.read_text('utf8').splitlines():
   d=json.loads(l);msgs=d['messages']
   check(any(m['role']=='assistant' for m in msgs))
   text=' '.join(m['content'] for m in msgs).lower()
   weight=1.3 if 'code_instruction' in p.name or any(k in text for k in (chr(96)*3,'логик','если','следует','доказ','истин','ложн','услови','вывод','алгоритм')) else 1.
   docs.append((d,weight))
 check(len(docs)==15300)
 random.Random(114).shuffle(docs)
 return docs,sig
def atomic(path,fn):
 tmp=path.with_suffix('.part')
 with tmp.open('wb') as f:fn(f);f.flush();os.fsync(f.fileno())
 os.replace(tmp,path)
def restore(sig):
 files=sorted(W.glob('step*.npz'),reverse=True)
 for p in files:
  try:
   with np.load(p,allow_pickle=False) as z:s=dict(z)
  except Exception:continue
  if str(s['sig'])!=sig:raise ValueError('Другая модель или данные. Используй отдельную папку.')
  print('Восстановлено',p.name);return s
 if files:raise ValueError('Не удалось прочитать сохранения.')
 return dict(sig=sig,done=0,step=0)
def save(s):
 atomic(W/('step%06d.npz'%s['step']),lambda f:np.savez(f,**s))
 for p in sorted(W.glob('step*.npz'))[:-2]:p.unlink()
def update(s,key,g,weight):
 # Adafactor without first moment. Row/column statistics stay on CPU.
 if not T.isfinite(g).all():raise FloatingPointError(key)
 step=int(s['done'])+1
 rate=step**(-.8)
 def avg(k,v):
  if k not in s:s[k]=np.zeros(v.shape,'f')
  return T.from_numpy(s[k]).lerp_(v,rate)
 sq=g.square().add_(1e-30)
 if g.ndim==2:
  r=avg('r'+key,sq.mean(1));c=avg('c'+key,sq.mean(0))
  g.mul_((r/r.mean().clamp_min(1e-30)).rsqrt()[:,None]).mul_(c.rsqrt()[None,:])
 else:g.mul_(avg('v'+key,sq).rsqrt())
 lr=3e-6*min(1.,step/100)*(.6+.4*math.cos(math.pi*step/15300))
 scale=max(1.,float(g.square().mean().sqrt()))
 if not math.isfinite(scale):raise FloatingPointError(key)
 T.from_numpy(s[key]).add_(g,alpha=-lr*weight/scale)
def norm(x,w,eps):return x*T.rsqrt((x*x).mean(-1,keepdim=True)+eps)*w
def block(x,w,rot,eps):
 co,si,mask=rot
 def linear(x,key):
  mat=w[key+'.weight']
  y=(x.to(mat.dtype)@mat.T).float()
  return y+w[key+'.bias'] if key+'.bias' in w else y
 a=norm(x,w['attn_norm.weight'],eps)
 def heads(key,h):
  y=linear(a,key).reshape(len(x),h,-1).transpose(0,1)
  if key!='attn_v':
   b,d=y.chunk(2,-1);y=y*co+T.cat((-d,b),-1)*si
  if h==2:y=T.cat([y[:1]]*8+[y[1:]]*8,0)
  return y
 q,k,v=heads('attn_q',16),heads('attn_k',2),heads('attn_v',2)
 att=T.softmax((q@k.transpose(1,2))/math.sqrt(q.shape[-1])+mask,-1)@v
 x=x+linear(att.transpose(0,1).reshape(len(x),-1),'attn_output')
 a=norm(x,w['ffn_norm.weight'],eps)
 b=linear(a,'ffn_gate')
 return x+linear(b*T.sigmoid(b)*linear(a,'ffn_up'),'ffn_down')
def rotation(L,width,theta,dev):
 f=T.arange(L)[:,None]*(theta**(-T.arange(0,width,2).float()/width))
 f=T.cat((f,f),1)
 return f.cos().to(dev),f.sin().to(dev),T.triu(T.full((L,L),-1e9),1).to(dev)
def readweight(m,base,entry,full=False):
 dims,t,o,l=entry
 raw=np.frombuffer(m,'u1',l,base+o)
 if t in [0,1]:a=raw.view('<f4' if t==0 else '<f2').copy()
 else:
  C=c.C
  trait=c.bind(c.gb,'ggml_get_type_traits',C.POINTER(c.Traits),c.I)(t).contents
  check(trait.tofloat and math.prod(dims)//trait.block*trait.size==l)
  a=np.empty(math.prod(dims),'f')
  C.CFUNCTYPE(None,c.P,c.P,C.c_int64)(trait.tofloat)(raw.ctypes.data,a.ctypes.data,a.size)
 check(np.isfinite(a).all())
 return T.from_numpy(a.reshape(dims[::-1])).to(T.float16 if len(dims)==2 and not full else T.float32)
def export(m,h,ts,base,s):
 path=R/'Nult-4B-Full12.gguf'
 if shutil.disk_usage(R).free<4000000000:raise OSError('Для экспорта освободи 4 ГБ')
 plan=[];offset=0;h=bytearray(h)
 for name,(dims,t,o,l) in ts.items():
  key=name if name in s else None
  if key:
   t=1 if len(dims)==2 else 0
   l=math.prod(dims)*(2 if t==1 else 4)
  b=name.encode();h+=struct.pack('<Q',len(b))+b+struct.pack('<I'+'Q'*len(dims)+'IQ',len(dims),*dims,t,offset)
  plan.append((key,o,l));offset+=(l+31)//32*32
 def write(f):
  f.write(h);f.write(bytes(-len(h)%32))
  for key,o,l in plan:
   if key:
    a=s[key].astype('<f2' if s[key].ndim==2 else '<f4')
    check(a.nbytes==l and np.isfinite(a).all());f.write(a.tobytes())
   else:
    for j in range(0,l,4194304):f.write(m[base+o+j:base+o+min(l,j+4194304)])
   f.write(bytes(-l%32))
 atomic(path,write);print('Экспорт завершён',path)
def tokenizer(path):
 os.chdir(c.BIN);c.loadlibs()
 e=c.Engine.__new__(c.Engine)
 par=c.bind(c.ll,'llama_model_default_params',c.ModelParams)()
 par.vocab=True;par.layers=0
 e.m=c.bind(c.ll,'llama_model_load_from_file',c.P,c.S,c.ModelParams)(str(path).encode(),par)
 check(e.m)
 e.v=c.bind(c.ll,'llama_model_get_vocab',c.P,c.P)(e.m)
 e.tk=c.bind(c.ll,'llama_tokenize',c.I,c.P,c.S,c.I,c.P,c.I,c.B,c.B)
 return e
def example(s,weights,emb,head,gamma,ids,pos,dev,theta,eps,weight):
 x=emb[T.tensor(ids,dtype=T.long)].float().to(dev)
 rot=rotation(len(ids),x.shape[1]//16,theta,dev)
 stash=[]
 def run(x,i,grad):
  w={k:v.detach().to(dev).requires_grad_(grad and i in layers) for k,v in weights[i].items()}
  return block(x,w,rot,eps),w if i in layers else {}
 with T.no_grad():
  for i in range(48):
   if i>=2:stash.append(x.cpu())
   x,_=run(x,i,False)
 dx=T.zeros_like(x.cpu());loss=0.
 for j in range(0,len(pos),32):
  ix=pos[j:j+32]
  z=x.cpu()[ix].to(dev).requires_grad_()
  logits=(norm(z,gamma,eps).half()@head.T).float().cpu()
  value=T.nn.functional.cross_entropy(logits,T.tensor(ids[ix+1],dtype=T.long),reduction='sum')/len(pos)
  loss+=value.item();(value*16).backward()
  dx[ix]=z.grad.cpu()
  del z,logits,value
 count=0
 for i in range(47,1,-1):
  a=stash.pop().to(dev).requires_grad_()
  y,p=run(a,i,True)
  y.backward(dx.to(dev));dx=a.grad.detach()
  for k,v in p.items():
   update(s,f'blk.{i}.'+k,v.grad.detach().cpu().div_(16),weight)
   count+=1
  del a,y,p
 if count!=144 or not math.isfinite(loss):raise FloatingPointError('Ошибка обратного прохода')
 return loss
def main():
 T.set_num_threads(5)
 path=R/'Nult-4B.gguf'
 if not path.exists():raise ValueError('Помести Nult-4B.gguf рядом со START.cmd')
 import msvcrt
 lock=open(W/'lock','a+b');lock.seek(0);msvcrt.locking(lock.fileno(),msvcrt.LK_NBLCK,1)
 docs,sig=dataset();s=restore('full2'+digest(path)+sig)
 f=path.open('rb');m=mmap.mmap(f.fileno(),0,access=mmap.ACCESS_READ)
 h,md,_,ts,base=parse(m)
 check(md['general.architecture']=='qwen2' and md['qwen2.block_count']==48 and md['qwen2.embedding_length']==2048 and md['qwen2.feed_forward_length']==11008 and md['qwen2.attention.head_count']==16 and md['qwen2.attention.head_count_kv']==2 and 'output.weight' not in ts)
 names=[k for k in ts if k.startswith('blk.') and int(k.split('.')[1]) in layers]
 check(len(names)==144 and sum(math.prod(ts[k][0]) for k in names)==924923904)
 if int(s['done']):
  for k in names:check(k in s and s[k].shape==ts[k][0][::-1])
 print('Обучаем 924 923 904 параметра. Пройдено',int(s['done']))
 if 'export' in sys.argv or int(s['done'])==len(docs):
  check(int(s['step'])>0);export(m,h,ts,base,s);return
 import torch_directml as dml
 cards=[dml.device_name(i) for i in range(dml.device_count())]
 print('GPU',cards)
 index=next((i for i,n in enumerate(cards) if '7600' in n),next((i for i,n in enumerate(cards) if 'radeon' in n.lower()),None))
 if index is None:raise RuntimeError('DirectML не нашёл Radeon')
 dev=dml.device(index);print('Обучение на',cards[index])
 tok=tokenizer(path)
 def get(k):return readweight(m,base,ts[k])
 emb=get('token_embd.weight');head=emb.to(dev);gamma=get('output_norm.weight').to(dev)
 weights=[]
 for i in range(48):
  pre=f'blk.{i}.'
  w={}
  for name in ts:
   if name.startswith(pre):
    key=name[len(pre):]
    if i in layers:
     if name not in s:s[name]=readweight(m,base,ts[name],True).numpy()
     w[key]=T.from_numpy(s[name])
    else:
     w[key]=get(name).to(dev) if i<(8 if 'low' in sys.argv else 20) else get(name)
  weights.append(w)
  print('Подготовка блока',i+1,'/ 48')
 eps=md.get('qwen2.attention.layer_norm_rms_epsilon',1e-6)
 theta=md.get('qwen2.rope.freq_base',1000000.)
 interval=max(1,int((R/'interval.txt').read_text().strip()))
 pause=R/'pause.flag';pause.unlink(missing_ok=True)
 while int(s['done'])<len(docs):
  start=int(s['done']);doc,wt=docs[start]
  ids,pos=tok.example(doc)
  loss=example(s,weights,emb,head,gamma,ids,pos,dev,theta,eps,wt)
  s['done']=s['step']=start+1
  print(f'{start+1}/15300   loss {loss:.4f}')
  if start==0 or (start+1)%interval==0 or pause.exists() or start+1==len(docs):
   print('Запись контрольной точки…');save(s);print('Сохранено',start+1)
   if pause.exists():print('Пауза. Продолжение через START.cmd');return
 del weights,head
 export(m,h,ts,base,s)
if __name__=='__main__':main()
