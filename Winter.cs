using System;
using System.Collections.Generic;
using System.Drawing;

enum GiftPhase { Free, Wrapping, Tied, Opening }

sealed class GiftBag {
    public const double IdleSeconds=10, WrapSeconds=1.05, OpenSeconds=.65;
    const double ShakeDistance=15, MaxGap=.85;
    public GiftPhase Phase {get; private set;}
    public int Reversals {get; private set;}
    public double Swing {get; private set;}
    public V Center {get; private set;}
    public V Knot {get{return Center+new V(0,-16);}}
    // The spider may carry the sack away from the pointer; shaking is still read from the mouse.
    public void Hold(V p){Center=p;}
    double idleSince, phaseSince, lastStroke, extreme;
    int direction;
    V previous, origin, axis;
    public double PhaseAge(double now){return Math.Max(0,now-phaseSince);}
    public double Grip(double now){
        double t=PhaseAge(now);
        if(Phase==GiftPhase.Wrapping)return Math.Sin(Math.PI*Math.Min(1,t/WrapSeconds)*.68);
        if(Phase==GiftPhase.Tied)return .84*Math.Max(0,1-t/.6);
        return 0;
    }
    public void Reset(V p,double now){
        Phase=GiftPhase.Free;previous=p;Center=p;idleSince=phaseSince=now;Swing=0;ResetGesture(p,now);
    }
    public void ResetGesture(V p,double now){
        origin=p;direction=0;extreme=0;Reversals=0;lastStroke=now;
    }
    bool Shaken(V p,double now){
        if(now-lastStroke>MaxGap)ResetGesture(previous,now);
        V offset=p-origin;
        if(direction==0){
            if(offset.Length<ShakeDistance)return false;
            axis=offset*(1/offset.Length);direction=1;extreme=offset.Length;lastStroke=now;return false;
        }
        // Measure excursions from each turning point. Per-frame jitter or one long drag
        // does not count as a shake. Horizontal, vertical and diagonal shakes all work.
        double along=offset.Dot(axis),change=direction*(along-extreme);
        if(change>0){extreme=along;lastStroke=now;}
        else if(change<=-ShakeDistance){
            direction=-direction;extreme=along;lastStroke=now;Reversals++;
        }
        // Initial stroke + three direction changes = two out-and-back shakes.
        return Reversals>=3;
    }
    public void Update(V p,Rectangle screen,double now,double dt){
        V movement=p-previous;
        if(movement.Length>0)idleSince=now;
        if(Phase!=GiftPhase.Opening){
            int mx=Math.Min(24,screen.Width/2),my=Math.Min(29,screen.Height/2);
            Center=new V(Math.Max(screen.Left+mx,Math.Min(screen.Right-mx,p.X)),
                         Math.Max(screen.Top+my,Math.Min(screen.Bottom-my,p.Y)));
        }
        double impulse=Math.Max(-18,Math.Min(18,movement.X*.35+movement.Y*.12));
        Swing=Math.Max(-26,Math.Min(26,Swing*Math.Exp(-9*Math.Max(0,dt))+impulse));
        if(Phase==GiftPhase.Free && now-idleSince>=IdleSeconds){
            Phase=GiftPhase.Wrapping;phaseSince=now;ResetGesture(p,now);
        }else if(Phase==GiftPhase.Wrapping || Phase==GiftPhase.Tied){
            if(Shaken(p,now)){Phase=GiftPhase.Opening;phaseSince=idleSince=now;}
            else if(Phase==GiftPhase.Wrapping && now-phaseSince>=WrapSeconds){Phase=GiftPhase.Tied;phaseSince=now;}
        }else if(Phase==GiftPhase.Opening && now-phaseSince>=OpenSeconds){
            Phase=GiftPhase.Free;phaseSince=now;ResetGesture(p,now);
        }
        previous=p;
    }
}

sealed class Candy {
    public V Position;
    public int Style;
    public double Born, Due;
    public bool Visible;
}
sealed class Pickup {
    public V Position;
    public double Born;
    public int Style;
}
sealed class CandyField {
    public const int Limit=5, Goal=25;
    public const double Lifetime=5;
    public readonly Candy[] Slots=new Candy[Limit];
    public readonly List<Pickup> Pickups=new List<Pickup>();
    readonly Random random;
    public CandyField(Random rng){
        random=rng;for(int i=0;i<Slots.Length;i++)Slots[i]=new Candy();
        Reset(0);
    }
    public void Reset(double now){
        Pickups.Clear();
        for(int i=0;i<Slots.Length;i++){
            // Stagger the slots so an entire field never blinks away at once.
            Slots[i].Visible=false;Slots[i].Due=now+i*.68;
        }
    }
    static bool InsideAny(V p,Rectangle[] screens){
        foreach(var screen in screens)if(screen.Contains((int)p.X,(int)p.Y))return true;
        return false;
    }
    V RandomPoint(Rectangle[] screens,V cursor,Candy current){
        // Pick by drawable area, without spawning in gaps between displays or on the taskbar.
        double total=0;foreach(var screen in screens)total+=(double)screen.Width*screen.Height;
        V best=cursor;double bestSpacing=-1;
        for(int attempt=0;attempt<14;attempt++){
            double pick=random.NextDouble()*total;
            var bounds=screens[screens.Length-1];
            foreach(var screen in screens){pick-=(double)screen.Width*screen.Height;if(pick<=0){bounds=screen;break;}}
            int mx=Math.Min(32,Math.Max(0,(bounds.Width-1)/2)),my=Math.Min(27,Math.Max(0,(bounds.Height-1)/2));
            V p=new V(random.Next(bounds.Left+mx,bounds.Right-mx),random.Next(bounds.Top+my,bounds.Bottom-my));
            double spacing=(p-cursor).Length;
            foreach(var slot in Slots)if(slot!=current && slot.Visible)spacing=Math.Min(spacing,(p-slot.Position).Length);
            if(spacing>=78)return p;
            if(spacing>bestSpacing){best=p;bestSpacing=spacing;}
        }
        return best;
    }
    public void Advance(double now,Rectangle[] screens,V cursor){
        Pickups.RemoveAll(delegate(Pickup p){return now-p.Born>=.62;});
        if(screens.Length==0)return;
        foreach(var slot in Slots){
            if(now<slot.Due && (!slot.Visible || InsideAny(slot.Position,screens)))continue;
            slot.Position=RandomPoint(screens,cursor,slot);slot.Style=random.Next(5);
            slot.Visible=true;slot.Born=now;slot.Due=now+Lifetime;
        }
    }
    static double SegmentDistance(V p,V a,V b){
        V v=b-a;double squared=v.Dot(v);
        double t=squared<.0001?0:Math.Max(0,Math.Min(1,(p-a).Dot(v)/squared));
        return (p-a-v*t).Length;
    }
    public int Eat(V from,V to,double radius,double now){
        int count=0;
        foreach(var slot in Slots){
            if(!slot.Visible || SegmentDistance(slot.Position,from,to)>radius)continue;
            Pickups.Add(new Pickup{Position=slot.Position,Born=now,Style=slot.Style});
            slot.Visible=false;slot.Due=now+Lifetime;count++;
        }
        return count;
    }
}

enum Home { Out, Retreating, Resting }

sealed class WinterWorld {
    public const double DenHeading=Math.PI*.75; // head down, facing the middle of the screen
    public Home State {get; private set;}
    public Rectangle DenArea {get; private set;}
    // How far the web gives under the spider, and where. A damped spring, so it bounces.
    public double Sag {get; private set;}
    public V SagAt {get; private set;}
    double sagSpeed;
    public bool WebStill {get{return Math.Abs(Sag)<.004 && Math.Abs(sagSpeed)<.03;}}
    // A caught pointer is hauled to the web, where the spider sits and examines it.
    public bool Hauling {get; private set;}
    public bool Watching {get; private set;}
    double haulSince, arrivedAt;
    V caught, held;
    public readonly Spider Spider;
    public readonly GiftBag Bag=new GiftBag();
    public readonly CandyField Field;
    public int Eaten {get; private set;}
    public bool Hunting {get; private set;}
    public double Now {get{return Spider.Time;}}
    public WinterWorld(Random rng){
        Spider=new Spider(new V());Field=new CandyField(rng);
    }
    public void SelectMode(bool hunting,bool restart){
        if(Hunting==hunting && !restart)return;
        StopHaul();
        Hunting=hunting;if(restart)Eaten=0;
        Spider.SetGrowth(Hunting?Eaten/(double)CandyField.Goal:1,true);
        Field.Reset(Now);
    }
    // Send the spider home to the top-right corner of this work area.
    public void Retreat(Rectangle work){
        StopHaul();
        State=Home.Retreating;DenArea=work;
        Spider.SizeCap=Spider.DenSize;Spider.Grip=0;
    }
    // Start already curled up in the web, without the walk.
    public void Settle(Rectangle work){
        Retreat(work);
        Spider.Tuck=1;Spider.Heading=DenHeading;
        Spider.SetGrowth(Hunting?Eaten/(double)CandyField.Goal:1,true);
        Spider.Reset(Den.Hub(work));State=Home.Resting;arrivedAt=Now-10;
    }
    // Off duty the spider fades away shortly after reaching its corner.
    public double Visibility {get{
        return State==Home.Resting?Math.Max(0,Math.Min(1,1-(Now-arrivedAt-.4)/.7)):1;
    }}
    void StopHaul(){
        if(!Hauling)return;
        Hauling=Watching=false;
        Spider.SizeCap=0;Spider.Tuck=0;Spider.Probe=0;
    }
    void Haul(Rectangle active,Rectangle[] work,double elapsed){
        if(!Hauling){
            Hauling=true;Watching=false;haulSince=Now;caught=Bag.Center;
            DenArea=Array.Find(work,delegate(Rectangle r){return r.IntersectsWith(active);});
            if(DenArea.IsEmpty)DenArea=active;
            Spider.SizeCap=Spider.DenSize;
        }
        V hub=Den.Hub(DenArea);
        if((hub-Spider.Center).Length<90)Spider.Tuck=Math.Min(.35,Spider.Tuck+Math.Max(0,elapsed));
        // Once seated it tilts its head from side to side, studying the catch.
        Spider.Grip=Watching?0:.9;Spider.Ribbon=Bag.Knot;
        Spider.Walk(hub,DenHeading+(Watching?.17*Math.Sin(Now*1.6):0),elapsed);
        if(Spider.Parked)Watching=true;
        double reach=Math.Max(42*Spider.Size,58);
        if(Watching){
            held=hub+new V(Math.Cos(DenHeading),Math.Sin(DenHeading))*reach;
            Spider.Probe=Math.Min(1,Spider.Probe+Math.Max(0,elapsed)*2);
        }else held=caught+(Spider.Center+Spider.Offset(0,reach)-caught)*Math.Min(1,(Now-haulSince)/.25);
        Spider.ProbeAt=held;Bag.Hold(held);
    }
    public void Rest(double elapsed){
        if(State==Home.Out)return;
        V hub=Den.Hub(DenArea);
        if((hub-Spider.Center).Length<90)Spider.Tuck=Math.Min(1,Spider.Tuck+Math.Max(0,elapsed)*3);
        Spider.Walk(hub,DenHeading,elapsed);
        if(State==Home.Retreating && Spider.Parked){State=Home.Resting;arrivedAt=Now;}
        Press(elapsed);
    }
    void Press(double elapsed){
        if(DenArea.IsEmpty)return;
        double away=(Spider.Center-Den.Hub(DenArea)).Length;
        double weight=Math.Max(0,Math.Min(1,(235-away)/110))*Visibility;
        if(weight>0)SagAt=Spider.Center;
        double left=Math.Min(.25,Math.Max(0,elapsed));
        while(left>0){
            double dt=Math.Min(1.0/60,left);left-=dt;
            sagSpeed+=(130*(weight-Sag)-9*sagSpeed)*dt;Sag+=sagSpeed*dt;
        }
    }
    // The display holding the web was removed or resized.
    public void MoveDen(Rectangle work){DenArea=work;Sag=sagSpeed=0;}
    public void Resume(V p,Rectangle screen){
        bool walk=State!=Home.Out && screen.IntersectsWith(DenArea);
        State=Home.Out;Spider.Tuck=0;Spider.SizeCap=0;Spider.Probe=0;
        // On the home screen the spider charges out of its web; elsewhere it enters beside the pointer.
        if(!walk)Arrive(p,screen);
        Bag.Reset(p,Now);Field.Reset(Now);
    }
    public void Arrive(V p,Rectangle screen){
        double gap=26*Spider.Size;
        // Approach from inside the new screen even when the pointer is at its left edge.
        double dx=p.X-screen.Left>gap?-gap:gap;
        Spider.Reset(new V(Math.Max(screen.Left,Math.Min(screen.Right-1,p.X+dx)),p.Y));
        Bag.ResetGesture(p,Now);
    }
    public void Tick(V cursor,Rectangle active,Rectangle[] work,double elapsed){
        double now=Now+Math.Max(0,elapsed);
        Bag.Update(cursor,active,now,elapsed);
        if(Bag.Phase==GiftPhase.Tied && (Hauling || Bag.PhaseAge(now)>=.6)){
            Haul(active,work,elapsed);Press(elapsed);Field.Advance(now,work,cursor);return;
        }
        // Shaken loose: the sack bursts open where the spider was holding it.
        if(Hauling && Bag.Phase==GiftPhase.Opening)Bag.Hold(held);
        StopHaul();
        Spider.Ribbon=Bag.Knot;Spider.Grip=Bag.Grip(now);
        V oldMouth=Spider.Mouth;
        Spider.Tick(cursor,elapsed);
        Press(elapsed);
        Field.Advance(now,work,cursor);
        if(Hunting && Bag.Phase==GiftPhase.Free){
            int ate=Field.Eat(oldMouth,Spider.Mouth,12+2.2*Spider.Size,now);
            if(ate>0){
                Eaten=Math.Min(CandyField.Goal,Eaten+ate);
                Spider.SetGrowth(Eaten/(double)CandyField.Goal,false);
            }
        }
    }
}
