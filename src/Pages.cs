using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Input;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows.Markup;
using System.Windows.Media.Imaging;
using Path=System.Windows.Shapes.Path;

namespace HeadPilot {
partial class Desktop {
    const string primary="#0878F7", ink="#1B2029",muted="#646D7D",teal="#087E54",light="#E6F1FF";
    readonly string[] modes={"相对移动","绝对定位","速度模式"};
    readonly string[] titles={"控制台","光标移动","手势映射","校准与练习","设备设置","眼动与训练"};
    readonly string[] captions={
        "查看耳机姿态，随时切换鼠标控制。",
        "调整头部动作与光标移动之间的关系。",
        "侧倾后回正点击，保持侧倾拖动或滚动。",
        "先找准舒适的活动范围，再试试不同的动作。",
        "管理耳机采样、输出和安全选项。","校准视线，比较三种模式的操作精度。"};
    readonly string[] names={"关闭","左键单击","右键单击","双击","中键单击","按住左键拖动","滚轮模式","暂停头控"};
    Options o;
    Window win;
    StackPanel page;
    Button toggle,calButton,tryButton,zeroButton;
    int current;
    bool rendering,dirty;
    long saveAt;
    Scope scope;
    TextBlock[] angles=new TextBlock[3],bat=new TextBlock[3];
    TextBlock currentAction,countLabel,calLabel,testInfo,diag;
    Border actionPill;
    BatteryView[] meters=new BatteryView[3];
    TextBlock readRate,unitName;
    Ellipse rateLight;
    Border[] modeTiles=new Border[3];
    T Find<T>(string key) where T:class{return win.FindName(key) as T;}
    static SolidColorBrush B(string s){return Ink.Get(s);}
    static StackPanel Stack(params UIElement[] items){var s=new StackPanel();foreach(var i in items)s.Children.Add(i);return s;}
    static StackPanel Row(params UIElement[] items){var s=Stack(items);s.Orientation=Orientation.Horizontal;return s;}
    static T Margin<T>(T element,double l=0,double t=0,double r=0,double b=0) where T:FrameworkElement{
        element.Margin=new Thickness(l,t,r,b);return element;
    }
    static TextBlock Tx(string s,double size=14,string color=ink,bool bold=false){
        return new TextBlock{Text=s,FontSize=size,Foreground=B(color),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
            TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};
    }
    static TextBlock Number(string s,double size=22,string color=ink){
        var e=Tx(s,size,color,true);e.FontFamily=new FontFamily("Segoe UI, Microsoft YaHei UI");return e;
    }
    static Grid Pair(FrameworkElement l,FrameworkElement r,double ratio=1,double gap=15){
        var grid=new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(ratio,GridUnitType.Star)});
        grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(gap)});
        grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        Grid.SetColumn(r,2);grid.Children.Add(l);grid.Children.Add(r);return grid;
    }
    static DockPanel Ends(FrameworkElement l,FrameworkElement r){
        var d=new DockPanel();DockPanel.SetDock(r,Dock.Right);
        r.VerticalAlignment=VerticalAlignment.Center;
        d.Children.Add(r);d.Children.Add(l);return d;
    }
    static Border Card(UIElement c,double pad=19,string color="White",int round=20){
        return new Border{Background=B(color),BorderThickness=new Thickness(1),BorderBrush=B(color=="White"?"#1016213D":color),
            CornerRadius=new CornerRadius(round),Padding=new Thickness(pad),Child=c};
    }
    static Border Tag(TextBlock label,string bg=light){
        var v=Card(label,0,bg,16);v.Padding=new Thickness(10,5,10,5);return v;
    }
    static Border Line(double v=14){
        return Margin(new Border{Height=1,Background=B("#E9EBF0")},0,v,0,v);
    }
    Button Btn(string s,Action click,bool strong=false){
        var b=new Button{Content=s};
        if(strong)b.Style=(Style)win.FindResource("Primary");
        b.Click+=delegate{click();};return b;
    }
    static Path Glyph(string data,string color,int size=18){
        return new Path{Data=Geometry.Parse(data),Stretch=Stretch.Uniform,Width=size,Height=size,
          Stroke=B(color),StrokeThickness=1.65,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round};
    }
    void Page(int n){
        if(cal!=null)return;
        if(current==3 && n!=3)EndPractice();
        current=n;ClearEyeUI();Nav();
        Find<TextBlock>("Title").Text=titles[n];
        Find<TextBlock>("Subtitle").Text=captions[n];
        Find<TextBlock>("Subtitle").Visibility=n==0?Visibility.Collapsed:Visibility.Visible;
        Find<Button>("TryNow").Content=o.Source==0?"前往练习":"精度测试";
        Find<Button>("TryNow").Visibility=n==0?Visibility.Visible:Visibility.Collapsed;
        Find<ScrollViewer>("Viewport").ScrollToTop();
        page.Children.Clear();scope=null;calButton=tryButton=zeroButton=null;
        switch(n){case 0:Home();break;case 1:Movement();break;case 2:Gestures();break;case 3:PracticePage();break;case 4:Devices();break;case 5:EyeLab();break;}
        AdjustHeight(win.ActualHeight>0?win.ActualHeight:win.Height);
        Refresh();
    }
    void AdjustHeight(double h){
        if(scope==null)return;
        if(current==0)scope.Height=Math.Max(219,Math.Min(310,h-541));
        else if(current==3)scope.Height=Math.Max(270,Math.Min(428,h-415));
    }
    void Changed(){
        if(IsBusy)Pause("设置已更改，按 F8 重新开启");
        dirty=true;saveAt=Sensor.Now+450;
        if(practice!=null && practice.Active)EndPractice();
    }
    CheckBox Switch(string s,bool value,Action<bool> update){
        var c=new CheckBox{Content=s,IsChecked=value,VerticalAlignment=VerticalAlignment.Center};
        c.Click+=delegate{Changed();update(c.IsChecked==true);};return c;
    }
    ComboBox Select(string[] labels,int selected,Action<int> update,int width=0){
        var c=new ComboBox{ItemsSource=labels,SelectedIndex=selected};
        if(width>0)c.Width=width;
        c.SelectionChanged+=delegate{if(c.SelectedIndex>=0){Changed();update(c.SelectedIndex);}};return c;
    }
    FrameworkElement Scale(string label,int min,int max,int value,int step,Action<int> apply,string unit="%",double factor=1){
        Func<double,string> fmt=d=>(d*factor).ToString(factor==1?"0":"0.00")+unit;
        var read=Number(fmt(value),14,primary);
        var sl=new Slider{Minimum=min,Maximum=max,Value=value,TickFrequency=step,IsSnapToTickEnabled=true,SmallChange=step,LargeChange=step*3};
        System.Windows.Automation.AutomationProperties.SetName(sl,label);
        sl.ValueChanged+=delegate{Changed();apply((int)Math.Round(sl.Value));read.Text=fmt(sl.Value);};
        return Stack(Ends(Tx(label,13),read),Margin(sl,0,4,0,0));
    }
    static TextBlock Centered(TextBlock t){t.HorizontalAlignment=HorizontalAlignment.Center;return t;}
    void Home(){
        page.Children.Add(Margin(SourceBar(),0,0,0,15));
        if(o.Source!=0){EyeHome();if(o.Source==1)return;}
        scope=new Scope{Height=256};
        readRate=Number("—",13,"#EEFAFF");
        rateLight=new Ellipse{Width=7,Height=7,Fill=B("#8394AA"),VerticalAlignment=VerticalAlignment.Center};
        var badge=Card(Row(Margin(rateLight,0,0,7),readRate),0,"#18E0F2FF",14);
        badge.Padding=new Thickness(11,4,11,4);
        var top=Margin(Ends(Tx("实时姿态",16,"#F3F8FF",true),badge),19,13,17);
        top.VerticalAlignment=VerticalAlignment.Top;
        var scene=new Grid{Children={scope,top}};
        var stats=new UniformGrid{Columns=3};
        string[] xyz={"偏航","俯仰","侧倾"};
        string[] xyzNames={"左右转头","抬头和低头","向左或向右歪头"};
        string[] xyzIcons={gestures[0],gestures[1],"M3,13 A9,9 0 1 1 8,21 M3,13 L2,7 M3,13 L9,10"};
        for(int i=0;i<3;i++){
            angles[i]=Centered(Number("—",24));
            var symbol=Glyph(xyzIcons[i],new[]{primary,"#00A18F","#8962EB"}[i],14);
            var name=Row(Margin(symbol,0,0,6),Tx(xyz[i],12,muted));
            name.HorizontalAlignment=HorizontalAlignment.Center;
            var part=Stack(name,Margin(angles[i],0,1));part.ToolTip=xyzNames[i];
            stats.Children.Add(new Border{Child=part,BorderBrush=B("#E5E9EF"),BorderThickness=new Thickness(i==0?0:1,0,0,0)});
        }
        var left=Card(Stack(scene,Margin(stats,0,15,0,12)),6,"White",23);
        unitName=Number("AirPods",18);unitName.TextWrapping=TextWrapping.NoWrap;unitName.TextTrimming=TextTrimming.CharacterEllipsis;
        currentAction=Tx("",12,primary,true);actionPill=Tag(currentAction);
        var battery=new UniformGrid{Columns=3};
        string[] ears={"左耳","右耳","充电盒"};
        for(int i=0;i<3;i++){
            meters[i]=new BatteryView(i);
            bat[i]=Centered(Number("—",17));
            var part=Stack(meters[i],Margin(Centered(Tx(ears[i],12,muted)),0,5),Margin(bat[i],0,1));
            battery.Children.Add(part);
        }
        var calibrated=Tx(o.Calibrated?"已校准":"默认范围",13,o.Calibrated?teal:muted,true);
        var mode=Tx(modes[o.Mode],13,ink,true);
        calButton=Btn(o.Calibrated?"重新校准":"五点校准",StartCal);
        zeroButton=Btn("设为正视",Zero);
        calButton.Background=B(light);calButton.Foreground=B("#0467D0");
        zeroButton.Padding=calButton.Padding=new Thickness(5,0,5,0);
        var level=Ends(Row(Margin(Glyph(mouse,muted,15),0,0,8),Tx("光标模式",13)),mode);
        var calib=Ends(Row(Margin(Glyph(cross,muted,15),0,0,8),Tx("活动范围",13)),calibrated);
        var panel=new DockPanel();
        var tools=Margin(Pair(zeroButton,calButton,1,10),0,15,0,0);DockPanel.SetDock(tools,Dock.Bottom);panel.Children.Add(tools);
        var values=Stack(Ends(unitName,actionPill),Margin(battery,0,17),Line(17),level,Margin(calib,0,13));
        values.VerticalAlignment=VerticalAlignment.Center;panel.Children.Add(values);
        var right=Card(panel,20);
        page.Children.Add(Pair(left,right,1.5,18));
        if(o.Source==2)return;
        var cells=new UniformGrid{Columns=2};
        string[] actions={"左右转头","抬头或低头","左倾回正","右倾回正","连续左倾两次","左倾保持","右倾保持","F8"};
        string[] mapped={"左右移动","上下移动",names[(int)o.Left],names[(int)o.Right],names[(int)o.Twice],names[(int)o.LongLeft],names[(int)o.LongRight],"暂停或恢复"};
        for(int i=0;i<8;i++){
            bool off=!o.Gestures && i>=2 && i<7;
            var icon=Glyph(gestures[i],off?"#A6B1C2":primary,17);
            var label=Row(Margin(icon,1,0,12),Tx(actions[i],14,ink));
            var c=Ends(label,Tx(off?"已停用":mapped[i],14,muted));
            var cell=new Border{Child=c,Height=42,BorderThickness=new Thickness(0,0,0,i>=6?0:1),BorderBrush=B("#EBEDF1")};
            cells.Children.Add(Margin(cell,i%2==0?0:21,0,i%2==0?21:0,0));
        }
        var edit=Btn("编辑手势   ›",()=>Page(2));edit.Height=30;edit.FontSize=13;edit.Foreground=B("#006ACF");edit.Background=B("Transparent");edit.Padding=new Thickness(7,0,7,0);
        var quick=Card(Stack(Ends(Tx("手势速览",17,ink,true),edit),Margin(cells,0,5)),21);
        quick.Padding=new Thickness(22,14,22,12);
        page.Children.Add(Margin(quick,0,17));
    }
    void Movement(){
        var row=new UniformGrid{Columns=3};
        string[] hints={"随头部移动，停下即停","按头部朝向定位到屏幕","偏离越多越快，回正即停"};
        for(int i=0;i<3;i++){
            int id=i;
            var tick=Glyph("M2,7 L6,11 L14,2","White",11);tick.StrokeThickness=2;
            var ring=new Border{Width=19,Height=19,Child=tick,CornerRadius=new CornerRadius(10),BorderThickness=new Thickness(1)};
            selectedDots[i]=ring;
            var card=Card(Stack(Ends(Tx(modes[i],15,ink,true),ring),new ModeDiagram(i),Margin(Tx(hints[i],13,muted),0,3)),15);
            System.Windows.Automation.AutomationProperties.SetName(card,modes[i]);
            card.Cursor=Cursors.Hand;card.Focusable=true;
            Action tap=delegate{Changed();o.Mode=id;HighlightModes();Refresh();};
            card.MouseLeftButtonUp+=delegate{tap();};
            card.KeyDown+=(s,e)=>{if(e.Key==Key.Space||e.Key==Key.Enter) tap();};
            modeTiles[i]=card;row.Children.Add(Margin(card,i==0?0:6,0,i==2?0:6));
        }
        HighlightModes();page.Children.Add(row);
        var a=Stack(Heading("移动手感",mouse),Margin(Scale("水平灵敏度",20,240,o.SpeedX,5,v=>o.SpeedX=v),0,19),
            Margin(Scale("垂直灵敏度",20,240,o.SpeedY,5,v=>o.SpeedY=v),0,13),
            Margin(Scale("动态加速",0,100,o.Accel,5,v=>o.Accel=v),0,13),
            Margin(Scale("滚动速度",20,250,o.Wheel,5,v=>o.Wheel=v),0,13),
            Margin(Tx("动态加速用于相对移动和速度模式。",12,muted),0,11));
        var b=Stack(Heading("稳定与方向",slider,"#6264E6"),
            Margin(Scale("平滑强度",0,100,o.Smooth,1,v=>o.Smooth=v),0,19),
            Margin(Scale("抖动过滤",0,60,o.Dead,1,v=>o.Dead=v,"°",.01),0,13),
            Margin(Tx("平滑越强，指针越稳。过滤角度过大时，细微动作会被忽略。",12,muted),0,7),
            Line(15),Switch("反转左右移动",o.ReverseX,v=>o.ReverseX=v),
            Margin(Switch("反转上下移动",o.ReverseY,v=>o.ReverseY=v),0,15),
            Margin(Switch("反转左右侧倾",o.ReverseRoll,v=>o.ReverseRoll=v),0,15));
        page.Children.Add(Margin(Pair(Card(a),Card(b)),0,15));
        page.Children.Add(Margin(Card(Ends(Stack(Tx("屏幕与头部活动范围",14,ink,true),Margin(Tx(o.Calibrated?RangeLabel():"五点校准可以让舒适的转头范围覆盖整个屏幕。",12,muted),0,4)),Btn("校准与练习",()=>Page(3))),16),0,15));
    }
    void HighlightModes(){
        for(int j=0;j<3;j++){
            bool selected=o.Mode==j;
            selectedDots[j].Child.Visibility=selected?Visibility.Visible:Visibility.Hidden;
            selectedDots[j].BorderBrush=B(selected?primary:"#C9CED7");
            selectedDots[j].Background=B(selected?primary:"#F9FAFC");
            modeTiles[j].Background=B(selected?"#EEF6FF":"White");
            modeTiles[j].BorderBrush=B(selected?primary:"#15182744");
            modeTiles[j].BorderThickness=new Thickness(selected?1.7:1);modeTiles[j].Padding=new Thickness(selected?14.3:15);
        }
    }
    FrameworkElement Map(string title,Binding value,Action<Binding> assign,bool hold=false){
        int[] keys=hold?new[]{0,1,2,3,4,5,6,7}:new[]{0,1,2,3,4,7};
        int idx=Array.IndexOf(new[]{"左倾后回正","右倾后回正","连续左倾两次","左倾保持","右倾保持","快速点头","光标停留"},title);
        var dropdown=Select(keys.Select(i=>names[i]).ToArray(),Array.IndexOf(keys,(int)value),n=>assign((Binding)keys[n]),142);
        System.Windows.Automation.AutomationProperties.SetName(dropdown,title);
        return Margin(Ends(WithIcon(Tx(title,14),idx>=5?(idx==5?gestures[1]:cross):gestures[idx+2],muted),dropdown),0,11);
    }
    void Gestures(){
        var a=Stack(Ends(Heading("侧倾手势",hand,"#FF8D20"),Switch("仅移动",!o.Gestures,v=>{o.Gestures=!v;Note(v?"仅移动，停用手势。仍可使用键盘辅助点击。":"已启用手势映射");})),
            Map("左倾后回正",o.Left,v=>o.Left=v),
            Map("右倾后回正",o.Right,v=>o.Right=v),
            Map("连续左倾两次",o.Twice,v=>o.Twice=v),
            Map("左倾保持",o.LongLeft,v=>o.LongLeft=v,true),
            Map("右倾保持",o.LongRight,v=>o.LongRight=v,true),
            Line(15),Heading("可选动作",pointer,"#8073E5"),
            Map("快速点头",o.Nod,v=>o.Nod=v),Map("光标停留",o.Dwell,v=>o.Dwell=v),
            Margin(Tx("拖动时转头或抬头移动，回正后放开。滚轮模式下抬头上滚、低头下滚。",12,muted),0,14));
        var b=Stack(Heading("识别阈值",slider),
            Margin(Scale("侧倾角度",5,22,o.Threshold,1,v=>o.Threshold=v,"°"),0,16),
            Margin(Scale("保持时间",300,1200,o.Hold,10,v=>o.Hold=v," 秒",.001),0,11),
            Margin(Scale("双击间隔",220,720,o.Pair,10,v=>o.Pair=v," 秒",.001),0,11),
            Margin(Scale("点头幅度",6,20,o.NodAngle,1,v=>o.NodAngle=v,"°"),0,11),
            Margin(Scale("停留时间",450,2400,o.DwellTime,50,v=>o.DwellTime=v," 秒",.001),0,11),
            Line(13),Switch("键盘辅助点击",o.Keys,v=>o.Keys=v),
            Margin(Tx("开启头控后，F9 左键、F10 右键、F11 开始或结束拖动。",12,muted),0,9));
        page.Children.Add(Pair(Card(a,16),Card(b,16)));
        var lockAngle=Scale("提前锁定角度",6,32,o.LockAngle,1,v=>o.LockAngle=v,"°",.1);
        Action<bool> showLock=on=>{lockAngle.IsEnabled=on;lockAngle.Opacity=on?1:.42;};
        showLock(o.AimLock);
        var aim=Switch("点击防偏移",o.AimLock,v=>{o.AimLock=v;showLock(v);});
        var help=Stack(WithIcon(aim,lockIcon,teal),Margin(Tx("值越小越早锁定。快速侧倾时自动提前。",12,muted),0,5));
        page.Children.Add(Margin(Card(Ends(Pair(help,lockAngle,1.1,24),Margin(Btn("试试手势",()=>Page(3)),23)),17),0,13));
    }
    string RangeLabel(){
        return String.Format("左 {0:0.0}°     右 {1:0.0}°     上 {2:0.0}°     下 {3:0.0}°",o.West,o.East,o.North,o.South);
    }
    void PracticePage(){
        page.Children.Add(Margin(Card(Ends(Tx("三种模式使用同一组目标，测试不会操作桌面。",13,muted),Btn("全屏精度测试",StartTrial)),14),0,0,0,12));
        calLabel=Tx(RangeLabel(),13,muted);
        calButton=Btn("五点校准",StartCal,true);zeroButton=Btn("设为正视",Zero);
        page.Children.Add(Card(Ends(Stack(Heading(o.Calibrated?"已校准活动范围":"默认活动范围",cross,"#10B58C"),
            Margin(calLabel,0,7)),Row(Margin(zeroButton,0,0,9),calButton)),17));
        scope=new Scope{Height=329,Practice=true};
        currentAction=Tx("等待练习",15,primary,true);countLabel=Tx("0 次操作",13,muted);
        tryButton=Btn("开始练习",BeginPractice,true);
        var demoButton=Btn("播放演示",Demo);
        testInfo=Tx("进入练习后，头部动作只会控制左侧的虚拟光标。点击任意圆点试试。",13,muted);
        var rt=Card(Stack(Heading("练习反馈",wave),Line(15),currentAction,Margin(countLabel,0,7),Margin(testInfo,0,14),
            Margin(tryButton,0,20),Margin(demoButton,0,10)),20);
        page.Children.Add(Margin(Pair(scope,rt,1.85),0,15));
        var steps=new UniformGrid{Columns=3};
        steps.Children.Add(Margin(Tip(cross,primary,"跟随目标","每个位置停稳约 0.8 秒"),0,0,17));
        steps.Children.Add(Margin(Tip(lockIcon,"#16B673","侧倾锁定","绿环出现时保持瞄准"),12,0,15));
        steps.Children.Add(Margin(Tip(gestures[7],"#7068DB","切换到桌面","结束练习后按 F8 开启"),12,0,0));
        page.Children.Add(Margin(Card(steps,20),0,16));
    }
    void Devices(){
        var rate=Select(new[]{"50 Hz","60 Hz","100 Hz"},o.Rate==50?0:o.Rate==60?1:2,v=>{o.Rate=new[]{50,60,100}[v];Configure();},116);
        var udp=Select(new[]{"关闭","OpenTrack  ·  4242","JSON  ·  4243","双路输出"},o.Output,v=>{o.Output=v;Configure();});
        var alias=new TextBox{Text=o.Device,Height=35,Padding=new Thickness(7,5,7,5),Background=B("Transparent"),BorderThickness=new Thickness(0),VerticalContentAlignment=VerticalAlignment.Center,MaxLength=120};
        var apply=Btn("保存",delegate{Changed();o.Device=alias.Text.Trim();Note("已保存设备名，下次打开时生效");});apply.Height=35;
        var a=Stack(Heading("耳机与采样",wave),Margin(Ends(Tx("目标采样率",13),rate),0,17),Margin(Switch("补偿偏航漂移",o.Drift,v=>{o.Drift=v;Configure();}),0,16),Line(),
            Tx("本机 UDP 输出",13,ink,true),Margin(udp,0,9),Margin(Tx("可选，仅发往本机 127.0.0.1。头控不依赖该输出。",12,muted),0,8),Line(),
            Tx("蓝牙名称",13,ink,true),Margin(Ends(Card(alias,0,"#F0F2F6",10),Margin(apply,9)),0,9),Margin(Tx("留空自动选择 AirPods 或 Beats。耳机改过名时可填写全名，保存后重新打开。",12,muted),0,8));
        diag=Tx("",13,muted);
        connection=new Pipeline();
        var b=Stack(Heading("安全与接管",shield,"#11B17B"),
            Margin(Switch("移动实体鼠标时暂停头控",o.Takeover,v=>o.Takeover=v),0,20),
            Margin(Switch("大幅转头时暂停头控",o.Protect,v=>o.Protect=v),0,17),
            Margin(Tx("每次启动只采样。信号中断超过 0.3 秒、锁屏或退出时，自动暂停并释放拖动。",12,muted),0,15),Line(18),
            Tx("连接详情",15,ink,true),Margin(connection,0,8),Margin(diag,0,10),
            Margin(Tx("连接失败时，先停止原版 PodMotion 的采样。戴好耳机，保持正视，等待自动重试。",12,muted),0,13));
        page.Children.Add(Pair(Card(a),Card(b)));
        page.Children.Add(Margin(Card(Ends(Row(Margin(new Image{Width=42,Height=42,Source=win.Icon},0,0,13),Stack(Tx("HeadPilot  2.1",15,ink,true),
            Margin(Tx("采样核心来自 PodMotion 0.3.3  ·  MIT 许可",12,muted),0,4))),Btn("恢复默认设置",Reset)),16),0,14));
    }
}
}
