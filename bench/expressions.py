"""Finite integer-domain checks. Parse only, never call or compile model code."""
import ast
import operator as op
import re

OPS={ast.Add:op.add,ast.Sub:op.sub,ast.Mult:op.mul,ast.FloorDiv:op.floordiv,
     ast.Mod:op.mod,ast.BitAnd:op.and_,ast.BitOr:op.or_,ast.BitXor:op.xor,
     ast.Gt:op.gt,ast.Lt:op.lt,ast.GtE:op.ge,ast.LtE:op.le,ast.Eq:op.eq,ast.NotEq:op.ne}
CASES=[
 ('модуль разности x и y',lambda x,y:abs(x-y)),
 ('истина, если x нечётный',lambda x,y:x%2!=0),
 ('x, ограниченный диапазоном от 0 до 10 включительно',lambda x,y:min(10,max(0,x))),
 ('число десятков в модуле x с отбрасыванием остатка',lambda x,y:abs(x)//10),
 ('истина, если у x и y строго противоположные знаки',lambda x,y:x*y<0),
 ('среднее арифметическое x и y, округлённое вниз до целого',lambda x,y:(x+y)//2),
 ('истина, если x положителен и является степенью двойки, включая 1',lambda x,y:x>0 and (x&(x-1))==0),
 ('остаток от деления x на y, а при y=0 верни 0',lambda x,y:x%y if y else 0)]
VALUES=(-32,-11,-10,-3,-2,-1,0,1,2,3,4,5,8,9,10,11,12,16,31,32,101)

def value(node,x,y):
    def read(n):
        a=value(n,x,y)
        if type(a) not in (bool,int) or abs(a)>10**8:raise ValueError()
        return a
    if isinstance(node,ast.Name):return {'x':x,'y':y}[node.id]
    if isinstance(node,ast.Constant) and type(node.value) in (int,bool):return node.value
    if isinstance(node,ast.BinOp):return OPS[type(node.op)](read(node.left),read(node.right))
    if isinstance(node,ast.UnaryOp):
        return {ast.Not:op.not_,ast.USub:op.neg,ast.UAdd:op.pos}[type(node.op)](read(node.operand))
    if isinstance(node,ast.IfExp):return read(node.body if read(node.test) else node.orelse)
    if isinstance(node,ast.BoolOp):
        for n in node.values:
            v=read(n)
            if bool(v)==isinstance(node.op,ast.Or):return v
        return v
    if isinstance(node,ast.Compare):
        a=read(node.left)
        for verb,n in zip(node.ops,node.comparators):
            b=read(n)
            if not OPS[type(verb)](a,b):return False
            a=b
        return True
    if isinstance(node,ast.Call) and isinstance(node.func,ast.Name) and not node.keywords:
        return {'abs':abs,'max':max,'min':min}[node.func.id](*(read(a) for a in node.args))
    raise ValueError()

def passes(text,ref):
    if len(text)>1024:return False
    try:
        src=re.sub(r'^\x60\x60\x60(?:python|py)?\s*|\x60\x60\x60$','',text.strip()).strip()
        root=ast.parse(src,mode='eval').body
        if len(list(ast.walk(root)))>80:return False
        for x in VALUES:
            for y in VALUES:
                r=value(root,x,y)
                expected=ref(x,y)
                if type(r)!=type(expected) or r!=expected:return False
        return True
    except (SyntaxError,KeyError,ValueError,ArithmeticError,TypeError,RecursionError):
        return False

def check(ask):
    rows=[ask('Python 3. x и y целые. Верни только одно выражение без пояснений и присваивания. Используй целые числа, сравнения, +, -, *, //, %, &, |, ^, and, or, not, if else, abs, min, max. Задача: '+q+'.') for q,_ in CASES]
    return [passes(row['answer'],ref) for row,(_,ref) in zip(rows,CASES)],rows

if __name__=='__main__':
    for src,(_,ref) in zip(['abs(x-y)','x%2!=0','max(0,min(10,x))','abs(x)//10','x*y<0','(x+y)//2','x>0 and x&(x-1)==0','x%y if y else 0'],CASES):
        assert passes(src,ref)
    assert not passes('x-y',CASES[0][1])
    assert not passes('open("x")',CASES[0][1])
    print('expression checks OK')
