using System.Text.RegularExpressions;
using Windows.Data.Pdf;
using Windows.Storage;
using Windows.Storage.Streams;
using static Relay.Files;

namespace Relay;

public sealed class RomMedia {
    public string Cover { get; set; } = "";
    public string Kind { get; set; } = "";
    public Booklet? Manual { get; set; }
    public bool HasCover => Regex.IsMatch(Cover ?? "", @"^rom-[a-f0-9]{24}\.(png|jpg|webp)\z") &&
        File.Exists(Path.Combine(Art,Cover!));
}

// Only locally indexed PDF entries are eligible. WebView messages contain a game id, never a URL or file path.
public sealed class Booklet {
    public string Archive { get; set; } = "";
    public string Platform { get; set; } = "";
    public string File { get; set; } = "";
    public string Language { get; set; } = "und";
    public int Size { get; set; }
    public uint Crc { get; set; }
    const int Limit=128*1024*1024;
    public string Address {
        get {
            if(!Regex.IsMatch(Archive,@"^[a-zA-Z0-9_-]+\z") || !Regex.IsMatch(Platform,@"^[a-z0-9]*\z") ||
               !File.EndsWith(".pdf",StringComparison.OrdinalIgnoreCase) || File.IndexOfAny(['/', '\\', ':'])>=0 ||
               Size is < 8 or > Limit) throw new InvalidDataException("Invalid manual index entry.");
            if(Archive=="gb-manuals")return "https://gbmanuals.blob.core.windows.net/gb-manuals/"+Uri.EscapeDataString(File);
            string sub=Platform==""?"":Platform+"/"+Platform+"-compressed.zip/";
            return "https://archive.org/download/"+Archive+"/"+sub+Uri.EscapeDataString(File);
        }
    }
    public string CachedPath=>Path.Combine(Home,"manuals",Hash(Address)+".pdf");
    public bool Cached=>new FileInfo(CachedPath) is {Exists:true} info && info.Length==Size;
    public string Source=>Archive switch {
        "retrokit-manuals"=>"RetroKit",
        "SNKNeoGeoMVSManuals"=>"Neo Geo MVS",
        "gb-manuals"=>"Game Boy Manual List",
        _ when Archive.StartsWith("kirklands")=>"Kirkland’s Manual Labor",
        _=>"Internet Archive"
    };
    static readonly HttpClient Client=new(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){
        Timeout=TimeSpan.FromSeconds(90)
    };
    static readonly uint[] Table=Enumerable.Range(0,256).Select(i=>{
        uint x=(uint)i;
        for(int j=0;j<8;j++)x=(x>>1)^((x&1)!=0?0xEDB88320u:0);
        return x;
    }).ToArray();
    internal static bool Trusted(Uri uri)=>uri.IsAbsoluteUri && uri.Scheme=="https" && uri.IsDefaultPort &&
        uri.UserInfo=="" && (uri.IdnHost=="archive.org" || uri.IdnHost.EndsWith(".archive.org",StringComparison.OrdinalIgnoreCase) ||
        (uri.IdnHost=="gbmanuals.blob.core.windows.net" && uri.AbsolutePath.StartsWith("/gb-manuals/",StringComparison.Ordinal)));
    async Task Download(string tmp,CancellationToken stop) {
        var uri=new Uri(Address);
        for(int hop=0;hop<6 && Trusted(uri);hop++){
            using var response=await Client.GetAsync(uri,HttpCompletionOption.ResponseHeadersRead,stop);
            if((int)response.StatusCode is >=300 and <400 && response.Headers.Location is Uri next){
                uri=new Uri(uri,next); continue;
            }
            response.EnsureSuccessStatusCode();
            if(response.Content.Headers.ContentLength is long length && length!=Size)
                throw new InvalidDataException("The manual has changed. Refresh the media index.");
            await using var input=await response.Content.ReadAsStreamAsync(stop);
            await using var output=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,true);
            var buffer=new byte[65536];
            int count=0;
            uint crc=uint.MaxValue;
            while(true){
                int n=await input.ReadAsync(buffer,stop);
                if(n==0)break;
                if((count+=n)>Size)throw new InvalidDataException("Unexpected manual size.");
                for(int j=0;j<n;j++)crc=Table[(crc^buffer[j])&255]^(crc>>8);
                await output.WriteAsync(buffer.AsMemory(0,n),stop);
            }
            if(count!=Size || ~crc!=Crc)throw new InvalidDataException("The manual download is incomplete or has changed.");
            return;
        }
        throw new InvalidDataException("The archive did not return a trusted download.");
    }
    public async Task<string> Fetch(CancellationToken token=default) {
        string path=CachedPath;
        if(Cached)return path;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string tmp=path+"."+Guid.NewGuid().ToString("N")+".part";
        try {
            using var limit=CancellationTokenSource.CreateLinkedTokenSource(token);
            limit.CancelAfter(TimeSpan.FromMinutes(3));
            await Download(tmp,limit.Token);
            using(var f=System.IO.File.OpenRead(tmp)){
                var magic=new byte[5];f.ReadExactly(magic);
                if(!magic.AsSpan().SequenceEqual("%PDF-"u8))throw new InvalidDataException("The archive did not return a PDF.");
            }
            System.IO.File.Move(tmp,path,true);
            return path;
        } finally {System.IO.File.Delete(tmp);}
    }
}
internal sealed partial class Window {
    readonly HashSet<string> openingBooks=[];
    readonly CancellationTokenSource bookStop=new();
    object? MediaDetails(Game g) {
        if(g.Source!="rom")return null;
        var extra=library.Roms.Media.GetValueOrDefault(g.Group);
        var manual=extra?.Manual;
        string kind=!prefs.Covers.ContainsKey(g.Id) && extra?.Cover==g.Cover ? extra.Kind : "";
        if(prefs.Manuals.TryGetValue(g.Group,out var local))
            return new{kind,attached=true,name=Path.GetFileName(local),missing=!File.Exists(local)};
        if(manual==null)return new{kind};
        return new{kind,manual.Language,manual.Size,manual.Source,manual.Cached,name=manual.File,opening=openingBooks.Contains(g.Group)};
    }
    async Task AttachManual(Game g) {
        using var dialog=new OpenFileDialog{Filter="PDF manual (*.pdf)|*.pdf",Title="Choose a manual for "+g.Title};
        if(dialog.ShowDialog(this)!=DialogResult.OK)return;
        await ManualReader.LoadBook(dialog.FileName);
        prefs.Manuals[g.Group]=dialog.FileName;
        Changed();Detail(g);
    }
    async Task ReadManual(Game g) {
        if(!openingBooks.Add(g.Group)){Toast("This manual is opening.");return;}
        bool failed=false;
        try{
            if(!prefs.Manuals.TryGetValue(g.Group,out string? path)){
                var book=library.Roms.Media.GetValueOrDefault(g.Group)?.Manual;
                if(book==null)return;
                if(!book.Cached)Detail(g);
                path=await Task.Run(()=>book.Fetch(bookStop.Token));
            }
            var pdf=await ManualReader.LoadBook(path);
            if(IsDisposed || bookStop.IsCancellationRequested)return;
            new ManualReader(g.Title,pdf).Show(this);
        }catch(Exception ex){
            if(!IsDisposed){Log("Manual",ex);failed=true;}
        }finally{
            openingBooks.Remove(g.Group);
            if(!IsDisposed && !bookStop.IsCancellationRequested){
                Detail(g);
                if(failed)Toast("Couldn't open this manual. Check the file or connection and try again.");
            }
        }
    }
}

// Windows PDF renderer. No web bridge, scripts or external navigation.
internal sealed class ManualReader : Form, IMessageFilter {
    PdfDocument? book;
    readonly Action? returnToGame;
    readonly Label status=new(){Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleCenter,ForeColor=Color.White};
    bool loading;
    internal bool Ready=>book!=null;
    internal int CurrentPage=>viewport.Page;
    internal double CurrentZoom=>viewport.Zoom;
    readonly ManualPages viewport=new();
    readonly ToolStripLabel scale=new(){ToolTipText="Ctrl + mouse wheel to zoom"};
    readonly ToolStripLabel position=new();
    readonly ToolStripButton previous=new("‹  Previous"), next=new("Next  ›");
    readonly ToolStripButton zoomOut=new("−"),zoomIn=new("+"),fit=new("Fit page"),width=new("Fit width");
    public static async Task<PdfDocument> LoadBook(string path) {
        var file=await StorageFile.GetFileFromPathAsync(path);
        var doc=await PdfDocument.LoadFromFileAsync(file);
        if(doc.PageCount==0)throw new InvalidDataException("This manual has no pages.");
        return doc;
    }
    public ManualReader(string title,PdfDocument? document,Action? back=null) {
        book=document;
        returnToGame=back;
        Text=title+"   ·   Instruction manual";
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        StartPosition=FormStartPosition.CenterParent;
        var area=Screen.PrimaryScreen!.WorkingArea;
        Size=new Size(Math.Min(1100,area.Width-50),Math.Min(1000,area.Height-60));
        MinimumSize=new Size(560,420);
        BackColor=Color.FromArgb(20,22,28);
        var toolbar=new ToolStrip{Dock=DockStyle.Top,GripStyle=ToolStripGripStyle.Hidden,Padding=new Padding(10,8,10,8),
            Font=new System.Drawing.Font("Segoe UI",10),BackColor=Color.FromArgb(238,240,246),RenderMode=ToolStripRenderMode.System};
        if(back!=null){
            var game=new ToolStripButton("‹  Back to game   F10");
            game.Click+=(_,_)=>back();
            toolbar.Items.Add(game);toolbar.Items.Add(new ToolStripSeparator());
            KeyPreview=true;
            // Let go of Esc before reactivating RetroArch, where Esc quits the game.
            KeyUp+=(_,e)=>{if(e.KeyCode==Keys.Escape){e.Handled=true;back();}};
        }
        toolbar.Items.AddRange(new ToolStripItem[]{previous,position,next,new ToolStripSeparator(),zoomOut,scale,zoomIn,fit,width});
        zoomOut.ToolTipText="Zoom out (Ctrl + wheel down)";zoomIn.ToolTipText="Zoom in (Ctrl + wheel up)";
        position.ToolTipText="Scroll to read · Shift + wheel to pan sideways";
        status.Visible=book==null;
        viewport.Visible=book!=null;
        Controls.Add(viewport);Controls.Add(status);Controls.Add(toolbar);
        previous.Click+=(_,_)=>viewport.Step(-1);next.Click+=(_,_)=>viewport.Step(1);
        zoomIn.Click+=(_,_)=>viewport.Magnify(1.25);zoomOut.Click+=(_,_)=>viewport.Magnify(.8);
        fit.Click+=(_,_)=>viewport.Fit(false);width.Click+=(_,_)=>viewport.Fit(true);
        viewport.Changed+=UpdateTools;
        Shown+=(_,_)=>{
            if(book!=null)viewport.Open(book);
            UpdateTools();
        };
    }
    void UpdateTools(){
        previous.Enabled=book!=null && CurrentPage>0;
        next.Enabled=book!=null && CurrentPage+1<book.PageCount;
        fit.Enabled=width.Enabled=book!=null;
        zoomOut.Enabled=book!=null && CurrentZoom>.5;
        zoomIn.Enabled=book!=null && CurrentZoom<5;
        position.Text=book==null?"":$"  {CurrentPage+1} / {book.PageCount}  ";
        scale.Text=book==null?"":$"{CurrentZoom*100:0}%";
    }
    protected override void OnVisibleChanged(EventArgs e){
        base.OnVisibleChanged(e);
        if(Visible)Application.AddMessageFilter(this);
        else Application.RemoveMessageFilter(this);
    }
    protected override void Dispose(bool disposing){
        if(disposing)Application.RemoveMessageFilter(this);
        base.Dispose(disposing);
    }
    // Route the original message once even when a toolbar control has focus.
    bool IMessageFilter.PreFilterMessage(ref Message m){
        if(m.Msg!=0x020A || !Visible || Control.FromChildHandle(m.HWnd)?.FindForm()!=this)return false;
        long flags=m.WParam.ToInt64();
        var cursor=viewport.PointToClient(new Point(unchecked((short)m.LParam.ToInt64()),unchecked((short)(m.LParam.ToInt64()>>16))));
        if(!new Rectangle(Point.Empty,viewport.ViewSize).Contains(cursor))cursor=new Point(viewport.ViewSize.Width/2,viewport.ViewSize.Height/2);
        viewport.Wheel(unchecked((short)(flags>>16)),(flags&8)!=0,(flags&4)!=0,cursor);
        return true;
    }
    internal async Task LoadForGame(Func<Task<string>> getPath,bool downloading) {
        if(loading || book!=null || IsDisposed)return;
        loading=true;
        status.Text=downloading?"Downloading the instruction manual…":"Opening the instruction manual…";
        try{
            string path=await getPath();
            if(IsDisposed)return;
            var loaded=await LoadBook(path);
            if(IsDisposed)return;
            book=loaded;
            status.Visible=false;
            viewport.Visible=true;
            viewport.Open(loaded);
        } catch(Exception ex){
            if(IsDisposed)return;
            Log("In-game manual",ex);
            status.Text="Couldn’t open the manual. Check the file or connection.\nReturn to the game and press F10 to try again.";
        } finally {loading=false;}
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key) {
        switch(key){
            case Keys.Right:case Keys.PageDown:viewport.Step(1);return true;
            case Keys.Left:case Keys.PageUp:viewport.Step(-1);return true;
            case Keys.F10 when returnToGame!=null:returnToGame();return true;
            case Keys.Escape:if(returnToGame==null)Close();return true;
            case Keys.Add:case Keys.Oemplus:viewport.Magnify(1.25);return true;
            case Keys.Subtract:case Keys.OemMinus:viewport.Magnify(.8);return true;
            default:return base.ProcessCmdKey(ref msg,key);
        }
    }
    internal static async Task<Bitmap> Render(PdfDocument book,int number,Size bounds,bool wide,double zoom) {
        using var sheet=book.GetPage((uint)number);
        var size=ManualPages.RasterSize(new SizeF((float)sheet.Size.Width,(float)sheet.Size.Height),bounds,wide,zoom);
        return await Render(book,number,size);
    }
    internal static async Task<Bitmap> Render(PdfDocument book,int number,Size size) {
        using var sheet=book.GetPage((uint)number);
        using var stream=new InMemoryRandomAccessStream();
        await sheet.RenderToStreamAsync(stream,new PdfPageRenderOptions{
            DestinationWidth=(uint)size.Width,
            DestinationHeight=(uint)size.Height});
        stream.Seek(0);
        using var input=stream.AsStreamForRead();
        using var image=Image.FromStream(input);
        return new Bitmap(image);
    }
}
