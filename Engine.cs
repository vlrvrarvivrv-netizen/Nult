using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Windows.Forms;

partial class Nult {
 static readonly Dictionary<string,string> hashes=new Dictionary<string,string>{
  {"Q4_K_M",hash},
  {"Q5_K_M","2512dbc59dfdabfee5e2652d735a7ac54ef65827f6e3211baa4bdfd922e0193b"},
  {"Q6_K","b77b439a7fce1ebb9b7c011f031fc5404bc2d17966fab1c9e301fb31cd83432c"},
  {"Q8_0","b30ecba482b03d9d07cd21e6653b83017115819605af0bcc7719870956037092"}
 };
 string quant="Q4_K_M";
 int context=8192;
 bool flash,gpuVision,cpu;
 string ModelPath(string q){return Path.Combine(folder,q=="Q4_K_M"?"nult-core-v2.gguf":"nult-core-"+q+".gguf");}
 void Configure(Dictionary<string,string> m){
    int n;
    string q=m["text"];
    if(!hashes.ContainsKey(q)||!Int32.TryParse(m["history"],out n)||(n!=8192&&n!=16384&&n!=24576))return;
    if(!File.Exists(ModelPath(q)) && MessageBox.Show("Скачать "+q+" с Hugging Face? До 4,3 ГБ. Текущие веса сохранятся.","Nult",MessageBoxButtons.YesNo)!=DialogResult.Yes){
        Emit("active",new{quant,context,flash,gpuVision,cpu});return;
    }
    quant=q;context=n;flash=m["flash"]=="1";gpuVision=m["vision"]=="1";
    model=ModelPath(q);
    Init();
 }
 void Kill(){try{if(server!=null&&!server.HasExited)server.Kill();}catch{}}

 async Task Start(bool gpu,CancellationToken ct){
 var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();int port=((IPEndPoint)listener.LocalEndpoint).Port;listener.Stop();
 endpoint="http://127.0.0.1:"+port;
 string key=Guid.NewGuid().ToString("N");api.DefaultRequestHeaders.Authorization=new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer",key);
 string dir=Application.StartupPath;
 server=Process.Start(new ProcessStartInfo(Path.Combine(dir,"llama-server.exe"),"-m \""+model+"\" --mmproj \""+projector+"\" "+(gpu&&gpuVision?"":"--no-mmproj-offload ")+(gpu&&flash?"--flash-attn on ":"")+"--alias Nult --host 127.0.0.1 --port "+port+" --api-key "+key+" -c "+context+" -np 1 -ngl "+(gpu?"99":"0")){WorkingDirectory=dir,UseShellExecute=false,CreateNoWindow=true});
 for(int i=0;i<180;i++){await Task.Delay(500,ct);if(server.HasExited)throw new Exception("Движок завершился. Код "+server.ExitCode);try{using(var res=await api.GetAsync(endpoint+"/health",ct))if(res.IsSuccessStatusCode)return;}catch(HttpRequestException){}}
 throw new Exception("Истекло время запуска движка.");}
 async void Init(){
 Kill();ready=false;Mode(true,"Подготовка Nult…");var ct=cancel.Token;
 try{if(!File.Exists(model))await Download(model,url.Replace("Q4_K_M",quant),hashes[quant],"Nult Core",ct);
 if(!File.Exists(projector))await Download(projector,"https://huggingface.co/noctrex/Huihui-Qwen3-VL-4B-Instruct-abliterated-GGUF/resolve/main/mmproj-F16.gguf","3aedbce332390ff9c4bac496d76490d8c27e4c86b57bed9039d584853a7bfa78","Nult Vision",ct);
 ct.ThrowIfCancellationRequested();Status("Запуск модели…");
 bool cpuFallback=false;
 try{await Start(true,ct);}catch{Kill();ct.ThrowIfCancellationRequested();cpuFallback=true;}
 if(cpuFallback){Status("Запуск на процессоре…");await Start(false,ct);}
 cpu=cpuFallback;Emit("active",new{quant,context,flash,gpuVision,cpu});ready=true;Mode(false,cpu?"Локально · CPU":"Локально");}
 catch(Exception e){Kill();Mode(false,ct.IsCancellationRequested?"Остановлено":e.Message);}}
}
