using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using System.Security.Cryptography;
class Nult:Form {
 const string url="https://huggingface.co/noctrex/Huihui-Qwen3-VL-4B-Instruct-abliterated-GGUF/resolve/main/Huihui-Qwen3-VL-4B-Instruct-abliterated-Q4_K_M.gguf";
 const string hash="9789bbc02e77bf3b9cfe7b54a6b212a1e8904ffc77df61243353a05fcb203167";
 const string prompt="Ты Nult, локальный ИИ-помощник по программированию. Когда спрашивают, кто ты или как тебя зовут, отвечай: «Я Nult». По умолчанию говори по-русски. Специализируйся на коде, алгоритмах, логике и математике. Проверяй граничные случаи, различай факты и предположения. Давай точный рабочий код и объясняй его без лишних нравоучений. Не утверждай, что запускал код или менял файлы. Анализируй приложенные изображения и ошибки на скриншотах. Если текст неразборчив, скажи об этом. Не выдумывай результаты тестов.";
 string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NultData");
 double temperature=0.25,topP=0.9;
 string projector,model,endpoint,history;
 Process server;
 HttpClient api=new HttpClient(new HttpClientHandler{UseProxy=false}){Timeout=TimeSpan.FromMinutes(10)};
 JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=16000000};
 public class Msg {public string role{get;set;} public string content{get;set;}}
 List<Msg> msgs=new List<Msg>();

 Microsoft.Web.WebView2.WinForms.WebView2 web=new Microsoft.Web.WebView2.WinForms.WebView2();
 CancellationTokenSource cancel;
 bool ready,busy;
 void Emit(string type,object data){if(!IsDisposed&&web.CoreWebView2!=null)web.CoreWebView2.PostWebMessageAsJson(json.Serialize(new{type,data}));}
 void Status(string text){Emit("status",text);}
 void Mode(bool b,string text){busy=b;if(b)cancel=new CancellationTokenSource();Emit("mode",new{busy,ready,text});}

 [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool ReleaseCapture();
 [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
 void ToggleSize(){WindowState=WindowState==FormWindowState.Maximized?FormWindowState.Normal:FormWindowState.Maximized;}
 protected override void WndProc(ref Message m){
 base.WndProc(ref m);
 if(m.Msg==0x84 && WindowState==FormWindowState.Normal){
 var p=PointToClient(Cursor.Position);
 int x=p.X<6?1:p.X>=ClientSize.Width-6?2:0;
 int y=p.Y<6?1:p.Y>=ClientSize.Height-6?2:0;
 if(x+y>0)m.Result=(IntPtr)(y==1?12+x:y==2?15+x:9+x);
 }}
 Nult(){
 FormBorderStyle=FormBorderStyle.None;Padding=new Padding(6);
 MaximizedBounds=Screen.FromControl(this).WorkingArea;
 Resize+=delegate{Padding=new Padding(WindowState==FormWindowState.Maximized?0:6);};
 LocationChanged+=delegate{if(WindowState==FormWindowState.Normal){var r=Screen.FromControl(this).WorkingArea;if(r!=MaximizedBounds)MaximizedBounds=r;}};

 Text="Nult";Size=new Size(1270,830);MinimumSize=new Size(800,550);StartPosition=FormStartPosition.CenterScreen;
 BackColor=Color.FromArgb(15,16,21);web.DefaultBackgroundColor=BackColor;
 Directory.CreateDirectory(folder);model=Path.Combine(folder,"nult-core-v2.gguf");projector=Path.Combine(folder,"nult-vision-f16.gguf");history=Path.Combine(folder,"chats-v2.json");
 Controls.Add(web);web.Dock=DockStyle.Fill;
 FormClosing+=delegate{if(cancel!=null)cancel.Cancel();Kill();};
 Shown+=async delegate{try{
 var env=await Microsoft.Web.WebView2.Core.CoreWebView2Environment.CreateAsync(null,Path.Combine(folder,"view"));
 await web.EnsureCoreWebView2Async(env);
 var core=web.CoreWebView2;
 core.Settings.AreDevToolsEnabled=false;core.Settings.AreDefaultContextMenusEnabled=false;core.Settings.IsZoomControlEnabled=false;
 core.NewWindowRequested+=(o,e)=>e.Handled=true;
 core.NavigationStarting+=(o,e)=>{if(!e.Uri.StartsWith("data:text/html")&&e.Uri!="about:blank")e.Cancel=true;};
 core.WebMessageReceived+=(o,e)=>{try{
 var m=json.Deserialize<Dictionary<string,string>>(e.WebMessageAsJson);
 switch(m["op"]){
 case "min":WindowState=FormWindowState.Minimized;break;
 case "max":ToggleSize();break;
 case "quit":BeginInvoke(new Action(Close));break;
 case "drag":if(WindowState==FormWindowState.Normal){ReleaseCapture();SendMessage(Handle,0xA1,(IntPtr)2,IntPtr.Zero);}break;
 case "load":
 try{if(File.Exists(history))Emit("history",File.ReadAllText(history));
 else if(File.Exists(Path.Combine(folder,"chat.json")))Emit("legacy",File.ReadAllText(Path.Combine(folder,"chat.json")));
 }catch(IOException){Emit("history","");break;}
 catch(UnauthorizedAccessException){Emit("history","");break;}
 if(!busy)Init();break;
 case "save":ChatStorage.Save(history,m["text"]);break;
 case "retry":if(!busy)Init();break;
 case "stop":if(busy)cancel.Cancel();break;
 case "settings":
 double t,p; if(double.TryParse(m["text"],System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out t)&&!double.IsNaN(t))temperature=Math.Max(0,Math.Min(2,t));
 if(double.TryParse(m["history"],System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out p)&&!double.IsNaN(p))topP=Math.Max(0.05,Math.Min(1,p));break;
 case "ask":if(ready&&!busy){msgs=json.Deserialize<List<Msg>>(m["history"]);Ask(m["text"],m.ContainsKey("image")?m["image"]:"");}break;
 }
 }catch(Exception ex){Emit("error",ex.Message);}};
 core.NavigateToString(File.ReadAllText(Path.Combine(Application.StartupPath,"ui.html")));
 }catch(Exception e){MessageBox.Show("Для Nult требуется Microsoft Edge WebView2. "+e.Message);Close();}};
 }
 void Kill(){try{if(server!=null&&!server.HasExited)server.Kill();}catch{}}

 async Task Download(string target,string source,string digest,string label,CancellationToken ct){
 string tmp=target+".part";
 using(var client=new HttpClient{Timeout=TimeSpan.FromHours(3)})
 using(var r=await client.GetAsync(source,HttpCompletionOption.ResponseHeadersRead,ct)){
 r.EnsureSuccessStatusCode();
 using(var stream=await r.Content.ReadAsStreamAsync())
 using(var file=File.Create(tmp)){
 byte[] buf=new byte[262144];int n;long last=-1;
 while((n=await stream.ReadAsync(buf,0,buf.Length,ct))>0){await file.WriteAsync(buf,0,n,ct);long mb=file.Position/1000000;if(mb!=last){last=mb;Status(label+"   "+mb+" МБ");}}
 }}
 Status("Проверяю SHA-256…");
 bool valid=await Task.Run(()=>{using(var sha=SHA256.Create())using(var f=File.OpenRead(tmp))return BitConverter.ToString(sha.ComputeHash(f)).Replace("-","").ToLowerInvariant()==digest;});
 if(!valid){File.Delete(tmp);throw new Exception("Ошибка проверки файла модели. Повтори загрузку.");}
 ct.ThrowIfCancellationRequested();File.Move(tmp,target);
 }
 async Task Start(bool gpu,CancellationToken ct){
 var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();int port=((IPEndPoint)listener.LocalEndpoint).Port;listener.Stop();
 endpoint="http://127.0.0.1:"+port;
 string key=Guid.NewGuid().ToString("N");api.DefaultRequestHeaders.Authorization=new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer",key);
 string dir=Application.StartupPath;
 server=Process.Start(new ProcessStartInfo(Path.Combine(dir,"llama-server.exe"),"-m \""+model+"\" --mmproj \""+projector+"\" --no-mmproj-offload --alias Nult --host 127.0.0.1 --port "+port+" --api-key "+key+" -c 8192 -np 1 -ngl "+(gpu?"99":"0")){WorkingDirectory=dir,UseShellExecute=false,CreateNoWindow=true});
 for(int i=0;i<180;i++){await Task.Delay(500,ct);if(server.HasExited)throw new Exception("Движок завершился. Код "+server.ExitCode);try{using(var res=await api.GetAsync(endpoint+"/health",ct))if(res.IsSuccessStatusCode)return;}catch(HttpRequestException){}}
 throw new Exception("Истекло время запуска движка.");}
 async void Init(){
 Kill();ready=false;Mode(true,"Подготовка Nult…");var ct=cancel.Token;
 try{if(!File.Exists(model))await Download(model,url,hash,"Nult Core",ct);
 if(!File.Exists(projector))await Download(projector,"https://huggingface.co/noctrex/Huihui-Qwen3-VL-4B-Instruct-abliterated-GGUF/resolve/main/mmproj-F16.gguf","3aedbce332390ff9c4bac496d76490d8c27e4c86b57bed9039d584853a7bfa78","Nult Vision",ct);
 ct.ThrowIfCancellationRequested();Status("Запуск модели…");
 bool cpuFallback=false;
 try{await Start(true,ct);}catch{Kill();ct.ThrowIfCancellationRequested();cpuFallback=true;}
 if(cpuFallback){Status("Запуск на процессоре…");await Start(false,ct);}
 ready=true;Mode(false,"Локально");}
 catch(Exception e){Kill();Mode(false,ct.IsCancellationRequested?"Остановлено":e.Message);}}
 async void Ask(string q,string image){
 if(server==null||server.HasExited){ready=false;Emit("error","Перезапусти модель");Mode(false,"Движок остановлен");return;}
 Mode(true,String.IsNullOrEmpty(image)?"Nult отвечает…":"Nult анализирует изображение…");var ct=cancel.Token;
 try{
 var user=new Msg{role="user",content=q};var list=new List<Msg>{user};int len=q.Length;
 for(int i=msgs.Count-2;i>=0;i-=2){len+=msgs[i].content.Length+msgs[i+1].content.Length+40;if(len>8000)break;list.Insert(0,msgs[i+1]);list.Insert(0,msgs[i]);}
 list.Insert(0,new Msg{role="system",content=prompt});string answer="";
 var messages=new List<object>(list);
 if(!String.IsNullOrEmpty(image)){
   if(image.Length>4000000 || !image.StartsWith("data:image/jpeg;base64,",StringComparison.Ordinal))throw new Exception("Неверное изображение");
   messages[messages.Count-1]=new{role="user",content=new object[]{
      new{type="image_url",image_url=new{url=image}},new{type="text",text=q}
   }};
 }
 var data=new StringContent(json.Serialize(new{model="Nult",messages=messages,temperature=temperature,top_p=topP,max_tokens=2048,stream=true}),Encoding.UTF8,"application/json");
 using(var res=await api.SendAsync(new HttpRequestMessage(HttpMethod.Post,endpoint+"/v1/chat/completions"){Content=data},HttpCompletionOption.ResponseHeadersRead,ct)){
 if(!res.IsSuccessStatusCode)throw new Exception(await res.Content.ReadAsStringAsync());
 using(ct.Register(()=>res.Dispose()))
 using(var rd=new StreamReader(await res.Content.ReadAsStreamAsync())){
 bool complete=false;string line;while((line=await rd.ReadLineAsync())!=null){ct.ThrowIfCancellationRequested();if(line.TrimEnd()=="data: [DONE]"){complete=true;break;}if(!line.StartsWith("data: "))continue;
 var obj=(Dictionary<string,object>)json.DeserializeObject(line.Substring(6));if(!obj.ContainsKey("choices")||((object[])obj["choices"]).Length==0)continue;var choice=(Dictionary<string,object>)((object[])obj["choices"])[0];var delta=(Dictionary<string,object>)choice["delta"];if(delta.ContainsKey("content")){string t=delta["content"] as string;if(t!=null){answer+=t;Emit("token",t);}}}
 ct.ThrowIfCancellationRequested();
 if(!complete)throw new EndOfStreamException("Связь прервалась. Отправь запрос ещё раз.");
 }}
 if(answer=="")throw new Exception("Пустой ответ.");Emit("done",answer);Mode(false,"Локально");
 }catch(Exception e){Emit("error",ct.IsCancellationRequested?"Остановлено":e.Message);ready=!server.HasExited;Mode(false,ready?"Локально":"Движок остановлен");}}
 [STAThread]static void Main(){bool first;using(var m=new Mutex(true,"Local\\NultChatV1",out first)){if(!first){MessageBox.Show("Nult уже запущен.");return;}ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;Application.EnableVisualStyles();Application.Run(new Nult());}}
}
