using System;
using System.Drawing;

partial class Coffee {
    const int ResumeWindowMs=30000;
    sealed class PendingOrder {
        public string Key, Limits;
        public int ProcessId, Done, Score;
        public IntPtr Window;
        public Rectangle Client;
        public bool Second;
        public long Expires;
    }
    PendingOrder paused;
    int sessionId, toppingFrames;
    bool manualStop;
    long restartAfter;

    bool HandleKeys(){
        bool f=GetAsyncKeyState(119)<0,edge=f&&!wasF8;
        wasF8=f;
        bool emergency=GetAsyncKeyState(120)<0;
        if(emergency||edge&&active){
            if(active){
                manualStop=true;
                try{Stop(emergency?"F9 긴급 정지":"F8 중지","중지");}
                finally{manualStop=false;}
            }else restartAfter=Now+650;
            return true;
        }
        if(!edge||!Enabled)return false;
        // A second press may immediately recheck an interrupted gauge, but
        // must not start another order or spend tickets in the lobby.
        if(Now<restartAfter&&pausedGauge==null){
            restartAfter=Now+650;
            detail.Text="정지 상태입니다. 키를 놓고 1초 뒤 F8을 한 번 누르세요.";
            return true;
        }
        Begin();
        return true;
    }
    string CurrentLimits(){
        return mode.SelectedIndex+"/"+count.Value+"/"+Goal+"/"+SpendLimit+"/"+autoClaim.Checked;
    }
    void RememberOrder(string identity){
        paused=new PendingOrder{
            Key=identity, Limits=CurrentLimits(), ProcessId=sessionId, Window=game,
            Client=area, Second=followingSecond, Done=done, Score=readScore
        };
    }
    bool PauseOrder(string kind){
        if(!manualStop||kind!="중지"||paused==null||
           phase!=Ending.None||submitPending||pendingSnow)return false;
        if(lastPage==0)return CanResume();
        if(lastPage!=1)return false;
        paused.Expires=Now+ResumeWindowMs;
        return true;
    }
    bool CanResume(){
        return paused!=null&&Now<paused.Expires&&paused.Window==game&&paused.ProcessId==sessionId
            &&paused.Client==area&&paused.Limits==CurrentLimits()&&settlementOnly==0
            &&(Goal>0?paused.Score>=0&&paused.Score<Goal:count.Value==0||paused.Done<count.Value);
    }
    void ResetResume(int id){
        sessionId=id;toppingFrames=0;
        if(!CanResume())paused=null;
        quickGaugeOnly=pausedGauge!=null&&Now<restartAfter;
        if(pausedGauge!=null&&(pausedGauge.ProcessId!=id||pausedGauge.Window!=game||settlementOnly!=0))
            pausedGauge=null;
    }
    bool CheckStartingPage(int page){
        if(lastPage!=0||page!=2){toppingFrames=0;return true;}
        // Brief flashes of the menu during a transition are inconclusive.
        if(++toppingFrames<3){stable=0;return false;}
        if(!entered&&CanResume())return true;
        Stop("토핑 화면 · 이어갈 주문 없음","안내",
            "현재 주문을 직접 마치거나 원두 선택으로 돌아간 뒤 F8을 누르세요.");
        return false;
    }
    bool ResumeOrder(string identity,int bean,int cup){
        // This is called only at startup on a confirmed topping panel. Bind the
        // entire recipe, including omitted ingredients, before authorizing input.
        if(!CanResume()||paused.Key!=identity){
            Stop("직전 주문과 달라 이어가기 중지","안내","원두 선택으로 돌아가 F8을 누르세요.");
            return false;
        }
        if(Goal>0){
            int value=ScreenScore();
            if(value<0){stable=0;Waiting("이전 주문 점수 대조 중");return false;}
            if(value!=paused.Score){
                Stop("점수가 달라 이어가기 중지","안내","현재 주문을 확인한 뒤 원두 화면에서 F8을 누르세요.");
                return false;
            }
        }
        pausedGauge=null;done=paused.Done;readScore=paused.Score;UpdateScoreLine();
        savedBean=bean;savedCup=cup;followingSecond=paused.Second;
        trackedOrder=identity;lastPage=1;last="";stable=0;
        lastGood=Now;
        Step("2단계 · 이어가기","직전 주문 일치 · 확정 "+done+"회 유지 · 선택한 토핑 확인 중");
        return true;
    }
}
