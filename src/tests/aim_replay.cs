// Deterministic coupling between yaw, pitch and roll, sent only to a virtual target.
// Build with Controller.cs. No real mouse, radio, config or GUI access.
using System;
using System.Collections.Generic;
using System.Drawing;
using HeadPilot;
class Replay : ITarget {
    readonly List<InputEvent> clicks=new List<InputEvent>();
    Controller c;
    int x=960,y=540,x0,y0,step;
    double max,err;
    long t=1000;
    bool started;
    public bool Move(int a,int b){
        x=a;y=b;
        if(started)max=Math.Max(max,Dist());
        return true;
    }
    double Dist(){return Math.Sqrt((x-x0)*(x-x0)+(y-y0)*(y-y0));}
    public bool Send(InputEvent e){clicks.Add(e);err=Math.Max(err,Dist());return true;}
    double baseY,baseP;
    void Segment(int ms,double a,double b,int sign,int headStart=0){
        int n=Math.Max(1,(int)Math.Round(ms/(double)step));
        for(int i=1;i<=n;++i){
            double fraction=i/(double)n;
            double k=a+(b-a)*fraction;
            // Real tilts also move the head slightly in both pointing axes.
            double xy=a+(b-a)*Math.Min(1,fraction+headStart/(double)ms);
            var p=new Pose(baseY+sign*xy*2.5,baseP-xy*1.9,sign*k*13);
            c.Feed(p,t+=step);
        }
    }
    bool Test(int mode,int interval,int ramp,int side,bool twice,int lead,int smooth,int dead){
        step=interval;
        var o=new Options{Mode=mode,SpeedX=70,SpeedY=70,Smooth=smooth,Dead=dead,Accel=35,
            East=8.15,West=4.94,North=5.49,South=6.31,Calibrated=true};
        c=new Controller(o,this);
        c.Start(new Pose(),t,new Rectangle(0,0,1920,1080),x,y);
        if(mode!=2){baseY=-2.3;baseP=1.7;}
        Segment(1100,0,0,side);x0=x;y0=y;started=true;
        for(int j=0;j<(twice?2:1);j++){
            Segment(ramp,0,1,side,lead);
            Segment(135,1,1,side);
            Segment(150,1,0,side);
            Segment(105,0,0,side);
        }
        Segment(750,0,0,side);
        var expected=twice?InputEvent.Double:side<0?InputEvent.Left:InputEvent.Right;
        bool match=clicks.Count==1 && clicks[0]==expected;
        if(mode==1 && interval==10 && ramp==200 && smooth==78 && lead==0)
            Console.WriteLine("{0,-7}  target=({1},{2})  click error={3:F1}px  max displacement={4:F1}px  final error={5:F1}px  events={6}",
                expected,x0,y0,err,max,Dist(),String.Join(",",clicks));
        return match && err<=1 && Dist()<=1 && (lead!=0 || max<=1);
    }
    static int Main(){
        int total=0,fail=0;
        double worst=0;
        foreach(int mode in new[]{0,1,2})
        foreach(int step in new[]{10,16,20,33})
        foreach(int ramp in new[]{95,200,310})
        foreach(int side in new[]{-1,1})
        foreach(bool twice in new[]{false,true})
        foreach(int lead in new[]{0,30})
        foreach(int smooth in new[]{0,42,78,100}){
            if(twice && (side>0 || ramp>200))continue;
            var a=new Replay();
            total++;
            if(!a.Test(mode,step,ramp,side,twice,lead,smooth,smooth==78?44:14)){
                if(fail<6)Console.WriteLine("Mismatch: mode={0} dt={1} ramp={2} side={3} double={4} lead={5} smooth={6} click={7:F1} peak={8:F1} end={9:F1} events={10}",
                    mode,step,ramp,side,twice,lead,smooth,a.err,a.max,a.Dist(),String.Join(",",a.clicks));
                fail++;
            }
            worst=Math.Max(worst,a.err);
        }
        Console.WriteLine("Virtual tilt replays: {0} passed, {1} failed, worst click error {2:F1}px",total-fail,fail,worst);
        return fail==0?0:1;
    }
}
