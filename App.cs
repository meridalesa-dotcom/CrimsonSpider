using System;
using System.IO;
using System.Collections.Generic;
using System.Drawing;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;
using System.Runtime.InteropServices;

sealed class ToggleKey : NativeWindow, IDisposable {
    const int Id=1, HotkeyMessage=0x0312;
    const uint Modifiers=0x4000 | 0x0002 | 0x0001; // No repeat, Ctrl, Alt
    readonly Action toggle;
    public readonly bool Registered;
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr window,int id,uint modifiers,uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr window,int id);
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr window,int msg,IntPtr wp,IntPtr lp);
    public ToggleKey(Action action,bool test){
        toggle=action;
        CreateHandle(new CreateParams { Parent=new IntPtr(-3) }); // Message-only window
        Registered=RegisterHotKey(Handle,Id,Modifiers,(uint)Keys.F9);
        if(test && !Registered)Registered=RegisterHotKey(Handle,Id,Modifiers,(uint)Keys.F10);
    }
    protected override void WndProc(ref Message msg){
        if(msg.Msg==HotkeyMessage && msg.WParam.ToInt32()==Id){toggle();return;}
        base.WndProc(ref msg);
    }
    public void TestDispatch(){SendMessage(Handle,HotkeyMessage,new IntPtr(Id),IntPtr.Zero);}
    public void Dispose(){if(Registered)UnregisterHotKey(Handle,Id);DestroyHandle();}
}
sealed class BagCursor : IDisposable {
    [DllImport("Magnification.dll")] static extern bool MagInitialize();
    [DllImport("Magnification.dll")] static extern bool MagUninitialize();
    [DllImport("Magnification.dll")] static extern bool MagShowSystemCursor(bool show);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr w,uint kind);
    bool initialized,hidden,disposed;
    readonly string token=Guid.NewGuid().ToString("N");
    EventWaitHandle armed,done;
    public bool Hidden {get{return hidden;}}
    Process guard;
    static string Name(string token){return @"Local\CrimsonSpider.Cursor."+token;}
    public static bool OnDesktop(Point p){return GetAncestor(Win.WindowFromPoint(p),2)==Win.Desktop();}
    // The guard owns no input hooks. If the overlay is killed while the cursor is
    // suppressed, its process handle signals and the guard restores the cursor.
    public static int Watch(int owner,string token){
        try{
            using(var parent=Process.GetProcessById(owner))
            using(var flag=EventWaitHandle.OpenExisting(Name(token)))
            using(var ready=EventWaitHandle.OpenExisting(Name(token)+".Ready"))
            using(var finished=EventWaitHandle.OpenExisting(Name(token)+".Done")){
                ready.Set();while(!parent.WaitForExit(120)){if(finished.WaitOne(0))return 0;}
                if(flag.WaitOne(0) && MagInitialize()){try{MagShowSystemCursor(true);}finally{MagUninitialize();}}
            }
        }catch(ArgumentException){}catch(WaitHandleCannotBeOpenedException){}
        return 0;
    }
    void EnsureGuard(){
        if(guard!=null && !guard.HasExited)return;
        if(guard!=null)guard.Dispose();
        if(armed==null)armed=new EventWaitHandle(false,EventResetMode.ManualReset,Name(token));
        if(done==null)done=new EventWaitHandle(false,EventResetMode.ManualReset,Name(token)+".Done");
        using(var ready=new EventWaitHandle(false,EventResetMode.ManualReset,Name(token)+".Ready")){
            using(var self=Process.GetCurrentProcess()){
                guard=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"--cursor-guard "+self.Id+" "+token){UseShellExecute=false,CreateNoWindow=true});
            }
            if(!ready.WaitOne(3000))throw new InvalidOperationException("Не удалось включить защиту восстановления курсора.");
        }
    }
    public void SetHidden(bool value){
        if(value==hidden)return;
        if(value){
            if(!initialized){initialized=MagInitialize();if(!initialized)throw new InvalidOperationException("Windows не включила управление видимостью курсора.");}
            EnsureGuard();armed.Set();
            if(!MagShowSystemCursor(false)){armed.Reset();throw new InvalidOperationException("Windows не скрыла курсор.");}
            hidden=true;
        }else if(MagShowSystemCursor(true)){hidden=false;armed.Reset();}
    }
    public void Dispose(){
        if(disposed)return;disposed=true;
        SetHidden(false);
        if(initialized){MagUninitialize();initialized=false;}
        if(done!=null && !hidden){done.Set();if(guard!=null)guard.WaitForExit(2000);}
        if(done!=null)done.Dispose();if(armed!=null)armed.Dispose();if(guard!=null)guard.Dispose();
    }
}
sealed class Scene : ApplicationContext {
    readonly Dictionary<string,Surface> layers=new Dictionary<string,Surface>();
    readonly Ink ink=new Ink();
    readonly BagCursor bagCursor=new BagCursor();
    readonly WinterArt art=new WinterArt();
    readonly WinterWorld world=new WinterWorld(new Random());
    readonly NotifyIcon tray=new NotifyIcon();
    readonly ContextMenuStrip menu=new ContextMenuStrip();
    readonly ToolStripMenuItem mode,standard,hunting,restart,pause;
    readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
    readonly Stopwatch clock=Stopwatch.StartNew();
    readonly EventWaitHandle quit;
    readonly ToggleKey key;
    readonly Icon trayIcon;
    readonly bool smoke;
    readonly string pref=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CrimsonSpider","mode.txt");
    bool above,paused=true;
    double previous,check;
    int drawn;
    string monitor;
    Screen[] screens;
    Rectangle[] workAreas;

    public Scene(bool test,EventWaitHandle stop){
        smoke=test;quit=stop;
        world.Spider.Landed=delegate(V pos){ink.Stamp(pos,world.Now,world.Spider.Size);};
        above=!test && (!File.Exists(pref) || File.ReadAllText(pref).Trim()=="overlay");
        pause=new ToolStripMenuItem("Выпустить паука",null,delegate{Toggle();});
        menu.Items.Add(pause);
        menu.Opening+=delegate{bagCursor.SetHidden(false);};
        var games=new ToolStripMenuItem("Режим");
        standard=new ToolStripMenuItem("Стандартный",null,delegate{ChangeMode(false,false);});
        hunting=new ToolStripMenuItem("Охота за конфетами",null,delegate{ChangeMode(true,false);});
        restart=new ToolStripMenuItem("Начать охоту заново",null,delegate{ChangeMode(true,true);});
        games.DropDownItems.AddRange(new ToolStripItem[]{standard,hunting,new ToolStripSeparator(),restart});
        menu.Items.Add(games);
        mode=new ToolStripMenuItem("Поверх окон",null,delegate{
            above=!above;mode.Checked=above;
            foreach(var layer in layers.Values)layer.Layer(above);
            Directory.CreateDirectory(Path.GetDirectoryName(pref));
            File.WriteAllText(pref,above?"overlay":"desktop");
        });
        mode.Checked=above;menu.Items.Add(mode);
        menu.Items.Add("Выход",null,delegate{ExitThread();});
        using(var stream=typeof(Scene).Assembly.GetManifestResourceStream("tray")){
            using(var icon=new Icon(stream,SystemInformation.SmallIconSize))trayIcon=(Icon)icon.Clone();
        }
        tray.Icon=trayIcon;tray.ContextMenuStrip=menu;
        key=new ToggleKey(Toggle,test);
        pause.ShortcutKeyDisplayString=key.Registered?"Ctrl + Alt + F9":"Сочетание занято";
        SyncMenu();tray.Visible=!test;
        if(!key.Registered && !test)tray.ShowBalloonTip(5000,"Crimson Spider","Ctrl + Alt + F9 недоступно. Используйте «Выпустить паука» в меню значка.",ToolTipIcon.Info);
        world.Settle(Screen.PrimaryScreen.WorkingArea);monitor=Screen.PrimaryScreen.DeviceName;
        timer.Interval=250;timer.Tick+=Frame;previous=clock.Elapsed.TotalSeconds;timer.Start();
        if(test){
            if(layers.Count!=0 || !paused || !key.Registered || world.Hunting)throw new Exception("Startup/hotkey registration");
            key.TestDispatch();if(paused)throw new Exception("Show hotkey");
            key.TestDispatch();if(!paused || world.State!=Home.Retreating)throw new Exception("Retreat hotkey");
            key.TestDispatch();
        }
    }
    void SyncMenu(){
        standard.Checked=!world.Hunting;hunting.Checked=world.Hunting;restart.Enabled=world.Hunting;
        tray.Text="Crimson Spider"+(world.Hunting?" · "+world.Eaten+" / "+CandyField.Goal:"")+
            (key.Registered?" · Ctrl + Alt + F9":" · меню");
    }
    void ChangeMode(bool hunt,bool newRound){
        if(hunt==world.Hunting && !newRound)return;
        bagCursor.SetHidden(false);world.SelectMode(hunt,newRound);ink.Clear();
        var p=Cursor.Position;
        world.Bag.Reset(new V(p.X,p.Y),world.Now);
        previous=clock.Elapsed.TotalSeconds;SyncMenu();
    }
    void Toggle(){
        paused=!paused;pause.Text=paused?"Выпустить паука":"Отправить в паутинку";
        if(paused){
            bagCursor.SetHidden(false);
            Screen home=Array.Find(Screen.AllScreens,delegate(Screen s){return s.DeviceName==monitor;})??Screen.PrimaryScreen;
            monitor=home.DeviceName;world.Retreat(home.WorkingArea);
        }else{
            Point p=Cursor.Position;var active=Screen.FromPoint(p);
            if(monitor!=active.DeviceName)ink.Clear();
            monitor=active.DeviceName;
            world.Resume(new V(p.X,p.Y),active.Bounds);
            previous=clock.Elapsed.TotalSeconds;
        }
        check=0;
        timer.Interval=30;
    }
    void RefreshScreens(){
        screens=Screen.AllScreens;workAreas=new Rectangle[screens.Length];
        for(int i=0;i<screens.Length;i++){
            // Exclude the taskbar from candy placement; snow covers the whole display.
            Rectangle r=screens[i].WorkingArea;
            workAreas[i]=r.Width>0 && r.Height>0?r:screens[i].Bounds;
        }
        var removed=new List<string>();
        foreach(var name in layers.Keys)
            if(!Array.Exists(screens,delegate(Screen screen){return screen.DeviceName==name;}))removed.Add(name);
        foreach(var name in removed){layers[name].Dispose();layers.Remove(name);}
    }
    void Frame(object sender,EventArgs e){
        if(quit.WaitOne(0)){ExitThread();return;}
        double now=clock.Elapsed.TotalSeconds,dt=now-previous;previous=now;
        if(paused){RestFrame(now,dt);if(smoke)CheckRest();return;}
        var p=Cursor.Position;var active=Screen.FromPoint(p);V cursor=new V(p.X,p.Y);
        bool crossed=monitor!=active.DeviceName;
        bool reapply=now>=check || crossed || screens==null;
        if(reapply){RefreshScreens();check=now+1.5;}
        if(reapply && !world.Hauling && Array.IndexOf(workAreas,world.DenArea)<0)world.MoveDen(Screen.PrimaryScreen.WorkingArea);
        if(crossed){if(!world.Hauling)world.Arrive(cursor,active.Bounds);monitor=active.DeviceName;}
        int score=world.Eaten;
        world.Tick(cursor,active.Bounds,workAreas,dt);ink.Advance(world.Spider);
        if(score!=world.Eaten)SyncMenu();
        for(int i=0;i<screens.Length;i++){
            var screen=screens[i];Surface layer;
            bool fresh=!layers.TryGetValue(screen.DeviceName,out layer);
            if(fresh){layer=new Surface();layers.Add(screen.DeviceName,layer);}
            layer.Fade=255;
            layer.PaintWorld(world,ink,art,screen.Bounds,workAreas[i],screen.DeviceName==monitor);
            if(fresh)layer.Show();
            if(fresh||reapply)layer.Layer(above);
        }
        if(smoke && drawn==10){
            world.Bag.Reset(cursor,world.Now-12);
            world.Bag.Update(cursor,active.Bounds,world.Now-1.1,0);
            world.Bag.Update(cursor,active.Bounds,world.Now,1.1);
        }
        bool enclosed=world.Bag.Phase==GiftPhase.Tied ||
            (world.Bag.Phase==GiftPhase.Wrapping && world.Bag.PhaseAge(world.Now)>.48);
        bagCursor.SetHidden(enclosed && !menu.Visible && (above || BagCursor.OnDesktop(p)));
        if(smoke)CheckLiveFrame(p);
    }
    // Off duty the spider walks to its web, then both fade out and leave the screen empty.
    void RestFrame(double now,double dt){
        bool reapply=now>=check || screens==null;
        if(reapply){RefreshScreens();check=now+1.5;}
        var home=Array.Find(screens,delegate(Screen s){return s.DeviceName==monitor;});
        if(home==null || home.WorkingArea!=world.DenArea){
            // The home display was removed or resized: move the web with it.
            if(home==null)home=Screen.PrimaryScreen;
            monitor=home.DeviceName;world.Settle(home.WorkingArea);ink.Clear();
        }
        world.Rest(dt);ink.Advance(world.Spider);
        double shown=world.Visibility;
        if(shown<=0){
            if(layers.Count>0){ClearLayers();ink.Clear();}
            timer.Interval=250;return;
        }
        var other=new List<string>();
        foreach(var name in layers.Keys)if(name!=home.DeviceName)other.Add(name);
        foreach(var name in other){layers[name].Dispose();layers.Remove(name);}
        Surface layer;
        bool fresh=!layers.TryGetValue(home.DeviceName,out layer);
        if(fresh){layer=new Surface();layers.Add(home.DeviceName,layer);}
        layer.Fade=(byte)(255*shown);
        layer.PaintWorld(world,ink,art,home.Bounds,home.WorkingArea,true);
        if(fresh)layer.Show();
        if(fresh||reapply)layer.Layer(above);
        timer.Interval=30;
    }
    void CheckRest(){
        if(drawn<18 || world.State!=Home.Resting || world.Visibility>0)return;
        if(layers.Count!=0)throw new Exception("Something still visible while inactive");
        if((world.Spider.Center-Den.Hub(world.DenArea)).Length>3 || world.Spider.Size>Spider.DenSize+.01)throw new Exception("Spider did not reach the web");
        ExitThread();
    }
    void CheckLiveFrame(Point p){
        drawn++;
        if(drawn==3){
            if(layers.Count!=screens.Length || trayIcon.Width<16)throw new Exception("Display layers or tray icon");
            hunting.PerformClick();
            if(!world.Hunting || world.Eaten!=0 || world.Spider.Size!=Spider.SmallSize)throw new Exception("Hunt menu");
        }
        if(drawn==6){restart.PerformClick();standard.PerformClick();if(world.Hunting||world.Spider.Size!=Spider.FullSize)throw new Exception("Standard menu");}
        if(drawn==9){
            if(Win.Desktop()==IntPtr.Zero)throw new Exception("Desktop check");
            above=true;
            foreach(var layer in layers.Values){if(!layer.Layer(true))throw new Exception("Overlay layer");}
        }
        if(drawn==11){if(!bagCursor.Hidden)throw new Exception("Bag cursor not suppressed");world.Bag.Reset(new V(p.X,p.Y),world.Now);}
        if(drawn==12){if(bagCursor.Hidden)throw new Exception("Cursor not restored");foreach(var layer in layers.Values)if(Win.WindowFromPoint(p)==layer.Handle)throw new Exception("Input check");}
        if(drawn==18){
            key.TestDispatch();if(!paused || world.State!=Home.Retreating)throw new Exception("Retreat to the web");
        }
    }
    void ClearLayers(){foreach(var layer in layers.Values)layer.Dispose();layers.Clear();}
    protected override void ExitThreadCore(){bagCursor.SetHidden(false);timer.Stop();tray.Visible=false;ClearLayers();base.ExitThreadCore();}
    protected override void Dispose(bool disposing){
        if(disposing){bagCursor.Dispose();key.Dispose();timer.Dispose();tray.Dispose();trayIcon.Dispose();menu.Dispose();ClearLayers();art.Dispose();ink.Dispose();}
        base.Dispose(disposing);
    }
}
static class Program {
    [STAThread]static int Main(string[] args){
        int owner;Guid token;
        if(args.Length==3 && args[0]=="--cursor-guard" && int.TryParse(args[1],out owner) && Guid.TryParseExact(args[2],"N",out token))return BagCursor.Watch(owner,args[2]);
        bool smoke=Array.IndexOf(args,"--smoke")>=0;
        string suffix=smoke?".QA":"";
        try{
            try{Win.SetProcessDpiAwarenessContext(new IntPtr(-4));}catch(EntryPointNotFoundException){Win.SetProcessDPIAware();}
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            Application.EnableVisualStyles();
            bool first;
            using(var mutex=new Mutex(true,@"Local\CrimsonSpider.App"+suffix,out first)){
                if(!first)return 0;
                using(var stop=new EventWaitHandle(false,EventResetMode.ManualReset,@"Local\CrimsonSpider.Stop"+suffix)){
                    stop.Reset();
                    if(smoke)SceneTests.Run();
                    using(var scene=new Scene(smoke,stop))Application.Run(scene);
                }
            }return 0;
        }catch(Exception e){if(smoke)Console.Error.WriteLine(e);else MessageBox.Show(e.Message,"Crimson Spider");return 1;}
    }
}
