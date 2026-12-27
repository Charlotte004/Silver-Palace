using System;

partial class Coffee {
    // Waiting for a submission and actively playing its gauge are separate.
    // Both need fresh gauge pixels in fast mode, regardless of the recipe.
    bool WatchGauge { get { return submitPending||pendingSnow; } }
    int observedTarget=-1,observedX=-1;
    long observedFrame=-1;

    void ResetGaugeEvidence(){
        observedTarget=observedX=-1;observedFrame=-1;arrow=-1;
    }

    bool HandleGauge(int page){
        int aim,pos;
        if(page!=0||!Gauge(out aim,out pos)){
            ResetGaugeEvidence();
            if(!pendingSnow)return false; // AwaitSubmit owns the normal two-frame check.
            firstFrames=page==1?firstFrames+1:0;
            if(firstFrames<2){
                Waiting("불 조절 종료 후 원두 화면 확인 중");
                return true;
            }
            pendingSnow=false;firstFrames=0;lastGood=Now;
            Notice("확인","불 조절 종료 · 원두 화면 복귀");
            return false;
        }

        firstFrames=stable=0;
        if(pos<0){
            ResetGaugeEvidence();
            Waiting("불 조절 화살표 확인 중 · 입력 보류");
            return true;
        }
        bool consistentTarget=observedFrame>=0&&captureAt>observedFrame&&captureAt-observedFrame<=250
            &&Math.Abs(aim-observedTarget)<=8&&Math.Abs(ringX-observedX)<=4;
        observedFrame=captureAt;observedTarget=aim;observedX=ringX;
        if(!consistentTarget){
            // Prime the velocity estimate without acting on one isolated image.
            arrow=pos;prevTime=captureAt;previousAim=aim;
            Waiting("불 조절 게이지 재확인 중");
            return true;
        }
        if(!pendingSnow){
            pendingSnow=true;
            ConfirmSubmit("불 조절 게이지");
            Step("불 조절","화살표 중앙 판정 대기");
            TraceRun("gauge confirmed aim="+aim+" pos="+pos+" done="+done);
        }
        status.Text="불 조절 · 중앙 "+aim+" / 화살표 "+pos;
        detail.Text="스페이스 입력 "+hits+"회 · 게이지 종료 대기";
        if(!snow.Checked){
            Stop("불 조절은 직접 진행하세요.","중지","스노우탑 중앙 스페이스 옵션이 꺼져 있습니다.");
            return true;
        }
        Waiting("화살표 중앙 판정 대기");
        if(Timing(aim,pos,Now)){
            if(hits>=8){Stop("불 조절 입력 한도 도달 · 직접 확인하세요.");return true;}
            long when=Now;
            if(Pulse()){
                lastGood=Now;
                ActionSent("중앙 스페이스바 "+hits+"회");
                TraceRun("tap n="+hits+" aim="+aim+" pos="+pos+" delay="+(when-captureAt)+" ring="+Ring());
            }
            checkedAt=Now;
        }else if(Now-checkedAt>=55){
            checkedAt=Now;TraceRun("gauge aim="+aim+" pos="+pos+" ring="+Ring());
        }
        return true;
    }
}
