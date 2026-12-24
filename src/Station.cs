using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Forms;
using System.IO;
using System.Linq;
using Point=System.Windows.Point;
using KeyEventArgs=System.Windows.Input.KeyEventArgs;
using RectI=System.Drawing.Rectangle;
using Button=System.Windows.Controls.Button;
using Path=System.IO.Path;
namespace HeadPilot {
partial class Desktop {
    Vision camera;
    Sight sight=new Sight();
    Personal model,saved;
    long cameraAt,frameAt;
    bool newFrame,quickPending,alignPending;
    bool imported;
    FullView board,hud;
    Trial trial;
    int trialEvents;
    Controller trialHead;
    EyePointer eye;
    Mix mix;
    Lesson lesson;
    RectI area;
    string screenId;
    long armedEyes,activeAt,lastHUD;
    string[] reports={"","",""};
    bool CameraOn{get{return camera!=null&&camera.Running;}}
    bool Driving{get{return control.Active||(eye!=null&&eye.Active&&trial==null);}}
    bool EyeOK{get{return model!=null&&CameraOn&&sight.Usable(Sensor.Now);}}
    bool IsBusy{get{return Driving||armedAt!=0||armedEyes!=0;}}
    static readonly string[] sourceNames={"耳机头控","独立眼控","眼耳协同"};
    void GetScreen(){
        var screen=Screen.FromHandle(new WindowInteropHelper(win).Handle);
        area=screen.Bounds;screenId=screen.DeviceName;
    }
    bool Fits(Personal m){return m!=null&&m.Matches(o.Camera,screenId,area.Width,area.Height);}
    string ModelName{get{return model==null?"尚未校准":model==saved?"已载入个人模型":model.Baseline!=null?"已三点纠偏":"本次已校准";}}
    void OpenSensor(){
        if(rendering||closing||o.Source==1||sensor!=null||!win.IsLoaded)return;
        try{sensor=new Sensor(o);}catch{Note("请检查 HeadPilot.Sensor.dll 和 PodMotion 后台");}
    }
    void StopSensor(){
        if(sensor!=null){sensor.Dispose();sensor=null;}
        live=new Live();wasReady=false;reference=new Pose();sequence=0;
    }
    void ChangeSource(int value){
        if(board!=null||cal!=null||value==o.Source)return;
        quickPending=false;Pause("");EndPractice();o.Source=value;
        if(value==0)CloseCamera();
        if(value==1)StopSensor();else OpenSensor();
        Changed();Page(current==5?5:0);
        Note(value==0?"仅耳机采样，相机已关闭。":CameraOn?(model==null?"请先完成眼动校准。":"已切换，建议先做精度测试。"):current==5?"点击「打开相机」，再选择一种校准方式。":"点击「打开并校准」启用相机。");
    }
    void CameraSwitch(bool startQuick){
        if(rendering||closing)return;
        Pause("");EndPractice();CloseBoard();
        if(CameraOn){CloseCamera();Page(current);Note("摄像头已关闭，本次校准已清除");return;}
        CloseCamera();GetScreen();cameraAt=Sensor.Now;quickPending=startQuick;
        camera=new Vision(o.Camera);Page(current);Note("启动本地识别中，请正对屏幕。",3000);
    }
    void CloseCamera(){
        alignPending=quickPending=false;
        if(camera!=null)camera.Dispose();
        camera=null;model=null;sight.Reset();frameAt=0;
    }
    void AlignSession(){
        if(rendering||closing||o.Source==0)return;
        GetScreen();
        if(!Fits(saved)){Note("当前屏幕或相机不匹配，请使用 16 点校准。");return;}
        if(CameraOn){StartLesson(3);return;}
        CameraSwitch(true);alignPending=true;
    }
    void Reuse(){
        if(rendering||!CameraOn)return;
        Pause("");EndPractice();GetScreen();
        if(!Fits(saved)){Note("没有与当前相机和屏幕匹配的个人模型。请先训练。");return;}
        quickPending=false;model=saved;sight.Reset();Page(current);Note("已载入上次三轮训练结果，建议先做精度测试。");
    }
    void InitStation(){
        if(rendering)return;
        sight.Strength=o.Steady;
        saved=Personal.Read(Personal.FileName);
        if(saved==null){
            var original=Path.Combine(Path.GetDirectoryName(Options.Home),"HeadPilot21","gaze-v21.xml");
            saved=Personal.Import(original);imported=saved!=null;
        }
        if(saved==null){
            var path=Path.Combine(Path.GetDirectoryName(Options.Home),"HeadPilot2","gaze-v2.xml");
            saved=Personal.Import(path);imported=saved!=null;
        }
        for(int i=0;i<3;i++){
            try{string f=Path.Combine(Options.Home,"test-"+i+".txt");if(File.Exists(f))reports[i]=File.ReadAllText(f);}catch{}
        }
    }
    void ResetAll(string hint){
        Pause(hint);EndPractice();CancelCal();CloseBoard();CloseCamera();
    }
    void ArmEyes(long t){
        if(!EyeOK){Note("请先打开摄像头并完成眼动校准。");return;}
        armedEyes=t;activeAt=0;Note("请看向屏幕中央，停稳后开启眼控。");
    }
    void RunEyes(long t){
        if(board!=null||o.Source!=1)return;
        if(armedEyes!=0){
            if(t-armedEyes>9000||!CameraOn){Pause("未检测到稳定视线，已取消开启。");return;}
            if(!EyeOK || sight.Quiet<140 || (sight.Pos-new Point(.5,.5)).Length>.30 || t-armedEyes<700)return;
            if(!real.BeginEyes(area)){Pause("请把鼠标放到校准屏幕内并松开按键，再按 F8。");return;}
            armedEyes=0;messageTo=0;
            eye=new EyePointer(o,real,area,t,true);
            hud=new FullView(area,true);
            hud.Show();
            eye.OnZoom=hud.Zoom;eye.HideZoom=hud.Unzoom;
        }
        if(eye==null)return;
        if(eye.Zoomed && (hud==null||!hud.ZoomTargetValid)){Pause("活动窗口已变化，已取消放大选点。");return;}
        if(!CameraOn||real.TakenOver()){Pause("相机停止或实体鼠标已接管，已暂停。");return;}
        eye.Check(sight,t,newFrame);
        if(!eye.Active){Pause(eye.State);return;}
        if(t-lastHUD>=30){
            lastHUD=t;
            var a=hud.Art;
            a.DrawCursor=true;
            a.Spot=eye.Zoomed?sight.Pos:new Point((eye.Cursor.X-area.Left)/area.Width,(eye.Cursor.Y-area.Top)/area.Height);
            a.Fraction=eye.Progress;
            a.InvalidateVisual();
        }
    }
    void StopEyes(){
        armedEyes=0;
        if(eye!=null){eye.Stop("已暂停");eye=null;}
        if(hud!=null){var h=hud;hud=null;h.Unzoom();h.Close();}
    }
    void VisionTick(long t){
        newFrame=false;
        if(camera!=null){
            var f=camera.Read();
            if(!camera.Running || (f==null?t-cameraAt>18500:t-f.At>3500)){
                var err=camera.Error??"相机超时，请检查隐私设置或其他应用的占用。";
                if(o.Source==1||lesson!=null||trial!=null) {Pause("");CloseBoard();}
                else if(control.Active)err+="  当前仅耳机控制，F8 可暂停。";
                CloseCamera();Note(err,13000);
                if(!Driving && cal==null)Page(current);
            }else{
                newFrame=sight.Feed(f,model,t);
                if(newFrame)frameAt=t;
                if(quickPending && !win.IsActive){quickPending=false;Note("自动校准已取消，回到窗口后可手动校准。");}
                if(quickPending && board==null&&t-cameraAt>1100&&f!=null&&f.Open&&f.Fresh(t)){
                    quickPending=false;StartLesson(alignPending?3:0);
                }else if(quickPending&&t-cameraAt>25000){quickPending=false;Note("未识别到双眼，调整光线后可手动开始校准。");}
            }
        }
        if(board!=null)TickBoard(t);else RunEyes(t);
    }
    bool PrepareBoard(){
        if(rendering||board!=null||cal!=null)return false;
        Pause("");EndPractice();quickPending=false;GetScreen();
        if(o.Source!=0&&!CameraOn){Note("请先打开摄像头。");return false;}
        if(model!=null&&!Fits(model)){model=null;sight.Reset();}
        if(sight.Face!=null&&!sight.Face.Fresh(Sensor.Now))sight.Reset();
        return true;
    }
    void ShowBoard(){
        var b=board=new FullView(area,false);
        b.Owner=win;
        b.KeyDown+=(s,e)=>{
            if(e.Key==Key.Escape||e.Key==Key.F8){CloseBoard();e.Handled=true;}
            if(e.Key==Key.Space&&trial!=null&&!e.IsRepeat){trial.Clicks++;e.Handled=true;}
        };
        b.Deactivated+=delegate{if(board==b)b.Dispatcher.BeginInvoke(new Action(()=>{if(board==b)CloseBoard();}));};
        b.Closed+=delegate{if(board==b){board=null;ReleaseBoard();}};
        b.Show();b.Activate();b.Focus();
    }
    void StartLesson(int type){
        if(o.Source==0){Note("请先切换至眼控或协同模式");return;}
        if(!PrepareBoard())return;
        if(type>=2&&!Fits(saved)){Note("请先完成三轮训练。");return;}
        lesson=new Lesson(type==2?saved:null,type==0,type==3);
        ShowBoard();TickBoard(Sensor.Now);
    }
    void StartTrial(){
        if(!PrepareBoard())return;
        if(o.Source!=0&&!EyeOK){Note("请先校准眼动，保持眼睛可见。");return;}
        if(o.Source!=1&&!Ready){Note(Advice());return;}
        var t=Sensor.Now;
        var bounds=new RectI(0,0,area.Width,area.Height);
        trial=new Trial(bounds,t);trialEvents=0;activeAt=t;
        var opt=o.TrialCopy();
        if(o.Source==1)eye=new EyePointer(opt,trial,bounds,t,false);
        else{
            trialHead=new Controller(opt,trial);
            if(o.Source==2)trialHead.Guide=new Mix(opt,sight,false).Map;
            trialHead.Start(live.Angles,t,bounds,trial.X,trial.Y);
        }
        ShowBoard();TickBoard(t);
    }
    void ReleaseBoard(){
        if(trialHead!=null)trialHead.Stop("结束测试");
        if(trial!=null)StopEyes();
        trialHead=null;trial=null;lesson=null;
    }
    void CloseBoard(){
        var old=board;board=null;ReleaseBoard();
        if(old!=null)old.Close();
    }
    void TickBoard(long t){
        var b=board;if(b==null)return;
        var a=b.Art;
        if(lesson!=null){
            if(t-cameraAt>10 && b.IsActive)lesson.Tick(sight.Face,t);else lesson.Clear();
            if(lesson.Done){
                var list=lesson.Rows;bool one=lesson.Quick,refine=lesson.Refine;
                if(lesson.Align){
                    var candidate=saved.Correct(list);CloseBoard();
                    if(candidate!=null){model=candidate;sight.Reset();}
                    Page(5);Note(candidate==null?"本次坐姿与训练差异较大，未替换校准。请做 16 点校准。":"三点纠偏完成。建议用 12 点测试检查精度。",12000);
                    return;
                }
                var fitted=Personal.Train(list,o.Camera,screenId,area.Width,area.Height,one);
                if(lesson.Retry(fitted)){a.Title=lesson.Guide;a.Spot=lesson.Target;a.Hint=lesson.Hint;a.Fraction=0;a.InvalidateVisual();return;}
                var prior=lesson.Initial;
                if(prior!=null&&(fitted==null||!Personal.NoRegionalRegression(fitted,prior)||Personal.RegionalScore(fitted)>Personal.RegionalScore(prior)))fitted=prior;
                CloseBoard();
                string msg;
                if(fitted==null)msg="误差太大，未替换旧校准。请改善正面光线，再看一遍圆点。";
                else if(refine&&saved!=null&&fitted.MedianError>saved.MedianError*1.2+5)msg="补充样本使误差增大，已保留原个人模型。";
                else{
                    model=fitted;sight.Reset();msg=(one?"本次校准完成":"已训练个人模型")+"，留出验证：中央 "+fitted.CenterError.ToString("0")+" / 边缘 "+fitted.EdgeError.ToString("0")+" / 四角 "+fitted.CornerError.ToString("0")+" px。"+(fitted.MedianError>Math.Min(area.Width,area.Height)*.085?"误差偏大，建议重测或先用协同模式。":"建议先测试。");
                    if(!one){if(fitted.Save(Personal.FileName)){saved=fitted;imported=false;}else msg="保存失败，本次仍可使用。";}
                }
                Page(5);Note(msg,14000);return;
            }
            a.Title=lesson.Guide;
            a.Hint=lesson.Warming?lesson.Hint:(lesson.Step+1)+" / "+lesson.Length+"     "+lesson.Hint;
            a.Spot=lesson.Target;a.Fraction=lesson.Fraction;a.Footer="自动记录  ·  Esc 或 F8 取消并保留原校准";
        }else if(trial!=null){
            if(o.Source!=1){
                if(!Ready||!trialHead.Active){CloseBoard();Note("耳机信号中断或已暂停，测试结束。");return;}
                if(live.sequence!=sequence)trialHead.Feed(live.Angles,t);else trialHead.CheckTime(t);
            }else{
                eye.Check(sight,t,newFrame);
                if(!eye.Active){CloseBoard();Note("相机或视线中断，已退出测试");return;}
            }
            if(t-activeAt>=44){trial.Record();activeAt=t;}
            if(trial.Clicks!=trialEvents){trialEvents=trial.Clicks;trial.Score(t);}
            if(trial.Complete){
                string result=trial.Summary();reports[o.Source]=result;
                try{Directory.CreateDirectory(Options.Home);File.WriteAllText(Path.Combine(Options.Home,"test-"+o.Source+".txt"),result);}catch{}
                CloseBoard();Page(5);Note(result,10000);return;
            }
            a.Title=sourceNames[o.Source]+"     "+(trial.Total+1)+" / 12     "+(2*trial.Radius)+" px";
            a.Hint=(o.Source==1?"注视停留":"侧倾单击")+"或按空格确认      "+trial.LastResult;
            a.Footer="只移动虚拟光标    ·    Esc / F8 退出";
            a.Task=trial;a.DrawCursor=true;
            a.Spot=new Point(trial.X/(double)area.Width,trial.Y/(double)area.Height);
            a.Fraction=eye!=null?eye.Progress:trialHead.Progress;
        }
        a.InvalidateVisual();
    }
}
}
