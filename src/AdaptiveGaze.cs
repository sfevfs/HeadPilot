using System;
using System.Windows;

namespace HeadPilot {
// Independent implementation of the 1 Euro principle (Casiez, Roussel, Vogel).
// Work in normalized display coordinates; a three-frame median protects the
// derivative from isolated bad iris observations. No device input here.
sealed class AdaptiveGaze {
    Point prev,older,raw,output;
    Vector velocity;
    static double Median(double a,double b,double c){
        return Math.Max(Math.Min(a,b),Math.Min(Math.Max(a,b),c));
    }
    static double Alpha(double hz,double dt){
        double k=2*Math.PI*hz*dt;return k/(1+k);
    }
    public Point Apply(Point p,long ms,bool reset,int level){
        if(reset||ms<=0||ms>190){
            velocity=new Vector();
            return output=prev=older=raw=p;
        }
        double dt=ms*.001;
        var current=new Point(Median(p.X,prev.X,older.X),Median(p.Y,prev.Y,older.Y));
        older=prev;prev=p;
        Vector instantaneous=(current-raw)/dt;
        raw=current;
        velocity+=(instantaneous-velocity)*Alpha(1.4,dt);
        double slow=level==0?1.55:level==2?.42:.72;
        double onset=level==0?.14:level==2?.63:.43;
        double beta=level==0?8:level==2?5:6.5;
        // At rest, avoid amplifying small fluctuations in the other axis.
        double dx=slow+beta*Math.Max(0,Math.Abs(velocity.X)-onset);
        double dy=slow+beta*Math.Max(0,Math.Abs(velocity.Y)-onset);
        output.X+=Alpha(Math.Min(20,dx),dt)*(current.X-output.X);
        output.Y+=Alpha(Math.Min(20,dy),dt)*(current.Y-output.Y);
        return output;
    }
}
}
