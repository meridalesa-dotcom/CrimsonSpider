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
    public const double SmallSize=.5, FullSize=2.75, DenSize=1.8;
    public V Center;
    public double Heading, Time;
    public double Size {get; private set;}
    public double MaxSpeed {get; private set;}
    public Action<V> Landed;
    public V Ribbon; public double Grip;
    // While examining a catch the front legs take turns touching it.
    public V ProbeAt; public double Probe;
    // Legs drawn in closer to the body (0 walking, 1 curled up in the web).
    public double Tuck;
    // Upper size limit while at home in the web; 0 means no limit.
    public double SizeCap;
    // Short pulse after a heavy footfall, used to squash the body.
    public double Thump {get; private set;}
    public bool Parked {get; private set;}

    // Leg anatomy in body units, front to rear. Angles are measured from straight ahead towards
    // the leg's own side. The sectors never overlap, so legs cannot cross or fold through the body.
    static readonly double[] HipForward={13,8,3,-2}, Angle={29,63,117,151}, Spread={13,12,12,13}, Reach={68,58,56,70};

    readonly V[] feet=new V[8], start=new V[8], end=new V[8];
    readonly double[] steps=new double[8], lift=new double[8];
    readonly Random twitch=new Random(17);
    double desiredSize, maturity=1, stride, speed, yaw, nextTwitch;
    int group;

    public Spider(V pos) { SetGrowth(1,true); Reset(pos); }
    public void SetGrowth(double progress,bool immediate) {
        maturity=Math.Max(0,Math.Min(1,progress));
        desiredSize=SmallSize+(FullSize-SmallSize)*maturity;
        MaxSpeed=820-(820-720)*maturity;
        if(immediate){ Size=TargetSize; Reset(Center); }
    }
    double TargetSize {get{return SizeCap>0?Math.Min(SizeCap,desiredSize):desiredSize;}}
    public V Offset(double side,double forward) {
        double c=Math.Cos(Heading),s=Math.Sin(Heading);
        return new V(c*forward-s*side,s*forward+c*side);
    }
    public V Local(double side,double forward) { return Center+Offset(side,forward)*Size; }
    static int Side(int i) { return i<4?-1:1; }
    public V Hip(int i) { return Local(Side(i)*8,HipForward[i%4]); }
    V Polar(int i,double degrees,double radius) {
        double a=degrees*Math.PI/180;
        return Hip(i)+Offset(Side(i)*Math.Sin(a)*radius,Math.Cos(a)*radius)*Size;
    }
    V Rest(int i) { return Polar(i,Angle[i%4],Reach[i%4]*(1-.3*Tuck)); }
    // Keep a toe inside its own sector and within the length of the leg.
    V Limit(int i,V toe) {
        int j=i%4;
        V d=toe-Hip(i);
        double side=Side(i)*d.Dot(Offset(1,0))/Size, forward=d.Dot(Offset(0,1))/Size;
        double angle=Math.Atan2(side,forward)*180/Math.PI, radius=Math.Sqrt(side*side+forward*forward);
        double a=Math.Max(Angle[j]-Spread[j],Math.Min(Angle[j]+Spread[j],angle));
        double r=Math.Max(Reach[j]*(.66-.2*Tuck),Math.Min(Reach[j]*1.16,radius));
        return a==angle && r==radius?toe:Polar(i,a,r);
    }
    public void Reset(V pos) {
        Center=pos; speed=0; stride=0; yaw=0; Grip=0; Probe=0; Thump=0; Parked=false;
        for(int i=0;i<8;i++){ feet[i]=Rest(i);steps[i]=1;lift[i]=0; }
    }
    public V Mouth { get { return Local(0,20); } }
    public V Toe(int i) {
        V toe=feet[i]+new V(0,-lift[i]);
        if(Probe<=0 || i%4!=0)return toe;
        double tap=Math.Max(0,Math.Sin(Time*3.2+(i==0?0:Math.PI)))*Probe;
        return toe+(ProbeAt+Offset(Side(i)*24,-16)-toe)*tap;
    }
    // The knees always bulge to the same side of their leg, so a sharp turn cannot flip a joint.
    V Joint(int i,double along,double weight) {
        int j=i%4;
        V a=Hip(i),d=Toe(i)-a;
        double angle=Math.Atan2(Side(i)*d.Dot(Offset(1,0)),d.Dot(Offset(0,1)));
        double turn=j<2?1:-1;
        V outward=Offset(Side(i)*Math.Cos(angle)*turn,-Math.Sin(angle)*turn);
        double bone=Reach[j]*1.28*(1-.2*Tuck)*Size;
        double bulge=Math.Sqrt(Math.Max(0,bone*bone-d.Length*d.Length))*.45;
        bulge=Math.Max(6*Size,Math.Min(28*Size,bulge));
        // The middle pairs face each other, so they bend less to keep their knees apart.
        if(j==1 || j==2)bulge*=.55;
        return a+d*along+outward*(bulge*weight);
    }
    public V Knee(int i) { return Joint(i,.38,1); }
    public V Ankle(int i) { return Joint(i,.74,.66); }

    // Fangs rest under the head. While tying a sack they reach the knot and circle it in turns.
    public V FangRoot(int side) { return Local(side*4.5,19); }
    public V FangTip(int side) {
        V tip=Local(side*2.5,33);
        if(Grip<=0)return tip;
        double phase=Time*17+(side>0?Math.PI:0);
        V root=FangRoot(side), reach=(Ribbon+new V(Math.Cos(phase)*13,Math.Sin(phase)*7))-root;
        double max=30*Size;
        if(reach.Length>max)reach=reach*(max/reach.Length);
        return tip+(root+reach-tip)*Math.Min(1,Grip);
    }
    public V FangJoint(int side) {
        return (FangRoot(side)+FangTip(side))*.5+Offset(side*6.5,0)*Size;
    }

    public void Tick(V target,double elapsed) { Run(target,false,0,elapsed); }
    // Walk the body itself to a point and settle facing the given direction.
    public void Walk(V goal,double finalHeading,double elapsed) { Run(goal,true,finalHeading,elapsed); }
    void Run(V target,bool park,double finalHeading,double elapsed) {
        Time+=Math.Max(0,elapsed);
        // Keep real time for footprints, but avoid jumping after a stall or monitor wake.
        double left=Math.Min(.25,Math.Max(0,elapsed));
        while(left>0){ double dt=Math.Min(1.0/60,left); Step(target,park,finalHeading,dt); left-=dt; }
    }
    static double Wrap(double a) { return Math.Atan2(Math.Sin(a),Math.Cos(a)); }
    void Step(V target,bool park,double finalHeading,double dt) {
        Size+=(TargetSize-Size)*(1-Math.Exp(-7*dt));
        if(Math.Abs(TargetSize-Size)<.001)Size=TargetSize;
        Thump*=Math.Exp(-13*dt);
        V delta=target-Center; double dist=delta.Length;
        double want=Heading;
        if(park)want=dist>45?Math.Atan2(delta.Y,delta.X):finalHeading;
        else if(dist>8*Size)want=Math.Atan2(delta.Y,delta.X);
        double diff=Wrap(want-Heading), maxTurn=(10-3*maturity)*dt;
        double turn=Math.Max(-maxTurn,Math.Min(maxTurn,diff*(1-Math.Exp(-13*dt))));
        Heading+=turn; yaw+=Math.Abs(turn);
        // Keep the mouth at the pointer even if the pointer moves underneath the abdomen.
        double offset=park?dist:dist-20*Size, remaining=Math.Abs(offset), sign=offset<0?-1:1;
        double targetSpeed=Math.Min(MaxSpeed,remaining*(park?5:7));
        if(!park)targetSpeed*=.35+.65*(1+Math.Cos(diff))*.5;
        speed+=(targetSpeed-speed)*(1-Math.Exp(-(15-6*maturity)*dt));
        double moved=Math.Min(speed*dt,remaining);
        V travel=dist>.01?delta*(1/dist):Offset(0,1);
        Center+=travel*(sign*moved);
        stride+=moved;
        Parked=park && (target-Center).Length<1.5 && Math.Abs(Wrap(finalHeading-Heading))<.03;

        double swing=.055+.105*maturity;
        bool planted=true,stretch=false;
        for(int i=0;i<8;i++){
            if(steps[i]<1)planted=false;
            else if((feet[i]-Rest(i)).Length>19*Size)stretch=true;
        }
        if(planted && (stride>13*Size || yaw>.28 || stretch)){
            stride=0; yaw=0; group^=1;
            V lead=travel*(sign*Math.Min(21*Size,speed*swing*.55));
            for(int i=0;i<8;i++){
                if(((i%4+i/4)&1)!=group)continue;
                V landing=Limit(i,Rest(i)+lead);
                if((feet[i]-landing).Length<3*Size)continue;
                start[i]=feet[i]; end[i]=landing; steps[i]=0;
            }
        }else if(Parked && planted && Time>=nextTwitch){
            // A sleeping spider shifts a leg now and then.
            nextTwitch=Time+1.6+twitch.NextDouble()*2.6;
            int i=twitch.Next(8);
            start[i]=feet[i]; end[i]=Limit(i,Rest(i)+new V(twitch.Next(-6,7),twitch.Next(-6,7))*Size); steps[i]=0;
        }
        for(int i=0;i<8;i++){
            if(steps[i]>=1){ feet[i]=Limit(i,feet[i]); continue; }
            double t=steps[i]=Math.Min(1,steps[i]+dt/(Parked?.32:swing));
            double u=t*t*(3-2*t);
            feet[i]=Limit(i,start[i]+(end[i]-start[i])*u);
            lift[i]=Math.Pow(Math.Max(0,Math.Sin(t*Math.PI)),.8)*(Parked?5:17)*Size;
            if(t==1){
                lift[i]=0;
                if(!Parked && speed>30){ Thump=1; if(Landed!=null)Landed(feet[i]); }
            }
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
        Color[] colors={Color.FromArgb(132,0,14),Color.FromArgb(196,6,22),Color.FromArgb(238,28,32),Color.FromArgb(255,118,92),Color.FromArgb(255,36,28)};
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
        if(age<.15){pen.Color=Color.FromArgb((int)(185*(1-age/.15)),255,40,44);pen.Width=1.3f;float rad=(float)(2+age*95);g.DrawEllipse(pen,-rad,-rad,2*rad,2*rad);}
        g.Restore(state);
    }
    void Glyph(Graphics g,V p,char ch,int shade,double height){
        float h=(float)height,w=h*17/26;
        g.DrawImage(glyphs[Symbols.IndexOf(ch),shade],(float)p.X-w*.44f,(float)p.Y-h*.42f,w,h);
    }
    readonly Bitmap atlas = LoadAtlas();
    static Bitmap LoadAtlas(){
        using(var stream=typeof(Ink).Assembly.GetManifestResourceStream("spider"))
        using(var source=new Bitmap(stream)){
            // The glyph texture is pale pink; push it to a deep saturated red.
            var red=new Bitmap(source.Width,source.Height,PixelFormat.Format32bppPArgb);
            var matrix=new ColorMatrix(new float[][]{
                new float[]{1.02f,0,0,0,0},
                new float[]{0,.19f,0,0,0},
                new float[]{0,0,.17f,0,0},
                new float[]{0,0,0,1.15f,0},
                new float[]{0,0,0,0,1}});
            using(var g=Graphics.FromImage(red))using(var tone=new ImageAttributes()){
                tone.SetColorMatrix(matrix);
                g.DrawImage(source,new Rectangle(0,0,source.Width,source.Height),0,0,source.Width,source.Height,GraphicsUnit.Pixel,tone);
            }
            return red;
        }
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
        Func<V,V> local=delegate(V p){return (p-s.Center)*inv;};
        for(int i=0;i<8;i++){
            V hip=local(s.Hip(i)),knee=local(s.Knee(i)),ankle=local(s.Ankle(i)),toe=local(s.Toe(i));
            // A solid dark-red core keeps every segment whole; the glyph plates give the texture.
            Bone(g,hip,knee,7.2f);Bone(g,knee,ankle,5f);Bone(g,ankle,toe,2.8f);
            Plate(g,hip,knee,11.5,160,82);
            Plate(g,knee,ankle,8.5,160,82);
            Plate(g,ankle,toe,5.5,242,58);
            Knuckle(g,knee,3.1f);Knuckle(g,ankle,2.3f);
            V claw=toe-ankle;
            if(claw.Length>.1)Line(g,toe,toe+claw*(4/claw.Length),255,48,0,6,1.5f);
        }
        double squash=s.Thump, breath=s.Tuck*Math.Sin(s.Time*2.2)*.05;
        Belly(g,s,-20,15,12*(1+squash*.11+breath));
        Belly(g,s,8,14,9.5);
        Plate(g,local(s.Local(0,-35+squash*2)),local(s.Local(0,23)),27*(1+squash*.11+breath),0,160);
        // Red hourglass on the abdomen.
        brush.Color=Color.FromArgb(235,255,24,20);
        g.FillPolygon(brush,new PointF[]{s.Offset(-4,-24).P,s.Offset(4,-24).P,s.Offset(0,-17).P});
        g.FillPolygon(brush,new PointF[]{s.Offset(-4,-10).P,s.Offset(4,-10).P,s.Offset(0,-17).P});
        for(int sign=-1;sign<=1;sign+=2){
            V a=s.Offset(sign*7,17),b=s.Offset(sign*12,25),c=s.Offset(sign*10,32);
            Bone(g,a,b,3.6f);Bone(g,b,c,2.6f);
            Plate(g,a,b,5,160,82);Plate(g,b,c,3.6,242,58);
            Eye(g,s.Offset(sign*2.8,20),1.9f);Eye(g,s.Offset(sign*5.6,17.5),1.1f);
        }
        DrawJaws(g,s,local);
        g.Restore(state);
    }
    // Solid base under the glyphs so the desktop does not show through the body.
    void Belly(Graphics g,Spider s,double forward,double length,double width){
        V c=s.Offset(0,forward);
        var state=g.Save();g.TranslateTransform((float)c.X,(float)c.Y);g.RotateTransform((float)(s.Heading*180/Math.PI));
        brush.Color=Color.FromArgb(232,104,0,12);
        g.FillEllipse(brush,(float)-length,(float)-width,(float)length*2,(float)width*2);
        g.Restore(state);
    }
    void Bone(Graphics g,V a,V b,float width){
        pen.Color=Color.FromArgb(235,112,0,13);pen.Width=width;
        pen.StartCap=pen.EndCap=LineCap.Round;g.DrawLine(pen,a.P,b.P);pen.StartCap=pen.EndCap=LineCap.Flat;
    }
    void Knuckle(Graphics g,V p,float r){
        brush.Color=Color.FromArgb(255,86,0,10);g.FillEllipse(brush,(float)p.X-r,(float)p.Y-r,2*r,2*r);
        brush.Color=Color.FromArgb(230,238,30,34);g.FillEllipse(brush,(float)p.X-r*.5f,(float)p.Y-r*.6f,r,r);
    }
    void Eye(Graphics g,V p,float r){
        brush.Color=Color.FromArgb(255,35,0,4);g.FillEllipse(brush,(float)p.X-r-.6f,(float)p.Y-r-.6f,2*r+1.2f,2*r+1.2f);
        brush.Color=Color.FromArgb(255,255,48,30);g.FillEllipse(brush,(float)p.X-r,(float)p.Y-r,2*r,2*r);
        brush.Color=Color.FromArgb(230,255,226,190);g.FillEllipse(brush,(float)p.X-r*.3f,(float)p.Y-r*.5f,r*.6f,r*.6f);
    }
    void DrawJaws(Graphics g,Spider s,Func<V,V> local){
        for(int side=-1;side<=1;side+=2){
            V root=local(s.FangRoot(side)),joint=local(s.FangJoint(side)),tip=local(s.FangTip(side));
            Bone(g,root,joint,6.4f);
            Plate(g,root,joint,7.5,160,82);
            V along=tip-joint;
            if(along.Length<.1)continue;
            V n=new V(-along.Y,along.X)*(1/along.Length);
            V bend=(joint+tip)*.5+s.Offset(side*3.5,0);
            brush.Color=Color.FromArgb(255,44,0,5);
            g.FillPolygon(brush,new PointF[]{(joint-n*2.6).P,(bend-n*1.8).P,tip.P,(bend+n*1.8).P,(joint+n*2.6).P});
            pen.Color=Color.FromArgb(255,255,70,52);pen.Width=.9f;
            g.DrawCurve(pen,new PointF[]{joint.P,bend.P,tip.P});
            brush.Color=Color.FromArgb(255,255,224,208);g.FillEllipse(brush,(float)tip.X-.9f,(float)tip.Y-.9f,1.8f,1.8f);
        }
    }
    // The sack is painted over the spider, so the working fangs are painted once more on top of it.
    public void DrawFangs(Graphics g,Spider s){
        if(s.Probe>0)for(int i=0;i<8;i+=4){
            // Claw tips stay visible while they pat the sack.
            V ankle=s.Ankle(i),toe=s.Toe(i);
            pen.Color=Color.FromArgb(235,150,0,16);pen.Width=(float)(2.8*s.Size);
            pen.StartCap=pen.EndCap=LineCap.Round;g.DrawLine(pen,(ankle+(toe-ankle)*.5).P,toe.P);pen.StartCap=pen.EndCap=LineCap.Flat;
        }
        if(s.Grip<=0)return;
        var state=g.Save();g.TranslateTransform((float)s.Center.X,(float)s.Center.Y);g.ScaleTransform((float)s.Size,(float)s.Size);
        double inv=1/s.Size;
        DrawJaws(g,s,delegate(V p){return (p-s.Center)*inv;});
        g.Restore(state);
    }
    public void Dispose(){atlas.Dispose();foreach(var b in glyphs)b.Dispose();brush.Dispose();pen.Dispose();}
}
