using System.Runtime.InteropServices;
using Windows.Data.Pdf;

namespace Relay;

internal sealed partial class Window {
    [DllImport("user32.dll",EntryPoint="PostMessageW")]
    static extern bool PostWheelMessage(IntPtr hwnd,uint message,IntPtr wParam,IntPtr lParam);

    static void WheelMessage(ManualPages pages,Point pointer,int delta,int modifiers=0){
        var pos=pages.PointToScreen(pointer);
        if(!PostWheelMessage(pages.Handle,0x020A,(delta<<16)|modifiers,(pos.Y<<16)|(pos.X&65535)))
            throw new InvalidOperationException("Could not post a wheel message to the test reader.");
    }

    async Task CheckWheel(PdfDocument doc,Action<string,bool> check){
        using var reader=new ManualReader("Super Mario World",doc){ShowInTaskbar=false,Opacity=0};
        reader.Show(this);
        var view=reader.Controls.OfType<ManualPages>().Single();
        async Task WaitRender(){
            await Task.Delay(120);
            for(int i=0;i<70 && !view.Rendered;i++)await Task.Delay(50);
        }
        void Save(string file){
            using var shot=new Bitmap(reader.Width,reader.Height);
            reader.DrawToBitmap(shot,new Rectangle(Point.Empty,reader.Size));
            shot.Save(@"artifacts\"+file+".png");
        }
        await WaitRender();
        check("Document viewport below toolbar",view.Top>=reader.Controls.OfType<ToolStrip>().Single().Bottom);
        check("Manual opens at the first page",view.Rendered && view.Page==0);
        var pointer=new Point(view.ViewSize.Width*3/5,view.ViewSize.Height/2);
        WheelMessage(view,pointer,-120);
        await Task.Delay(90);
        int step=view.Offset.Y;
        check($"Plain wheel scrolls ({step} px) without zoom",step>0 && view.Zoom==1);
        if(step==0)return;
        WheelMessage(view,pointer,120);
        await Task.Delay(90);
        check("Reverse scroll returns to start",view.Offset.Y==0);
        for(int i=0;i<35 && view.Page==0;i++){
            WheelMessage(view,pointer,-120);
            await Task.Delay(30);
        }
        await WaitRender();
        check("Continuous wheel movement crosses the page break",view.Page==1 && view.Rendered);
        Save("wheel-pages");
        for(int i=0;i<4;i++)WheelMessage(view,pointer,-120);
        await WaitRender();
        var original=view.PagePoint(pointer);
        var offset=view.Offset;
        WheelMessage(view,pointer,120,8);
        WheelMessage(view,pointer,120,8);
        await WaitRender();
        var after=view.PagePoint(pointer);
        check($"Ctrl+wheel magnifies at pointer ({view.Zoom:F2})",view.Rendered && Math.Abs(view.Zoom-1.44)<.001 &&
            after.Page==original.Page && Math.Abs(original.X-after.X)<.003 && Math.Abs(original.Y-after.Y)<.003);
        Save("wheel-zoom");
        WheelMessage(view,pointer,-120,4);
        await Task.Delay(80);
        check("Shift+wheel pans horizontally",view.Offset.X>0 && view.Zoom>1);
        WheelMessage(view,pointer,120,4);
        WheelMessage(view,pointer,-240,8);
        await WaitRender();
        check("Reverse zoom recovers position",Math.Abs(view.Zoom-1)<.001 && Math.Abs(view.Offset.Y-offset.Y)<3);
        int y=view.Offset.Y;
        for(int i=0;i<4;i++)WheelMessage(view,pointer,-30);
        await Task.Delay(80);
        check("High-resolution wheel deltas accumulate",view.Offset.Y-y==step);
        WheelMessage(view,pointer,2400,8);
        await Task.Delay(60);
        check("Maximum wheel zoom",view.Zoom==5);
        WheelMessage(view,pointer,-3000,8);
        await WaitRender();
        check("Minimum wheel zoom and final render",view.Zoom==.5 && view.Rendered);
        reader.Close();
    }
}
