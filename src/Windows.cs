using System;
using System.IO;
using System.Drawing;
using System.Threading;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows;
using System.Windows.Forms;
using Point=System.Drawing.Point;

namespace HeadPilot {
[StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
struct Live {
    public double yaw,pitch,roll,rate;
    public long sequence,sampleTime;
    public int status,error,left,right,box,service,outputError;
    [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string device;
    public Pose Angles {get{return new Pose(yaw,pitch,roll);}}
    public bool Ready(long t){return status==3 && sequence!=0 && sampleTime>0 && t-sampleTime<=300 && Angles.Valid;}
}
sealed class Sensor : IDisposable {
    const string lib="HeadPilot.Sensor.dll";
    [DllImport(lib,ExactSpelling=true,CallingConvention=CallingConvention.Cdecl)]static extern void hpRead(out Live s);
    [DllImport(lib,ExactSpelling=true,CallingConvention=CallingConvention.Cdecl)]static extern void hpOptions(int rate,int output,int drift);
    [DllImport(lib,ExactSpelling=true,CallingConvention=CallingConvention.Cdecl,CharSet=CharSet.Unicode)]static extern void hpRun(IntPtr stop,string cal,string alias);
    [DllImport("kernel32.dll")]static extern long GetTickCount64();
    public static long Now {get{return GetTickCount64();}}
    readonly ManualResetEvent stop=new ManualResetEvent(false);
    Thread worker;
    public volatile bool Failed;
    public void Configure(Options o){hpOptions(o.Rate,o.Output,o.Drift?1:0);}
    public Sensor(Options o){
        Configure(o);
        string alias=o.Device;
        string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PodMotion","Client","sensor-axes.txt");
        worker=new Thread(new ThreadStart(delegate{
            try {hpRun(stop.SafeWaitHandle.DangerousGetHandle(),path,alias);}
            catch{Failed=true;}
        })){IsBackground=true,Name="PodMotion sampler"};
        worker.Start();
    }
    public Live Read(){Live s;hpRead(out s);if(Failed){s.status=5;s.error=-1;}return s;}
    public void Dispose(){
        stop.Set();
        if(worker.Join(2000)) stop.Dispose();
    }
}
sealed class Hotkeys:IDisposable {
    [DllImport("user32.dll",SetLastError=true)]static extern bool RegisterHotKey(IntPtr h,int id,uint mod,uint key);
    [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr h,int id);
    readonly IntPtr hwnd;
    readonly HwndSource src;
    readonly Action<int> onKey;
    readonly bool[] bound=new bool[12];
    public bool Available {get{return bound[8];}}
    public Hotkeys(Window w,Action<int> action) {
        hwnd=new WindowInteropHelper(w).Handle;
        src=HwndSource.FromHwnd(hwnd);onKey=action;
        src.AddHook(Hook);
        bound[8]=RegisterHotKey(hwnd,208,0x4000,0x77);
    }
    public bool Extra(bool on){
        for(int k=9;k<=11;k++){
            if(on && !bound[k]) {
                bound[k]=RegisterHotKey(hwnd,200+k,0x4000,(uint)(0x6f+k));
                if(!bound[k]){Extra(false);return false;}
            }
            if(!on && bound[k]){UnregisterHotKey(hwnd,200+k);bound[k]=false;}
        }
        return true;
    }
    IntPtr Hook(IntPtr h,int msg,IntPtr wp,IntPtr lp,ref bool handled){
        int key=unchecked((int)wp.ToInt64())-200;
        if(msg==0x0312 && key>=8 && key<=11 && bound[key]){handled=true;onKey(key);}
        return IntPtr.Zero;
    }
    public void Dispose(){
        Extra(false);
        if(bound[8])UnregisterHotKey(hwnd,208);
        src.RemoveHook(Hook);
    }
}
sealed class WindowsMouse:ITarget {
    [StructLayout(LayoutKind.Sequential)]struct MouseInput{
        public int dx,dy;
        public uint data,flags,time;
        public UIntPtr extra;
    }
    [StructLayout(LayoutKind.Sequential)]struct Input {public uint type;public MouseInput mi;}
    [DllImport("user32.dll")]static extern bool GetCursorPos(out Point p);
    [DllImport("user32.dll")]static extern bool SetCursorPos(int x,int y);
    [DllImport("user32.dll")]static extern short GetAsyncKeyState(int code);
    [DllImport("user32.dll",SetLastError=true)]static extern uint SendInput(uint n,Input[] events,int sz);
    static readonly int size=Marshal.SizeOf(typeof(Input));
    public static int Size{get{return size;}}
    Point expected;
    public bool Begin(Controller controller,Pose p,long t){
        if(!GetCursorPos(out expected) || GetAsyncKeyState(1)<0 || GetAsyncKeyState(2)<0)return false;
        controller.Start(p,t,Screen.FromPoint(expected).Bounds,expected.X,expected.Y);
        return controller.Active;
    }
    public bool BeginEyes(Rectangle area){
        return GetCursorPos(out expected)&&area.Contains(expected)&&GetAsyncKeyState(1)>=0&&GetAsyncKeyState(2)>=0;
    }
    public bool TakenOver() {
        Point pos;
        return !GetCursorPos(out pos) || Math.Abs(pos.X-expected.X)>3 || Math.Abs(pos.Y-expected.Y)>3;
    }
    public bool Move(int x,int y){
        if(x==expected.X && y==expected.Y)return true;
        if(!SetCursorPos(x,y))return false;
        expected=new Point(x,y);return true;
    }
    static Input E(uint flags,int data=0){return new Input{mi=new MouseInput{flags=flags,data=unchecked((uint)data)}};}
    public bool Send(InputEvent ev){
        Input[] arr;
        switch(ev){
            case InputEvent.Down: arr=new[]{E(2)};break;
            case InputEvent.Up: arr=new[]{E(4)};break;
            case InputEvent.Right: arr=new[]{E(8),E(16)};break;
            case InputEvent.Middle: arr=new[]{E(32),E(64)};break;
            case InputEvent.Double: arr=new[]{E(2),E(4),E(2),E(4)};break;
            case InputEvent.Left: arr=new[]{E(2),E(4)};break;
            default: arr=new[]{E(2048,ev==InputEvent.WheelUp?120:-120)};break;
        }
        uint n=SendInput((uint)arr.Length,arr,size);
        if(n==arr.Length)return true;
        if(n%2==1 && n<arr.Length)SendInput(1,new[]{arr[n]},size);
        return false;
    }
}
class Practice:ITarget {
    public int X,Y,Events,Scroll;
    public bool Down;
    public InputEvent Last;
    public bool Move(int x,int y){X=x;Y=y;return true;}
    public bool Send(InputEvent ev){
        Last=ev;Events++;
        if(ev==InputEvent.Down)Down=true;
        if(ev==InputEvent.Up)Down=false;
        if(ev==InputEvent.WheelUp)Scroll++;
        if(ev==InputEvent.WheelDown)Scroll--;
        return true;
    }
}
sealed class FivePoint {
    public int Index;
    public Pose[] Marks=new Pose[5];
    Pose still,sum;
    int count;
    long since,after,prev;
    public double Fraction;
    public bool Complete{get{return Index>=5;}}
    public string Guide="";
    public void Update(Pose p,long t){
        if(Complete || t<after || !p.Valid)return;
        Pose v=p.Offset(Marks[0]);
        double[] a={0,-v.Y,v.Y,v.P,-v.P};
        if(Index!=0 && (a[Index]<3.2 || a[Index]>42 || Math.Abs(v.R)>13)) {
            count=0;Fraction=0;Guide=a[Index]<3.2?"向目标轻轻转头，幅度至少 3.2°":"稍微回正一些";return;
        }
        Pose d=p.Offset(still);
        if(count==0 || t-prev>190 || Math.Abs(d.Y)>1.65 || Math.Abs(d.P)>1.65 || Math.Abs(d.R)>2.0) {
            count=0;still=p;since=t;sum=new Pose();
        }
        prev=t;sum.Y+=p.Y;sum.P+=p.P;sum.R+=p.R;count++;
        Fraction=Math.Min(1,(t-since)/780.0);Guide="保持不动，自动记录";
        if(Fraction>=1 && count>=8){
            Marks[Index++]=new Pose(sum.Y/count,sum.P/count,sum.R/count);
            count=0;Fraction=0;after=t+500;Guide="跟随圆点移动头部";
        }
    }
    public void Apply(Options o){
        if(!Complete)return;
        o.West=-Marks[1].Offset(Marks[0]).Y;o.East=Marks[2].Offset(Marks[0]).Y;
        o.North=Marks[3].Offset(Marks[0]).P;o.South=-Marks[4].Offset(Marks[0]).P;
        o.Calibrated=true;
    }
}
}
