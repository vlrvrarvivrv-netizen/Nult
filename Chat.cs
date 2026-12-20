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
partial class Nult {
 async void Ask(string q,string image){
 if(server==null||server.HasExited){ready=false;Emit("error","Перезапусти модель");Mode(false,"Движок остановлен");return;}
 Mode(true,String.IsNullOrEmpty(image)?"Nult отвечает…":"Nult анализирует изображение…");var ct=cancel.Token;
 try{
 var user=new Msg{role="user",content=q};var list=new List<Msg>{user};int len=q.Length;
 int omitted=msgs.Count;
 for(int i=msgs.Count-2;i>=0;i-=2){
    len+=msgs[i].content.Length+msgs[i+1].content.Length+40;
    if(len>context-(review?2304:1024))break;
    list.Insert(0,msgs[i+1]);list.Insert(0,msgs[i]);omitted=i;
 }
 if(omitted>0){
    var brief=new StringBuilder("Из более ранних сообщений (выдержки):");
    for(int i=Math.Max(0,omitted-6);i<omitted;i++){
        string item=msgs[i].content.Trim();
        int end=Math.Min(120,item.Length);
        if(end>0 && Char.IsHighSurrogate(item[end-1]))end--;
        brief.Append("\n").Append(msgs[i].role).Append(": ").Append(item,0,end);
    }
    list.Insert(0,new Msg{role="assistant",content=brief.ToString()});
 }
 list.Insert(0,new Msg{role="system",content=selected.system});
 var messages=new List<object>(list);
 if(!String.IsNullOrEmpty(image)){
   if(image.Length>4000000 || !image.StartsWith("data:image/jpeg;base64,",StringComparison.Ordinal))throw new Exception("Неверное изображение");
   messages[messages.Count-1]=new{role="user",content=new object[]{
      new{type="image_url",image_url=new{url=image}},new{type="text",text=q}
   }};
 }
 var clock=Stopwatch.StartNew();
 string answer;
 if(review){
    Status("Готовлю черновик…");
    var draft=await Generate(messages,false,ct,clock);
    messages.Add(new Msg{role="assistant",content=draft});
    messages.Add(new Msg{role="user",content="Проверь черновик на ошибки, совместимость и граничные случаи. Верни полный исправленный ответ в исходном формате. Не утверждай, что запускал тесты."});
    Status("Проверяю код…");
    answer=await Generate(messages,true,ct,clock);
 }else answer=await Generate(messages,true,ct,clock);
 Emit("done",answer);Mode(false,cpu?"Локально · CPU":"Локально");
 }catch(Exception e){Emit("error",ct.IsCancellationRequested?"Остановлено":e.Message);ready=!server.HasExited;Mode(false,ready?"Локально":"Движок остановлен");}}

 async Task<string> Generate(List<object> messages,bool visible,CancellationToken ct,Stopwatch clock){
 string answer="";
 var data=new StringContent(json.Serialize(new{model="Nult",messages=messages,temperature=temperature,top_p=topP,top_k=topK,cache_prompt=cache,max_tokens=2048,stream=true}),Encoding.UTF8,"application/json");
 using(var res=await api.SendAsync(new HttpRequestMessage(HttpMethod.Post,endpoint+"/v1/chat/completions"){Content=data},HttpCompletionOption.ResponseHeadersRead,ct)){
 if(!res.IsSuccessStatusCode)throw new Exception("Ошибка движка HTTP "+(int)res.StatusCode+". Сократи запрос или измени контекст.");
 using(ct.Register(()=>res.Dispose()))
 using(var rd=new StreamReader(await res.Content.ReadAsStreamAsync())){
 bool complete=false;string line;while((line=await rd.ReadLineAsync())!=null){ct.ThrowIfCancellationRequested();if(line.TrimEnd()=="data: [DONE]"){complete=true;break;}if(!line.StartsWith("data: "))continue;
 var obj=(Dictionary<string,object>)json.DeserializeObject(line.Substring(6));if(!obj.ContainsKey("choices")||((object[])obj["choices"]).Length==0)continue;var choice=(Dictionary<string,object>)((object[])obj["choices"])[0];var delta=(Dictionary<string,object>)choice["delta"];if(delta.ContainsKey("content")){string t=delta["content"] as string;if(t!=null){if(visible&&answer.Length==0&&t.Length>0)Emit("ttft",clock.ElapsedMilliseconds);answer+=t;if(visible)Emit("token",t);}}}
 ct.ThrowIfCancellationRequested();
 if(!complete)throw new EndOfStreamException("Связь прервалась. Отправь запрос ещё раз.");
 }}
 if(answer=="")throw new Exception("Пустой ответ.");
 return answer;
 }
}
