D=$(dirname $(find linux -name llama-server|head -1))
LD_LIBRARY_PATH=$D $D/llama-server -m nult-core-v2.gguf --mmproj nult-vision-f16.gguf --alias Nult --port 18898 --api-key test -c 8192 -np 1 -ngl 0 > testlog 2>&1 &
pid=$!
trap 'kill $pid' EXIT
for i in {1..60}; do curl -sf http://127.0.0.1:18898/health && break; sleep 1; done
python - <<'PY'
import subprocess,re,json
p=json.load(open('bin/profiles.json',encoding='utf8'))['dialog']['system']
r=subprocess.check_output(['curl','-sS','http://127.0.0.1:18898/v1/chat/completions','-H','Authorization: Bearer test','-H','Content-Type: application/json','-d',json.dumps(dict(model='Nult',messages=[dict(role='system',content=p),dict(role='user',content='Как тебя зовут?')],temperature=.25,max_tokens=40,stream=True))])
print(''.join(json.loads(x[6:])['choices'][0]['delta'].get('content','') or '' for x in r.decode().splitlines() if x.startswith('data: {') and json.loads(x[6:]).get('choices')))
PY
