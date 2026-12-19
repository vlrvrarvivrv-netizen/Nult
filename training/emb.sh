set -eu
mkdir -p vec
D=linux/build/bin
LD_LIBRARY_PATH=$D $D/llama-server -m model --port 18950 --embedding --pooling none -c 1024 -b 512 -ub 512 -t 8 -np 1 >emb.log 2>&1 &
pid=$!
trap 'kill $pid' EXIT
until curl -sf localhost:18950/health;do kill -0 "$pid";sleep 1;done
python training/extract.py
