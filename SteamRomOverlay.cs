using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;
using static Relay.Files;
namespace Relay;

internal static class SteamRomOverlay {
    internal static string HostPath=>Path.Combine(AppContext.BaseDirectory,"Relay ROMs.exe");
    internal static ulong Shortcut(KV shortcuts,string host) {
        foreach(var item in shortcuts.At("shortcuts").Values){
            if(!string.Equals(item.S("Exe").Trim().Trim('"'),host,StringComparison.OrdinalIgnoreCase)
                || item.S("AllowOverlay")=="0")continue;
            // Steam's game ID for a non-Steam shortcut contains its assigned app ID and type 2.
            if(uint.TryParse(item.S("appid"),out var id) && id!=0)return ((ulong)id<<32)|0x02000000UL;
        }
        return 0;
    }

    public static ulong Find(){
        try{
            if(!File.Exists(HostPath))return 0;
            var root=Reg(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath");
            var active=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam\ActiveProcess","ActiveUser",0);
            if(!Path.IsPathFullyQualified(root)||active is not int account||account==0)return 0;
            var path=Path.Combine(root,"userdata",unchecked((uint)account).ToString(),"config","shortcuts.vdf");
            if(!File.Exists(path))return 0;
            return Shortcut(KV.Binary(path),HostPath);
        }catch(Exception){return 0;} // Client is unavailable, switching users or rewriting shortcuts.
    }

    internal static bool Supported(ProcessStartInfo plan)=>!plan.UseShellExecute && plan.Arguments.Length==0 &&
        Path.IsPathFullyQualified(plan.FileName) && plan.FileName.EndsWith(".exe",StringComparison.OrdinalIgnoreCase) &&
        !Path.GetFileName(plan.FileName).Equals("explorer.exe",StringComparison.OrdinalIgnoreCase) &&
        !Path.GetFileName(plan.FileName).Equals("Relay ROMs.exe",StringComparison.OrdinalIgnoreCase) &&
        !Path.GetFileName(plan.FileName).Equals("Relay.exe",StringComparison.OrdinalIgnoreCase) &&
        (plan.ArgumentList.Count==0 || RomCollection.Retro(plan.FileName)||RomCollection.IsPcsx2(plan.FileName));

    internal static bool CanRoute(Game g,Preferences p)=>p.Overrides.ContainsKey(g.Id) ||
        g.Source is "local" or "rom" || ((g.Source is "origin" or "gog") && g.Target!="");

    [DllImport("kernel32.dll")] static extern bool GetNamedPipeClientProcessId(SafePipeHandle pipe,out uint id);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool QueryFullProcessImageNameW(SafeProcessHandle process,uint flags,StringBuilder name,ref int length);
    // Steam can hand back the PID before the emulator has initialized its module list.
    // Ask the kernel for the executable path instead of enumerating the new process's DLLs.
    static bool MatchesImage(Process process,string expected){
        int length=32768;
        var name=new StringBuilder(length);
        if(!QueryFullProcessImageNameW(process.SafeHandle,0,name,ref length))
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        return string.Equals(name.ToString(),Path.GetFullPath(expected),StringComparison.OrdinalIgnoreCase);
    }
    static bool IsHost(Process process){
        try{return MatchesImage(process,HostPath);}
        catch(Exception){return false;}
    }

    public static async Task<Process> Start(ulong shortcut,ProcessStartInfo plan,CancellationToken stop) {
        if(shortcut==0 || !Supported(plan))throw new InvalidOperationException("Steam shortcut is unavailable.");
        var hosts=Process.GetProcessesByName("Relay ROMs");
        try{
            if(hosts.Any(IsHost))throw new InvalidOperationException("Close the game using Relay’s Steam shortcut, or choose direct launch in Launch options.");
        }finally{foreach(var host in hosts)host.Dispose();}
        using var current=Process.GetCurrentProcess();
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(stop);
        timeout.CancelAfter(TimeSpan.FromSeconds(25));
        var token=timeout.Token;
        using var pipe=new NamedPipeServerStream("Relay.ROM.Steam."+current.SessionId,PipeDirection.InOut,1,
            PipeTransmissionMode.Byte,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);
        try {
            Process.Start(Launch.External("steam://rungameid/"+shortcut))?.Dispose();
            await pipe.WaitForConnectionAsync(token);
            if(!GetNamedPipeClientProcessId(pipe.SafePipeHandle,out var pid))throw new IOException();
            using var host=Process.GetProcessById((int)pid);
            if(!IsHost(host))throw new IOException();
            var padMap=Path.GetFileName(plan.FileName).Equals("vodka-launcher.exe",StringComparison.OrdinalIgnoreCase)
                && plan.Environment.TryGetValue("SDL_GAMECONTROLLERCONFIG",out var mapping)?mapping:null;
            var bytes=JsonSerializer.SerializeToUtf8Bytes(new {File=plan.FileName,Args=plan.ArgumentList.ToArray(),PadMap=padMap});
            if(bytes.Length>131072)throw new IOException();
            await pipe.WriteAsync(BitConverter.GetBytes(bytes.Length),token);
            await pipe.WriteAsync(bytes,token);
            var reply=new byte[sizeof(int)];
            await pipe.ReadExactlyAsync(reply,token);
            var game=Process.GetProcessById(BitConverter.ToInt32(reply));
            try {
                if(!MatchesImage(game,plan.FileName))throw new IOException("Unexpected game process.");
                return game;
            }catch{game.Dispose();throw;}
        }catch(Exception ex) when(!stop.IsCancellationRequested){
            // A missing acknowledgement can also mean the game started. Never launch a second copy.
            Log("Steam session",ex);
            throw new InvalidOperationException("Steam didn't confirm the game. Check Steam, or select direct launch in Launch options and try Play again.",ex);
        }
    }
}

internal sealed partial class Window {
    readonly CancellationTokenSource overlayStop=new();
    bool startingGame;
    async Task<Process?> StartGame(ProcessStartInfo plan,string gameId){
        if(startingGame)throw new InvalidOperationException("A game is already starting through Steam.");
        var id=(gameId.StartsWith("rom_")&&prefs.DisableRomOverlay) || prefs.DirectLaunch.Contains(gameId)
            || !SteamRomOverlay.Supported(plan)?0:SteamRomOverlay.Find();
        if(id==0)return Process.Start(plan);
        startingGame=true;
        try{
            Toast("Starting through Steam…");
            return await SteamRomOverlay.Start(id,plan,overlayStop.Token);
        }finally{startingGame=false;}
    }
}
