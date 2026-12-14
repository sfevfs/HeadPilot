using System;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Diagnostics;
using System.Threading;
using System.Windows;

namespace HeadPilot {
// A short-lived child holds the camera. No bitmap crosses the pipe.
sealed class Vision:IDisposable {
    volatile EyeFrame recent;
    volatile string error;
    volatile bool stopping;
    Process child;
    public bool Running {get{return child!=null && !stopping && error==null;}}
    public string Error {get{return error;}}
    public EyeFrame Read(){return recent;}
    public Vision(int camera){
        try{
            var folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"vision");
            child=new Process{StartInfo=new ProcessStartInfo{
                FileName=Path.Combine(folder,"HeadPilot.Vision.exe"),WorkingDirectory=folder,
                Arguments="--camera "+camera,UseShellExecute=false,CreateNoWindow=true,
                RedirectStandardOutput=true,RedirectStandardInput=true,RedirectStandardError=true
            }};
            child.OutputDataReceived+=(s,e)=>{
                if(stopping)return;
                var line=e.Data;
                if(line==null){if(error==null)error="相机已断开，请重新开启。";return;}
                if(line.StartsWith("E ")){error=Explain(line.Substring(2).Trim());return;}
                if(!line.StartsWith("F "))return;
                try{recent=EyeFrame.Parse(line);}catch{error="视觉数据格式错误，请检查组件版本。";}
            };
            child.ErrorDataReceived+=(s,e)=>{};
            child.Start();child.BeginOutputReadLine();child.BeginErrorReadLine();
        }catch{error="无法启动识别组件，请检查 vision 文件夹。";Dispose();}
    }
    static string Explain(string code){
        switch(code){
            case "engine": case "model": case "init": case "landmarks":return "模型或识别组件不可用，请完整解压 2.0。";
            case "camera":return "找不到所选相机，请检查相机序号。";
            case "80070005":return "访问被拒绝，请在 Windows 设置中允许桌面应用使用摄像头。";
            case "format":return "画面格式不受支持，请尝试另一台相机。";
            default:return "相机异常 "+code+"，请关闭占用相机的软件后重试。";
        }
    }
    public void Dispose(){
        stopping=true;recent=null;
        var c=child;child=null;if(c==null)return;
        try{c.StandardInput.Close();}catch{}
        try{if(!c.WaitForExit(850))c.Kill();}catch{}
        c.Dispose();
    }
}
sealed class EyeFrame {
    public long At;
    public int Count,Width,Height;
    public Point[] Points;
    public bool Good,Left,Right;
    public double[] Features;
    public double L,R,Roll,LeftRatio,RightRatio;
    public string Info="未找到面部";
    public bool Open{get{return Good&&!Left&&!Right;}}
    public bool Fresh(long t){return t>=At && t-At<=260;}
    static double Dot(Vector a,Vector b){return a.X*b.X+a.Y*b.Y;}
    static double Num(string v){
        double d=double.Parse(v,CultureInfo.InvariantCulture);
        if(double.IsNaN(d)||double.IsInfinity(d)||Math.Abs(d)>10)throw new FormatException();return d;
    }
    public static EyeFrame Parse(string line){
        var a=line.Split(' ');var f=new EyeFrame{At=long.Parse(a[1]),Width=int.Parse(a[2]),Height=int.Parse(a[3]),Count=int.Parse(a[4])};
        if(f.Count!=1){f.Info=f.Count>1?"多人入镜，视线已冻结":"未找到面部";return f;}
        if(a.Length!=53 || f.Width<=0||f.Height<=0)throw new FormatException();
        var p=f.Points=new Point[23];
        for(int i=0;i<23;i++)p[i]=new Point(Num(a[5+i*2])*f.Width,Num(a[6+i*2])*f.Height);
        f.L=Num(a[51]);f.R=Num(a[52]);
        var axis=p[7]-p[0];double width=axis.Length;
        double wr=(p[1]-p[0]).Length,wl=(p[7]-p[8]).Length;
        if(Math.Min(wl,wr)<15||width<f.Width*.085){f.Info="请靠近屏幕";return f;}
        axis/=width;var vert=new Vector(-axis.Y,axis.X);
        var center=p[0]+(p[7]-p[0])*.5;
        f.Roll=Math.Atan2(axis.Y,axis.X)*180/Math.PI;
        if(Math.Abs(f.Roll)>36 || width>f.Width*.75 || Math.Abs(wr/wl-1)>.57 ||
            p.Take(14).Any(k=>k.X<1||k.X>=f.Width-1||k.Y<1||k.Y>=f.Height-1)){
            f.Info="请正对屏幕，保持双眼可见";return f;
        }
        f.RightRatio=((p[3]-p[2]).Length+(p[5]-p[4]).Length)/(wr*2);
        f.LeftRatio=((p[10]-p[9]).Length+(p[12]-p[11]).Length)/(wl*2);
        f.Left=f.L>.54||f.LeftRatio<.109;f.Right=f.R>.54||f.RightRatio<.109;
        Vector vr=(p[6]-p[0]-(p[1]-p[0])*.5)/wr;
        Vector vl=(p[13]-p[8]-(p[7]-p[8])*.5)/wl;
        double u=(Dot(vl,axis)+Dot(vr,axis))*.5,v=(Dot(vl,vert)+Dot(vr,vert))*.5;
        if(!f.Left&&!f.Right&&(Math.Abs(u)>.48||Math.Abs(v)>.37||Math.Abs(Dot(vl-vr,vert))>.18)){f.Info="眼部特征不稳定";return f;}
        // Translation, apparent scale, local pose, iris-in-eye coordinates.
        // Roll is removed from the eye coordinate frame before fitting.
        Vector nose=(p[14]-center)/width;
        double eyeHeight=(Dot(p[6]-p[2],vert)/wr+Dot(p[13]-p[9],vert)/wl)*.5;
        f.Features=new[]{u,v,Dot(nose,axis),Dot(nose,vert),center.X/f.Width,center.Y/f.Height,
            width/f.Width,f.Roll/90.0,eyeHeight,(f.LeftRatio+f.RightRatio)*.5};
        f.Good=true;
        f.Info=f.Left&&f.Right?"双眼闭合":f.Left?"左眼闭合":f.Right?"右眼闭合":"双眼可见";
        return f;
    }
}
sealed class Sight {
    public Point Pos; public bool Valid; public long At,Quiet;
    public double Hz;
    public EyeFrame Face;
    long stable;
    Point anchor;
    public int Strength=1;
    readonly AdaptiveGaze filter=new AdaptiveGaze();
    public bool Usable(long t){return Valid && Face!=null && Face.Fresh(t);}
    public void Reset(){At=stable=Quiet=0;Face=null;Valid=false;Hz=0;Pos=new Point(.5,.5);}
    public bool Feed(EyeFrame f,Personal profile,long now){
        if(f==null||!f.Fresh(now)){Valid=false;stable=Quiet=0;return false;}
        if(f.At<=At)return false;
        long dt=f.At-At;
        if(At>0&&dt>0&&dt<450)Hz=Hz==0?1000.0/dt:Hz*.87+130.0/dt;
        Face=f;At=f.At;
        Point next;
        if(!f.Open||profile==null||!profile.Predict(f.Features,out next)){
            stable=Quiet=0;Valid=false;return true;
        }
        bool start=!Valid||dt>190;
        if(start)stable=0;
        Pos=filter.Apply(next,dt,start,Strength);
        if(stable==0 || (Pos-anchor).Length>.035){anchor=Pos;stable=At;}
        Quiet=At-stable;Valid=true;return true;
    }
}
}
