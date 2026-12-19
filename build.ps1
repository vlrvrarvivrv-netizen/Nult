$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
function Get-NultDependency($url,$file,$hash) {
    if (!(Test-Path $file)) { Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $file }
    if ($hash -and (Get-FileHash $file).Hash -ne $hash) { throw "Invalid SHA256: $file" }
    if (!$hash) {
        $sig = Get-AuthenticodeSignature $file
        if ($sig.Status -ne 'Valid' -or $sig.SignerCertificate.Subject -notmatch 'Microsoft Corporation') { throw "Invalid Microsoft signature: $file" }
    }
}
Get-NultDependency 'https://github.com/ggml-org/llama.cpp/releases/download/b6500/llama-b6500-bin-win-vulkan-x64.zip' runtime.zip d485ce9cdda9967d2b27a054bb7e16b57a56a332a4b54b2f02964b95ee591548
Get-NultDependency 'https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/1.0.2903.40/microsoft.web.webview2.1.0.2903.40.nupkg' web.zip ef128016dd1e51c59178c827ed5b8aa3322c57afa8675d930f8109505542ad74
Get-NultDependency 'https://aka.ms/vs/17/release/vc_redist.x64.exe' vc.exe ''
Get-NultDependency 'https://go.microsoft.com/fwlink/p/?LinkId=2124703' edge.exe ''
Expand-Archive runtime.zip -DestinationPath runtime -Force
Expand-Archive web.zip -DestinationPath web -Force
Copy-Item runtime\*.dll,runtime\llama-server.exe,web\build\native\x64\WebView2Loader.dll,web\lib\net462\Microsoft.Web.WebView2.Core.dll,web\lib\net462\Microsoft.Web.WebView2.WinForms.dll -Destination bin -Force
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $csc /nologo /codepage:65001 /target:winexe /platform:x64 /win32icon:nult.ico /out:bin\Nult.exe /r:bin\Microsoft.Web.WebView2.Core.dll /r:bin\Microsoft.Web.WebView2.WinForms.dll /r:System.Net.Http.dll /r:System.Web.Extensions.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll Nult.cs
if ($LASTEXITCODE) {throw 'C# compilation failed'}
$nsis = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'NSIS\makensis.exe'
& $nsis /INPUTCHARSET UTF8 glow.nsi
if ($LASTEXITCODE) {throw 'NSIS compilation failed'}
