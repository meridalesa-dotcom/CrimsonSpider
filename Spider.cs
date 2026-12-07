using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

struct V {
    public double X, Y;
    public V(double x, double y) { X=x; Y=y; }
    public static V operator +(V a,V b) { return new V(a.X+b.X,a.Y+b.Y); }
    public static V operator -(V a,V b) { return new V(a.X-b.X,a.Y-b.Y); }
    public static V operator *(V a,double n) { return new V(a.X*n,a.Y*n); }
    public double Length { get { return Math.Sqrt(X*X+Y*Y); } }
    public double Dot(V other) { return X*other.X+Y*other.Y; }
    public PointF P { get { return new PointF((float)X,(float)Y); } }
}

// Positions, motion speeds and planted toes are in desktop pixels, including on monitors
// left of the primary display. Size scales the anatomy only; growth never rescales the world.
sealed class Spider {
    public const double SmallSize=.575, FullSize=4.5;
    public V Center;
    public double Heading, Time;
    public double Size {get; private set;}
    public double MaxSpeed {get; private set;}
    public Action<V> Landed;

    readonly V[] feet=new V[8], start=new V[8], end=new V[8];
    readonly double[] steps=new double[8];
    double desiredSize, maturity=1, stride, speed, sinceLift, yaw;
    int group;
    public V Ribbon; public double Grip;

    public Spider(V pos) { SetGrowth(1,true); Reset(pos); }
    public void SetGrowth(double progress,bool immediate) {
        maturity=Math.Max(0,Math.Min(1,progress));
        desiredSize=SmallSize+(FullSize-SmallSize)*maturity;
        MaxSpeed=540-(540-235)*maturity;
        if(immediate){ Size=desiredSize; Reset(Center); }
    }
    public V Offset(double side,double forward) {
        double c=Math.Cos(Heading),s=Math.Sin(Heading);
        return new V(c*forward-s*side,s*forward+c*side);
    }
    public V Local(double side,double forward) { return Center+Offset(side,forward)*Size; }
    V Rest(int i,double lead) {
        int j=i%4, side=i<4?-1:1;
        return Local(side*(j==0||j==3?47:66),54-35*j+lead);
    }
    public void Reset(V pos) {
        Center=pos; speed=0; stride=0; sinceLift=1; yaw=0; Grip=0;
        for(int i=0;i<8;i++){ feet[i]=Rest(i,0);steps[i]=1; }
    }
    public V Mouth { get { return Local(0,20); } }
    public V Hip(int i) { return Local((i<4?-1:1)*8,13-5*(i%4)); }
    public V Toe(int i) {
        if(Grip<=0 || (i!=0 && i!=4))return feet[i];
        V hip=Hip(i), reach=(Ribbon+new V(i==0?-12:12,-2))-hip;
        double max=85*Size;
        if(reach.Length>max)reach=reach*(max/reach.Length);
        return feet[i]+(hip+reach-feet[i])*Grip;
    }
    public V Knee(int i) {
        V a=Hip(i),b=Toe(i),v=b-a;
        double len=Math.Max(.01,v.Length),bone=42*Size;
        // Front knees fan forward, rear knees fan back. The two middle pairs use a
        // shallower bend so their segments remain distinguishable at full size.
        double maxBend=(i%4==0 || i%4==3?24:15)*Size;
        double bend=Math.Min(maxBend,Math.Sqrt(Math.Max(0,bone*bone-len*len*.25)));
        int sign=(i<4?1:-1)*(i%4<2?1:-1);
        return (a+b)*.5+new V(-v.Y/len,v.X/len)*(sign*bend);
    }
    public void Tick(V target,double elapsed) {
        Time+=Math.Max(0,elapsed);
        // Keep real time for footprints, but avoid jumping after a stall or monitor wake.
        double left=Math.Min(.25,Math.Max(0,elapsed));
        while(left>0){ double dt=Math.Min(1.0/40,left); Step(target,dt); left-=dt; }
    }
    void Step(V target,double dt) {
        Size+=(desiredSize-Size)*(1-Math.Exp(-7*dt));
        if(Math.Abs(desiredSize-Size)<.001)Size=desiredSize;
        V delta=target-Center; double dist=delta.Length, alignment=1;
        if(dist>3){
            double angle=Math.Atan2(delta.Y,delta.X)-Heading;
            angle=Math.Atan2(Math.Sin(angle),Math.Cos(angle));
            double turn=angle*(1-Math.Exp(-(8-5.8*maturity)*dt));
            Heading+=turn; yaw+=Math.Abs(turn);
            alignment=.30+.70*(1+Math.Cos(angle))*.5;
        }
        // Keep the mouth at the pointer even if the pointer moves underneath the abdomen.
        double offset=dist-20*Size, remaining=Math.Abs(offset);
        double sign=offset<0?-1:1;
        double targetSpeed=Math.Min(MaxSpeed,remaining*3.0)*alignment;
        speed+=(targetSpeed-speed)*(1-Math.Exp(-(9-5*maturity)*dt));
        double moved=Math.Min(speed*dt,remaining);
        V travel=dist>.01?delta*(1/dist):Offset(0,1);
        Center+=travel*(sign*moved);
        stride+=moved; sinceLift+=dt;
        double swing=.075+.525*maturity;
        bool stretch=false;
        for(int i=0;i<8;i++)if(steps[i]>=1 && (feet[i]-Rest(i,0)).Length>30*Size)stretch=true;
        if(sinceLift>=swing*.45 && (stride>18*Size || yaw>.37 || stretch)){
            stride=0; yaw=0; sinceLift=0; group^=1;
            double lead=sign*Math.Min(34,speed*swing*.72/Size);
            for(int i=0;i<8;i++){
                if(((i%4+i/4)&1)!=group || steps[i]<1)continue;
                V landing=Rest(i,lead);
                if((feet[i]-landing).Length<2*Size)continue;
                start[i]=feet[i]; end[i]=landing; steps[i]=0;
            }
        }
        for(int i=0;i<8;i++){
            if(steps[i]>=1)continue;
            double t=steps[i]=Math.Min(1,steps[i]+dt/swing);
            double u=t*t*(3-2*t);
            feet[i]=start[i]+(end[i]-start[i])*u;
            feet[i].Y-=Math.Pow(Math.Max(0,Math.Sin(t*Math.PI)),.78)*12*Size;
            if(t==1 && Landed!=null && (Grip<.15 || (i!=0 && i!=4)))Landed(feet[i]);
        }
    }
}

sealed class Ink : IDisposable {
    readonly SolidBrush brush=new SolidBrush(Color.White);
    readonly Pen pen=new Pen(Color.White);
    readonly Queue<Trace> trail=new Queue<Trace>();
    sealed class Trace {public V A,B; public double T;}
    sealed class Mark {public V Point; public double At,DrawScale; public int Seed;}
    readonly V[] lastToe=new V[8],lastKnee=new V[8];
    bool sampled;
    const double TrailSeconds=1.35;
    readonly List<Mark> marks=new List<Mark>();
    const string Symbols="@%#&XMWx+:/\\|!v^<>*.";
    readonly Bitmap[,] glyphs=new Bitmap[Symbols.Length,5];
    double last=-2;
    public Ink(){
        Color[] colors={Color.FromArgb(132,31,57),Color.FromArgb(190,44,66),Color.FromArgb(233,94,105),Color.FromArgb(245,192,178),Color.FromArgb(255,60,54)};
        using(var font=new Font("Consolas",19,FontStyle.Bold,GraphicsUnit.Pixel)){
            for(int c=0;c<Symbols.Length;c++)for(int shade=0;shade<colors.Length;shade++){
                var b=new Bitmap(17,26,PixelFormat.Format32bppPArgb);
                using(var g=Graphics.FromImage(b)){
                    g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    string ch=Symbols[c].ToString();
                    brush.Color=Color.FromArgb(150,29,8,21);
                    g.DrawString(ch,font,brush,2,2,StringFormat.GenericTypographic);
                    brush.Color=colors[shade];g.DrawString(ch,font,brush,1,1,StringFormat.GenericTypographic);
                }
                glyphs[c,shade]=b;
            }
        }
    }
    public int MarkCount {get{return marks.Count;}}
    public void Stamp(V pos,double now,double bodySize){
        double scale=1.15+1.85*Math.Max(0,Math.Min(1,(bodySize-Spider.SmallSize)/(Spider.FullSize-Spider.SmallSize)));
        foreach(var m in marks)if((m.Point-pos).Length<Math.Max(9,6*m.DrawScale)){
            m.At=now;m.DrawScale=scale;return;
        }
        marks.Add(new Mark{Point=pos,At=now,DrawScale=scale,Seed=((int)(pos.X*19+pos.Y*7))&255});
    }
    public void Clear(){trail.Clear();marks.Clear();last=-2;sampled=false;}
    public void Advance(Spider s){
        marks.RemoveAll(delegate(Mark m){return s.Time-m.At>=2;});
        if(s.Time-last>.070){
            last=s.Time;
            for(int i=0;i<8;i++){
                V a=s.Knee(i),b=s.Toe(i);
                if(!sampled || (a-lastKnee[i]).Length>.8 || (b-lastToe[i]).Length>.8){
                    trail.Enqueue(new Trace{A=a,B=b,T=s.Time});lastKnee[i]=a;lastToe[i]=b;
                }
            }
            sampled=true;
        }
        while(trail.Count>0 && s.Time-trail.Peek().T>=TrailSeconds)trail.Dequeue();
    }
    void Line(Graphics g,V a,V b,int alpha,int r,int green,int blue,float w){
        pen.Color=Color.FromArgb(alpha,r,green,blue);pen.Width=w;g.DrawLine(pen,a.P,b.P);
    }
    void DrawMark(Graphics g,Mark m,double age){
        // Fixed-size marks stay on the original letters as the spider grows or walks away.
        var state=g.Save();
        g.TranslateTransform((float)m.Point.X,(float)m.Point.Y);g.ScaleTransform((float)m.DrawScale,(float)m.DrawScale);
        double fade=Math.Min(1,Math.Max(0,(2-age)/.38));int a=(int)(245*fade);V p=new V();
        brush.Color=Color.FromArgb(a,31,9,23);
        g.FillPolygon(brush,new PointF[]{new PointF(-5,-1),new PointF(0,-3),new PointF(5,-2),new PointF(4,4),new PointF(-3,4)});
        for(int i=0;i<5;i++){
            double angle=m.Seed+i*1.257, len=5+((m.Seed+i*7)%6);
            V dir=new V(Math.Cos(angle),Math.Sin(angle)), normal=new V(-dir.Y,dir.X);
            V joint=dir*(len*.55)+normal*1.3,tip=dir*len;
            Line(g,p,joint,a,36,14,24,1.3f);Line(g,joint,tip,a,35,12,22,.95f);
            Line(g,p+normal*.6,joint+normal*.6,(int)(160*fade),255,109,128,.5f);
            Line(g,joint,joint+dir*3+normal*3,(int)(160*fade),161,44,68,.55f);
        }
        pen.Color=Color.FromArgb(a,255,177,177);pen.Width=.85f;g.DrawArc(pen,-1.6f,-3.5f,3.2f,4f,180,180);
        brush.Color=pen.Color;g.FillRectangle(brush,-2.2f,-1.5f,4.4f,3.6f);
        brush.Color=Color.FromArgb(a,74,14,34);g.FillEllipse(brush,-.5f,-.6f,1,1.4f);
        if(age<.15){pen.Color=Color.FromArgb((int)(135*(1-age/.15)),255,94,117);pen.Width=.65f;float rad=(float)(2+age*50);g.DrawEllipse(pen,-rad,-rad,2*rad,2*rad);}
        g.Restore(state);
    }
    void Glyph(Graphics g,V p,char ch,int shade,double height){
        float h=(float)height,w=h*17/26;
        g.DrawImage(glyphs[Symbols.IndexOf(ch),shade],(float)p.X-w*.44f,(float)p.Y-h*.42f,w,h);
    }
    readonly Bitmap atlas = LoadAtlas();
    static Bitmap LoadAtlas(){
        using(var stream=typeof(Ink).Assembly.GetManifestResourceStream("spider"))
        using(var source=new Bitmap(stream))return new Bitmap(source);
    }
    void Plate(Graphics g,V a,V b,double width,int row,int height){
        V d=b-a;
        double length=d.Length;
        if(length<.01)return;
        V n=new V(-d.Y,d.X)*(width/(2*length));
        g.DrawImage(atlas,new PointF[]{(a-n).P,(b-n).P,(a+n).P},
                    new RectangleF(0,row,320,height),GraphicsUnit.Pixel);
    }
    public void Draw(Graphics g,Spider s,Rectangle screen){
        g.SmoothingMode=SmoothingMode.AntiAlias;
        Rectangle padded=Rectangle.Inflate(screen,56,56);
        foreach(var m in marks)if(padded.Contains((int)m.Point.X,(int)m.Point.Y))DrawMark(g,m,s.Time-m.At);
        foreach(Trace t in trail){
            if(Math.Max(t.A.X,t.B.X)<padded.Left||Math.Min(t.A.X,t.B.X)>padded.Right||
               Math.Max(t.A.Y,t.B.Y)<padded.Top||Math.Min(t.A.Y,t.B.Y)>padded.Bottom)continue;
            double f=1-(s.Time-t.T)/TrailSeconds;
            for(int j=1;j<=4;j++){
                V p=t.A+(t.B-t.A)*(j*.2);int hash=((int)(t.T*911)+j*71)&31;
                p.Y-=24*(1-f);
                if(f<.08+hash*.012)continue;
                if((hash&3)==0){
                    double offset=(hash-15)*f;
                    Line(g,p+new V(offset-11*f,0),p+new V(offset,0),(int)(70*f),211,22,47,1);
                }
                Glyph(g,p,".:+/"[hash%4],f>.8?1:0,(4+hash%4)*f);
            }
        }
        int reach=(int)(135*s.Size+50);
        if(!Rectangle.Inflate(screen,reach,reach).Contains((int)s.Center.X,(int)s.Center.Y))return;
        var state=g.Save();g.TranslateTransform((float)s.Center.X,(float)s.Center.Y);g.ScaleTransform((float)s.Size,(float)s.Size);
        g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;
        double inv=1/s.Size;
        for(int i=0;i<8;i++){
            V hip=(s.Hip(i)-s.Center)*inv,knee=(s.Knee(i)-s.Center)*inv,toe=(s.Toe(i)-s.Center)*inv;
            Plate(g,hip,knee,12,160,82);
            Plate(g,knee,toe,8,242,58);
        }
        Plate(g,s.Offset(0,-32),s.Offset(0,23),26,0,160);
        for(int sign=-1;sign<=1;sign+=2){
            V root=s.Offset(sign*4,16),joint=s.Offset(sign*8,23);
            Plate(g,root,joint,5,160,82);
            Plate(g,joint,s.Offset(sign*4,29),3.6,242,58);
        }
        g.Restore(state);
    }
    public void Dispose(){atlas.Dispose();foreach(var b in glyphs)b.Dispose();brush.Dispose();pen.Dispose();}
}
