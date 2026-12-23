using Windows.Data.Pdf;
using System.Drawing.Drawing2D;

namespace Relay;

// Lay out the whole document, but rasterize only the pages on screen.
internal sealed class ManualPages : Control {
    const int Pad=12;
    readonly VScrollBar vertical=new(){Dock=DockStyle.Right};
    readonly HScrollBar horizontal=new(){Dock=DockStyle.Bottom,Visible=false};
    readonly System.Windows.Forms.Timer settle=new(){Interval=45};
    readonly Dictionary<int,Bitmap> pictures=[];
    readonly HashSet<int> failed=[];
    PdfDocument? book;
    SizeF[] sizes=[];
    Rectangle[] pages=[];
    Size visibleArea;
    bool wide,layingOut,rendering;
    double wheelRemainder;
    internal int Page {get;private set;}
    internal double Zoom {get;private set;}=1;
    internal Point Offset=>new(horizontal.Value,vertical.Value);
    internal Size ViewSize=>visibleArea;
    internal bool Rendered=>pictures.TryGetValue(Page,out var img) && img.Size==pages[Page].Size;
    internal event Action? Changed;

    public ManualPages(){
        Dock=DockStyle.Fill;
        DoubleBuffered=true;
        SetStyle(ControlStyles.ResizeRedraw|ControlStyles.Selectable,true);
        BackColor=Color.FromArgb(20,22,28);
        Controls.Add(horizontal);Controls.Add(vertical);
        vertical.ValueChanged+=(_,_)=>Moved();
        horizontal.ValueChanged+=(_,_)=>Moved();
        settle.Tick+=(_,_)=>{settle.Stop();DrawPages();};
    }

    internal void Open(PdfDocument document){
        book=document;
        sizes=new SizeF[document.PageCount];
        for(int i=0;i<sizes.Length;i++){
            using var sheet=document.GetPage((uint)i);
            sizes[i]=new SizeF((float)sheet.Size.Width,(float)sheet.Size.Height);
        }
        Arrange(null);
    }
    internal static Size RasterSize(SizeF page,Size area,bool width,double zoom){
        double scale=Math.Max(1,area.Width-Pad*2)/(double)page.Width;
        if(!width)scale=Math.Min(scale,Math.Max(1,area.Height-Pad*2)/(double)page.Height);
        scale=Math.Min(scale*zoom,4096/Math.Max(page.Width,page.Height));
        return new Size(Math.Max(1,(int)Math.Round(page.Width*scale)),Math.Max(1,(int)Math.Round(page.Height*scale)));
    }
    static void Limit(ScrollBar bar,int total,int visible){
        bar.Minimum=0;
        bar.Maximum=Math.Max(0,total-1);
        bar.LargeChange=Math.Max(1,visible);
        bar.SmallChange=32;
        bar.Enabled=total>visible;
    }
    static void MoveTo(ScrollBar bar,int n)=>bar.Value=Math.Clamp(n,0,Math.Max(0,bar.Maximum-bar.LargeChange+1));
    int At(int y){
        int lo=0,hi=pages.Length-1;
        while(lo<hi){
            int mid=(lo+hi)/2;
            if(pages[mid].Bottom+Pad/2<=y)lo=mid+1;
            else hi=mid;
        }
        return lo;
    }
    internal (int Page,double X,double Y) PagePoint(Point pointer){
        var p=Point.Add(pointer,(Size)Offset);
        int n=At(p.Y);
        var r=pages[n];
        return (n,(p.X-r.X)/(double)r.Width,(p.Y-r.Y)/(double)r.Height);
    }
    Point Center=>new(visibleArea.Width/2,visibleArea.Height/2);
    protected override void OnSizeChanged(EventArgs e){
        base.OnSizeChanged(e);
        if(pages.Length>0 && !layingOut && ClientSize.Width>0 && ClientSize.Height>0)Arrange(Center,true);
    }
    void Arrange(Point? pivot,bool resizing=false){
        if(sizes.Length==0)return;
        var anchor=pivot.HasValue?PagePoint(pivot.Value):(Page:Page,X:.5,Y:.5);
        layingOut=true;
        try{
            var area=new Size(Math.Max(1,ClientSize.Width-vertical.Width),Math.Max(1,ClientSize.Height));
            var layout=sizes.Select(s=>RasterSize(s,area,wide,Zoom)).ToArray();
            int contentWidth=Math.Max(area.Width,layout.Max(s=>s.Width)+2*Pad);
            horizontal.Visible=contentWidth>area.Width;
            if(contentWidth>area.Width)area.Height=Math.Max(1,area.Height-horizontal.Height);
            visibleArea=area;
            pages=new Rectangle[sizes.Length];
            int y=Math.Max(Pad,(area.Height-layout[0].Height)/2);
            for(int i=0;i<pages.Length;i++){
                var size=layout[i];
                pages[i]=new Rectangle((contentWidth-size.Width)/2,y,size.Width,size.Height);
                y+=size.Height+Pad;
            }
            int total=pages[^1].Bottom+Math.Max(Pad,(area.Height-layout[^1].Height)/2);
            Limit(horizontal,contentWidth,area.Width);
            Limit(vertical,total,area.Height);
            var target=pages[anchor.Page];
            Point focus=resizing?Center:pivot??Center;
            MoveTo(horizontal,(int)Math.Round(target.Left+target.Width*anchor.X)-focus.X);
            MoveTo(vertical,pivot.HasValue
                ? (int)Math.Round(target.Top+target.Height*anchor.Y)-focus.Y
                : StartY(target));
        }finally{layingOut=false;}
        Moved();
    }
    int StartY(Rectangle r)=>r.Top-Math.Max(Pad,(visibleArea.Height-r.Height)/2);
    internal void Step(int by){
        if(pages.Length==0)return;
        int n=Math.Clamp(Page+by,0,pages.Length-1);
        if(n!=Page)MoveTo(vertical,StartY(pages[n]));
    }
    internal void Fit(bool width){
        if(book==null)return;
        wide=width;Zoom=1;Arrange(null);
    }
    internal void Magnify(double factor,Point? pivot=null){
        if(pages.Length==0)return;
        double target=Math.Clamp(Zoom*factor,.5,5);
        if(Math.Abs(target-Zoom)<.00001)return;
        Zoom=target;
        Arrange(pivot??Center);
    }
    internal void Wheel(int delta,bool ctrl,bool shift,Point pointer){
        if(pages.Length==0 || delta==0)return;
        double turns=delta/120d;
        if(ctrl){
            Magnify(Math.Pow(1.2,turns),pointer);
            return;
        }
        ScrollBar bar=shift?horizontal:vertical;
        int lines=SystemInformation.MouseWheelScrollLines;
        double distance=lines<0?bar.LargeChange:Math.Min(bar.LargeChange,lines*32d*DeviceDpi/96);
        wheelRemainder-=turns*distance;
        int pixels=(int)wheelRemainder;
        wheelRemainder-=pixels;
        MoveTo(bar,bar.Value+pixels);
    }

    void Moved(){
        if(layingOut || pages.Length==0 || IsDisposed)return;
        Page=At(vertical.Value+Center.Y);
        Changed?.Invoke();
        Invalidate();
        // Reuse existing pixels during wheel bursts. Throttle requests without delaying long scrolls.
        if(!settle.Enabled)settle.Start();
    }
    (int first,int last) Range(int extra=0)=>(At(vertical.Value-extra),At(vertical.Value+visibleArea.Height+extra));
    async void DrawPages(){
        if(rendering || book==null || IsDisposed || !Visible)return;
        rendering=true;
        try{
            while(!IsDisposed && Visible){
                var (first,last)=Range(200);
                foreach(var i in pictures.Keys.Where(i=>i<first || i>last).ToArray()){
                    pictures[i].Dispose();pictures.Remove(i);
                }
                int n=Enumerable.Range(first,last-first+1).OrderBy(i=>Math.Abs(i-Page))
                    .FirstOrDefault(i=>!failed.Contains(i) && (!pictures.TryGetValue(i,out var img) || img.Size!=pages[i].Size),-1);
                if(n<0)break;
                var size=pages[n].Size;
                try{
                    var current=await ManualReader.Render(book,n,size);
                    if(IsDisposed){current.Dispose();return;}
                    var range=Range(200);
                    if(n<range.first || n>range.last || size!=pages[n].Size){current.Dispose();continue;}
                    if(pictures.Remove(n,out var old))old.Dispose();
                    pictures[n]=current;
                }catch(Exception ex){
                    if(IsDisposed)return;
                    Files.Log("Manual page",ex);failed.Add(n);
                }
                Invalidate();
                if(settle.Enabled)break;
            }
        }finally{rendering=false;}
    }
    protected override void OnVisibleChanged(EventArgs e){
        base.OnVisibleChanged(e);
        if(Visible && pages.Length>0)Moved();
    }
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);
        if(pages.Length==0)return;
        var (first,last)=Range();
        e.Graphics.InterpolationMode=InterpolationMode.Bilinear;
        for(int i=first;i<=last;i++){
            var rect=pages[i];
            rect.Offset(-horizontal.Value,-vertical.Value);
            if(pictures.TryGetValue(i,out var image)){
                if(image.Size==rect.Size)e.Graphics.DrawImageUnscaled(image,rect.Location);
                else e.Graphics.DrawImage(image,rect);
            }else{
                e.Graphics.FillRectangle(Brushes.DimGray,rect);
                TextRenderer.DrawText(e.Graphics,failed.Contains(i)?"Page unavailable":"Loading…",Font,rect,Color.White,
                    TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
            }
        }
    }
    protected override void Dispose(bool disposing){
        if(disposing){
            settle.Dispose();
            foreach(var bitmap in pictures.Values)bitmap.Dispose();
            pictures.Clear();
        }
        base.Dispose(disposing);
    }
}

