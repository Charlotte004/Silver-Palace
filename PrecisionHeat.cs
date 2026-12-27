using System;
using System.Drawing;

partial class Coffee {
    // Precision heating has an empty column, a thin grey tick and a separate
    // action button. The gold band / arrow game never needs a held key.
    bool heatHeld,heatIssued;
    int heatX,heatAim,heatBottom,heatLevel;
    long heatSeen=-1,heatStart,heatProgress;

    static bool Coal(Color c){
        return c.R<32&&c.G<32&&c.B<32&&Math.Abs(c.R-c.B)<10;
    }
    static bool Neutral(Color c){
        return Math.Abs(c.R-c.G)<13&&Math.Abs(c.G-c.B)<13&&Math.Abs(c.R-c.B)<15;
    }
    static bool HeatLine(Color c){
        return c.R>=82&&c.R<=205&&Neutral(c);
    }
    static bool HeatBand(Color c){
        return c.R>=30&&c.R<=88&&Neutral(c);
    }
    static bool HeatGlow(Color c){
        return c.R>=200&&c.G>=184&&c.B>=142;
    }
    static bool HeatFill(Color c){
        return c.R>=143&&c.G>=126&&c.B>=83&&c.G<=c.R+10&&c.B<=c.G+14;
    }
    static bool Brass(Color c){
        return c.R>157&&c.G>121&&c.B>77&&c.R-c.B>27&&c.G>c.B+12;
    }
    bool HeatButton(){
        // Confirm both sides of the circular button, its dark center and
        // the Space symbol below. Never infer a key from a dark column alone.
        for(int y=394;y<=421;y++)for(int x=774;x<=796;x++){
            if(!Brass(Pixel(x-30,y))||!Brass(Pixel(x+30,y)))continue;
            if(N(x-33,y-5,7,11,Brass)<48||N(x+27,y-5,7,11,Brass)<48)continue;
            if(N(x-7,y-3,15,7,Dark)<53||N(x-7,y+36,15,10,Dark)<88)continue;
            for(int j=y+36;j<=y+44;j++)
                if(N(x-5,j,11,1,Brass)>=6&&N(x-5,j-2,11,1,Dark)>=8&&
                   N(x-5,j+2,11,1,Dark)>=8)return true;
        }
        return false;
    }
    bool FindPrecisionHeat(out int center,out int target,out int bottom){
        center=target=bottom=-1;
        if(wide)return false;
        // Measure the track on the normalized frame, including its two ends.
        for(int y=115;y<=342;y++)for(int x=530;x<=650;x+=4){
            if(!HeatLine(Pixel(x,y))||!HeatBand(Pixel(x,y-2))||!HeatBand(Pixel(x,y+2)))continue;
            if(!Coal(Pixel(x,y-9))||!Coal(Pixel(x,y+9)))continue;
            int l=x,r=x;
            while(l>x-23&&Coal(Pixel(l-1,y-9)))l--;
            while(r<x+23&&Coal(Pixel(r+1,y-9)))r++;
            if(r-l<11||r-l>21)continue;
            int cx=(l+r)/2;
            if(N(cx-5,y,11,1,HeatLine)<8||N(cx-5,y-2,11,1,HeatBand)<8||
               N(cx-5,y+2,11,1,HeatBand)<8)continue;
            int top=y-6,end=y+6;
            while(top>50&&Coal(Pixel(cx,top-1)))top--;
            while(end<425&&Coal(Pixel(cx,end+1)))end++;
            if(end-top<208||end-top>258||y-top<24||end-y<24)continue;
            int track=0;
            for(int k=top+8;k<=end-8;k+=5)
                if(Coal(Pixel(cx-5,k))&&Coal(Pixel(cx+5,k))&&
                   !Coal(Pixel(cx-10,k))&&!Coal(Pixel(cx+10,k)))track++;
            if(track<(end-top-16)/6)continue;
            int baseY=end+1;
            while(baseY<=end+6&&N(cx-5,baseY,11,1,HeatGlow)<8)baseY++;
            if(baseY>end+6||!HeatButton())continue;
            center=cx;target=y;bottom=baseY;return true;
        }
        return false;
    }
    void ReleaseHeat(){
        if(!heatHeld)return;
        keybd_event(32,57,2,UIntPtr.Zero);heatHeld=false;
    }
    void StartPrecisionHeat(int x,int aim,int bottom){
        firstFrames=stable=toppingFrames=0;
        bool same=heatSeen>=0&&captureAt>heatSeen&&captureAt-heatSeen<=250&&
            Math.Abs(heatX-x)<=3&&Math.Abs(heatAim-aim)<=3&&Math.Abs(heatBottom-bottom)<=3;
        heatSeen=captureAt;heatX=x;heatAim=aim;heatBottom=bottom;
        if(!same){Waiting("정밀 불 조절 · 기준선과 버튼 재확인 중");return;}
        if(!pendingSnow)BeginGauge(aim,true);
        if(!snow.Checked){
            Stop("정밀 불 조절 자동 입력 꺼짐","중지","스노우탑 중앙 스페이스를 켜고 게임 화면에서 F8을 누르세요.");return;
        }
        if(!Safe()||GetAsyncKeyState(32)<0||GetAsyncKeyState(1)<0){
            Waiting("스페이스바와 마우스 버튼을 놓아 주세요.");return;
        }
        status.Text="정밀 불 조절 · 채우는 중";detail.Text="회색 기준선에 맞춰 스페이스바를 놓습니다.";
        heatLevel=bottom;heatIssued=true;heatStart=heatProgress=Now;
        heatHeld=true;
        keybd_event(32,57,0,UIntPtr.Zero);
    }
    int ReadHeatLevel(){
        // The leading edge is a bright horizontal stripe. The column above it
        // must be dark, and the fill below must extend to the original base.
        int x=heatX;
        if(N(x-4,heatAim-22,9,6,Coal)<40)return -1;
        for(int y=heatAim-15;y<=heatBottom+3;y++){
            if(N(x-4,y,9,1,HeatGlow)<7)continue;
            int samples=0,filled=0;
            for(int j=y+4;j<=heatBottom-7;j+=5){
                samples++;
                if(N(x-4,j,9,1,HeatFill)>=7)filled++;
            }
            if(filled*10<samples*9)continue;
            if(y>heatAim+9&&N(x-4,heatAim,9,1,HeatLine)<6)return -1;
            return y;
        }
        return -1;
    }
    void FollowPrecisionHeat(){
        if(!Safe()||GetAsyncKeyState(1)<0||Page()!=0||Lobby()){
            Stop("정밀 불 조절 화면 변경 · 키 해제","중지");return;
        }
        int level=ReadHeatLevel();
        long now=Now;
        if(level<0||level>heatLevel+6||now-heatStart>=2200||now-heatProgress>500){
            Stop("정밀 불 조절 추적 중단 · 키 해제","중지","막대가 비어 있으면 F8로 다시 시작하세요.");return;
        }
        int lead=2;
        if(level<heatLevel){
            double rate=(heatLevel-level)/(double)Math.Max(1,captureAt-heatProgress);
            lead=(int)Math.Min(7,Math.Max(2,rate*(now-captureAt+13)));
            heatProgress=captureAt;heatLevel=level;
        }
        if(level>heatAim+lead)return;
        ReleaseHeat();
        lastGood=Now;lastTap=Now;
        status.Text="정밀 불 조절 · 기준선 도달";detail.Text="원두 선택 화면 대기";
        ActionSent("기준선에서 스페이스바 해제 · "+(now-heatStart)+"ms");
        TraceRun("precision x="+heatX+" target="+heatAim+" level="+level+" duration="+(now-heatStart));
    }
}
