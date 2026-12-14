using System;
using System.Windows;
using System.Text;
using System.Threading;
using System.IO;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows.Threading;
using System.Windows.Interop;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace HeadPilot {
static class Program {
    [DllImport("user32.dll")]static extern bool ShowWindowAsync(IntPtr h,int n);
    [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr h);
    static void Raise(){
        using(var self=Process.GetCurrentProcess())
            foreach(var other in Process.GetProcessesByName("HeadPilot21"))
                using(other) if(other.Id!=self.Id && other.SessionId==self.SessionId && other.MainWindowHandle!=IntPtr.Zero){
                    ShowWindowAsync(other.MainWindowHandle,9);SetForegroundWindow(other.MainWindowHandle);break;
                }
    }
    [STAThread]
    static int Main(string[] args){
        Desktop desk=null;
        bool test=args.Length==2 && new[]{"--self-test","--render","--probe","--ui-test","--frame-test"}.Contains(args[0]);
        try{
            if(test){
                string path=Path.GetFullPath(args[1]);
                if(args[0]=="--self-test")File.WriteAllText(path,Tests.Check());
                if(args[0]=="--probe")File.WriteAllText(path,Probe());
                if(args[0]=="--render"){
                    var app=new Application();
                    desk=new Desktop(true);
                    desk.Render(path);app.Shutdown();
                }
                if(args[0]=="--frame-test"){
                    var app=new Application();
                    app.ShutdownMode=ShutdownMode.OnExplicitShutdown;
                    desk=new Desktop(true);
                    File.WriteAllText(path,desk.FrameTest());app.Shutdown();
                }
                if(args[0]=="--ui-test"){
                    var app=new Application();
                    desk=new Desktop(true);
                    File.WriteAllText(path,desk.UITest());app.Shutdown();
                }
                return 0;
            }
            bool created;
            using(var mutex=new Mutex(true,@"Local\HeadPilot.SingleDesktop.21",out created)){
                if(!created){Raise();return 0;}
                var app=new Application();
                desk=new Desktop(false);
                app.DispatcherUnhandledException+=(s,e)=>{desk.Shutdown();};
                app.Exit+=delegate{desk.Shutdown();};
                return app.Run(desk.MainWindow);
            }
        }catch(Exception error){
            if(test)File.WriteAllText(args[1]+".error.txt",error.ToString());
            else{
                if(desk!=null)desk.Shutdown();
                try{Directory.CreateDirectory(Options.Home);File.WriteAllText(Path.Combine(Options.Home,"last-error.txt"),error.ToString());}catch{}
                MessageBox.Show("HeadPilot 已暂停。请确认 HeadPilot.Sensor.dll 与主程序在同一目录。\n\n"+error.Message,"HeadPilot",MessageBoxButton.OK,MessageBoxImage.Warning);
            }
            return 1;
        }
    }
    static string Probe(){
        var sb=new StringBuilder();long seq=0;int state=-1,count=0,err=-1;long t=Sensor.Now;
        var options=Options.Load();options.Output=0;
        using(var sensor=new Sensor(options)){
            Live live=new Live();
            while(Sensor.Now-t<11500){
                live=sensor.Read();
                if(live.status!=state || live.error!=err){
                    state=live.status;err=live.error;
                    sb.AppendLine((Sensor.Now-t)+" ms   status="+state+"   error="+err+"   matched="+!String.IsNullOrEmpty(live.device));
                }
                if(live.Ready(Sensor.Now) && live.sequence!=seq){seq=live.sequence;count++;}
                if(count>130)break;
                Thread.Sleep(6);
            }
            sb.AppendLine("Read only: matched="+!String.IsNullOrEmpty(live.device)+"  fresh="+count+"  frames="+seq+"  Hz="+live.rate.ToString("0.0")+"  service="+live.service+"   age="+(live.sampleTime==0?-1:Sensor.Now-live.sampleTime));
        }
        return sb.ToString();
    }
}
partial class Desktop {
    static IEnumerable<T> Logical<T>(DependencyObject node) where T:FrameworkElement{
        if(node is T)yield return (T)node;
        foreach(var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>())
            foreach(var item in Logical<T>(child))yield return item;
    }
    public string FrameTest(){
        // Only the test instance runs. No radio, global hotkeys or desktop mouse.
        InstallFrame();win.ShowInTaskbar=false;win.ShowActivated=false;win.Opacity=0;
        win.WindowStartupLocation=WindowStartupLocation.Manual;win.Left=0;win.Top=0;
        win.Show();win.UpdateLayout();
        var report=new StringBuilder();
        foreach(var id in new[]{"CloseWin","MinWin","MaxWin","Fold","TryNow","Toggle"}){
            var b=Find<Button>(id);
            var center=b.TranslatePoint(new System.Windows.Point(b.ActualWidth*.5,b.ActualHeight*.5),win);
            var target=win.InputHitTest(center) as DependencyObject;
            if(target==null || (target!=b && !b.IsAncestorOf(target)) || !System.Windows.Shell.WindowChrome.GetIsHitTestVisibleInChrome(b))
                throw new Exception("Caption hit test failed "+id+" at "+center);
            report.AppendLine("OK "+id);
        }
        win.Width=805;win.UpdateLayout();Fit(win.Width);
        if(!compact)throw new Exception("responsive frame");
        Find<Button>("CloseWin").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        if(win.IsVisible)throw new Exception("close failed");
        return report.AppendLine("Responsive frame and close OK").ToString();
    }
    public string UITest(){
        var sb=new StringBuilder();
        for(int i=0;i<6;i++){
            var nav=Find<StackPanel>("Nav");
            ((Button)nav.Children[i]).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            if(current!=i)throw new Exception("navigation");
            sb.AppendLine("page "+i+" OK");
        }
        var fold=Find<Button>("Fold");
        fold.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        if(!compact || Find<StackPanel>("BrandName").Visibility!=Visibility.Collapsed)throw new Exception("sidebar collapse");
        fold.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        if(compact)throw new Exception("sidebar expansion");
        Page(0);Find<Button>("TryNow").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        if(current!=3 || control.Active)throw new Exception("practice navigation");
        sb.AppendLine("Sidebar, practice shortcut OK");
        Page(1);
        Logical<Slider>(page).First().Value=135;
        if(o.SpeedX!=135)throw new Exception("sensitivity");
        Page(2);var combo=Logical<ComboBox>(page).First();combo.SelectedIndex=2;
        if(o.Left!=Binding.Right)throw new Exception("gesture binding");
        var prevent=Logical<CheckBox>(page).First(k=>(string)k.Content=="点击防偏移");
        var threshold=Logical<Slider>(page).Last();
        if(prevent.IsChecked!=true || threshold.Value!=12)throw new Exception("aim protection defaults");
        prevent.IsChecked=false;prevent.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        if(o.AimLock || threshold.IsEnabled)throw new Exception("aim protection toggle");
        prevent.IsChecked=true;prevent.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));threshold.Value=9;
        if(!o.AimLock || !threshold.IsEnabled || o.LockAngle!=9)throw new Exception("aim threshold");
        sb.AppendLine("Aim lock controls OK");
        sb.AppendLine("Slider and gesture binding OK");
        Page(3);Logical<Button>(page).First(b=>(string)b.Content=="播放演示").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        if(!InPractice || control.Active || !showingDemo)throw new Exception("practice must not drive Windows");
        EndPractice();
        if(InPractice)throw new Exception("practice still active");
        sb.AppendLine("Demo start / stop OK");
        live.sampleTime=Sensor.Now;BeginPractice();
        if(!InPractice || control.Active || showingDemo)throw new Exception("practice isolation");
        practice.Feed(new Pose(live.yaw+2,live.pitch+3,live.roll),Sensor.Now+60);
        if(pad.X<=800 || pad.Y>=450)throw new Exception("virtual motion");
        EndPractice();live=new Live();Page(0);
        if(toggle.IsEnabled || calButton.IsEnabled || zeroButton.IsEnabled)throw new Exception("missing sensor");
        sb.AppendLine("Virtual cursor and disconnected safeguards OK");
        Page(5);
        foreach(int index in new[]{1,2,0}) {
            var b=Logical<Button>(page).First(item=>System.Windows.Automation.AutomationProperties.GetName(item)==sourceNames[index]);
            b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            if(o.Source!=index||current!=5||IsBusy||CameraOn||sensor!=null||trialButton.IsEnabled||cameraButton.IsEnabled!=(index!=0))
                throw new Exception("source transition or hardware gate");
        }
        ChangeSource(1);Page(0);
        if(cameraButton==null||quickButton.IsEnabled||!cameraButton.IsEnabled||toggle.IsEnabled)throw new Exception("eye-only gating");
        ChangeSource(2);
        if(scope==null||cameraButton==null||toggle.IsEnabled)throw new Exception("combined sensors");
        ChangeSource(0);
        if(eyeView!=null||CameraOn||cameraButton!=null||toggle.IsEnabled)throw new Exception("head-only camera isolation");
        return sb.AppendLine("Three source switches, laboratory and camera-off gating OK").ToString();
    }
}
partial class Tests:ITarget {
    readonly List<InputEvent> events=new List<InputEvent>();
    public bool Move(int x,int y){return true;}
    public bool Send(InputEvent e){events.Add(e);return true;}
    long now;
    Controller c;
    StringBuilder report=new StringBuilder();
    int n;
    void Verify(bool ok,string subject){
        if(!ok)throw new Exception(subject+" | "+String.Join(",",events)+(c==null?"":" | x="+c.X+" y="+c.Y+" state="+c.State)+" | "+report);
        report.AppendLine("PASS "+subject);n++;
    }
    void Start(Options settings=null){
        events.Clear();now=10000;c=new Controller(settings??new Options(),this);
        c.Start(new Pose(),now,new Rectangle(0,0,1921,1081),960,540);F(340);
    }
    void F(int ms,double y=0,double p=0,double r=0){for(int i=0;i<ms;i+=20)c.Feed(new Pose(y,p,r),now+=20);}
    void Tilt(int side){F(180,0,0,13*side);F(140);}
    void Run(){
        Verify(WindowsMouse.Size==40 && Marshal.SizeOf(typeof(Live))==336,"x64 mouse & sensor ABI");
        Start();F(1200,.08,.08,.2);Verify(c.X==960 && c.Y==540 && events.Count==0,"noise gate");
        for(int i=0;i<3;i++){
            Start(new Options{Mode=i});F(420,6,4);
            Verify(c.X>1100&&c.Y<480,"move up right mode "+i);
            F(1000,-8,-7);Verify(c.X<960&&c.Y>540,"move down left mode "+i);
        }
        Start(new Options{Mode=1,ReverseX=true,ReverseY=true});F(800,24,16);
        Verify(c.X==0&&c.Y==1080,"inverse + clamp");
        Start();Tilt(-1);Verify(events.Count==0,"defer single tap");F(520);
        Verify(events.SequenceEqual(new[]{InputEvent.Left}),"single left");
        Start();Tilt(1);F(520);Verify(events.SequenceEqual(new[]{InputEvent.Right}),"single right");
        Start();Tilt(-1);Tilt(-1);F(520);Verify(events.SequenceEqual(new[]{InputEvent.Double}),"double without triple");
        Start();F(700,0,0,-12);F(220,5,2,-12);Verify(c.Holding && c.X>1050 && c.Y<510,"drag follows");
        F(550);Verify(!c.Holding && events.SequenceEqual(new[]{InputEvent.Down,InputEvent.Up}),"drag release");
        Start();F(750,0,0,13);F(400,0,7,13);F(700,0,-6,13);F(440);
        Verify(events.Contains(InputEvent.WheelUp)&&events.Contains(InputEvent.WheelDown)&&!events.Contains(InputEvent.Right)&&!c.Scrolling,"wheel both ways");
        Start();F(720,0,0,-13);c.CheckTime(now+320);Verify(!c.Active&&!c.Holding&&events.Last()==InputEvent.Up,"lost connection releases button");
        Start();Tilt(-1);c.Stop("F8");F(600);Verify(!c.Active && events.Count==0,"cancel pending click on pause");
        Start();F(720,0,0,-13);c.Stop("F8");Verify(events.Last()==InputEvent.Up && !c.Active,"pause drag");
        Start();F(800,0,0,-14);F(40,60);Verify(!c.Active && !c.Holding,"look-away guard");
        Start();F(300,1,0,-3.2);F(500);Verify(events.Count==0,"small roll ignored");
        Start(new Options{ReverseRoll=true});Tilt(-1);Verify(events.Last()==InputEvent.Right,"reverse tilt");
        Start(new Options{Left=Binding.Middle,Twice=Binding.None});Tilt(-1);Verify(events.Single()==InputEvent.Middle,"custom map and no delay");
        Start(new Options{Dwell=Binding.Left});F(3400);Verify(events.Count==1,"dwell one-shot");
        F(2000,4);Verify(events.Count==2,"dwell rearm");
        Start(new Options{Nod=Binding.Right});F(180,0,-13);F(600);Verify(events.SequenceEqual(new[]{InputEvent.Right}),"nod down and return");
        Start();c.Keyboard(9,now);c.Keyboard(10,now);c.Keyboard(11,now);F(120,5);c.Keyboard(11,now);
        Verify(events.SequenceEqual(new[]{InputEvent.Left,InputEvent.Right,InputEvent.Down,InputEvent.Up}),"keyboard assist");
        Start();for(int i=0;i<11000;i+=20)c.Feed(Desktop.Sample(i),now+=20);
        Verify(events.Take(5).SequenceEqual(new[]{InputEvent.Left,InputEvent.Right,InputEvent.Double,InputEvent.Down,InputEvent.Up})&&events.Contains(InputEvent.WheelDown),"complete practice playback");
        var cal=new FivePoint();
        foreach(var z in new[]{new Pose(1,1,0),new Pose(-13,1,0),new Pose(17,1,0),new Pose(1,11,0),new Pose(1,-7,0)})
            for(int j=0;j<70;j++)cal.Update(z,now+=20);
        var o=new Options();cal.Apply(o);
        Verify(o.Calibrated&&o.West==14&&o.East==16&&o.South==8&&o.North==10,"five point bounds");
        Start();F(60,double.NaN);Verify(!c.Active,"invalid frame rejected");
        Start();F(40,0,0,-15);F(640);Verify(events.Count==0,"short spike ignored");
        Start(new Options{Mode=2});F(400,0.3,0.2);Verify(c.X==960&&c.Y==540,"joystick neutral");
        Start(new Options{Gestures=false,Nod=Binding.Left,Dwell=Binding.Left});
        F(1200,3,0,-13);F(2000,4);Tilt(1);F(300,4);
        Verify(events.Count==0 && c.X>1000,"movement only");
        c.Keyboard(9,now);Verify(events.Single()==InputEvent.Left,"keys still work with gestures disabled");
        Start(new Options{Right=Binding.Pause});Tilt(1);Verify(!c.Active && events.Count==0,"gesture pause");
        Start(new Options{LongLeft=Binding.Scroll,LongRight=Binding.Drag});
        F(820,0,0,15);F(160);Verify(events.SequenceEqual(new[]{InputEvent.Down,InputEvent.Up}),"remapped right drag");
        Start();F(140,4,0,-12);double frozen=c.X;F(240,8,3,-12);Verify(c.X==frozen,"lock while tilting");
        Start();Tilt(-1);F(480);Tilt(-1);F(480);Verify(events.SequenceEqual(new[]{InputEvent.Left,InputEvent.Left}),"two separate singles");
        AimChecks();
    }
    void AimChecks(){
        var a=new Options{Mode=1,SpeedX=70,SpeedY=70,West=4.94,East=8.15,North=5.49,South=6.31,Dead=44,Smooth=78};
        Start(a);
        F(700,-2,1);double ax=c.X,ay=c.Y;
        F(60,-3.6,-.4);
        Verify(Math.Abs(ax-c.X)>2,"simulated yaw starts before tilt");
        F(200,-4,-.5,-13);F(140,-2,1);F(500,-2,1);
        Verify(events.Single()==InputEvent.Left && Math.Abs(c.X-ax)<1 && Math.Abs(c.Y-ay)<1,"recover recent aim from early coupled yaw");
        Start(a);F(700,-2,1);ax=c.X;F(60,4,1);double target=c.X;
        F(220,5,1,13);F(500,4,1);
        Verify(target-ax>150 && events.Single()==InputEvent.Right && Math.Abs(c.X-target)<1,"do not rewind a large intentional target change");
        Start(a);F(100,2,1,6);F(400);
        Verify(!c.Aiming && events.Count==0 && c.X==960 && c.Y==540,"sub-threshold return has no smoothing tail");
        Start(a);F(240,2.7,-2,13);F(1000,.8,-.6);
        Verify(events.Single()==InputEvent.Right && Math.Abs(c.X-960)<1 && Math.Abs(c.Y-540)<1,"residual return pose does not pull cursor");
        F(700,4,-2);Verify(c.X>1100 && c.Y>570,"absolute tracking resumes after settle");
        Start(a);F(800,-2,2,-13);
        Verify(c.Holding && c.X==960 && c.Y==540,"absolute drag begins at locked aim");
        F(500,1,1,-13);double dropX=c.X,dropY=c.Y;
        Verify(dropX>1130 && dropY>556,"absolute dragging follows deliberate motion");
        F(200,3,0);F(600,3,0);
        Verify(events.SequenceEqual(new[]{InputEvent.Down,InputEvent.Up}) && Math.Abs(c.X-dropX)<1 && Math.Abs(c.Y-dropY)<1,"drop does not snap back");
        Start(a);F(850,2,-1,13);F(620,2,5,13);F(600);
        Verify(events.Contains(InputEvent.WheelUp) && Math.Abs(c.X-960)<1 && Math.Abs(c.Y-540)<1,"scroll keeps aim");
        Start(a);F(200,2,1,-13);F(160);c.Stop("F8");
        Verify(!c.Aiming && events.Count==0,"pause cancels aim");
        Start(a);F(140,-2,1,-13);c.CheckTime(now+330);
        Verify(!c.Aiming && events.Count==0,"signal loss cancels aim");
        Start(a);F(160,0,0,3);F(800,3,0,3);
        Verify(events.Count==0 && c.X>1100 && !c.Aiming,"resting roll cannot freeze pointer");
        Start(a);
        bool blocked=false;
        for(int j=1;j<=40;j++){F(20,j*.16,j*.05,j*.04);blocked|=c.Aiming;}
        Verify(!blocked && c.X>1350 && events.Count==0,"normal aiming with mild roll");
        Start(a);F(100,0,0,-2);F(300);F(500,3,1);
        Verify(c.X>1100 && events.Count==0 && !c.Aiming,"aborted tilt unlocks");
        Start(a);F(120,-2,0,-12);c.Keyboard(11,now);F(400,1,0,-12);c.Keyboard(11,now);
        Verify(!c.Aiming && !c.Holding && events.SequenceEqual(new[]{InputEvent.Down,InputEvent.Up}),"keyboard can take over prediction");
        Start(new Options{Left=Binding.None,Twice=Binding.None,LongLeft=Binding.None});
        F(140,2,-2,-13);Verify(!c.Aiming && c.X>1000 && c.Y>580,"unmapped tilt does not lock");
        Start(new Options{AimLock=false});F(180,2,0,3);
        Verify(!c.Aiming && c.X>1000,"opt out of early aim lock");
    }
    public static string Check(){var t=new Tests();t.Run();t.RunStation();return t.report.AppendLine(t.n+" checks passed").ToString();}
}
}
