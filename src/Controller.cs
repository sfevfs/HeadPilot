using System;
using System.IO;
using System.Xml;
using System.Xml.Serialization;
using System.Drawing;

namespace HeadPilot {
public enum Binding { None, Left, Right, Double, Middle, Drag, Scroll, Pause }
public class Options {
    // Source 0 = head, 1 = gaze, 2 = gaze-assisted head.
    public int Steady=1;
    public int Source=0, Camera=0, Fine=30, EyeMs=1100, EyeAction=0, Zoom=4, WinkMs=320;
    public bool Wink, EdgeScroll, Snap, SwapWink;
    public Options TrialCopy(){var v=(Options)MemberwiseClone();v.EyeAction=1;v.Snap=false;v.EdgeScroll=false;return v;}
    public int Mode=0, SpeedX=100, SpeedY=100, Smooth=42, Dead=14, Accel=40, Wheel=100;
    public bool ReverseX, ReverseY, ReverseRoll, Protect=true, Takeover=true, Keys, Drift=true, Gestures=true;
    public int Threshold=9, Hold=580, Pair=410, DwellTime=950, NodAngle=9;
    public bool AimLock=true;
    public int LockAngle=12; // Tenths of a degree of roll change, independent of the click threshold.
    public Binding Left=Binding.Left, Right=Binding.Right, Twice=Binding.Double, LongLeft=Binding.Drag,
        LongRight=Binding.Scroll, Nod=Binding.None, Dwell=Binding.None;
    public int Rate=60, Output=0;
    public string Device="";
    public bool Calibrated;
    public double West=16, East=16, North=10, South=10;
    public static string Home { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"HeadPilot21-GazeLab"); } }
    static readonly XmlSerializer xml=new XmlSerializer(typeof(Options));
    public static Options Load() {
        try {
            var path=Path.Combine(Home,"settings.xml");
            bool import=!File.Exists(path);
            if(import)path=Path.Combine(Path.GetDirectoryName(Home),"HeadPilot2","settings.xml");
            using (var file=XmlReader.Create(path, new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,MaxCharactersInDocument=50000})) {
                Options o=(Options)xml.Deserialize(file);
                o.Check();if(import)o.Output=0;
                return o;
            }
        } catch { return new Options(); }
    }
    static int Clip(int x,int lo,int hi) {return Math.Max(lo,Math.Min(x,hi));}
    static double Range(double x) {return x>=3 && x<=55?x:14;}
    void Check() {
        Steady=Clip(Steady,0,2);Source=Clip(Source,0,2);Camera=Clip(Camera,0,4);Fine=Clip(Fine,15,70);EyeMs=Clip(EyeMs,700,2000);EyeAction=Clip(EyeAction,0,3);Zoom=Clip(Zoom,2,6);WinkMs=Clip(WinkMs,200,650);
        Mode=Clip(Mode,0,2);SpeedX=Clip(SpeedX,20,240);SpeedY=Clip(SpeedY,20,240);
        Smooth=Clip(Smooth,0,100);Dead=Clip(Dead,0,60); Accel=Clip(Accel,0,100); Wheel=Clip(Wheel,20,250);
        Threshold=Clip(Threshold,5,22);Hold=Clip(Hold,300,1200);Pair=Clip(Pair,220,720);
        LockAngle=Clip(LockAngle,6,32);
        DwellTime=Clip(DwellTime,450,2400);NodAngle=Clip(NodAngle,6,20);
        Rate=Rate==50||Rate==100?Rate:60;Output=Clip(Output,0,3);
        West=Range(West);East=Range(East);North=Range(North);South=Range(South);
        if (Device==null) Device="";
        if(Left>Binding.Middle && Left!=Binding.Pause)Left=Binding.Left;
        if(Right>Binding.Middle && Right!=Binding.Pause)Right=Binding.Right;
        if(Twice>Binding.Middle && Twice!=Binding.Pause)Twice=Binding.Double;
        if(Nod>Binding.Middle && Nod!=Binding.Pause)Nod=Binding.None;
        if(Dwell>Binding.Middle && Dwell!=Binding.Pause)Dwell=Binding.None;
    }
    public bool Save(){
        try {
            Directory.CreateDirectory(Home);
            string path=Path.Combine(Home,"settings.xml"),tmp=path+".new";
            using(var f=File.Create(tmp))xml.Serialize(f,this);
            if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
            return true;
        } catch {return false;}
    }
}
public struct Pose {
    public double Y,P,R;
    public Pose(double yaw,double pitch,double roll) {Y=yaw;P=pitch;R=roll;}
    public bool Valid {get{return Math.Abs(Y)<=180.1 && Math.Abs(P)<=90.1 && Math.Abs(R)<=180.1;}}
    public static double Wrap(double x){return Math.IEEERemainder(x,360);}
    public Pose Offset(Pose z){return new Pose(Wrap(Y-z.Y),P-z.P,Wrap(R-z.R));}
}
public enum InputEvent { Left, Right, Double, Middle, Down, Up, WheelUp, WheelDown }
public interface ITarget {
    bool Move(int x,int y);
    bool Send(InputEvent ev);
}
public sealed class Controller {
    readonly Options o;
    readonly ITarget output;
    public bool Active { get;private set; }
    public bool Holding { get;private set; }
    public bool Scrolling { get;private set; }
    public string Last="";
    public string StopReason="";
    public long EventTime;
    public double X,Y,Progress;
    public string State="就绪";
    public Pose Zero;
    Rectangle rect;
    Pose f,prior;
    int side;
    long last,tiltAt,pendingUntil,cooldown,nodAt,hoverAt;
    bool longFired,second,requireNeutral,nodding,hoverLocked,keyDrag;
    double px,py,anchorX,anchorY,scrollZero,travel,nodBase,nodDepth,nodYaw;
    double restPitch,restYaw;
    bool restSet;
    // Never delay normal pointing. Track a short, stable cursor fix so a small
    // yaw/pitch lead before the first roll sample can be undone on confirmation.
    enum AimStage { Free, Candidate, Locked, Returning }
    AimStage aim;
    public bool Aiming {get{return aim!=AimStage.Free && !Holding && !Scrolling;}}
    struct Fix {
        public long At;
        public double X,Y,Roll;
        public Fix(long t,double x,double y,double roll){At=t;X=x;Y=y;Roll=roll;}
    }
    Fix cluster,stableAim,lockPoint;
    Pose rollOrigin,returnAnchor;
    long originTime,lockTime,lastRise,returnTime,quietSince;
    double peak,offsetX,offsetY;
    int aimDir;
    bool dropLock;
    void ForgetAim(){
        aim=AimStage.Free;stableAim=cluster=new Fix();originTime=0;dropLock=false;
    }
    void Remember(Pose v,long t){
        if(cluster.At==0 || Math.Abs(X-cluster.X)>2 || Math.Abs(Y-cluster.Y)>2 ||
           Math.Abs(v.R-cluster.Roll)>.5)cluster=new Fix(t,X,Y,v.R);
        if(t-cluster.At>=65)stableAim=new Fix(t,X,Y,v.R);
        if(originTime==0 || t-originTime>85 || Math.Abs(v.R)<=Math.Abs(rollOrigin.R)){
            rollOrigin=v;originTime=t;
        }
    }
    // Raw roll leads the filtered angles. Freeze on outward motion, but only a
    // full, timed tilt may send input. A slight resting lean must never hold forever.
    void Anticipate(Pose v,long t){
        if(aim!=AimStage.Free || keyDrag || side!=0 || requireNeutral || pendingUntil!=0)return;
        int sign=v.R<0?-1:1;
        if(!Mapped(sign))return;
        double a=Math.Abs(v.R);
        double delta=sign*(v.R-rollOrigin.R);
        double other=Math.Max(Math.Abs(v.Y-rollOrigin.Y),Math.Abs(v.P-rollOrigin.P));
        double trigger=Math.Min(o.Threshold*.5,o.LockAngle*.1);
        double rate=delta*1000/Math.Max(1,t-originTime);
        double early=trigger*(rate>=28 ? .32 : .50);
        bool fast=delta>=early && delta>=other*.8 && rate>=16;
        if(a<early || (!fast && delta<trigger && a<o.Threshold*.60))return;
        if(a<o.Threshold*.60 && (originTime==0 || t-originTime>155 || delta<other*.55))return;
        if(a>=o.Threshold*.60 && delta<=.1 && a<o.Threshold)return;
        aim=AimStage.Candidate;aimDir=sign;peak=a;lockTime=lastRise=t;
        lockPoint=new Fix(t,X,Y,rollOrigin.R);
        double distance=Math.Sqrt((X-stableAim.X)*(X-stableAim.X)+(Y-stableAim.Y)*(Y-stableAim.Y));
        // Tight five-point calibration can turn even 0.8 degrees into 100 px.
        // Permit more correction only for a very recent fix on a high-gain axis.
        double gain=Math.Max(rect.Width*o.SpeedX/200.0/Math.Min(o.West,o.East),
                             rect.Height*o.SpeedY/200.0/Math.Min(o.North,o.South));
        double maxCorrection=t-stableAim.At<=85 ? Bound(.85*gain,rect.Width*.035,rect.Width*.06) : rect.Width*.035;
        if(stableAim.At!=0 && t-stableAim.At<=110 && distance<=Math.Max(20,maxCorrection))
            lockPoint=stableAim;
    }
    bool ConfirmAim(long t){
        if(aim==AimStage.Free)lockPoint=new Fix(t,X,Y,0);
        aim=AimStage.Locked;dropLock=false;
        // A second tilt retains the very first aim point.
        if(second)return true;
        if(X!=lockPoint.X || Y!=lockPoint.Y){
            X=lockPoint.X;Y=lockPoint.Y;
            if(!Place())return false;
        }
        return true;
    }
    void ReturnAim(long t){
        aim=AimStage.Returning;returnTime=t;quietSince=0;
        lockPoint.X=X;lockPoint.Y=Y;dropLock=false;
    }
    bool HoldAim(Pose v,long t){
        if(aim==AimStage.Candidate){
            double a=v.R*aimDir;
            if(a>peak+.18){peak=a;lastRise=t;}
            if(a<Math.Min(.45,peak*.42) && peak>=o.LockAngle*.1){
                // Even a cancelled tap can leave yaw and pitch in the smoothing filter.
                ReturnAim(t);State="回正缓冲";Anchor(t);
                return true;
            }
            if(a<Math.Min(.45,peak*.42) || t-lastRise>120 || t-lockTime>550){
                ForgetAim();rollOrigin=v;originTime=t;
                return false;
            }
            State="瞄准锁定";
        }else if(aim==AimStage.Returning){
            long elapsed=t-returnTime;
            bool back=Math.Abs(v.R)<1.8 || Math.Abs(v.R-lockPoint.Roll)<1.5;
            if(!back)quietSince=0;
            else if(quietSince==0 || Math.Abs(v.R-returnAnchor.R)>.45 ||
                Math.Abs(v.Y-returnAnchor.Y)>.32 || Math.Abs(v.P-returnAnchor.P)>.32){
                returnAnchor=v;quietSince=t;
            }
            bool settled=quietSince!=0 && t-quietSince>=80 && elapsed>=125;
            if(pendingUntil==0 && (settled || elapsed>=410)){
                Rebase(v);ForgetAim();Remember(v,t);
            }
            State=pendingUntil!=0?"等待第二次左倾":"回正缓冲";
        }else return false;
        Anchor(t);restSet=nodding=false;return true;
    }
    bool Mapped(int dir){
        return dir<0?(o.Left!=Binding.None||o.LongLeft!=Binding.None||o.Twice!=Binding.None):
            (o.Right!=Binding.None||o.LongRight!=Binding.None);
    }
    double AbsX(double angle){
        return rect.Left+(rect.Width-1)*.5*(1+angle/(angle<0?o.West:o.East)*o.SpeedX*.01*(o.ReverseX?-1:1));
    }
    double AbsY(double angle){
        return rect.Top+(rect.Height-1)*.5*(1-angle/(angle>0?o.North:o.South)*o.SpeedY*.01*(o.ReverseY?-1:1));
    }
    // Discard smoothing history from the tilt. Preserve the current screen point
    // even when the new neutral pose differs slightly from the pre-tilt pose.
    void Rebase(Pose v){
        f=prior=v;restSet=nodding=false;
        if(o.Mode==1){
            px=Bound(px,v.Y-o.Dead*.01,v.Y+o.Dead*.01);
            py=Bound(py,v.P-o.Dead*.01,v.P+o.Dead*.01);
            if(Holding){px=v.Y;py=v.P;}
            offsetX=X-AbsX(px);offsetY=Y-AbsY(py);
        }else {px=v.Y;py=v.P;}
    }
    bool Place(){
        if(output.Move((int)Math.Round(X),(int)Math.Round(Y)))return true;
        Stop("无法移动光标，已暂停");return false;
    }
    static double Bound(double x,double lo,double hi){return Math.Max(lo,Math.Min(x,hi));}
    static double Remove(double x,double d){return Math.Sign(x)*Math.Max(0,Math.Abs(x)-d);}
    static double Ease(double v,double dead){return Math.Abs(v)>dead? v-Math.Sign(v)*dead:0;}
    public Controller(Options settings,ITarget target){o=settings;output=target;}
    public void Start(Pose p,long t,Rectangle bounds,int x,int y) {
        Stop("");
        if(Holding || !p.Valid || bounds.Width<2 || bounds.Height<2)return;
        rect=bounds; X=Bound(x,rect.Left,rect.Right-1);Y=Bound(y,rect.Top,rect.Bottom-1);
        Zero=p;last=t; f=prior=new Pose();px=py=offsetX=offsetY=0; restSet=false;
        // On a combined start the existing desktop pointer is the anchor.
        // Moving to the absolute centre is not a deliberate head movement.
        if(o.Mode==1 && o.Source==2){offsetX=X-AbsX(0);offsetY=Y-AbsY(0);}
        ForgetAim();Remember(f,t);
        Last="";EventTime=0;side=0;pendingUntil=0;requireNeutral=false;cooldown=t+220;
        hoverLocked=false; Anchor(t); State="跟随中"; Active=true;
    }
    public void Stop(string reason) {
        Active=false;ForgetAim();
        if(Holding) Release();
        Scrolling=keyDrag=nodding=longFired=second=false;
        pendingUntil=0;side=0;State="已暂停";Progress=0;StopReason=reason;
    }
    void Release(){
        if(!Holding)return;
        if(output.Send(InputEvent.Up))Holding=false;
        else {Holding=!output.Send(InputEvent.Up);Active=false;StopReason="请按一下实体鼠标左键释放";}
        keyDrag=false;
    }
    public bool CheckTime(long t) {
        if(Active && t-last>300)Stop("姿态信号中断，已暂停");
        return Active;
    }
    void Sent(string label,long t){Last=label;EventTime=t;}
    bool Emit(InputEvent ev) {
        if(!Active)return false;
        if(output.Send(ev))return true;
        Stop("Windows 未接受鼠标操作，已暂停");return false;
    }
    void Run(Binding b,long t){
        if(!Active || b==Binding.None)return;
        if(b==Binding.Pause){Stop("手势暂停");return;}
        if(Holding || Scrolling)return;
        switch(b){
            case Binding.Drag: if(Emit(InputEvent.Down)){Holding=true;Sent("开始拖动",t);}break;
            case Binding.Scroll: Scrolling=true;scrollZero=f.P;travel=0;Sent("进入滚动",t);break;
            case Binding.Double: if(Emit(InputEvent.Double))Sent("双击",t);break;
            case Binding.Right: if(Emit(InputEvent.Right))Sent("右键单击",t);break;
            case Binding.Middle: if(Emit(InputEvent.Middle))Sent("中键单击",t);break;
            case Binding.Left: if(Emit(InputEvent.Left))Sent("左键单击",t);break;
        }
        hoverLocked=true;Anchor(t);
    }
    public void Keyboard(int k,long t){
        if(!Active || !CheckTime(t))return;
        if(aim!=AimStage.Free){Rebase(f);ForgetAim();}
        pendingUntil=0;side=0;Scrolling=nodding=false;requireNeutral=true;
        if(Holding){Release();Sent("结束拖动",t);}
        else if(k==11){ Run(Binding.Drag,t);keyDrag=Holding; }
        else Run(k==9?Binding.Left:Binding.Right,t);
        cooldown=t+250;
    }
    void Anchor(long t){anchorX=X;anchorY=Y;hoverAt=t;}
    void Dwell(long t) {
        if(o.Dwell==Binding.None || Holding || Scrolling || t<cooldown){Anchor(t);return;}
        double d=(X-anchorX)*(X-anchorX)+(Y-anchorY)*(Y-anchorY);
        double radius=Math.Max(7,rect.Width*0.005);
        if(d>radius*radius*(hoverLocked?4:1)){Anchor(t);hoverLocked=false;}
        if(hoverLocked)return;
        State="悬停识别";Progress=Bound((t-hoverAt)/(double)o.DwellTime,0,1);
        if(Progress>=1)Run(o.Dwell,t);
    }
    // Called only by normal pointing. Gesture locks and mouse-down bypass vision.
    public delegate void Assist(double x,double y,ref double nextX,ref double nextY,Rectangle area,long now);
    public Assist Guide {get;set;}
    void Motion(double dt) {
        double fromX=X,fromY=Y;
        double x=f.Y*(o.ReverseX?-1:1), y=-f.P*(o.ReverseY?-1:1);
        double rx=(f.Y<0?o.West:o.East),ry=(f.P>0?o.North:o.South);
        double kx=(rect.Width-1)*.5*o.SpeedX/100.0,ky=(rect.Height-1)*.5*o.SpeedY/100.0;
        double dead=o.Dead*.01;
        double dx=Ease(f.Y-px,dead),dy=Ease(f.P-py,dead);
        double oldx=px,oldy=py;
        px+=dx;py+=dy;
        if(o.Mode==0){
            double turn=Math.Sqrt(dx*dx+dy*dy)/dt;
            double gain=1+o.Accel*.01*Bound((turn-12)/60,0,1);
            X+=((px/(px<0?o.West:o.East))-(oldx/(oldx<0?o.West:o.East)))*kx*gain*(o.ReverseX?-1:1);
            Y-=((py/(py>0?o.North:o.South))-(oldy/(oldy>0?o.North:o.South)))*ky*gain*(o.ReverseY?-1:1);
        } else if(o.Mode==1){
            // Gradually recover absolute mapping with intentional movement only.
            // During a drag the offset is constant, avoiding a jump on mouse-down.
            if(!Holding){
                double recovery=Guide==null?.40:.15;
                offsetX=Remove(offsetX,recovery*Math.Abs(AbsX(px)-AbsX(oldx)));
                offsetY=Remove(offsetY,recovery*Math.Abs(AbsY(py)-AbsY(oldy)));
            }
            X=AbsX(px)+offsetX;Y=AbsY(py)+offsetY;
        } else {
            double dz=1+o.Dead*.06;
            double vx=Bound(Remove(x,dz)/Math.Max(2,rx-dz),-1.5,1.5),
                vy=Bound(Remove(y,dz)/Math.Max(2,ry-dz),-1.5,1.5);
            X+=vx*(1+Math.Abs(vx)*o.Accel*.02)*kx*dt*1.4;
            Y+=vy*(1+Math.Abs(vy)*o.Accel*.02)*ky*dt*1.4;
        }
        if(Guide!=null&&!Holding&&!Scrolling&&!Aiming&&side==0&&!requireNeutral&&pendingUntil==0){
            double rawX=X,rawY=Y;
            Guide(fromX,fromY,ref X,ref Y,rect,last);
            if(o.Mode==1){offsetX+=X-rawX;offsetY+=Y-rawY;}
        }
        X=Bound(X,rect.Left,rect.Right-1);Y=Bound(Y,rect.Top,rect.Bottom-1);
        Place();
    }
    void Wheel(long t,double dt){
        double delta=Remove(f.P-scrollZero,1.6);
        if(Math.Abs(delta)<.01){travel=0;return;}
        if(Math.Sign(travel)!=Math.Sign(delta))travel=0;
        travel+=Bound(delta,-12,12)*dt*o.Wheel*.009;
        if(Math.Abs(travel)>=1) {
            bool up=travel>0;
            if(Emit(up?InputEvent.WheelUp:InputEvent.WheelDown))Sent(up?"向上滚动":"向下滚动",t);
            travel-=Math.Sign(travel);
        }
    }
    bool Nod(long t,double dt){
        if(o.Nod==Binding.None || Holding || t<cooldown){nodding=restSet=false;return false;}
        if(!restSet){restSet=true;restPitch=f.P;restYaw=f.Y;}
        if(!nodding && (prior.P-f.P)/dt>32 && Math.Abs(restYaw-f.Y)<4.5){
            nodding=true;nodAt=t;nodBase=restPitch;nodYaw=restYaw;nodDepth=0;
        }
        if(nodding){
            State="点头识别";
            nodDepth=Math.Max(nodDepth,nodBase-f.P);
            if(t-nodAt>620 || Math.Abs(f.Y-nodYaw)>5 || (nodDepth>1 && f.P>=nodBase-2 && t-nodAt>90)){
                if(t-nodAt<=620 && Math.Abs(f.Y-nodYaw)<=5 && nodDepth>=o.NodAngle && f.P>=nodBase-2)
                    Run(o.Nod,t);
                nodding=restSet=false;cooldown=t+300;
            }
            return true;
        }
        restPitch+=.27*(f.P-restPitch);restYaw+=.27*(f.Y-restYaw);
        return false;
    }
    public void Feed(Pose pose,long t){
        if(!CheckTime(t) || t<=last)return;
        if(!pose.Valid){Stop("姿态数据无效，已暂停");return;}
        double dt=Bound((t-last)*.001,.001,.07);last=t;
        Pose v=pose.Offset(Zero);
        if(o.ReverseRoll)v.R=-v.R;
        if(o.Protect && (Math.Abs(v.Y)>Math.Max(45,Math.Max(o.West,o.East)+9) ||
            Math.Abs(v.P)>Math.Max(36,Math.Max(o.North,o.South)+8) || Math.Abs(v.R)>40)){
            Stop("转头幅度过大，已保护性暂停");return;
        }
        prior=f;
        double a=o.Smooth==0?1:1-Math.Exp(-dt/(.0012*o.Smooth));
        f.Y+=a*(v.Y-f.Y);f.P+=a*(v.P-f.P);f.R+=(1-Math.Exp(-dt/.022))*(v.R-f.R);
        double amount=Math.Abs(f.R);
        int dir=f.R<0?-1:1;
        bool neutral=amount<o.Threshold*.42;
        State=Holding?"拖动中":"跟随中";Progress=0;
        if(!o.Gestures){Motion(dt);return;}
        if(requireNeutral && neutral)requireNeutral=false;
        if(pendingUntil!=0 && t>pendingUntil && !second){
            pendingUntil=0;Run(o.Left,t);cooldown=t+100;
            if(!Active)return;
        }
        bool enabled=Mapped(dir);
        if(o.AimLock)Anticipate(v,t);
        if(!keyDrag && side==0 && !requireNeutral && t>=cooldown && amount>=o.Threshold && enabled){
            side=dir;tiltAt=t;longFired=false;nodding=restSet=false;
            second=(side<0 && pendingUntil!=0 && t<=pendingUntil);
            if(!second && pendingUntil!=0){pendingUntil=0;Run(o.Left,t);if(!Active)return;}
            if(o.AimLock && !ConfirmAim(t))return;
        }
        if(side!=0){
            long duration=t-tiltAt;
            bool back=neutral || dir!=side;
            if(back){
                bool valid=duration>=80 && duration<o.Hold;
                if(Holding){Release();Sent("结束拖动",t);}
                else if(Scrolling){Scrolling=false;Sent("结束滚动",t);}
                else if(!longFired && valid){
                    if(side>0)Run(o.Right,t);
                    else if(second){pendingUntil=0;Run(o.Twice,t);}
                    else if(o.Twice!=Binding.None) pendingUntil=t+o.Pair;
                    else Run(o.Left,t);
                }
                requireNeutral=!neutral;side=0;second=false;cooldown=t+70;
                if(o.AimLock && Active)ReturnAim(t);
            } else {
                State=side<0?"左侧倾":"右侧倾";
                Progress=Bound(duration/(double)o.Hold,0,1);
                if(!longFired && duration>=o.Hold){
                    longFired=true;pendingUntil=0;second=false;
                    Run(side<0?o.LongLeft:o.LongRight,t);
                    if(o.AimLock && Holding){Rebase(v);State="拖动中";return;}
                }
                if(Scrolling){State="滚动中";Wheel(t,dt);}
                if(Holding){
                    State="拖动中";
                    if(o.AimLock && v.R*side<o.Threshold*.78)dropLock=true;
                    if(v.R*side>=o.Threshold)dropLock=false;
                    if(!dropLock)Motion(dt);
                    return;
                }
            }
            if(!o.AimLock){px=f.Y;py=f.P;}
            Anchor(t);return;
        }
        if(o.AimLock && HoldAim(v,t))return;
        if(pendingUntil!=0 || (!o.AimLock && !keyDrag && enabled && amount>o.Threshold*.60)){
            State=pendingUntil!=0?"等待第二次左倾":"瞄准锁定";
            px=f.Y;py=f.P;Anchor(t);return;
        }
        if(Nod(t,dt)){Anchor(t);return;}
        Motion(dt);
        if(Active && o.AimLock && !keyDrag)Remember(v,t);
        if(Active && o.Source!=2)Dwell(t);
    }
}
}
