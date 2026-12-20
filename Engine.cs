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
  {"IQ3_XS","07e7d4e3cccc53cd4d407e0fa836162e35f4f234727097f75ea28664304b621e"},
  {C7,"98266f7c5ada4873f0a4d117e9fd61f374d1b136542a0f613cb63e4535607a89"},
  {C14,"2946d28c9e1bb2bcae6d42e8678863a31775df6f740315c7d7e6d6b6411f5937"},
  {"Q4_K_M",hash},
  {"Q5_K_M","2512dbc59dfdabfee5e2652d735a7ac54ef65827f6e3211baa4bdfd922e0193b"},
  {"Q6_K","b77b439a7fce1ebb9b7c011f031fc5404bc2d17966fab1c9e301fb31cd83432c"},
  {"Q8_0","b30ecba482b03d9d07cd21e6653b83017115819605af0bcc7719870956037092"}
 };
 const string C7="Coder-7B",C14="Coder-14B";
 const string draftHash="f9007c4976d90b1ed5aa624de5d0f70a72afbdea887bc4dbcd48070258812558";
 const string projHash="3aedbce332390ff9c4bac496d76490d8c27e4c86b57bed9039d584853a7bfa78";
 bool coder {get{return quant==C7||quant==C14;}}
 bool draft,kv,vision;
 bool restarting;
 string DraftPath {get{return Path.Combine(folder,"nult-draft-05.gguf");}}
 static string CoderURL(string size,string suffix){
    var name="Qwen2.5-Coder-"+size+"B-Instruct";
    return "https://huggingface.co/bartowski/"+name+"-GGUF/resolve/main/"+name+"-"+suffix+".gguf";
 }
 string Source(){
    if(quant==C7)return CoderURL("7","Q5_K_M");
    if(quant==C14)return CoderURL("14","Q4_K_M");
    return url.Replace("Q4_K_M",quant);
 }
 string quant="Q4_K_M";
 int context=8192;
 bool flash,gpuVision,cpu;
 string ModelPath(string q){return Path.Combine(folder,q=="Q4_K_M"?"nult-core-v2.gguf":"nult-core-"+q+".gguf");}
 void Active(){
    Emit("active",new{quant,context,flash,gpuVision,cpu,vision,draft,kv,coder});
 }
 void Configure(Dictionary<string,string> m){
    int n;
    string q=m["text"];
    if(!hashes.ContainsKey(q)||!Int32.TryParse(m["history"],out n)||(n!=8192&&n!=16384&&n!=24576))return;
    bool isCode=q==C7||q==C14;
    bool wantDraft=isCode&&m["draft"]=="1", wantVision=!isCode&&m["projector"]=="1";
    string missing="";
    if(!File.Exists(ModelPath(q)))missing+=q+(q==C14?" (8,99 ГБ)":q==C7?" (5,44 ГБ)":" (до 4,3 ГБ)")+"\n";
    if(wantDraft&&!File.Exists(DraftPath))missing+="Draft (531 МБ)\n";
    if(wantVision&&!File.Exists(projector))missing+="Vision (836 МБ)\n";
    if(missing.Length>0&&MessageBox.Show("Скачать с Hugging Face?\n"+missing+"Уже установленные модели сохранятся.","Nult",MessageBoxButtons.YesNo)!=DialogResult.Yes){
        Active();return;
    }
    quant=q;context=n;flash=m["flash"]=="1";gpuVision=m["vision"]=="1";
    draft=wantDraft;kv=m["kv"]=="1";vision=wantVision;model=ModelPath(q);
    Init();
 }
 void Kill(){
    var old=server;server=null;
    if(old==null)return;
    try{if(!old.HasExited){old.Kill();old.WaitForExit(3000);}}catch(InvalidOperationException){}
    catch(System.ComponentModel.Win32Exception){}finally{old.Dispose();}
 }
 void Watch(){
    var running=server;
    running.Exited+=delegate{
       if(IsDisposed||!IsHandleCreated)return;
       try{BeginInvoke(new Action(delegate{
          if(IsDisposed||server!=running||busy||!ready)return;
          ready=false;
          if(restarting){Mode(false,"Сбой движка. Нажми «Повторить».");return;}
          restarting=true;Init();
       }));}catch(InvalidOperationException){}
    };
    running.EnableRaisingEvents=true;
 }
 async Task Start(bool gpu,CancellationToken ct){
 var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();int port=((IPEndPoint)listener.LocalEndpoint).Port;listener.Stop();
 endpoint="http://127.0.0.1:"+port;
 string key=Guid.NewGuid().ToString("N");api.DefaultRequestHeaders.Authorization=new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer",key);
 string dir=Application.StartupPath;
 string options=vision?" --mmproj \""+projector+"\" "+(gpu&&gpuVision?"":"--no-mmproj-offload "):" ";
 if(gpu&&(flash||kv))options+="--flash-attn on ";
 if(gpu&&kv)options+="--cache-type-k q8_0 --cache-type-v q8_0 ";
 if(gpu&&draft)options+="--spec-type draft-simple -md \""+DraftPath+"\" ";
 string args="-m \""+model+"\""+options+"--alias Nult --host 127.0.0.1 --port "+port+" --api-key "+key+" -c "+context+" -np 1 -ngl "+(gpu?"99":"0");
 server=Process.Start(new ProcessStartInfo(Path.Combine(dir,"llama-server.exe"),args){WorkingDirectory=dir,UseShellExecute=false,CreateNoWindow=true});
 for(int i=0;i<180;i++){await Task.Delay(500,ct);if(server.HasExited)throw new Exception("Движок завершился. Код "+server.ExitCode);try{using(var res=await api.GetAsync(endpoint+"/health",ct))if(res.IsSuccessStatusCode)return;}catch(HttpRequestException){}}
 throw new Exception("Истекло время запуска движка.");}
 async void Init(){
 Kill();ready=false;Mode(true,"Подготовка Nult…");var ct=cancel.Token;
 try{if(!File.Exists(model))await Download(model,Source(),hashes[quant],"Nult Core",ct);
 if(draft&&!File.Exists(DraftPath))await Download(DraftPath,CoderURL("0.5","Q8_0"),draftHash,"Draft",ct);
 if(vision&&!File.Exists(projector))await Download(projector,"https://huggingface.co/noctrex/Huihui-Qwen3-VL-4B-Instruct-abliterated-GGUF/resolve/main/mmproj-F16.gguf",projHash,"Nult Vision",ct);
 ct.ThrowIfCancellationRequested();Status("Запуск модели…");
 bool cpuFallback=false;
 try{await Start(true,ct);}catch{Kill();ct.ThrowIfCancellationRequested();cpuFallback=true;}
 if(cpuFallback&&(draft||kv||flash||gpuVision)){
    draft=kv=flash=gpuVision=false;
    Status("Повторный запуск без экспериментальных параметров…");
    try{await Start(true,ct);cpuFallback=false;}catch{Kill();ct.ThrowIfCancellationRequested();}
 }
 if(cpuFallback){Status("Запуск на процессоре…");await Start(false,ct);}
 cpu=cpuFallback;
 try{File.WriteAllText(Path.Combine(folder,"model-21.txt"),quant);}catch(IOException){}catch(UnauthorizedAccessException){}
 Log("ready "+quant+" "+context+(cpu?" CPU":" GPU requested"));
 Active();ready=true;Watch();Mode(false,cpu?"Локально · CPU":"Локально");}
 catch(Exception e){Kill();Log("startup "+e.GetType().Name);Mode(false,ct.IsCancellationRequested?"Остановлено":e.Message);}
 }
 void Log(string message){
    try{
      var f=Path.Combine(folder,"engine.log");
      if(File.Exists(f)&&new FileInfo(f).Length>524288){
        if(File.Exists(f+".1"))File.Delete(f+".1");
        File.Move(f,f+".1");
      }
      File.AppendAllText(f,DateTime.UtcNow.ToString("o")+" "+message+Environment.NewLine);
    }catch(IOException){}catch(UnauthorizedAccessException){}}
}
