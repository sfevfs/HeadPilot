using System;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using RectI=System.Drawing.Rectangle;

namespace HeadPilot {
// Optional, single bounded background lookup. Never invokes a UIA control.
sealed class ButtonGuide {
    sealed class Result {public Point Point,Query;public long At; public IntPtr Window;}
    volatile Result result;
    int busy;
    long last;
    [System.Runtime.InteropServices.DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
    static bool Eligible(AutomationElement e){
        if(e==null)return false;
        var c=e.Current;return c.IsEnabled&&!c.IsOffscreen &&
          (c.ControlType==ControlType.Button||c.ControlType==ControlType.RadioButton||c.ControlType==ControlType.CheckBox||
           c.ControlType==ControlType.TabItem||c.ControlType==ControlType.Hyperlink||c.ControlType==ControlType.MenuItem);
    }
    public Point Refine(Point p,long now){
        if(now-last>=135&&Interlocked.CompareExchange(ref busy,1,0)==0){
            last=now;
            ThreadPool.QueueUserWorkItem(delegate{
                try{
                    var window=GetForegroundWindow();
                    AutomationElement match=null;
                    foreach(var d in new[]{new Vector(),new Vector(-13,0),new Vector(13,0),new Vector(0,13),new Vector(0,-13)}){
                        var e=AutomationElement.FromPoint(p+d);
                        if(!Eligible(e))continue;
                        if(match!=null&&!Automation.Compare(match,e)){match=null;break;}
                        match=e;
                    }
                    Point click;
                    if(match==null||!match.TryGetClickablePoint(out click)||(click-p).Length>28 ||
                       !Automation.Compare(match,AutomationElement.FromPoint(click)))result=null;
                    else result=new Result{Point=click,Query=p,At=now,Window=window};
                }catch{result=null;}finally{Interlocked.Exchange(ref busy,0);}
            });
        }
        Result prev=result;
        if(prev==null||now-prev.At>210||GetForegroundWindow()!=prev.Window||(prev.Query-p).Length>9)return p;
        return prev.Point;
    }
}

sealed class Mix {
    readonly Options o;readonly Sight sight;
    readonly ButtonGuide buttons;
    public string Phase="耳机定位";
    double travel;
    long recent,boostAt;
    Point lastGaze;
    public Mix(Options settings,Sight eye,bool desktop){o=settings;sight=eye;if(desktop&&o.Snap)buttons=new ButtonGuide();}
    public void Map(double x,double y,ref double nx,ref double ny,RectI r,long now){
        // Head displacement is the only source of motion. A fresh, settled
        // fixation modulates gain. The guide cannot drag a stationary cursor.
        Phase="耳机定位";
        if(!sight.Usable(now)||sight.Quiet<105){travel=0;return;}
        var p=new Point(x,y);
        var target=new Point(r.Left+sight.Pos.X*(r.Width-1),r.Top+sight.Pos.Y*(r.Height-1));
        var dir=target-p;
        var move=new Vector(nx-x,ny-y);
        double d=dir.Length,step=move.Length;
        double radius=Math.Max(70,Math.Min(220,r.Width*.073));
        if(now-recent>160 || (target-lastGaze).Length>radius){travel=0;}
        lastGaze=target;recent=now;
        if(step<.015){Phase="注视稳定";return;}
        double gain=1;
        double agreement=Vector.Multiply(move,dir)/Math.Max(.001,step*d);
        if(d<radius && step<r.Width*.011){
            // Feather the boundary; fast outward motion always escapes.
            double fine=o.Fine*.01;
            gain=fine+(1-fine)*Math.Max(0,(d/radius-.55)/.45);
            if(agreement<-.45 && step>3)gain=Math.Max(gain,.82);
            Phase="精细移动";
            travel=0;
        }else if(d>radius*1.5 && agreement>.64 && step>=.55){
            travel+=step;
            if(travel>10 && now-boostAt>280){
                gain=1+Math.Min(1.6,Math.Max(0,d/radius-1.35)*.54);
                Phase="同向加速";
            }
        }else {travel=0;if(agreement<0)boostAt=now;}
        var next=p+move*gain;
        if(buttons!=null&&sight.Quiet>220&&step<4&&d<radius)next=buttons.Refine(next,now);
        nx=Math.Min(r.Right-1,Math.Max(r.Left,next.X));ny=Math.Min(r.Bottom-1,Math.Max(r.Top,next.Y));
    }
}

// Eye-only control. No dependency on the Bluetooth service or on a head pose.
sealed class EyePointer {
    readonly Options o;readonly ITarget target;readonly ButtonGuide snap;
    readonly RectI r;
    public readonly long Started;
    public bool Active=true,Zoomed;
    public string State="等待视线";
    public Point Cursor,ZoomCenter;
    public double Progress;
    public Func<Point,int,bool> OnZoom;
    public Action HideZoom;
    long lost,closed,blink,after,still,edge,wheel,away,lastFrame,zoomAt;
    bool armed,winkOK;
    int side,scroll;
    Point anchor,held;
    double dwellRadius;
    public EyePointer(Options cfg,ITarget dest,RectI screen,long now,bool real){
        o=cfg;target=dest;r=screen;Started=now;after=now+850;
        Cursor=new Point(r.Left+r.Width*.5,r.Top+r.Height*.5);
        dwellRadius=Math.Max(28,Math.Min(r.Width,r.Height)*.038);
        if(real&&cfg.Snap)snap=new ButtonGuide();
    }
    public void Stop(string reason){
        Active=false;State=reason;CloseZoom();Progress=0;
    }
    void CloseZoom(){if(Zoomed&&HideZoom!=null)HideZoom();Zoomed=false;}
    void Reset(){Progress=0;still=0;edge=0;scroll=0;}
    void Emit(InputEvent action,long now){
        if(!Active)return;
        if(Zoomed&&!target.Move((int)Math.Round(Cursor.X),(int)Math.Round(Cursor.Y))){Stop("定位失败，已取消放大选点");return;}
        if(!target.Send(action)){Stop("点击失败，已暂停");return;}
        CloseZoom();held=Cursor;armed=false;away=0;Reset();after=now+650;
        State=action==InputEvent.Right?"右键单击":action==InputEvent.Double?"双击":"左键单击";
    }
    public void Check(Sight sight,long now,bool fresh){
        if(!Active)return;
        if(Zoomed && now-zoomAt>9000){CloseZoom();Reset();armed=false;held=Cursor;after=now+600;return;}
        EyeFrame f=sight.Face;
        if(f==null||!f.Fresh(now)||!f.Good){
            if(lost==0)lost=now;Reset();blink=closed=0;winkOK=false;
            State="未识别到双眼，指针冻结";
            if(now-lost>=400 || f==null || now-f.At>480)Stop("相机或面部信号中断，已暂停");
            return;
        }
        if(!fresh || f.At<=lastFrame)return;
        if(lastFrame>0 && f.At-lastFrame>180){Reset();blink=closed=0;winkOK=false;}
        lastFrame=f.At;
        if(!f.Open){
            lost=0;Reset();
            if(closed==0)closed=now;
            if(f.Left&&f.Right||Math.Max(f.L,f.R)<.35){
                winkOK=false;blink=0;side=0;
            }else{
                int dir=f.Left?-1:1;
                if(blink==0){blink=now;side=dir;winkOK=now==closed && now>=after&&now-Started>1300;}
                if(side!=dir || Math.Min(f.L,f.R)>.30)winkOK=false;
            }
            State="闭眼期间冻结";
            if(now-closed>900)Stop("持续闭眼，已暂停");
            return;
        }
        if(!sight.Usable(now)){
            Reset();blink=closed=0;winkOK=false;
            if(lost==0)lost=now;
            if(now-lost>600)Stop("视线超出校准范围，已暂停");
            return;
        }
        lost=0;
        if(closed!=0){
            bool accept=!Zoomed&&winkOK&&o.Wink&&blink>0&&now-blink>=o.WinkMs&&now-blink<825;
            blink=closed=0;winkOK=false;after=now+260;
            if(accept)Emit((side<0)^o.SwapWink?InputEvent.Left:InputEvent.Right,now);
            return;
        }
        if(now<after && now-Started>850)return;
        Point aim=new Point(r.Left+sight.Pos.X*(r.Width-1),r.Top+sight.Pos.Y*(r.Height-1));
        bool zoom=Zoomed;
        if(zoom)aim=ZoomCenter+(aim-new Point(r.Left+r.Width*.5,r.Top+r.Height*.5))/o.Zoom;
        aim.X=Math.Max(r.Left,Math.Min(r.Right-1,aim.X));aim.Y=Math.Max(r.Top,Math.Min(r.Bottom-1,aim.Y));
        if(snap!=null&&!zoom&&sight.Quiet>=135)aim=snap.Refine(aim,now);
        double radius=dwellRadius/(zoom?o.Zoom:1);
        // Allow the estimate to settle before latching the final dwell location.
        if(still>0 && (aim-anchor).Length<=radius && sight.Quiet>90 && now-still>220)aim=Cursor;
        if((aim-Cursor).Length>Math.Max(2,r.Width*.0015))Cursor=aim;
        if(!zoom&&!target.Move((int)Math.Round(Cursor.X),(int)Math.Round(Cursor.Y))){Stop("鼠标不可用，已暂停");return;}
        State=zoom?"放大选点":"视线移动";
        if(now<after){held=Cursor;Reset();return;}
        if(!armed){
            if((aim-held).Length>radius*1.6){if(away==0)away=now;if(now-away>=140){armed=true;Reset();}}
            else away=0;
            if(!armed){State="移开视线后再停留";return;}
        }
        int dir2=sight.Pos.Y<.035?-1:sight.Pos.Y>.965?1:0;
        if(!zoom&&o.EdgeScroll && dir2!=0){
            Progress=0;still=0;if(scroll!=dir2){scroll=dir2;edge=now;}
            if(now-edge>660&&now-wheel>155){
                wheel=now;if(!target.Send(dir2<0?InputEvent.WheelUp:InputEvent.WheelDown))Stop("滚动失败");
            }
            if(Active)State="边缘滚动";return;
        }
        edge=0;scroll=0;
        if(o.EyeAction==0)return;
        if(still==0 || (aim-anchor).Length>radius||sight.Quiet<80){anchor=aim;still=now;Progress=0;return;}
        Progress=Math.Min(1,(now-still)/(double)o.EyeMs);
        if(Progress<1)return;
        if(o.EyeAction==2&&!zoom){
            if(OnZoom==null || !OnZoom(Cursor,o.Zoom)){Stop("无法放大，已暂停");return;}
            Zoomed=true;ZoomCenter=Cursor;zoomAt=now;after=now+500;Reset();return;
        }
        Emit(o.EyeAction==3?InputEvent.Double:InputEvent.Left,now);
    }
}
}
