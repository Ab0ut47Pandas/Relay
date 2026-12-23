using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Web.WebView2.Core;

namespace Relay;
internal sealed partial class Window {
    // Only --test-ui runs this fixture. Serve deterministic bytes to the test WebView on loopback.
    async Task CheckStoreFile(Action<string,bool> check,bool cancel){
        if(!test)throw new InvalidOperationException();
        const int length=1024*1024;
        string name=Guid.NewGuid().ToString("N")+".bin", path=Path.GetFullPath(Path.Combine("artifacts",name));
        using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(22));
        using var server=new TcpListener(IPAddress.Loopback,0);
        server.Start();
        var local="http://127.0.0.1:"+((IPEndPoint)server.LocalEndpoint).Port+"/"+name;
        async Task Serve(){
            while(!stop.IsCancellationRequested){
                try{
                    using var socket=await server.AcceptTcpClientAsync(stop.Token);
                    await using var stream=socket.GetStream();
                    using var lines=new StreamReader(stream,Encoding.ASCII);
                    if((await lines.ReadLineAsync(stop.Token))!="GET /"+name+" HTTP/1.1")continue;
                    int start=0;
                    while(await lines.ReadLineAsync(stop.Token) is string line&&line.Length>0){
                        var match=Regex.Match(line,@"^Range: bytes=(\d+)-",RegexOptions.IgnoreCase);
                        if(match.Success)int.TryParse(match.Groups[1].Value,out start);
                    }
                    if(start<0||start>=length)continue;
                    var status=start==0?"200 OK":$"206 Partial Content\r\nContent-Range: bytes {start}-{length-1}/{length}";
                    var headers=$"HTTP/1.1 {status}\r\nAccept-Ranges: bytes\r\nContent-Type: application/octet-stream\r\nContent-Disposition: attachment; filename={name}\r\nETag: \"test\"\r\nContent-Length: {length-start}\r\nConnection: close\r\n\r\n";
                    await stream.WriteAsync(Encoding.ASCII.GetBytes(headers),stop.Token);
                    var buf=new byte[8192];Array.Fill(buf,(byte)45);
                    for(int i=start;i<length;i+=buf.Length){
                        await stream.WriteAsync(buf.AsMemory(0,Math.Min(buf.Length,length-i)),stop.Token);
                        await Task.Delay(18,stop.Token);
                    }
                }catch(IOException){}catch(OperationCanceledException){return;}
            }
        }
        var task=Task.Run(Serve);
        var page=new StorePage("steam",local,-1);
        var v=page.View;
        StoreFile? job=null;
        async Task Wait(Func<bool> predicate,string state){
            for(int i=0;i<100;i++){if(predicate())return;await Task.Delay(70);}
            throw new TimeoutException(state+" (last state "+job?.Snapshot().State+")");
        }
        try{
            Controls.Add(v);
            await v.EnsureCoreWebView2Async(web.CoreWebView2.Environment,StoreOptions());
            v.CoreWebView2.DownloadStarting+=(_,e)=>{
                e.Handled=true;
                if(e.DownloadOperation.Uri!=local||job!=null){e.Cancel=true;return;}
                e.ResultFilePath=path;
                TrackFile(page,e.DownloadOperation,path);
                job=storeFiles.Values.Single(x=>x.Page==page);
            };
            v.CoreWebView2.Navigate(local);
            await Wait(()=>job?.Snapshot() is {Done:>0, CanPause:true},"download start");
            ControlStoreFile(job!.Id,"pause");
            await Wait(()=>job.Snapshot() is {State:"Paused",CanResume:true},"pause");
            check("Paused file remains managed when store closes",RetainStore(page)&&job.Active);
            if(cancel){
                job.Operation!.Cancel();
                await Wait(()=>job.Final!=null,"cancel");
                check("Cancel paused browser file",job.Final?.State=="Canceled"&&!File.Exists(path));
            }else{
                ControlStoreFile(job.Id,"resume");
                await Wait(()=>job.Final!=null,"resume and finish");
                check("Resume web transfer and verify content",job.Final is {State:"Complete",CanShow:true} &&
                    File.Exists(path)&&new FileInfo(path).Length==length&&File.ReadAllBytes(path).All(x=>x==45)&&v.IsDisposed);
            }
        }catch(Exception ex){check("Browser file "+ex.GetType().Name+" "+ex.Message,false);}
        finally{
            if(job!=null){
                job.Operation?.Cancel();job.Operation=null;
                storeFiles.Remove(job.Id);
            }
            if(!v.IsDisposed){Controls.Remove(v);v.Dispose();}
            stop.Cancel();await task;
            if(File.Exists(path))File.Delete(path);
            SendTransfers();
        }
    }
}
