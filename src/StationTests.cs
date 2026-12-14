using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Collections.Generic;
using RectI=System.Drawing.Rectangle;
namespace HeadPilot {
partial class Tests {
    static double[] SampleFeature(double x,double y,int i){
        return new[]{.25*(x-.5),.16*(y-.5),.01*Math.Cos(i),.35+.01*Math.Sin(i),
            .52+.01*Math.Sin(i*.5),.43+.004*Math.Cos(i),.24,.02,.09,.27};
    }
    static Lesson Collect(Personal saved,bool quick){
        var task=new Lesson(saved,quick);
        long t=5000;int iterations=0;
        while(!task.Done && iterations++<6000){
            int i=task.Step;
            var p=task.Target; t+=33;
            var frame=new EyeFrame{At=t,Good=true,Count=1,Features=SampleFeature(p.X,p.Y,i)};
            task.Tick(frame,t);
            // Duplicate callbacks must never count twice.
            task.Tick(frame,t+1);
        }
        if(!task.Done)throw new Exception("lesson stalled "+task.Hint);
        return task;
    }
    static readonly RectI viewport=new RectI(0,0,1921,1081);
    class Rig {
        public Sight S=new Sight();
        public Practice P=new Practice();
        public EyePointer E;
        public long T=10000;
        public int Opened,Hidden;
        public Rig(Options o){
            E=new EyePointer(o,P,viewport,T,false);
            E.OnZoom=(p,z)=>{Opened++;return true;};E.HideZoom=()=>{Hidden++;};
        }
        public void Look(int ms,double x=.5,double y=.5,int closed=0,bool ok=true){
            for(int k=0;k<ms;k+=30){
                T+=30;
                var f=new EyeFrame{At=T,Good=ok,Count=ok?1:0,Left=(closed&1)!=0,Right=(closed&2)!=0};
                f.L=f.Left?.94:.08;f.R=f.Right?.93:.05;
                S.Face=f;S.Valid=f.Open;S.Quiet=380;S.Pos=new Point(x,y);S.At=T;
                E.Check(S,T,true);
            }
        }
    }
    void Verify21(Personal source){
        var filter=new AdaptiveGaze();
        var centre=new Point(.5,.5);
        filter.Apply(centre,33,true,1);
        var spike=filter.Apply(new Point(.92,.07),33,false,1);
        Verify(spike==centre&&filter.Apply(centre,33,false,1)==centre,"isolated jump suppressed");
        double original=0,smoothed=0;
        var prev=centre;var random=new Random(2121);
        for(int i=0;i<300;i++){
            var p=new Point(.5+(random.NextDouble()-.5)*.14,.5+(random.NextDouble()-.5)*.14);
            var d=p-prev;prev+=d*(1-Math.Exp(-33.0/(d.Length>.085?45:145)));
            var measured=filter.Apply(p,33,false,1);
            original+=(prev-centre).LengthSquared;smoothed+=(measured-centre).LengthSquared;
        }
        Verify(smoothed<original*.85,"synthetic fixation RMS 2.1/2.0 "+Math.Sqrt(smoothed/original).ToString("0.00"));
        Point jump=new Point();
        for(int i=0;i<5;i++)jump=filter.Apply(new Point(.85,.3),33,false,1);
        Verify((jump-new Point(.85,.3)).Length<.045,"saccade follows within five 30Hz frames");
        Verify(filter.Apply(centre,500,false,1)==centre,"frame loss resets filter");
        var align=new Lesson(null,false,true);
        for(int j=0;j<500&&!align.Done;j++){
            var p=align.Target;
            var f=SampleFeature(p.X+.065,p.Y-.075,0);f[4]+=.035;
            var t=12000+j*33;
            align.Tick(new EyeFrame{At=t,Good=true,Features=f},t);
        }
        Verify(align.Done&&align.Rows.Count==3,"three-dot session check");
        var adjusted=source.Correct(align.Rows);
        Point estimate;
        Verify(adjusted!=null&&adjusted.Predict(align.Rows[0].F,out estimate)&&(estimate-centre).Length<.03,"translation bias corrected");
        Verify(source.Baseline==null&&source.Shift.Length==0,"session correction does not mutate profile");
        align.Rows[2].F[0]-=.2;
        Verify(source.Correct(align.Rows)==null,"inconsistent re-centre rejected");
        var test=Collect(null,true);
        var profile=Personal.Train(test.Rows,0,"test",1920,1080,true);
        for(int i=0;i<5;i++)profile.Validation[test.Rows[i]]=500+i;
        Verify(test.Retry(profile)&&test.Length==3&&test.Reviewing,"retest targets limited to three");
        for(int i=0;i<450&&!test.Done;i++){
            int t=30000+i*33;
            test.Tick(new EyeFrame{At=t,Good=true,Features=SampleFeature(test.Target.X,test.Target.Y,1)},t);
        }
        Verify(test.Done&&test.Rows.Count==16&&!test.Retry(profile),"retest replaces observations without looping");
    }
    void RunStation(){
        var l=new Lesson(null,true);
        for(long t=5000;t<8500;t+=30)l.Tick(new EyeFrame{At=t,Good=true,Left=true},t);
        Verify(l.Step==0 && l.Fraction==0,"no calibration on closed eye");
        var f=new EyeFrame{At=9000,Good=true,Features=SampleFeature(.5,.5,0)};
        for(int i=0;i<120;i++)l.Tick(f,9000+i*30);
        Verify(l.Step==0,"stale and duplicate frames excluded");
        var quick=Collect(null,true);
        Verify(quick.Rows.Count==16&&quick.Rows.Select(a=>a.X).Distinct().Count()==4&&quick.Rows.Select(a=>a.Y).Distinct().Count()==4,"16 fixation full-area scan");
        var q=Personal.Train(quick.Rows,0,"A",1920,1080,true);
        Point point;
        Verify(q!=null&&q.Predict(SampleFeature(.86,.18,0),out point)&&(point-new Point(.86,.18)).Length<.065,"quick screen regression");
        Verify(q!=null&&q.MedianError>=0&&q.MedianError<130&&q.P90>=q.MedianError,"held out error measured "+q.MedianError+" px / "+q.P90+" px");
        Verify(q.Matches(0,"A",1920,1080)&&!q.Matches(1,"A",1920,1080)&&!q.Matches(0,"B",1920,1080)&&!q.Matches(0,"A",2560,1440),"device and resolution guard");
        Verify(!q.Predict(SampleFeature(20,.5,0),out point)&&!q.Predict(SampleFeature(.3,double.NaN,0),out point),"out of range and non-finite predictions rejected");
        var bad=quick.Rows.Select(a=>new Observation{X=a.X,Y=a.Y,F=SampleFeature(.5,.5,0)}).ToList();
        Verify(Personal.Train(bad,0,"A",1920,1080,true)==null,"constant input rejected");
        foreach(var a in bad)a.F=SampleFeature(a.X,.5,0);
        Verify(Personal.Train(bad,0,"A",1920,1080,true)==null,"one-axis calibration rejected");
        Verify(Personal.Train(quick.Rows.Take(15).ToList(),0,"A",1920,1080,true)==null&&Personal.Train(quick.Rows,0,"A",1920,1080)==null,"incomplete data rejected");
        var full=Collect(null,false);
        var saved=Personal.Train(full.Rows,0,"A",1920,1080);
        Verify(saved!=null&&saved.Samples.Count==48&&saved.MedianError<40,"three rounds of training");
        Verify21(saved);
        var refine=Collect(saved,false);
        var improved=Personal.Train(refine.Rows,0,"A",1920,1080);
        Verify(improved!=null&&improved.Samples.Count==57&&saved.Samples.Count==48,"9 additional points keep previous profile intact");
        string path=Path.Combine(Path.GetTempPath(),"hp2-unit-"+Guid.NewGuid().ToString("N")+".xml");
        try{
            Verify(saved.Save(path)&&Personal.Read(path).Samples.Count==48,"local profile reconstruction");
            Verify(improved.Save(path)&&Personal.Read(path).Samples.Count==57&&Personal.Read(path+".previous").Samples.Count==48,"previous profile retained");
            File.WriteAllText(path,"<broken/>");
            Verify(Personal.Read(path)==null,"invalid profile ignored");
        }finally{foreach(string file in new[]{path,path+".previous",path+".new"})if(File.Exists(file))File.Delete(file);}
        var view=new Sight();
        Verify(!EyeFrame.Parse("F 123 720 480 0").Open&&!EyeFrame.Parse("F 123 720 480 2").Open,"no-face and multiple-face blocked");
        f.Features=SampleFeature(.5,.5,0);
        for(int i=0;i<20;i++){
            f.At+=33;view.Feed(f,q,f.At+38);
        }
        Verify(view.Usable(f.At+38)&&view.Quiet>300&&view.Hz>28&&view.Hz<32,"fresh fixation from eye geometry");
        Verify(!view.Feed(f,q,f.At+40)&&!view.Usable(f.At+270),"duplicate ignored and stale vision expires");
        f.Left=true;f.At+=33;view.Feed(f,q,f.At);
        Verify(!view.Valid&&view.Quiet==0,"blink discards active gaze");
        var r=new Rig(new Options());
        r.Look(1100);r.Look(2200,.8,.3);
        Verify(r.P.X==1536&&r.P.Y==324&&r.P.Events==0,"independent gaze with safe default motion only");
        r=new Rig(new Options{EyeAction=1,EyeMs=700});
        r.Look(2500);Verify(r.P.Events==0,"first gaze cannot trigger dwell");
        r.Look(3500,.7);
        Verify(r.P.Events==1&&r.P.Last==InputEvent.Left,"one click per fixation");
        r.Look(1800,.2);Verify(r.P.Events==2,"rearm after leaving target");
        r=new Rig(new Options{EyeAction=3,EyeMs=700});
        r.Look(1250);r.Look(1700,.3,.22);Verify(r.P.Events==1&&r.P.Last==InputEvent.Double,"opt in eye double click");
        r=new Rig(new Options{Wink=true,WinkMs=320});
        r.Look(1500);r.Look(150,.85,.8,1);r.Look(400);r.Look(450,.1,.2,3);r.Look(600);
        Verify(r.P.Events==0&&r.P.X==960,"normal blink and two-eye closure suppressed");
        r.Look(380,.05,.05,1);r.Look(840);
        Verify(r.P.Events==1&&r.P.Last==InputEvent.Left&&r.P.X==960,"deliberate left wink keeps location");
        r.Look(420,.4,.8,2);r.Look(800);Verify(r.P.Events==2&&r.P.Last==InputEvent.Right,"deliberate right wink");
        r.Look(1000,.9,.9,3);Verify(!r.E.Active&&r.P.Events==2,"long eye closure stops");
        r=new Rig(new Options{EyeAction=2,EyeMs=700,Zoom=4});
        r.Look(1200);r.Look(1000,.75,.25);
        Verify(r.E.Zoomed&&r.Opened==1&&r.P.Events==0,"zoom first stage no click");
        r.Look(800,.7,.7);Verify(r.P.X==1440&&r.P.Y==270&&r.P.Events==0,"no system movement during magnified preview");
        r.Look(900,.7,.7);
        Verify(!r.E.Zoomed&&r.Hidden==1&&r.P.Events==1&&Math.Abs(r.P.X-1536)<2&&Math.Abs(r.P.Y-324)<2,"magnified selection maps to physical screen");
        r=new Rig(new Options{EyeAction=2,EyeMs=700,Zoom=4});
        r.Look(1200);r.Look(1000,.22);r.E.Stop("F8");r.Look(1600);
        Verify(r.Hidden==1&&r.P.Events==0&&!r.E.Active,"F8 cancels magnified selection");
        r=new Rig(new Options{EyeAction=1,EyeMs=700,EdgeScroll=true});
        r.Look(1300);r.Look(1900,.3,.01);
        Verify(r.P.Scroll>0&&r.P.Events==r.P.Scroll,"edge scroll inhibits dwell");
        r.Look(650,.5,.3,0,false);Verify(!r.E.Active,"missing face pause");
        r=new Rig(new Options{EyeAction=1,EyeMs=700});r.Look(1300);r.Look(700,.35);r.E.Check(r.S,r.T+520,false);
        Verify(!r.E.Active&&r.P.Events==0,"loss of camera stalls cancels pending click");
        r=new Rig(new Options{EyeAction=1,EyeMs=700});r.Look(1250);r.Look(690,.7);r.Look(140,.7,.5,3);r.Look(400,.7);
        Verify(r.P.Events==0,"blink restarts countdown");
        var s=new Sight{Valid=true,Quiet=410,Pos=new Point(.5,.5),Face=new EyeFrame{At=14000,Good=true}};
        var mix=new Mix(new Options{Source=2,Fine=30},s,false);
        double x=964,y=540;mix.Map(960,540,ref x,ref y,viewport,14000);
        Verify(Math.Abs(x-961.2)<.01&&y==540,"fusion precision gain near target");
        x=960;s.Pos=new Point(.9,.5);mix.Map(960,540,ref x,ref y,viewport,14020);
        Verify(x==960&&y==540,"gaze alone cannot drag combined pointer");
        x=973;mix.Map(960,540,ref x,ref y,viewport,14040);
        Verify(x>973&&x<995,"fusion aligned motion accelerates");
        x=955;mix.Map(960,540,ref x,ref y,viewport,14060);
        Verify(x==955,"opposed gaze does not accelerate");
        x=977;mix.Map(960,540,ref x,ref y,viewport,14400);
        Verify(x==977,"stale eyes fall back to head");
        var opt=new Options{Mode=1,Source=2,Dwell=Binding.Left};
        events.Clear();now=20000;c=new Controller(opt,this);c.Guide=mix.Map;
        c.Start(new Pose(),now,viewport,325,740);F(2600);
        Verify(Math.Abs(c.X-325)<1&&Math.Abs(c.Y-740)<1&&events.Count==0,"no centre jump or automatic dwell in fusion");
        s.Face.At=now;s.Pos=new Point(.6,.4);
        F(180,2,1,-13);F(640);
        Verify(events.Count==1&&events[0]==InputEvent.Left&&Math.Abs(c.X-325)<2&&Math.Abs(c.Y-740)<2,"fusion respects roll aiming lock");
        var trial=new Trial(viewport,38000);
        for(int i=1;i<=12;i++){
            trial.Move((int)trial.Goal.X,(int)trial.Goal.Y);trial.Record();trial.Record();
            trial.Send(InputEvent.Left);trial.Score(38000+i*800);
        }
        Verify(trial.Complete&&trial.Hits==12&&trial.Summary().Contains("12/12"),"12-target isolated assessment");
    }
}
}
