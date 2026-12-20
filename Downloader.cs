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
 async Task Download(string target,string source,string digest,string label,CancellationToken ct){
 string tmp=target+".part";
 try{
 using(var client=new HttpClient{Timeout=TimeSpan.FromHours(3)})
 using(var r=await client.GetAsync(source,HttpCompletionOption.ResponseHeadersRead,ct)){
 r.EnsureSuccessStatusCode();
 var length=r.Content.Headers.ContentLength;
 if(length.HasValue&&new DriveInfo(Path.GetPathRoot(target)).AvailableFreeSpace<length.Value+100000000)
    throw new IOException("Недостаточно места. Освободи место на диске и нажми «Повторить»." );
 using(var stream=await r.Content.ReadAsStreamAsync())
 using(var file=File.Create(tmp)){
 byte[] buf=new byte[262144];int n;long last=-1;
 while((n=await stream.ReadAsync(buf,0,buf.Length,ct))>0){await file.WriteAsync(buf,0,n,ct);long mb=file.Position/1000000;if(mb!=last){last=mb;Status(label+"   "+mb+" МБ"+(length.HasValue&&length.Value>0?" · "+(file.Position*100/length.Value)+"%":""));}}
 }}
 Status("Проверяю SHA-256…");
 bool valid=await Task.Run(()=>{using(var sha=SHA256.Create())using(var f=File.OpenRead(tmp))return BitConverter.ToString(sha.ComputeHash(f)).Replace("-","").ToLowerInvariant()==digest;});
 if(!valid){File.Delete(tmp);throw new Exception("Ошибка проверки файла модели. Повтори загрузку.");}
 ct.ThrowIfCancellationRequested();File.Move(tmp,target);
 }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
}
