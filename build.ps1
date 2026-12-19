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
$ProgressPreference='SilentlyContinue'
$release=Invoke-RestMethod 'https://api.github.com/repos/ggml-org/llama.cpp/releases/latest'
$asset=$release.assets | Where-Object { $_.name -match '^llama-b[0-9]+-bin-win-vulkan-x64\.zip
Get-NultDependency 'https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/1.0.2903.40/microsoft.web.webview2.1.0.2903.40.nupkg' web.zip ef128016dd1e51c59178c827ed5b8aa3322c57afa8675d930f8109505542ad74
Get-NultDependency 'https://aka.ms/vs/17/release/vc_redist.x64.exe' vc.exe ''
Get-NultDependency 'https://go.microsoft.com/fwlink/p/?LinkId=2124703' edge.exe ''
$dir=Join-Path $PSScriptRoot $release.tag_name
Expand-Archive $archive -DestinationPath $dir -Force
$engine=Get-ChildItem $dir -Filter llama-server.exe -Recurse | Select-Object -First 1
if (!$engine) {throw 'No llama-server.exe'}
Copy-Item "$($engine.DirectoryName)\*.dll",$engine.FullName -Destination bin -Force
Expand-Archive web.zip -DestinationPath web -Force
Copy-Item web\build\native\x64\WebView2Loader.dll,web\lib\net462\Microsoft.Web.WebView2.Core.dll,web\lib\net462\Microsoft.Web.WebView2.WinForms.dll -Destination bin -Force
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $csc /nologo /codepage:65001 /target:winexe /platform:x64 /win32icon:nult.ico /out:bin\Nult.exe /r:bin\Microsoft.Web.WebView2.Core.dll /r:bin\Microsoft.Web.WebView2.WinForms.dll /r:System.Net.Http.dll /r:System.Web.Extensions.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll Nult.cs
if ($LASTEXITCODE) {throw 'C# compilation failed'}
$nsis = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'NSIS\makensis.exe'
& $nsis /INPUTCHARSET UTF8 glow.nsi
if ($LASTEXITCODE) {throw 'NSIS compilation failed'}
 } | Select-Object -First 1
if (!$asset -or $asset.digest -notmatch '^sha256:[a-f0-9]{64}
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
) {throw 'Missing Vulkan x64 release or digest'}
$archive=$asset.name
Get-NultDependency $asset.browser_download_url $archive ($asset.digest.Substring(7))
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
