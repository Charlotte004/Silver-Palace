using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

// Only page 1 ("Next") may retry. Never repeat the final order or claim.
internal sealed class NextTransition {
    string order;
    long releasedAt, observedAt;
    bool retried;
    public void Clear() { order=null; observedAt=-1; retried=false; }
    public void Sent(string key,long now) { Clear(); order=key; releasedAt=now; }
    public void Retried(long now) { releasedAt=now; retried=true; observedAt=-1; }
    public bool Waiting { get { return order!=null; } }
    public bool Due(long now,int gap) { return Waiting && !retried && now-releasedAt>=gap; }
    public bool Confirm(string key,long now,int gap) {
        if (!Due(now,gap) || key!=order) { observedAt=-1;return false; }
        if(observedAt<0 || now-observedAt>250) {observedAt=now;return false;}
        return now-observedAt>=35;
    }
    public bool Expired(long now,int gap) { return Waiting && now-releasedAt>=gap+2200; }
}

partial class Coffee {
    readonly NumericUpDown speed=new NumericUpDown(), nextWait=new NumericUpDown(),
        holdTime=new NumericUpDown(), retryGap=new NumericUpDown(), snowGap=new NumericUpDown();
    readonly CheckBox retryNext=new CheckBox();
    readonly Button defaults=new Button();
    readonly Label timingInfo=new Label();
    readonly NextTransition nextStep=new NextTransition();
    readonly string timingPath;
    long selectionReleased=-1;
    bool loadingTiming;
    const string timingHelp="다음이 잘 안 넘어가면 다음 전 대기와 누르는 시간을 늘려 보세요.";
    static int Pace(int delay,int percent) { return (delay*100+percent-1)/percent; }
    int Pace(int delay) { return Pace(delay,(int)speed.Value); }
    bool ReadyForNext(long now) { return selectionReleased<0 || now-selectionReleased>=(int)nextWait.Value; }
    void TimingLabel(string text,int x,int y,int w,Color color) {
        var label=new Label {Text=text, ForeColor=color, TextAlign=ContentAlignment.MiddleLeft};
        label.SetBounds(x,y,w,26);Controls.Add(label);
    }
    void Number(NumericUpDown box,string title,int x,int y,int w,int min,int max,int step,int initial) {
        box.AccessibleName=title;
        box.SetBounds(x,y,w,30);box.Minimum=min;box.Maximum=max;box.Increment=step;
        box.Value=initial;box.TextAlign=HorizontalAlignment.Center;
        box.Font=new Font(Font.FontFamily,11,FontStyle.Bold);
        box.ValueChanged+=TimingChanged;
        Controls.Add(box);
    }
    void MakeTimingControls() {
        loadingTiming=true;
        var divider=new Panel { BackColor=Color.FromArgb(81,67,62) };
        divider.SetBounds(24,381,502,1);Controls.Add(divider);
        TimingLabel("진행 속도",24,393,85,Color.Aquamarine);
        Number(speed,"진행 속도 (%)",111,393,86,25,200,5,100);
        TimingLabel("%   ·   25 ~ 200%   /   기본 100%",206,393,229,Color.Linen);
        defaults.Text="기본값";defaults.FlatStyle=FlatStyle.Flat;
        defaults.ForeColor=Color.Wheat;defaults.BackColor=Color.FromArgb(50,42,41);
        defaults.SetBounds(443,390,83,33);defaults.Click+=delegate{LoadTiming(true);SaveTiming();};
        Controls.Add(defaults);
        TimingLabel("스페이스 간격  (ms)",24,434,188,Color.Aquamarine);
        retryNext.Text="다음 화면이 안 뜨면 한 번 재시도";
        retryNext.SetBounds(253,434,275,26);retryNext.Checked=true;Controls.Add(retryNext);
        string[] names={"다음 전 대기","누르는 시간","재시도 간격","스노우탑 간격"};
        for(int i=0;i<4;i++) TimingLabel(names[i],24+130*i,465,118,Color.Wheat);
        Number(nextWait,names[0]+" (ms)",24,492,112,0,1000,10,80);
        Number(holdTime,names[1]+" (ms)",154,492,112,15,150,5,50);
        Number(retryGap,names[2]+" (ms)",284,492,112,250,2500,50,600);
        Number(snowGap,names[3]+" (ms)",414,492,112,150,1500,25,300);
        timingInfo.SetBounds(24,526,502,28);timingInfo.ForeColor=Color.Silver;
        timingInfo.Font=new Font(Font.FontFamily,9);timingInfo.Text=timingHelp;Controls.Add(timingInfo);
        retryNext.CheckedChanged+=TimingChanged; fast.CheckedChanged+=TimingChanged;
        LoadTiming(false);
    }
    void EnableTiming() {
        defaults.Enabled=retryNext.Enabled=speed.Enabled=holdTime.Enabled=nextWait.Enabled=snowGap.Enabled=!active;
        retryGap.Enabled=!active && retryNext.Checked;
    }
    void TimingChanged(object sender,EventArgs e) {
        if(loadingTiming || active)return;
        EnableTiming();SaveTiming();
    }
    static int Option(Dictionary<string,int> values,string name,int initial,int min,int max) {
        int n;return values.TryGetValue(name,out n) && n>=min && n<=max?n:initial;
    }
    void LoadTiming(bool reset) {
        loadingTiming=true;
        var values=new Dictionary<string,int>();
        if(!reset && File.Exists(timingPath)) {
            try {
                foreach(string line in File.ReadAllLines(timingPath)){
                    var pair=line.Split('='); int n;
                    if(pair.Length==2 && int.TryParse(pair[1],out n))values[pair[0]]=n;
                }
            } catch(IOException){values.Clear();} catch(UnauthorizedAccessException){values.Clear();}
        }
        speed.Value=Option(values,"Speed",100,25,200);
        nextWait.Value=Option(values,"NextDelay",80,0,1000);
        holdTime.Value=Option(values,"Hold",50,15,150);
        retryGap.Value=Option(values,"RetryGap",600,250,2500);
        snowGap.Value=Option(values,"SnowGap",300,150,1500);
        retryNext.Checked=Option(values,"Retry",1,0,1)==1;
        fast.Checked=Option(values,"Fast",1,0,1)==1;
        loadingTiming=false; EnableTiming();
    }
    string TimingValues() {
        return "Speed="+speed.Value+"\nNextDelay="+nextWait.Value+"\nHold="+holdTime.Value+
            "\nRetryGap="+retryGap.Value+"\nSnowGap="+snowGap.Value+"\nRetry="+(retryNext.Checked?1:0)+"\nFast="+(Fast?1:0);
    }
    void SaveTiming() {
        string temp=timingPath+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(timingPath));
            File.WriteAllText(temp,TimingValues());
            if(File.Exists(timingPath))File.Replace(temp,timingPath,null);else File.Move(temp,timingPath);
            timingInfo.ForeColor=Color.Silver;timingInfo.Text="자동 저장됨  ·  진행 속도는 재료 선택과 화면 전환 대기에 적용됩니다.";
        } catch(Exception) {
            timingInfo.ForeColor=Color.LightSalmon;timingInfo.Text="설정을 저장하지 못했습니다. 이번 실행에만 적용됩니다.";
            try { File.Delete(temp); }catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
    static string OrderKey(int bean,int cup,int milk,int syrup,bool top) {
        return bean+"/"+cup+"/"+milk+"/"+syrup+"/"+top;
    }
    string SelectedOrder() {
        int bean=ReadBean(false,followingSecond,false),cup,milk,syr;
        bool top;
        if(bean<0 || bean!=savedBean || !Decode(1,out cup,out milk,out syr,out top) || cup!=savedCup)return null;
        for(int i=0;i<3;i++)
            if(Selected(i,0,true)!=(i==bean) || Selected(i,1,true)!=(i==cup))return null;
        return OrderKey(bean,cup,milk,syr,top);
    }
    void CheckNext(int page) {
        if(!nextStep.Waiting)return;
        if(page==2){ nextStep.Clear();return; }
        int gap=(int)retryGap.Value;
        if(page==1 && nextStep.Expired(Now,gap)){
            Stop("다음 화면 전환 지연 · 입력 중지");
            detail.Text="원두 선택 화면을 확인하고 대기 시간을 늘린 뒤 다시 시작하세요.";
            return;
        }
        if(!retryNext.Checked || !nextStep.Due(Now,gap))return;
        // Use the current screenshot twice across distinct timer ticks. Unknown images reset the check.
        string key=page==1?SelectedOrder():null;
        if(!nextStep.Confirm(key,Now,gap))return;
        if(!SpaceOnce())return;
        nextStep.Retried(Now);
        TraceRun("next retry once gap="+gap);
        status.Text="다음 화면 대기 · 스페이스 1회 재시도";
        until=Now+Pace(Fast?FastPageWait:110);
    }
}
