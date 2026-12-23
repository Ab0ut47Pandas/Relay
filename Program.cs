using System.Text.Json;
using System.Runtime.InteropServices;
using static Relay.Files;
namespace Relay;
internal static class Program {
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr hwnd,int mode);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hwnd,uint msg,IntPtr w,IntPtr l);
    [STAThread]
    static void Main(string[] args){
        Directory.CreateDirectory(Home);
        ApplicationConfiguration.Initialize();
        try {
            bool diagnostic=args.Contains("--test-ui")||args.Contains("--test-stores");
            using var single=new Mutex(true,diagnostic?@"Local\RelayLibrary.Diagnostics":@"Local\RelayLibrary.Desktop",out var fresh);
            if(!fresh) {
                bool analog=args.Length==1&&args[0]=="--analog";
                if(args.Length>0&&!analog){Environment.ExitCode=2;return;}
                foreach(var other in System.Diagnostics.Process.GetProcessesByName("Relay")) {
                    if(other.Id==Environment.ProcessId || other.MainWindowTitle!="Relay") continue;
                    var hwnd=other.MainWindowHandle;
                    if(IsIconic(hwnd))ShowWindowAsync(hwnd,9);
                    SetForegroundWindow(hwnd);
                    if(analog)PostMessage(hwnd,Window.ShowAnalog,IntPtr.Zero,IntPtr.Zero);
                    break;
                }
                return;
            }
            if(args.Length==2 && args[0]=="--index-history"){
                ReleaseHistory.Import(Path.GetFullPath(args[1]),CancellationToken.None);
                return;
            }
            if(args.Contains("--index-ra")){
                var lib=new Library{Roms=RomCollection.Load()};
                lib.Local(Read<Preferences>(Settings));
                var ra=lib.Roms.Ra;
                ra.Index(lib.Games.Values);
                ra.Persist();
                lib.Local(Read<Preferences>(Settings));
                Directory.CreateDirectory("artifacts");
                File.WriteAllText(@"artifacts\ra-summary.json",JsonSerializer.Serialize(ra.Summary(lib.Games.Values),Json));
                return;
            }
            if(args.Contains("--audit")){
                var lib=Library.Scan();
                var p=Read<Preferences>(Settings);
                lib.Local(p);
                var stats=new { lib.Warnings,clients=lib.Clients.Keys,active=lib.Active,contacts=lib.Friends.Count,summary=lib.Games.Values.GroupBy(g=>g.Source).Select(gs=>new {
                    source=gs.Key,count=gs.Count(),installed=gs.Count(g=>g.Installed),awards=gs.Sum(g=>g.Total),earned=gs.Sum(g=>g.Unlocked),covers=gs.Count(g=>g.Cover!=""),hero=gs.Count(g=>g.Hero!=""),software=gs.Count(g=>g.Software)
                }),sources=lib.Games.Values.GroupBy(g=>g.StatsFrom).Select(x=>new{origin=x.Key,count=x.Count(),earned=x.Sum(g=>g.Unlocked)}),
                    installed=lib.Games.Values.Where(g=>g.Installed).OrderByDescending(g=>g.Last).Select(g=>new{g.Id,g.Title,g.Software,exeOptions=Direct.Options(g).Select(Path.GetFileName),hasCover=g.Cover!="",g.Minutes,g.Total,g.Unlocked})};
                Directory.CreateDirectory("artifacts");
                File.WriteAllText(@"artifacts\audit.json",JsonSerializer.Serialize(stats,new JsonSerializerOptions{WriteIndented=true}));
                return;
            }
            Application.Run(new Window(diagnostic));
        } catch(Exception ex) {
            Log("Startup",ex);
            if(!args.Any()) MessageBox.Show(ex.Message,"Relay",MessageBoxButtons.OK,MessageBoxIcon.Error);
            Environment.ExitCode=1;
        }
    }
}


