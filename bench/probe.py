"""Read-only smoke test. Model output is never executed."""
import json, os, secrets, socket, subprocess, sys, time, statistics, re
from pathlib import Path
from measure import request, payload, HOST
tasks=[
 ('Python: len(set([1,True,1.0,2]))? Только число.','2'),
 ('C++17: чему равно -7 % 3? Только число.','-1'),
 ('Python: что выведет print("abcdef"[::-2])? Только символы без кавычек.','fdb'),
 ('SQL: COUNT(x) по строкам NULL, 3, NULL, 3. Только число.','2'),
 ('JavaScript: что вернёт typeof null? Только слово без кавычек.','object'),
 ('Python: print(2**3**2). Только число.','512'),
 ('C#: результат (int)3.9 + 7/2? Только число.','6'),
 ('Python: значение 1 << 2 + 1? Только число.','8')]
def run(path,vision=False,extra=()):
    with socket.socket() as s:
        s.bind((HOST,0))
        port=s.getsockname()[1]
    key=secrets.token_hex(24)
    args=['bin/llama-server.exe','-m',path,'--alias','Nult','--host',HOST,'--port',str(port),'--api-key',key,'-ngl','0','-np','1','-c','8192']
    if vision:args+=['--mmproj','payload/nult-vision-f16.gguf','--no-mmproj-offload']
    args.extend(extra)
    proc=subprocess.Popen(args,stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL)
    try:
        for _ in range(180):
            if proc.poll() is not None:raise RuntimeError('server exited '+str(proc.returncode))
            try:
                request(port,key)
                break
            except (OSError,ValueError):time.sleep(.5)
        else:raise TimeoutError()
        expression_mode='--expressions' in sys.argv
        for config in (['bin/profiles.json'] if expression_mode else ['bench/base.json','bin/profiles.json']):
            p=json.loads(Path(config).read_text('utf8'))
            def ask(q):
                body=payload(dict(group='code',question=q),p,114)
                body['max_tokens']=48
                return request(port,key,body)
            ask('Напиши ОК')
            if expression_mode:
                from expressions import check
                marks,rows=check(ask)
                print('EXPRESSION',path,marks,sum(marks),'of 8','median_ms',round(statistics.median(r['ttft_ms'] for r in rows)),'tps',statistics.median(r['tokens_s'] or 0 for r in rows))
                continue
            rows=[ask(q) for q,_ in tasks]
            hits=sum(r['answer'].strip()==a for r,(_,a) in zip(rows,tasks))
            rates=[r['tokens_s'] for r in rows if r['tokens_s']]
            print('PROBE',path,config,extra,hits,'of',len(rows),'median_ms',round(statistics.median(r['ttft_ms'] for r in rows)),'tps',round(statistics.median(rates),2) if rates else None,flush=True)
        if vision:
            body=payload(dict(group='vision',id=46,question='Сколько цветных квадратов? Только число.'),p,114)
            body['max_tokens']=32
            print('VISION exact match:',request(port,key,body)['answer'].strip()=='3')
    finally:
        proc.kill()
        proc.wait()
if __name__=='__main__':run(sys.argv[1],'--vision' in sys.argv)
