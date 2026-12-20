"""Compare paired runs. Only complete manually labelled runs get a quality score."""
import json
import statistics
import sys
from pathlib import Path


def read(path):
    rows=[json.loads(line) for line in Path(path).read_text('utf8').splitlines()]
    if [r['id'] for r in rows]!=list(range(1,51)):
        raise ValueError('Expected 50 rows in suite order')
    if any(r['meta']!=rows[0]['meta'] for r in rows):
        raise ValueError('Mixed runs')
    return rows


def compare(a,b):
    for k in ['suite','projector','engine','seed','ngl','ctx']:
        if a[0]['meta'][k]!=b[0]['meta'][k]:
            raise ValueError('Mismatch: '+k)
    if a[0]['meta']['weights']!=b[0]['meta']['weights']:
        print('WARNING: different weights')
    for g in ['all','code','logic','dialog','vision']:
        pairs=[(x,y) for x,y in zip(a,b) if g=='all' or x['group']==g]
        ok=[p for p in pairs if all('error' not in r for r in p)]
        print(g,'paired responses',len(ok),'/',len(pairs))
        for key in ['ttft_ms','tokens_s','ram_bytes','vram_bytes']:
            subset=[p for p in ok if all(r.get(key) is not None for r in p)
                    and (key!='tokens_s' or p[0]['source']==p[1]['source'])]
            if subset:
                print(key,len(subset),*[round(statistics.median(r[key] for r in col),2) for col in zip(*subset)])
            else:
                print(key,'N/A')
        if all(r.get('score') in [0,1] for p in pairs for r in p):
            print('passed',*[sum(r['score'] for r in col) for col in zip(*pairs)])
        else:
            print('quality N/A')


if __name__=='__main__':
    compare(read(sys.argv[1]),read(sys.argv[2]))
