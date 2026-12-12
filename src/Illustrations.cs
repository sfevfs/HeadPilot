using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;

namespace HeadPilot {
sealed class ModeDiagram:Art {
    readonly int mode;
    public ModeDiagram(int index){mode=index;Height=72;IsHitTestVisible=false;}
    protected override void OnRender(DrawingContext g){
        if(ActualWidth<15)return;
        double c=ActualWidth*.5;
        var accent=new[]{"#187DFA","#6960EC","#0BA581"}[mode];
        g.PushTransform(new TranslateTransform(c,36));
        double s=Math.Min(1,ActualWidth/162);g.PushTransform(new ScaleTransform(s,s));
        g.DrawEllipse(Glow(.5,.5,.5,.5,mode==0?"#302891FF":mode==1?"#375A60FB":"#402AD7BB","#006194FF"),null,new Point(),87,36);
        if(mode==0){
            var curve=new Pen(B(accent),2.3){DashStyle=new DashStyle(new double[]{.25,2.35},0),DashCap=PenLineCap.Round};
            g.DrawGeometry(null,curve,Geometry.Parse("M-59 12 C-37,-13 -22,26 -5,1 C10,-22 26,-6 45,-16"));
            g.DrawEllipse(B("White"),P(accent,2),new Point(-59,12),4.3,4.3);
            g.PushTransform(new TranslateTransform(41,-19));
            g.PushTransform(new RotateTransform(10));
            Pointer(g,accent);g.Pop();g.Pop();
        }else if(mode==1){
            var center=new Point(0,-2);
            g.DrawEllipse(B("#9BFFFFFF"),P("#63766CF0",1.1),center,26,26);
            g.DrawEllipse(B("#F4F0FF"),P(accent,1.6),center,17,17);
            g.DrawEllipse(B(accent),null,center,6,6);
            Line(g,"M-34,-2 H-21 M21,-2 H34 M0,-34 V-23 M0,19 V30",accent,1.55);
            g.PushTransform(new TranslateTransform(9,3));Pointer(g,accent);g.Pop();
        }else{
            g.PushTransform(new TranslateTransform(0,19));
            for(int j=-9;j<=9;j++){
                double d=j*9;g.DrawLine(P(j<5?"#1ABE9F":"#B5CBD2",j%3==0?3:2),Polar(41,d),Polar(j%3==0?32:36,d));
            }
            g.DrawEllipse(B("White"),P("#23867C",1.3),new Point(),7,7);
            Fill(g,"M-3,-3 L23,-22 L3,2 Q-3,5 -3,-3",Fade(0,"#035F5C","#13B394"));
            Line(g,"M-36,7 H36","#75A2B7BF",1.2);
            g.Pop();
        }
        g.Pop();g.Pop();
    }
    static void Pointer(DrawingContext g,string color){
        g.DrawGeometry(Fade(1.57,color,"#203B67"),P("White",2),CursorShape);
        Line(g,"M14,15 L21,22","#FFFFFF",7);Line(g,"M13,14 L21,22","#213D6E",3.5);
    }
}
sealed class Pipeline:Art {
    bool online,active;
    public Pipeline(){Height=84;}
    public void Set(bool connected,bool control){
        if(online==connected&&active==control)return;
        online=connected;active=control;InvalidateVisual();
    }
    protected override void OnRender(DrawingContext g){
        if(ActualWidth<20)return;
        double cx=ActualWidth*.5,dist=Math.Min((ActualWidth-70)*.5,119);
        var center=new Point(cx,30);
        for(int i=0;i<=1;i++){
            bool on=i==0?online:active;
            var pen=P(on?"#86BFFF":"#CED4DF",1.5);
            double x1=cx+dist*(i-1)+24,x2=cx+dist*i-24;
            g.DrawLine(pen,new Point(x1,30),new Point(x2,30));
            g.DrawLine(pen,new Point(x2-5,26),new Point(x2,30));g.DrawLine(pen,new Point(x2-5,34),new Point(x2,30));
            if(on)g.DrawEllipse(B("#2088FF"),P("White",1.3),new Point((x1+x2)*.5,30),3.5,3.5);
        }
        for(int i=-1;i<=1;i++){
            bool on=i<1?online:active;
            center.X=cx+dist*i;
            g.DrawEllipse(B(on?"#E4F1FF":"#F0F2F5"),P(on?"#B8D9FF":"#E3E7ED"),center,23,23);
            g.PushTransform(new TranslateTransform(center.X,center.Y));
            if(i==-1){
                g.PushTransform(new TranslateTransform(0,4));g.PushTransform(new ScaleTransform(.268,.268));g.DrawDrawing(Case);g.Pop();g.Pop();
                Bud(g,-8,-11,.113,false,3);Bud(g,8,-11,.113,true,-3);
            }else if(i==0){
                for(int k=-3;k<=3;k++){double v=new[]{2,5,10,6,11,6,3}[k+3];g.DrawLine(P(on?"#147BF9":"#8A95A3",2.3),new Point(4*k,v),new Point(4*k,-v));}
            }else{
                g.PushTransform(new TranslateTransform(-9,-10));
                g.DrawGeometry(B(on?"#167AFF":"#A1ABB9"),P("White",1.5),CursorShape);g.Pop();
            }
            g.Pop();
            string label=i==-1?"耳机":i==0?"姿态采样":"光标控制";
            Label(g,label,center.X,69,on?"#2766AC":"#757F8C",12);
        }
    }
}
partial class Desktop {
    Pipeline connection;
    readonly Border[] selectedDots=new Border[3];
    private static FrameworkElement Tip(string icon,string color,string title,string subtitle){
        return Ends(Stack(Tx(title,13,ink,true),Margin(Tx(subtitle,12,muted),0,5)),Margin(Emblem(icon,color,29),6,0,0,0));
    }
    static FrameworkElement WithIcon(FrameworkElement c,string d,string color){
        var row=new DockPanel();var icon=Margin(Glyph(d,color,17),0,0,10);
        icon.VerticalAlignment=VerticalAlignment.Center;row.Children.Add(icon);row.Children.Add(c);return row;
    }
}
}
