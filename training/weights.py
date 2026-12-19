import gguf,numpy as np
t=gguf.GGUFReader('model').tensors[1]
w=np.lib.format.open_memmap('W.npy',mode='w+',shape=(151936,2048),dtype='f')
for i in range(0,len(w),1024):w[i:i+1024]=gguf.dequantize(t.data[i:i+1024],t.tensor_type)
