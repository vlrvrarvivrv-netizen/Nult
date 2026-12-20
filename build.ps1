param([switch]$CompileOnly,[switch]$Compact)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
function Get-NultDependency($url,$file,$hash) {
    if (!(Test-Path $file)) {
        & curl.exe -fL --retry 3 -o "$file.part" $url
        if ($LASTEXITCODE) {throw "Download failed: $file"}
        Move-Item "$file.part" $file
    }
    if ($hash -and (Get-FileHash $file).Hash -ne $hash) { throw "Invalid SHA256: $file" }
    if (!$hash) {
        $sig = Get-AuthenticodeSignature $file
        if ($sig.Status -ne 'Valid' -or $sig.SignerCertificate.Subject -notmatch 'Microsoft Corporation') { throw "Invalid Microsoft signature: $file" }
    }
}
$ProgressPreference='SilentlyContinue'
Get-NultDependency 'https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/1.0.2903.40/microsoft.web.webview2.1.0.2903.40.nupkg' web.zip ef128016dd1e51c59178c827ed5b8aa3322c57afa8675d930f8109505542ad74
if (!$CompileOnly) {
$release=@{tag_name='b13525'}
$archive='llama-b13525-bin-win-vulkan-x64.zip'
Get-NultDependency "https://github.com/ggml-org/llama.cpp/releases/download/b13525/$archive" $archive 9329b384c20ee3f1ca38d7e7fef63ea0da37105cc6bbf2539d62e9001e9b4750
New-Item -ItemType Directory -Force payload | Out-Null
if ($Compact) {
    Get-NultDependency 'https://huggingface.co/noctrex/Huihui-Qwen3-VL-4B-Instruct-abliterated-GGUF/resolve/main/Huihui-Qwen3-VL-4B-Instruct-abliterated-IQ3_XS.gguf' payload\nult-core-IQ3_XS.gguf 07e7d4e3cccc53cd4d407e0fa836162e35f4f234727097f75ea28664304b621e
} else {
Get-NultDependency 'https://huggingface.co/noctrex/Huihui-Qwen3-VL-4B-Instruct-abliterated-GGUF/resolve/main/Huihui-Qwen3-VL-4B-Instruct-abliterated-Q4_K_M.gguf' payload\nult-core-v2.gguf 9789bbc02e77bf3b9cfe7b54a6b212a1e8904ffc77df61243353a05fcb203167
Get-NultDependency 'https://huggingface.co/noctrex/Huihui-Qwen3-VL-4B-Instruct-abliterated-GGUF/resolve/main/mmproj-F16.gguf' payload\nult-vision-f16.gguf 3aedbce332390ff9c4bac496d76490d8c27e4c86b57bed9039d584853a7bfa78
}
Get-NultDependency 'https://aka.ms/vs/17/release/vc_redist.x64.exe' payload\vc.exe ''
if ($Compact) {
    Get-NultDependency 'https://go.microsoft.com/fwlink/p/?LinkId=2124703' payload\bootstrap.exe ''
    if ((Get-Item payload\bootstrap.exe).Length -gt 10000000) { throw 'Unexpected WebView2 bootstrapper' }
} else {
    Get-NultDependency 'https://go.microsoft.com/fwlink/p/?LinkId=2124701' payload\edge.exe ''
}
$dir=Join-Path $PSScriptRoot $release.tag_name
Expand-Archive $archive -DestinationPath $dir -Force
$engine=Get-ChildItem $dir -Filter llama-server.exe -Recurse | Select-Object -First 1
if (!$engine) {throw 'No llama-server.exe'}
Copy-Item "$($engine.DirectoryName)\*.dll",$engine.FullName -Destination bin -Force
}
Expand-Archive web.zip -DestinationPath web -Force
Copy-Item web\build\native\x64\WebView2Loader.dll,web\lib\net462\Microsoft.Web.WebView2.Core.dll,web\lib\net462\Microsoft.Web.WebView2.WinForms.dll -Destination bin -Force
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $csc /nologo /codepage:65001 /target:winexe /platform:x64 /win32icon:nult.ico /out:bin\Nult.exe /r:bin\Microsoft.Web.WebView2.Core.dll /r:bin\Microsoft.Web.WebView2.WinForms.dll /r:System.Net.Http.dll /r:System.Web.Extensions.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:Microsoft.VisualBasic.dll Nult.cs Chat.cs ChatStorage.cs Settings.cs Engine.cs Downloader.cs
if ($LASTEXITCODE) {throw 'C# compilation failed'}
if ($CompileOnly) { return }
$nsis = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'NSIS\makensis.exe'
if ($Compact) { & $nsis /INPUTCHARSET UTF8 /DCOMPACT glow.nsi } else { & $nsis /INPUTCHARSET UTF8 glow.nsi }
if ($LASTEXITCODE) {throw 'NSIS compilation failed'}

if ($Compact) { & python pack.py $csc --compact } else { & python pack.py $csc }
if ($LASTEXITCODE) {throw 'Offline packaging failed'}
