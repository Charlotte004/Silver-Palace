using System;
using System.Windows.Forms;
using System.Drawing;

partial class Coffee {
    readonly ComboBox nextInput=new ComboBox(), submitInput=new ComboBox();
    bool submitPending, submitDelayed;
    int firstFrames;
    long submittedAt;
    void AddMethod(ComboBox box,string action,int x){
        TimingLabel(action,x,431,50,Color.Aquamarine);
        box.DropDownStyle=ComboBoxStyle.DropDownList;
        box.AccessibleName=action+" 입력 방식";
        box.Items.AddRange(new object[]{"스페이스바","마우스 클릭"});
        box.SetBounds(x+53,432,178,30);box.SelectedIndexChanged+=TimingChanged;
        Controls.Add(box);
    }
    // Only called after Page(), order stability and selection checks. The Next button
    // and the final Submit button occupy the same slot on their respective panels.
    bool PageInput(int page){
        var choice=page==1?nextInput:submitInput;
        if(!Safe()||Page()!=page)return false;
        if(GetAsyncKeyState(32)<0||GetAsyncKeyState(1)<0){
            Waiting("누르고 있는 스페이스바 또는 마우스 버튼을 놓아 주세요.");return false;
        }
        // From this point even an interrupted Submit may have reached the game.
        if(page==2)paused=null;
        if(choice.SelectedIndex==0)return SpaceOnce();
        if(!Down(750,449))return false;
        bool interrupted=false;
        try{
            long end=Now+(int)holdTime.Value;
            while(Now<end){
                System.Threading.Thread.Sleep((int)Math.Max(1,Math.Min(8,end-Now)));
                if(!Safe()){interrupted=true;break;}
            }
        }finally{Release();}
        if(interrupted||!Safe()){Stop("클릭 도중 창 전환 또는 정지 요청","중지");return false;}
        return true;
    }
    void SentSubmit(bool top){
        paused=null;pausedGauge=null;
        submitPending=true;submitDelayed=false;firstFrames=0;submittedAt=Now;
        // A missing topping icon doesn't rule out an actual gauge.
        pendingSnow=false;ResetSnow();ResetTracking();
        stage="2단계 · 제출 확인";
        waitReason=top?"스노우탑 · 불 조절 또는 원두 화면 대기":"불 조절 또는 다음 원두 화면 대기";
        ActionSent("제출 "+submitInput.Text+"  ·  "+waitReason);
        status.Text="제출 입력 전송 · 화면 전환 확인 중";
    }
    void ConfirmSubmit(string proof){
        if(!submitPending)return;
        submitPending=false;done++;ScoreSubmitted();lastGood=Now;
        stage="2단계 · 제출 확인";waitReason="";
        Notice("확인",proof+" 확인  ·  누적 "+done+"회");
    }
    // A missing or fading menu is not success. Do not repeat a potentially
    // irreversible submit. A manual Space can still advance this waiting state.
    bool AwaitSubmit(int page){
        if(!submitPending)return false;
        firstFrames=page==1?firstFrames+1:0;
        if(firstFrames>=2){
            ConfirmSubmit("원두 화면");
            pendingSnow=false;return false;
        }
        if(!submitDelayed&&Now-submittedAt>=Math.Max(1400,(int)retryGap.Value+400)){
            submitDelayed=true;
            string why=page==2?"제출 후 토핑 화면이 그대로입니다.":"제출 후 불 조절 또는 원두 화면을 확인하지 못했습니다.";
            string hint=page==2&&submitInput.SelectedIndex==1?"직접 스페이스바로 넘길 수 있습니다.":"화면을 확인하세요. 자동으로 다시 누르지 않습니다.";
            status.Text="제출 확인 지연 · "+submitInput.Text;
            detail.Text=hint;waitReason=why;Notice("지연",why+" "+hint);
        }
        return true;
    }
}
