"""Nult Trainer. ctypes bindings exclusively for the included llama.cpp b6500 x64."""
from pathlib import Path
import ctypes as C
import os, sys, struct, json, hashlib, time
import numpy as np
ROOT=Path(__file__).resolve().parent
WIN=os.name=='nt'
BIN=ROOT/'engine' if WIN else ROOT.parent/'runtime/build/bin'
WORK=ROOT/'work'
OUT=ROOT/'result'
BASE=WORK/'Nult-base.gguf'
DATA=ROOT/'Nult-10000-ru.jsonl'
FINAL=OUT/'Nult-trained.gguf'
N=2048
D=11008
V=151936
RANK=16
ALPHA=32
SCALE=ALPHA/RANK
OFFSET=5956992
SIZE=1929903488
FSTART=OFFSET+1880082432
FEND=OFFSET+1898575872
I=C.c_int32
P=C.c_void_p
B=C.c_bool
F=C.c_float
S=C.c_char_p
Z=C.c_size_t
def fields(names,types):
    return list(zip(names.split(),types,strict=True))
class ModelParams(C.Structure):
    _fields_=fields('devices bufts layers split gpu frac cb data overrides vocab mmap lock check extra',[P,P,I,I,I,P,P,P,P,B,B,B,B,B])
class CtxParams(C.Structure):
    _fields_=fields('ctx batch ubatch seq threads threads_b rope pool attn flash freq scale ext factor fast slow orig defrag eval user tk tv abort abortdata embeddings kqv perf ops swa unified',[I]*10+[F]*6+[I,F,P,P,I,I,P,P]+[B]*6)
class Batch(C.Structure):
    _fields_=fields('n tokens embd pos nseq seq mask',[I]+[P]*6)
class Traits(C.Structure):
    _fields_=fields('name block interleave size quant tofloat fromfloat',[S,C.c_int64,C.c_int64,Z,B,P,P])
Callback=C.CFUNCTYPE(B,P,B,P)
def bind(dll,name,result,*args):
    f=getattr(dll,name);f.restype=result;f.argtypes=args;return f
def loadlibs():
    global ll,gg,gb,converter,handle
    if WIN:handle=os.add_dll_directory(str(BIN))
    def lib(s):return C.CDLL(str(BIN/((s+'.dll') if WIN else ('lib'+s+'.so'))))
    gb=lib('ggml-base');gg=lib('ggml');ll=lib('llama')
    bind(gg,'ggml_backend_load_all_from_path',None,S)(b'.' if WIN and Path.cwd()==BIN else bytes(str(BIN),'utf8'))
    bind(ll,'llama_backend_init',None)()
    typ=bind(gb,'ggml_get_type_traits',C.POINTER(Traits),I)(14).contents
    if typ.name!=b'q6_K' or typ.size!=210 or typ.block!=256 or not typ.tofloat:raise RuntimeError(f'Q6_K ABI {typ.name}, {typ.size}')
    converter=C.CFUNCTYPE(None,P,P,C.c_int64)(typ.tofloat)
def dequant(path,start,rows,cols):
    raw=np.memmap(path,dtype='u1',mode='r',offset=start,shape=(rows,cols//256*210))
    w=np.empty((rows,cols),np.float32)
    for j in range(0,rows,1024):
        z=w[j:j+1024];converter(raw[j:].ctypes.data,z.ctypes.data,z.size)
        if not np.isfinite(z).all():raise ValueError('В весах модели есть нечисловые значения.')
    return w
class Engine:
    def __init__(self,path,gpu=True):
        self.nm=bind(gb,'ggml_get_name',S,P)
        self.read=bind(gb,'ggml_backend_tensor_get',None,P,P,Z,Z)
        self.ne=bind(gb,'ggml_nelements',C.c_int64,P)
        self.cb=Callback(self.hook)
        self.layers={b'ffn_swiglu-35':D,b'l_out-35':N}
        self.keep={};self.error=None
        par=bind(ll,'llama_model_default_params',ModelParams)()
        count=bind(gg,'ggml_backend_dev_count',Z)()
        get=bind(gg,'ggml_backend_dev_get',P,Z)
        name=bind(gb,'ggml_backend_dev_name',S,P)
        desc=bind(gb,'ggml_backend_dev_description',S,P)
        cards=[desc(get(i)).decode('utf8','replace') for i in range(count) if name(get(i)).lower().startswith(b'vulkan')]
        gpu=gpu and bool(cards)
        print('Вычисления: Vulkan + CPU. Обнаружено: '+', '.join(cards) if gpu else 'Вычисления: CPU. Если ожидалась Radeon, проверь драйвер Vulkan.')
        par.layers=99 if gpu else 0
        par.mmap=True
        self.m=bind(ll,'llama_model_load_from_file',P,S,ModelParams)(str(path).encode(),par)
        if not self.m:raise RuntimeError('Не удалось открыть GGUF.')
        self.v=bind(ll,'llama_model_get_vocab',P,P)(self.m)
        if bind(ll,'llama_model_n_embd',I,P)(self.m)!=N or bind(ll,'llama_vocab_n_tokens',I,P)(self.v)!=V:raise ValueError('Другая модель.')
        cp=bind(ll,'llama_context_default_params',CtxParams)()
        cp.ctx=cp.batch=cp.ubatch=1024
        cp.seq=1;cp.threads=cp.threads_b=6
        cp.pool=0;cp.attn=0;cp.flash=0;cp.embeddings=False
        cp.eval=C.cast(self.cb,P)
        self.ctx=bind(ll,'llama_init_from_model',P,P,CtxParams)(self.m,cp)
        if not self.ctx:raise RuntimeError('Не создан контекст llama.cpp.')
        self.tk=bind(ll,'llama_tokenize',I,P,S,I,P,I,B,B)
        self.decode=bind(ll,'llama_decode',I,P,Batch)
        self.clear=bind(ll,'llama_memory_clear',None,P,B)
        self.mem=bind(ll,'llama_get_memory',P,P)(self.ctx)
        self.logits=bind(ll,'llama_get_logits',C.POINTER(F),P)
    def hook(self,t,ask,user):
        try:
            key=self.nm(t)
            if key not in self.layers:return False
            if ask:return True
            cols=self.layers[key];cnt=self.ne(t)
            if I.from_address(t).value!=0 or cnt!=cols*self.k:
                raise ValueError((key,'unexpected shape',cnt,self.k,cols))
            a=np.empty((self.k,cols),np.float32)
            self.read(t,a.ctypes.data,0,a.nbytes)
            self.keep[key]=a
        except BaseException as e:self.error=e
        return True
    def tokenize(self,text,special=False):
        b=text.encode('utf8');buf=np.empty(len(b)+8,np.int32)
        n=self.tk(self.v,b,len(b),buf.ctypes.data,len(buf),False,special)
        if n<0:raise ValueError('Ошибка токенизации')
        return buf[:n].tolist()
    def example(self,doc):
        ids=[];pos=[]
        for msg in doc['messages']:
            role=msg['role']
            ids+=self.tokenize('<|im_start|>'+role+'\n',True)
            start=len(ids)
            ids+=self.tokenize(msg['content'])
            ids+=self.tokenize('<|im_end|>',True)
            if role=='assistant':pos.extend(range(start-1,len(ids)-1))
            ids+=self.tokenize('\n')
        if len(ids)>4096 or not pos:raise ValueError(f'Недопустимая длина диалога {len(ids)}.')
        return np.asarray(ids,np.int32),np.asarray(pos,np.int32)
    def run(self,ids,pos,compare=False):
        self.keep={};self.error=None;self.k=len(pos)
        mask=np.zeros(len(ids),np.int8);mask[pos]=1
        self.clear(self.mem,False)
        b=Batch(len(ids),ids.ctypes.data,None,None,None,None,mask.ctypes.data)
        rc=self.decode(self.ctx,b)
        if self.error:raise self.error
        if rc or len(self.keep)!=2:raise RuntimeError(f'Ошибка извлечения активаций {rc}. Получено {list(self.keep)}')
        target=ids[pos+1]
        res=self.keep[b'ffn_swiglu-35'],self.keep[b'l_out-35'],target
        if compare:return (*res,np.ctypeslib.as_array(self.logits(self.ctx),shape=(len(pos),V)).copy())
        return res
    def close(self):
        bind(ll,'llama_free',None,P)(self.ctx)
        bind(ll,'llama_model_free',None,P)(self.m)
