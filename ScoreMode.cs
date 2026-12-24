using System;
using System.Drawing;
using System.Windows.Forms;
partial class Coffee {
    readonly ComboBox mode=new ComboBox();
    readonly NumericUpDown target=new NumericUpDown(),budget=new NumericUpDown();
    readonly Label scoreLine=new Label(),countHint=new Label(),scoreHelp=new Label(),costHint=new Label();
    readonly CheckBox autoClaim=new CheckBox();
    ScoreReader meter;
    int readScore=-1,submittedScore=-1,candidateScore=-1,consistent;
    long candidateAt,awaitingAt=-1;
    int Goal {get{return mode.SelectedIndex==2?((int)budget.Value+3)/4*1000:mode.SelectedIndex==1?(int)target.Value:0;}}
    int SpendLimit {get{return mode.SelectedIndex==2?(int)budget.Value:Goal/1000*4;}}
    static string Points(int n){return n.ToString("#,0",System.Globalization.CultureInfo.InvariantCulture)+"점";}
    void MakeScoreControls(){
        var divider=new Panel();divider.SetBounds(24,189,502,1);divider.BackColor=Color.FromArgb(81,67,62);Controls.Add(divider);
        mode.DropDownStyle=ComboBoxStyle.DropDownList;
        mode.Items.AddRange(new string[]{"일반 · 횟수 제한","목표 점수","일정표 소모량"});
        mode.SetBounds(24,209,158,32);mode.AccessibleName="진행 기준";
        foreach(var box in new[]{count,target,budget}){
            box.SetBounds(196,209,116,32);box.TextAlign=HorizontalAlignment.Center;
            box.ThousandsSeparator=true;box.Font=new Font(Font.FontFamily,11,FontStyle.Bold);
        }
        count.Minimum=0;count.Maximum=100;count.Value=0;count.AccessibleName="토핑 확정 제한";
        target.Minimum=20000;target.Maximum=995000;target.Increment=5000;target.Value=20000;target.ReadOnly=true;
        target.AccessibleName="목표 점수, 5천 점 단위";
        budget.Minimum=2;budget.Maximum=300;budget.Increment=2;budget.Value=80;budget.ReadOnly=true;
        budget.AccessibleName="보상 수령에 사용할 자유 일정표 상한, 두 장 단위";
        autoClaim.Text="목표 도달 시 영업 종료 후 보상 수령";
        autoClaim.Checked=true;autoClaim.ForeColor=Color.Wheat;autoClaim.SetBounds(24,252,485,27);
        Controls.AddRange(new Control[]{mode,count,target,budget,snow,autoClaim});
        LabelAt(countHint,"",211,10,Color.Wheat);countHint.SetBounds(324,211,210,30);
        LabelAt(scoreLine,"",287,11,Color.Aquamarine);
        LabelAt(costHint,"",320,10,Color.Wheat);
        LabelAt(scoreHelp,"",351,9,Color.Silver);
        mode.SelectedIndexChanged+=delegate{ResetScore();RefreshLimits();};
        count.ValueChanged+=delegate{RefreshLimits();};target.ValueChanged+=delegate{RefreshLimits();};
        budget.ValueChanged+=delegate{RefreshLimits();};autoClaim.CheckedChanged+=delegate{RefreshLimits();};
        mode.SelectedIndex=0;
    }
    void RefreshLimits(){
        mode.Enabled=!active;
        count.Visible=mode.SelectedIndex==0;target.Visible=mode.SelectedIndex==1;budget.Visible=mode.SelectedIndex==2;
        count.Enabled=target.Enabled=budget.Enabled=!active;
        autoClaim.Enabled=!active&&Goal>0;
        countHint.Text=Goal==0?(count.Value==0?"0 = 한 판 연속 진행":count.Value+"회 후 정지"):
          (mode.SelectedIndex==1?"점   ·   5,000점 단위":"장   ·   2장 단위");
        if(Goal==0){
          costHint.Text="토핑 확정 횟수로 정지 · 0이면 한 판 연속";
          scoreHelp.Text="목표 점수나 일정표 소모량을 선택하면 자동 수령을 사용할 수 있습니다.";
        }else{
          costHint.Text=autoClaim.Checked?"보상 최대 "+SpendLimit+"장   ·   보유량 안에서 수량 조절":"목표 도달 후 입력만 정지 · 보상은 직접 수령";
          scoreHelp.Text="1,000점당 4장 · 보상 1개당 2장 · 영업 피크 입장 2장 별도";
        }
        UpdateScoreLine();
    }
    void UpdateScoreLine(){
        string label=readScore<0?"현재 점수 대기 중":"현재 "+Points(readScore);
        scoreLine.Text=Goal>0?label+"   /   목표 "+Points(Goal):(readScore<0?"일반 모드":label+"   ·   점수 제한 없음");
    }
    void ResetScore(){
        readScore=submittedScore=candidateScore=-1;
        consistent=0;candidateAt=0;awaitingAt=-1;UpdateScoreLine();
    }
    int ScreenScore(){
        if(meter==null)meter=new ScoreReader();
        return meter.Read(screen);
    }
    void PreviewScore(){
        ResetScore();
        readScore=ScreenScore();UpdateScoreLine();
        if(readScore<0)scoreLine.Text="진행 점수 미인식";
        else if(Goal>0)scoreHelp.Text=readScore>=Goal?"목표 이상 · 실제 진행 시 정지":"목표까지 "+Points(Goal-readScore)+" 남음";
    }
    void ScoreSubmitted(){
        if(Goal<=0)return;
        submittedScore=readScore;
        consistent=0;candidateScore=-1;awaitingAt=-1;
    }
    bool PermitOrder(int points,long ms){
        // Delayed score animation must not authorize an extra order using old points.
        if(Goal==0)return true;
        if(awaitingAt<0){awaitingAt=ms;stage="점수 확인";waitReason="진행 점수 갱신 대기";}
        if(ms-awaitingAt>=5500){
            Stop("점수 확인 지연 · 안전 정지","오류","우측 상단 점수를 확인하세요.");
            detail.Text="우측 상단 점수를 확인하고 원두 화면에서 F8로 재시작하세요.";
            return false;
        }
        if(points<0||points<=submittedScore||points<readScore){
            consistent=0;candidateScore=-1;
            status.Text=points<0?"점수 판독 대기":"주문 점수 갱신 대기";
            detail.Text="우측 상단의 점수가 확인될 때까지 다음 주문을 보류합니다.";
            return false;
        }
        if(points!=candidateScore){candidateScore=points;candidateAt=ms;consistent=0;}
        consistent++;
        int delay=submittedScore<0?35:110;
        if(consistent<2||ms-candidateAt<delay){
            status.Text="점수 확인 중 · "+Points(points);
            detail.Text="점수가 확정되면 다음 주문을 판단합니다.";
            return false;
        }
        if(readScore!=points){
            readScore=points;
            Notice("확인",Points(points)+"  /  목표 "+Points(Goal));TraceRun("score="+points+" target="+Goal+" done="+done);
            UpdateScoreLine();
        }
        awaitingAt=-1;
        if(points>=Goal){
            if(autoClaim.Checked){StartEnding();return false;}
            Stop("목표 도달 · "+Points(points),"완료");
            detail.Text="목표 "+Points(Goal)+" 이상 · 다음 주문 전에 정지했습니다.";
            return false;
        }
        return true;
    }
}