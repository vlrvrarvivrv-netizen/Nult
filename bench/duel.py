"""Generate a local, offline, single-reviewer comparison from two JSONL exports."""
import argparse
import json
import secrets
from pathlib import Path
from measure import cases, image


def build(left,right,directory):
    def load(path):
        rows=[json.loads(line) for line in path.read_text('utf8').splitlines()]
        if [r['id'] for r in rows]!=list(range(1,51)):
            raise ValueError('Expected ids 1..50 in order')
        return rows
    a,b=load(left),load(right)
    data=[]
    key={}
    for case,x,y in zip(cases(),a,b):
        i=case['id']
        answers=[]
        for row in (x,y):
            if row.get('question',case['question'])!=case['question']:
                raise ValueError('Question mismatch: '+str(i))
            if not isinstance(row.get('answer'),str) or not row['answer'].strip():
                raise ValueError('Missing answer: '+str(i))
            answers.append(row['answer'])
        swap=secrets.randbelow(2)
        key[str(i)]=swap
        if swap:
            answers.reverse()
        if i>=46:
            case['image']=image(i-46)
        data.append(dict(**case,answers=answers))
    directory.mkdir()
    (directory/'key.json').write_text(json.dumps(key),'utf8')
    html=Path(__file__).with_name('duel.html').read_text('utf8')
    (directory/'review.html').write_text(html.replace('/*CASES*/',json.dumps(data).replace('<','\\u003c')),'utf8')


def score(directory,votes):
    key=json.loads((directory/'key.json').read_text('utf8'))
    labels=json.loads(votes.read_text('utf8'))
    totals={}
    for case in cases():
        i=str(case['id'])
        if labels.get(i) not in ['left','right','both','neither']:
            raise ValueError('Missing grade: '+i)
        a,b=('right','left') if key[i] else ('left','right')
        for group in [case['group'],'total']+(['neutral'] if i!='36' else []):
            row=totals.setdefault(group,[0,0,0])
            row[0]+=labels[i] in [a,'both']
            row[1]+=labels[i] in [b,'both']
            row[2]+=1
    print('group Nult KYNEX cases')
    for group,row in totals.items():
        print(group,*row)
    return totals


if __name__=='__main__':
    parser=argparse.ArgumentParser()
    parser.add_argument('directory',type=Path)
    parser.add_argument('--votes',type=Path)
    parser.add_argument('--nult',type=Path)
    parser.add_argument('--kynex',type=Path)
    a=parser.parse_args()
    if a.votes:
        score(a.directory,a.votes)
    elif a.nult and a.kynex:
        build(a.nult,a.kynex,a.directory)
    else:
        a.directory.mkdir()
        with (a.directory/'answers.jsonl').open('x',encoding='utf8') as f:
            for c in cases():
                i=c['id']
                if i>=46:
                    import base64
                    (a.directory/f'{i}.png').write_bytes(base64.b64decode(image(i-46).split(',')[1]))
                print(json.dumps(dict(id=i,question=c['question'],answer=''),ensure_ascii=False),file=f)
