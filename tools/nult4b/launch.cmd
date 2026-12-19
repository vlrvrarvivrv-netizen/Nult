@echo off
setlocal
chcp 65001 >nul
pushd "%~dp0"
if not exist engine\llama.dll echo Run setup.cmd first
python\Scripts\python.exe -X utf8 -u train.py %1
popd
pause
