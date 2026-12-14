using System;
using System.IO;
using System.Reflection;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

static class Setup {
    static void Extract(string name,string path){
        string temp=path+".new";using(var input=Assembly.GetExecutingAssembly().GetManifestResourceStream(name))using(var file=new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None)){input.CopyTo(file);}
        if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
    }
    [STAThread]static int Main(string[] args){
        bool qa=Array.IndexOf(args,"--verify")>=0;
        try{
            using(var installLock=new Mutex(false,@"Local\CrimsonSpider.Setup")){
            if(!installLock.WaitOne(0))return 1;
            var dir=qa?Path.Combine(Path.GetTempPath(),"CrimsonSpiderQA-"+Guid.NewGuid().ToString("N")):Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CrimsonSpider");
            Directory.CreateDirectory(dir);string exe=Path.Combine(dir,"CrimsonSpider.exe");string remove=Path.Combine(dir,"Remove.ps1");
            if(!qa){
                EventWaitHandle ev;if(EventWaitHandle.TryOpenExisting(@"Local\CrimsonSpider.Stop",out ev)){using(ev)ev.Set();}
                foreach(var p in Process.GetProcessesByName("CrimsonSpider"))using(p){try{if(String.Equals(p.MainModule.FileName,exe,StringComparison.OrdinalIgnoreCase)&&!p.WaitForExit(5000))throw new IOException("Закройте Crimson Spider через меню в трее и повторите установку.");}catch(InvalidOperationException){}}
            }
            Extract("app",exe);Extract("remove",remove);
            if(qa){using(var p=Process.Start(exe,"--smoke")){if(!p.WaitForExit(20000)||p.ExitCode!=0)return 2;}File.Delete(exe);File.Delete(remove);Directory.Delete(dir);return 0;}
            using(var run=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))run.SetValue("CrimsonSpider","\""+exe+"\"");
            using(var entry=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\CrimsonSpider")){
                entry.SetValue("DisplayName","Crimson Spider");entry.SetValue("DisplayVersion","1.9");entry.SetValue("DisplayIcon",exe);
                entry.SetValue("UninstallString","powershell.exe -NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File \""+remove+"\"");
            }
            Process.Start(exe);
            if(Array.IndexOf(args,"--quiet")<0)MessageBox.Show("Приложение установлено. Нажмите Ctrl + Alt + F9, чтобы показать или скрыть паука. Пока паук не вызван, на экране ничего нет; после вызова в правом верхнем углу висит его паутинка. Выбор режима — правой кнопкой по паучку в новогодней шапке возле часов.","Crimson Spider");
            }return 0;
        }catch(Exception e){if(!qa)MessageBox.Show(e.Message,"Crimson Spider");return 1;}
    }
}
