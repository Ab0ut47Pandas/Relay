using System.Diagnostics;
namespace Relay;

internal sealed partial class Window {
    // Opt-in desktop integration test. No synthetic input and no access to the user's saves.
    async Task CheckSteamOverlay(Action<string,bool> check){
        var game=library.Games.Values.First(g=>g.Platform=="SNES" && g.Title=="Super Mario World" && g.Installed);
        var entry=library.Roms.Index[game.Id].entry;
        var plan=RomCollection.Start(game,entry);
        var folder=Directory.CreateDirectory(Path.GetFullPath(@"artifacts\overlay\run")).FullName;
        var cfg=Path.Combine(folder,"isolated.cfg");
        var retro=Path.GetDirectoryName(plan.FileName)!;
        var inputs=File.ReadLines(Path.Combine(retro,"retroarch.cfg"))
            .Where(line=>line.StartsWith("input_") || line.StartsWith("joypad_autoconfig_dir "));
        File.WriteAllText(cfg,$"""
            video_driver = "d3d11"
            video_fullscreen = "false"
            video_windowed_fullscreen = "true"
            video_vsync = "true"
            video_threaded = "false"
            video_window_custom_size_enable = "true"
            video_window_width = "960"
            video_window_height = "720"
            audio_mute_enable = "true"
            audio_volume = "-80.0"
            pause_nonactive = "false"
            savefile_directory = "{folder}"
            savestate_directory = "{folder}"
            screenshot_directory = "{folder}"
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
            cheevos_enable = "false"
            menu_show_start_screen = "false"
            {string.Join(Environment.NewLine,inputs)}
            """);
        if(!Environment.GetCommandLineArgs().Contains("--fullscreen"))plan.ArgumentList.Remove("-f");
        var duration=Environment.GetCommandLineArgs().Contains("--short")?480:5400;
        foreach(var arg in new[]{"--max-frames="+duration,"--log-file="+Path.Combine(folder,"emulator.log"),"-v",cfg,"-c"})
            plan.ArgumentList.Insert(0,arg);
        if(prefs.DisableRomOverlay||SteamRomOverlay.Find()==0)throw new InvalidOperationException("No Steam shortcut for this test installation.");
        using var proc=await StartGame(plan,game.Id)??throw new InvalidOperationException("No emulator.");
        int pid=proc.Id;
        check("Emulator acknowledged by Steam shortcut",!proc.HasExited);
        WatchGameManual(game,Process.GetProcessById(pid));
        check("F10 manual watcher registered for the emulator",playing.ContainsKey(pid));
        bool attached=false;
        for(int i=0;i<100 && !proc.HasExited && !attached;i++){
            await Task.Delay(150);
            proc.Refresh();
            try{
                if(!proc.HasExited)attached=proc.Modules.Cast<ProcessModule>().Any(m=>m.ModuleName.Equals("gameoverlayrenderer64.dll",StringComparison.OrdinalIgnoreCase));
            }catch(System.ComponentModel.Win32Exception) when(i<99){ /* Loader still initializing. */ }
        }
        check("Steam overlay renderer loaded in RetroArch",attached);
        await proc.WaitForExitAsync();
        check("RetroArch clean exit",proc.ExitCode==0);
    }
}
