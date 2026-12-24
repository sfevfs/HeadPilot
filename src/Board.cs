using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows.Controls;
using RectI=System.Drawing.Rectangle;
namespace HeadPilot {
sealed class Trial:ITarget {
    public int X,Y,Total,Hits,Clicks;
    public long Begin,Last;
    public readonly RectI Area;
    public double Radius;
    public Point Goal;
    public bool Complete {get{return Total>=12;}}
    public string LastResult="";
    double sum,jitter;
    readonly double[] regionSum=new double[3];
    readonly int[] regionCount=new int[3];
    readonly Queue<Point> trace=new Queue<Point>();
    public Trial(RectI area,long now){
        Area=area;X=area.Width/2;Y=area.Height/2;Begin=now;Last=now;Next();
    }
    void Next(){
        double[] x={.47,.943,.034,.60,.953,.07,.53,.962,.056,.35,.56,.48};
        double[] y={.44,.072,.929,.956,.461,.073,.54,.939,.52,.40,.648,.05};
        if(!Complete){Goal=new Point(x[Total]*Area.Width,y[Total]*Area.Height);
            Radius=new double[]{64,40,24}[Total%3];}
        trace.Clear();
    }
    public bool Move(int x,int y){
        X=x;Y=y;return true;
    }
    public void Record(){
        trace.Enqueue(new Point(X,Y));if(trace.Count>9)trace.Dequeue();
    }
    public bool Send(InputEvent e){
        if(e==InputEvent.Left||e==InputEvent.Double||e==InputEvent.Right)Clicks++;
        return true;
    }
    public void Score(long now){
        if(Complete||now-Last<480)return;
        double error=(new Point(X,Y)-Goal).Length;
        if(error<=Radius)Hits++;
        int z=Personal.Zone(Goal.X/Area.Width,Goal.Y/Area.Height);
        regionSum[z]+=error;regionCount[z]++;
        sum+=error;
        if(trace.Count>1){
            double a=trace.Average(v=>v.X),b=trace.Average(v=>v.Y);
            jitter+=Math.Sqrt(trace.Average(v=>(v.X-a)*(v.X-a)+(v.Y-b)*(v.Y-b)));
        }
        LastResult=(error<=Radius?"命中":"偏离")+"  "+error.ToString("0")+" px";
        Total++;Last=now;Next();
    }
    string Region(int z){return regionCount[z]==0?"—":(regionSum[z]/regionCount[z]).ToString("0");}
    public string Summary(){return String.Format("{0}/12 命中  ·  平均 {1:0} px  ·  抖动 {2:0.0} px  ·  中央/边缘/四角 {3}/{4}/{5} px",Hits,sum/12,jitter/12,Region(0),Region(1),Region(2));}
}
sealed class FullView : Window {
    [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr handle,IntPtr z,int x,int y,int w,int h,uint flags);
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")]static extern int GetStyle(IntPtr handle,int index);
    [DllImport("user32.dll",EntryPoint="SetWindowLongW")]static extern int SetStyle(IntPtr handle,int index,int value);
    [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr handle);
    [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
    IntPtr beforeZoom;
    public bool ZoomTargetValid{get{return beforeZoom!=IntPtr.Zero&&beforeZoom==GetForegroundWindow();}}
    readonly bool overlay;
    public RectI Area;
    public readonly PanelArt Art;
    public FullView(RectI r,bool hud){
        Area=r;overlay=hud;
        Title=hud?"HeadPilot 2.1  ·  注视反馈":"HeadPilot 2.1  ·  训练与测评";
        WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
        Background=hud?Brushes.Transparent:Ink.Get("#EDF4FF");
        AllowsTransparency=hud;ShowActivated=!hud;ShowInTaskbar=false;Topmost=true;Focusable=!hud;
        Width=400;Height=300;Left=r.Left;Top=r.Top;
        Art=new PanelArt(r,hud);Content=Art;
        SourceInitialized+=delegate{
            IntPtr handle=new WindowInteropHelper(this).Handle;
            if(hud)SetStyle(handle,-20,GetStyle(handle,-20)|0x08000000|0x20|0x80);
            SetWindowPos(handle,new IntPtr(-1),r.Left,r.Top,r.Width,r.Height,hud?16u:0u);
        };
        Loaded+=delegate{SetWindowPos(new WindowInteropHelper(this).Handle,new IntPtr(-1),r.Left,r.Top,r.Width,r.Height,hud?16u:0u);};
    }
    public bool Zoom(Point center,int factor){
        if(!overlay)return false;
        beforeZoom=GetForegroundWindow();
        if(beforeZoom==IntPtr.Zero)return false;
        var box=new RectI((int)Math.Round(center.X-Area.Width/(2.0*factor)),(int)Math.Round(center.Y-Area.Height/(2.0*factor)),Area.Width/factor,Area.Height/factor);
        RectI crop=RectI.Intersect(box,Area);
        if(crop.Width<=0||crop.Height<=0)return false;
        try{
            using(var bmp=new System.Drawing.Bitmap(box.Width,box.Height)){
                using(var g=System.Drawing.Graphics.FromImage(bmp)){
                    g.Clear(System.Drawing.Color.FromArgb(24,30,43));
                    g.CopyFromScreen(crop.Left,crop.Top,crop.Left-box.Left,crop.Top-box.Top,crop.Size);
                }
                IntPtr handle=bmp.GetHbitmap();
                try{Art.Photo=Imaging.CreateBitmapSourceFromHBitmap(handle,IntPtr.Zero,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());Art.Photo.Freeze();}
                finally{DeleteObject(handle);}
            }
            Art.InvalidateVisual();return true;
        }catch{return false;}
    }
    public void Unzoom(){Art.Photo=null;Art.InvalidateVisual();}
}
sealed class PanelArt:Art {
    public readonly RectI Area;
    readonly bool hud;
    public BitmapSource Photo;
    public Point Spot;
    public double Fraction;
    public string Title,Hint,Footer;
    public Trial Task;
    public bool DrawCursor;
    public PanelArt(RectI r,bool overlay){Area=r;hud=overlay;}
    protected override void OnRender(DrawingContext g){
        double w=ActualWidth,h=ActualHeight;
        if(w<20||h<20)return;
        var c=new Point(w*.5,h*.5);
        if(!hud){
            g.DrawRectangle(Fade(.88,"#F7FBFF","#ECF5FF","#F2F1FE"),null,new Rect(0,0,w,h));
            double top=Task==null&&Spot.Y<.24?h-85:30;
            if(Task!=null)top=Task.Goal.Y<Area.Height*.30?h-95:28;
            Label(g,Title??"",c.X,top,"#112646",18);
            Label(g,Hint??"",c.X,top+33,"#435875",14);
            Label(g,Footer??"Esc 或 F8 退出",c.X,top>h*.5?22:h-25,"#60708B",13);
            if(Task==null){
                var aim=new Point(w*Spot.X,h*Spot.Y);
                g.DrawEllipse(B("#140877F7"),null,aim,36,36);
                g.DrawEllipse(B("White"),P("#89BAFF",1.6),aim,22,22);
                Arc(g,aim,23,Fraction,"#0878F7",4);
                g.DrawEllipse(B("#0878F7"),null,aim,8,8);
                g.DrawEllipse(B("White"),null,aim,2,2);
                return;
            }
            var tgt=new Point(Task.Goal.X*w/Area.Width,Task.Goal.Y*h/Area.Height);
            double radius=Task.Radius*w/Area.Width;
            g.DrawEllipse(B("#D6E7FF"),P("#3D95FF",1.5),tgt,radius,radius);
            g.DrawEllipse(B("#1479F9"),null,tgt,4,4);
        }else if(Photo!=null){
            g.DrawImage(Photo,new Rect(0,0,w,h));
            g.DrawRoundedRectangle(B("#E31D2E4B"),null,new Rect(c.X-165,14,330,36),18,18);
            Label(g,"再次停留确认选点   ·   F8 取消",c.X,32,"White",14);
        }
        if(!DrawCursor)return;
        var pos=new Point(Spot.X*w,Spot.Y*h);
        if(!hud || Photo!=null)g.DrawEllipse(B("#176FE1"),P("White",2),pos,6,6);
        g.DrawEllipse(null,P("#ABFFFFFF",4),pos,16,16);
        g.DrawEllipse(null,P("#AD0878F7",1.6),pos,16,16);
        Arc(g,pos,16,Fraction,"#13C586",4);
    }
}
}
