import train as t
from train import T,np
import tempfile
T.set_num_threads(1)
T.manual_seed(10)
with tempfile.TemporaryDirectory() as d:
 t.W=t.Path(d)
 s=t.restore('test')
 w={'attn_norm.weight':T.ones(32),'ffn_norm.weight':T.ones(32)}
 for k,a,b in [('attn_q',32,32),('attn_k',4,32),('attn_v',4,32),('attn_output',32,32),('ffn_up',64,32),('ffn_gate',64,32),('ffn_down',32,64)]:
  w[k+'.weight']=T.randn(a,b)*.06
 e=T.randn(80,32).half()*.1
 for k in ('attn_q','attn_k','attn_v'):w[k+'.bias']=T.zeros(w[k+'.weight'].shape[0])
 weights=[w]*48
 for i in t.layers:
  weights[i]={}
  for k,v in w.items():
   key=f'blk.{i}.'+k
   s[key]=(T.zeros_like(v) if k in ('attn_output.weight','ffn_down.weight') else v.clone()).numpy()
   weights[i][k]=T.from_numpy(s[key])
 keys=[k for k in s if k.startswith('blk.')]
 assert len(keys)==144
 for i in range(2):
  before={k:s[k].copy() for k in keys}
  l=t.example(s,weights,e,e,T.ones(32),np.arange(6),np.arange(5),'cpu',1000000.,1e-6,1.)
  changed=[k for k in keys if not np.array_equal(s[k],before[k])]
  print(l,len(changed))
  assert len(changed)>=24 if i==0 else len(changed)>=120
  s['step']=s['done']=i+1;t.save(s)
 r=t.restore('test')
 assert all(np.array_equal(r[k],v) for k,v in s.items())
 (t.W/'step000002.npz').write_bytes(b'bad')
 assert t.restore('test')['done']==1
