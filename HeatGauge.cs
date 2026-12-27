using System;

partial class Coffee {
    // Read the gauge area in fast mode even when F8 starts on an existing bar.
    // Merely looking for a bar is not evidence of an earlier submission.
    bool WatchGauge { get { return submitPending||pendingSnow||
        (lastPage==0&&!entered&&taps==0&&phase==Ending.None&&settlementOnly==0); } }
    sealed class GaugePause {
        public IntPtr Window;
        public string Limits;
        public int ProcessId, Done, Score, SubmittedScore, Hits, Aim;
        public long LastTap;
        public bool AwaitingSubmit, Locked;
    }
    GaugePause pausedGauge;
    bool quickGaugeOnly;

    void SaveGauge(){
        if(phase!=Ending.None||settlementOnly!=0){pausedGauge=null;return;}
        if(!submitPending&&!pendingSnow)return;
        pausedGauge=new GaugePause {
            Window=game, ProcessId=sessionId, Limits=CurrentLimits(),
            Done=done, Score=readScore, SubmittedScore=submittedScore,
            AwaitingSubmit=submitPending, Hits=hits, Aim=previousAim,
            Locked=locked, LastTap=lastTap
        };
    }
    void BeginGauge(int aim,bool precision=false){
        bool fromF8=lastPage==0;
        if(fromF8){
            // A direct start owns only the gauge. Never send Next or Submit,
            // and do not count a cup submitted outside this run.
            lastPage=2;paused=null;quickGaugeOnly=false;
            ResetTracking();last="";toppingFrames=0;
            if(pausedGauge!=null){
                // Carry over the key lock, but use only new frames for speed.
                hits=pausedGauge.Hits;lastTap=pausedGauge.LastTap;
                locked=pausedGauge.Locked&&Math.Abs(aim-pausedGauge.Aim)<=10;
                if(pausedGauge.Limits==CurrentLimits()){
                    done=pausedGauge.Done;readScore=pausedGauge.Score;
                    submittedScore=pausedGauge.SubmittedScore;
                    submitPending=pausedGauge.AwaitingSubmit;
                    UpdateScoreLine();
                }
            }
        }
        pausedGauge=null;pendingSnow=true;lastGood=Now;
        ConfirmSubmit(precision?"정밀 불 조절":"불 조절 게이지");
        Step(precision?"정밀 불 조절":"불 조절",(fromF8?"F8 이어가기 · 확정 "+done+"회 · ":"")+
            (precision?"회색 기준선 확인":"화살표 중앙 판정 대기"));
        TraceRun("gauge confirmed aim="+aim+" fromF8="+fromF8+" done="+done);
    }
    int observedTarget=-1,observedX=-1;
    long observedFrame=-1;

    void ResetGaugeEvidence(){
        observedTarget=observedX=-1;observedFrame=heatSeen=-1;arrow=-1;
    }

    bool HandleGauge(int page){
        int aim,pos,x,bottom;
        if(page==0&&!heatIssued&&FindPrecisionHeat(out x,out aim,out bottom)){
            observedFrame=-1;arrow=-1;
            StartPrecisionHeat(x,aim,bottom);
            return true;
        }
        heatSeen=-1;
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

        firstFrames=stable=toppingFrames=0;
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
        if(!pendingSnow)BeginGauge(aim);
        status.Text="불 조절 · 중앙 "+aim+" / 화살표 "+pos;
        detail.Text="스페이스 입력 "+hits+"회 · 게이지 종료 대기";
        if(!snow.Checked){
            Stop("불 조절 자동 입력 꺼짐","중지","스노우탑 중앙 스페이스를 켜고 게임 화면에서 F8을 누르세요.");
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
