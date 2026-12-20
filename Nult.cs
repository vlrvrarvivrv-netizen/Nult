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
partial class Nult:Form {
 const string url="https://huggingface.co/noctrex/Huihui-Qwen3-VL-4B-Instruct-abliterated-GGUF/resolve/main/Huihui-Qwen3-VL-4B-Instruct-abliterated-Q4_K_M.gguf";
 const string hash="9789bbc02e77bf3b9cfe7b54a6b212a1e8904ffc77df61243353a05fcb203167";
 Dictionary<string,Profile> profiles;
 Profile selected;
 int topK=20;
 bool cache=true,review;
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
 void Mode(bool b,string text){busy=b;if(b){if(cancel!=null)cancel.Dispose();cancel=new CancellationTokenSource();}Emit("mode",new{busy,ready,text});}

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
 if(!File.Exists(model)&&File.Exists(ModelPath("IQ3_XS"))){quant="IQ3_XS";model=ModelPath(quant);}
 try{
    var last=File.ReadAllText(Path.Combine(folder,"model-21.txt")).Trim();
    if(hashes.ContainsKey(last)&&File.Exists(ModelPath(last))){quant=last;model=ModelPath(last);}
 }catch(IOException){}catch(UnauthorizedAccessException){}
 vision=!coder&&File.Exists(projector);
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
 case "speed":if(ready&&!busy)Speed();break;
 case "configure":if(!busy)Configure(m);break;
 case "load":
 try{profiles=Profile.Read(Path.Combine(Application.StartupPath,"profiles.json"));}
 catch(Exception){Status("Проверь profiles.json и перезапусти Nult.");break;}
 selected=profiles["code"];
 Emit("profiles",profiles);Emit("hardware",Hardware.Read());if(!File.Exists(Path.Combine(folder,"model-21.txt")))Emit("welcome",true);
 try{if(File.Exists(history))Emit("history",File.ReadAllText(history));
 else if(File.Exists(Path.Combine(folder,"chat.json")))Emit("legacy",File.ReadAllText(Path.Combine(folder,"chat.json")));
 }catch(IOException){Emit("history","");break;}
 catch(UnauthorizedAccessException){Emit("history","");break;}
 if(!busy)Init();break;
 case "save":ChatStorage.Save(history,m["text"]);break;
 case "retry":if(!busy){restarting=false;Init();}break;
 case "stop":if(busy)cancel.Cancel();break;
 case "settings":
 selected=profiles[m["profile"]];
 review=m["profile"]=="code" && m["review"]=="1";
 cache=m["cache"]=="1";
 topK=Math.Max(20,Math.Min(40,Int32.Parse(m["k"])));
 double t,p; if(double.TryParse(m["text"],System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out t)&&!double.IsNaN(t))temperature=Math.Max(0,Math.Min(2,t));
 if(double.TryParse(m["history"],System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out p)&&!double.IsNaN(p))topP=Math.Max(0.05,Math.Min(1,p));break;
 case "ask":if(ready&&!busy){msgs=json.Deserialize<List<Msg>>(m["history"]);Ask(m["text"],m.ContainsKey("image")?m["image"]:"");}break;
 }
 }catch(Exception ex){Emit("error",ex.Message);}};
 core.NavigateToString(File.ReadAllText(Path.Combine(Application.StartupPath,"ui.html")));
 }catch(Exception e){MessageBox.Show("Для Nult требуется Microsoft Edge WebView2. "+e.Message);Close();}};
 }
 [STAThread]static void Main(){bool first;using(var m=new Mutex(true,"Local\\NultChatV1",out first)){if(!first){MessageBox.Show("Nult уже запущен.");return;}ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;Application.EnableVisualStyles();Application.Run(new Nult());}}
}
