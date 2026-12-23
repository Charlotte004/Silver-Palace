using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Collections.Generic;

enum Ending { None, PressEscape, Menu, Confirm, Summary, Rewards, Verify }
sealed class RewardReading {
 public int Have, Quantity, Maximum, Cost;
 public bool Ready, CanSubtract;
 public Point Minus, Claim;
 public string Key {get{return Have+"/"+Quantity+"/"+Maximum+"/"+Cost+"/"+Ready+"/"+CanSubtract;}}
 public override string ToString(){return "일정표 "+Have+"장 · 수량 "+Quantity+"/"+Maximum+" · 소모 "+Cost+"장";}
}
sealed class EndReader:IDisposable {
 sealed class Stamp {
  public int w,h;
  public double energy;
  public double[] a;
  public int[] probe=new int[10];
  public Stamp(BinaryReader reader){
   w=reader.ReadInt32();h=reader.ReadInt32();
   a=new double[w*h];double mean=0;
   for(int i=0;i<a.Length;i++){a[i]=reader.ReadByte();mean+=a[i];}
   mean/=a.Length;
   for(int i=0;i<a.Length;i++){a[i]-=mean;energy+=a[i]*a[i];}
   for(int j=0;j<10;j++){
    int pos=0;double best=0;
    for(int i=0;i<a.Length;i++){
     if(i%w<j*w/10||i%w>=(j+1)*w/10)continue;
     if(a[i]>best){best=a[i];pos=i;}
    }probe[j]=pos;
   }
  }
 }
 readonly Stamp[] marks=new Stamp[11];
 readonly List<double[]>[] glyphs=new List<double[]>[11];
 Bitmap canvas;byte[] small;int[] raw;int width,height,stride;
 public int Width{get{return width;}}public int Height{get{return height;}}
 public EndReader(){
  for(int n=0;n<glyphs.Length;n++)glyphs[n]=new List<double[]>();
  using(var s=typeof(EndReader).Assembly.GetManifestResourceStream("readings"))
  using(var r=new BinaryReader(s)){
   for(int i=0;i<marks.Length;i++)marks[i]=new Stamp(r);
   while(s.Position<s.Length){
    int n=r.ReadInt32(),w=r.ReadInt32(),h=r.ReadInt32();
    var m=new bool[w*h];for(int k=0;k<m.Length;k++)m[k]=r.ReadBoolean();
    AddGlyph(n,m,w,h);
   }
  }
  using(var im=new Bitmap(60,68))using(var g=Graphics.FromImage(im)){
   g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
   foreach(string name in new[]{"Times New Roman","Constantia","Cambria","Palatino Linotype","Georgia","Garamond"}){
    using(var f=new Font(name,44,FontStyle.Regular,GraphicsUnit.Pixel))for(int i=0;i<=10;i++){
     g.Clear(Color.Black);g.DrawString(i==10?"/":i.ToString(),f,Brushes.White,0,0);
     var mask=new bool[im.Width*im.Height];
     for(int y=0;y<im.Height;y++)for(int x=0;x<im.Width;x++)mask[y*im.Width+x]=im.GetPixel(x,y).R>=98;
     AddGlyph(i,mask,im.Width,im.Height);
    }
   }
  }
 }
 void AddGlyph(int digit,bool[] mask,int w,int h){
  int cw,ch;var f=ScoreReader.Feature(mask,w,0,0,w-1,h-1,out cw,out ch);
  if(f!=null)glyphs[digit].Add(f);
 }
 public void Dispose(){if(canvas!=null)canvas.Dispose();canvas=null;}
 public void Load(Bitmap source,bool alt=false){
  double ratio=(double)source.Width/source.Height;
  double scale=ratio>2?(alt?source.Height/1440.0:source.Width/2560.0*1.07):source.Height/1440.0;
  int w=(int)Math.Round(source.Width/scale/2)*2,h=(int)Math.Round(source.Height/scale/2)*2;
  if(w<2100||w>3650||h<945||h>1520)throw new ArgumentException("지원하지 않는 게임 화면 비율");
  if(canvas==null||w!=width||h!=height){
   Dispose();width=w;height=h;stride=w/2;canvas=new Bitmap(w,h,PixelFormat.Format32bppArgb);
   raw=new int[w*h];small=new byte[w*h/4];
  }
  using(var g=Graphics.FromImage(canvas)){
   g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.Bilinear;
   g.DrawImage(source,0,0,width,height);
  }
  var bits=canvas.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
  try{Marshal.Copy(bits.Scan0,raw,0,raw.Length);}finally{canvas.UnlockBits(bits);}
  int t=0;
  for(int y=0;y<height;y+=2)for(int x=0;x<w;x+=2){
   int i=y*w+x;
   small[t++]=(byte)(((raw[i]&65280)+(raw[i+1]&65280)+(raw[i+w]&65280)+(raw[i+w+1]&65280))>>10);
  }
 }
 double Similar(Stamp s,int pos,double min){
  double sum=0,sum2=0,dot=0;int k=0;
  for(int j=0;j<s.h;j++){
   int line=pos+j*stride;
   for(int i=0;i<s.w;i++){int c=small[line+i];sum+=c;sum2+=c*c;dot+=c*s.a[k++];}
  }
  double var=sum2-sum*sum/k;
  if(var<min*min*k||dot<=0)return 0;
  return dot/Math.Sqrt(s.energy*var);
 }
 Point Match(int id,int centerX,int centerY,int reachX,int reachY,double min){
  var s=marks[id];
  int loX=Math.Max(0,(centerX-reachX-s.w)/2),loY=Math.Max(0,(centerY-reachY-s.h)/2);
  int hiX=Math.Min(stride-s.w,(centerX+reachX-s.w)/2),hiY=Math.Min(height/2-s.h,(centerY+reachY-s.h)/2);
  Point hit=Point.Empty;double best=min;
  int[] probes=new int[10];for(int i=0;i<10;i++)probes[i]=s.probe[i]/s.w*stride+s.probe[i]%s.w;
  for(int y=loY;y<=hiY;y++)for(int x=loX;x<=hiX;x++){
   int index=y*stride+x;
   if(id==0||id==2||id==4||id==6){
    int n=0;int limit=id==4?79:117;
    for(int i=0;i<10;i++)if(small[index+probes[i]]>=limit)n++;
    if(n<5)continue;
    if(small[index]>158&&small[index+s.w-1]>158)continue;
   }
   double v=Similar(s,index,id==4?11:16);
   if(v>best){best=v;hit=new Point(x*2+s.w,y*2+s.h);if(v>.968)return hit;}
  }
  return hit;
 }
 public bool Locate(Ending phase,out Point click){
  click=Point.Empty;int cx=width/2,cy=height/2;
  if(phase==Ending.Menu){
   Point exit=Match(0,cx,cy,width/2,height/2,.60);
   if(exit.IsEmpty||Match(1,exit.X-1,exit.Y-118,10,10,.58).IsEmpty)return false;
   click=exit;return true;
  }
  if(phase==Ending.Confirm){
   Point t=Match(2,cx,cy-152,68,112,.60);
   if(t.IsEmpty)return false;
   Point yes=Match(3,t.X+228,t.Y+301,14,16,.55);
   if(yes.IsEmpty||Lum(yes.X+100,yes.Y)<133||Lum(yes.X-362,yes.Y)>90)return false;
   click=yes;return true;
  }
  if(phase==Ending.Summary){
   Point t=Match(4,cx,cy-66,60,Math.Min(cy,350),.55);
   if(t.IsEmpty||Match(5,t.X-315,t.Y+215,18,18,.54).IsEmpty||Match(10,t.X,t.Y+681,24,27,.48).IsEmpty)return false;
   click=new Point(t.X,Math.Min(height-105,t.Y+505));return true;
  }
  return false;
 }
 int Lum(int x,int y){
  if(x<0||x>=width||y<0||y>=height)return 0;
  return (raw[y*width+x]>>8)&255;
 }
 public bool OnRewardScreen(out Point t){
  t=Match(6,width/2,height/2-180,55,272,.58);
  return !t.IsEmpty&&!Match(8,t.X,t.Y+779,20,22,.51).IsEmpty&&!Match(9,t.X+412,t.Y+708,19,25,.55).IsEmpty;
 }
 public bool ReadReward(out RewardReading result){
  Point t; result=null;if(!OnRewardScreen(out t))return false;
  int x=t.X,y=t.Y;
  if(x<525||y+811>=height)return false;
  Point claim=Match(7,x+452,y+777,20,18,.49);
  int have=-1,cap=-1,qty=-1,max=-1,cost=-1,unused;
  bool ok=false;
  foreach(int threshold in new[]{128,119,114,149,104,126,121,110,99,90,85}){
   if(Number(width-269,55,166,48,threshold,0,out have,out cap)&&cap==300&&have>=0&&have<=cap){ok=true;break;}
  }
  if(!ok)return false;
  ok=false;
  foreach(int threshold in new[]{144,177,118}){
   if(Number(x-77,y+237,154,48,threshold,1,out qty,out max)&&max>0&&qty>0&&qty<=max&&max<=150){ok=true;break;}
  }
  if(!ok)return false;
  ok=false;
  foreach(int threshold in new[]{146,179,112}){
   if(Number(x+467,y+686,90,42,threshold,2,out cost,out unused)&&cost==qty*2){ok=true;break;}
  }
  if(!ok)return false;
  var minus=new Point(x-219,y+160);
  result=new RewardReading{Have=have,Quantity=qty,Maximum=max,Cost=cost,Minus=minus,
     CanSubtract=Lum(minus.X,minus.Y)>128&&Lum(minus.X-9,minus.Y)>128,
     Claim=claim,Ready=!claim.IsEmpty&&Lum(claim.X+112,claim.Y)>140&&Lum(claim.X-105,claim.Y)>140};
  return true;
 }
 int Glyph(bool[] mask,int w,int h,int l,int r,int kind){
  int cw,ch;var f=ScoreReader.Feature(mask,w,l,0,r,h-1,out cw,out ch);
  if(f==null||ch<(kind==1?22:15)||ch>(kind==1?41:32)||cw<(kind==1?7:5)||cw>(kind==1?25:21))return -1;
  int winner=-1;double best=1000,second=1000;
  for(int n=0;n<=10;n++){
   double min=1000;
   foreach(var sample in glyphs[n]){
    double dist=0;
    for(int i=0;i<f.Length-1;i++){double d=sample[i]-f[i];dist+=d*d;}
    double ar=sample[f.Length-1]-f[f.Length-1];dist+=28*ar*ar;
    min=Math.Min(min,dist);
   }
   if(min<best){second=best;best=min;winner=n;}else if(min<second)second=min;
  }
  if(best>(winner==1&&cw<=9?39:32)||second-best<Math.Max(1.7,best*.18))return -1;
  return winner;
 }
 // Read from the right, so the ticket icon to the left cannot become a leading digit.
 bool Number(int x,int y,int w,int h,int threshold,int kind,out int a,out int b){
  a=b=-1;
  bool[] mask=new bool[w*h];int[] ink=new int[w];
  if(x<0||x+w>width||y<0||y+h>height)return false;
  for(int i=0;i<w;i++)for(int j=0;j<h;j++){
   int pixel=raw[(y+j)*width+x+i],red=(pixel>>16)&255,green=(pixel>>8)&255,blue=pixel&255;
   if(red>threshold&&((green>threshold-30&&blue>threshold-81)||(kind==2&&red>green+63&&red>blue+63))){
    mask[j*w+i]=true;ink[i]++;
   }
  }
  var digits=new List<int>();int prev=w;
  for(int i=w-1;i>=0;){
   if(ink[i]==0){i--;continue;}
   int r=i;while(i>=0&&ink[i]>0)i--;int l=i+1;
   if(r-l<2){
    int dots=0;for(int j=l;j<=r;j++)dots+=ink[j];
    if(kind==0&&dots>=6&&r>30)return false;
    continue;
   }
   if(kind==2&&digits.Count>0&&r<30&&l<=5)break;
   if(kind==0&&digits.Count>=5&&(digits.Count==7||(prev-r>9&&r-l>19)))break;
   int n=Glyph(mask,w,h,l,r,kind);
   if(n<0){
    if((kind==2&&digits.Count>=1&&r<32&&l<=4))break;
    return false;
   }
   if(digits.Count==0&&kind==0&&(w-1-r>32||w-1-r<3))return false;
   if(digits.Count==0&&kind==2&&(w-1-r<17||w-1-r>52))return false;
   digits.Add(n);prev=l;
   if(digits.Count>(kind==2?3:7))return false;
  }
  if(digits.Count<1)return false;
  digits.Reverse();a=0;
  foreach(int digit in digits){
   if(digit==10){if(kind==2||b>=0)return false;b=0;continue;}
   if(b<0)a=a*10+digit;else b=b*10+digit;
  }
  return kind==2?b<0:b>0;
 }
}