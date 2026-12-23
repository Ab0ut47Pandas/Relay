using System.ComponentModel;
using static Relay.Files;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using System.Text;

namespace Relay;

internal record PadInfo(string Name,string Hardware,string Mode,bool Auxiliary=false);
internal static class ControllerDevices {
    // Read Windows' list of game-control interfaces. No input subscription, exclusive handle or output reports.
    [StructLayout(LayoutKind.Sequential)]
    struct Device { public IntPtr Handle; public uint Type; }
    [StructLayout(LayoutKind.Sequential,Size=32)]
    struct Info {
        public uint Size,Type,Vendor,Product,Version;
        public ushort UsagePage,Usage;
    }
    [DllImport("user32.dll",SetLastError=true)]
    static extern uint GetRawInputDeviceList([Out] Device[]? devices,ref uint count,uint size);
    [DllImport("user32.dll",EntryPoint="GetRawInputDeviceInfoW",SetLastError=true)]
    static extern uint DeviceInfo(IntPtr device,uint command,ref Info info,ref uint size);
    [DllImport("user32.dll",EntryPoint="GetRawInputDeviceInfoW",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern uint DevicePath(IntPtr device,uint command,StringBuilder path,ref uint length);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern SafeFileHandle CreateFile(string name,uint access,uint share,IntPtr attributes,uint disposition,uint flags,IntPtr template);
    [DllImport("hid.dll")]
    [return:MarshalAs(UnmanagedType.U1)]
    static extern bool HidD_GetProductString(SafeFileHandle device,[Out] byte[] buffer,uint size);
    static string ProductName(string path){
        if(!path.StartsWith(@"\\?\HID#",StringComparison.OrdinalIgnoreCase))return "";
        using var h=CreateFile(path,0,3,IntPtr.Zero,3,0,IntPtr.Zero);
        var buffer=new byte[512];
        if(h.IsInvalid||!HidD_GetProductString(h,buffer,(uint)buffer.Length))return "";
        var name=Encoding.Unicode.GetString(buffer).Split('\0')[0].Trim();
        return name.Length<=100&&!name.Any(char.IsControl)?name:"";
    }
    internal static PadInfo? Identify(uint vid,uint pid,ushort page,ushort usage,string product,bool ig){
        if(page!=1||usage is not (4 or 5 or 8))return null;
        var id=$"{vid:X4}:{pid:X4}";
        return id switch {
            "3537:10B8"=>new("GameSir G7 Pro 8K",id,"Native HID"),
            "3537:10C6"=>new("GameSir G7 Pro 8K",id,"XInput"),
            "2DC8:6012"=>new("8BitDo Ultimate 2 Wireless",id,"Native HID"),
            "2DC8:310B"=>new("8BitDo Ultimate 2 Wireless",id,"XInput"),
            "3434:0EA0"=>new("Keychron K10 HE",id,"Keyboard gamepad interface",true),
            "054C:0CE6"=>new("DualSense",id,"HID"),
            "054C:0DF2"=>new("DualSense Edge",id,"HID"),
            "054C:09CC" or "054C:05C4"=>new("DualShock 4",id,"HID"),
            _=>new(product!=""?product:usage==4?"Joystick":usage==8?"Multi-axis controller":"Gamepad",id,
                ig?"XInput interface":usage==4?"HID joystick":"HID interface")
        };
    }
    internal static List<PadInfo> Read(){
        var pads=new List<PadInfo>();
        uint count=0,size=(uint)Marshal.SizeOf<Device>();
        if(GetRawInputDeviceList(null,ref count,size)==uint.MaxValue)throw new Win32Exception();
        for(int attempt=0;attempt<3;attempt++){
            if(count==0)return pads;
            var devices=new Device[count];
            var n=GetRawInputDeviceList(devices,ref count,size);
            if(n==uint.MaxValue){
                if(Marshal.GetLastWin32Error()==122)continue;
                throw new Win32Exception();
            }
            for(int i=0;i<n;i++){
                var item=devices[i];
                if(item.Type!=2)continue;
                uint len=(uint)Marshal.SizeOf<Info>();
                var info=new Info{Size=len};
                if(DeviceInfo(item.Handle,0x2000000b,ref info,ref len)==uint.MaxValue||info.UsagePage!=1||info.Usage is not (4 or 5 or 8))continue;
                var path=new StringBuilder(1024);
                uint chars=(uint)path.Capacity;
                var instance=DevicePath(item.Handle,0x20000007,path,ref chars)==uint.MaxValue?"":path.ToString();
                var pad=Identify(info.Vendor,info.Product,info.UsagePage,info.Usage,ProductName(instance),
                    instance.Contains("&IG_",StringComparison.OrdinalIgnoreCase));
                if(pad!=null)pads.Add(pad);
            }
            return pads.OrderBy(p=>p.Auxiliary).ThenBy(p=>p.Name).ThenBy(p=>p.Hardware).ToList();
        }
        throw new IOException("Device list is changing.");
    }
}

internal static class SteamInput {
    internal static bool Supported(Game g)=>g.Source=="steam"&&g.Id.StartsWith("steam_",StringComparison.Ordinal)&&
        g.Key.All(char.IsAsciiDigit)&&uint.TryParse(g.Key,out var n)&&n>0;
    public static ProcessStartInfo Open(Library lib,string id){
        if(!lib.Clients.ContainsKey("steam"))throw new InvalidOperationException("Steam is unavailable. Install it and refresh the library.");
        if(id=="settings")return Launch.External("steam://open/settings/controller");
        if(!lib.Games.TryGetValue(id,out var game)||!Supported(game))throw new InvalidOperationException("Choose a Steam game for this layout.");
        return Launch.External("steam://gameproperties/"+game.Key+"/controller");
    }
}

internal sealed partial class Window {
    bool deviceScan,scanAgain;
    int deviceChange;
    protected override void WndProc(ref Message m){
        if(m.Msg==0x0312 && m.WParam==GameBookHotkey){
            ToggleGameManual();return;
        }
        if(m.Msg==ShowAnalog && !test && started && !busy && !IsDisposed && !Disposing && shop==null){
            Send(new{type="openAnalog"});return;
        }
        base.WndProc(ref m);
        if(m.Msg==0x0219 && m.WParam.ToInt64() is 7 or 0x8000 or 0x8004 && started&&!IsDisposed&&!Disposing)
            _=DeviceChanged(++deviceChange);
    }
    async Task DeviceChanged(int sequence){
        await Task.Delay(700);
        if(sequence==deviceChange&&!IsDisposed&&!Disposing)await ReadControllers();
    }
    async Task ReadControllers(){
        if(deviceScan){scanAgain=true;return;}
        deviceScan=true;
        try{
            do{
                scanAgain=false;
                List<PadInfo> pads=[];
                bool failed=false;
                try{pads=await Task.Run(ControllerDevices.Read);}
                catch(Exception ex){failed=true;Log("Controllers",ex);}
                if(IsDisposed||Disposing||web.IsDisposed)return;
                Send(new{type="pads",pads,failed});
            }while(scanAgain);
        }catch(Exception ex){if(!IsDisposed)Log("Controller refresh",ex);}
        finally{deviceScan=false;}
    }
}
