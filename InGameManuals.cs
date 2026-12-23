using System.Diagnostics;
using System.Runtime.InteropServices;
using static Relay.Files;

namespace Relay;

// Follow only emulator processes launched by this instance. Register the shortcut while
// one of their windows is active, with no keyboard hook or changes to emulator mappings.
internal sealed partial class Window {
    const int GameBookHotkey=0x524D;
    const uint NoRepeat=0x4000;
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint processId);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hwnd,int command);
    [DllImport("user32.dll",SetLastError=true)] static extern bool RegisterHotKey(IntPtr hwnd,int id,uint modifiers,uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd,int id);

    sealed class PlaySession(Game game,Process process) {
        public readonly Game Game=game;
        public readonly Process Process=process;
        public IntPtr GameWindow;
        public ManualReader? Reader;
        public readonly CancellationTokenSource Stop=new();
        public void End(){
            Stop.Cancel();
            Reader?.Close();
            Process.Dispose();
            Stop.Dispose();
        }
    }
    readonly Dictionary<int,PlaySession> playing=[];
    readonly System.Windows.Forms.Timer manualFocus=new(){Interval=100};
    bool manualKey,manualKeyWarning;

    bool HasBook(Game game)=>prefs.Manuals.TryGetValue(game.Group,out var path)
        ? File.Exists(path) : library.Roms.Media.GetValueOrDefault(game.Group)?.Manual!=null;

    void WatchGameManual(Game game,Process process) {
        if(!HasBook(game) || process.HasExited){process.Dispose();return;}
        int pid=process.Id;
        if(playing.Remove(pid,out var old))old.End();
        playing[pid]=new PlaySession(game,process);
        if(playing.Count==1){
            manualFocus.Tick-=FollowGameFocus;
            manualFocus.Tick+=FollowGameFocus;
            manualFocus.Start();
        }
        FollowGameFocus(null,EventArgs.Empty);
    }

    static int WindowPid(IntPtr hwnd){
        if(hwnd==IntPtr.Zero)return 0;
        GetWindowThreadProcessId(hwnd,out uint pid);
        return (int)pid;
    }
    PlaySession? ActiveBook(IntPtr hwnd) {
        if(playing.TryGetValue(WindowPid(hwnd),out var game) && !game.Process.HasExited)return game;
        foreach(var s in playing.Values)
            if(s.Reader is {Visible:true,IsHandleCreated:true} reader && reader.Handle==hwnd && !s.Process.HasExited)return s;
        return null;
    }
    void FollowGameFocus(object? _,EventArgs args) {
        foreach(var pair in playing){
            if(!pair.Value.Process.HasExited)continue;
            playing.Remove(pair.Key);
            pair.Value.End();
        }
        if(playing.Count==0)manualFocus.Stop();
        var active=playing.Count==0?null:ActiveBook(GetForegroundWindow());
        bool wanted=active!=null && (active.Reader is {Visible:true} || HasBook(active.Game));
        if(!wanted){
            if(manualKey)UnregisterHotKey(Handle,GameBookHotkey);
            manualKey=manualKeyWarning=false;
            return;
        }
        if(manualKey || manualKeyWarning)return;
        manualKey=RegisterHotKey(Handle,GameBookHotkey,NoRepeat,(uint)Keys.F10);
        if(!manualKey){
            manualKeyWarning=true;
            Toast("F10 is in use. Switch to Relay and choose Read manual.");
        }
    }
    void ToggleGameManual() {
        if(!manualKey || IsDisposed || Disposing)return;
        var foreground=GetForegroundWindow();
        var s=ActiveBook(foreground);
        if(s==null)return;
        if(s.Reader is {IsHandleCreated:true} r && r.Handle==foreground){BackToGame(s);return;}
        if(!HasBook(s.Game))return;
        s.GameWindow=foreground;
        OpenGameBook(s);
    }

    void OpenGameBook(PlaySession s) {
        if(s.Reader==null || s.Reader.IsDisposed){
            var area=Screen.FromHandle(s.GameWindow).WorkingArea;
            var reader=new ManualReader(s.Game.Title,null,()=>BackToGame(s)){
                StartPosition=FormStartPosition.Manual
            };
            if(test){reader.Opacity=0;reader.ShowInTaskbar=false;}
            int w=Math.Min(area.Width,1100),h=Math.Min(area.Height,1000);
            reader.Bounds=new Rectangle(area.X+(area.Width-w)/2,area.Y+(area.Height-h)/2,w,h);
            reader.FormClosing+=(_,e)=>{
                if(e.CloseReason==CloseReason.UserClosing && !s.Stop.IsCancellationRequested){
                    e.Cancel=true;BackToGame(s);
                }
            };
            s.Reader=reader;
        }
        var view=s.Reader;
        if(view.WindowState==FormWindowState.Minimized)view.WindowState=FormWindowState.Normal;
        if(!view.Visible)view.Show();
        view.Activate();
        SetForegroundWindow(view.Handle);
        if(view.Ready)return;
        if(prefs.Manuals.TryGetValue(s.Game.Group,out var path)){
            _=view.LoadForGame(()=>Task.FromResult(path),false);
        }else if(library.Roms.Media.GetValueOrDefault(s.Game.Group)?.Manual is Booklet book){
            var token=s.Stop.Token;
            _=view.LoadForGame(()=>Task.Run(()=>book.Fetch(token),token),!book.Cached);
        }
    }
    void BackToGame(PlaySession s) {
        if(s.Stop.IsCancellationRequested)return;
        if(!s.Process.HasExited && WindowPid(s.GameWindow)==s.Process.Id){
            if(IsIconic(s.GameWindow))ShowWindow(s.GameWindow,9);
            SetForegroundWindow(s.GameWindow);
        }
        s.Reader?.Hide();
    }
    void StopGameManuals(){
        manualFocus.Stop();manualFocus.Dispose();
        if(manualKey)UnregisterHotKey(Handle,GameBookHotkey);
        manualKey=false;
        foreach(var s in playing.Values)s.End();
        playing.Clear();
    }
}
