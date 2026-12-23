using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Microsoft.Win32.SafeHandles;

// This is the single non-Steam shortcut. The desktop app hands it exactly one launch
// while Play is pending. Never take commands from Steam launch options or disk.
internal static class Host {
    record Request(string File,string[] Args,string? PadMap);
    [DllImport("kernel32.dll")] static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipe,out uint id);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int MessageBoxW(nint hwnd,string message,string title,uint type);
    static int Main(){
        Process? game=null;
        try{
            using var link=new NamedPipeClientStream(".","Relay.ROM.Steam."+Process.GetCurrentProcess().SessionId,
                PipeDirection.InOut,PipeOptions.CurrentUserOnly);
            link.Connect(2500);
            if(!GetNamedPipeServerProcessId(link.SafePipeHandle,out var parent))return 2;
            using var relay=Process.GetProcessById((int)parent);
            if(!string.Equals(relay.MainModule?.FileName,Path.Combine(AppContext.BaseDirectory,"Relay.exe"),StringComparison.OrdinalIgnoreCase))return 2;
            using var reader=new BinaryReader(link,Encoding.UTF8,true);
            using var writer=new BinaryWriter(link,Encoding.UTF8,true);
            int length=reader.ReadInt32();
            if(length<=0 || length>131072)return 3;
            var request=JsonSerializer.Deserialize<Request>(reader.ReadBytes(length));
            if(request?.Args==null||!Path.IsPathFullyQualified(request.File)||!File.Exists(request.File)
                ||!request.File.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))return 3;
            var exe=Path.GetFileName(request.File).ToLowerInvariant();
            if(exe is "relay.exe" or "relay roms.exe" or "explorer.exe" ||
                (request.Args.Length>0 && exe is not ("retroarch.exe" or "pcsx2-qt.exe")))return 3;
            var plan=new ProcessStartInfo(request.File){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(request.File)!};
            foreach(string arg in request.Args)plan.ArgumentList.Add(arg);
            if(exe=="vodka-launcher.exe" && request.PadMap!=null)plan.Environment["SDL_GAMECONTROLLERCONFIG"]=request.PadMap;
            game=Process.Start(plan);
            writer.Write(game?.Id??0);writer.Flush();
            link.WaitForPipeDrain();
        }catch(TimeoutException){
            MessageBoxW(0,"Choose a game in Relay. Steam opens this shortcut automatically when you press Play.","Relay",0x40);
        }catch(Exception){ /* The requesting Relay window reports the failure. */ }
        if(game==null)return 1;
        using(game){game.WaitForExit();return game.ExitCode;}
    }
}

