using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Shell;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Automation;
namespace HeadPilot {
partial class Desktop {
    bool compact,folded;
    static readonly string[] navColor={"#147BFA","#5C63ED","#FF9425","#0DB77F","#747D8B","#088CA6"};
    static readonly Geometry play=Geometry.Parse("M1,1 Q1,-.2 2,.4 L11,6 Q12,7 11,8 L2,13.6 Q1,14.2 1,13 Z");
    static readonly Geometry pause=Geometry.Parse("M0,1 Q0,0 1,0 H3 Q4,0 4,1 V12 Q4,13 3,13 H1 Q0,13 0,12 Z M7,1 Q7,0 8,0 H10 Q11,0 11,1 V12 Q11,13 10,13 H8 Q7,13 7,12 Z");
    const string eyeIcon="M1,12 Q12,-5 23,12 Q12,29 1,12 Z M8,12 A4,4 0 1 0 16,12 A4,4 0 1 0 8,12";
    const string fuseIcon="M2,12 A7,7 0 1 0 16,12 A7,7 0 1 0 2,12 M8,12 A7,7 0 1 0 22,12 A7,7 0 1 0 8,12";
    const string cross="M12,1 V5 M12,19 V23 M1,12 H5 M19,12 H23 M12,3 A9,9 0 1 0 12.01,3 Z M12,9 A3,3 0 1 0 12.01,9 Z";
    const string wave="M1,11 V13 M5,7 V17 M9,2 V22 M13,6 V18 M17,4 V20 M21,9 V15";
    const string hand="M7,13 V6 A1.7,1.7 0 0 1 10.4,6 L10.4,11 M10.4,6 V3 A1.7,1.7 0 0 1 13.8,3 V11 M13.8,6 A1.7,1.7 0 0 1 17.2,6 V12 M17.2,8 A1.7,1.7 0 0 1 20.6,8 V15 C20.6,25 10,25 7,21 L1.5,14 Q1,10 5,13 L7,15 V11";
    const string mouse="M4,10 C4,0 20,0 20,10 V14 C20,25 4,25 4,14 Z M12,7 V11";
    const string lockIcon="M6,10 V7 A6,6 0 0 1 18,7 V10 M5,10 H19 Q21,10 21,12 V20 Q21,22 19,22 H5 Q3,22 3,20 V12 Q3,10 5,10 Z M12,14 V17";
    const string shield="M12,1 L21,5 V11 Q21,18 12,23 Q3,18 3,11 V5 Z M8,12 L11,15 L16,9";
    const string slider="M3,6 H7 M12,6 H21 M3,12 H13 M18,12 H21 M3,18 H5 M10,18 H21 M7,4 H12 V8 H7 Z M13,10 H18 V14 H13 Z M5,16 H10 V20 H5 Z";
    const string pointer="M3,3 L21,10 L14,13 L19,19 L16,22 L10,15 L7,21 Z";
    const string ear="M5,13 A5,5 0 1 1 10,8 V19 Q10,22 7,22 H5 Z M19,13 A5,5 0 1 0 14,8 V19 Q14,22 17,22 H19 Z";
    static readonly string[] icons={
        "M5,3 H8 Q10,3 10,5 V8 Q10,10 8,10 H5 Q3,10 3,8 V5 Q3,3 5,3 Z M16,3 H19 Q21,3 21,5 V8 Q21,10 19,10 H16 Q14,10 14,8 V5 Q14,3 16,3 Z M5,14 H8 Q10,14 10,16 V19 Q10,21 8,21 H5 Q3,21 3,19 V16 Q3,14 5,14 Z M16,14 H19 Q21,14 21,16 V19 Q21,21 19,21 H16 Q14,21 14,19 V16 Q14,14 16,14 Z",
        pointer,hand,cross,slider,eyeIcon};
    static readonly string[] gestures={
        "M1,12 H23 M7,6 L1,12 L7,18 M17,6 L23,12 L17,18",
        "M12,1 V23 M6,7 L12,1 L18,7 M6,17 L12,23 L18,17",
        "M4,11 Q4,4 11,4 H17 Q22,4 22,10 M4,11 L10,6 M4,11 L1,5 M7,16 L17,21",
        "M20,11 Q20,4 13,4 H7 Q2,4 2,10 M20,11 L14,6 M20,11 L23,5 M17,16 L7,21",
        "M13,4 L5,12 L13,20 M22,4 L14,12 L22,20",hand,mouse,
        "M4,5 H20 Q23,5 23,8 V17 Q23,20 20,20 H4 Q1,20 1,17 V8 Q1,5 4,5 Z M5,10 h1 M9,10 h1 M13,10 h1 M17,10 h1 M7,15 H17"};
    static Border Emblem(string path,string color,int height=26) {
        var brush=new LinearGradientBrush(B(color).Color,B(color).Color,90);
        var c=B(color).Color;
        brush.GradientStops[0].Color=Color.FromRgb((byte)(c.R+(255-c.R)*.22),(byte)(c.G+(255-c.G)*.22),(byte)(c.B+(255-c.B)*.22));
        var icon=Glyph(path,"White",height-10);icon.StrokeThickness=1.55;
        return new Border{Child=icon,Width=height,Height=height,Background=brush,
            CornerRadius=new CornerRadius(height*.27),BorderThickness=new Thickness(.6),BorderBrush=B("#11213D6F")};
    }
    static FrameworkElement Heading(string text,string icon,string color=primary){
        return Row(Margin(Emblem(icon,color),0,0,10),Tx(text,16,ink,true));
    }
    void Chrome(){
        Find<Grid>("Aurora").Children.Add(new Aurora());
        var quick=Find<Button>("TryNow");
        quick.Click+=delegate{if(o.Source==0)Page(3);else StartTrial();};
        Find<Button>("CloseWin").Click+=delegate{win.Close();};
        Find<Button>("MinWin").Click+=delegate{win.WindowState=WindowState.Minimized;};
        Find<Button>("MaxWin").Click+=delegate{win.WindowState=win.WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;};
        Find<Button>("Fold").Click+=delegate{Collapse();};
        win.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.B && Keyboard.Modifiers==ModifierKeys.Control){Collapse();e.Handled=true;}};
        if(!rendering)InstallFrame();
    }
    void InstallFrame(){
            WindowChrome.SetWindowChrome(win,new WindowChrome{
                CaptionHeight=54,ResizeBorderThickness=new Thickness(6),GlassFrameThickness=new Thickness(0),
                CornerRadius=new CornerRadius(11),UseAeroCaptionButtons=false});
            foreach(string n in new[]{"Lights","TryNow","Toggle","Fold"})WindowChrome.SetIsHitTestVisibleInChrome(Find<FrameworkElement>(n),true);
            win.SizeChanged+=delegate{Fit(win.ActualWidth);AdjustHeight(win.ActualHeight);Find<Border>("DeviceTile").Visibility=compact||win.ActualHeight<570?Visibility.Collapsed:Visibility.Visible;};
            win.StateChanged+=delegate{
                Find<Grid>("Surface").Margin=new Thickness(win.WindowState==WindowState.Maximized?7:0);
            };
    }
    void Collapse(){
        if(win.ActualWidth>0 && win.ActualWidth<962 && compact){
            if(SystemParameters.WorkArea.Width<980){Note("窗口较窄，导航已收起。将鼠标停在图标上可查看名称。");return;}
            if(win.WindowState==WindowState.Normal)win.Width=Math.Min(1120,SystemParameters.WorkArea.Width-20);
        }
        folded=!compact;Fit(win.ActualWidth>0?win.ActualWidth:win.Width);
    }
    void Fit(double w){
        if(w<100)return;
        bool mini=folded||w<962;
        if(mini==compact)return;
        compact=mini;
        Find<Grid>("Surface").ColumnDefinitions[0].Width=new GridLength(mini?100:229);
        var state=mini?Visibility.Collapsed:Visibility.Visible;
        Find<StackPanel>("BrandName").Visibility=Find<Border>("DeviceTile").Visibility=state;
        Find<StackPanel>("Brand").HorizontalAlignment=mini?HorizontalAlignment.Center:HorizontalAlignment.Left;
        Find<StackPanel>("Brand").Margin=new Thickness(mini?0:10,15,0,28);
        Find<StackPanel>("Lights").Margin=new Thickness(mini?0:3,1,0,0);
        Nav();
    }
    void Nav(){
        var nav=Find<StackPanel>("Nav");nav.Children.Clear();
        for(int i=0;i<titles.Length;i++){
            int j=i;bool sel=i==current;
            var b=Btn("",()=>Page(j));b.Height=42;b.Padding=new Thickness(0);b.ToolTip=titles[i];
            AutomationProperties.SetName(b,titles[i]);
            var glyph=Emblem(icons[i],navColor[i],25);
            if(sel){glyph.Background=B("#2CFFFFFF");glyph.BorderBrush=B("#36FFFFFF");}
            if(compact){b.Content=glyph;b.Width=46;}
            else {
                var row=Row(Margin(glyph,0,0,11),Tx(titles[i],14,sel?"White":"#222935",sel));
                row.Width=161;b.Content=row;
            }
            b.Background=B(sel?primary:"Transparent");
            nav.Children.Add(Margin(b,0,i==4?13:0,0,5));
        }
    }
}
}
