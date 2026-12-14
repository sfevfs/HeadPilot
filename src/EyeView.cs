using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Linq;

namespace HeadPilot {
sealed class EyeView:Art {
    public EyeFrame Frame;
    public bool Valid,On;
    public Point Gaze;
    public double Rate;
    static readonly Brush back=Fade(1.1,"#152649","#17295B","#0F1A3C");
    static readonly Brush shine=Glow(.5,.43,.58,.63,"#721C83FF","#030F60FD");
    static readonly Brush iris=Glow(.30,.23,.69,.79,"#9AFFF5","#2EBFDE","#1B67B8");
    static readonly Brush pupil=Glow(.44,.27,.65,.6,"#2B5075","#091936");
    void Eye(DrawingContext g,double x,double y,double r,bool left){
        g.PushTransform(new TranslateTransform(x,y));g.PushTransform(new ScaleTransform(r/64,r/64));
        if(Frame!=null&&Frame.Good&&(left?Frame.Left:Frame.Right)){
            Line(g,"M-60,0 Q0,38 60,0","#7AE3FF",4);
        }else{
            var shape=Geometry.Parse("M-61,0 C-26,-47 19,-47 61,0 C23,41 -29,41 -61,0 Z");
            g.DrawGeometry(Fade(1.1,"#B6DBFF","#FFFFFF","#C2DCFB"),P("#B6F4FF",1.5),shape);
            g.PushClip(shape);
            double dx=0,dy=0;
            if(Frame!=null&&Frame.Good){
                int k=left?7:0;var p=Frame.Points;
                var v=(p[k+6]-p[k]-(p[k+1]-p[k])*.5)/(p[k+1]-p[k]).Length;
                dx=Math.Max(-25,Math.Min(25,-160*v.X));dy=Math.Max(-14,Math.Min(14,150*v.Y));
            }
            g.PushTransform(new TranslateTransform(dx,dy));
            g.DrawEllipse(iris,P("#0D689D",2),new Point(),26,26);
            for(int i=0;i<360;i+=9)g.DrawLine(P("#7DCAFFFA",.9),Polar(15,i),Polar(23,i+4));
            g.DrawEllipse(pupil,null,new Point(),14,14);
            g.DrawEllipse(B("White"),null,new Point(-6,-7),4.8,4.8);
            g.DrawEllipse(B("#C5DFFF"),null,new Point(7,6),1.9,1.9);
            g.Pop();g.Pop();
        }
        g.Pop();g.Pop();
    }
    protected override void OnRender(DrawingContext g){
        double w=ActualWidth,h=ActualHeight;
        if(w<80||h<50)return;
        var shape=new RectangleGeometry(new Rect(0,0,w,h),19,19);
        g.PushClip(shape);g.DrawGeometry(back,null,shape);g.DrawGeometry(shine,null,shape);
        for(double x=w*.5%22;x<w;x+=22)for(double y=h*.5%22;y<h;y+=22)g.DrawEllipse(B("#339ACEFF"),null,new Point(x,y),.82,.82);
        Label(g,"双眼追踪",48,24,"#EDFAFF",14);
        Label(g,On?(Rate>0?Rate.ToString("0.0")+" Hz":"正在启动"):"相机关闭",w-53,24,On?"#72F8DC":"#B0CDF1",12);
        double cx=w*.5,cy=h*.49,k=Math.Min(w/410,h/218);
        var mid=new Point(cx,cy);
        if(!Valid){
            g.PushTransform(new TranslateTransform(cx,cy));
            g.PushTransform(new RotateTransform(Frame!=null&&Frame.Good?-Frame.Roll:0));
            for(int i=-1;i<=1;i+=2){
                var c=new Point(i*80*k,0);
                g.DrawEllipse(null,P("#3862C9FD",1.1),c,73*k,60*k);
                g.DrawEllipse(null,P("#3564BCFF",1),c,68*k,55*k);
                Eye(g,c.X,c.Y,k*55,i>0);
            }
            g.Pop();g.Pop();
        }else{
            double x=w-94,y=h-88;
            var paper=new Rect(47,41,x,y);
            g.DrawRoundedRectangle(B("#182D96FB"),P("#9A94D5FF",1.3),paper,10,10);
            for(int i=1;i<=3;i++){
                g.DrawLine(P("#4A8BB7EF"),new Point(47+x*i/4,41),new Point(47+x*i/4,41+y));
                g.DrawLine(P("#4A8BB7EF"),new Point(47,41+y*i/4),new Point(47+x,41+y*i/4));
            }
            var tip=new Point(47+x*Gaze.X,41+y*Gaze.Y);
            g.DrawEllipse(B("#246AF6D2"),P("#6FECCD",1.2),tip,16,16);
            g.DrawEllipse(B("#64F7CF"),P("#FFFFFF",2),tip,6,6);
        }
        Label(g,Valid?"屏幕注视位置":On?(Frame==null?"等待信号":Frame.Info):"仅本机处理  ·  不保存相机画面",mid.X,h-23,"#DFEBFF",12);
        g.Pop();
    }
}

partial class Desktop {
    TextBlock eyeState,eyeQuality,modelState,engineStatus,trainingStatus,faceDetail;
    EyeView eyeView;
    Button cameraButton,quickButton,trialButton,trainButton,refineButton,reuseButton;
    void ClearEyeUI(){
        eyeView=null;eyeState=eyeQuality=modelState=engineStatus=trainingStatus=faceDetail=null;
        cameraButton=quickButton=trialButton=trainButton=refineButton=reuseButton=null;
    }
    FrameworkElement SourceBar(){
        var row=new UniformGrid{Columns=3};
        string[] icons2={ear,eyeIcon,fuseIcon};
        for(int i=0;i<3;i++){
            int k=i;bool on=o.Source==i;
            var b=Btn("",()=>ChangeSource(k),on);b.Height=43;b.Padding=new Thickness(5,2,5,2);
            if(!on){b.Background=B("White");b.BorderBrush=B("#16172C45");b.BorderThickness=new Thickness(1);}
            b.Content=Row(Margin(Glyph(icons2[i],on?"White":primary,17),0,0,9),Tx(sourceNames[i],14,on?"White":ink,true));
            System.Windows.Automation.AutomationProperties.SetName(b,sourceNames[i]);
            row.Children.Add(Margin(b,i==0?0:4,0,i==2?0:4));
        }
        return row;
    }
    void EyeHome(){
        bool only=o.Source==1;
        eyeView=new EyeView{Height=only?268:210};
        eyeState=Tx("等待相机",14,ink,true);eyeQuality=Tx("",12,muted);
        modelState=Tx("",13,primary,true);
        cameraButton=Btn("打开并校准",()=>CameraSwitch(true),!CameraOn&&saved==null);
        quickButton=Btn("本次校准",()=>StartLesson(0));
        trialButton=Btn("精度测试",StartTrial);
        var panel=Stack(Ends(Heading(only?"视线控制":"视线辅助",eyeIcon,"#16ACA1"),modelState),
            Margin(eyeState,0,13),Margin(eyeQuality,0,5),Margin(cameraButton,0,13),Margin(Pair(quickButton,trialButton,1,9),0,8));
        if(saved!=null)panel.Children.Add(Margin(Btn("个人模型 · 3 点纠偏",AlignSession,true),0,8));
        panel.VerticalAlignment=VerticalAlignment.Center;
        var scene=Card(eyeView,6,"White",23);
        page.Children.Add(Margin(Pair(scene,Card(panel,16),1.28,15),0,0,0,15));
        if(only){
            var how=Stack(Heading("开始使用",cross),Margin(Tx("1    依次看向圆点，已有模型可选 3 点纠偏。",14),0,16),
                Margin(Tx("2    进入精度测试，只会移动虚拟指针。",14),0,12),
                Margin(Tx("3    回到正中，按 F8 开启。再按 F8 暂停。",14),0,12),
                Margin(Btn("个人模型与眼动设置    ›",()=>Page(5)),0,20));
            var note=Stack(Heading("点击方式",hand,"#8471E5"),Margin(Tx(EyeActionName(),15,ink,true),0,16),
                Margin(Tx("首次开启请先移开视线再瞄准。闭眼超过 0.9 秒自动暂停，移动实体鼠标也会暂停。",13,muted),0,11),
                Margin(Tx("本次校准只在内存中生效。需要跨次使用时，可在「眼动与训练」中完成三轮训练。",13,muted),0,12));
            page.Children.Add(Pair(Card(how),Card(note),1.1,15));
        }
    }
    string EyeActionName(){return new[]{"停留不点击","停留单击","放大后二次停留","停留双击"}[o.EyeAction]+(o.Wink?" · 单眼点击开":"");}
    void EyeLab(){
        page.Children.Add(Margin(SourceBar(),0,0,0,15));
        modelState=Tx("",13,primary,true);
        eyeState=Tx("",14,ink,true);eyeQuality=Tx("",12,muted);faceDetail=Tx("",12,muted);
        cameraButton=Btn("打开相机",()=>CameraSwitch(false),!CameraOn);
        quickButton=Btn("16 点快速校准",()=>StartLesson(0));
        cameraButton.Height=quickButton.Height=38;
        var first=Stack(Ends(Heading("本次校准",eyeIcon,"#12ACA4"),modelState),
            Margin(eyeState,0,16),Margin(eyeQuality,0,5),Margin(faceDetail,0,7),Line(14),
            Tx("自然坐好，目光跟随圆点。关闭相机即清除本次校准。",13,muted),
            Margin(Pair(cameraButton,quickButton,1,8),0,14));
        trainButton=Btn("三轮训练",()=>StartLesson(1));
        refineButton=Btn("补充 9 点",()=>StartLesson(2));
        reuseButton=Btn("载入已保存的模型",Reuse);
        trainingStatus=Tx("",13,ink,true);
        var next=Stack(Heading("个人模型",wave,"#6863E9"),Margin(trainingStatus,0,14),
            Margin(Tx("48 次注视，学习不同坐姿。仅保存特征数值和回归系数，不保存照片。",13,muted),0,7),
            Margin(Pair(trainButton,refineButton,1,8),0,16),Margin(reuseButton,0,9));
        if(saved!=null&&o.Source!=0)next.Children.Add(Margin(Btn("个人模型 · 3 点纠偏",AlignSession,true),0,8));
        page.Children.Add(Pair(Card(first),Card(next),1.05,14));
        trialButton=Btn("开始测试",StartTrial,true);
        var summary=Stack(Ends(Heading("12 点精度测试",cross),trialButton));
        for(int i=0;i<3;i++){
            var t=Tx(String.IsNullOrEmpty(reports[i])?"暂无记录":reports[i],13,muted);
            summary.Children.Add(Margin(Ends(Tx(sourceNames[i],13,i==o.Source?primary:ink,true),t),0,10));
        }
        page.Children.Add(Margin(Card(summary),0,14));
        var action=Select(new[]{"仅移动","停留单击","二次放大确认","停留双击"},o.EyeAction,v=>o.EyeAction=v,144);
        var device=Select(new[]{"默认相机 (0)","相机 1","相机 2","相机 3","相机 4"},o.Camera,v=>{o.Camera=v;CloseCamera();},137);
        var left=Stack(Heading("独立眼控",hand,"#FF9229"),Margin(Ends(Tx("停留动作",13),action),0,16),
            Margin(Scale("停留时间",700,2000,o.EyeMs,50,v=>o.EyeMs=v," ms"),0,15),
            Margin(Scale("放大倍率",2,6,o.Zoom,1,v=>o.Zoom=v," 倍"),0,12),
            Line(12),Switch("主动单眼闭合点击",o.Wink,v=>o.Wink=v),
            Margin(Tx("左眼单击、右眼右键。短眨眼不触发，闭合时冻结落点。",12,muted),0,8),
            Margin(Scale("最短闭合时间",200,650,o.WinkMs,10,v=>o.WinkMs=v," ms"),0,12),
            Margin(Switch("交换左右眼动作",o.SwapWink,v=>o.SwapWink=v),0,12),
            Margin(Switch("注视上下边缘滚动",o.EdgeScroll,v=>o.EdgeScroll=v),0,13));
        var smooth=Select(new[]{"灵敏","均衡","稳定"},o.Steady,v=>{o.Steady=sight.Strength=v;sight.Reset();},108);
        var right=Stack(Heading("协同与设备",fuseIcon,"#0AB893"),
            Margin(Ends(Tx("眼动防抖",13),smooth),0,15),
            Margin(Scale("目标附近的移动倍率",15,70,o.Fine,5,v=>o.Fine=v),0,18),
            Margin(Tx("目光稳定且头部同向时加速，靠近目标后减速。侧倾锁定优先。协同模式不使用停留单击。",13,muted),0,8),
            Line(15),Switch("辅助吸附标准按钮",o.Snap,v=>o.Snap=v),
            Margin(Tx("仅在眼控或协同模式下生效。附近有多个可点击项时跳过。",12,muted),0,7),
            Line(15),Ends(Tx("相机序号",13),device),
            Margin(Tx("切换序号后请重新打开相机。保持正面照明，尽量避免背后有亮窗。",12,muted),0,10));
        engineStatus=Tx("",12,muted);right.Children.Add(Margin(engineStatus,0,11));
        page.Children.Add(Margin(Pair(Card(left),Card(right),1.05,14),0,14,0,10));
    }
    void RefreshVision(long t){
        if(eyeState==null)return;
        bool enabled=o.Source!=0,started=CameraOn;
        var f=sight.Face;
        bool fresh=started&&f!=null&&f.Fresh(t);
        eyeState.Text=!enabled?"切换到眼控或协同模式后启用":!started?"摄像头未开启":!fresh?"正在启动本地识别…":f.Info+"   ·   "+sight.Hz.ToString("0.0")+" Hz";
        modelState.Text=enabled?ModelName:"仅耳机";
        eyeQuality.Text=!enabled?"当前不使用摄像头。":!started?"相机画面只在本机处理，启动时默认关闭。":quickPending?"双眼就绪后自动进入校准，按 F8 取消。":
            model==null?"看向屏幕圆点，完成后先试一试。":String.Format("回放中位 {0:0} px    ·    P90 {1:0} px",model.MedianError,model.P90);
        cameraButton.Content=started?"关闭摄像头":current==5?"打开相机":"打开并校准";
        cameraButton.IsEnabled=enabled;quickButton.IsEnabled=started;
        trialButton.IsEnabled=o.Source==0?Ready:EyeOK&&(o.Source==1||Ready);
        if(eyeView!=null){
            eyeView.On=started;eyeView.Frame=fresh?f:null;eyeView.Rate=sight.Hz;eyeView.Valid=EyeOK;eyeView.Gaze=sight.Pos;eyeView.InvalidateVisual();
        }
        if(current==5){
            trainButton.IsEnabled=started;refineButton.IsEnabled=reuseButton.IsEnabled=started&&saved!=null;
            trainingStatus.Text=saved==null?"尚未保存个人模型":(imported?"已从 2.0 重新拟合":saved.Date)+"  ·  "+saved.Samples.Count+" 个点";
            faceDetail.Text=fresh&&f.Good?String.Format("左眼 {0:0.00}    右眼 {1:0.00}    侧倾 {2:0.0}°",f.LeftRatio,f.RightRatio,f.Roll):"双眼开合度与头部侧倾将在这里显示";
            engineStatus.Text=fresh?f.Width+" × "+f.Height+"  ·  识别间隔 "+Math.Max(0,t-frameAt)+" ms":"本地推理  ·  无需联网";
        }
    }
}
}
