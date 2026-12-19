@echo off
setlocal
pushd "%~dp0"
if not exist python\Scripts\python.exe py -3.12 -m venv python
if not exist python\Scripts\python.exe goto fail
python\Scripts\python.exe -m pip install numpy==1.26.4 torch==2.4.1 torchvision==0.19.1 torch-directml==0.2.5.dev240914 || goto fail
python\Scripts\python.exe prepare.py || goto fail
echo Ready
goto end
:fail
echo Setup failed. Check Python 3.12 x64 and the error above.
:end
popd
pause
