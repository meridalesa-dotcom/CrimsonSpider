using System;
using System.Drawing;

// The web in the top-right corner of a work area: where the spider takes its catch and
// where it retreats before disappearing.
static class Den {
    const int Spokes=15, Inset=160;
    const double Radius=205;
    public static V Hub(Rectangle work){return new V(work.Right-Inset,work.Top+Inset);}
    // Weight on the silk: nearby threads drop and draw in towards it, anchors stay put.
    static V Sag(Rectangle work,V p,V load,double sag){
        if(Math.Abs(sag)<.001)return p;
        V to=load-p;
        double near=Math.Exp(-to.Dot(to)/(2*105.0*105.0));
        double reach=(p-Hub(work)).Length/(Radius+30);
        double free=Math.Max(0,1-reach*reach*reach)
            *Math.Max(0,Math.Min(1,(work.Right-p.X)/55))*Math.Max(0,Math.Min(1,(p.Y-work.Top)/55));
        return p+(new V(0,27)+to*.11)*(sag*near*free);
    }
    static double Length(double angle){
        double c=Math.Cos(angle),s=Math.Sin(angle),length=Radius+22*Math.Sin(angle*3+1);
        // Threads pointing at the screen edges stop there, as if glued to them.
        if(c>0)length=Math.Min(length,Inset/c);
        if(s<0)length=Math.Min(length,-Inset/s);
        return length;
    }
    static V Point(V hub,double angle,double radius){return hub+new V(Math.Cos(angle),Math.Sin(angle))*radius;}
    static void Thread(Graphics g,Pen pen,V a,V b,double alpha,float width){
        pen.Width=width+1.4f;pen.Color=Color.FromArgb((int)(95*alpha),40,16,28);g.DrawLine(pen,a.P,b.P);
        pen.Width=width;pen.Color=Color.FromArgb((int)(205*alpha),238,238,246);g.DrawLine(pen,a.P,b.P);
    }
    // Fixed pseudo-random value in 0..1: the web is irregular but never flickers.
    static double Noise(int n){double x=Math.Sin(n*12.9898+4.137)*43758.5453;return x-Math.Floor(x);}
    // A point on a spoke. Spokes sag sideways a little instead of running dead straight.
    static V Node(V hub,double angle,double length,int spoke,double radius){
        radius=Math.Min(radius,length);
        double bend=(Noise(spoke+71)-.5)*19*Math.Sin(Math.PI*radius/Math.Max(1,length));
        return Point(hub,angle,radius)+new V(-Math.Sin(angle),Math.Cos(angle))*bend;
    }
    // load is where the spider presses on the web, sag how hard (it overshoots while bouncing).
    public static void Draw(Graphics g,Rectangle work,V load,double sag,double time){
        if(work.IsEmpty)return;
        const double alpha=1;
        V hub=Hub(work);
        using(var pen=new Pen(Color.White))using(var drop=new SolidBrush(Color.White)){
            var angles=new double[Spokes];var lengths=new double[Spokes];
            Action<V,V,double,float> silk=delegate(V a,V b,double strength,float width){
                Thread(g,pen,Sag(work,a,load,sag),Sag(work,b,load,sag),strength,width);
            };
            for(int i=0;i<Spokes;i++){
                angles[i]=i*Math.PI*2/Spokes+(Noise(i)-.5)*.34;
                lengths[i]=Math.Min(Length(angles[i]),Radius+(Noise(i+23)-.45)*70);
                // Every thread that reaches a screen edge stays attached to it.
                if(Length(angles[i])<Radius-25)lengths[i]=Length(angles[i]);
                V from=hub;
                for(int step=1;step<=8;step++){
                    V to=Node(hub,angles[i],lengths[i],i,lengths[i]*step/8);
                    silk(from,to,alpha,Noise(i+5)<.3?1.6f:1f);from=to;
                }
            }
            silk(new V(work.Right,work.Top),Point(hub,-Math.PI/4,37),alpha,1.5f);
            const int rings=11;
            for(int n=0;n<rings*Spokes;n++){
                int ring=n/Spokes,i=n%Spokes,next=(i+1)%Spokes;
                double first=16+ring*17.5+(Noise(ring*31+i)-.5)*17;
                double second=16+ring*17.5+(Noise(ring*31+next)-.5)*17;
                if(first>lengths[i] && second>lengths[next])continue;
                V a=Node(hub,angles[i],lengths[i],i,first),b=Node(hub,angles[next],lengths[next],next,second);
                double torn=Noise(n+301);
                if(ring>2 && torn<.13){
                    // A broken strand leaves a loose end drooping from one side.
                    if(torn<.07)silk(a,a+(b-a)*(.2+Noise(n+9)*.3)+new V(0,9+Noise(n+17)*19),alpha*.65,.7f);
                    continue;
                }
                V dip=(a+b)*.5; dip=dip+(hub-dip)*(.03+Noise(n+503)*.19);
                float width=Noise(n+97)<.18?1.3f:.75f;
                silk(a,dip,alpha*.8,width);silk(dip,b,alpha*.8,width);
                if(n%13==4){
                    int glow=(int)((150+105*Math.Sin(time*2+n))*alpha);
                    float r=(float)(1.6+Noise(n+41)*1.4);
                    drop.Color=Color.FromArgb(Math.Max(0,Math.Min(255,glow)),255,60,66);
                    V dew=Sag(work,a,load,sag);
                    g.FillEllipse(drop,(float)dew.X-r,(float)dew.Y-r,2*r,2*r);
                }
            }
            // Stray repair threads criss-cross a few sectors and tangle the middle.
            for(int k=0;k<22;k++){
                int i=(int)(Noise(k+600)*Spokes),next=(i+(k<9?2:4))%Spokes;
                double from=k<9?55+Noise(k+640)*120:5+Noise(k+640)*38;
                double to=k<9?from+(Noise(k+680)-.5)*90:5+Noise(k+680)*38;
                silk(Node(hub,angles[i],lengths[i],i,from),Node(hub,angles[next],lengths[next],next,to),alpha*.45,.6f);
            }
        }
    }
}
