using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace Relay;

internal sealed partial class Keychron {
    public async Task<int> Verify(CancellationToken ct){
        var version=await Version(ct);
        var info=await InfoReport(ct);
        if(version[2]!=4||info[3]!=3||info[2]>2||BitConverter.ToUInt16(info,4)!=980)
            throw new IOException("This test needs the K10 HE ANSI with HE protocol 4 and three profiles.");
        byte[] expected=[3,0,2,1];
        for(int k=0;k<4;k++){
            var report=await Map(2,k,4,ct);
            int offset=4*(Keys[k].row*21+Keys[k].col+1);
            if(report[2]!=2||BitConverter.ToUInt16(report,3)!=offset||report[5]!=4||
                (report[8]>>4)!=4||report[9]!=expected[k])
                throw new IOException("Set Profile 3 to Gamepad Analog with WASD mapped to the left stick in Keychron Launcher.");
        }
        var flags=await Mode(ct);
        if(flags[2]!=0)throw new IOException("Gamepad options unavailable.");
        if((flags[3]&1)!=0)throw new IOException("This test targets the USB joystick interface. Xbox mode uses a different input path.");
        return info[2]+1;
    }
    internal async Task<int[]> Depths(CancellationToken ct){
        var values=new int[4];
        for(int k=0;k<4;k++){
            var report=await Travel(k,ct);
            if(report[2]!=0||report[3]!=Keys[k].row||report[4]!=Keys[k].col||report[5]>50)
                throw new IOException("Key travel unavailable. Close Keychron Launcher and try again.");
            values[k]=report[5];
        }
        return values;
    }
}

// Windows provides the actual joystick output independently of the switch travel query.
internal static class HEStick {
    [DllImport("winmm.dll")] static extern uint joyGetNumDevs();
    [DllImport("winmm.dll",ExactSpelling=true)] static extern uint joyGetDevCapsW(UIntPtr id,[Out] byte[] caps,uint size);
    [DllImport("winmm.dll")] static extern uint joyGetPosEx(uint id,[In,Out] uint[] state);
    internal static uint Locate(){
        for(uint i=0;i<joyGetNumDevs();i++){
            byte[] caps=new byte[728];
            if(joyGetDevCapsW(i,caps,(uint)caps.Length)==0&&BitConverter.ToUInt16(caps,0)==0x3434&&BitConverter.ToUInt16(caps,2)==0x0ea0)return i;
        }
        throw new IOException("Windows has no K10 HE joystick. Reconnect using the USB cable.");
    }
    internal static (int x,int y) Position(uint id){
        var state=new uint[13];state[0]=52;state[1]=3;
        if(joyGetPosEx(id,state)!=0)throw new IOException("The keyboard joystick disconnected.");
        return (Normalize(state[2]),Normalize(state[3]));
    }
    internal static int Normalize(uint value)=>(int)Math.Round(Math.Clamp((value-32767.5)/32767.5,-1,1)*100);
}

internal static class AnalogTest {
    const string Root=@"C:\Games\GTA6-Vodka-0.9.0";
    const string Target=Root+@"\vodka-launcher.exe";
    const string Sdl=Root+@"\SDL3.dll";
    internal const string Guid="0300dc1834340000a00e000000000000";
    const string Hint="SDL_GAMECONTROLLERCONFIG";
    internal static string Mapping(string mode){
        string axes=mode switch{
            "foot"=>"leftx:a0,lefty:a1",
            "drive"=>"leftx:a0,lefttrigger:+a1,righttrigger:-a1",
            "foot-flip"=>"leftx:a0,lefty:a1~",
            "drive-flip"=>"leftx:a0,lefttrigger:-a1,righttrigger:+a1",
            _=>throw new ArgumentException("Select an analog preset.")
        };
        return Guid+",Keychron K10 HE,"+axes+",platform:Windows,";
    }
    internal static ProcessStartInfo Plan(string mode){
        var map=Mapping(mode);
        var p=new ProcessStartInfo(Target){UseShellExecute=false,WorkingDirectory=Root};
        var original=p.Environment.TryGetValue(Hint,out var current)?current??"":"";
        var others=original.Split('\n',StringSplitOptions.RemoveEmptyEntries)
            .Where(line=>!line.Trim().StartsWith(Guid+",",StringComparison.OrdinalIgnoreCase));
        p.Environment[Hint]=string.Join("\n",others.Append(map));
        return p;
    }
    internal static bool Present=>File.Exists(Target)&&File.Exists(Sdl);
    internal static bool Running(){
        foreach(string name in new[]{"vodka-launcher","vodka"}){
            var active=Process.GetProcessesByName(name);
            foreach(var p in active)p.Dispose();
            if(active.Length>0)return true;
        }
        return false;
    }
    internal static ProcessStartInfo CheckedPlan(string mode){
        if(!Present)throw new IOException("VODKA 0.9.1 was not found.");
        if(Running())throw new IOException("Close VODKA and its launcher before starting a mapped session.");
        using var file=File.OpenRead(Sdl);
        if(Convert.ToHexString(SHA256.HashData(file))!="66844F10251CC1C10619ED5D8E4E3224F564900EE6D69BA87D63DE782ADDAE40")
            throw new IOException("The SDL version has changed since this mapping was tested.");
        return Plan(mode);
    }
}

internal sealed partial class Window {
    internal const int ShowAnalog=0x8000+517;
    CancellationTokenSource? analogSession;
    bool openingAnalog;
    long analogHeartbeat;
    readonly SemaphoreSlim heReader=new(1,1);
    void StopAnalog(){
        var old=analogSession;analogSession=null;old?.Cancel();
    }
    void StartAnalog(){
        if(IsDisposed||Disposing||shop!=null)return;
        StopAnalog();
        analogHeartbeat=Environment.TickCount64;
        var owner=analogSession=new();
        _=WatchAnalog(owner);
    }
    async Task WatchAnalog(CancellationTokenSource owner){
        var ct=owner.Token;
        try{
            await heReader.WaitAsync(ct);
            try{
                using var keyboard=await Task.Run(()=>new Keychron(),ct);
                int profile=await keyboard.Verify(ct);
                uint joystick=HEStick.Locate();
                long next=0;
                while(!ct.IsCancellationRequested&&analogSession==owner&&!Disposing&&!IsDisposed){
                    if(Environment.TickCount64-analogHeartbeat>4000||(!test&&!ContainsFocus))break;
                    if(Environment.TickCount64>=next){
                        var info=await keyboard.InfoReport(ct);
                        var mode=await keyboard.Mode(ct);
                        if(info[2]>2||info[3]!=3||mode[2]!=0)throw new IOException("Check the K10 HE connection.");
                        profile=info[2]+1;
                        if(ct.IsCancellationRequested)return;
                        Send(new{type="heInfo",profile,typing=(mode[3]&2)!=0,present=AnalogTest.Present,running=AnalogTest.Running()});
                        next=Environment.TickCount64+750;
                    }
                    var depth=await keyboard.Depths(ct);
                    var (x,y)=HEStick.Position(joystick);
                    if(ct.IsCancellationRequested)return;
                    Send(new{type="heFrame",depth,x,y});
                    await Task.Delay(55,ct);
                }
            }finally{heReader.Release();}
        }catch(Exception ex){
            if(!ct.IsCancellationRequested&&!IsDisposed&&!Disposing)Send(new{type="heError",text=ex is IOException?ex.Message:"Keyboard did not respond. Use cable mode and close Keychron Launcher."});
        }finally{
            if(analogSession==owner)analogSession=null;
            owner.Dispose();
        }
    }
    async Task StartMappedSession(string mode){
        if(test||openingAnalog||shop!=null||analogSession==null||!ContainsFocus)return;
        openingAnalog=true;
        StopAnalog();
        try{
            await heReader.WaitAsync();
            try{
                using var keyboard=new Keychron();
                var current=await keyboard.Verify(CancellationToken.None);
                if(current!=3)throw new IOException("Press Fn + P + C for Profile 3 before launching.");
                HEStick.Locate();
            }finally{heReader.Release();}
            if(!ContainsFocus||Disposing||IsDisposed)return;
            var plan=AnalogTest.CheckedPlan(mode);
            using var process=await StartGame(plan,"local_"+Files.Hash(plan.FileName.ToUpperInvariant()));
            Toast("Test launcher opened. Start the game there. Use your previous HE profile after play.");
        }finally{
            openingAnalog=false;
            if(!IsDisposed&&!Disposing&&ContainsFocus)Send(new{type="heRecheck"});
        }
    }
}
