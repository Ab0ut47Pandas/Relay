using Microsoft.Web.WebView2.Core;
using System.Diagnostics;

namespace Relay;
internal sealed partial class Window {
    sealed class StoreFile(StorePage page,CoreWebView2DownloadOperation operation,string path){
        public readonly string Id="file_"+Guid.NewGuid().ToString("N");
        public readonly string Path=path, Site=page.Site;
        public StorePage? Page=page;
        public CoreWebView2DownloadOperation? Operation=operation;
        public Transfer? Final;
        public bool Active=>Operation!=null;
        public Transfer Snapshot(){
            if(Final!=null)return Final;
            var op=Operation!;
            bool running=op.State==CoreWebView2DownloadState.InProgress;
            bool complete=op.State==CoreWebView2DownloadState.Completed;
            var state=complete?"Complete":running?"Downloading":
                op.InterruptReason==CoreWebView2DownloadInterruptReason.UserPaused?"Paused":
                op.InterruptReason==CoreWebView2DownloadInterruptReason.UserCanceled?"Canceled":"Interrupted";
            long bytes=op.BytesReceived;
            long total=Convert.ToInt64(op.TotalBytesToReceive);
            return new(Id,Site,"",System.IO.Path.GetFileName(Path),state,bytes,Math.Max(0,total),
                complete?DateTimeOffset.UtcNow.ToUnixTimeSeconds():0,Kind:"Store file",CanPause:running,
                CanResume:!running&&!complete&&op.CanResume,CanCancel:running||(!complete&&op.CanResume),CanShow:complete);
        }
    }
    readonly Dictionary<string,StoreFile> storeFiles=new();
    bool pickingDownload;
    IEnumerable<Transfer> StoreFiles()=>storeFiles.Values.Select(f=>f.Snapshot());
    bool RetainStore(StorePage s){
        if(!storeFiles.Values.Any(f=>f.Page==s&&f.Active))return false;
        s.View.CoreWebView2.IsMuted=true;
        return true;
    }
    static string SafeFileName(string suggestion){
        var name=Path.GetFileName(suggestion);
        if(string.IsNullOrWhiteSpace(name)||name.Length>200||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0||
            name.Any(c=>char.GetUnicodeCategory(c)==System.Globalization.UnicodeCategory.Format))return "download.bin";
        return name;
    }
    void OfferStoreFile(StorePage s,CoreWebView2DownloadStartingEventArgs e){
        e.Handled=true;
        if(test||!StoreActive(s)||!s.HasDocument||pickingDownload||!Uri.TryCreate(e.DownloadOperation.Uri,UriKind.Absolute,out var source)||
           source.Scheme!="https"||!source.IsDefaultPort||source.UserInfo.Length>0||!StoreSites.Allows(s.Site,s.Current)){
            e.Cancel=true;StoreProblem(s,"Open this page in your browser to download that file.");return;
        }
        var deferral=e.GetDeferral();
        pickingDownload=true;
        BeginInvoke(new Action(()=>{
            try{
                if(!StoreActive(s)){e.Cancel=true;return;}
                var name=SafeFileName(e.ResultFilePath);
                using var save=new SaveFileDialog{
                    Title="Save file from "+source.IdnHost,FileName=name,Filter="All files|*.*",
                    AddExtension=false,ValidateNames=true,OverwritePrompt=true,CheckPathExists=true,RestoreDirectory=true
                };
                if(save.ShowDialog(this)!=DialogResult.OK||!StoreActive(s)){e.Cancel=true;return;}
                if(File.Exists(save.FileName)||storeFiles.Values.Any(f=>f.Active&&string.Equals(f.Path,save.FileName,StringComparison.OrdinalIgnoreCase))){
                    e.Cancel=true;StoreProblem(s,"Choose a new file name. Relay keeps existing files.");return;
                }
                e.ResultFilePath=save.FileName;
                TrackFile(s,e.DownloadOperation,save.FileName);
                StoreProblem(s,"File accepted. Open Downloads in the sidebar to manage it.");
            }catch(Exception){e.Cancel=true;StoreProblem(s,"The file could not be saved. Try your browser.");}
            finally{pickingDownload=false;deferral.Complete();}
        }));
    }
    void TrackFile(StorePage s,CoreWebView2DownloadOperation op,string path){
        var job=new StoreFile(s,op,path);
        storeFiles.Add(job.Id,job);
        void Changed(object? sender,object args){
            if(IsDisposed||Disposing||!job.Active)return;
            BeginInvoke(new Action(()=>{
                if(IsDisposed||Disposing||!job.Active)return;
                var snap=job.Snapshot();
                if(!snap.CanPause&&!snap.CanResume){
                    op.StateChanged-=Changed;
                    job.Final=snap;job.Operation=null;job.Page=null;
                    if(s!=shop&&!s.View.IsDisposed&&!RetainStore(s)){
                        Controls.Remove(s.View);s.View.Dispose();
                    }
                }
                SendTransfers();
            }));
        }
        op.StateChanged+=Changed;
        Changed(null,EventArgs.Empty);
    }
    void ControlStoreFile(string id,string action){
        if(!storeFiles.TryGetValue(id,out var job))return;
        var row=job.Snapshot();
        switch(action){
            case "pause" when row.CanPause:job.Operation!.Pause();break;
            case "resume" when row.CanResume:job.Operation!.Resume();break;
            case "cancel" when row.CanCancel:
                if(MessageBox.Show(this,"Stop downloading "+row.Title+"? The partial file may be removed.","Cancel download",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes)
                    job.Operation?.Cancel();
                break;
            case "show" when row.CanShow:
                string? folder=Path.GetDirectoryName(job.Path);
                if(Directory.Exists(folder))Process.Start(Launch.External(folder));break;
            case "dismiss" when !job.Active:storeFiles.Remove(id);break;
        }
        SendTransfers();
    }
    void ConfirmClosingDownloads(FormClosingEventArgs e){
        if(test||e.Cancel||e.CloseReason!=CloseReason.UserClosing)return;
        if(pickingDownload){e.Cancel=true;return;}
        if(storeFiles.Values.Any(f=>f.Active)&&MessageBox.Show(this,"Closing Relay interrupts files downloading in Relay’s store browser. External launchers will keep running. Close Relay?","Downloads in progress",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)e.Cancel=true;
    }
}
