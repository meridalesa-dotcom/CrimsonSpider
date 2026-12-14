using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

static class Win {
    [StructLayout(LayoutKind.Sequential)]public struct BI {public int size,w,h;public short planes,bits;public int compression,bytes,x,y,used,important;}
    [StructLayout(LayoutKind.Sequential,Pack=1)]public struct Blend {public byte op,flags,alpha,format;}
    [DllImport("user32")]public static extern bool SetProcessDpiAwarenessContext(IntPtr c);
    [DllImport("user32")]public static extern bool SetProcessDPIAware();
    [DllImport("user32")]public static extern IntPtr GetDC(IntPtr w);
    [DllImport("user32")]public static extern int ReleaseDC(IntPtr w,IntPtr dc);
    [DllImport("gdi32")]public static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32")]public static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32")]public static extern IntPtr CreateDIBSection(IntPtr dc,ref BI b,uint usage,out IntPtr bits,IntPtr section,uint offset);
    [DllImport("gdi32")]public static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
    [DllImport("gdi32")]public static extern bool DeleteObject(IntPtr obj);
    [DllImport("user32",SetLastError=true)]public static extern bool UpdateLayeredWindow(IntPtr w,IntPtr dest,ref Point p,ref Size size,IntPtr src,ref Point zero,int key,ref Blend blend,int flags);
    [DllImport("user32")]public static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string cls,string title);
    [DllImport("user32")]public static extern IntPtr GetWindow(IntPtr w,int cmd);
    [DllImport("user32")]public static extern bool SetWindowPos(IntPtr w,IntPtr after,int x,int y,int width,int height,uint flags);
    [DllImport("user32")]public static extern IntPtr WindowFromPoint(Point p);
    public delegate bool EnumProc(IntPtr w,IntPtr l);
    [DllImport("user32")]static extern bool EnumWindows(EnumProc cb,IntPtr p);
    public static IntPtr Desktop(){IntPtr host=IntPtr.Zero;EnumWindows(delegate(IntPtr w,IntPtr unused){if(FindWindowEx(w,IntPtr.Zero,"SHELLDLL_DefView",null)==IntPtr.Zero)return true;host=w;return false;},IntPtr.Zero);return host;}
}
sealed class Surface:Form {
    IntPtr dc,dib,old;Bitmap pixels;Graphics graphics;
    public Surface(){AutoScaleMode=AutoScaleMode.None;FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;Bounds=new Rectangle(-20000,-20000,1,1);}
    void ReleaseBuffer(){
        if(graphics!=null){graphics.Dispose();graphics=null;}if(pixels!=null){pixels.Dispose();pixels=null;}
        if(old!=IntPtr.Zero){Win.SelectObject(dc,old);old=IntPtr.Zero;}
        if(dib!=IntPtr.Zero){Win.DeleteObject(dib);dib=IntPtr.Zero;}if(dc!=IntPtr.Zero){Win.DeleteDC(dc);dc=IntPtr.Zero;}
    }
    void EnsureBuffer(Size needed){
        if(pixels!=null && pixels.Size==needed)return;
        int w=needed.Width,h=needed.Height;
        ReleaseBuffer();IntPtr screen=Win.GetDC(IntPtr.Zero);
        try{
            dc=Win.CreateCompatibleDC(screen);var bi=new Win.BI{size=40,w=w,h=-h,planes=1,bits=32};
            IntPtr data;dib=Win.CreateDIBSection(screen,ref bi,0,out data,IntPtr.Zero,0);
            if(dib==IntPtr.Zero||dc==IntPtr.Zero)throw new Exception("Не удалось создать графический слой.");
            old=Win.SelectObject(dc,dib);pixels=new Bitmap(w,h,w*4,PixelFormat.Format32bppPArgb,data);graphics=Graphics.FromImage(pixels);
        }finally{Win.ReleaseDC(IntPtr.Zero,screen);}
    }
    protected override bool ShowWithoutActivation{get{return true;}}
    protected override CreateParams CreateParams{get{var cp=base.CreateParams;cp.ExStyle|=0x80000|0x20|0x80|0x08000000;return cp;}}
    protected override void WndProc(ref Message m){if(m.Msg==0x84){m.Result=new IntPtr(-1);return;}base.WndProc(ref m);}
    bool isFront;
    public byte Fade=255;

    public bool Layer(bool front){
        if(front){isFront=Win.SetWindowPos(Handle,new IntPtr(-1),0,0,0,0,0x13);return isFront;}
        if(isFront){Win.SetWindowPos(Handle,new IntPtr(-2),0,0,0,0,0x13);isFront=false;}
        IntPtr host=Win.Desktop();if(host==IntPtr.Zero){Win.SetWindowPos(Handle,new IntPtr(1),0,0,0,0,0x13);return false;}
        IntPtr prev=Win.GetWindow(host,3);return prev==Handle||Win.SetWindowPos(Handle,prev,0,0,0,0,0x13);
    }
    public void PaintWorld(WinterWorld world,Ink ink,WinterArt art,Rectangle bounds,Rectangle work,bool active){
        Point p=bounds.Location,zero=Point.Empty;Size size=bounds.Size;
        EnsureBuffer(size);graphics.ResetTransform();graphics.PageUnit=GraphicsUnit.Pixel;
        graphics.Clear(Color.Transparent);graphics.TranslateTransform(-p.X,-p.Y);
        if(world.State==Home.Out){
            art.Background(graphics,world,bounds);
            Den.Draw(graphics,world.DenArea,world.SagAt,world.Sag,world.Now);
            ink.Draw(graphics,world.Spider,bounds);
            art.Foreground(graphics,world,bounds,work,active);
            ink.DrawFangs(graphics,world.Spider);
        }else{
            graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            Den.Draw(graphics,world.DenArea,world.SagAt,world.Sag,world.Now);
            ink.Draw(graphics,world.Spider,bounds);
        }
        graphics.Flush(System.Drawing.Drawing2D.FlushIntention.Sync);
        var blend=new Win.Blend{alpha=Fade,format=1};
        if(!Win.UpdateLayeredWindow(Handle,IntPtr.Zero,ref p,ref size,dc,ref zero,0,ref blend,2))throw new System.ComponentModel.Win32Exception();
    }
    protected override void Dispose(bool disposing){if(disposing)ReleaseBuffer();base.Dispose(disposing);}
}
