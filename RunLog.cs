using System;
using System.Drawing;
using System.Windows.Forms;
using System.IO;
using System.Text;
using System.Collections.Generic;

partial class Coffee {
    sealed class Entry {
        public string Stamp, Kind, Step, Message;
        public bool Alert {get{return Kind=="오류"||Kind=="지연"||Kind=="재시도";}}
        public string Line {get{return Stamp+"\t"+Kind+"\t"+Step+"\t"+Message;}}
        public override string ToString(){return Stamp+"  ["+Kind+"] "+Step+"  "+Message;}
    }
    sealed class EventList : ListBox {
        public EventList(){SetStyle(ControlStyles.OptimizedDoubleBuffer,true);}
    }
    const int LogLimit=400;
    readonly List<Entry> journal=new List<Entry>();
    readonly EventList eventsView=new EventList();
    readonly Label runStep=new Label(),runReason=new Label(),journalHint=new Label();
    readonly Button showAll=new Button(),showErrors=new Button(),copyLog=new Button();
    readonly Color backdrop=Color.FromArgb(38,32,34), lineColor=Color.FromArgb(84,69,64);
    bool alertsOnly,logUnavailable;
    string stage="시작 대기",waitReason="",lastAction="";
    int alertCount;
    string JournalPath {get{return Path.Combine(Path.GetDirectoryName(timingPath),"activity1011.log");}}
    Color KindColor(string kind){
        if(kind=="오류")return Color.LightSalmon;
        if(kind=="지연"||kind=="재시도")return Color.Wheat;
        if(kind=="확인"||kind=="시작"||kind=="완료")return Color.Aquamarine;
        return Color.FromArgb(210,201,197);
    }
    void MakeJournal(){
        var side=new Panel {BackColor=backdrop};
        side.SetBounds(550,0,424,674);Controls.Add(side);
        var title=new Label{Text="진행 로그",ForeColor=Color.Wheat,Font=new Font(Font.FontFamily,14,FontStyle.Bold)};
        title.SetBounds(18,22,158,34);side.Controls.Add(title);
        var history=new Button();
        var btns=new[]{showAll,showErrors,copyLog,history};
        foreach(var b in btns){
            b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderColor=lineColor;
            b.ForeColor=Color.Linen;b.Cursor=Cursors.Hand;
            side.Controls.Add(b);
        }
        history.Text="기록 열기";history.SetBounds(210,20,94,32);history.Click+=delegate{OpenJournal();};
        copyLog.Text="목록 복사";copyLog.SetBounds(310,20,94,32);
        showAll.SetBounds(20,171,188,34);showErrors.SetBounds(214,171,190,34);
        showAll.Click+=delegate{FilterLog(false);};showErrors.Click+=delegate{FilterLog(true);};
        copyLog.Click+=delegate{
            var text=new StringBuilder();
            foreach(var row in journal)if(!alertsOnly||row.Alert)text.AppendLine(row.ToString());
            if(text.Length==0){journalHint.Text="복사할 기록이 없습니다.";return;}
            try{Clipboard.SetText(text.ToString());journalHint.Text="표시 중인 기록을 복사했습니다.";}
            catch(System.Runtime.InteropServices.ExternalException){journalHint.Text="클립보드를 사용할 수 없습니다. 다시 시도하세요.";}
        };
        var top=new Panel{BackColor=Color.FromArgb(26,22,24)};
        top.SetBounds(20,65,384,93);side.Controls.Add(top);
        runStep.Font=new Font(Font.FontFamily,11,FontStyle.Bold);
        runStep.SetBounds(12,9,360,26);runStep.Text=stage;runStep.ForeColor=Color.Aquamarine;
        runReason.SetBounds(12,38,360,51);runReason.Text="F8로 시작하면 현재 단계와 결과가 표시됩니다.";
        runReason.Font=new Font(Font.FontFamily,9.5f);top.Controls.AddRange(new Control[]{runStep,runReason});
        eventsView.SetBounds(20,216,384,402);eventsView.IntegralHeight=false;
        eventsView.Height=402;eventsView.BorderStyle=BorderStyle.None;eventsView.BackColor=backdrop;
        eventsView.ItemHeight=67;eventsView.DrawMode=DrawMode.OwnerDrawFixed;
        eventsView.AccessibleName="실행 기록";eventsView.DrawItem+=DrawEvent;
        journalHint.SetBounds(20,630,385,32);journalHint.Font=new Font(Font.FontFamily,9);
        journalHint.ForeColor=Color.Silver;side.Controls.AddRange(new Control[]{eventsView,journalHint});
        FilterLog(false);
    }
    void OpenJournal(){
        try{
            if(!File.Exists(JournalPath)){journalHint.Text="저장된 기록이 없습니다.";return;}
            var rows=File.ReadAllLines(JournalPath,Encoding.UTF8);
            using(var window=new Form{Text="SilverCoffee · 저장된 기록",BackColor=backdrop,ForeColor=Color.Linen,
                StartPosition=FormStartPosition.CenterParent,Size=new Size(830,550),MinimumSize=new Size(460,300),Font=Font}){
                var text=new RichTextBox{ReadOnly=true,DetectUrls=false,Dock=DockStyle.Fill,BorderStyle=BorderStyle.None,
                    BackColor=backdrop,ForeColor=Color.Linen,Font=Font,WordWrap=true};
                var filter=new CheckBox{Dock=DockStyle.Top,Text="오류와 지연만 보기",Height=42,Checked=alertsOnly};
                Action display=delegate{
                    var lines=new StringBuilder();
                    for(int i=rows.Length-1;i>=0;i--){
                        var cols=rows[i].Split('\t');
                        if(cols.Length!=4||filter.Checked&&cols[1]!="오류"&&cols[1]!="지연"&&cols[1]!="재시도")continue;
                        lines.AppendLine(cols[0]+"    ["+cols[1]+"]   "+cols[2]+"    "+cols[3]);
                    }
                    text.Text=lines.Length==0?"해당하는 기록이 없습니다.":lines.ToString();
                };
                filter.CheckedChanged+=delegate{display();};display();
                window.Padding=new Padding(15);window.Controls.Add(text);window.Controls.Add(filter);
                window.ShowDialog(this);
            }
        }catch(IOException){journalHint.Text="기록 파일을 읽을 수 없습니다.";}
        catch(UnauthorizedAccessException){journalHint.Text="기록 파일을 읽을 권한이 없습니다.";}
    }
    void DrawEvent(object sender,DrawItemEventArgs e){
        if(e.Index<0||e.Index>=eventsView.Items.Count)return;
        var row=(Entry)eventsView.Items[e.Index];
        Rectangle r=e.Bounds;
        using(var bg=new SolidBrush((e.State&DrawItemState.Selected)!=0?lineColor:backdrop))
            e.Graphics.FillRectangle(bg,r);
        const TextFormatFlags flags=TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis;
        var g=e.Graphics;
        TextRenderer.DrawText(g,row.Stamp,eventsView.Font,new Rectangle(0,r.Y+4,78,22),Color.Silver,flags);
        TextRenderer.DrawText(g,row.Kind,eventsView.Font,new Rectangle(79,r.Y+4,57,22),KindColor(row.Kind),flags);
        TextRenderer.DrawText(g,row.Step,eventsView.Font,new Rectangle(141,r.Y+4,r.Width-144,22),Color.Wheat,flags);
        TextRenderer.DrawText(g,row.Message,journalHint.Font,new Rectangle(0,r.Y+26,r.Width-3,40),Color.Linen,
            TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
        using(var pen=new Pen(lineColor))g.DrawLine(pen,1,r.Bottom-1,r.Width-4,r.Bottom-1);
    }
    void RefreshJournal(){
        showAll.Text="전체  "+journal.Count;
        showErrors.Text="오류 · 지연  "+alertCount;
        showErrors.ForeColor=alertCount>0?Color.LightSalmon:Color.Linen;
        journalHint.Text=logUnavailable?"파일 기록 실패 · 화면에서 목록을 복사하세요.":
            eventsView.Items.Count==0?(alertsOnly?"오류나 지연 기록이 없습니다.":"아직 진행 기록이 없습니다."):
            "최근 "+LogLimit+"건  ·  최신 기록이 위에 표시됩니다.";
    }
    void FilterLog(bool errors){
        alertsOnly=errors;
        showAll.BackColor=errors?backdrop:lineColor;showErrors.BackColor=errors?lineColor:backdrop;
        eventsView.BeginUpdate();
        try{
            eventsView.Items.Clear();
            for(int i=journal.Count-1;i>=0;i--)if(!errors||journal[i].Alert)eventsView.Items.Add(journal[i]);
        }finally{eventsView.EndUpdate();}
        RefreshJournal();
    }
    void Notice(string kind,string message){
        var row=new Entry{Stamp=DateTime.Now.ToString("HH:mm:ss"),Kind=kind,Step=stage,Message=message};
        journal.Add(row);if(row.Alert)alertCount++;
        if(journal.Count>LogLimit){
            Entry first=journal[0];journal.RemoveAt(0);
            if(first.Alert)alertCount--;
            if(!alertsOnly||first.Alert)eventsView.Items.RemoveAt(eventsView.Items.Count-1);
        }
        if(!alertsOnly||row.Alert){
            eventsView.Items.Insert(0,row);eventsView.TopIndex=0;
        }
        runStep.Text=kind+"   ·   "+stage;runStep.ForeColor=KindColor(kind);
        runReason.Text=message;
        // The UI uses a bounded session history. Only explicit game events go to the local log.
        try{
            var file=new FileInfo(JournalPath);
            file.Directory.Create();
            if(file.Exists&&file.Length>1048576){
                string prior=JournalPath+".previous";
                if(File.Exists(prior))File.Replace(JournalPath,prior,null);else File.Move(JournalPath,prior);
            }
            File.AppendAllText(JournalPath,DateTime.Now.ToString("yyyy-MM-dd ") +row.Line+Environment.NewLine,Encoding.UTF8);
            logUnavailable=false;
        }catch(IOException){logUnavailable=true;}catch(UnauthorizedAccessException){logUnavailable=true;}
        RefreshJournal();
    }
    void Step(string name,string text){
        if(stage==name&&waitReason==text)return;
        stage=name;waitReason=text;
        Notice("진행",text);
    }
    void Waiting(string reason){
        if(waitReason==reason)return;
        waitReason=reason;runReason.Text=reason;
    }
    void ActionSent(string message){
        lastAction=message;Notice("입력",message);
    }
    void BeginJournal(){
        status.ForeColor=Color.Aquamarine;stage="시작 확인";lastAction=waitReason="";submitPending=false;
        Notice("시작",mode.Text+"  ·  다음 "+nextInput.Text+"  /  제출 "+submitInput.Text);
    }
    void RecordStop(string reason,string kind,string advice){
        status.ForeColor=kind=="오류"?Color.LightSalmon:Color.Aquamarine;
        string extra=String.IsNullOrEmpty(advice)&&kind=="오류"?waitReason:advice;
        if(kind=="오류"&&lastAction.Length>0)
            reason+="  /  마지막 입력은 "+lastAction.Split(new[]{" · ","  ·  "},StringSplitOptions.None)[0].Trim();
        Notice(kind,reason+(String.IsNullOrEmpty(extra)?"":"  ·  "+extra));
    }
}
