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
 async Task<int> Count(string value,CancellationToken ct){
    using(var body=new StringContent(json.Serialize(new{content=value,add_special=false}),Encoding.UTF8,"application/json"))
    using(var r=await api.PostAsync(endpoint+"/tokenize",body,ct)){
        r.EnsureSuccessStatusCode();
        var obj=(Dictionary<string,object>)json.DeserializeObject(await r.Content.ReadAsStringAsync());
        return ((object[])obj["tokens"]).Length;
    }
 }
 async Task<List<Msg>> History(string q,bool image,CancellationToken ct){
    var result=new List<Msg>{new Msg{role="user",content=q}};
    int available=context-256-(image?2048:0)-await Count(selected.system,ct)-await Count(q,ct);
    if(available<384)throw new Exception("Не хватает контекста. Сократи запрос или выбери 16K.");
    outputLimit=Math.Min(2048,available/(review?2:1));
    int budget=available-outputLimit*(review?2:1);
    int omitted=msgs.Count;
    for(int i=msgs.Count-2;i>=0;i-=2){
       int size=32+await Count(msgs[i].content,ct)+await Count(msgs[i+1].content,ct);
       if(size>budget)break;
       budget-=size;result.Insert(0,msgs[i+1]);result.Insert(0,msgs[i]);omitted=i;
    }
    if(omitted>0 && budget>128){
       var brief=new StringBuilder("Выдержки из предыдущих сообщений, только для справки:\n");
       for(int i=Math.Max(0,omitted-8);i<omitted;i++){
          string item=msgs[i].content.Trim();
          int end=Math.Min(100,item.Length);
          if(end>0 && Char.IsHighSurrogate(item[end-1]))end--;
          brief.Append(msgs[i].role).Append(": ").Append(item,0,end).Append("\n");
       }
       string excerpt=brief.ToString();
       if(await Count(excerpt,ct)<budget)result[0]=new Msg{role="user",content=excerpt+"\n"+result[0].content};
    }
    result.Insert(0,new Msg{role="system",content=selected.system});
    return result;
 }
 int outputLimit=2048;
 async void Speed(){
    Mode(true,"Тест скорости…");
    var ct=cancel.Token;
    try{
       var clock=Stopwatch.StartNew();
       outputLimit=64;
       string answer=await Generate(new List<object>{new Msg{role="user",content="Перечисли числа от 1 до 90 через запятую."}},false,ct,clock);
       clock.Stop();
       int n=await Count(answer,ct);
       Emit("speed",String.Format("{0} токенов за {1:F1} с · {2:F1} ток/с с учётом запроса",n,clock.Elapsed.TotalSeconds,n/Math.Max(.001,clock.Elapsed.TotalSeconds)));
    }catch(Exception ex){Emit("speed",ct.IsCancellationRequested?"Остановлено":ex.Message);}
    finally{ready=server!=null&&!server.HasExited;Mode(false,ready?"Локально":"Движок остановлен");}
 }
 async void Ask(string q,string image){
 if(server==null||server.HasExited){ready=false;Emit("error","Перезапусти модель");Mode(false,"Движок остановлен");return;}
 Mode(true,String.IsNullOrEmpty(image)?"Nult отвечает…":"Nult анализирует изображение…");var ct=cancel.Token;
 try{
 var clock=Stopwatch.StartNew();
 var list=await History(q,!String.IsNullOrEmpty(image),ct);
 var messages=new List<object>(list);
 if(!String.IsNullOrEmpty(image)){
   if(!vision)throw new Exception("Включи Vision в настройках модели 4B и повтори запрос.");
   if(image.Length>4000000 || !image.StartsWith("data:image/jpeg;base64,",StringComparison.Ordinal))throw new Exception("Неверное изображение");
   messages[messages.Count-1]=new{role="user",content=new object[]{
      new{type="image_url",image_url=new{url=image}},new{type="text",text=q}
   }};
 }
 string answer;
 if(review){
    Status("Готовлю черновик…");
    var draft=await Generate(messages,false,ct,clock);
    messages.Add(new Msg{role="assistant",content=draft});
    messages.Add(new Msg{role="user",content="Проверь черновик на ошибки, совместимость и граничные случаи. Верни полный исправленный ответ в исходном формате. Не утверждай, что запускал тесты."});
    Status("Проверяю код…");
    answer=await Generate(messages,true,ct,clock);
 }else answer=await Generate(messages,true,ct,clock);
 restarting=false;Emit("done",answer);Mode(false,cpu?"Локально · CPU":"Локально");
 }catch(Exception e){Emit("error",ct.IsCancellationRequested?"Остановлено":e.Message);ready=server!=null&&!server.HasExited;Mode(false,ready?"Локально":"Движок остановлен");}}

 async Task<string> Generate(List<object> messages,bool visible,CancellationToken ct,Stopwatch clock){
 string answer="";
 var data=new StringContent(json.Serialize(new{model="Nult",messages=messages,temperature=temperature,top_p=topP,top_k=topK,cache_prompt=cache,max_tokens=outputLimit,stream=true}),Encoding.UTF8,"application/json");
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
