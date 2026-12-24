using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Shapes;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Windows.Input;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using Microsoft.Win32;
using Path=System.IO.Path;

[assembly:AssemblyTitle("HeadPilot 2.1 · 眼动与头控")]
[assembly:AssemblyProduct("HeadPilot")]
[assembly:AssemblyVersion("2.1.0.0")]
namespace HeadPilot {
partial class Desktop {
    Controller control,practice;
    readonly WindowsMouse real=new WindowsMouse();
    Practice pad;
    Sensor sensor;
    Live live;
    Hotkeys keys;
    readonly DispatcherTimer timer=new DispatcherTimer(DispatcherPriority.Input);
    long sequence,refreshAt,messageTo,demoAt,armedAt,stableAt,readyAt;
    string message="";
    Pose reference,stable;
    bool closing,showingDemo,wasReady;
    int seen;
    bool Ready{get{return live.Ready(Sensor.Now);}}
    bool InPractice{get{return practice!=null&&practice.Active;}}
    public Window MainWindow{get{return win;}}
    public Desktop(bool preview){
        rendering=preview;
        o=preview?new Options():Options.Load();InitStation();
        control=new Controller(o,real);
        var asm=Assembly.GetExecutingAssembly();
        using(var stream=asm.GetManifestResourceStream("Shell.xaml"))win=(Window)XamlReader.Load(stream);
        using(var icon=asm.GetManifestResourceStream("headpilot.ico")){
            var frames=BitmapDecoder.Create(icon,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad).Frames;
            win.Icon=frames.Last();Find<Image>("Mark").Source=frames.Last();
        }
        var area=SystemParameters.WorkArea;
        if(!preview){
            win.Width=Math.Min(win.Width,area.Width-24);win.Height=Math.Min(win.Height,area.Height-18);
            win.MinHeight=Math.Min(area.Height-8,530);win.MinWidth=Math.Min(area.Width-8,798);
        }
        page=Find<StackPanel>("Page");toggle=Find<Button>("Toggle");
        toggle.Click+=delegate{Toggle();};
        Chrome();
        if(preview){
            readyAt=Sensor.Now-45000;
            live=new Live{status=3,yaw=6.8,pitch=-3.4,roll=5.6,left=98,right=97,box=73,
                rate=66.3,device="AirPods Pro",service=16,sequence=55,sampleTime=Sensor.Now};
        }
        Page(0);
        if(preview)return;
        win.SourceInitialized+=delegate{
            keys=new Hotkeys(win,delegate(int k){
                if(k==8)Toggle();
                else {
                    if(!Ready)Pause("姿态信号中断，已暂停");
                    else control.Keyboard(k,Sensor.Now);
                    if(!control.Active)keys.Extra(false);
                }
            });
            if(!keys.Available)Note("F8 被其他程序占用。请释放快捷键后重新打开。",12000);
        };
        win.Loaded+=delegate{
            OpenSensor();timer.Interval=TimeSpan.FromMilliseconds(9);timer.Tick+=Tick;timer.Start();
            SystemEvents.DisplaySettingsChanged+=DisplayChanged;
            SystemEvents.SessionSwitch+=Session;
            SystemEvents.PowerModeChanged+=Power;
        };
        win.Closing+=delegate{Shutdown();};
        win.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape&&(InPractice||IsBusy||quickPending)){quickPending=false;Pause("已暂停");EndPractice();e.Handled=true;}};
    }
    void DisplayChanged(object sender,EventArgs e){
        win.Dispatcher.BeginInvoke(new Action(delegate{
            if(closing)return;
            if(IsBusy || CameraOn || board!=null || cal!=null) {
                ResetAll("显示器设置已改变。请在使用的屏幕上重新校准。");Page(current);
            }
        }));
    }
    void Session(object sender,SessionSwitchEventArgs e){
        if(e.Reason==SessionSwitchReason.SessionLock || e.Reason==SessionSwitchReason.ConsoleDisconnect || e.Reason==SessionSwitchReason.RemoteDisconnect)
            win.Dispatcher.BeginInvoke(new Action(delegate{ResetAll("会话中断，已暂停");Page(current);}));
    }
    void Power(object sender,PowerModeChangedEventArgs e){
        if(e.Mode==PowerModes.Suspend)win.Dispatcher.BeginInvoke(new Action(delegate{ResetAll("系统休眠，已暂停");Page(current);}));
    }
    public void Shutdown(){
        if(closing)return;
        closing=true;timer.Stop();
        control.Stop("退出");StopEyes();CloseBoard();CloseCamera();
        EndPractice();CancelCal();
        if(keys!=null)keys.Dispose();
        SystemEvents.DisplaySettingsChanged-=DisplayChanged;
        SystemEvents.SessionSwitch-=Session;SystemEvents.PowerModeChanged-=Power;
        if(sensor!=null)sensor.Dispose();
        if(dirty && !rendering)o.Save();
    }
    void Configure(){if(sensor!=null)sensor.Configure(o);}
    void Reset(){
        Pause("已暂停"); EndPractice();
        if(MessageBox.Show(win,"恢复默认灵敏度、手势和设备选项，并移除五点校准记录？","恢复默认设置",MessageBoxButton.OKCancel,
          MessageBoxImage.Question,MessageBoxResult.Cancel)!=MessageBoxResult.OK)return;
        CloseCamera();o=new Options();sight.Strength=o.Steady;OpenSensor();control=new Controller(o,real);Changed();Configure();Page(4);Note("已恢复默认值。设备名称下次打开生效。");
    }
    void Note(string s,int ms=4600){message=s;messageTo=Sensor.Now+ms;refreshAt=0;}
    void Pause(string reason){
        armedAt=0;control.Stop(reason);control.Guide=null;mix=null;StopEyes();
        if(keys!=null)keys.Extra(false);
        if(!String.IsNullOrEmpty(reason))Note(reason);
    }
    void Toggle(){
        if(rendering||closing)return;
        if(board!=null){CloseBoard();Note("已退出训练或测试，桌面保持暂停。");return;}
        if(quickPending){quickPending=false;Note("已取消自动校准。");return;}
        if(cal!=null){CancelCal();Note("已退出校准，头控保持暂停");return;}
        if(InPractice){EndPractice();Note("已结束练习，再按 F8 开启头控");return;}
        if(IsBusy){Pause("已暂停，按 F8 恢复");return;}
        if(keys==null || !keys.Available){Note("无法注册 F8。请关闭占用 F8 的应用，再打开 HeadPilot。");return;}
        if(o.Source!=0){
            GetScreen();
            if(!Fits(model)||!EyeOK){Note("请在当前屏幕完成眼动校准，并保持双眼可见。");return;}
            if(o.Source==1){ArmEyes(Sensor.Now);return;}
            if(!area.Contains(System.Windows.Forms.Cursor.Position)){Note("请把鼠标放到校准屏幕，再按 F8。");return;}
        }
        if(sensor==null){OpenSensor();if(sensor==null){Note("耳机组件未启动");return;}}
        live=sensor.Read();
        if(!Ready){Note(Advice());return;}
        stable=live.Angles;stableAt=Sensor.Now;armedAt=stableAt;
        Note("请正视屏幕并短暂停稳，按 F8 可取消");
    }
    void Activate(long now){
        if(now-armedAt>6500){Pause("未检测到稳定姿态，请再按 F8");return;}
        Pose d=live.Angles.Offset(stable);
        if(Math.Abs(d.R)>1.9 || Math.Abs(d.Y)>1.8 || Math.Abs(d.P)>1.8){stable=live.Angles;stableAt=now;return;}
        if(now-stableAt<520 || now-armedAt<650)return;
        if(o.Keys && !keys.Extra(true)){Pause("F9–F11 被占用，请关闭键盘辅助或者释放快捷键");return;}
        if(o.Source==2 && (!EyeOK||!area.Contains(System.Windows.Forms.Cursor.Position))){Pause("请将光标放在校准屏幕，并保持双眼可见。");return;}
        if(!real.Begin(control,live.Angles,now)){Pause("请先松开鼠标按键，再按 F8");return;}
        if(o.Source==2){mix=new Mix(o,sight,true);control.Guide=mix.Map;}
        reference=live.Angles;armedAt=0;Note(sourceNames[o.Source]+"已开启，F8 暂停");
    }
    void Zero(){
        if(!Ready){Note(Advice());return;}
        Pause("");EndPractice();reference=live.Angles;
        Note("正视角已更新。按 F8 开启时也会重新取中心。");
    }
    string Advice(){
        if(o.Source==1)return "独立眼控无需连接耳机。";
        if(live.status==1 || live.status==2)return "正在初始化，请戴好耳机并正视屏幕，保持稳定约 1 秒。";
        if(live.status==5 && (live.error==170||live.error==231||live.error==32))
            return "采样通道被占用。请停止原版 PodMotion 采样，这里会自动重试。";
        if(live.status==5 && (live.error==2 || live.error==3))
            return "未找到 PodMotion 后台。请检查 PodMotionRadio 服务是否已运行。";
        if(live.status==5)return "采样未成功（"+live.error+"）。请停止原版采样并检查蓝牙连接。";
        if(live.status==4||live.status==3)return "暂时没有姿态数据。请戴好耳机，正在重连。";
        return String.IsNullOrEmpty(live.device)?"请在 Windows 蓝牙中连接并戴好 AirPods，随后会自动开始采样。":"已找到配对记录。请在 Windows 蓝牙里连接耳机并戴好。";
    }
    void Tick(object sender,EventArgs args){
        if(closing)return;
        long t=Sensor.Now;
        if(sensor!=null)live=sensor.Read();
        VisionTick(t);
        bool good=live.Ready(t),fresh=live.sequence!=sequence;
        if(!good){
            if(control.Active||armedAt!=0)Pause("姿态信号中断，已暂停。重连后按 F8 开启。");
            if(InPractice && !showingDemo){EndPractice();Note("姿态信号中断，练习已停止");}
            if(cal!=null){CancelCal();Note("连接中断，未更改原有校准");}
            if(wasReady){reference=new Pose();readyAt=0;}
        }else{
            if(!wasReady)readyAt=t;
            if(armedAt!=0 && fresh)Activate(t);
            if(control.Active){
                if(o.Takeover && real.TakenOver())Pause("实体鼠标已接管。按 F8 重新开启头控。");
                else {
                    if(fresh)control.Feed(live.Angles,t);else control.CheckTime(t);
                    if(!control.Active)Pause(control.StopReason);
                }
            }
            if(fresh && cal!=null)CalStep(t);
        }
        wasReady=good;
        if(InPractice && (showingDemo||fresh)){
            if(showingDemo && t-demoAt>=DemoLength){EndPractice();Note("演示已结束。正式练习时将使用耳机数据。");}
            else{
                practice.Feed(showingDemo?Sample(t-demoAt):live.Angles,t);
                if(!practice.Active)EndPractice();
            }
        }
        sequence=live.sequence;
        if(dirty && t>=saveAt){dirty=false;if(!o.Save())Note("保存设置失败，请检查本地应用数据目录的写入权限。");}
        int interval=good||InPractice||CameraOn||board!=null?9:100;
        if(timer.Interval.TotalMilliseconds!=interval)timer.Interval=TimeSpan.FromMilliseconds(interval);
        if(t>=refreshAt){Refresh();refreshAt=t+(good||InPractice||CameraOn?56:350);}
    }
    static string Pct(int pct){return pct<0?"—":pct+"%";}
    void Refresh(){
        long t=Sensor.Now;
        if(rendering && live.status==3)live.sampleTime=t;
        bool good=Ready,driving=Driving;
        string title="HeadPilot 2.1 定位测试版  ·  "+sourceNames[o.Source]+"  —  "+(board!=null?"训练或测试":InPractice?"练习中":driving?"控制中  ·  F8 暂停":o.Source==1?(CameraOn?"相机已开启":"相机已关闭"):good?"已连接  ·  仅采样":live.status==5?"采样重试中":live.status==0?(String.IsNullOrEmpty(live.device)?"等待耳机":"已配对  ·  等待连接"):"正在连接");
        if(keys!=null&&!keys.Available)title+="  ·  F8 被占用";
        if(win.Title!=title)win.Title=title;
        Pose p=good?live.Angles.Offset(reference):new Pose();
        if(o.ReverseRoll)p.R=-p.R;
        bool arming=armedAt!=0||armedEyes!=0;
        Find<TextBlock>("ControlLabel").Text=InPractice?"结束练习":arming?"取消开启":driving?"暂停控制":"开启控制";
        Find<System.Windows.Shapes.Path>("PlayGlyph").Data=driving||arming||InPractice?pause:play;
        toggle.Background=B(driving||arming?"#E24140":primary);
        toggle.IsEnabled=InPractice||driving||arming||((keys==null||keys.Available) && (o.Source==1?EyeOK:good&&(o.Source==0||EyeOK)));
        Find<Ellipse>("Led").Fill=B(good?"#26BC59":live.status==5?"#F18B13":"#A1ACD1");
        Find<TextBlock>("Link").Text=good?"已连接":live.status==0?"等待连接":live.status==5?"连接异常":"正在连接";
        Find<TextBlock>("Device").Text=String.IsNullOrWhiteSpace(live.device)?"AirPods":live.device;
        Find<TextBlock>("Hz").Text=good?(live.rate>0?live.rate.ToString("0.0")+" Hz  ·  实时采样":"正在采样"):"自动检测中";
        string text=t<messageTo?message:InPractice?"练习模式，不操作桌面":arming?"请保持正视，按 F8 可取消":
            driving?"正在控制桌面   ·   "+control.State+"   ·   F8 暂停":!good?Advice():"只采样，不操作桌面。正视屏幕后按 F8 开启。";
        if(keys!=null&&!keys.Available && !InPractice)text="F8 已被占用，桌面控制已锁定。释放快捷键后重新打开。";
        if(o.Source==1){
            Find<TextBlock>("Device").Text="本机摄像头";
            Find<TextBlock>("Link").Text=CameraOn?"相机使用中":"相机已关闭";
            Find<TextBlock>("Hz").Text=CameraOn?sight.Hz.ToString("0.0")+" Hz  ·  "+ModelName:"手动开启";
            Find<Ellipse>("Led").Fill=B(CameraOn?"#26BC59":"#A1ACD1");
        }
        if(o.Source!=0 && t>=messageTo && (keys==null||keys.Available)){
            text=driving?"控制中  ·  "+(eye!=null?eye.State:!sight.Usable(t)?"仅耳机定位":control.Aiming?"瞄准锁定":mix!=null?mix.Phase:control.State)+"   ·   F8 暂停":
                arming?"请注视中央，停稳后开启":!CameraOn?"相机默认关闭。请手动打开并校准。":quickPending?"双眼可见后会自动进入校准，F8 可取消。":
                model==null?"请先校准或载入个人模型。":o.Source==2&&!good?"等待耳机连接。":"建议先做精度测试，再按 F8 开启控制。";
        }
        Find<TextBlock>("Status").Text=text;
        Find<TextBlock>("ModeLabel").Text=(o.Source==0?modes[o.Mode]:sourceNames[o.Source])+"  ·  "+(driving?(o.Gestures?"控制中":"仅移动"):InPractice?"练习中":"已暂停");
        if(calButton!=null)calButton.IsEnabled=zeroButton.IsEnabled=good;
        RefreshVision(t);
        if(current==0&&o.Source!=1){
            scope.Update(p,good,driving&&control.Aiming);
            unitName.Text=Find<TextBlock>("Device").Text;
            readRate.Text=good?(live.rate>0?live.rate.ToString("0.0")+" Hz":"采样中"):"等待信号";
            rateLight.Fill=Find<Ellipse>("Led").Fill;
            meters[0].Set(good?live.left:-1);meters[1].Set(good?live.right:-1);meters[2].Set(good?live.box:-1);
            angles[0].Text=good?p.Y.ToString("0.0°"):"—";angles[1].Text=good?p.P.ToString("0.0°"):"—";angles[2].Text=good?p.R.ToString("0.0°"):"—";
            bat[0].Text=good?Pct(live.left):"—";bat[1].Text=good?Pct(live.right):"—";bat[2].Text=good?Pct(live.box):"—";
            currentAction.Text=arming?"准备开启":driving?(t-control.EventTime<850?control.Last:control.State):good?"仅采样":live.status==5?"重试中":"未连接";
            actionPill.Background=B(driving?"#DFF8EA":good?light:"#F0F1F4");currentAction.Foreground=B(driving?teal:good?"#0468D6":muted);
        }
        if(current==3){
            tryButton.IsEnabled=good||InPractice;tryButton.Content=InPractice?"结束练习":"开始练习";
            if(InPractice){
                scope.X=pad.X;scope.Y=pad.Y;scope.Pressed=pad.Down;scope.Fraction=practice.Progress;scope.Locked=practice.Aiming;
                if(seen!=pad.Events){
                    seen=pad.Events;
                    double w=scope.ActualWidth,h=scope.ActualHeight;
                    double[] xx={.5,.2,.78,.76,.25},yy={.5,.27,.67,.27,.72};
                    scope.Selected=-1;
                    for(int i=0;i<5;i++){
                        double dx=30+pad.X*(w-60)/1600-xx[i]*w,dy=30+pad.Y*(h-60)/900-yy[i]*h;
                        if(dx*dx+dy*dy<24*24)scope.Selected=i;
                    }
                }
                scope.InvalidateVisual();
                countLabel.Text=pad.Events+" 次操作    ·    滚动 "+pad.Scroll+" 格";
                currentAction.Text=(showingDemo?"演示  /  ":"练习  /  ")+(t-practice.EventTime<820?practice.Last:practice.State);
                testInfo.Text=showingDemo?"正在模拟转头、单击、双击、拖动和滚动。使用默认手势。":!o.Gestures?"请在手势映射中关闭「仅移动」，再练习点击。":
                    "侧倾 "+(o.ReverseRoll?-1:1)*Math.Round(live.Angles.Offset(practice.Zero).R,1)+"°    ·    阈值 "+o.Threshold+"°\n"+(scope.Selected>=0?"命中目标 "+(scope.Selected+1):"试着瞄准一个圆点。");
            }
        }
        if(current==4)connection.Set(good,driving);
        if(current==4)diag.Text=good?"姿态通道  "+live.service+"     ·     "+live.rate.ToString("0.0")+" Hz\n当前采样 "+Math.Max(0,(t-readyAt)/1000)+" 秒    ·    "+(o.Output==0?"UDP 已关闭":live.outputError==0?"UDP 输出中":"UDP 错误 "+live.outputError):Advice();
    }
    void EndPractice(){
        if(practice!=null)practice.Stop("结束练习");
        if(current==3 && practice!=null){
            currentAction.Text=showingDemo?"演示已结束":"练习已结束";
            testInfo.Text="练习不会操作桌面。正视屏幕后按 F8，开始使用真实光标。";
            scope.Fraction=0;scope.Pressed=scope.Locked=false;scope.InvalidateVisual();
        }
        practice=null;showingDemo=false;
    }
    void BeginPractice(){
        if(InPractice){EndPractice();return;}
        if(!Ready){Note(Advice());return;}
        StartPractice(false);
    }
    void Demo(){EndPractice();StartPractice(true);}
    void StartPractice(bool demo){
        Pause("");showingDemo=demo;messageTo=0;
        demoAt=Sensor.Now;pad=new Practice{X=800,Y=450};seen=0;scope.Selected=-1;
        practice=new Controller(demo?new Options():o,pad);
        practice.Start(demo?new Pose():live.Angles,demoAt,new System.Drawing.Rectangle(0,0,1601,901),800,450);
        Refresh();
    }
    const int DemoLength=11000;
    internal static Pose Sample(long ms){
        double[,] frames={{0,0,0,0},{500,0,0,0},{1300,-9,4,0},{1500,-9,4,0},{1650,-9,4,-13},
            {1840,-9,4,-13},{1970,-9,4,0},{2600,-9,4,0},{3450,7,-3,0},{3600,7,-3,13},
            {3780,7,-3,13},{3920,7,-3,0},{4200,7,-3,0},{4360,7,-3,-13},{4500,7,-3,-13},
            {4600,7,-3,0},{4750,7,-3,-13},{4900,7,-3,-13},{5000,7,-3,0},{5530,7,-3,0},
            {5720,7,-3,-14},{6510,7,-3,-14},{7280,-5,3,-14},{7500,-5,3,0},{8000,-5,3,0},
            {8180,-5,3,13},{8950,-5,3,13},{9340,-5,-4,13},{9880,-5,-4,13},{10300,-5,3,13},{10500,-5,3,0},{11000,-5,3,0}};
        for(int k=1;k<frames.GetLength(0);k++)if(ms<=frames[k,0]){
            double a=(ms-frames[k-1,0])/(frames[k,0]-frames[k-1,0]);
            Func<int,double> v=i=>frames[k-1,i]*(1-a)+frames[k,i]*a;
            return new Pose(v(1),v(2),v(3));
        }
        return new Pose();
    }
    Window cal;
    FivePoint points;
    Canvas canvas;
    Border target;
    TextBlock direction,hint;
    Border progress;
    void StartCal(){
        quickPending=false;
        if(!Ready||cal!=null){Note(Advice());return;}
        EndPractice();Pause("");points=new FivePoint();
        cal=new Window{Owner=win,Title="HeadPilot 五点校准",WindowStyle=WindowStyle.None,
            ResizeMode=ResizeMode.NoResize,Background=new LinearGradientBrush(B("#E9F5FF").Color,B("#F1EEFF").Color,48),FontFamily=win.FontFamily,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,Width=win.ActualWidth,Height=win.ActualHeight,ShowInTaskbar=false};
        canvas=new Canvas();
        direction=Tx("",26,ink,true);hint=Tx("",16,muted);
        target=Card(new Ellipse{Width=18,Height=18,Fill=B(primary)},16,"White",45);
        target.Effect=new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=26,ShadowDepth=0,Opacity=.32,Color=B(primary).Color};
        target.BorderBrush=B("#8BC7FF");target.BorderThickness=new Thickness(2);
        progress=Card(null,0,primary,4);progress.Height=7;progress.HorizontalAlignment=HorizontalAlignment.Left;
        var bar=Card(progress,0,"#C3D8F4",4);bar.Width=280;
        var msg=Stack(direction,Margin(hint,0,13),Margin(bar,0,19),Margin(Tx("按 Esc 或 F8 取消",13,muted),0,16));
        foreach(FrameworkElement item in msg.Children)item.HorizontalAlignment=HorizontalAlignment.Center;
        msg.HorizontalAlignment=HorizontalAlignment.Center;msg.VerticalAlignment=VerticalAlignment.Center;
        canvas.Children.Add(target);
        cal.Content=new Grid{Children={msg,canvas}};
        cal.Loaded+=delegate{if(cal!=null){cal.WindowState=WindowState.Maximized;PositionPoint();}};
        cal.SizeChanged+=delegate{if(cal!=null)PositionPoint();};
        cal.KeyDown+=(s,e)=>{if(e.Key==Key.Escape)CancelCal();};
        cal.Closed+=delegate{cal=null;};
        cal.Deactivated+=delegate{if(cal!=null)cal.Dispatcher.BeginInvoke(new Action(CancelCal));};
        cal.Show();
    }
    void PositionPoint(){
        if(points.Complete)return;
        double[] xs={.5,.08,.92,.5,.5},ys={.5,.5,.5,.1,.9};
        int n=points.Index;
        Canvas.SetLeft(target,xs[n]*canvas.ActualWidth-27);Canvas.SetTop(target,ys[n]*canvas.ActualHeight-27);
        var content=((Grid)cal.Content).Children[0] as StackPanel;
        content.Margin=n==0?new Thickness(0,209,0,0):new Thickness();
        direction.Text=(n+1)+" / 5     "+new[]{"正视屏幕中央","向左转头","向右转头","轻轻抬头","轻轻低头"}[n];
        hint.Text=String.IsNullOrEmpty(points.Guide)?"看向圆点，停稳后会自动记录":points.Guide;
        progress.Width=278*points.Fraction;
    }
    void CancelCal(){if(cal!=null){var c=cal;cal=null;c.Close();}}
    void CalStep(long t){
        if(!cal.IsActive)return;
        points.Update(live.Angles,t);
        if(points.Complete){
            points.Apply(o);reference=points.Marks[0];Changed();
            CancelCal();Page(current);Note("五点校准完成。请回到正视位置，再按 F8 开启。",7000);
        } else PositionPoint();
    }
    public void Render(string dir){
        Directory.CreateDirectory(dir);
        var surface=Find<Grid>("Surface");
        for(int n=0;n<6;n++){
            Page(n);Snapshot(surface,dir,"page"+n,1120,766,1);
            if(n==0)Snapshot(surface,dir,"dashboard",1120,766,2);
            Snapshot(surface,dir,"compact"+n,802,703,1);
            if(n==3){
                scope.X=258;scope.Y=196;scope.Selected=1;scope.Locked=true;
                tryButton.Content="结束练习";countLabel.Text="1 次操作    ·    滚动 0 格";
                Find<TextBlock>("ControlLabel").Text="结束练习";Find<System.Windows.Shapes.Path>("PlayGlyph").Data=pause;
                Find<TextBlock>("Status").Text="练习模式，不操作桌面";Find<TextBlock>("ModeLabel").Text="相对移动  ·  练习中";
                currentAction.Text="练习  /  瞄准锁定";testInfo.Text="侧倾 8.2°    ·    阈值 9°\n命中目标 2";
                scope.InvalidateVisual();Snapshot(surface,dir,"target",1120,766,1);
            }
        }
        live=new Live();Page(0);Snapshot(surface,dir,"offline",1140,822,1);
        saved=new Personal{Date="示例",Samples=Enumerable.Range(0,48).Select(i=>new Observation()).ToList()};imported=true;
        o.Source=1; Page(0); Snapshot(surface,dir,"eye",1140,822,1);Snapshot(surface,dir,"eye-narrow",802,700,1);
        o.Source=2;Page(0);Snapshot(surface,dir,"fusion",1140,822,1);
        Page(5);Snapshot(surface,dir,"training",1140,822,1);
        var box=new System.Drawing.Rectangle(0,0,1280,720);
        var example=new Lesson(null,true){Step=7};
        var art=new PanelArt(box,false){Spot=example.Target,Title=example.Guide,Hint="8 / 16     正在采集，保持注视",Footer="自动记录  ·  Esc 或 F8 取消并保留原校准",Fraction=.68};
        var demo=new Grid();demo.Children.Add(art);Snapshot(demo,dir,"calibration",1280,720,1);
        art.Task=new Trial(box,100);art.Spot=new Point(.28,.25);art.Title="独立眼控     1 / 12     128 px";
        art.Hint="注视停留或按空格确认";art.Footer="只移动虚拟光标    ·    Esc / F8 退出";art.DrawCursor=true;
        art.InvalidateVisual();Snapshot(demo,dir,"precision",1280,720,1);
    }
    void Snapshot(Grid surface,string dir,string name,int w,int h,int scale){
        Fit(w);
        var bounds=new Rect(0,0,w,h);
        AdjustHeight(h);
        surface.Measure(bounds.Size);surface.Arrange(bounds);surface.UpdateLayout();
        var bmp=new RenderTargetBitmap(w*scale,h*scale,96*scale,96*scale,PixelFormats.Pbgra32);bmp.Render(surface);
        var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
        using(var f=File.Create(Path.Combine(dir,name+".png")))enc.Save(f);
    }
}
}
