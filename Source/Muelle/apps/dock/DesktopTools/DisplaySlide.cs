using RectI=System.Drawing.Rectangle;
partial class Tools {
 [StructLayout(LayoutKind.Sequential)]
 struct ThumbProps {
  public uint flags;
  public Box dest,source;
  public byte alpha;
  public int visible,client;
 }
 [DllImport("dwmapi")]static extern int DwmRegisterThumbnail(nint host,nint src,out nint token);
 [DllImport("dwmapi")]static extern int DwmUnregisterThumbnail(nint token);
 [DllImport("dwmapi")]static extern int DwmUpdateThumbnailProperties(nint token,ref ThumbProps properties);
 [DllImport("dwmapi")]static extern int DwmQueryThumbnailSourceSize(nint token,out Drawing.Size size);
 [DllImport("dwmapi")]static extern int DwmFlush();
 [DllImport("user32",CharSet=CharSet.Unicode,ExactSpelling=true)]static extern nint CreateWindowExW(int ex,string cls,string title,int style,int x,int y,int width,int height,nint owner,nint menu,nint instance,nint param);
 [DllImport("user32")]static extern bool DestroyWindow(nint hwnd);
 // DWM composes the two full-resolution surfaces. Cropping rather than scaling
 // keeps the content at a constant size and bounds every frame to one monitor.
 sealed class DisplaySlide:IDisposable {
  readonly RectI screen;
  readonly int dir;
  nint host,leaving,arriving;
  int painted;
  public int Frames=>painted;
  public int SolidProbes,BlankProbes,OtherProbes,SkippedProbes;
  public static uint TestColor;
  public uint Tint;
  public nint Host=>host;
  public DisplaySlide(RectI bounds,int direction,FrameState old,FrameState next,bool enabled){
   screen=bounds;dir=direction;
   if(!enabled||!SystemParameters.ClientAreaAnimation||SystemParameters.HighContrast||Forms.SystemInformation.TerminalServerSession)return;
   try{
    host=CreateWindowExW(test?0x08000080:0x080000A0,"STATIC","Muelle.SpaceTransition",unchecked((int)(test?0x80000104:0x80000004)),bounds.X,bounds.Y,bounds.Width,bounds.Height,0,0,GetModuleHandleW(0),0);
    if(host==0)return;
    int one=1,corner=1;
    DwmSetWindowAttribute(host,3,ref one,4);
    DwmSetWindowAttribute(host,33,ref corner,4);
    if(!Bind(old,out leaving)||!Bind(next,out arriving)||(leaving==0&&arriving==0)){Dispose();return;}
    if(leaving!=0){Paint(0);DwmFlush();}
   }catch{Dispose();}
  }
  bool Bind(FrameState f,out nint token){
   token=0;
   if(f==null)return true;
   return f.Valid()&&Tagged(f)&&!IsIconic(f.H)&&DwmRegisterThumbnail(host,f.H,out token)==0&&
    DwmQueryThumbnailSourceSize(token,out var size)==0&&Math.Abs(size.Width-screen.Width)<=3&&Math.Abs(size.Height-screen.Height)<=3;
  }
  bool Segment(nint token,int x,int baseX){
   if(token==0)return true;
   int lo=Math.Max(0,x),hi=Math.Min(screen.Width,x+screen.Width);
   var props=new ThumbProps{flags=8,visible=0};
   if(hi>lo){
    props.flags=31;props.visible=1;props.alpha=255;
    props.dest=new Box{l=lo-baseX,t=0,r=hi-baseX,b=screen.Height};
    props.source=new Box{l=lo-x,t=0,r=hi-x,b=screen.Height};
   }
   return DwmUpdateThumbnailProperties(token,ref props)==0;
  }
  void Paint(int travel){
   int width=screen.Width,x0=-dir*travel,x1=dir*(width-travel);
   int x=leaving==0?Math.Max(x1,0):arriving==0?Math.Max(x0,0):0;
   int span=leaving==0?travel:arriving==0?width-travel:width;
   if(span<=0||host==0)return;
   if(!Segment(leaving,x0,x)||!Segment(arriving,x1,x)||
     !SetWindowPos(host,-1,screen.X+x,screen.Y,span,screen.Height,0x0250)){Dispose();return;}
   painted++;
  }
  public async Task Play(){
   if(host==0)return;
   var timer=Stopwatch.StartNew();
   while(host!=0){
    double t=Math.Clamp(timer.Elapsed.TotalMilliseconds/DesktopSlide.Duration,0,1);
    double smooth=t*t*(3-2*t);
    int travel=Math.Clamp((int)Math.Round(screen.Width*smooth),1,screen.Width-(arriving==0?1:0));
    Paint(travel);
    if(test&&host!=0&&t>.2&&t<.85&&painted%3==0)ProbeTestWindow();
    if(t>=1)break;
    await Task.Delay(9);
   }
  }
  [DllImport("user32")]static extern nint GetDC(nint h);
  [DllImport("user32")]static extern int ReleaseDC(nint h,nint dc);
  [DllImport("gdi32")]static extern uint GetPixel(nint dc,int x,int y);
  public static bool ReadReference(nint h,RectI r){
   if(!test||GetAncestor(WindowFromPoint(new Drawing.Point(r.Left+r.Width/2,r.Top+r.Height/2)),2)!=h)return false;
   var dc=GetDC(0);if(dc==0)return false;
   try{TestColor=GetPixel(dc,r.Left+r.Width/2,r.Top+r.Height/2);}
   finally{ReleaseDC(0,dc);}
   return TestColor!=0xffffffff;
  }
  void ProbeTestWindow(){
   // Only the isolated solid-colour test surface, no desktop recording.
   if(!test||host==0)return;
   DwmFlush();
   var r=BoundsOf(host);int x=r.X+r.Width/2,y=r.Y+r.Height/2;
   if(WindowFromPoint(new Drawing.Point(x,y))!=host){SkippedProbes++;return;}
   var dc=GetDC(0);if(dc==0)return;
   try{
    uint px=GetPixel(dc,x,y);
    Tint=px;
    if(Math.Abs((int)(px&255)-(int)(TestColor&255))<8&&Math.Abs((int)((px>>8)&255)-(int)((TestColor>>8)&255))<8&&Math.Abs((int)((px>>16)&255)-(int)((TestColor>>16)&255))<8)SolidProbes++;
    else if(px==0||px==0xFFFFFF)BlankProbes++;else OtherProbes++;
   }finally{ReleaseDC(0,dc);}
  }
  public void Dispose(){
   if(leaving!=0)DwmUnregisterThumbnail(leaving);
   if(arriving!=0)DwmUnregisterThumbnail(arriving);
   if(host!=0)DestroyWindow(host);
   host=leaving=arriving=0;
  }
 }
}
