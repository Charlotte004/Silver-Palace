using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

partial class Coffee {
    DesktopFrames desktop;
    bool fullScreen, triedDesktop, darkCapture, reportedMiss, noUpdate;
    long lastFrameAt;
    string DisplayInfo(){
        return area.Width+"×"+area.Height+(fullScreen?" · 모니터 전체":" · 창 영역")+
            (desktop!=null?" · DXGI":" · 기본 캡처");
    }
    bool CheckArea(){
        return ValidateArea(Screen.FromHandle(game).Bounds,SystemInformation.VirtualScreen);
    }
    bool ValidateArea(Rectangle monitor,Rectangle desktopBounds){
        fullScreen=area==monitor;
        double ratio=area.Height>0?area.Width/(double)area.Height:0;
        wide=Math.Abs(ratio-7.0/3)<.045;
        if(area.Width<870||(!wide&&Math.Abs(ratio-16.0/9)>.025)){
            Stop(area.Width+"×"+area.Height+" · 게임 화면 비율을 확인하세요.","오류",
                "게임을 1600×900 또는 1920×1080 등 16:9로 설정하세요.");
            return false;
        }
        if(!fullScreen&&!desktopBounds.Contains(area)){
            Stop("게임 화면 일부가 모니터 밖에 있습니다.","오류","게임 창 전체가 보이게 옮긴 뒤 F8을 누르세요.");
            return false;
        }
        return true;
    }
    void EndCapture(){
        if(desktop!=null){desktop.Dispose();desktop=null;}
    }
    void ResetCapture(){
        EndCapture();
        darkCapture=triedDesktop=reportedMiss=noUpdate=false;
        lastFrameAt=Now;
    }
    bool TryDesktop(string why){
        if(!fullScreen||triedDesktop||!Safe())return false;
        triedDesktop=true;
        try{
            desktop=new DesktopFrames();
            desktop.Open(area);
            lastFrameAt=Now;
            Notice("확인",why+" · 전체화면 보조 캡처 전환 · "+DisplayInfo());
            TraceRun("dxgi "+DisplayInfo());
            return true;
        }catch(Exception e){
            EndCapture();
            Notice("지연","보조 캡처 사용 불가 · 테두리 없는 창 또는 창모드를 권장합니다.");
            TraceRun("dxgi open "+e.GetType().Name+" "+e.HResult.ToString("X8"));
            return false;
        }
    }
    static bool IsBlackFrame(Bitmap image){
        // Sample the actual frame, never the partially refreshed fast-mode buffer.
        for(int j=1;j<8;j++)for(int i=1;i<12;i++){
            Color c=image.GetPixel(image.Width*i/12,image.Height*j/8);
            if(c.R>12||c.G>12||c.B>12)return false;
        }
        return true;
    }
    string ScreenAdvice(){
        if(darkCapture||desktop!=null&&Now-lastFrameAt>1200)
            return "게임 화면을 캡처하지 못했습니다. 테두리 없는 창이나 창모드에서 다시 시작하세요.";
        if(wide&&lastPage==0)return "21:9에서는 원두 선택 화면에서 F8을 누르세요.";
        return (fullScreen?"창모드에서 ":"")+"기본 UI 배율과 게임 화면 가림 여부를 확인하세요.";
    }
    void ReportMiss(string reason){
        Waiting(reason);
        if(reportedMiss||Now-lastGood<1600)return;
        reportedMiss=true;
        detail.Text=ScreenAdvice();
        Notice("지연",reason+" · "+DisplayInfo()+" · "+detail.Text);
    }
    void BreakObservation(){
        if(noUpdate)return;
        stable=lobbyFrames=firstFrames=toppingFrames=consistent=0;
        ResetGaugeEvidence();
        last="";arrow=-1;candidateScore=-1;
        nextStep.BreakConfirmation();
    }
    bool ReadScreen(){
        noUpdate=false;
        if(!Safe())return false;
        if(desktop!=null){
            try{
                if(!desktop.Read(screen)){
                    // At 30 fps some 15 ms polls have no new frame. Skip the
                    // tick without counting it as a match or losing a fresh one.
                    noUpdate=Now-lastFrameAt<200;
                    if(Now-lastFrameAt>1500)ReportMiss("새 화면 대기 중");
                    return false;
                }
            }catch(Exception e){
                TraceRun("dxgi read "+e.GetType().Name+" "+e.HResult.ToString("X8"));
                EndCapture();
                Notice("지연","보조 캡처가 끊겨 기본 캡처로 복귀합니다.");
                return false;
            }
        }else{
            try{
                using(var g=Graphics.FromImage(screen))g.CopyFromScreen(area.Location,Point.Empty,area.Size);
            }catch(Win32Exception e){
                TraceRun("capture error "+e.NativeErrorCode);
                if(!TryDesktop("기본 캡처 실패"))
                    Stop("게임 화면 캡처 실패","오류","게임을 창모드로 전환한 뒤 다시 시작하세요.");
                return false;
            }
        }
        lastFrameAt=Now;
        if(!Safe())return false;
        darkCapture=IsBlackFrame(screen);
        if(darkCapture){
            if(Now-lastGood>=600)TryDesktop("검은 화면 감지");
            ReportMiss("검은 화면 감지 · 입력 보류");
            return false;
        }
        Normalize(Fast&&!wide);
        // Some exclusive fullscreen sessions return a populated but unrelated
        // desktop. Try a fresh source only before the first game interaction.
        if(fullScreen&&!triedDesktop&&lastPage==0&&!entered&&taps==0&&phase==Ending.None
            &&Now-started>=1100&&Page()==0&&!Lobby()&&TryDesktop("게임 화면 미인식"))return false;
        return true;
    }
}
