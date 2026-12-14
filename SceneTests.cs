using System;
using System.Drawing;

// Exercises the real simulation with a deterministic clock and synthetic pointer positions.
// The live smoke test also runs the WinForms menu, hotkey, tray artwork and layered windows.
static class SceneTests {
    static void Check(bool success,string detail){if(!success)throw new InvalidOperationException(detail);}
    static bool Near(double a,double b){return Math.Abs(a-b)<.00001;}
    public static void Run(){
        CheckFootprints();CheckGait();CheckLegs();CheckDen();CheckCatch();CheckSlots();CheckGift();PlayRound();
    }
    static void CheckFootprints(){
        var s=new Spider(new V(100,50));
        using(var ink=new Ink()){
            ink.Stamp(new V(9,8),0,s.Size);
            s.Tick(s.Center,1.9);ink.Advance(s);Check(ink.MarkCount==1,"Premature repair");
            ink.Stamp(new V(10,8),s.Time,s.Size);
            s.Tick(s.Center,1.99);ink.Advance(s);Check(ink.MarkCount==1,"Restamped mark");
            s.Tick(s.Center,.02);ink.Advance(s);Check(ink.MarkCount==0,"Mark expiry");
        }
    }
    static void CheckGait(){
        Spider large=new Spider(new V()), small=new Spider(new V());
        small.SetGrowth(0,true);
        Check(Near(large.Size,Spider.FullSize) && small.Size==Spider.SmallSize,"Model scale");
        int contacts=0;large.Landed=delegate(V toe){contacts++;};
        V far=new V(10000,0);
        for(int i=0;i<130;i++){large.Tick(far,.032);small.Tick(far,.032);}
        Check(large.Center.X>2300 && large.Center.X<3100 && small.Center.X>large.Center.X,"Physical walking speeds");
        Check(contacts>=8,"Heavy footfalls");
        foreach(var s in new Spider[]{small,large}){
            for(int i=0;i<4000;i++){
                V target=new V(Math.Cos(i*.008)*1200-300,Math.Sin(i*.012)*750);
                s.Tick(target,i%17==0?.23:.031);
                for(int leg=0;leg<8;leg++){
                    V foot=s.Toe(leg);double distance=(s.Center-foot).Length;
                    Check(!double.IsNaN(distance) && distance<225*s.Size,"Gait reach");
                }
            }
        }
        // A candy underneath a stationary large spider must also be reachable.
        V under=large.Center;
        for(int i=0;i<180;i++)large.Tick(under,.032);
        Check((large.Mouth-under).Length<2,"Reach underneath body");
    }
    static double Turn(V from,V to){return Math.Atan2(from.X*to.Y-from.Y*to.X,from.Dot(to));}
    // Violent reversals: no leg may overstretch, fold into the body or snap a knee to the other side.
    static void CheckLegs(){
        foreach(double growth in new double[]{0,.5,1}){
            var s=new Spider(new V());s.SetGrowth(growth,true);
            var random=new Random(5);V target=new V();
            for(int frame=0;frame<6000;frame++){
                if(frame%9==0)target=s.Center+new V(random.Next(-900,901),random.Next(-900,901));
                s.Tick(target,.03);
                for(int leg=0;leg<8;leg++){
                    V hip=s.Hip(leg),toe=s.Toe(leg);
                    double length=(toe-hip).Length/s.Size;
                    Check(length>15 && length<105,"Leg length "+length);
                    int expected=(leg<4?-1:1)*(leg%4<2?1:-1);
                    Check(Turn(toe-hip,s.Knee(leg)-hip)*expected>0,"Knee flipped on leg "+leg);
                    Check((s.Knee(leg)-hip).Length/s.Size<70 && (toe-s.Ankle(leg)).Length/s.Size<55,"Bone stretched");
                }
            }
        }
    }
    static void CheckDen(){
        var w=new WinterWorld(new Random(3));
        var screen=new Rectangle(0,0,1600,900);var work=new Rectangle[]{screen};
        w.Settle(screen);
        Check(w.State==Home.Resting && (w.Spider.Center-Den.Hub(screen)).Length<1,"Starts in the web");
        for(int i=0;i<60;i++)w.Rest(.03);
        Check(w.WebStill,"Hidden spider bent the web");
        V p=new V(500,600);w.Resume(p,screen);
        Check(w.State==Home.Out && (w.Spider.Center-Den.Hub(screen)).Length<1,"Leaves from the web");
        for(int i=0;i<90;i++)w.Tick(p,screen,work,.03);
        Check((w.Spider.Mouth-p).Length<3 && Near(w.Spider.Size,Spider.FullSize),"Reached pointer");
        w.Retreat(screen);
        for(int i=0;i<200;i++)w.Rest(.03);
        Check(w.State==Home.Resting && (w.Spider.Center-Den.Hub(screen)).Length<2 && Near(w.Spider.Size,Spider.DenSize),"Walked home");
        Check(w.Visibility==0,"Visible while inactive");
        Check(w.WebStill,"Web did not spring back");
        // Tying the sack is done by the fangs; the front legs stay on the ground.
        var s=new Spider(new V());s.Ribbon=new V(100,0);
        V idle=s.FangTip(1),toe=s.Toe(0);s.Grip=1;
        Check((s.FangTip(1)-s.Ribbon).Length<20 && (s.FangTip(1)-idle).Length>5,"Fangs tie the knot");
        Check((s.Toe(0)-toe).Length<.001,"Front leg moved");
    }
    // A tied pointer is carried to the web and examined there until it is shaken free.
    static void CheckCatch(){
        var w=new WinterWorld(new Random(11));
        var screen=new Rectangle(0,0,1600,900);var work=new Rectangle[]{screen};
        w.Settle(screen);Check(w.Visibility==0,"Visible before activation");
        V p=new V(500,600);w.Resume(p,screen);
        Check(w.Visibility==1,"Invisible after activation");
        for(int i=0;i<600;i++)w.Tick(p,screen,work,.03);
        V hub=Den.Hub(screen);
        Check(w.Bag.Phase==GiftPhase.Tied && w.Hauling && w.Watching,"Did not take the catch home");
        Check((w.Spider.Center-hub).Length<3 && (w.Bag.Center-hub).Length<120,"Spider and sack in the web");
        Check(w.Sag>.7,"Web gives under the spider");
        double touched=1000;
        for(int i=0;i<100;i++){w.Tick(p,screen,work,.03);touched=Math.Min(touched,(w.Spider.Toe(0)-w.Bag.Center).Length);}
        Check(touched<50,"Front leg touches the sack");
        for(int i=0;i<8;i++)w.Tick(p+new V(i%2==0?40:-40,0),screen,work,.1);
        Check(!w.Hauling && w.Bag.Phase!=GiftPhase.Tied,"Shaking did not free the pointer");
        for(int i=0;i<200;i++)w.Tick(p,screen,work,.03);
        Check((w.Spider.Mouth-p).Length<3 && Near(w.Spider.Size,Spider.FullSize),"Chasing again");
    }
    static void CheckSlots(){
        var field=new CandyField(new Random(89));
        var screens=new Rectangle[]{new Rectangle(-1500,-120,1050,760),new Rectangle(0,0,1200,680)};
        V cursor=new V(150,90);
        for(int i=0;i<=300;i++)field.Advance(i*.01,screens,cursor);
        Check(field.Slots.Length==5,"Global candy cap");
        foreach(var c in field.Slots)Check(c.Visible &&
            Array.Exists(screens,delegate(Rectangle r){return r.Contains((int)c.Position.X,(int)c.Position.Y);}),"Candy in monitor gap");
        var first=field.Slots[0];var eaten=field.Slots[1];
        var old=first.Position;double thirdBorn=field.Slots[2].Born;
        field.Advance(4.99,screens,cursor);Check((old-first.Position).Length==0,"Candy moved early");
        Check(field.Eat(eaten.Position,eaten.Position,1,4.99)==1 && !eaten.Visible,"Collection removes one slot");
        field.Advance(5,screens,cursor);
        Check(Near(first.Born,5) && (first.Position-old).Length>1 && !eaten.Visible &&
              Near(field.Slots[2].Born,thirdBorn),"Independent five-second relocation");
        field.Advance(9.98,screens,cursor);Check(!eaten.Visible,"Early candy respawn");
        field.Advance(10,screens,cursor);Check(eaten.Visible && Near(eaten.Due,15),"Five-second collection cooldown");
        var tiny=new Rectangle[]{new Rectangle(-11,34,1,1)};
        field.Advance(20,tiny,cursor);
        foreach(var c in field.Slots)Check(c.Position.X==-11 && c.Position.Y==34,"Tiny/removed monitor");
    }
    static void CheckGift(){
        var bag=new GiftBag();
        Rectangle r=new Rectangle(-1600,-30,1550,900);
        V p=new V(-600,350);bag.Reset(p,0);
        bag.Update(p,r,9.999,.03);Check(bag.Phase==GiftPhase.Free,"Early wrapping");
        V moved=p+new V(1,0);bag.Update(moved,r,10,.001);
        bag.Update(moved,r,19.999,.03);Check(bag.Phase==GiftPhase.Free,"Movement must restart idle clock");
        bag.Update(moved,r,20,.001);Check(bag.Phase==GiftPhase.Wrapping,"Ten-second wrap");
        bag.Update(moved,r,20.5,.5);Check(bag.Grip(20.5)>0,"Claws gathering ribbon");
        bag.Update(moved,r,21.1,.6);Check(bag.Phase==GiftPhase.Tied,"Tied bag after animation");
        for(int i=1;i<=5;i++)bag.Update(moved+new V(i*24,0),r,21.1+i*.1,.1);
        Check(bag.Phase==GiftPhase.Tied && bag.Reversals==0,"Straight drag unlocked cursor");
        V basePoint=moved+new V(120,0);
        bag.Update(basePoint,r,23,1.4);
        for(int i=1;i<=8;i++)bag.Update(basePoint+new V(0,i%2),r,23+i*.03,.03);
        Check(bag.Phase==GiftPhase.Tied && bag.Reversals==0,"Jitter unlocked bag");
        // Two vertical back-and-forth shakes; direction detection is not hardcoded to X.
        for(int i=0;i<4;i++){
            bag.Update(basePoint+new V(0,i%2==0?34:-34),r,23.5+i*.12,.12);
            if(i<3)Check(bag.Phase==GiftPhase.Tied,"Unlocked before second shake");
        }
        Check(bag.Phase==GiftPhase.Opening,"Shake release");
        V end=basePoint+new V(0,-34);
        bag.Update(end,r,24.8,.82);Check(bag.Phase==GiftPhase.Free,"Bag release animation");
        bag.Update(end,r,33,.03);Check(bag.Phase==GiftPhase.Free,"Instant recapture");
        bag.Reset(end,42);bag.Update(end,r,42,.03);Check(bag.Phase==GiftPhase.Free,"Resume resets gift");
    }
    static void PlayRound(){
        var w=new WinterWorld(new Random(291));
        var work=new Rectangle[]{new Rectangle(0,0,1100,680)};V p=new V(400,270);
        w.Resume(p,work[0]);Check(!w.Hunting && w.Spider.Size==Spider.FullSize,"Standard on startup");
        w.Tick(p,work[0],work,.02);
        var sweet=w.Field.Slots[0];sweet.Position=w.Spider.Mouth;
        w.Tick(p,work[0],work,.02);
        Check(sweet.Visible && w.Eaten==0,"Standard mode collected candy");
        w.SelectMode(true,false);Check(w.Hunting && w.Eaten==0 && w.Spider.Size==Spider.SmallSize,"Growth start");
        w.Tick(p,work[0],work,.02);
        w.Field.Slots[0].Position=new V(900,420);
        p=w.Field.Slots[0].Position;
        w.Tick(p,work[0],work,.02);
        Check(w.Eaten==0 && w.Field.Slots[0].Visible,"Pointer alone collected candy");
        double lastSpeed=w.Spider.MaxSpeed,lastSize=w.Spider.Size;
        // Steer only the pointer towards real randomly placed candies for the entire round.
        for(int frame=0;frame<10000 && w.Eaten<CandyField.Goal;frame++){
            Candy target=null;double best=double.MaxValue;
            foreach(var c in w.Field.Slots)if(c.Visible){
                double distance=(c.Position-w.Spider.Mouth).Length;
                double travel=distance/w.Spider.MaxSpeed;
                double cost=distance+(c.Due-w.Now<travel+.18?3000:0);
                if(cost<best){best=cost;target=c;}
            }
            if(target!=null)p=target.Position;
            w.Tick(p,work[0],work,1.0/30);
            Check(w.Spider.MaxSpeed<=lastSpeed && w.Spider.Size>=lastSize,"Growth/speed progression");
            lastSize=w.Spider.Size;lastSpeed=w.Spider.MaxSpeed;
        }
        Check(w.Eaten==25,"Full 25-candy round, actual score "+w.Eaten);
        for(int i=0;i<200;i++)w.Tick(p,work[0],work,1.0/30);
        Check(w.Eaten==25 && w.Spider.Size==Spider.FullSize && Near(w.Spider.MaxSpeed,720),"Maximum at 25");
        w.Resume(p,work[0]);Check(w.Eaten==25 && w.Bag.Phase==GiftPhase.Free,"Pause/resume preserves score");
        w.SelectMode(false,false);w.SelectMode(true,false);Check(w.Eaten==25,"Mode switch lost score");
        w.SelectMode(true,true);Check(w.Eaten==0 && w.Spider.Size==Spider.SmallSize,"Restart round");
    }
}
