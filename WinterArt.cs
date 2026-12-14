using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

sealed class WinterArt : IDisposable {
    static readonly Color Ink=Color.FromArgb(49,26,47), Gold=Color.FromArgb(255,208,109);
    static readonly Color[] Shell={Color.FromArgb(207,49,82),Color.FromArgb(36,161,146),Color.FromArgb(217,133,33),Color.FromArgb(144,75,180),Color.FromArgb(66,134,188)};
    static readonly Color[] Foil={Color.FromArgb(255,162,165),Color.FromArgb(162,244,217),Color.FromArgb(255,226,137),Color.FromArgb(247,175,243),Color.FromArgb(181,224,255)};
    readonly Bitmap[] candies=new Bitmap[5], crystals=new Bitmap[6];
    readonly SolidBrush brush=new SolidBrush(Color.White);
    readonly Pen pen=new Pen(Color.White);
    readonly Font counter=new Font("Consolas",15,FontStyle.Bold,GraphicsUnit.Pixel);
    readonly StringFormat digits=new StringFormat(StringFormat.GenericTypographic);
    public WinterArt(){
        for(int i=0;i<candies.Length;i++)candies[i]=MakeCandy(i);
        for(int i=0;i<crystals.Length;i++)crystals[i]=MakeCrystal(i);
    }
    void Box(Graphics g,Color c,float x,float y,float w,float h){brush.Color=c;g.FillRectangle(brush,x,y,w,h);}
    void Stroke(Graphics g,Color c,float width,float x,float y,float u,float v){pen.Color=c;pen.Width=width;g.DrawLine(pen,x,y,u,v);}
    void Polygon(Graphics g,Color c,params Point[] points){brush.Color=c;g.FillPolygon(brush,points);}
    static Point P(int x,int y){return new Point(x,y);}
    Bitmap MakeCandy(int style){
        var b=new Bitmap(54,30,PixelFormat.Format32bppPArgb);
        using(var g=Graphics.FromImage(b)){
            g.ScaleTransform(2,2);
            // Folded foil ends, a sugar stripe, and a hard one-pixel silhouette.
            Polygon(g,Ink,P(0,2),P(4,3),P(7,5),P(9,4),P(10,10),P(6,10),P(1,13),P(1,10),P(2,8));
            Polygon(g,Ink,P(26,2),P(22,3),P(19,5),P(17,4),P(16,10),P(20,10),P(25,13),P(25,10),P(24,8));
            Polygon(g,Shell[style],P(2,4),P(7,6),P(8,9),P(3,11),P(4,8));
            Polygon(g,Shell[style],P(24,4),P(19,6),P(18,9),P(23,11),P(22,8));
            Box(g,Foil[style],3,5,3,1);Box(g,Foil[style],20,5,3,1);
            Box(g,Ink,6,6,15,4);Box(g,Ink,8,4,11,8);Box(g,Ink,10,2,7,11);
            Box(g,Shell[style],8,6,11,4);Box(g,Shell[style],9,4,9,7);Box(g,Foil[style],11,3,5,1);
            Color sugar=Color.FromArgb(255,245,219);
            for(int y=4;y<11;y++)for(int x=9;x<18;x++){
                int mark=(x+(style%2==0?y:-y)+18)%6;
                if(mark==0||mark==1)Box(g,sugar,x,y,1,1);
            }
            Box(g,Foil[style],10,4,4,1);Box(g,Color.White,10,5,2,1);
            Box(g,Color.FromArgb(104,60,8,39),10,10,7,1);
        }
        return b;
    }
    Bitmap MakeCrystal(int style){
        int n=style%3==0?7:style%3==1?13:19;
        var b=new Bitmap(n+4,n+4,PixelFormat.Format32bppPArgb);
        using(var g=Graphics.FromImage(b)){
            float mid=(n+3)/2f;
            for(int pass=0;pass<2;pass++){
                Color c=pass==0?Color.FromArgb(115,44,86,111):
                    (style<3?Color.FromArgb(215,218,250,255):Color.FromArgb(170,150,222,238));
                float shift=pass==0?1:0;
                for(int ray=0;ray<6;ray++){
                    double a=ray*Math.PI/3+(style%2)*Math.PI/6,dx=Math.Cos(a),dy=Math.Sin(a);
                    int radius=n/2;
                    for(int i=0;i<=radius;i++){
                        float x=(float)Math.Round(mid+dx*i)+shift,y=(float)Math.Round(mid+dy*i)+shift;
                        Box(g,c,x,y,style%3==2&&i==0?2:1,1);
                    }
                    if(radius>=6){
                        for(int sign=-1;sign<=1;sign+=2){
                            double branch=a+sign*1.05;
                            for(int i=1;i<=radius/3;i++)Box(g,c,
                                (float)Math.Round(mid+dx*radius*.53+Math.Cos(branch)*i)+shift,
                                (float)Math.Round(mid+dy*radius*.53+Math.Sin(branch)*i)+shift,1,1);
                        }
                    }
                }
            }
        }
        return b;
    }
    static uint Mix(uint x){
        unchecked{x^=x>>16;x*=0x7feb352d;x^=x>>15;x*=0x846ca68b;x^=x>>16;return x;}
    }
    void Snow(Graphics g,Rectangle bounds,double now){
        int count=(int)Math.Max(12,Math.Min(100,(long)bounds.Width*bounds.Height/32500));
        uint salt=unchecked((uint)(bounds.Left*31+bounds.Top*101));
        for(int i=0;i<count;i++){
            uint h=Mix((uint)i+salt+2233),v=Mix(h+73);
            var b=crystals[(int)(h%6)];
            double speed=36+v%53;
            double height=bounds.Height+b.Height;
            double y=((h>>8)%65536/65536.0*height+now*speed)%height;
            double drift=Math.Sin(now*(.33+(h%7)*.036)+i)*13 + now*(3+(int)(h%11));
            double width=bounds.Width+b.Width;
            double x=(((v>>9)%65536/65536.0*width+drift)%width+width)%width;
            g.DrawImageUnscaled(b,bounds.Left+(int)x-b.Width,bounds.Top+(int)y-b.Height);
        }
    }
    public void Background(Graphics g,WinterWorld world,Rectangle bounds){
        Snow(g,bounds,world.Now);
        var pad=Rectangle.Inflate(bounds,55,50);
        foreach(var c in world.Field.Slots){
            if(!c.Visible||!pad.Contains((int)c.Position.X,(int)c.Position.Y))continue;
            var sprite=candies[c.Style];int x=(int)c.Position.X,y=(int)c.Position.Y;
            g.DrawImageUnscaled(sprite,x-sprite.Width/2,y-sprite.Height/2);
            double age=world.Now-c.Born;
            if(age<.4){int r=(int)(13+22*age);Spark(g,x+r,y-9,r/4,Foil[c.Style]);}
        }
    }
    void Spark(Graphics g,float x,float y,int r,Color color){
        Box(g,color,x-r,y,2*r+1,1);Box(g,color,x,y-r,1,2*r+1);Box(g,color,x-1,y-1,3,3);
    }
    void DrawCounter(Graphics g,Rectangle work,int eaten){
        int x=work.Left+17,y=work.Top+16;
        Box(g,Color.FromArgb(204,29,25,42),x,y,104,31);
        Box(g,Color.FromArgb(215,115,93,105),x,y,104,1);
        g.DrawImage(candies[0],x+5,y+5,35,20);
        brush.Color=Color.FromArgb(255,240,217);g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
        g.DrawString(eaten.ToString("00")+" / 25",counter,brush,x+41,y+5,digits);
        Box(g,Color.FromArgb(115,103,87,101),x,y+29,104,2);
        if(eaten>0)Box(g,eaten==CandyField.Goal?Gold:Foil[0],x,y+29,104f*eaten/CandyField.Goal,2);
    }
    void PickupStars(Graphics g,Pickup p,double now){
        double t=(now-p.Born)/.62;int alpha=(int)(220*Math.Max(0,1-t));
        for(int i=0;i<8;i++){
            double a=i*Math.PI/4+.2,range=10+25*t;
            Spark(g,(float)(p.Position.X+Math.Cos(a)*range),(float)(p.Position.Y+Math.Sin(a)*range-15*t),
                i%2+1,Color.FromArgb(alpha,Foil[p.Style]));
        }
    }
    static double Ease(double t){t=Math.Max(0,Math.Min(1,t));return t*t*(3-2*t);}
    void GatherRibbon(Graphics g,WinterWorld world){
        double progress=world.Bag.PhaseAge(world.Now)/GiftBag.WrapSeconds;
        // Loops of silk tighten around the neck of the sack as the fangs circle it.
        V neck=world.Bag.Knot;
        for(int i=0;i<3;i++){
            float w=(float)(34-i*5-10*Math.Min(1,progress)),h=w*.34f;
            pen.Color=Color.FromArgb(215,240,240,248);pen.Width=1.3f;
            g.DrawArc(pen,(float)neck.X-w/2,(float)neck.Y-h/2+i*3,w,h,(float)((world.Now*620+i*120)%360),250);
        }
        for(int side=0;side<2;side++){
            V toe=world.Spider.FangTip(side==0?-1:1), knot=world.Bag.Knot;
            // Small pieces of scarlet and gold ribbon travel from the fangs to the knot.
            for(int j=0;j<9;j++){
                double t=progress*1.35-j*.028;
                if(t<=0 || t>=1)continue;
                V here=toe+(knot-toe)*Ease(t);
                here.X+=(side==0?-1:1)*12*Math.Sin(Math.PI*t);
                here.Y-=18*Math.Sin(Math.PI*t);
                Box(g,j%3==0?Gold:Shell[0],(float)here.X,(float)here.Y,5,3);
            }
        }
    }
    void Bag(Graphics g,GiftBag bag,double now){
        double age=bag.PhaseAge(now);
        bool opening=bag.Phase==GiftPhase.Opening, wrapping=bag.Phase==GiftPhase.Wrapping;
        double gather=wrapping?Ease(age/GiftBag.WrapSeconds):1;
        double release=opening?Ease(age/GiftBag.OpenSeconds):0;
        var state=g.Save();
        g.TranslateTransform((float)bag.Center.X,(float)(bag.Center.Y+(1-gather)*32+release*28));
        g.RotateTransform((float)(bag.Swing+(opening?release*28:0)));
        float sx=(float)((1+.20*(1-gather))*(1-release*.75));
        float sy=(float)((.18+.82*gather)*(1-release*.86));
        g.ScaleTransform(sx,sy);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        int a=(int)(255*(1-release));
        Color rim=Color.FromArgb(a,62,20,43), gold=Color.FromArgb(a,255,203,104);
        using(var body=new GraphicsPath()){
            body.AddBezier(-11,-15,-15,-5,-34,3,-32,23);
            body.AddBezier(-32,23,-31,39,-13,37,-2,38);
            body.AddBezier(-2,38,12,39,33,38,33,23);
            body.AddBezier(33,23,34,8,20,-7,11,-15);body.CloseFigure();
            using(var cloth=new LinearGradientBrush(new Rectangle(-35,-16,70,56),
                        Color.FromArgb(a,233,54,78),Color.FromArgb(a,111,12,54),42f)){
                g.FillPath(cloth,body);
            }
            pen.Color=rim;pen.Width=2.2f;g.DrawPath(pen,body);
        }
        for(int i=0;i<5;i++){int x=-24+i*11;
            Stroke(g,Color.FromArgb(a/3,255,134,125),1.2f,x*.30f,-11,x,11+i%2*4);}
        for(int row=0;row<3;row++)for(int col=0;col<10;col++)
            if((row*7+col)%3!=0)Box(g,Color.FromArgb(a/3,255,129,133),-23+col*5,24+row*3,2,1);
        int lip=(int)(12+11*(1-gather)+8*release);
        Polygon(g,rim,P(-11,-14),P(-lip-4,-28),P(-lip+3,-26),P(-4,-30),P(2,-25),P(lip-4,-30),P(lip+4,-28),P(11,-14));
        Polygon(g,Color.FromArgb(a,224,49,72),P(-9,-16),P(-lip,-26),P(-3,-27),P(2,-23),P(lip-3,-26),P(9,-16));
        brush.Color=Color.FromArgb(a,76,15,42);
        g.FillEllipse(brush,-lip,-29,lip*2,4+(float)((1-gather)*9));
        float spool=(float)(10+12*(1-gather)+12*release);
        Stroke(g,gold,2.4f,-spool,-16,spool,-15);
        pen.Color=gold;pen.Width=2;
        g.DrawBezier(pen,-2,-16,-21,-33,-25,-14,-2,-16);
        g.DrawBezier(pen,2,-16,17,-32,23,-14,2,-16);
        g.DrawBezier(pen,0,-15,2,-8,13,-12,14,-3);
        Polygon(g,Color.FromArgb(a,255,229,177),P(12,-5),P(18,-7),P(24,1),P(18,5),P(12,0));
        Box(g,rim,15,-3,2,2);
        // Embroidered eight-point star and golden seam, legible at tray-like sizes.
        for(int i=0;i<8;i++){
            double dir=i*Math.PI/4;float r=i%2==0?8:5;
            Stroke(g,gold,1.8f,-2,12,-2+(float)Math.Cos(dir)*r,12+(float)Math.Sin(dir)*r);
        }
        Box(g,Color.FromArgb(a,255,245,204),-4,10,4,4);
        g.Restore(state);
        if(opening){
            for(int i=0;i<10;i++){double dir=i*.63;float r=(float)(12+37*release);
                Spark(g,(float)bag.Center.X+(float)Math.Cos(dir)*r,(float)bag.Center.Y+(float)Math.Sin(dir)*r,
                    2,Color.FromArgb(a,255,201,101));}
        }
    }
    public void Foreground(Graphics g,WinterWorld world,Rectangle bounds,Rectangle work,bool active){
        foreach(var p in world.Field.Pickups)if(Rectangle.Inflate(bounds,48,48).Contains((int)p.Position.X,(int)p.Position.Y))
            PickupStars(g,p,world.Now);
        if(world.Bag.Phase==GiftPhase.Wrapping)GatherRibbon(g,world);
        if(world.Bag.Phase!=GiftPhase.Free && Rectangle.Inflate(bounds,70,80).Contains((int)world.Bag.Center.X,(int)world.Bag.Center.Y))
            Bag(g,world.Bag,world.Now);
        if(world.Hunting && active)DrawCounter(g,work,world.Eaten);
    }
    public void Dispose(){
        foreach(var b in candies)b.Dispose();foreach(var b in crystals)b.Dispose();
        brush.Dispose();pen.Dispose();counter.Dispose();digits.Dispose();
    }
}
