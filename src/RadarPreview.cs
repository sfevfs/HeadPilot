using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
namespace HeadPilot {
static class RadarPreview {
    public static int Run(){
        var app=new Application();
        var scope=new Scope{Height=380,Margin=new Thickness(12,0,12,12)};
        var title=new TextBlock{Foreground=Ink.Get("#ECF8FF"),FontSize=17,Margin=new Thickness(18,14,10,12)};
        var host=new StackPanel{Children={title,scope}};
        var win=new Window{Title="HeadPilot | 雷达动画预览（模拟信号）",Width=760,Height=490,
            MinWidth=520,MinHeight=480,Background=Ink.Get("#0E162A"),Content=host,
            WindowStartupLocation=WindowStartupLocation.CenterScreen};
        var clock=Stopwatch.StartNew();
        var demo=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(33)};
        demo.Tick+=delegate{
            if(win.WindowState==WindowState.Minimized)return;
            double t=clock.Elapsed.TotalSeconds%11.0;
            bool live=t>=2.2,locked=t>=7.5 && t<8.8;
            title.Text=!live?"等待信号  ·  模拟演示":locked?"瞄准锁定  ·  模拟演示":"实时姿态  ·  模拟演示";
            scope.Update(new Pose(10*Math.Sin(t*1.53),7*Math.Sin(t*1.15),14*Math.Cos(t*1.45)),live,locked);
        };
        win.Loaded+=delegate{title.Text="等待信号  ·  模拟演示";demo.Start();};
        win.Closed+=delegate{demo.Stop();};
        app.Run(win);return 0;
    }
}
}