using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;
using Microsoft.Win32;

public class Profile {
    public string system {get;set;}
    public double temperature {get;set;}
    public double top_p {get;set;}
    public int top_k {get;set;}
    public static Dictionary<string,Profile> Read(string path) {
        var map=new JavaScriptSerializer().Deserialize<Dictionary<string,Profile>>(File.ReadAllText(path));
        foreach(string k in new[]{"code","logic","dialog"}) {
            Profile p=map[k];
            if(String.IsNullOrWhiteSpace(p.system)||p.system.Length>4000||
               !(p.temperature>=0 && p.temperature<=2 && p.top_p>0 && p.top_p<=1 && p.top_k>=20 && p.top_k<=40))
                throw new InvalidDataException("profiles.json: "+k);
        }
        return map;
    }
}
static class Hardware {
    public static object Read() {
        long vram=0,ram=0;
        try {
            ram=(long)new Microsoft.VisualBasic.Devices.ComputerInfo().TotalPhysicalMemory;
            using(var root=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}")) {
                if(root!=null) foreach(var id in root.GetSubKeyNames()) {
                    int n;
                    if(!Int32.TryParse(id,out n))continue;
                    using(var k=root.OpenSubKey(id)){
                        if(k==null)continue;
                        object value=k.GetValue("HardwareInformation.qwMemorySize");
                        if(value is long)vram=Math.Max(vram,(long)value);
                        var bytes=value as byte[];
                        if(bytes!=null && bytes.Length==8)vram=Math.Max(vram,BitConverter.ToInt64(bytes,0));
                    }
                }
            }
        }catch(Exception){ /* Registry values are optional. Unknown is reported as zero. */ }
        return new{ram=ram>>20,vram=vram>>20};
    }
}
