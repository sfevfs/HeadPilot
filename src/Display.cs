using System;
using System.Windows;
using System.Windows.Media;
using System.Globalization;
using System.Collections.Generic;

namespace HeadPilot {
static class Ink {
    static readonly Dictionary<string,SolidColorBrush> colors=new Dictionary<string,SolidColorBrush>();
    public static SolidColorBrush Get(string s){
        SolidColorBrush b;
        if(!colors.TryGetValue(s,out b)){
            b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(s));b.Freeze();colors.Add(s,b);
        }
        return b;
    }
}
abstract class Art:FrameworkElement {
    protected static SolidColorBrush B(string c){return Ink.Get(c);}
    protected static Pen P(string color,double width=1){
        var p=new Pen(B(color),width){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
        p.Freeze();return p;
    }
    protected static Brush Fade(double angle,params string[] c){
        var b=new LinearGradientBrush{StartPoint=new Point(.5-.5*Math.Cos(angle),.5-.5*Math.Sin(angle)),
            EndPoint=new Point(.5+.5*Math.Cos(angle),.5+.5*Math.Sin(angle))};
        Stops(b,c);return b;
    }
    static void Stops(GradientBrush b,string[] c){
        for(int i=0;i<c.Length;i++){
            string[] f=c[i].Split('@');
            b.GradientStops.Add(new GradientStop(B(f[0]).Color,f.Length==1?(double)i/(c.Length-1):double.Parse(f[1],CultureInfo.InvariantCulture)));
        }
        b.Freeze();
    }
    protected static Brush Glow(double x,double y,double rx,double ry,params string[] colors){
        var b=new RadialGradientBrush{GradientOrigin=new Point(x,y),Center=new Point(x,y),RadiusX=rx,RadiusY=ry};
        Stops(b,colors);return b;
    }
    protected static void Line(DrawingContext g,string d,string color,double w=1){
        g.DrawGeometry(null,P(color,w),Geometry.Parse(d));
    }
    protected static void Fill(DrawingContext g,string d,Brush color){
        g.DrawGeometry(color,null,Geometry.Parse(d));
    }
    protected static Point Polar(double r,double a){a*=Math.PI/180;return new Point(r*Math.Sin(a),-r*Math.Cos(a));}
    protected void Label(DrawingContext g,string s,double x,double y,string color,double size=11){
        var ft=new FormattedText(s,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,new Typeface(new FontFamily("Segoe UI, Microsoft YaHei UI"),FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal),size,B(color),VisualTreeHelper.GetDpi(this).PixelsPerDip);
        g.DrawText(ft,new Point(x-ft.Width/2,y-ft.Height/2));
    }
    protected static void Arc(DrawingContext g,Point center,double radius,double fraction,string color,double width){
        if(fraction<=0)return;
        if(fraction>=.9999){g.DrawEllipse(null,P(color,width),center,radius,radius);return;}
        var curve=new StreamGeometry();
        using(var ctx=curve.Open()){
            ctx.BeginFigure(new Point(center.X,center.Y-radius),false,false);
            var tip=Polar(radius,fraction*360);
            ctx.ArcTo(new Point(center.X+tip.X,center.Y+tip.Y),new Size(radius,radius),0,fraction>.5,SweepDirection.Clockwise,true,true);
        }
        curve.Freeze();g.DrawGeometry(null,P(color,width),curve);
    }
    public static readonly Geometry CursorShape=Geometry.Parse("M0,0 Q-1,-2 1,-1 L23,9 Q25,10 23,11 L14,13 L11,23 Q10,25 9,23 Z");
    protected static void Shadow(DrawingContext g,double x,double y,double w,double h,string rgb){
        g.DrawEllipse(Glow(.5,.5,.5,.5,rgb,"#000B356F"),null,new Point(x,y),w,h);
    }
    // Hand-drawn layered vector models. All surfaces and mesh geometry are
    // frozen once and reused at device scale by both monitor and battery views.
    protected static readonly DrawingGroup Ear=EarDrawing();
    protected static readonly DrawingGroup Case=CaseDrawing();
    static DrawingGroup EarDrawing(){
        var fig=new DrawingGroup();
        using(var g=fig.Open()){
            // Soft silicone cushion and stem behind the main ceramic shell.
            const string cushion="M11,-30 C30,-35 57,-29 67,-17 C74,-7 68,17 58,26 C50,34 28,32 12,20 Z";
            Fill(g,cushion,Fade(1.35,"#D0D7E5","#FCFDFF@.21","#EEF2F7@.48","#B0B8C9@.84","#E1E6F4"));
            Fill(g,cushion,Glow(.15,.53,.73,.9,"#E65A647C","#7E637087@.59","#00C7D3DC"));
            Fill(g,"M66,-17 C79,-9 65,31 53,28 C46,25 56,-16 66,-17 Z",Fade(.34,"#858FA1","#ECF2FA","#BAC3D2"));
            Line(g,"M65,-17 C76,-10 64,25 54,28","#CEFFFFFF",1.5);
            Fill(g,"M66,-12 C73,-8 64,20 56,22 C51,19 60,-12 66,-12",Fade(.22,"#747E8C","#353B4A","#151824"));
            Line(g,"M49,29 C34,34 16,27 10,20","#818E9EAA",.8);
            g.PushTransform(new RotateTransform(13,-20,16));
            var stem="M-41,-1 C-43,11 -40,42 -39,100 C-39,116 -10,116 -10,100 L-7,9 Z";
            Fill(g,stem,Fade(0,"#98A3B6","#CBD3DE@.1","#F6FAFF@.22","#FFFFFF@.40","#E8EDF6@.70","#929FB4@.94","#CCD7E3"));
            Fill(g,stem,Fade(1.57,"#3B879BB1","#00B8CFEF@.49","#25214E85"));
            Fill(g,"M-39,95 C-37,105 -13,106 -10,96 V102 C-11,116 -39,115 -39,101 Z",Fade(0,"#35435A","#8799AD@.1","#EAF1F6@.35","#B8C6D3@.53","#566780@.81","#FFFFFF"));
            Line(g,"M-38.7,96 C-36,105 -13,105 -10.3,96","#D4FFFFFF",1.1);
            Line(g,"M-33,44 L-32,91","#CDFFFFFF",1.65);
            Fill(g,"M-14,39 C-13,34 -11,36 -11,40 L-12,67 C-12,74 -15,74 -15,68 Z",Fade(.1,"#98A9BF","#DCE2E9","#F3F5FC"));
            g.Pop();
            const string shell="M-39,19 C-57,-9 -39,-44 -6,-48 C14,-51 34,-41 42,-30 C50,-18 46,-2 38,14 C29,31 19,37 3,38 C-5,39 -14,36 -19,48 L-24,61 L-47,54 C-42,35 -38,26 -39,19 Z";
            var body=Geometry.Parse(shell);
            g.PushOpacityMask(Fade(1.5708,"White","White@.77","#00FFFFFF"));
            g.DrawGeometry(Glow(.38,.22,.66,.62,"#FFFFFF","#FEFFFF@.31","#F4F7FD@.51","#DDE5F0@.69","#A1ADC2@.86","#EBF2FC"),P("#594F6785",.65),body);
            g.PushClip(body);
            g.DrawEllipse(Glow(.5,.5,.5,.5,"#D5FFFFFF","#00F7FAFD"),null,new Point(-25,-19),41,43);
            Fill(g,"M-46,8 C-32,42 26,34 44,-11 L52,39 L-9,67 L-51,39 Z",Fade(1.54,"#004F718F","#3F63738B@.65","#0097B4D3"));
            Fill(g,"M-31,3 C-4,12 -13,26 -31,67 L-54,65 Z",Fade(.23,"#00FFFFFF","#CEFFFFFF","#00FFFFFF"));
            g.DrawEllipse(Glow(.5,.5,.5,.5,"#61C4D3E8","#00D8ECFF"),null,new Point(12,10),33,22);
            Line(g,"M12,-46 C37,-44 44,-33 42,-17 C40,3 24,27 5,32","#85AEBAC6",.8);
            Line(g,"M14,-46 C40,-43 44,-31 43,-17 C41,3 27,28 6,33","#D0FFFFFF",1.25);
            Line(g,"M-42,5 C-51,-19 -24,-47 -3,-45","#FFFFFFFF",1.8);
            Line(g,"M-25,-30 Q-14,-39 6,-37","#F5FFFFFF",4);
            g.Pop();g.Pop();
            g.PushTransform(new RotateTransform(-27,-24,-6));
            var vent=new Rect(-33,-25,19,39);
            g.DrawRoundedRectangle(B("#FCFFFFFF"),null,new Rect(-34,-25.5,21,41),11,11);
            g.DrawRoundedRectangle(Fade(0,"#758191","#171B23","#525A66"),P("#8690A4",.5),vent,10,10);
            var mesh=new RectangleGeometry(new Rect(-31.3,-23.4,15.6,35.5),8,8);
            g.DrawGeometry(Fade(.3,"#1C1F25","#07090F","#303338"),null,mesh);
            g.PushClip(mesh);
            for(int j=0;j<23;j++)for(int i=0;i<11;i++)g.DrawEllipse(B("#8F505867"),null,new Point(-31.2+i*1.6+(j%2)*.8,-23.5+j*1.6),.38,.38);
            g.Pop();g.Pop();
            g.PushTransform(new RotateTransform(32,16,-25));
            g.DrawRoundedRectangle(B("#464C5A"),P("#9199A4",.6),new Rect(13,-32,5.1,14),2.5,2.5);
            g.DrawRoundedRectangle(B("#131721"),null,new Rect(13.9,-31.7,3.3,13),1.8,1.8);
            g.Pop();
            g.DrawEllipse(B("#172030"),P("#C5CEDD",.65),new Point(-5,19),2.5,2.2);
            g.DrawEllipse(B("#788599"),null,new Point(-5.7,18.4),.95,.65);
        }
        fig.Freeze();return fig;
    }
    static DrawingGroup CaseDrawing(){
        var fig=new DrawingGroup();
        using(var g=fig.Open()){
            var box=new Rect(-60,-43,120,86);
            g.DrawRoundedRectangle(Glow(.37,.14,.75,.95,"#FFFFFF","#F7F9FB@.56","#D3DBE7@.81","#AFBDCC@.96","#DFE7F2"),P("#A5B2C0",1.3),box,27,27);
            g.DrawRoundedRectangle(Glow(.5,.45,.53,.84,"#00FFFFFF","#00FFFFFF@.73","#97B9C0CA"),null,box,27,27);
            Line(g,"M-59,-14 C-56,-11 56,-11 59,-14","#9DA8B6",2.1);
            Line(g,"M-58,-11 C-54,-9 54,-9 58,-11","#FFFFFF",1.5);
            g.DrawEllipse(B("#3DCD72"),null,new Point(0,1),2.4,2.4);
            Line(g,"M-42,-35 Q-33,-42 16,-39","#CCFFFFFF",3.6);
        }
        fig.Freeze();return fig;
    }
    protected static void Bud(DrawingContext g,double x,double y,double k,bool flip,double angle){
        g.PushTransform(new TranslateTransform(x,y));g.PushTransform(new RotateTransform(angle));
        g.PushTransform(new ScaleTransform(flip?-k:k,k));g.DrawDrawing(Ear);g.Pop();g.Pop();g.Pop();
    }
}
sealed class BatteryView:Art {
    int amount=-1;
    readonly int kind;
    public BatteryView(int index){kind=index;Width=60;Height=60;}
    public void Set(int pct){if(pct!=amount){amount=pct;InvalidateVisual();}}
    protected override void OnRender(DrawingContext g){
        var c=new Point(30,30);
        g.DrawEllipse(B("#F6F8FB"),P("#E7EBF0",4.2),c,26,26);
        if(amount>0)Arc(g,c,26,amount/100.0,amount<15?"#F84943":amount<=25?"#FFAC18":"#34C858",4.2);
        if(kind<2)Bud(g,30,23,.235,kind==1,kind==0?-6:6);
        else{g.PushTransform(new TranslateTransform(30,30));g.PushTransform(new ScaleTransform(.30,.30));g.DrawDrawing(Case);g.Pop();g.Pop();}
    }
}
sealed class Aurora:Art {
    protected override void OnRender(DrawingContext g){
        if(ActualWidth<10)return;
        g.PushClip(new RectangleGeometry(new Rect(0,0,ActualWidth,ActualHeight),22,22));
        g.PushTransform(new ScaleTransform(ActualWidth/220,ActualHeight/270));
        Fill(g,"M-8 44 C35 155 100 59 160 117 S221 158 240 154 V280 H-8 Z",Fade(1.32,"#00FFFFFF","#5FC7C9FF","#69D2B9FF"));
        Fill(g,"M-8 135 C81 122 113 19 242 92 L231 292 H-8 Z",Fade(1.05,"#006AF2FF","#5E8BC8FF","#00E2DBFF"));
        Fill(g,"M-8 128 C92 251 158 92 240 103 L231 292 H-8 Z",Fade(1.25,"#24D1C6FF","#5A85AAFB","#61B2E7FF"));
        Line(g,"M-8 128 C92 251 158 92 240 103","#CEFFFFFF",.85);
        Fill(g,"M-6 203 C95 90 169 182 237 141 V299 H-6 Z",Fade(.3,"#78B4DBFF","#6CA098F7","#1FB9CFE9"));
        Line(g,"M-6 203 C95 90 169 182 237 141","#90FFFFFF",1);
        g.Pop();g.Pop();
    }
}
sealed class Scope:Art {
    public Pose Value;
    public bool Signal,Practice;
    public int X=800,Y=450;
    public double Fraction;
    public bool Pressed,Locked;
    public int Selected=-1;
    readonly System.Diagnostics.Stopwatch fxClock=System.Diagnostics.Stopwatch.StartNew();
    readonly System.Windows.Threading.DispatcherTimer fxTimer=new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Background);
    readonly Point[] trail=new Point[12];
    int trailSize,trailNext;
    double fxTime,lastFrame,nextTrail,lockTime=-10,signalOn=-10;
    Pose visual;
    public Scope(){
        fxTimer.Interval=TimeSpan.FromMilliseconds(33);
        fxTimer.Tick+=delegate{
            Window window=Window.GetWindow(this);
            if(window==null || window.WindowState==WindowState.Minimized ||
                !SystemParameters.ClientAreaAnimation)return;
            AdvanceFx(fxClock.Elapsed.TotalSeconds);
        };
        Loaded+=delegate{SyncFx();};
        Unloaded+=delegate{fxTimer.Stop();};
        IsVisibleChanged+=delegate{SyncFx();};
    }
    void SyncFx(){
        if(IsLoaded && IsVisible && !Practice){
            if(!fxTimer.IsEnabled){lastFrame=fxClock.Elapsed.TotalSeconds;fxTimer.Start();}
        }else fxTimer.Stop();
    }
    internal void AdvanceFx(double time){
        double dt=Math.Max(0,Math.Min(.12,time-lastFrame));
        lastFrame=time;fxTime=time;
        if(Signal){
            double k=1-Math.Exp(-dt/.045);
            visual=new Pose(visual.Y+(Value.Y-visual.Y)*k,visual.P+(Value.P-visual.P)*k,visual.R+(Value.R-visual.R)*k);
            if(time>=nextTrail){
                trail[trailNext]=Project(visual,1);trailNext=(trailNext+1)%trail.Length;
                trailSize=Math.Min(trail.Length,trailSize+1);nextTrail=time+.033;
            }
        }
        InvalidateVisual();
    }
    public void Update(Pose p,bool active,bool lockOn){
        if(Signal==active && Locked==lockOn && Math.Abs(Value.Y-p.Y)<.04 && Math.Abs(Value.P-p.P)<.04 && Math.Abs(Value.R-p.R)<.04)return;
        double now=fxClock.Elapsed.TotalSeconds;
        if(active && !Signal){signalOn=now;visual=p;trailSize=trailNext=0;nextTrail=0;}
        if(!active){trailSize=trailNext=0;nextTrail=0;}
        if(active && lockOn && (!Signal || !Locked))lockTime=now;
        if(!lockOn)lockTime=-10;
        Signal=active;Locked=lockOn;Value=p;InvalidateVisual();
    }
    static double Limit(double x){return Math.Max(-1,Math.Min(1,x));}
    static readonly Brush field=Fade(.34,"#E4F4FF","#E6F1FF","#EDEBFF");
    static readonly Brush haze=Glow(.5,.56,.49,.51,"#9CFFFFFF","#75D9E9FF","#00CDE8FF");
    static readonly Brush opal=Glow(.50,.5,.5,.5,"#8290BCFF","#00006CFD");
    static readonly Brush glass=Fade(1.55,"#FFFFFFFF","#CBFFFFFF");
    static readonly Brush shadow=Glow(.5,.5,.5,.5,"#45365993","#00304580");
    static readonly Pen rim=P("#C9FFFFFF",1.15),bright=P("#FAFFFFFF",1.5);
    // The 1.1 dial uses a fixed graticule. Only the marker and the two wings
    // depend on the current pose, so keep the background frozen between frames.
    DrawingGroup dial,sweep,orbitA,orbitB;
    static readonly Pen cyanOrbit=P("#CD7AFFF1",1.85),cyanOrbitGlow=P("#547AFFF1",5.6);
    static readonly Pen violetOrbit=P("#BFBCA3FF",1.7),violetOrbitGlow=P("#48BCA3FF",4.9);
    static readonly Pen reticle=P("#F4E5C8FF",1.7),reticleGlow=P("#58D58AFF",5.2);
    static readonly Pen returnPing=P("#BC74AFFF",1.15),idleEcho=P("#65FFB45A",1);
    static readonly Brush violetBeacon=Glow(.5,.5,.5,.5,"#EDBFA3FF","#589D67FF@.5","#009D67FF");
    static readonly Brush cyanBeacon=Glow(.5,.5,.5,.5,"#E386FFF1","#5E4EEACF@.48","#004EEACF");
    static DrawingGroup MakeOrbit(double r,bool cyan){
        var orbital=new DrawingGroup();
        using(var g=orbital.Open()){
            var main=cyan?cyanOrbit:violetOrbit;var soft=cyan?cyanOrbitGlow:violetOrbitGlow;
            var head=Polar(r,0);
            for(int i=0;i<8;i++){
                g.PushOpacity((i+1)/8.0);
                var arc=Segment(r,-64+i*8,7.8);
                g.DrawGeometry(null,soft,arc);g.DrawGeometry(null,main,arc);g.Pop();
            }
            g.DrawEllipse(cyan?cyanBeacon:violetBeacon,null,head,11,11);
            g.DrawEllipse(main.Brush,null,head,2.5,2.5);
            for(int n=1;n<=3;n++){
                var spot=Polar(r,-12*n);
                g.DrawEllipse(main.Brush,null,spot,1.0,1.0);
            }
        }
        orbital.Freeze();return orbital;
    }
    static void Wave(DrawingContext g,Point center,Pen pen,double t,double lifespan,double start,double end,double alpha){
        if(t<0 || t>=lifespan)return;
        double q=t/lifespan;
        double rr=start+(end-start)*(1-Math.Pow(1-q,2));
        g.PushOpacity(alpha*(1-q)*(1-q));
        g.DrawEllipse(null,pen,center,rr,rr);g.Pop();
    }
    static void DrawBrackets(DrawingContext g,Point tip,double d){
        g.PushTransform(new TranslateTransform(tip.X,tip.Y));
        for(int i=0;i<4;i++){
            g.PushTransform(new RotateTransform(90*i));
            var corner=new Point(-d,-d);
            var x=new Point(-d*.53,-d);var y=new Point(-d,-d*.53);
            g.DrawLine(reticleGlow,corner,x);g.DrawLine(reticleGlow,corner,y);
            g.DrawLine(reticle,corner,x);g.DrawLine(reticle,corner,y);
            g.Pop();
        }
        g.Pop();
    }
    static readonly Pen scanEdge=P("#AC63FFE4",1.25),outerGlass=P("#4874BFFF",1.05);
    static readonly Pen trailCore=P("#CE74FFEE",1.8),trailGlow=P("#467BF5FF",5.5);
    static readonly Pen ping=P("#9176FFE0",1.4),idlePing=P("#72FFB859",1.2);
    static readonly Pen lockGlow=P("#60B988FF",5),lockFine=P("#DEC9A5FF",1.6);
    static readonly Pen[] sectors={P("#9C6CF9EB",2),P("#9265ABFF",2),P("#9EAE86FF",2),P("#866BEBDD",2)};
    static StreamGeometry Segment(double radius,double start,double length){
        var shape=new StreamGeometry();
        using(var ctx=shape.Open()){
            ctx.BeginFigure(Polar(radius,start),false,false);
            ctx.ArcTo(Polar(radius,start+length),new Size(radius,radius),0,false,SweepDirection.Clockwise,true,true);
        }
        shape.Freeze();return shape;
    }
    static DrawingGroup MakeSweep(double r){
        var scan=new DrawingGroup();
        using(var g=scan.Open()){
            for(int i=0;i<24;i++){
                var wedge=new StreamGeometry();
                using(var c=wedge.Open()){
                    c.BeginFigure(new Point(),true,true);
                    c.LineTo(Polar(r,-72+i*3),true,false);
                    c.ArcTo(Polar(r,-69+i*3),new Size(r,r),0,false,SweepDirection.Clockwise,true,true);
                }
                wedge.Freeze();
                var brush=new SolidColorBrush(Color.FromArgb((byte)(2+i),74,243,228));brush.Freeze();
                g.DrawGeometry(brush,null,wedge);
            }
            g.DrawLine(scanEdge,new Point(),Polar(r,0));
            g.DrawEllipse(halo,null,Polar(r,0),9,9);
            g.DrawEllipse(B("#DFB1FFF1"),null,Polar(r,0),2.1,2.1);
        }
        scan.Freeze();return scan;
    }
    Size dialSize;
    double dialDpi;
    static readonly Brush night=Fade(.9,"#101E3B","#0B1730","#080C23");
    static readonly Brush sky=Glow(.48,.42,.60,.76,"#73265292","#56312676@.62","#00122A45");
    static readonly Brush lens=Fade(1.48,"#157AB9FF","#080E2349","#10061332");
    static readonly Brush halo=Glow(.5,.5,.5,.5,"#9064F6D9","#4760FBD7@.52","#0040FACB");
    static readonly Pen marker=P("#F4FFFF",2.2),link=P("#BA6EFBDE",1.35);
    static readonly Pen level=P("#61F4D4",2.65),idle=P("#8598BD",2.25);
    static readonly Pen aura=P("#3068F2D9",6.5),lockedRing=P("#59EFCC",2);
    protected override void OnRender(DrawingContext g){
        double w=ActualWidth,h=ActualHeight;
        if(w<40||h<40)return;
        if(!Practice){DrawDial(g,w,h);return;}
        var shape=new RectangleGeometry(new Rect(0,0,w,h),21,21);
        g.PushClip(shape);
        g.DrawGeometry(field,null,shape);
        g.DrawRectangle(haze,null,new Rect(0,0,w,h));
        g.DrawEllipse(opal,null,new Point(w*.30,h*.60),w*.41,h*.52);
        DrawPractice(g,w,h);
        g.Pop();
    }
    DrawingGroup DialFace(double w,double h,double r){
        var face=new DrawingGroup();
        double cx=w*.5,cy=h*.5;
        var center=new Point(cx,cy);
        using(var g=face.Open()){
            var box=new Rect(0,0,w,h);
            var shape=new RectangleGeometry(box,19,19);
            g.PushClip(shape);
            g.DrawGeometry(night,null,shape);
            g.DrawRectangle(sky,null,box);
            var dot=B("#2F9AB6FF");
            for(double x=cx-Math.Floor(cx/19)*19;x<w;x+=19)
                for(double y=cy-Math.Floor(cy/19)*19;y<h;y+=19)
                    g.DrawEllipse(dot,null,new Point(x,y),.78,.78);
            g.DrawEllipse(lens,P("#A896B9FA",1),center,r,r);
            g.DrawEllipse(null,outerGlass,center,r+8,r+8);
            g.PushTransform(new TranslateTransform(cx,cy));
            for(int j=0;j<4;j++){
                g.DrawGeometry(null,sectors[j],Segment(r+8,12+j*90,37));
                g.DrawGeometry(null,outerGlass,Segment(r+13,60+j*90,12));
            }
            g.Pop();
            var ring=P("#608EAEEE",.92);
            g.DrawEllipse(null,ring,center,r*.72,r*.72);
            g.DrawEllipse(null,ring,center,r*.37,r*.37);
            var axis=P("#849ABCF8",1);
            g.DrawLine(axis,new Point(cx,cy-r),new Point(cx,cy+r));
            g.DrawLine(axis,new Point(cx-r,cy),new Point(cx+r,cy));
            g.DrawEllipse(B("#C8DCEDFF"),null,center,2,2);
            g.PushTransform(new TranslateTransform(cx,cy));
            var major=P("#CAD7E7FF",1.65);
            var minor=P("#8B96B7F1",.95);
            for(int i=0;i<360;i+=5){
                bool big=i%30==0;
                g.DrawLine(big?major:minor,Polar(r+4,i),Polar(r+(big?11:i%15==0?8:6.2),i));
            }
            g.Pop();
            for(int d=-1;d<=1;d+=2){
                var c=new Point(cx+d*(r+32),cy);
                g.DrawEllipse(B("#12FFFFFF"),P("#2CDBEAFF"),c,12,12);
                Label(g,d<0?"L":"R",c.X,c.Y,"#D7E6FF",11.5);
            }
            g.Pop();
        }
        face.Freeze();return face;
    }
    // Original response curve. Positive pitch moves up, roll turns only the
    // horizon and the top index. The circle limits diagonal excursions.
    internal static Point Project(Pose pose,double r){
        double dx=Limit(pose.Y/20)*r*.82,dy=-Limit(pose.P/15)*r*.82;
        double distance=Math.Sqrt(dx*dx+dy*dy);
        if(distance>r*.85){dx*=r*.85/distance;dy*=r*.85/distance;}
        return new Point(dx,dy);
    }
    void DrawDial(DrawingContext g,double w,double h){
        double cx=w*.5,cy=h*.5,r=Math.Min(h*.383,w*.315);
        double dpi=VisualTreeHelper.GetDpi(this).PixelsPerDip;
        if(dial==null || dialSize!=RenderSize || dialDpi!=dpi){
            dial=DialFace(w,h,r);sweep=MakeSweep(r);orbitA=MakeOrbit(r+7,true);orbitB=MakeOrbit(r+13,false);dialSize=RenderSize;dialDpi=dpi;
        }
        g.DrawDrawing(dial);
        g.PushTransform(new TranslateTransform(cx,cy));
        var zero=new Point();
        bool motion=SystemParameters.ClientAreaAnimation;
        if(Signal && motion){
            g.PushTransform(new RotateTransform(fxTime*110%360));
            g.DrawDrawing(sweep);g.Pop();
            g.PushTransform(new RotateTransform(fxTime*57%360-30));
            g.DrawDrawing(orbitA);g.Pop();
            g.PushTransform(new RotateTransform(165-fxTime*37%360));
            g.DrawDrawing(orbitB);g.Pop();
            for(int age=trailSize-1;age>=1;age--){
                Point a=trail[(trailNext-1-age+trail.Length)%trail.Length];
                Point b=trail[(trailNext-age+trail.Length)%trail.Length];
                if((a-b).LengthSquared<.000025)continue;
                g.PushOpacity((trailSize-age)/(double)trailSize);
                g.DrawLine(trailGlow,new Point(a.X*r,a.Y*r),new Point(b.X*r,b.Y*r));
                g.DrawLine(trailCore,new Point(a.X*r,a.Y*r),new Point(b.X*r,b.Y*r));g.Pop();
            }
            double onset=fxTime-signalOn;
            Wave(g,zero,returnPing,onset-.14,1.12,r*.12,r,1);
            if(onset>=0 && onset<.8){
                double q=onset/.8;
                g.PushOpacity(1-q);g.DrawEllipse(null,ping,zero,r*(.16+.84*q),r*(.16+.84*q));g.Pop();
            }
        }else if(!Signal && motion){
            double q=fxTime%2.7/2.7,pulse=11+29*q;
            g.PushOpacity(.54*(1-q));g.DrawEllipse(null,idlePing,zero,pulse,pulse);g.Pop();
            Wave(g,zero,idleEcho,(fxTime+2.15)%2.7,2.45,9,43,.65);
            g.PushOpacity(.36+.22*Math.Sin(2*Math.PI*q));
            g.DrawEllipse(violetBeacon,null,zero,14,14);g.Pop();
        }
        Pose shown=motion?visual:Value;
        var tip=Signal?Project(shown,r):zero;
        if(Signal)g.DrawLine(link,zero,tip);
        g.PushTransform(new RotateTransform(Signal?shown.R:0));
        var stroke=Signal?level:idle;
        for(int d=-1;d<=1;d+=2){
            var inner=new Point(d*r*.56,0);
            var outer=new Point(d*r*.91,0);
            if(Signal)g.DrawLine(aura,inner,outer);
            g.DrawLine(stroke,inner,outer);
            g.DrawLine(stroke,inner,new Point(inner.X,7));
        }
        var index=Polar(r+7,0);
        if(Signal)g.DrawEllipse(halo,null,index,9,9);
        g.DrawEllipse(stroke.Brush,P("#182A51",1),index,3.9,3.9);
        g.Pop();
        if(Signal && Locked){
            g.DrawEllipse(null,lockedRing,zero,r,r);
            double age=fxTime-lockTime;
            double settled=Math.Max(0,Math.Min(1,age/.28));
            double bracket=motion?14+12*Math.Pow(1-settled,3):14;
            DrawBrackets(g,tip,bracket);
            if(motion && age>=0 && age<.55){
                double q=age/.55;
                g.PushOpacity(1-q);
                g.DrawEllipse(null,lockGlow,zero,r*(.60+.40*q),r*(.60+.40*q));
                g.DrawEllipse(null,lockFine,zero,r*(.52+.48*q),r*(.52+.48*q));
                g.Pop();
            }
        }
        g.DrawEllipse(Signal?halo:B("#246A8AC2"),null,tip,21,21);
        if(Signal)g.DrawEllipse(null,P("#5579F9DE",1),tip,14,14);
        g.DrawEllipse(Signal?level.Brush:idle.Brush,marker,tip,6.4,6.4);
        g.Pop();
        if(Signal && Locked)Label(g,"瞄准锁定",44,h-22,"#82FFDC",12);
    }
    void DrawPractice(DrawingContext g,double w,double h){
        double cx=w*.5,cy=h*.5;
        for(double x=cx-Math.Floor(cx/20)*20;x<w;x+=20)
        for(double y=cy-Math.Floor(cy/20)*20;y<h;y+=20)
            g.DrawEllipse(B("#336692CC"),null,new Point(x,y),.95,.95);
        Point[] spots={new Point(cx,cy),new Point(.2*w,.27*h),new Point(.78*w,.67*h),new Point(.76*w,.27*h),new Point(.25*w,.72*h)};
        for(int i=0;i<spots.Length;i++){
            bool match=Selected==i;
            var p=spots[i];g.DrawEllipse(null,rim,p,31,31);
            g.DrawEllipse(shadow,null,new Point(p.X,p.Y+10),33,27);
            g.DrawEllipse(match?B("#14B66B"):glass,bright,p,24,24);
            Label(g,(i+1).ToString(),p.X,p.Y,match?"#FFFFFF":"#116BC8",17);
        }
        g.PushTransform(new TranslateTransform(30+(w-60)*X/1600.0,30+(h-60)*Y/900.0));
        if(Fraction>0)Arc(g,new Point(),21,Fraction,"#0279FD",3);
        if(Locked){
            g.DrawEllipse(null,P("White",5),new Point(),14,14);
            g.DrawEllipse(B("#183DD6A5"),P("#00AE78",2.2),new Point(),14,14);
            for(int a=0;a<360;a+=90)g.DrawLine(P("#00AE78",2),Polar(13,a),Polar(19,a));
        }
        g.DrawGeometry(B(Pressed?"#00B577":"#0C1B34"),P("#FFFFFF",2),CursorShape);
        g.Pop();
    }
}
}
