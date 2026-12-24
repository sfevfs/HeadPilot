using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using HeadPilot;
class GazeFitReplay {
    const int W=1920,H=1080;
    static int Zone(double x,double y) {
        bool a=x<.18||x>.82,b=y<.18||y>.82;
        return a&&b?2:a||b?1:0;
    }
    static Observation Row(double x,double y,int i,int round,double severity,int seed) {
        var rand=new Random(seed+81*i+401*round);
        double a=(x-.5)*2,b=(y-.5)*2;
        double yaw=(round==0?.009:.033)*Math.Sin(i*1.83+round*.85);
        double pitch=(round==0?.009:.026)*Math.Cos(i*1.61+round*.64);
        double tx=.022*Math.Sin(i*1.49+round),ty=.016*Math.Cos(i*1.74-round);
        double n=(rand.NextDouble()-.5)*.0025,m=(rand.NextDouble()-.5)*.002;
        return new Observation{X=x,Y=y,F=new[]{
            .137*a+ .22*yaw+severity*(.015*a*a+.017*a*b+.30*a*yaw)+n,
            .082*b+ .29*pitch+severity*(-.007*b*b+.008*a*b+.25*b*pitch)+m,
            yaw,.31+pitch,.52+tx,.43+ty,.24+.009*Math.Sin(i+round),.02+.013*Math.Cos(i*.65+round),
            .09+.012*b+.003*Math.Sin(i*.58),.27+.01*Math.Sin(i+round*.5)
        }};
    }
    static void Main(){
        foreach(bool quick in new[]{true,false})foreach(double stress in new[]{0.0,1.0,1.75}){
            var data=new List<Observation>();
            for(int r=0;r<(quick?1:3);r++)for(int k=0;k<16;k++){
                double x=.038+.924*(k%4)/3,y=.055+.89*(k/4)/3;
                if(k==5){x=.5;y=.5;}
                data.Add(Row(x,y,k,r,stress,7301));
            }
            var p=Personal.Train(data,0,"synthetic",W,H,quick);
            if(p==null)throw new Exception("calibration unexpectedly failed");
            var lists=new[]{new List<double>(),new List<double>(),new List<double>()};
            double[] xs={.035,.09,.25,.41,.55,.67,.76,.90,.967};
            double[] ys={.046,.12,.26,.43,.58,.70,.78,.91,.948};
            for(int r=0;r<3;r++)for(int i=0;i<xs.Length*ys.Length;i++){
                double x=xs[i%xs.Length],y=ys[i/xs.Length]; Point q;
                var row=Row(x,y,17+i,r,stress,11539);
                var dx=p.Predict(row.F,out q)?(q.X-x)*W:W;
                var dy=(q.Y-y)*H;
                lists[Zone(x,y)].Add(Math.Sqrt(dx*dx+dy*dy));
            }
            Console.WriteLine("{0} skew={1:0.00} centre={2:0.0} edge={3:0.0} corners={4:0.0} mean={5:0.0}",quick?"quick":"full",stress,lists[0].Average(),lists[1].Average(),lists[2].Average(),lists.SelectMany(x=>x).Average());
        }
    }
}