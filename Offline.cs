using System;
using System.IO;
using System.Windows.Forms;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Threading.Tasks;

class Offline : Form {
    ProgressBar bar = new ProgressBar {Dock=DockStyle.Bottom, Maximum=1000};
    Label note = new Label {Dock=DockStyle.Fill,Text="Проверка файлов Nult…"};
    string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NultData");
    string[] names={"nult-core-v2.gguf","nult-vision-f16.gguf","Install.exe"};
    long total,done;
    Offline(){
        Text="Nult Core 2.0 · Автономная установка";
        Width=470;Height=130;StartPosition=FormStartPosition.CenterScreen;
        ControlBox=false;FormBorderStyle=FormBorderStyle.FixedDialog;
        Padding=new Padding(16);Controls.Add(note);Controls.Add(bar);
        Shown+=async delegate{
            string work=Path.Combine(Path.GetTempPath(),"Nult-"+Guid.NewGuid().ToString("N"));
            try{
                Directory.CreateDirectory(work);
                Directory.CreateDirectory(folder);
                await Task.Run(()=>Extract(work));
                Hide();
                using(var process=Process.Start(new ProcessStartInfo(Path.Combine(work,names[2])){UseShellExecute=false,WorkingDirectory=work})){
                    await Task.Run(()=>process.WaitForExit());
                    Environment.ExitCode=process.ExitCode;
                }
            }catch(Exception ex){Environment.ExitCode=1;MessageBox.Show(ex.Message,"Nult");}
            finally{try{File.Delete(Path.Combine(work,names[2]));Directory.Delete(work);}catch(IOException){}Close();}
        };
    }
    void Extract(string work){
        using(var src=File.OpenRead(Application.ExecutablePath)){
            foreach(long n in Bundle.Sizes)total+=n;
            if(src.Length<=total)throw new InvalidDataException("Неполный установщик");
            src.Position=src.Length-total;
            byte[] buf=new byte[1048576];
            for(int i=0;i<3;i++){
                string target=Path.Combine(i==2?work:folder,names[i]);
                string part=target+"."+Guid.NewGuid().ToString("N")+".tmp";
                try{
                    using(var sha=SHA256.Create()){
                        using(var dst=new FileStream(part,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                            long left=Bundle.Sizes[i];
                            while(left>0){
                                int n=src.Read(buf,0,(int)Math.Min(left,buf.Length));
                                if(n==0)throw new EndOfStreamException();
                                dst.Write(buf,0,n);sha.TransformBlock(buf,0,n,buf,0);
                                left-=n;done+=n;
                                if(left==0||done%8388608==0)Invoke(new Action(()=>{bar.Value=(int)(1000*done/total);note.Text=names[i]+"   "+bar.Value/10+"%";}));
                            }
                        }
                        sha.TransformFinalBlock(buf,0,0);
                        if(BitConverter.ToString(sha.Hash).Replace("-","").ToLowerInvariant()!=Bundle.Hashes[i])
                            throw new InvalidDataException("Ошибка SHA-256 "+names[i]);
                    }
                    if(File.Exists(target))File.Replace(part,target,null);else File.Move(part,target);
                }finally{File.Delete(part);}
            }
        }
    }
    [STAThread] static void Main(){
        Application.EnableVisualStyles();
        if(MessageBox.Show("Распаковать Nult Core и Vision в локальную папку NultData и запустить мастер установки? Закройте Nult и освободите 6 ГБ. Существующие файлы модели v2 будут заменены.","Nult 2.0",MessageBoxButtons.YesNo)==DialogResult.Yes)
            Application.Run(new Offline());
    }
}