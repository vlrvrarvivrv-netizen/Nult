import numpy as np,time,sys,os
W=np.load('W.npy',mmap_mode='r')
orig=np.fromfile('model',dtype='<f4',offset=5956992,count=2048)
def load(a):
 d=[np.load('vec/%03d.npz'%i) for i in a]
 return np.concatenate([z['x'] for z in d]),np.concatenate([z['y'] for z in d])
def calc(x,y,v,grad=False):
 g=0;s=0;acc=0
 for j in range(0,len(x),400):
  a=x[j:j+400];b=y[j:j+400];ii=np.arange(len(a))
  l=(a*v)@W.T
  acc+=(l.argmax(1)==b).sum()
  l-=l.max(1)[:,None];s-=l[ii,b].sum();np.exp(l,out=l);z=l.sum(1);s+=np.log(z).sum()
  if grad:
   l/=z[:,None];l[ii,b]-=1;g+=((l@W)*a).sum(0)
 return s/len(y),acc/len(y),g/len(y)
def run(n):
 v=np.load('v90.npy');m=0;r=0;step=0
 for j in range(90,n,10):
  idx=[i for i in range(j,j+10) if i%10 not in (6,9)]
  while not os.path.exists('vec/%03d.npz'%idx[-1]):time.sleep(1)
  time.sleep(.25)
  x,y=load(idx)
  loss,acc,g=calc(x,y,v,True)
  step+=1;m=.9*m+.1*g;r=.99*r+.01*g*g
  v-=.0015*(m/(1-.9**step))/(np.sqrt(r/(1-.99**step))+1.e-5)
  print(j,len(y),loss,acc,v.min(),v.max(),flush=True)
  np.save('v%d.npy'%(j+10),v)
def check(n):
 idx=[i for i in range(n) if i%10 in (6,9)]
 x,y=load(idx);v=np.load('v%d.npy'%n)
 print('test',len(y),calc(x,y,1),calc(x,y,v),flush=True)
 (orig*v).astype('<f4').tofile('bin/nult.norm')
if sys.argv[1]=='train':run(130)
else:check(int(sys.argv[1]))
