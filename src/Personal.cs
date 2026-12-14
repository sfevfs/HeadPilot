using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.IO;
using System.Xml;
using System.Xml.Serialization;

namespace HeadPilot {
public sealed class Observation {
    public double[] F;
    public double X,Y;
}
public sealed class Personal {
    public int Version=3,Camera,Width,Height,Inputs;
    public string Screen,Date;
    public bool Quadratic;
    [XmlIgnore] public double[] Baseline;
    [XmlIgnore] public Vector Shift;
    public static Personal Import(string path){
        var m=Read(path);
        if(m==null)return null;
        var v=Train(m.Samples,m.Camera,m.Screen,m.Width,m.Height);
        if(v!=null)v.Date=m.Date;
        return v;
    }
    public double MedianError,P90;
    [XmlIgnore] public Dictionary<Observation,double> Validation;
    public double[] Center,Scale,H,V;
    public List<Observation> Samples=new List<Observation>();
    static readonly XmlSerializer serializer=new XmlSerializer(typeof(Personal));
    public static string FileName{get{return Path.Combine(Options.Home,"gaze-v21.xml");}}
    public static Personal Read(string file){
        try{
            using(var r=XmlReader.Create(file,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,MaxCharactersInDocument=900000})){
                var m=(Personal)serializer.Deserialize(r);
                if((m.Version!=2 && m.Version!=3) || m.Inputs<6 || m.Inputs>10 || m.Center.Length!=m.Inputs||m.Scale.Length!=m.Inputs||
                   m.H.Length!=m.Inputs+(m.Quadratic?4:1)||m.V.Length!=m.H.Length||m.Samples.Count<48||m.Samples.Count>120||
                   !Finite(m.MedianError)||!Finite(m.P90)||m.Samples.Any(a=>!TargetOK(a)||a.F.Length!=10||a.F.Any(x=>!Finite(x)))||
                   m.Scale.Any(x=>!(x>1e-8))||m.H.Concat(m.V).Concat(m.Scale).Concat(m.Center).Any(x=>!Finite(x)))return null;
                return m;
            }
        }catch{return null;}
    }
    static bool Finite(double x){return !double.IsNaN(x)&&!double.IsInfinity(x);}
    static bool TargetOK(Observation row){return row!=null&&row.X>=0&&row.X<=1&&row.Y>=0&&row.Y<=1;}
    public bool Save(string file){
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            string tmp=file+".new";
            using(var f=File.Create(tmp))serializer.Serialize(f,this);
            if(File.Exists(file))File.Replace(tmp,file,file+".previous");else File.Move(tmp,file);
            return true;
        }catch{return false;}
    }
    public bool Matches(int camera,string screen,int w,int h){
        return Camera==camera&&Width==w&&Height==h&&Screen==screen;
    }
    static double Clamp(double v){return Math.Max(0,Math.Min(1,v));}
    // Keep pose compensation bounded outside the small range observed in a session.
    static double PoseFeature(int i,double z,bool nonlinear){
        return nonlinear&&i>=2&&i<8 ? 1.5*Math.Tanh(z/1.5) : z;
    }
    public bool Predict(double[] f,out Point result){
        result=new Point();
        if(f==null||f.Length<Inputs)return false;
        double x=H[0]+Shift.X,y=V[0]+Shift.Y;
        double a=0,b=0;
        for(int i=0;i<Inputs;i++){
            double z=(f[i]-Center[i]-(Baseline==null?0:Baseline[i]))/Scale[i];
            if(i==0)a=z;if(i==1)b=z;
            if(!Finite(z)||Math.Abs(z)>7)return false;
            z=PoseFeature(i,z,Quadratic);
            x+=z*H[i+1];y+=z*V[i+1];
        }
        if(Quadratic){
            // Low-dimensional quadratic terms only, with stronger shrinkage than the linear terms.
            int i=Inputs+1;
            x+=.4*(H[i]*a*a+H[i+1]*a*b+H[i+2]*b*b);
            y+=.4*(V[i]*a*a+V[i+1]*a*b+V[i+2]*b*b);
        }
        result=new Point(Clamp(x),Clamp(y));
        return Finite(x)&&Finite(y)&&x>=-.25&&x<=1.25&&y>=-.25&&y<=1.25;
    }
    static double Middle(double a,double b,double c){return Math.Max(Math.Min(a,b),Math.Min(Math.Max(a,b),c));}
    // A short symmetric session check. Translation affects only this in-memory copy.
    // Estimate pose drift separately so it cannot be magnified by the polynomial.
    public Personal Correct(List<Observation> rows){
        if(rows==null||rows.Count!=3||rows.Any(a=>!TargetOK(a)||a.F==null||a.F.Length!=10))return null;
        var next=(Personal)MemberwiseClone();next.Baseline=new double[Inputs];next.Shift=new Vector();
        for(int i=2;i<Math.Min(8,Inputs);i++){
            double drift=rows.Average(r=>r.F[i])-Center[i];
            if(Math.Abs(drift)>(i==7?.16:i==6?.085:.14))return null;
            next.Baseline[i]=drift;
        }
        var err=new Vector[3];
        for(int i=0;i<3;i++){
            Point p;if(!next.Predict(rows[i].F,out p))return null;
            err[i]=new Point(rows[i].X,rows[i].Y)-p;
        }
        var bias=new Vector(Middle(err[0].X,err[1].X,err[2].X),Middle(err[0].Y,err[1].Y,err[2].Y));
        if(bias.Length>.22 || err.Any(e=>(e-bias).Length>.21))return null;
        next.Shift=bias;return next;
    }
    // Two standardized ridge regressions. The intercept is not regularized.
    static Personal Fit(List<Observation> rows,int n,double lambda,bool quad){
        var m=new Personal{Inputs=n,Quadratic=quad,Center=new double[n],Scale=new double[n],H=new double[n+(quad?4:1)],V=new double[n+(quad?4:1)]};
        double[] floor={.010,.009,.018,.016,.025,.025,.015,.022,.009,.014};
        if(quad){floor[4]=.0075;floor[5]=.012;floor[6]=floor[7]=.007;}
        for(int i=0;i<n;i++){
            m.Center[i]=rows.Average(a=>a.F[i]);
            m.Scale[i]=Math.Max(floor[i],Math.Sqrt(rows.Average(a=>Math.Pow(a.F[i]-m.Center[i],2))));
        }
        n=m.H.Length-1;
        double[,] A=new double[n+1,n+3];
        foreach(var row in rows){
            double[] u=new double[n+1];u[0]=1;
            for(int i=1;i<=m.Inputs;i++)u[i]=PoseFeature(i-1,(row.F[i-1]-m.Center[i-1])/m.Scale[i-1],quad);
            if(quad){u[n-2]=.4*u[1]*u[1];u[n-1]=.4*u[1]*u[2];u[n]=.4*u[2]*u[2];}
            for(int i=0;i<=n;i++){
                for(int j=0;j<=n;j++)A[i,j]+=u[i]*u[j];
                A[i,n+1]+=u[i]*row.X;A[i,n+2]+=u[i]*row.Y;
            }
        }
        for(int i=1;i<=n;i++)A[i,i]+=lambda;
        for(int i=0;i<=n;i++){
            double div=A[i,i];if(div<1e-9)throw new InvalidDataException("样本不足");
            for(int j=i;j<=n+2;j++)A[i,j]/=div;
            for(int k=0;k<=n;k++)if(k!=i){
                double q=A[k,i];for(int j=i;j<=n+2;j++)A[k,j]-=q*A[i,j];
            }
        }
        for(int i=0;i<=n;i++){m.H[i]=A[i,n+1];m.V[i]=A[i,n+2];}
        return m;
    }
    // Each row is an entire fixation, never split adjacent camera frames.
    public static Personal Train(List<Observation> rows,int camera,string display,int w,int h,bool quick=false){
        if(rows==null||w<2||h<2||rows.Count<(quick?16:48)||rows.Any(x=>!TargetOK(x)||x.F==null||x.F.Length!=10||x.F.Any(y=>!Finite(y))))return null;
        var input=rows.Take(48).Concat(rows.Skip(48+Math.Max(0,rows.Count-120))).ToList();
        if(input.Max(a=>a.X)-input.Min(a=>a.X)<.6||input.Max(a=>a.Y)-input.Min(a=>a.Y)<.6)return null;
        double best=double.MaxValue;Personal result=null;
        // Hold out complete rounds (including a separate 9-point top-up), not adjacent frames.
        Func<int,int> fold=i=>quick?(i+i/4)%4:i<48?i/16:3+(i-48)/9;
        int folds=fold(input.Count-1)+1;if(quick)folds=4;
        foreach(bool quad in new[]{false,true})
        foreach(int n in (quick?new[]{6,8}:new[]{6,8,10}))foreach(double lambda in new[]{.3,1.5,4.0}){
            if(quad&&quick&&n>6)continue;
            var errors=new List<double>();
            var perTarget=new Dictionary<Observation,double>();
            double eX=0,eY=0,baseX=0,baseY=0;
            for(int k=0;k<folds;k++){
                var m=Fit(input.Where((a,i)=>fold(i)!=k).ToList(),n,lambda,quad);
                foreach(var row in input.Where((a,i)=>fold(i)==k)){
                    Point p;
                    bool valid=m.Predict(row.F,out p);
                    double dx=valid?row.X-p.X:.5,dy=valid?row.Y-p.Y:.5;
                    errors.Add(valid?Math.Sqrt(dx*dx*w*w+dy*dy*h*h):Math.Max(w,h));
                    perTarget[row]=errors[errors.Count-1];
                    eX+=dx*dx;eY+=dy*dy;
                    baseX+=(row.X-.5)*(row.X-.5);baseY+=(row.Y-.5)*(row.Y-.5);
                }
            }
            // Both axes must beat a fixed central prediction on held-out targets.
            if(eX>=.86*baseX||eY>=.86*baseY)continue;
            errors.Sort();double med=errors[errors.Count/2],p90=errors[(int)Math.Ceiling(errors.Count*.9)-1];
            // Eyelid opening changes with light and fatigue. Prefer iris + pose
            // unless eyelid inputs materially improve held-out predictions.
            double score=(.45*med+.35*p90+.55*errors.Average())*(n==10?1.12:1);
            if(score<best){
                best=score;result=Fit(input,n,lambda,quad);
                result.MedianError=med;result.P90=p90;result.Validation=perTarget;
            }
        }
        if(result==null || result.MedianError>Math.Min(w,h)*.25||result.P90>Math.Min(w,h)*.53)return null;
        result.Screen=display;result.Camera=camera;result.Width=w;result.Height=h;
        result.Samples=input;result.Date=DateTime.Now.ToString("yyyy-MM-dd HH:mm");return result;
    }
}
sealed class Lesson {
    public readonly bool Refine,Quick,Align;
    public readonly List<Observation> Rows=new List<Observation>();
    public int Step;
    readonly int startRow;
    int warmed=-1;
    int[] review;
    public bool Reviewing{get{return review!=null;}}
    public bool Warming{get{return !Align&&!Reviewing&&Step%16==0&&warmed!=Step;}}
    public Personal Initial;
    public bool Retry(Personal first){
        if(first==null||first.Validation==null||Align||Reviewing||!Done)return false;
        var limit=Math.Max(.165*Math.Min(first.Width,first.Height),first.MedianError*2.35);
        var ids=Enumerable.Range(startRow,Rows.Count-startRow)
            .Where(i=>first.Validation.ContainsKey(Rows[i])&&first.Validation[Rows[i]]>limit)
            .OrderByDescending(i=>first.Validation[Rows[i]]).Take(3).ToArray();
        if(ids.Length==0)return false;
        Initial=first;review=ids;Step=0;Clear();Hint="请再次注视蓝点";return true;
    }
    public int Length{get{return Reviewing?review.Length:Align?3:Refine?9:Quick?16:48;}}
    public bool Done{get{return Step>=Length;}}
    public double Fraction;
    public string Hint="请看向圆点";
    public string Guide{get{
        if(Warming)return "准备  ·  先看屏幕中央，稍后跟随蓝点";
        if(Reviewing)return "复核偏差较大的点  ·  注视圆心";
        return Align?"三点纠偏  ·  保持自然坐姿，注视圆点":Quick?"本次校准  ·  坐姿自然，依次看向圆点":Refine?"补充训练  ·  自然注视目标":Step<16?"第一轮  ·  头部不动，只移动眼睛":
            Step<32?"第二轮  ·  自然转头看向目标":"第三轮  ·  保持注视，轻微改变坐姿";
    }}
    // Nonsequential target order reduces correlations with time and slow drift.
    static readonly int[] Order={5,10,0,15,3,12,6,9,1,14,4,11,2,13,7,8};
    public Point Target{get{
        if(Warming)return new Point(.5,.5);
        if(Reviewing){var p=Rows[review[Step]];return new Point(p.X,p.Y);}
        if(Align)return Step==0?new Point(.5,.5):Step==1?new Point(.23,.32):new Point(.77,.68);
        int id=Refine?new[]{4,0,8,6,2,1,7,3,5}[Step]:Order[(Step%16+5*(Step/16))%16];
        int n=Refine?3:4;
        return new Point(.075+.85*(id%n)/(n-1),.085+.83*(id/n)/(n-1));
    }}
    long entered,first,prior;
    readonly List<double[]> buffer=new List<double[]>();
    public Lesson(Personal basis,bool quick=false,bool align=false){Align=align;Quick=quick;Refine=basis!=null;if(Refine)Rows.AddRange(basis.Samples);startRow=Rows.Count;}
    public void Clear(){entered=first=prior=0;buffer.Clear();Fraction=0;}
    public void Tick(EyeFrame f,long t){
        if(Done)return;
        if(f==null||!f.Fresh(t)||!f.Open){
            Clear();Hint=f==null||!f.Fresh(t)?"等待摄像头信号":f.Info+"，请正视屏幕";return;
        }
        if(f.At<=prior)return;
        long at=f.At;
        if(at-prior>200)Clear();
        prior=at;
        if(entered==0)entered=t;
        if(Warming){
            Hint="本点不计入训练";Fraction=Math.Min(1,(t-entered)/1400.0);
            if(Fraction>=1){warmed=Step;Clear();Hint="请注视蓝点";}
            return;
        }
        if(t-entered<(Step%16==0?1150:550)){Hint="看向圆点，等待圆环出现";return;}
        if(first==0)first=t;
        buffer.Add((double[])f.Features.Clone());
        Fraction=Math.Min(1.0,Math.Min((t-first)/720.0,buffer.Count/9.0));
        Hint="正在采集，保持注视";
        if(Fraction<1)return;
        var sample=new double[10];
        for(int i=0;i<10;i++){
            var sorted=buffer.Select(a=>a[i]).OrderBy(a=>a).ToArray();
            sample[i]=sorted[sorted.Length/2];
            if(i<2 && sorted[sorted.Length*4/5]-sorted[sorted.Length/5]>(i==0?.046:.025)){
                buffer.Clear();first=0;Fraction=0;Hint="视线波动较大，请再停留片刻";return;
            }
        }
        var row=new Observation{F=sample,X=Target.X,Y=Target.Y};
        if(Reviewing)Rows[review[Step]]=row;else Rows.Add(row);
        Step++;Clear();Hint="看向下一个圆点";
    }
}
}
