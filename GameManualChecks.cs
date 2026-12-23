using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Relay;

internal sealed partial class Window {
    [StructLayout(LayoutKind.Explicit,Size=40)]
    struct TestKey {
        [FieldOffset(0)] public uint type;
        [FieldOffset(8)] public ushort key;
        [FieldOffset(12)] public uint flags;
    }
    [DllImport("user32.dll")] static extern uint SendInput(uint count,TestKey[] keys,int size);

    // Opt-in integration check. Use a windowed emulator with its own config, saves and history.
    async Task CheckGameManual(Action<string,bool> check) {
        var game=library.Games.Values.First(g=>g.Platform=="SNES" && g.Title=="Super Mario World" && g.Installed);
        var missing=library.Games.Values.First(g=>g.Platform=="GBA" && g.Title=="Atomix");
        check("Indexed manual eligible and missing manual skipped",HasBook(game) && !HasBook(missing));
        var entry=library.Roms.Index[game.Id].entry;
        var folder=Directory.CreateDirectory(Path.GetFullPath(@"artifacts\game-manual-run")).FullName;
        var cfg=Path.Combine(folder,"isolated.cfg");
        File.WriteAllText(cfg,$"""
            video_driver = "d3d11"
            video_fullscreen = "false"
            video_vsync = "true"
            video_threaded = "false"
            video_window_custom_size_enable = "true"
            video_window_save_positions = "true"
            video_window_x = "-2200"
            video_window_y = "-2200"
            video_window_width = "480"
            video_window_height = "360"
            audio_driver = "wasapi"
            audio_sync = "true"
            audio_mute_enable = "true"
            audio_volume = "-80.0"
            pause_nonactive = "true"
            savefile_directory = "{folder}"
            savestate_directory = "{folder}"
            system_directory = "{folder}"
            config_directory = "{folder}"
            rgui_config_directory = "{folder}"
            game_specific_options = "false"
            core_options_path = "{folder}\options.cfg"
            config_save_on_exit = "false"
            content_runtime_log = "false"
            content_runtime_log_aggregate = "false"
            history_list_enable = "false"
            savestate_auto_save = "false"
            savestate_auto_load = "false"
            autosave_interval = "0"
            input_autodetect_enable = "false"
            menu_show_start_screen = "false"
            """);
        var plan=Launch.Exe(entry.Emulator);
        plan.WorkingDirectory=folder;
        foreach(string arg in new[]{"-c",cfg,"-v","--log-file="+Path.Combine(folder,"emulator.log"),"--max-frames=1800","-L",
            RomCollection.CorePath(entry.Emulator,game.Platform),entry.File})plan.ArgumentList.Add(arg);
        using var proc=Process.Start(plan)??throw new Exception("No test emulator");
        int pid=proc.Id;
        // The watcher owns its own process handle.
        WatchGameManual(game,Process.GetProcessById(pid));
        async Task<bool> Wait(Func<bool> condition,int limit=4000){
            for(int i=0;i<limit;i+=50){if(condition())return true;await Task.Delay(50);}
            return condition();
        }
        async Task Toggle(){
            // The foreground-change timer can briefly release F10 between the two windows.
            await Wait(()=>manualKey && playing.TryGetValue(pid,out var active) &&
                ActiveBook(GetForegroundWindow())==active && Control.ModifierKeys==Keys.None,1200);
            if(!test || !manualKey || proc.HasExited || !playing.TryGetValue(pid,out var tracked) ||
               ActiveBook(GetForegroundWindow())!=tracked || Control.ModifierKeys!=Keys.None)
                throw new Exception("Test session lost focus before F10.");
            var keys=new TestKey[]{new(){type=1,key=(ushort)Keys.F10},new(){type=1,key=(ushort)Keys.F10,flags=2}};
            if(SendInput(2,keys,40)!=2)throw new Exception("F10 dispatch failed.");
        }
        try{
            bool started=await Wait(()=>{proc.Refresh();return proc.MainWindowHandle!=IntPtr.Zero;},6000);
            check("Isolated RetroArch window",started);
            if(!started)return;
            var hwnd=proc.MainWindowHandle;
            SetForegroundWindow(hwnd);
            bool bound=await Wait(()=>manualKey && WindowPid(GetForegroundWindow())==pid);
            check("F10 registered for active RetroArch",bound);
            check("Unrelated window not eligible",ActiveBook(Handle)==null);
            if(!bound)return;
            await Task.Delay(750);
            var session=playing[pid];
            var before=GetForegroundWindow();
            check($"Focused game window {before} (startup handle {hwnd})",WindowPid(before)==pid);
            await Toggle();
            bool shown=await Wait(()=>session.Reader is {Ready:true,Visible:true} win && win.Handle==GetForegroundWindow());
            check("Hotkey opens the foreground game's PDF and takes focus",shown);
            if(!shown){
                check($"Reader created={session.Reader!=null} ready={session.Reader?.Ready} visible={session.Reader?.Visible} foreground pid={WindowPid(GetForegroundWindow())} emulator={pid} relay={Environment.ProcessId} bound={manualKey}",false);
            }
            if(!shown)return;
            check("Return target is the focused game window",session.GameWindow==before);
            var reader=session.Reader!;
            var tools=reader.Controls.OfType<ToolStrip>().Single();
            tools.Items.OfType<ToolStripButton>().First(b=>b.Text!.StartsWith("Next")).PerformClick();
            tools.Items.OfType<ToolStripButton>().First(b=>b.Text=="+").PerformClick();
            await Task.Delay(350);
            check("Page and zoom controls",reader.CurrentPage==1 && reader.CurrentZoom>1);
            var view=reader.Controls.OfType<ManualPages>().Single();
            var pointer=new Point(view.ViewSize.Width/2,view.ViewSize.Height/2);
            var start=view.Offset;
            WheelMessage(view,pointer,-120);
            await Task.Delay(100);
            check("In-game wheel scroll",view.Offset.Y>start.Y);
            WheelMessage(view,pointer,120,8);
            check("In-game Ctrl+wheel zoom",await Wait(()=>view.Zoom>1.25 && view.Rendered));
            var savedOffset=view.Offset;
            var savedZoom=view.Zoom;
            await Toggle();
            var restored=await Wait(()=>!reader.Visible && GetForegroundWindow()==before);
            check($"Hotkey restores game focus (window {GetForegroundWindow()}, reader visible={reader.Visible})",restored);
            await Toggle();
            check("Reopen keeps page, zoom and scroll position",await Wait(()=>session.Reader==reader && reader.Visible &&
                reader.CurrentPage==1 && reader.CurrentZoom==savedZoom && view.Offset==savedOffset && GetForegroundWindow()==reader.Handle));
            tools.Items.OfType<ToolStripButton>().First().PerformClick();
            check("Back button restores game focus",await Wait(()=>!reader.Visible && GetForegroundWindow()==before));
            await Toggle();
            check("Reader active before close",await Wait(()=>reader.Visible && GetForegroundWindow()==reader.Handle));
            reader.Close();
            check("Close control returns to running game",await Wait(()=>!reader.Visible && !proc.HasExited && GetForegroundWindow()==before));
        }finally{
            if(!proc.HasExited){
                proc.CloseMainWindow();
                if(!await Wait(()=>proc.HasExited,3500))proc.Kill();
            }
            check("Exiting game releases F10 and reader",await Wait(()=>!playing.ContainsKey(pid) && !manualKey && !manualFocus.Enabled));
        }
    }
}
