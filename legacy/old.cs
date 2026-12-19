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
 const string url="https://huggingface.co/bartowski/Qwen2.5-Coder-3B-Instruct-abliterated-GGUF/resolve/main/Qwen2.5-Coder-3B-Instruct-abliterated-Q4_K_M.gguf";
 const string hash="d5c108dfbdac44c738e45a84d5624716cfb8522d1410f46a7108167ee4bd0cac";
 const string prompt="Ты Nult, локальный ИИ-помощник по программированию. Когда спрашивают, кто ты или как тебя зовут, отвечай: «Я Nult». По умолчанию говори по-русски. Давай точный рабочий код и объясняй его. Не утверждай, что запускал код или менял файлы. Тебе доступен только текст чата.";
 string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NultData");
 string model,endpoint,history;
 Process server;
 HttpClient api=new HttpClient(new HttpClientHandler{UseProxy=false}){Timeout=TimeSpan.FromMinutes(10)};
 JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=16000000};
 public class Msg {public string role{get;set;} public string content{get;set;}}
 List<Msg> msgs=new List<Msg>();
 Color mint=Color.FromArgb(115,232,194),panel=Color.FromArgb(34,37,43);
 Label state=new Label();
 RichTextBox chat=new RichTextBox();
 TextBox input=new TextBox();
 Button send,reset,attach;
 CancellationTokenSource cancel;
 bool ready,busy;
 Button Btn(string label,int w,EventHandler fn){
 var b=new Button{Text=label,Width=w,Height=41,BackColor=panel,ForeColor=Color.White,FlatStyle=FlatStyle.Flat};
 b.FlatAppearance.BorderSize=0;b.Click+=fn;return b;}
 Nult(){
 Directory.CreateDirectory(folder);model=Path.Combine(folder,"coder.gguf");history=Path.Combine(folder,"chat.json");
 Text="Nult";Size=new Size(1000,740);MinimumSize=new Size(720,520);StartPosition=FormStartPosition.CenterScreen;
 Font=new Font("Segoe UI",11);BackColor=Color.FromArgb(20,22,26);ForeColor=Color.White;Padding=new Padding(24,16,24,18);
 var top=new FlowLayoutPanel{Dock=DockStyle.Top,Height=58};
 top.Controls.Add(new Label{Text="Nult",Font=new Font("Segoe UI",19,FontStyle.Bold),ForeColor=mint,Width=108,Height=46});
 top.Controls.Add(reset=Btn("Новый чат",130,delegate{if(msgs.Count>0 && MessageBox.Show("Очистить историю текущего чата?","Nult",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;msgs.Clear();Save();Render();}));
 top.Controls.Add(attach=Btn("+  Вставить файл",175,delegate{using(var d=new OpenFileDialog{Filter="Текст и код|*.txt;*.cs;*.cpp;*.h;*.py;*.js;*.lua;*.json;*.md;*.html;*.ts;*.css;*.hpp;*.c|Все файлы|*.*"})if(d.ShowDialog()==DialogResult.OK)try{if(new FileInfo(d.FileName).Length>20000)throw new Exception("Выбери файл до 20 КБ.");input.AppendText("\r\n"+Path.GetFileName(d.FileName)+"\r\n"+File.ReadAllText(d.FileName));}catch(Exception e){MessageBox.Show(e.Message);}}));
 top.Controls.Add(new Label{Text="Qwen2.5 Coder  •  3B",Width=200,Height=40,TextAlign=ContentAlignment.MiddleRight,ForeColor=Color.Silver});
 state.Dock=DockStyle.Bottom;state.Height=40;state.TextAlign=ContentAlignment.MiddleLeft;state.ForeColor=mint;
 var bottom=new Panel{Dock=DockStyle.Bottom,Height=92,BackColor=panel,Padding=new Padding(13)};
 input.Multiline=true;input.Dock=DockStyle.Fill;input.BackColor=panel;input.ForeColor=Color.White;input.BorderStyle=BorderStyle.None;input.ScrollBars=ScrollBars.Vertical;
 send=Btn("Отправить",132,delegate{if(busy){cancel.Cancel();return;}if(ready)Ask();else Init();});send.Dock=DockStyle.Right;send.BackColor=mint;send.ForeColor=Color.Black;
 input.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter&&!e.Shift){e.SuppressKeyPress=true;if(!busy&&ready)Ask();}};
 bottom.Controls.Add(input);bottom.Controls.Add(send);
 chat.Dock=DockStyle.Fill;chat.ReadOnly=true;chat.BackColor=BackColor;chat.ForeColor=Color.White;chat.BorderStyle=BorderStyle.None;chat.DetectUrls=false;
 Controls.Add(chat);Controls.Add(state);Controls.Add(bottom);Controls.Add(top);
 Shown+=delegate{try{if(File.Exists(history))msgs=json.Deserialize<List<Msg>>(File.ReadAllText(history))??new List<Msg>();}catch{}Render();Init();};
 FormClosing+=delegate{if(cancel!=null)cancel.Cancel();Kill();};
 }
 void Kill(){try{if(server!=null&&!server.HasExited)server.Kill();}catch{}}
 void Add(string s,bool accent=false){chat.Select(chat.TextLength,0);chat.SelectionColor=accent?mint:Color.WhiteSmoke;chat.AppendText(s);chat.ScrollToCaret();}
 void Header(string role){Add(role=="user"?"\nВЫ\n":"\nNULT\n",true);}
 void Render(){chat.Clear();if(msgs.Count==0)Add("\nЧем помочь?\n\nЗадай вопрос или вставь код из файла.\n");foreach(var m in msgs){Header(m.role);Add(m.content+"\n");}}
 void Save(){try{File.WriteAllText(history,json.Serialize(msgs));}catch(Exception e){MessageBox.Show(e.Message);}}
 void Mode(bool b,string s){busy=b;state.Text=s;send.Text=b?"Остановить":ready?"Отправить":"Повторить";reset.Enabled=attach.Enabled=!b;if(b)cancel=new CancellationTokenSource();else input.Focus();}
 async Task Download(CancellationToken ct){
 string tmp=model+".part";
 using(var client=new HttpClient{Timeout=TimeSpan.FromHours(3)})
 using(var r=await client.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,ct)){
 r.EnsureSuccessStatusCode();
 using(var stream=await r.Content.ReadAsStreamAsync())
 using(var file=File.Create(tmp)){
 byte[] buf=new byte[262144];int n;long last=-1;
 while((n=await stream.ReadAsync(buf,0,buf.Length,ct))>0){await file.WriteAsync(buf,0,n,ct);long mb=file.Position/1000000;if(mb!=last){last=mb;state.Text="Загрузка модели   "+mb+" / 1930 МБ";}}
 }}
 state.Text="Проверяю SHA-256…";
 bool valid=await Task.Run(()=>{using(var sha=SHA256.Create())using(var f=File.OpenRead(tmp))return BitConverter.ToString(sha.ComputeHash(f)).Replace("-","").ToLowerInvariant()==hash;});
 if(!valid){File.Delete(tmp);throw new Exception("Ошибка проверки файла модели. Повтори загрузку.");}
 File.Move(tmp,model);
 }
 async Task Start(bool gpu,CancellationToken ct){
 var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();int port=((IPEndPoint)listener.LocalEndpoint).Port;listener.Stop();
 endpoint="http://127.0.0.1:"+port;
 string key=Guid.NewGuid().ToString("N");api.DefaultRequestHeaders.Authorization=new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer",key);
 string dir=Application.StartupPath;
 server=Process.Start(new ProcessStartInfo(Path.Combine(dir,"llama-server.exe"),"-m \""+model+"\" --host 127.0.0.1 --port "+port+" --api-key "+key+" -c 8192 -np 1 -ngl "+(gpu?"99":"0")){WorkingDirectory=dir,UseShellExecute=false,CreateNoWindow=true});
 for(int i=0;i<180;i++){await Task.Delay(500,ct);if(server.HasExited)throw new Exception("Движок завершился. Код "+server.ExitCode);try{using(var res=await api.GetAsync(endpoint+"/health",ct))if(res.IsSuccessStatusCode)return;}catch(HttpRequestException){}}
 throw new Exception("Истекло время запуска движка.");}
 async void Init(){
 Kill();ready=false;Mode(true,"Подготовка Nult…");var ct=cancel.Token;
 try{if(!File.Exists(model))await Download(ct);ct.ThrowIfCancellationRequested();state.Text="Запуск модели…";
 try{await Start(true,ct);}catch{Kill();ct.ThrowIfCancellationRequested();state.Text="Запуск на процессоре…";await Start(false,ct);}
 ready=true;Mode(false,"●  Локально     Enter — отправить     Shift + Enter — новая строка");}
 catch(Exception e){Kill();Mode(false,ct.IsCancellationRequested?"Остановлено":e.Message);}}
 async void Ask(){
 string q=input.Text.Trim();if(q=="")return;if(q.Length>6000){state.Text="Сократи сообщение до 6000 символов.";return;}
 if(server.HasExited){Init();return;}
 Mode(true,"Nult отвечает…");var ct=cancel.Token;input.Clear();
 var user=new Msg{role="user",content=q};var list=new List<Msg>{user};int len=q.Length;
 for(int i=msgs.Count-2;i>=0;i-=2){len+=msgs[i].content.Length+msgs[i+1].content.Length+40;if(len>8000)break;list.Insert(0,msgs[i+1]);list.Insert(0,msgs[i]);}
 list.Insert(0,new Msg{role="system",content=prompt});Header("user");Add(q+"\n");Header("assistant");string answer="";
 try{
 var data=new StringContent(json.Serialize(new{model="Nult",messages=list,temperature=0.35,max_tokens=2048,stream=true}),Encoding.UTF8,"application/json");
 using(var res=await api.SendAsync(new HttpRequestMessage(HttpMethod.Post,endpoint+"/v1/chat/completions"){Content=data},HttpCompletionOption.ResponseHeadersRead,ct)){
 if(!res.IsSuccessStatusCode)throw new Exception(await res.Content.ReadAsStringAsync());
 using(ct.Register(()=>res.Dispose()))
 using(var rd=new StreamReader(await res.Content.ReadAsStreamAsync())){
 string line;while((line=await rd.ReadLineAsync())!=null){ct.ThrowIfCancellationRequested();if(line=="data: [DONE]")break;if(!line.StartsWith("data: "))continue;
 var obj=(Dictionary<string,object>)json.DeserializeObject(line.Substring(6));if(!obj.ContainsKey("choices")||((object[])obj["choices"]).Length==0)continue;var choice=(Dictionary<string,object>)((object[])obj["choices"])[0];var delta=(Dictionary<string,object>)choice["delta"];if(delta.ContainsKey("content")){string t=delta["content"] as string;if(t!=null){answer+=t;Add(t);}}}
 }}
 if(answer=="")throw new Exception("Пустой ответ.");Add("\n");msgs.Add(user);msgs.Add(new Msg{role="assistant",content=answer});Save();Mode(false,"●  Локально   •   История сохранена на этом ПК");
 }catch(Exception e){input.Text=q;Add("\n"+(ct.IsCancellationRequested?"Остановлено":e.Message)+"\n",true);ready=!server.HasExited;Mode(false,"Запрос возвращён в поле ввода.");}}
 [STAThread]static void Main(){bool first;using(var m=new Mutex(true,"Local\\NultChatV1",out first)){if(!first){MessageBox.Show("Nult уже запущен.");return;}ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;Application.EnableVisualStyles();Application.Run(new Nult());}}
}
