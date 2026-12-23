using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using System.Text;
namespace Relay;

// K10 HE ANSI wired VIA interface only. Query fixed HE commands, with no access to
// arbitrary keycodes, calibration, settings writes, bootloader, or macro storage.
internal sealed partial class Keychron : IDisposable {
    [StructLayout(LayoutKind.Sequential)]
    struct Device { public IntPtr Handle; public uint Type; }
    [StructLayout(LayoutKind.Sequential,Size=32)]
    struct Info {public uint Size,Type,Vendor,Product,Version; public ushort Page,Usage;}
    [DllImport("user32.dll",SetLastError=true)]
    static extern uint GetRawInputDeviceList([Out] Device[]? devices,ref uint count,uint size);
    [DllImport("user32.dll",EntryPoint="GetRawInputDeviceInfoW",ExactSpelling=true)]
    static extern uint DeviceInfo(IntPtr device,uint command,ref Info info,ref uint size);
    [DllImport("user32.dll",EntryPoint="GetRawInputDeviceInfoW",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern uint DevicePath(IntPtr device,uint command,StringBuilder path,ref uint length);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern SafeFileHandle CreateFile(string name,uint access,uint share,IntPtr attributes,uint disposition,uint flags,IntPtr template);
    [DllImport("hid.dll")][return:MarshalAs(UnmanagedType.U1)]
    static extern bool HidD_GetPreparsedData(SafeFileHandle handle,out IntPtr data);
    [DllImport("hid.dll")][return:MarshalAs(UnmanagedType.U1)]
    static extern bool HidD_FreePreparsedData(IntPtr data);
    [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr data,[Out] ushort[] caps);
    readonly FileStream io;
    static string Locate(){
        uint n=0,size=(uint)Marshal.SizeOf<Device>();
        if(GetRawInputDeviceList(null,ref n,size)==uint.MaxValue||n==0)throw new IOException("Device list unavailable.");
        var entries=new Device[n+8];n=(uint)entries.Length;
        var count=GetRawInputDeviceList(entries,ref n,size);
        if(count==uint.MaxValue)throw new IOException("Reconnect the keyboard and retry.");
        var paths=new List<string>();
        for(int i=0;i<count;i++){
            if(entries[i].Type!=2)continue;
            var handle=entries[i].Handle;uint len=32;var info=new Info{Size=len};
            if(DeviceInfo(handle,0x2000000b,ref info,ref len)==uint.MaxValue||info.Vendor!=0x3434||info.Product!=0x0ea0||info.Page!=0xff60||info.Usage!=0x61)continue;
            var path=new StringBuilder(1024);len=1024;
            if(DevicePath(handle,0x20000007,path,ref len)!=uint.MaxValue&&path.ToString().StartsWith(@"\\?\HID#VID_3434&PID_0EA0&MI_01#",StringComparison.OrdinalIgnoreCase))paths.Add(path.ToString());
        }
        if(paths.Count!=1)throw new IOException("Connect one K10 HE ANSI by USB in cable mode.");
        return paths[0];
    }
    public Keychron(){
        var handle=CreateFile(Locate(),0xc0000000,3,IntPtr.Zero,3,0x40000000,IntPtr.Zero);
        try{
            if(handle.IsInvalid||!HidD_GetPreparsedData(handle,out var data))throw new IOException("Close other keyboard configuration tools and retry.");
            try{
                var caps=new ushort[32];
                if(HidP_GetCaps(data,caps)!=0x110000||caps[0]!=0x61||caps[1]!=0xff60||caps[2]!=33||caps[3]!=33)
                    throw new IOException("Unexpected K10 HE interface.");
            }finally{HidD_FreePreparsedData(data);}
            io=new FileStream(handle,FileAccess.ReadWrite,1,true);
        }catch{handle.Dispose();throw;}
    }
    public void Dispose()=>io.Dispose();
    private async Task<byte[]> Query(CancellationToken ct,byte command,params byte[] args){
        if(command is not (0x01 or 0x10 or 0x12 or 0x22 or 0x30))throw new InvalidOperationException();
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(450);
        var report=new byte[33];report[1]=0xa9;report[2]=command;args.CopyTo(report,3);
        await io.WriteAsync(report,timeout.Token).ConfigureAwait(false);
        var response=new byte[33];
        int n=await io.ReadAsync(response,timeout.Token).ConfigureAwait(false);
        if(n!=33||response[0]!=0||response[1]!=0xa9||response[2]!=command)throw new IOException("Unexpected HE response. Close Keychron Launcher and retry.");
        return response[1..];
    }
    internal static readonly (byte row,byte col)[] Keys=[(2,2),(3,1),(3,2),(3,3)]; // W A S D
    internal Task<byte[]> Version(CancellationToken ct)=>Query(ct,1);
    internal Task<byte[]> InfoReport(CancellationToken ct)=>Query(ct,0x10);
    internal Task<byte[]> Mode(CancellationToken ct)=>Query(ct,0x22);
    internal Task<byte[]> Travel(int key,CancellationToken ct)=>Query(ct,0x30,Keys[key].row,Keys[key].col);
    internal Task<byte[]> Map(byte profile,int key,int stride,CancellationToken ct){
        var index=(1+Keys[key].row*21+Keys[key].col)*stride;
        return Query(ct,0x12,profile,(byte)index,(byte)(index>>8),(byte)stride);
    }
}
