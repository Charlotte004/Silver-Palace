using System;
using System.Drawing;
using System.Collections.Generic;
using System.Windows.Forms;
partial class Coffee {
    Ending phase=Ending.None;
    int settlementOnly, remainingRetries;
    bool resuming;
    EndReader endReader;
    int stableEnd, beforeMinus, wallet, maximum, spent, endMisses;
    bool altView;
    string lastEnd;
    long phaseStart, firstEnd;
    readonly Dictionary<int,int> hitIndex=new Dictionary<int,int>();
    static readonly int[] dx={-4,3,0,5,-2,-5,2,4,-3};
    static readonly int[] dy={1,-3,3,0,-4,-1,4,-2,2};
    Point ButtonPoint(int key,Point center,int rx,int ry){
        int step;hitIndex.TryGetValue(key,out step);
        hitIndex[key]=(step+1)%dx.Length;
        return new Point(center.X+dx[step]*rx/5,center.Y+dy[step]*ry/4);
    }
    bool EscapeOnce(){
        if(!Safe()||GetAsyncKeyState(27)<0||GetAsyncKeyState(1)<0)return false;
        try{keybd_event(27,1,0,UIntPtr.Zero);System.Threading.Thread.Sleep(32);}
        finally{keybd_event(27,1,2,UIntPtr.Zero);}
        return Safe();
    }
    bool ClickEnd(Point point,bool minus){
        Point chosen=ButtonPoint(minus?-10:-(int)phase,point,minus?9:20,minus?6:9);
        var p=new Point(area.X+(int)Math.Round(chosen.X*area.Width/(double)endReader.Width),
            area.Y+(int)Math.Round(chosen.Y*area.Height/(double)endReader.Height));
        if(!area.Contains(p)||!PressAt(p))return false;
        try{System.Threading.Thread.Sleep(65);}finally{Release();}
        return Safe();
    }
    void ClearEnd(){
        phase=Ending.None;lastEnd="";stableEnd=beforeMinus=maximum=spent=endMisses=0;wallet=-1;altView=false;
    }
    void StartEnding(){
        ClearEnd();Release();pendingSnow=false;ResetTracking();ResetSnow();
        if(endReader==null)endReader=new EndReader();
        resuming=settlementOnly>0;remainingRetries=2;
        if(resuming){NextPhase(Ending.Menu,"현재 판 종료 화면 확인 중",160);return;}
        NextPhase(Ending.PressEscape,"목표 도달 · "+Points(readScore),0);
        detail.Text="다음 주문 중지 · 영업 종료 준비";
    }
    void NextPhase(Ending next,string label,int delay){
        phase=next;stableEnd=endMisses=0;lastEnd="";phaseStart=Now;until=Now+delay;
        status.Text=label;
        stage=next==Ending.Rewards?"보상 수량":next==Ending.Verify?"수령 확인":"영업 종료";
        waitReason=label;Notice("진행",label);
        TraceRun("phase="+next+" target="+Goal+" limit="+SpendLimit);
    }
    void EndStop(string message,string reason){
        Stop(message,message=="보상 수령 클릭 완료"?"완료":"오류",reason);detail.Text=reason;
    }
    bool StableEnd(string key,int wait){
        if(lastEnd!=key){lastEnd=key;stableEnd=1;firstEnd=Now;return false;}
        return ++stableEnd>=2&&Now-firstEnd>=wait;
    }
    void EndUnknown(){
        stableEnd=0;lastEnd="";
        if(wide&&++endMisses%4==0)altView=!altView;
    }
    static int AllowedCount(int balance,int wanted,int max,int score){
        if(balance<2||wanted<2||max<1||score<1000)return 0;
        return Math.Min(Math.Min(balance/2,wanted/2),Math.Min(max,(score/1000)*2));
    }
    void FinishTick(){
        if(Now<until)return;
        if(phase==Ending.PressEscape){
            if(!EscapeOnce()){EndStop("영업 종료 중지","게임 창과 ESC 키 상태를 확인하세요.");return;}
            ActionSent("Esc · 영업 종료 메뉴 열기");NextPhase(Ending.Menu,"영업 종료 메뉴 확인 중",860);
            detail.Text="영업 종료 항목을 확인하고 있습니다.";return;
        }
        if(Now-phaseStart>(phase==Ending.Summary?20000:13000)){
            if(phase==Ending.Verify)EndStop("수령 후 화면 확인 필요","보상 수령을 한 번 눌렀습니다. 중복 입력하지 않습니다.");
            else EndStop("종료 절차 중지 · 화면 확인 필요","화면 또는 일정표 판독이 불확실해 추가 입력을 중지했습니다.");
            return;
        }
        if(!ReadScreen()){if(!noUpdate){stableEnd=0;lastEnd="";}return;}
        endReader.Load(screen,altView);
        if(!Safe()){Stop("창 전환 또는 정지 요청");return;}
        until=Now+48;
        Point p;
        if(resuming){
            if(endReader.OnRewardScreen(out p))NextPhase(Ending.Rewards,"보상 수량 확인 중",180);
            else if(endReader.Locate(Ending.Summary,out p))NextPhase(Ending.Summary,"경영 점수 결과 대기",180);
            else if(endReader.Locate(Ending.Confirm,out p))NextPhase(Ending.Confirm,"영업 종료 확인창 대기",180);
            else if(!endReader.Locate(Ending.Menu,out p)){EndUnknown();return;}
            resuming=false;return;
        }
        if(phase==Ending.Verify){
            if(endReader.OnRewardScreen(out p)){EndUnknown();return;}
            if(StableEnd("changed",300))EndStop("보상 수령 클릭 완료","일정표 "+spent+"장 소모 요청 · 보상 화면 전환 확인");
            return;
        }
        if(phase==Ending.Rewards){
            RewardReading r;
            if(!endReader.ReadReward(out r)){EndUnknown();return;}
            HandleReward(r);return;
        }
        if(!endReader.Locate(phase,out p)){
            // During the opening animation a menu may be visible before it accepts input.
            // Recheck the previous page, never retry a reward claim.
            if(Now-phaseStart>1600&&remainingRetries>0){
                Ending previous=phase==Ending.Confirm?Ending.Menu:Ending.Confirm;
                if(endReader.Locate(previous,out p)){
                    if(!StableEnd("still-"+previous,260))return;
                    TraceRun("retry "+previous);
                    remainingRetries--;NextPhase(previous,"이전 화면이 유지되어 다시 확인 중",120);return;
                }
            }
            EndUnknown();return;
        }
        if(!StableEnd(phase.ToString(),phase==Ending.Summary?490:100))return;
        TraceRun("button "+phase+" x="+p.X+" y="+p.Y);
        if(!ClickEnd(p,false)){EndStop("종료 입력 중지","클릭 대상이나 게임 창을 확인하세요.");return;}
        ActionSent(phase==Ending.Menu?"영업 종료 클릭":phase==Ending.Confirm?"종료 확인 클릭":"경영 결과 확인");
        if(phase==Ending.Menu){
            NextPhase(Ending.Confirm,"영업 종료 확인창 대기",480);detail.Text="영업 종료 확인 버튼만 선택합니다.";
        }else if(phase==Ending.Confirm){
            NextPhase(Ending.Summary,"경영 점수 결과 대기",460);detail.Text="점수와 주문 수량을 확인한 후 빈 곳을 누릅니다.";
        }else{
            NextPhase(Ending.Rewards,"보상 수량 확인 중",360);detail.Text="일정표 보유량과 실제 소모량을 대조합니다.";
        }
    }
    void HandleReward(RewardReading r){
        if(r.Have<0||r.Have>300||r.Quantity<1||r.Quantity>r.Maximum||r.Maximum>150||r.Cost!=2*r.Quantity){
            EndUnknown();return;
        }
        if(!StableEnd(r.Key,r.Cost<=Math.Min(SpendLimit,r.Have)?190:75))return;
        if(wallet<0){wallet=r.Have;maximum=r.Maximum;}
        if(r.Have!=wallet||maximum!=r.Maximum){
            EndStop("보상 수령 보류","보유량 또는 받을 수 있는 수량이 바뀌었습니다.");return;
        }
        int allowed=AllowedCount(wallet,SpendLimit,maximum,readScore);
        detail.Text=r.ToString();
        if(allowed<1){EndStop("일정표 부족 · 수령 안 함","보상 1개당 일정표 2장이 필요합니다.");return;}
        if(beforeMinus!=0){
            if(r.Quantity==beforeMinus)return;
            if(r.Quantity>beforeMinus){EndStop("보상 수량 확인 필요","감소 후 숫자가 올바르게 갱신되지 않았습니다.");return;}
            beforeMinus=0;
        }
        if(r.Quantity>allowed){
            if(!r.CanSubtract){EndStop("수량 조절 중지","감소 버튼을 확인할 수 없습니다.");return;}
            beforeMinus=r.Quantity;
            TraceRun("minus "+r.Key+" desired="+allowed);
            if(!ClickEnd(r.Minus,true)){Stop("수량 조절 입력 중단");return;}
            ActionSent("보상 수량 감소 · 현재 "+r.Quantity+"개");NextPhase(Ending.Rewards,"보상 수량 조절 · 목표 "+allowed+"개",84);
            return;
        }
        // The game may already have capped the quantity. Never raise it or press retry.
        if(!r.Ready||r.Claim.IsEmpty||r.Cost>SpendLimit||r.Cost>wallet)return;
        spent=r.Cost;
        TraceRun("claim "+r.Key+" max="+allowed);
        if(!ClickEnd(r.Claim,false)){EndStop("수령 입력 중지","게임에서 수령 여부를 확인하세요.");return;}
        ActionSent("보상 "+r.Quantity+"개 수령 요청 · 일정표 "+spent+"장");NextPhase(Ending.Verify,"보상 수령 입력 완료",400);
    }
    bool PreviewEnd(){
        if(endReader==null)endReader=new EndReader();
        endReader.Load(screen);RewardReading r;Point pos;
        if(endReader.ReadReward(out r)){
            status.Text="보상 화면 · "+r.ToString();
            int allowed=Goal>0?AllowedCount(r.Have,SpendLimit,r.Maximum,Goal):0;
            detail.Text=Goal==0?"일반 모드 · 자동 수령 안 함":("예상 수령 "+Math.Min(allowed,r.Quantity)+"개 · 일정표 "+(Math.Min(allowed,r.Quantity)*2)+"장 · 클릭 없음");
            scoreLine.Text="이미지 판독 · 실제 수령 안 함";return true;
        }
        foreach(var step in new[]{Ending.Menu,Ending.Confirm,Ending.Summary}){
            if(!endReader.Locate(step,out pos))continue;
            status.Text=step==Ending.Menu?"일시정지 · 영업 종료":step==Ending.Confirm?"영업 종료 확인창":"영업 종료 결과";
            detail.Text="이미지 판독 · 입력 없음";return true;
        }
        return false;
    }
}
