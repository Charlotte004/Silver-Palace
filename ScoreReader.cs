using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;

// Examine the original client pixels, independently of the reduced order buffer.
internal sealed class ScoreReader {
    const int Nx=14, Ny=20;
    readonly List<double[]>[] samples=new List<double[]>[10];
    bool[] light, gold;
    int[] scan;
    int w,h;
    public ScoreReader(){
        for(int n=0;n<10;n++) samples[n]=new List<double[]>();
        using(var img=new Bitmap(68,76))
        using(var g=Graphics.FromImage(img)){
            g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            foreach(string face in new[]{"Arial","Segoe UI","Bahnschrift","Verdana","Calibri","Malgun Gothic","Tahoma","Consolas","Trebuchet MS","Microsoft Sans Serif"}){
                using(var font=new Font(face,48,FontStyle.Regular,GraphicsUnit.Pixel))
                for(int d=0;d<10;d++){
                    g.Clear(Color.Black);
                    g.DrawString(d.ToString(),font,Brushes.White,0,0);
                    var mask=new bool[img.Width*img.Height];
                    for(int y=0;y<img.Height;y++)
                    for(int x=0;x<img.Width;x++) mask[y*img.Width+x]=img.GetPixel(x,y).R>=115;
                    int cw,ch;
                    var f=Feature(mask,img.Width,0,0,img.Width-1,img.Height-1,out cw,out ch);
                    if(f!=null)samples[d].Add(f);
                }
            }
        }
    }

    internal static double[] Feature(bool[] mask,int stride,int left,int top,int right,int bottom,out int cw,out int ch){
        int minX=right,maxX=left,minY=bottom,maxY=top;
        for(int y=top;y<=bottom;y++)for(int x=left;x<=right;x++){
            if(!mask[y*stride+x])continue;
            minX=Math.Min(x,minX);maxX=Math.Max(x,maxX);
            minY=Math.Min(y,minY);maxY=Math.Max(y,maxY);
        }
        cw=maxX-minX+1;ch=maxY-minY+1;
        if(cw<2||ch<6)return null;
        // Sample a normalized glyph and blur slightly to tolerate antialiasing.
        var a=new double[Nx*Ny+1];
        for(int j=0;j<Ny*3;j++){
            int line=(minY+(2*j+1)*ch/(Ny*6))*stride;
            for(int i=0;i<Nx*3;i++) if(mask[line+minX+(2*i+1)*cw/(Nx*6)])a[(j/3)*Nx+i/3]+=1.0/9;
        }
        double[] v=new double[a.Length];
        for(int j=0;j<Ny;j++)for(int i=0;i<Nx;i++){
            int p=j*Nx+i;
            v[p]=(4*a[p]+a[j==0?p:p-Nx]+a[j==Ny-1?p:p+Nx]+a[i==0?p:p-1]+a[i==Nx-1?p:p+1])/8;
        }
        v[Nx*Ny]=cw/(double)ch;return v;
    }

    int Classify(int left,int right,int top,int bottom,double scale) {
        int cw,ch;
        var f=Feature(gold,w,left,top,right,bottom,out cw,out ch);
        if(f==null||ch<28*scale||ch>41*scale||cw<6*scale||cw>27*scale)return -1;
        int best=-1;double first=1000,next=1000;
        for(int d=0;d<10;d++){
            double distance=1000;
            foreach(var s in samples[d]){
                double cost=0;
                for(int k=0;k<Nx*Ny;k++){double t=s[k]-f[k];cost+=t*t;}
                double aspect=f[Nx*Ny]-s[Nx*Ny];cost+=13*aspect*aspect;
                distance=Math.Min(cost,distance);
            }
            if(distance<first){best=d;next=first;first=distance;}
            else next=Math.Min(next,distance);
        }
        if(first>(scale<.68?48:30)||next-first<Math.Max(1.15,first*.12))return -1;
        return best;
    }

    void Capture(Bitmap frame,Rectangle r){
        w=r.Width;h=r.Height;
        if(gold==null||gold.Length!=w*h||scan.Length!=w){
            light=new bool[w*h];gold=new bool[w*h];scan=new int[w];
        }
        var bits=frame.LockBits(r,ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
        try{
            for(int y=0;y<h;y++){
                Marshal.Copy(IntPtr.Add(bits.Scan0,y*bits.Stride),scan,0,w);
                for(int x=0;x<w;x++){
                    int v=scan[x],red=(v>>16)&255,g=(v>>8)&255,b=v&255;
                    int i=y*w+x;
                    light[i]=red>=213&&g>=199&&b>=163&&red-g<=27&&g-b<61&&red>=b-4;
                    gold[i]=red>=213&&g>=195&&b>=135&&red-g>=-2&&red-g<=27&&g-b>=24&&g-b<=69;
                }
            }
        }finally{frame.UnlockBits(bits);}
    }
    bool Bright(int x,int y){return x>=0&&x<w&&y>=0&&y<h&&light[y*w+x];}
    static int R(double a){return (int)Math.Round(a);}
    // The currency mark has a pair of long horizontal edges with bright side bars.
    bool Anchor(out int start,out int cy,out double unit,double typical){
        start=cy=0;unit=0;
        double quality=0;
        for(int y=1;y<h-1;y++){
            int run=0;
            for(int x=0;x<w;x++){
                if(light[y*w+x]){run++;continue;}
                int len=run;run=0;
                if(len<typical*38||len>typical*73)continue;
                int l=x-len;
                double s=len/54.0;
                int ct=y+R(s*10);
                if(ct<s*24||ct+s*24>=h||x+41*s>=w)continue;
                int vertical=0,baseLine=0,sign=0,blank=0;
                for(int i=0;i<12;i++){
                    int px=l+R((i+0.5)*len/12);
                    int py=y+R((4+i*2)*s);
                    if(Bright(px,y+R(29*s))||Bright(px,y+R(30*s))||Bright(px,y+R(28*s)))baseLine++;
                    if(Bright(l+R(s*1.4),py)||Bright(l,py)||Bright(l+1,py))vertical++;
                    if(Bright(x-1-R(1.4*s),py)||Bright(x-1,py)||Bright(x-2,py))vertical++;
                    if(Bright(l+R(10*s),py))sign++;
                    if(Bright(l+R(43*s),py))sign++;
                    if(!Bright(x+R(9*s),py))blank++;
                }
                if(baseLine<8||vertical<16||sign<6||blank<7)continue;
                double q=baseLine+vertical+sign*.25+blank*.3-5*Math.Abs(1-s/typical);
                if(q>quality){quality=q;start=x;cy=ct;unit=s;}
            }
        }
        return quality>0;
    }
    public int Read(Bitmap frame){
        if(frame==null||frame.Width<800||frame.Height<350)return -1;
        double scale=frame.Width/2560.0;
        int width=R(510*scale);
        Capture(frame,new Rectangle(frame.Width-width,0,width,R(150*scale)));
        int start,cy;double u;
        if(!Anchor(out start,out cy,out u,scale))return -1;
        int top=cy-R(19*u),bottom=cy+R(19*u);
        int begin=start+R(13*u),end=w-R(22*scale);
        if(top<0||bottom>=h||begin>=end)return -1;
        int result=0,count=0,previous=-1,run=0;
        for(int x=begin;x<=end;x++){
            int n=0;
            if(x<end)for(int y=top;y<=bottom;y++)if(gold[y*w+x])n++;
            if(n>=Math.Max(1,R(2.2*u))){run++;continue;}
            if(run==0)continue;
            int left=x-run;run=0;
            if(x-left<Math.Max(2,R(2.2*u)))continue;
            int minY=bottom,maxY=top;
            for(int j=top;j<=bottom;j++)for(int i=left;i<x;i++)if(gold[j*w+i]){minY=Math.Min(j,minY);maxY=Math.Max(j,maxY);}
            if(maxY-minY<14*u)continue; // sparkles or thousands separator
            if(count==0&&(left-start<12*u||left-start>40*u))return -1;
            if(count>0&&(left-previous>25*u||result==0))return -1;
            int digit=Classify(left,x-1,top,bottom,u);
            if(digit<0||++count>7)return -1;
            result=result*10+digit;previous=x;
        }
        // Reject a clipped or partial reading, including a missing last digit.
        if(count==0||w-previous<30*scale||w-previous>119*scale)return -1;
        return result;
    }
}