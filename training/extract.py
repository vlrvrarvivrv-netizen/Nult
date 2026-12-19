import glob,json,re,random,urllib.request,numpy as np,time,os
random.seed(43)
def post(route,**kw):
 return json.load(urllib.request.urlopen(urllib.request.Request('http://127.0.0.1:18950/'+route,data=json.dumps(kw).encode(),headers={'Content-Type':'application/json'})))
def tok(s):return post('tokenize',content=s,parse_special=True,add_special=False)['tokens']
sets=[]
for f in sorted(glob.glob('upload/*jsonl')):
 d={}
 for l in open(f):
  m=json.loads(l)['messages'];q,a=[z['content'] for z in m[-2:]]
  if len(q)+len(a)<850 and len(a)>40:d.setdefault(a,re.sub(r'\s*\[variant \d+\]','',q))
 print(f,len(d),flush=True);rows=list(d.items());random.shuffle(rows);sets.append(rows)
start=time.time()
for i in range(130):
 k=[0,1,0,2,0,1,0,1,0,0][i%10] if i<90 else i%2
 a,q=sets[k].pop()
 if os.path.exists('vec/%03d.npz'%i):continue
 p=tok('<|im_start|>system\nТы Nult. Помогай решать задачи, объясняй понятно и точно.<|im_end|>\n<|im_start|>user\n'+q+'<|im_end|>\n<|im_start|>assistant\n')
 y=tok(a+'<|im_end|>')[:165]
 x=np.array(post('embeddings',content=p+y[:-1])[0]['embedding'],dtype='f')[-len(y):]
 assert len(x)==len(y)
 np.savez('vec/%03d.npz'%i,x=x,y=y,k=k)
 print(i,k,len(p),len(y),round(time.time()-start,2),flush=True)
