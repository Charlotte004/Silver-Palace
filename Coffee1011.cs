using System;
using System.Drawing;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.IO;
using System.Collections.Generic;

[assembly:System.Reflection.AssemblyVersion("1.0.11.0")] [assembly:System.Reflection.AssemblyInformationalVersion("1.0.11")] partial class Coffee:Form {
 [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out int id);
 [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h,out RECT r);
 [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h,ref Point p);
 [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
 [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h,uint flag);
 [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
 [DllImport("user32.dll")] static extern void mouse_event(uint f,uint x,uint y,uint d,UIntPtr extra);
 [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
 struct RECT{public int l,t,w,h;}
 const int W=873,H=491;
 Bitmap screen,im=new Bitmap(W,H);
 IntPtr game;
 Rectangle area;
 Label status=new Label(),detail=new Label();
 CheckBox snow=new CheckBox(),fast=new CheckBox();
 // Keep the original timing available for lower frame rates.
 const int FastCardWait=12, FastPageWait=52, FastEntryWait=260;
 int cardWait=FastCardWait,quickStreak;
 bool awaitingSelection;
 bool Fast { get { return fast.Checked; } }
 NumericUpDown count=new NumericUpDown();
 Timer timer=new Timer();
 bool active,held,wasF8;
 int taps,done,lastPage,stable,arrow=-1;
 long until,started,lastGood,pressed;
 string last="";
 Stopwatch clock=Stopwatch.StartNew();
 long Now{get{return clock.ElapsedMilliseconds;}}
 void LabelAt(Label l,string text,int y,int size,Color c){
 l.Text=text;l.ForeColor=c;l.Font=new Font("Malgun Gothic",size,FontStyle.Bold);
 l.SetBounds(24,y,500,32);Controls.Add(l);}
 public Coffee():this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SilverCoffee","input-timing.ini")){}
 internal Coffee(string preferences){
 timingPath=preferences;
 Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);Text="실버팰리스  ·  커피 공방 1.0.11";AutoScaleMode=AutoScaleMode.None;ClientSize=new Size(974,674);BackColor=Color.FromArgb(31,26,28);
 ForeColor=Color.Linen;Font=new Font("Malgun Gothic",10);FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
 StartPosition=FormStartPosition.CenterScreen;
 LabelAt(new Label(),"COFFEE   /   커피 공방   1.0.11",21,16,Color.Wheat);
 LabelAt(status,"대기 중",69,12,Color.Aquamarine);
 LabelAt(detail,"F8 영업 피크 입장 1회(2장) · 원두 시작 · 불 조절 이어가기",104,10,Color.White);

 snow.Text="스노우탑 중앙 스페이스";snow.Checked=true;snow.SetBounds(24,151,235,30);
 fast.Text="빠른 진행";fast.Checked=true;fast.SetBounds(300,151,210,30);
 fast.ForeColor=Color.Aquamarine;Controls.Add(fast);
 MakeScoreControls();
 MakeJournal();
 MakeTimingControls();
 // Optional startup preset selects a limit but cannot start a run.
 foreach(string arg in Environment.GetCommandLineArgs()){
 int value;
 if(arg.StartsWith("--settle-only=",StringComparison.OrdinalIgnoreCase)&&int.TryParse(arg.Substring("--settle-only=".Length),out value)&&value>0){settlementOnly=value;status.Text="현재 판의 영업 종료만 진행";detail.Text="F8 종료 절차 계속 · 입장과 주문은 실행하지 않음";}
 if(arg.StartsWith("--tickets=",StringComparison.OrdinalIgnoreCase)&&int.TryParse(arg.Substring(10),out value)&&value>=2&&value<=300&&value%2==0){budget.Value=value;mode.SelectedIndex=2;}
 }
 LabelAt(new Label(),"F8 시작 · 이어가기 · 중지    /    F9 긴급 정지",561,12,Color.White);
 LabelAt(new Label(),"16:9  1600×900 · 1920×1080 등  /  21:9  ·  기본 UI 배율",601,10,Color.Wheat);
 LabelAt(new Label(),"PNG를 끌어 놓아 판독 테스트  ·  창 전환 시 중지",633,10,Color.Silver);
 var available=Screen.FromPoint(Cursor.Position).WorkingArea;
 if(Width>available.Width||Height>available.Height){
    AutoScrollMinSize=new Size(974,674);AutoScroll=true;
    Size=new Size(Math.Min(Width+18,available.Width),Math.Min(Height+18,available.Height));
 }
 AllowDrop=true;
 DragEnter+=delegate(object o,DragEventArgs e){if(!active&&e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
 DragDrop+=delegate(object o,DragEventArgs e){
 if(active)return;
 status.ForeColor=Color.Aquamarine;ResetScore();RefreshLimits();
 try{
 string path=((string[])e.Data.GetData(DataFormats.FileDrop))[0];
 using(var src=new Bitmap(path)){
 double ratio=(double)src.Width/src.Height;
 if(src.Width<870&&ratio>1.68&&ratio<1.87&&TryOrderStrip(src))return;
 wide=Math.Abs(ratio-7.0/3)<.045;
 if(!wide&&Math.Abs(ratio-16.0/9)>.025){status.Text="16:9 또는 21:9 게임 화면이 필요합니다.";return;}
 if(screen!=null)screen.Dispose();screen=new Bitmap(src);}
 Normalize();PreviewScore();if(Lobby()){status.Text="영업 피크 · 제조 시작 인식";detail.Text="이미지 확인 완료 · 클릭 없음";return;}int aim,pos;
 int heatCenter,heatBase;
 if(Page()==0&&FindPrecisionHeat(out heatCenter,out aim,out heatBase)){
    status.Text="정밀 불 조절 · 회색 기준선 인식";detail.Text="채움 방식 · 실제 입력 없음 · 게임 화면에서 F8";return;}
 if(Gauge(out aim,out pos)){status.Text="게이지 · 목표 "+aim+" / 현재 "+pos;detail.Text="스크린샷 분석 완료";return;}
 int page=Page(),bean=Bean(),cup,milk,syr;bool top;
 if(page<1||bean<0){if(PreviewEnd())return;status.Text="주문표 또는 재료 패널을 찾지 못했습니다.";detail.Text="게임 영역만 캡처한 원본을 넣어 주세요.";return;}
 savedCup=-1;
 
 if(!Decode(page,out cup,out milk,out syr,out top)){status.Text="판독 보류";detail.Text="아이콘 확인 필요";return;}
 status.Text="이미지 확인 · "+(rowY>130?"둘째 줄 · ":"")+page+"단계 · "+beans[bean];
 detail.Text=page==1&&rowY<=130?"컵 크기  "+NameOf(cups,cup):"컵 "+NameOf(cups,cup)+" · "+NameOf(basic,milk)+" · "+NameOf(syrups,syr)+(top?" · 스노우탑":"");
 }catch(Exception){status.Text="파일을 읽지 못했습니다.";detail.Text="게임 화면 PNG를 확인하세요.";}
 finally{stage="이미지 판독";Notice(status.Text.Contains("못했")||status.Text.Contains("필요")||status.Text.Contains("보류")?"오류":"확인",status.Text+" · "+detail.Text);}
 };
 timer.Interval=15;timer.Tick+=Tick;timer.Start();FormClosing+=delegate{timer.Stop();if(active)Stop("프로그램 종료","중지");else Release();};
 FormClosed+=delegate{timer.Dispose();if(screen!=null)screen.Dispose();im.Dispose();orders.Dispose();withGauge.Dispose();if(endReader!=null)endReader.Dispose();};
 }
 void Release(){ReleaseHeat();if(held){mouse_event(4,0,0,0,UIntPtr.Zero);held=false;}}
 void Stop(string msg,string kind="오류",string advice=""){
 Release();
 if(active){
    EndCapture();
    restartAfter=Now+650;
    if(kind=="완료")pausedGauge=null;else SaveGauge();
    if(pendingSnow&&advice.Length==0&&kind=="중지")advice="불 조절 화면에서 F8을 눌러 이어갈 수 있습니다.";
    if(!PauseOrder(kind))paused=null;
    else if(advice.Length==0)advice="같은 토핑 화면에서 "+Math.Max(1,(paused.Expires-Now+999)/1000)+"초 안에 F8로 이어갈 수 있습니다.";
 }
 if(active)TraceRun("stop "+msg+" stage="+stage+" action="+lastAction+" done="+done);
 active=false;submitPending=false;ClearEnd();nextStep.Clear();EnableTiming();
 status.Text=msg;fast.Enabled=snow.Enabled=true;RefreshLimits();
 detail.Text=advice.Length>0?advice:stage+"  ·  "+(kind=="오류"?"오른쪽 오류 기록을 확인하세요.":"확정 "+done+"회");
 RecordStop(msg,kind,advice);
 }
 Rectangle BoundsOfGame(){
 RECT r;Point p=new Point();if(!GetClientRect(game,out r)||!ClientToScreen(game,ref p))return Rectangle.Empty;
 return new Rectangle(p.X,p.Y,r.w,r.h);}
 bool entered;
 int lobbyFrames;
 bool Lobby(){
 if(wide||N(144,46,87,19,White)<1080||N(36,47,85,18,Dark)<1220)return false;
 if(N(575,97,102,27,White)<175||N(16,19,75,22,White)<80)return false;
 if(N(654,417,183,22,c=>c.R>185&&c.G>158&&c.B>92&&c.R>=c.B)<3060)return false;
 return N(724,421,47,13,c=>c.R<152&&c.G<148&&c.B<135)>19&&N(801,137,23,15,White)>15&&N(577,282,47,46,c=>c.B>124&&c.B>c.R+12)>180;
 }
 bool CanEnter(bool match){
 if(!match){lobbyFrames=0;return false;}
 if(entered||++lobbyFrames<4)return false;
 entered=true;return true;}
 bool LimitReached(int page){return Goal==0&&page==1&&count.Value>0&&done>=count.Value;} void Begin(){ BeginJournal();if(Process.GetProcessesByName("SilverCoffee-1.0.0").Length>0||Process.GetProcessesByName("SilverCoffee-1.0.2").Length>0||Process.GetProcessesByName("SilverCoffee-1.0.3").Length>0||Process.GetProcessesByName("SilverCoffee-1.0.4").Length>0||Process.GetProcessesByName("SilverCoffee-1.0.5").Length>0||Process.GetProcessesByName("SilverCoffee-1.0.6").Length>0||Process.GetProcessesByName("SilverCoffee-1.0.7").Length>0||Process.GetProcessesByName("SilverCoffee-1.0.8").Length>0||Process.GetProcessesByName("SilverCoffee-1.0.9").Length>0||Process.GetProcessesByName("SilverCoffee-1.0.10").Length>0||Process.GetProcessesByName("SilverCoffee-1.0.11").Length>1||Process.GetProcessesByName("SilverCoffee-0.002").Length>0||Process.GetProcessesByName("SilverCoffee-0.001").Length>0||Process.GetProcessesByName("SilverCoffee-v4").Length>0||Process.GetProcessesByName("SilverCoffee-v5").Length>0){Stop("기존 매크로를 종료한 뒤 다시 시작하세요.");return;}
 ValidateChildren();
 game=GetForegroundWindow();int id;GetWindowThreadProcessId(game,out id);
 using(var p=Process.GetProcessById(id)){
 if(!p.ProcessName.Equals("SilverPalaceClient-Win64-Shipping",StringComparison.OrdinalIgnoreCase)){
 Stop("실버팰리스 게임 창에서 시작하세요.");return;}}
 area=BoundsOfGame();
 if(!CheckArea())return;
 StartSession(id);
 }
 void StartSession(int id){
 ResetCapture();
 nextStep.Clear();selectionReleased=-1;
 ResetTracking();entered=false;lobbyFrames=0;priorRow=-1;priorTap=checkedAt=0;
 cardWait=FastCardWait;quickStreak=0;awaitingSelection=false;
 savedCup=savedBean=-1;
 ResetResume(id);firstFrames=0;
 if(screen!=null)screen.Dispose();screen=new Bitmap(area.Width,area.Height,System.Drawing.Imaging.PixelFormat.Format32bppRgb);
 ClearEnd();ResetScore();StartLog();ResetSnow();pendingSnow=false;active=true;fast.Enabled=snow.Enabled=false;EnableTiming();RefreshLimits();taps=done=stable=lastPage=0;arrow=-1;last="";started=lastGood=Now;until=Now;
 if(settlementOnly>0){
   if(Goal<=0||settlementOnly<Goal||!autoClaim.Checked){Stop("이어서 수령할 점수와 한도를 확인하세요.");return;}
   readScore=settlementOnly;UpdateScoreLine();StartEnding();return;
 }
 Step("화면 확인",quickGaugeOnly?"불 조절 게이지 확인 중":paused!=null?"직전 주문과 토핑 화면 대조 중":"제조 시작 · 원두 선택 · 불 조절 화면 대기");
 status.Text="화면 확인 중";detail.Text=DisplayInfo();
 Notice("확인",detail.Text);TraceRun(detail.Text);
 }
 bool Safe(){return active&&GetForegroundWindow()==game&&area==BoundsOfGame()&&GetAsyncKeyState(120)>=0;}
 bool Down(int x,int y){
 int buttonId=y*1000+x;bool submit=y==449||y==428;
 if(wide){if(y==449){x=759;y=366;}else if(x==736){x=754;y=339;}else{x=690+(int)Math.Round((x-685)*1.07);y=129+(int)Math.Round((y-122)*1.07);}} Point p=new Point(area.X+(int)(area.Width*x/(double)W),area.Y+(int)(area.Height*y/(wide?374.0:H)));
 p=ButtonPoint(buttonId,p,Math.Max(2,area.Width*(submit?14:7)/W),Math.Max(2,area.Width*(submit?3:6)/W));
 return PressAt(p);}
 bool PressAt(Point p){
 if(!area.Contains(p)||!Safe()||GetAncestor(WindowFromPoint(p),2)!=game||GetAsyncKeyState(1)<0||!SetCursorPos(p.X,p.Y)||!Safe()){Stop("클릭 대상 확인 실패");return false;}
 if(phase!=Ending.None){
  System.Threading.Thread.Sleep(92);
  if(!Safe()||GetAncestor(WindowFromPoint(p),2)!=game||GetAsyncKeyState(1)<0||!SetCursorPos(p.X,p.Y))return false;
 }
 held=true;pressed=Now;mouse_event(2,0,0,0,UIntPtr.Zero);return true;}
 bool TapCard(int x,int y){if(!Down(x,y))return false;try{System.Threading.Thread.Sleep(24);}finally{Release();}return Safe();}
 // Keep the original full-frame transform (and pixel alignment), but clip
 // drawing to the order, menu, lobby and optional gauge read areas.
 static Region DetectionAreas(bool gauge){
 var r=new Region(new Rectangle(10,15,230,55));
 r.Union(new Rectangle(15,95,240,135));
 r.Union(new Rectangle(638,78,216,249));
 r.Union(new Rectangle(568,90,116,41));
 r.Union(new Rectangle(571,277,62,56));
 r.Union(new Rectangle(646,412,200,32));
 if(gauge){r.Union(new Rectangle(515,29,182,439));r.Union(new Rectangle(725,353,122,117));}
 return r;
 }
 readonly Region orders=DetectionAreas(false),withGauge=DetectionAreas(true);
 void Normalize(bool clipped=false){
 using(var g=Graphics.FromImage(im)){g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.Bilinear;if(!wide){
 if(clipped)g.Clip=WatchGauge?withGauge:orders;
 g.DrawImage(screen,0,0,W,H);
 }else{g.Clear(Color.Gray);Map(g,14,95,281,135,39.48,100);Map(g,640,60,215,281,642,63);Map(g,551,120,72,249,560,77);Map(g,700,340,80,48,716,293);}}ReadPixels();}
 void Map(Graphics g,int x,int y,int w,int h,double u,double v){g.DrawImage(screen,new Rectangle(x,y,w,h),(float)(u*screen.Width/873.0),(float)(v*screen.Height/374.0),(float)(w*1.07*screen.Width/873.0),(float)(h*1.07*screen.Height/374.0),GraphicsUnit.Pixel);} int N(int x,int y,int w,int h,Func<Color,bool> test){
 int n=0;for(int j=y;j<y+h;j++)for(int i=x;i<x+w;i++)if(test(Pixel(i,j)))n++;return n;}
 static bool White(Color c){return c.R>149&&c.G>148&&c.B>134;}
 static bool Gold(Color c){return c.R>182&&c.G>153&&c.B<c.R-22&&c.G>c.B+9;}
 static bool Dark(Color c){return c.R<87&&c.G<87&&c.B<87;}
 static bool Brown(Color c){return c.R>86&&c.R>c.G+29&&c.G>c.B+7;}
 static bool Blue(Color c){return c.B>87&&c.B>c.R+21&&c.G>c.R+7;}
 bool wide;
 int savedCup=-1,savedBean=-1;
 bool Selected(int col,int row,bool beansPage){
 int x=697+66*col,y=94+103*row;
 if(N(x,y,17,17,Gold)<=18)return false;
 // The gold wrapper can overlap the lower left corner of an empty radio button.
 return !beansPage||row!=0||N(x+5,y+3,9,10,Gold)>=5;}
 // Learn from the first verified frame after each click. A slow UI can use
 // up to the original wait. Never send a second click just to speed it up.
 void ObserveSelection(int[] choices,bool beansPage){
 if(!awaitingSelection||priorRow<0)return;
 awaitingSelection=false;
 int col=choices[priorRow];
 if(col<0)return;
 if(!Selected(col,priorRow,beansPage)){
   quickStreak=0;
   cardWait=Math.Min(60,cardWait+15);
 }else if(++quickStreak>=8){
   quickStreak=0;
   cardWait=Math.Max(FastCardWait,cardWait-5);
 }
 }
 int Page(){
 if(N(649,270,185,12,Dark)<1500||N(653,84,190,6,Dark)<680)return 0;
 int n=0;
 for(int i=0;i<3;i++)for(int j=0;j<2;j++)if(N(661+66*i,150+j*103,47,13,White)>122)n++;
 if(n<5)return 0;
 if(N(677,102,22,40,c=>c.R>130&&c.R>c.G+34&&c.G>c.B+16)>55 &&
 N(738,102,29,40,Blue)>50)return 1;
 if(N(675,106,19,35,White)>64&&N(733,111,38,21,White)>94)return 2;
 return 0;}
 int rowY;
 static readonly byte[] refs=Convert.FromBase64String("HBwcHRwdHh0eHh8e7uTB8+XD6qA98LRULiwqEBETEBETGxwbHBwcISAh7N2w8ua+8q1FynYk979Z17uARUU2EBETGxwbISAhHBwc/+Of3487xWUQ0XMZkGAn2Lh8NhYEJycnGxsbIyQjHRwd9a9QVwAAWQYAWwoA+Mds6MiVKA8AJCQkHh0eHBwcGxsb46Zn75s68ahE234p46pkhFkkOBgAHRwdJSYlHh0eGxwb555c3Xgiym0h13Yk545Bxng/aj0bIB8gGhwaHBwcHh0e76FK13IlxWglyGwejUcW0nkvRRUAIB8gGxsbHRwdGxwb//HN///0xGMUqlIOjk0d1nMmVCIBGRgZzMCgISEhOiIM58d1zGMbxGMcoEwQczcMyGYiazYUIiIiGxob1K97LSggrW4yey4AgjoITgwAgUMUsFYhGgMAGxsbHBscGxsb1b6dISAhJSUlHB0cyHA7UxcAazUVFhYWIyMjHBwcHRwdHh0eHh8eqcTvXYHBW4a+9vj+LjM7EBETEBETGxwbHBwcISAhHh0eeqDYRGqrACNkzNjoEzNrQUI4EBETGxwbISAhHBwcfJ7bx93/M1meJkqNwtPrRWejHB4cJycnGxsbIyQjHRwd2ej+KU+TSG+zK06RPmGgJUN/Ag8mJCQkHh0eHBwcGxsbRWuwTXO32u7/+P//////X4O/CRcyISAhJSYlHh0eGxwbXoTH////OV2hjqfXL0+PaojCBBxGISAhGhwaHBwcHh0eVHe3HUOFDyxiHjx5JEJ8GzRlFSxXIB8gGxsbHRwdGxwbTG2q4eby6O34xc7eEStXBhhBBRhBGRgZ7s6rIyMjRy0UzOf/yM7ezc7eZ2+FBB1HDSFNABY2IiIiGxobv5ZtICEgSWWUK0p7NE9/q7G8JD9yCSJNJztoGhoaHBscGBgY1sS6ISAhJiYmHB0ceZzMLUp6ABA8FhYWISAhHBwcHRwdHh0eHh8eISAhISIhIyQjJiYmKSkpEBETEBETGxwbHBwcISAhHh0eHyYA8PDtu7uz2dbRa3VFQUI4EBETGxwbISAhHBwc2+C/m6Vy9PTx9/Pv5eTd8evaTVobJycnGxsbIyQjHRwdg4tZpa6E9PX06uji6unjKjAEhIpaIiIiHh0eHBwcFxcXp7GG4+Xg6OXf393WSlEpmZ97FRcGDRIAJSYlHh0eGxwb0tO50s/Dr6SV4NrRn6Z/jpdhEhMBCg0BGhwaHBwcHh0ewsan3NXM3NjTt7Wvmph2KS0WIykQCAwAGxsbHRwdGxwbt7ubxsO9t7ivo6Obmph3XWZDEBUCCw0Cwal/Hh4eGRkZtbWWubewtqubtbWtiYprLTUWHiQQBQcAGxobu5ZjLyYafoheR0soMzkZiIloSEgrPD8eHCAMDxMEHBscFRUVGBQIIB8gJycnIiMia3ZKJioPVls1FRUVIiIiHBwcHRwdHh0eHh8eISAhISIhIyQjJiYmKSkpEBETEBETGxwbHBwcISAhHh0eHh8eISEhIyMjIyQjJiYmRUU2EBETGxwbISAhHBwcMzAvpqqxISAhISIhISEhIyMjIyUjJycnGxsbIyQjHRwdKywuOjk6Ozk7SklKR0hJICAgIiIiJCQkHh0eHBwcGxsbDQkOf36IDwwJISQhYWejIiEiISEhISAhJSYlHh0eGxwbFREOmJedCQUFEw4KgYm+IiEiHx4fISAhGhwaHBwcHh0ewL+/8+7sIyMpAQAAlZzMHR0dLy4vIB8gGxsbHRwdGxwbLCYj7OfkjYeNCwcDLClAHh8eHx4fHh0eHR0dJycnGxsbHh0eKysTAAEAf3dvIB0WGxsbGx0bHx8fGhkaGRgZIyQjGxsbGxobFhYWFxcXGhoaGx4bGxsbGxsbGhoaGxsbHRwdGhkaIyMjIyQjHx4fHBscHh0eGxsbIiIiHBwcHRwdHh0eHh8eISAhISIhIyQjJiYmKSkpEBETEBETGxwbHBwcISAhHh0eWVBQNTMsVldYIyQjJiYmQUI4EBETGxwbISAhHBwcHh0ed3h3R0I6cWlmHBwcIyMjIyUjJycnGxsbIyQjHRwdGx0be3t7FxILQikmISAhIyMjIiIiJCQkHh0eHBwcGxsbHRwdysjKcW9tgUpSHx8fKSgpISEhISAhJSYlHh0eGxwbPjItxcfIAgICMxkSqqayISAhHx4fISAhGhwaHBwcHh0eHwAAxcTGDA8THRQVsaC6Hh4eLy4vIB8gGxsbHRwdGxwbrba6v8HCeFE9AQUBpCwSGRoZHx4fHh0eHR0dJycnGxsbFwAAGx8bEQYDJRENKx4aGBgYGx0bHx8fGhkaGRgZIyQjGxsbFgwKGQ4LLhsXFhYWGx4bGxsbGxsbGhoaGxsbHRwdGhkaHBwcIhsaGBcYGBgYHh0eGxsbIiIiHBwcHRwdHh0eMzU4Hx4gICAgISEhHB4kKSkpEBETEBETGxwbHBwc////Q0NDPD08ODYzHx8gSTYvtqirQUI4EBETGxwbISAhbWZpz9HS7uDhcUM1spOAoYiGYV5hIyUjJycnGxsbIyQjzWhB9NrTz9HRFwYHYFlV4sm+0cHGHh4eJCQkHh0eHh0dJwkAwsTC8/DvGRcj6cm9IgkFdSwUGhYSISAhJSYlHh0eGQkErqins7SzHh4iCAMCGggFMiMdFxcXISAhGhwaHBwcn3RjFgwT6ejmEQ4OtqrAcWlnEQcGJyYnIB8gGxsbHRwdOCo4HhkYHRcWGAwIEgMDQS8sGwwFHx4fHh0eHR0dJycnGRkZLiAddnRuEwwLEAQIPTAvFRMSGx0bHx8fGhkaGRgZIyQjUEVE////VUQ+SUE9V1RYFhgWGxsbGxsbGhoaGxsbHRwdtop0RUZFMDAwIx8dm4R3GxobGxsbIiIiGxwbGxwbHh0eICAge4GHHyIf3t/eJCQkKCgoEBETEBETHhweHhweISAhHh4ekpaSfHx8////HBwcJiYmEBASEBASGxwbISAhHh0eHRwdxdDQgoOC6u3xICIgIyMjJCQkIyUjGxwbJSUlGxsbgYGIfX5+xcO/rqynISIhISAhIyMjJCQkGx0bGxsbGxsbHR4d5+bf/fz32NnYERIRISAhISAhISIhHBscGxsbGxsbGhoa////AAsg9/LvFiVEHx4fJCYkISAhHRwdHh0eGxsbEBgoZ2p16OfjKCw7AB8sFRcVIiMiHx4fGRsZGRwZGRoZr8HB6Ofkk5ic7OvpwcjWHRwdHR0dHh4eHR0dHh0eHRwdAAwg////3NvWvLy/BQUFHRwdHh0eIB8gIB8gHh0eKioq4+vq1dXS2NfS5+fms7i5GhkaHRwdGBcYHh0eHBwcHRwdvL21wsS90dHL3t/etba1FhYWHh0eIyMjGxwbGxwbHh0eICAgISAhISIhIyMjJiYmKCgoEBETEBETHhweHhweISAhHh4eHh4eISAhISIhIyMjJiYmEBASEBASGxwbISAhHh0eHRwd4OD3s7zWISAhrbfVIyMjJCQkIyUjGxwbJSUl4+v5////iq8igJ4FZ4geu73V7OTj2d/rJCQkHR8dyNXvrdb6yNXt7+//////or7Zcou3h4mxg4yyztbk3uby7PX/7vT/6/L9pLff////q7nf1dztkY2pmKDCqrPKx9Pjhbrv6+77yMjd9fn+////ZH+8VmqXUm2euLPBqLnUFxkXo7PQrbrS5u/6tsLay83dkqPEtb7NsL/TGhoaGRkZHR0dHBscFxYXBQoWzNPTFSQ7AQwcmKzOGBgYHh0eIB8gIB8gHh0eKioqFBQUGhsaFRQVHBwcGBkYHh0eHRwdGBcYHh0eHBwcHRwdHRwdHBwcHR0dHBwcHBwcGxsbHh0eIyMjGxwbGxwbHh0eICAgISAhVlhhTk5OIyMjNzY3EBETEBETHhweHhweISAhHh4e////YV5h6+jsiIeILy8vEBASEBAS+Onj////+fT8Ghka////f4SXlJWoKCooIyMj2dzeICIgjw8AHx8fbG2NFhYX/v7+JB8f/Pj4JSYlKCcoHh4eJCQkvD8bGxsbGxsbHh8e/v7+ZwAASSgqHR4d7ujqIB8gISIhGxobjDAdGxsbHBsc/v3+////ug0KvaKcopykHyEfISAhHRwdGhkaGxsbysrJ8/Pzcm5wvQQAppKWLCI+JCUkHx4fGRsZGRwZ////nZudp6mwb2lv1s3WbWx1sKu+HR0dHh4eHR0dHh0e//vy2dfXc3V7//X7RkVPuMDXGhkaHh0eIB8gIB8gHh0eKioqvLe/1NLWy5yj+vz/w8PiHBscHRwdGBcYHh0eHBwcHRwdJSIj897fzwkk3LrXJB5SGxsbHh0eIyMjGxwbGxwbHh0eICAg3d7jsKmlnp+YJiYmKCgoEBETEBETHhweHhweISAhHh4eBQUF1tXWbmtrIyMjJiYmJyckEBAQGxwbISAhHh0eHRwdHR0dHhYUHBscISMhIyMjJCQkIyUjGxwbJSUlGxsbGxwbHh0e1+78HRwdJSYlISAhIyMjJCQkGx0bGxsbGxsbHh8eLGqZkLvrJEVtHh8eISAhISAhISIhHBscGxsbGxsbHBscfpizhrTnea/kHRwdHx4fJCYkISAhHRwdHh0eGxsbGxsb8N3Py6eBXTsyGhoaGx0bIiMiHx4fGRwZGRwZGhoaGhoa////z6uFnHtnGhoaHx4fHBwcHh4eHRwdHh0eHBwcHR0daZG3x6N8lH1rGhoaHx4fHh0eHx8fHx4fHRwdKSkpHR0dSn2qU5LJCiZMGBkYHRwdHRwdGxobHh0eGxsbHh0eHh0e////JiEnOzpBFBQUGxsbHh0eISEhGxwbGxwbHh0eICAgzM3M//nFsqykJiYmKCgoEBETEBETHhweHhweISAhHh4eHh4e5urmiYV6IyMjJiYmVFFJEBAQGxwbISAhHh0eHRwdIiEeFREAHBscISMhIyMjJCQkIyUjGxwbJSUlGxsbGxwbHh0e7v8MHBscJSYlISAhIyMjJCQkGx0bGxsbGxsbHh8eORIA3JoCd0oAHh8eISAhISAhISIhHBscGxsbGxsbHBscTCEA1pMC46sYHRwdHx4fJCYkISAhHRwdHh0eGxsbGxsb///+zKiCVDAoGhoaGx0bIiMiHx4fGRwZGRwZGhoaGhoa////z6uFSiUfGhoaHx4fHBwcHh4eHRwdHh0eHBwcHR0dbWZdx6N8lX1rGhoaHx4fHh0eHx8fHx4fHRwdKSkpHR0da0UAcz4AJQsAGBoYHRwdHRwdGxobHh0eGxsbHh0eHh0e////IBIHkHtkFBQUGxsbHh0eISEhGxwbGxwbHh0eICAgJiEh07OQk42HJiYmKCgoEBETEBETHhweHhweISAhHh4eCQkJ5uLfa2FcIyMjJiYmVFFJEBAQGxwbISAhHh0eHRwdHR0dJRINHBscISMhIyMjJCQkIyUjGxwbJSUlGxsbGxwbHh0e/6EPHhobJSYlISAhIyMjJCQkGx0bGxsbGxsbHh8eIgAAyDoFs0ojHh8eISAhISAhISIhHBscGxsbGxsbHBsceTUrqi8BwUAcHRwdHx4fJCYkISAhHRwdHh0eGxsbGxsbyaWCzqqEbEZDGhoaGx0bIiMiHx4fGRwZGRwZGhoaGhoa////z6uFtJF7GRkZHx4fHBwcHh4eHRwdHh0eHBwcHR0dOiIhx6KEmIFvGRkZHx4fHh0eHx8fHx4fHRwdKSkpHR0dKgAAMQcAIgUXGBkYHRwdHRwdGxobHh0eGxsbHh0eHh0e////EgkAZkM6ExMTGxsbHh0eISEhGxwbGxwbHh0eHx8f+drUxDInvp+mqH6QJycnEBETEBETHhweHBwcIiEi6OnpcxMQtpycwri6uJWfuai0JicmEhEOGxwbISEh4OLk+Pf228zMvKGeNQUAurO6wq6vJCQkIyUjGxwbMTEx4+Lj/////Pz81tjYwIJ6pUZNFwQRHR0dIyMjHR0dGxsbPycc1se96NTGYTIaeEQlZTskinOFGhkaISIhHBscGxsbVUE4TiIa3M/ORCQbPB4WQyIYemR9IiMiISAhHRwdGxsbHBwcslMV59vXUScOPB8WuoJcq5icJSYlIB8gHR8dGBwYGxsb3say89bGsVkUvpl8rpB3jYKSHx4fHh4eHBscHh0eGxsb182+5+Pc0cq9w7uwu7GkmI5/Hx4fHh0eHh0eGxsbHx8fWjwr5N/W0cq9xb2wu7KlLickHh0eHx8fHh0eGxsbHh0eJRYPlJCPGBQREQ4KEwkHFRUVHh0eJCMkKiYeW1hRGxgQKSYgFhQNHhwVKSUfKSUeKycfKicdMC0jFhMNGRcSJSMdHRsWKCYgKiciJyQeHRkTIR0WKyceMC4jOzszISAaIyIdeHmFPTs5UFBOQD89saupHxwXHxwVKycfNzUvIB8aHhwYOzo4d36EeHmGUkVKMzIxU1A5NTMuKigiMS4pLi0nIiAc59vWBAMDPC4k////R0uCEhENHRsWGBcSKSYhKiciLi0nxbi4oZqVIx8bBgQDjpCkFRMQDw0JHRsXJiQgKCYhMTArMSci////UVFWR0VTk5rRGRcUGRcTFhQRHx0ZOzs1JyYiCgwK8u3sAAIAAQEBo6jVHx4ZGxgVIBwbKCYiGBcTGxoWExENFxEVAAAA9vHtwbvBFBMPFhURERAMpqWjKCYiExINEQ8LLComHx4aIiEeEg8NMC4rFhYRICAbICAbVlVSFRQQJCIeJyYiFhQQGhkVHh0ZMS8sFxUSe3p4");
 static readonly Tile[] cards=MakeCards();
 static Tile[] MakeCards(){var t=new Tile[14];for(int i=0;i<t.Length;i++)t[i]=new Tile(i);return t;}
 class Tile{
 double[] v=new double[363];double len;
 void Center(){len=0;double mu=0;foreach(double z in v)mu+=z;mu/=363;
 for(int i=0;i<363;i++){v[i]-=mu;len+=v[i]*v[i];}len=Math.Sqrt(len);}
 public Tile(int n){for(int i=0;i<363;i++)v[i]=refs[n*363+i];Center();}
 public Tile(){}
 // Precompute the same 11 x 11 sample grid. Reuse a single buffer for all offsets.
 static readonly int[] offsets=Offsets();
 static int[] Offsets(){
 var o=new int[121];int n=0;
 for(int j=-5;j<=5;j++)for(int i=-5;i<=5;i++)
 o[n++]=(int)Math.Round(j*2.74)*W+(int)Math.Round(i*2.74);
 return o;}
 public void Sample(int x,int y){
 int k=0,center=y*W+x;
 for(int i=0;i<offsets.Length;i++){
 int c=pixels[center+offsets[i]];
 v[k++]=(c>>16)&255;v[k++]=(c>>8)&255;v[k++]=c&255;}
 Center();}
 public double Match(Tile t){double d=0;for(int i=0;i<363;i++)d+=v[i]*t.v[i];return d/Math.Max(1,len*t.len);}
 }
 readonly Tile sample=new Tile();
 readonly double[] values=new double[13];
 static readonly int[] columns={94,137,183,229};
 // Search a small extra margin for resampling and UI rounding. Keep the
 // per-icon confidence and runner-up checks, even on the smaller clients.
 int ReadIcon(int slot,out double score,int low=114,int high=130){
 int x=columns[slot];
 score=0;
 if(slot>0&&N(x-13,rowY-14,27,28,c=>c.R>100||c.G>100||c.B>100)<18)return -1;
 Array.Clear(values,0,values.Length);int top=-2;
 for(int y=slot==0?low:rowY-2;y<=(slot==0?high:rowY+2);y++)
 for(int dx=-4;dx<=4;dx++){
 var q=sample;q.Sample(x+dx,y);
 for(int n=slot==0?0:3;n<(slot==0?3:13);n++){
 double s=q.Match(cards[n]);if(n==3)s=Math.Max(s,q.Match(cards[13]));if(s>values[n])values[n]=s;
 if(s>score){score=s;top=n;if(slot==0)rowY=y;}
 }}
 if(slot>0&&top>=9&&top<=11&&score>=.55){
 int yellow=N(x-5,rowY-6,11,9,c=>c.R>150&&c.G>105&&c.R-c.G<85&&c.G-c.B>64);
 int amber=N(x-5,rowY-6,11,9,c=>c.R>125&&c.R-c.G>86&&c.G<125&&c.B<99);
 int blue=N(x-5,rowY-6,11,9,c=>c.B>133&&c.B-c.R>30&&c.G-c.R>10);
 if(yellow>=8&&yellow>amber*2&&values[10]>.48)return 10;
 if(amber>=8&&amber>yellow*2&&values[11]>.48)return 11;
 if(blue>=8&&values[9]>.48)return 9;
 }
 double runner=0;for(int n=0;n<13;n++)if(n!=top)runner=Math.Max(runner,values[n]);
 if(score<(slot==0?.60:.49)||score-runner<.025)return -2;
 return top;}
 bool followingSecond;
 string trackedOrder="";
 void ResetTracking(){followingSecond=false;trackedOrder="";}
 bool FinishedCup(){
 // The completed ticket replaces the bean bag with a white cup and coffee.
 return N(80,130,39,13,White)>155&&N(88,111,21,11,Brown)>65;}
 bool CanStartSecond(bool justSubmitted){
 if(FinishedCup())return true;
 // After a submission the result may fade before the next ticket moves.
 return justSubmitted&&N(79,110,68,31,c=>c.R>106||c.G>106||c.B>106)<42
        &&N(20,166,49,45,Gold)>55;}
 int ReadBean(bool allowSecond,bool tracking,bool justSubmitted){
 double score;
 int first=ReadIcon(0,out score);
 if(first>=0||(!tracking&&(!allowSecond||!CanStartSecond(justSubmitted))))return first;
 int initialY=rowY;
 // A ticket can slide from the queue to the top while the menu changes.
 // All remaining slots are sampled relative to this same bean.
 int lower=ReadIcon(0,out score,tracking?131:185,205);
 if(lower>=0&&N(75,rowY-13,171,27,Dark)>1500)return lower;
 rowY=initialY;return first;}
 int Bean(){return ReadBean(true,false,false);}
 bool TryOrderStrip(Bitmap src){
 using(var g=Graphics.FromImage(im)){
 g.Clear(Color.FromArgb(24,24,24));
 g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.Bilinear;
 g.DrawImage(src,18,93,246,138);}
 ReadPixels();int b=Bean(),cup,milk,syr;bool top;
 if(b<0||rowY<=130||!Decode(1,out cup,out milk,out syr,out top))return false;
 status.Text="이미지 확인 · 둘째 줄 · "+beans[b];
 detail.Text="컵 "+NameOf(cups,cup)+" · "+NameOf(basic,milk)+" · "+NameOf(syrups,syr)+(top?" · 스노우탑":"");
 return true;}
 bool Decode(int page,out int cup,out int milk,out int syr,out bool top){
 cup=milk=syr=-1;top=false;double score;
 for(int i=1;i<=3;i++){
 int id=ReadIcon(i,out score);
 if(id==-1){if(i==1){double unused;return ReadIcon(2,out unused)==-1&&ReadIcon(3,out unused)==-1;}return true;}
 if(id<0)return false;
 if(id<6){if(i!=1)return false;cup=id-3;}
 else if(id<9){if(milk>=0)return false;milk=id-6;}
 else if(id<12){if(syr>=0)return false;syr=id-9;}
 else top=true;}
 return true;}
 [DllImport("user32.dll")]static extern void keybd_event(byte key,byte scan,uint flags,UIntPtr extra);
 bool pendingSnow,locked;
 long lastTap,prevTime;
 int hits,previousAim=-1;
 void ResetSnow(){ReleaseHeat();heatIssued=false;hits=0;locked=false;arrow=previousAim=-1;lastTap=-2000;prevTime=0;ResetGaugeEvidence();}
 long captureAt,checkedAt,priorTap;int priorRow=-1;
 string logFile=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SilverCoffee","timing1011.txt");
 void TraceRun(string msg){try{File.AppendAllText(logFile,Now+" "+msg+Environment.NewLine);}catch(IOException){}catch(UnauthorizedAccessException){}}
 void StartLog(){try{Directory.CreateDirectory(Path.GetDirectoryName(logFile));File.WriteAllText(logFile,"1.0.11 "+DateTime.Now.ToString("s")+" target="+Goal+" maxSpend="+SpendLimit+" auto="+autoClaim.Checked+" "+TimingValues().Replace('\n',' ')+Environment.NewLine);}catch(Exception){}}
 static int[] pixels=new int[W*H];
 static Color Pixel(int x,int y){return Color.FromArgb(pixels[y*W+x]);}
 void ReadPixels(){
 var data=im.LockBits(new Rectangle(0,0,W,H),System.Drawing.Imaging.ImageLockMode.ReadOnly,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
 try{Marshal.Copy(data.Scan0,pixels,0,pixels.Length);}finally{im.UnlockBits(data);}}
 int ringX,ringY;
 int Ring(){
 if(ringX<28||ringX>=W-28||ringY<28||ringY>=H-28)return -1;
 int on=0;
 for(int i=0;i<100;i++){double ang=i*Math.PI/50;
 for(int radius=22;radius<=26;radius++){
 Color c=Pixel(ringX+(int)Math.Round(radius*Math.Sin(ang)),ringY-(int)Math.Round(radius*Math.Cos(ang)));
 if(c.R>208&&c.G>188&&c.B>120){on++;break;}
 }}return on;}
 bool Timing(int aim,int pos,long now){
 if(pos<0){arrow=-1;return false;}
 int diff=pos-aim;
 long dt=captureAt-prevTime;
 bool moving=arrow>=0&&dt>0&&dt<110&&Math.Abs(pos-arrow)<55;
 double speed=moving?(pos-arrow)/(double)dt:0;
 if(Math.Abs(diff)>19||Math.Abs(previousAim-aim)>10)locked=false;
 prevTime=captureAt;arrow=pos;previousAim=aim;
 double lead=Math.Max(-13,Math.Min(13,speed*(now-captureAt+10)));
 double predicted=diff+lead;
 if(locked||now-lastTap<(int)snowGap.Value||Math.Abs(diff)>18||Math.Abs(predicted)>Math.Min(8,3.5+Math.Abs(speed)*dt*.44))return false;
 if(!moving&&Math.Abs(diff)>3)return false;
 return true;}
 bool SpaceOnce(bool gauge=false){
 if(!Safe()||GetAsyncKeyState(32)<0||GetAsyncKeyState(1)<0)return false;
 bool interrupted=false;
 try{
 keybd_event(32,57,0,UIntPtr.Zero);
 if(gauge){hits++;locked=true;lastTap=Now;}
 long end=Now+(int)holdTime.Value;
 while(Now<end){
 System.Threading.Thread.Sleep((int)Math.Max(1,Math.Min(8,end-Now)));
 if(!Safe()){interrupted=true;break;}
 }}
 finally{keybd_event(32,57,2,UIntPtr.Zero);}
 if(interrupted||!Safe()){Stop("스페이스 입력 중 정지","중지");return false;}
 return true;}
 bool Pulse(){return SpaceOnce(true);}
 static bool Bar(Color c){return c.R>205&&c.G>177&&c.B>=90&&c.B<177&&c.R-c.G>12&&c.G-c.B>34;}
 static bool Ivory(Color c){return c.R>218&&c.G>207&&c.B>149&&c.R-c.B>=12;}
 bool Gauge(out int aim,out int pos){
 // Try the original scan first. At low resolution the antialiased arrow
 // can split the track. Retry only the shape check with a slightly wider gap.
 return ReadTrack(2,out aim,out pos)||ReadTrack(5,out aim,out pos);
 }
 bool ReadTrack(int gapLimit,out int aim,out int pos){
 aim=pos=-1;int cx=0,start=0,finish=0,longest=0;
 for(int x=567;x<=596;x+=2){
 int run=0,gaps=0;
 for(int y=40;y<409;y++){
 Color c=Pixel(x,y);
 bool black=c.R<32&&c.G<32&&c.B<32;
 bool band=c.R>136&&c.G>102&&c.G<c.R-9&&c.B<c.G-22;
 if(!black&&!band){if(++gaps>gapLimit){run=0;continue;}}else gaps=0;
 run++;
 if(run>longest){longest=run;cx=x;start=y-run+1;finish=y;}
 }}
 if(longest<207||longest>260)return false;
 int left=cx,right=cx;
 for(int x=cx-16;x<=cx+16;x++){
 int black=0;
 for(int y=start+6;y<finish-6;y+=4)if(Pixel(x,y).R<32)black++;
 if(black>34){left=Math.Min(left,x);right=Math.Max(right,x);}
 }
 if(right-left<10||right-left>21)return false;
 cx=(left+right)/2;ringX=cx+48;ringY=(start+finish)/2+120;
 int line=0,largest=0;
 for(int y=start;y<=finish;y++){
 if(N(cx-3,y,7,1,Bar)>=5)line++;else line=0;
 if(line>largest){largest=line;aim=y-line/2;}
 }
 if(largest<16||largest>28)return false; int peak=0;
 for(int y=start-4;y<=finish+4;y++){
 int tip=N(cx-9,y,10,1,Ivory);
 if(tip<3)continue;
 int tail=N(cx-26,y-1,14,3,Ivory);
 int score=tip*4+tail+N(cx-17,y-6,6,13,Ivory);
 if(tail>=4&&score>peak){peak=score;pos=y;}}
 return true;}
 string[] beans={"과일향","와인향","우디향"},cups={"스몰","미디엄","라지"},basic={"우유","얼음","뜨거운 물"},syrups={"바닐라","헤이즐넛","캐러멜"};
 string NameOf(string[] a,int i){return i<0?"없음":a[i];}
 void Tick(object sender,EventArgs e){
 try{
 if(HandleKeys())return;
 if(!active)return;
 if(!Safe()){Stop("창 전환 또는 크기 변경으로 중지","중지");return;}
 if(phase!=Ending.None){FinishTick();return;}
 if(Now-started>300000){Stop("실행 제한 시간 5분 도달","중지");return;}
 if(Now-lastGood>(entered&&lastPage==0?30000:13000)){
    if(pendingSnow)Stop("불 조절 시간 초과","오류","게이지와 화살표가 보이면 F8로 이어갈 수 있습니다.");
    else if(submitPending||nextStep.Waiting)Stop(submitPending?"제출 확인 시간 초과":"다음 화면 확인 시간 초과");
    else Stop("인식 대기 시간 초과","오류",ScreenAdvice());
    return;
 }
 if(Now<until)return;
 if(heatHeld&&Now-heatStart>=2200){Stop("정밀 불 조절 입력 시간 초과 · 키 해제");return;}
 captureAt=Now;if(!ReadScreen()){
    if(heatHeld&&(!noUpdate||Now-lastFrameAt>120))Stop("정밀 불 조절 캡처 중단 · 키 해제","중지");
    BreakObservation();return;
 }
 long frameMs=Now-captureAt;
 if(heatHeld){FollowPrecisionHeat();return;}
 if(quickGaugeOnly){
    if(Lobby())ResetGaugeEvidence();
    else if(HandleGauge(Page()))return;
    if(Now-started>=1400)Stop("불 조절 화면을 확인하지 못했습니다.","중지","화면을 확인한 뒤 1초 후 F8을 누르세요.");
    return;
 }
 if(lastPage!=0&&Lobby()){Stop("영업 화면 복귀 · 확인된 제출 "+done+"회","완료");return;} if(lastPage==0){
 bool lobby=Lobby();
 if(lobby){
 paused=null;pausedGauge=null;ResetGaugeEvidence();
 Step("영업 피크","제조 시작 확인 · 중복 입장 방지");status.Text=entered?"제조 시작 요청 완료":"영업 피크 확인 중";
 detail.Text="원두 선택 화면 대기 · 재입장 안 함";
 if(CanEnter(true)){
 TraceRun("lobby enter once");if(!TapCard(747,428)){if(active)Stop("입장 중지");return;}
 ActionSent("제조 시작 클릭 · 원두 화면 대기");
 until=Now+Pace(Fast?FastEntryWait:650);lastGood=Now;}
 return;}
 CanEnter(false);}
 int page=Page();
 if(WatchGauge&&HandleGauge(page))return;
 Release();arrow=-1;
 if(!CheckStartingPage(page))return;
 if(AwaitSubmit(page)){stable=0;return;}
 if(lastPage==1){
    CheckNext(page);if(!active)return;
    if(nextStep.Waiting){
       status.Text="1단계 · 다음 화면 전환 대기";
       detail.Text=lastAction;stable=0;return;
    }
 }
 if(page!=0&&page==lastPage){stable=0;return;}
 if(page==1&&Goal>0&&taps==0&&!PermitOrder(ScreenScore(),Now)){stable=0;last="";return;}
 bool continuing=page==2&&lastPage==0;
 int b=page>0?ReadBean(page==1&&taps==0,followingSecond||(continuing&&paused.Second),lastPage==2):-1;
 if(b<0){stable=0;if(!pendingSnow)ReportMiss(page==0?"재료 패널 인식 대기":"주문표 원두 아이콘 확인 중");status.Text="주문 대기 · 토핑 확정 "+done+"회";return;}
 reportedMiss=false;
 if(LimitReached(page)){Stop("설정 횟수 도달","완료");return;}
 int cup,milk,syr;bool top;
 if(page==2&&savedBean>=0&&savedBean!=b){stable=0;Waiting("원두가 이전 단계와 달라 재확인 중");return;} if(!Decode(page,out cup,out milk,out syr,out top)){detail.Text=page+"단계 · 아이콘 확인 필요 · 입력 보류";Waiting(detail.Text);stable=0;return;}
 
 if(page==1&&rowY>130)followingSecond=true;
 string identity=OrderKey(b,cup,milk,syr,top);
 if(continuing&&!ResumeOrder(identity,b,cup))return;
 if(trackedOrder.Length>0&&trackedOrder!=identity){stable=0;detail.Text="이전 단계와 주문이 달라 재확인 중";Waiting(detail.Text);return;}
 if(page==2&&cup!=savedCup){stable=0;detail.Text="컵 정보 재확인 중";Waiting(detail.Text);return;} string order=beans[b]+" · "+(cup<0?"미지정":cups[cup])+(page==1?" · 토핑은 다음 단계에서 확인":" · "+NameOf(basic,milk)+" · "+NameOf(syrups,syr)+(top?" · 스노우탑":""));
 status.Text="동작 중"+(followingSecond?" · 둘째 줄 주문":"")+"   "+page+"단계   |   확정 "+done+"회";detail.Text=order;
 string key=page+order+"/"+milk+"/"+syr+"/"+top;if(key!=last){last=key;stable=0;return;}
 if(++stable<((cup<0&&milk<0&&syr<0&&!top&&taps==0)?5:2))return;
 if(lastPage==page)return;
 if(page==1){paused=null;pausedGauge=null;}
 string picking=page==1?"1단계 · 원두와 컵":"2단계 · 토핑 선택";
 if(stage!=picking&&stage!=(page==1?"1단계 · 다음":"2단계 · 제출"))Step(picking,(followingSecond?"둘째 줄 · ":"")+order);
 if(followingSecond&&trackedOrder.Length==0)trackedOrder=identity;
 int[] choices=page==1?new[]{b,cup,-1}:new[]{milk,syr,top?0:-1};
 for(int row=0;row<3;row++){
 if(row==2&&page==1)break;
 for(int col=0;col<(row==2?1:3);col++)if(Selected(col,row,page==1)&&col!=choices[row]){Stop("선택이 달라 중지 · 초기화 후 재시작");return;}
 }
 if(Fast)ObserveSelection(choices,page==1);
 for(int row=0;row<3;row++)if(choices[row]>=0&&!Selected(choices[row],row,page==1)){
 if(row==priorRow&&Now-priorTap<235)return;priorRow=row;priorTap=Now;if(++taps>5){Stop("선택 표시 미확인 · 직접 확인하세요.");return;} if(!TapCard(685+choices[row]*66,122+row*103))return;
 awaitingSelection=Fast;
 selectionReleased=Now;
 string ingredient=page==1?(row==0?beans[b]:cups[cup]):(row==0?basic[milk]:row==1?syrups[syr]:"스노우탑");
 waitReason=ingredient+" 선택 표시 확인 중";ActionSent(ingredient+" 선택 클릭");
 until=Now+Pace(Fast?cardWait:60);stable=1;return;}
 if(!ReadyForNext(Now))return;
 stage=page==1?"1단계 · 다음":"2단계 · 제출";
 if(!PageInput(page))return;
 selectionReleased=-1;
 if(page==1){
 RememberOrder(identity);
 nextStep.Sent(identity,Now);waitReason="토핑 선택 화면 대기";ActionSent("다음 "+nextInput.Text+" · "+waitReason);
 }else SentSubmit(top);
 TraceRun("page="+page+" method="+(page==1?nextInput.Text:submitInput.Text)+" "+order+" inputs="+taps+" frame="+frameMs+" source="+(followingSecond?2:1)+" rowY="+rowY);last="";
 if(page==1){savedCup=cup;savedBean=b;}else{savedBean=savedCup=-1;}
 priorRow=-1;taps=0;lastPage=page;
 if(page==1)pendingSnow=false;
 lastGood=Now;
 int pageWait=Fast&&cardWait<55?FastPageWait:110;
 until=Now+(WatchGauge?pageWait:Pace(pageWait));
 stable=0;
 }catch(Exception ex){Stop("화면 또는 입력 오류 · "+ex.GetType().Name);detail.Text=ex.Message;}
 }
 [STAThread]static void Main(){Application.EnableVisualStyles();using(var app=new Coffee())Application.Run(app);}}


