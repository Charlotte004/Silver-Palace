using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

// Desktop Duplication via the Windows DXGI 1.2 and D3D11 interfaces. Only
// attach to a single output whose entire desktop rectangle is the game.
// The small interop layer keeps the standalone .NET Framework build.
internal sealed class DesktopFrames : IDisposable {
    static readonly Guid Factory1=new Guid("770aae78-f26f-4dba-a829-253c83d1b387");
    static readonly Guid Output1=new Guid("00cddea8-939b-4b83-a340-a685226666cc");
    static readonly Guid Texture2D=new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");
    const int NotFound=unchecked((int)0x887a0002), Timeout=unchecked((int)0x887a0027);
    const int BGRA=87,Staging=3,CpuRead=0x20000,MapRead=1;
    // Vtable indices include IUnknown and the parent interface(s).
    const int EnumAdapters1=12, EnumOutputs=7, GetOutputDesc=7, DuplicateOutput=22;
    const int AcquireNextFrame=8, ReleaseFrame=14, GetTextureDesc=10, CreateTexture2D=5;
    const int Map=14, Unmap=15, CopyResource=47;
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct OutputDesc {
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string Name;
        public int Left,Top,Right,Bottom,Attached,Rotation;
        public IntPtr Monitor;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct FrameInfo {
        public long Present, Mouse;
        public int Frames,Coalesced,Masked,PointerX,PointerY,Visible,Metadata,Shape;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct TextureDesc {
        public int Width,Height,MipLevels,ArraySize,Format,Count,Quality,Usage,Bind,Access,Misc;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Mapped { public IntPtr Data;public int Pitch,DepthPitch; }
    [DllImport("dxgi.dll"),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    static extern int CreateDXGIFactory1(ref Guid iid,out IntPtr factory);
    [DllImport("d3d11.dll"),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    static extern int D3D11CreateDevice(IntPtr adapter,int type,IntPtr module,int flags,IntPtr levels,
        int count,int sdk,out IntPtr device,out int level,out IntPtr context);
    delegate int Enumerate(IntPtr self,int index,out IntPtr item);
    delegate int Describe(IntPtr self,out OutputDesc desc);
    delegate int Duplicate(IntPtr self,IntPtr device,out IntPtr duplication);
    delegate int Acquire(IntPtr self,int timeout,out FrameInfo info,out IntPtr resource);
    delegate int ReleaseCurrent(IntPtr self);
    delegate void DescribeTexture(IntPtr self,out TextureDesc desc);
    delegate int Allocate(IntPtr self,ref TextureDesc desc,IntPtr initial,out IntPtr result);
    delegate void Copy(IntPtr self,IntPtr dst,IntPtr src);
    delegate int LockTexture(IntPtr self,IntPtr resource,int sub,int type,int flags,out Mapped data);
    delegate void UnlockTexture(IntPtr self,IntPtr resource,int sub);
    static T Method<T>(IntPtr obj,int index) where T:class {
        if(obj==IntPtr.Zero)throw new InvalidOperationException("DXGI interface unavailable");
        IntPtr ptr=Marshal.ReadIntPtr(Marshal.ReadIntPtr(obj),index*IntPtr.Size);
        return (T)(object)Marshal.GetDelegateForFunctionPointer(ptr,typeof(T));
    }
    static void Check(int hr){if(hr<0)Marshal.ThrowExceptionForHR(hr,new IntPtr(-1));}
    static void Drop(ref IntPtr ptr){
        if(ptr!=IntPtr.Zero){Marshal.Release(ptr);ptr=IntPtr.Zero;}
    }
    IntPtr device,context,duplication,staging;
    int[] row;
    Size size;
    public void Dispose(){
        Drop(ref staging);Drop(ref duplication);Drop(ref context);Drop(ref device);
    }
    public void Open(Rectangle area){
        Dispose();
        IntPtr factory=IntPtr.Zero,adapter=IntPtr.Zero,output=IntPtr.Zero,output1=IntPtr.Zero;
        try{
            Guid id=Factory1;
            Check(CreateDXGIFactory1(ref id,out factory));
            for(int a=0;;a++){
                int hr=Method<Enumerate>(factory,EnumAdapters1)(factory,a,out adapter);
                if(hr==NotFound)break;
                Check(hr);
                try{
                    for(int n=0;;n++){
                        hr=Method<Enumerate>(adapter,EnumOutputs)(adapter,n,out output);
                        if(hr==NotFound)break;
                        Check(hr);
                        try{
                            OutputDesc d;
                            Check(Method<Describe>(output,GetOutputDesc)(output,out d));
                            if(d.Attached==0||d.Rotation>1||area!=Rectangle.FromLTRB(d.Left,d.Top,d.Right,d.Bottom))continue;
                            id=Output1;
                            Check(Marshal.QueryInterface(output,ref id,out output1));
                            int level;
                            Check(D3D11CreateDevice(adapter,0,IntPtr.Zero,0x20,IntPtr.Zero,0,7,out device,out level,out context));
                            Check(Method<Duplicate>(output1,DuplicateOutput)(output1,device,out duplication));
                            size=area.Size;row=new int[area.Width];
                            return;
                        }finally{Drop(ref output1);Drop(ref output);}
                    }
                }finally{Drop(ref adapter);}
            }
            throw new NotSupportedException("No matching DXGI output");
        }catch{Dispose();throw;}
        finally{Drop(ref factory);}
    }
    public bool Read(Bitmap destination){
        if(destination.Size!=size||destination.PixelFormat!=PixelFormat.Format32bppRgb)
            throw new ArgumentException("DXGI target mismatch");
        IntPtr frame=IntPtr.Zero,texture=IntPtr.Zero;
        FrameInfo info;
        int hr=Method<Acquire>(duplication,AcquireNextFrame)(duplication,8,out info,out frame);
        if(hr==Timeout)return false;
        Check(hr);
        try{
            // A pointer-only update does not confirm a new game frame.
            if(info.Present==0||info.Masked!=0)return false;
            Guid id=Texture2D;
            Check(Marshal.QueryInterface(frame,ref id,out texture));
            TextureDesc desc;
            Method<DescribeTexture>(texture,GetTextureDesc)(texture,out desc);
            if(desc.Width!=size.Width||desc.Height!=size.Height||desc.Format!=BGRA||
                desc.MipLevels!=1||desc.ArraySize!=1||desc.Count!=1)throw new NotSupportedException("DXGI mode changed");
            if(staging==IntPtr.Zero){
                desc.Bind=desc.Misc=0;desc.Usage=Staging;desc.Access=CpuRead;
                Check(Method<Allocate>(device,CreateTexture2D)(device,ref desc,IntPtr.Zero,out staging));
            }
            Method<Copy>(context,CopyResource)(context,staging,texture);
            Mapped mapped;
            Check(Method<LockTexture>(context,Map)(context,staging,0,MapRead,0,out mapped));
            try{
                if(mapped.Data==IntPtr.Zero||mapped.Pitch<size.Width*4)throw new InvalidOperationException("DXGI row size");
                var data=destination.LockBits(new Rectangle(Point.Empty,size),ImageLockMode.WriteOnly,PixelFormat.Format32bppRgb);
                try{
                    for(int y=0;y<size.Height;y++){
                        Marshal.Copy(IntPtr.Add(mapped.Data,y*mapped.Pitch),row,0,row.Length);
                        Marshal.Copy(row,0,IntPtr.Add(data.Scan0,y*data.Stride),row.Length);
                    }
                }finally{destination.UnlockBits(data);}
            }finally{Method<UnlockTexture>(context,Unmap)(context,staging,0);}
        }finally{
            Drop(ref texture);Drop(ref frame);
            Check(Method<ReleaseCurrent>(duplication,ReleaseFrame)(duplication));
        }
        return true;
    }
}
