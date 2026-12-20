"""Python 3.11+, Windows. No third party runtime dependencies."""
import argparse, base64, hashlib, http.client, json, os, secrets, socket
import struct, subprocess, threading, time, zlib
from pathlib import Path

ROOT = Path(__file__).resolve().parent
HOST = '127.0.0.1'


def digest(path):
    with path.open('rb') as f:
        return hashlib.file_digest(f, 'sha256').hexdigest()


def cases():
    rows = (ROOT/'cases.txt').read_text('utf8').splitlines()
    for i, row in enumerate(rows, 1):
        group, question, rubric = row.split('|')
        yield dict(id=i, group=group, question=question, rubric=rubric)


def image(index):
    colors = ('RGB', 'GRB', 'GR', 'GBGR', 'RGR')[index]
    def chunk(name, data):
        return struct.pack('>I', len(data))+name+data+struct.pack('>I', zlib.crc32(name+data))
    white = b'\xff'*3
    palette = dict(R=b'\xe0\x10\x10', G=b'\x00\xb0\x00', B=b'\x00\x30\xff')
    row = b''.join(white*24+palette[c]*128 for c in colors)+white*24
    blank = (b'\0'+white*(len(row)//3))*48
    header = struct.pack('>IIBBBBB', len(row)//3, 224, 8, 2, 0, 0, 0)
    raw = blank+(b'\0'+row)*128+blank
    png = b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR', header)+chunk(b'IDAT', zlib.compress(raw))+chunk(b'IEND', b'')
    return 'data:image/png;base64,'+base64.b64encode(png).decode()


def payload(case, profiles, seed):
    p = profiles.get(case['group'], profiles['code']).copy()
    system = p.pop('system')
    user = p.pop('prefix', '')+case['question']
    if case['group'] == 'vision':
        user = [dict(type='image_url', image_url=dict(url=image(case['id']-46))),
                dict(type='text', text=user)]
    return dict(model='Nult', stream=True, stream_options={'include_usage': True},
                messages=[dict(role='system', content=system), dict(role='user', content=user)],
                max_tokens=2048, seed=seed, **p)


def stream(lines, start):
    parts, first, last, rate, count, reason = [], None, None, None, None, None
    for line in lines:
        if not line.startswith(b'data:'):
            continue
        data = line[5:].strip()
        if data == b'[DONE]':
            break
        event = json.loads(data)
        if 'error' in event:
            raise ValueError('server error')
        timing = event.get('timings') or {}
        rate = timing.get('predicted_per_second', rate)
        count = (event.get('usage') or {}).get('completion_tokens', timing.get('predicted_n', count))
        for choice in event.get('choices') or []:
            reason = choice.get('finish_reason') or reason
            token = (choice.get('delta') or {}).get('content')
            if token:
                last = time.perf_counter()
                first = first or last
                parts.append(token)
    else:
        raise EOFError('missing DONE')
    if not parts:
        raise ValueError('empty response')
    source = 'server' if rate else None
    if not rate and count and count > 1 and last > first:
        rate, source = (count-1)/(last-first), 'client_estimate'
    return dict(answer=''.join(parts), ttft_ms=1000*(first-start), tokens_s=rate,
                source=source, tokens=count, finish=reason, elapsed_s=time.perf_counter()-start)


def request(port, key, body=None):
    conn = http.client.HTTPConnection(HOST, port, timeout=600 if body else 2)
    try:
        headers = {'Authorization':'Bearer '+key, 'Content-Type':'application/json'}
        data = json.dumps(body).encode() if body else None
        start = time.perf_counter()
        conn.request('POST' if body else 'GET', '/v1/chat/completions' if body else '/health', data, headers)
        response = conn.getresponse()
        if response.status != 200:
            raise ValueError('HTTP '+str(response.status))
        if body:
            return stream(response, start)
    finally:
        conn.close()


# Windows process working set and dedicated GPU bytes, aggregated over adapters.
def monitor(pid, samples):
    script = """
    $proc=Get-Process -Id %d
    while (!$proc.HasExited) {
      $proc.Refresh()
      $gpu=Get-CimInstance Win32_PerfFormattedData_GPUPerformanceCounters_GPUProcessMemory -Filter "Name LIKE 'pid_%d_%%'" -ErrorAction SilentlyContinue |
        Where-Object { $_.Name.StartsWith('pid_%d_') } | Measure-Object DedicatedUsage -Sum
      $v=if ($gpu.Count) {[long]$gpu.Sum} else {-1}
      Write-Output "$($proc.WorkingSet64) $v"
      Start-Sleep -Milliseconds 250
    }
    """ % (pid, pid, pid)
    proc = subprocess.Popen(['powershell.exe','-NoProfile','-Command',script],
                            stdout=subprocess.PIPE, text=True)
    def collect():
        for line in proc.stdout:
            pair = line.split()
            if len(pair)==2 and pair[0].isdigit() and pair[1].lstrip('-').isdigit():
                samples.append((time.perf_counter(), int(pair[0]), int(pair[1])))
    threading.Thread(target=collect, daemon=True).start()
    return proc


def run(a):
    profiles = json.loads(a.config.read_text('utf8'))
    meta = dict(weights=digest(a.model), projector=digest(a.projector), engine=digest(a.server),
                suite=digest(ROOT/'cases.txt'), profiles=profiles, seed=a.seed, ngl=a.ngl, ctx=8192)
    with socket.socket() as s:
        s.bind((HOST,0))
        port = s.getsockname()[1]
    key = secrets.token_hex(24)
    cmd = [str(a.server.resolve()), '-m', str(a.model.resolve()), '--mmproj', str(a.projector.resolve()),
           '--no-mmproj-offload','--alias','Nult','--host',HOST,'--port',str(port),
           '--api-key',key,'-c','8192','-np','1','-ngl',str(a.ngl)]
    with a.output.open('x',encoding='utf8') as out:
        server = subprocess.Popen(cmd, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        sampler, samples = None, []
        try:
            for _ in range(180):
                time.sleep(.5)
                if server.poll() is not None:
                    raise RuntimeError('llama-server exited: '+str(server.returncode))
                try:
                    request(port,key)
                    break
                except (OSError, ValueError, http.client.HTTPException):
                    continue
            else:
                raise TimeoutError('health')
            if os.name=='nt':
                sampler = monitor(server.pid,samples)
            request(port,key,payload(dict(group='dialog',question='Ответь ОК'),profiles,a.seed))
            for c in cases():
                start = time.perf_counter()
                try:
                    result = request(port,key,payload(c,profiles,a.seed))
                except (OSError, ValueError, EOFError, http.client.HTTPException) as ex:
                    result = dict(error=str(ex))
                end = time.perf_counter()
                points = [p for p in samples if start<=p[0]<=end]
                for i,name in enumerate(('ram_bytes','vram_bytes'),1):
                    result[name] = max((p[i] for p in points if p[i]>=0),default=None)
                print(json.dumps(dict(**c,**result,meta=meta,score=None),ensure_ascii=False),file=out,flush=True)
                print(c['id'],result.get('error','OK'),flush=True)
        finally:
            for proc in (server,sampler):
                if proc:
                    if proc.poll() is None:
                        proc.kill()
                    proc.wait()


if __name__=='__main__':
    local = Path(os.getenv('LOCALAPPDATA','.'))
    parser = argparse.ArgumentParser()
    parser.add_argument('output',type=Path)
    parser.add_argument('--config',type=Path,default=ROOT/'base.json')
    parser.add_argument('--server',type=Path,default=local/'Programs/Nult/llama-server.exe')
    parser.add_argument('--model',type=Path,default=local/'NultData/nult-core-v2.gguf')
    parser.add_argument('--projector',type=Path,default=local/'NultData/nult-vision-f16.gguf')
    parser.add_argument('--seed',type=int,default=114)
    parser.add_argument('--ngl',type=int,default=99)
    run(parser.parse_args())
