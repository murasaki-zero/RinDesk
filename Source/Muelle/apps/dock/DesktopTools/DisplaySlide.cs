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
  readonly FrameState outgoing,incoming;
  nint host,leaving,arriving;
  DesktopSlide.CoverLifetime lifetime;
  int painted,lastTravel=-1;
  public int Frames=>painted;
  public int SolidProbes,BlankProbes,OtherProbes,SkippedProbes;
  public static uint TestColor;
  public uint Tint;
  public nint Host=>host;
  public DisplaySlide(RectI bounds,int direction,FrameState old,FrameState next,bool enabled){
   screen=bounds;dir=direction;outgoing=old;incoming=next;
   if(!enabled||!DesktopSlide.Enabled||dir is not (-1 or 1)||bounds.Width<2||bounds.Height<2||!DesktopSlide.Connected(bounds))return;
   try{
    host=CreateWindowExW(test?0x08000080:0x080000A0,"STATIC","Muelle.SpaceTransition",unchecked((int)(test?0x80000104:0x80000004)),bounds.X,bounds.Y,bounds.Width,bounds.Height,0,0,GetModuleHandleW(0),0);
    if(host==0)return;
    int one=1,corner=1;
    DwmSetWindowAttribute(host,3,ref one,4);
    DwmSetWindowAttribute(host,33,ref corner,4);
    if(!Bind(old,out leaving)||!Bind(next,out arriving)||(leaving==0&&arriving==0)){Dispose();return;}
    lifetime=new DesktopSlide.CoverLifetime(Dispose);
    if(leaving!=0){Paint(0);if(host!=0&&DwmFlush()!=0)Dispose();}
   }catch{Dispose();}
  }
  bool Bind(FrameState f,out nint token){
   token=0;
   if(f==null)return true;
   // A parked thumbnail can be blank even when DWM reports a valid size.
   return f.Full==screen&&Tagged(f)&&Fits(f)&&DwmRegisterThumbnail(host,f.H,out token)==0&&
    DwmQueryThumbnailSourceSize(token,out var size)==0&&Math.Abs(size.Width-screen.Width)<=3&&Math.Abs(size.Height-screen.Height)<=3;
  }
  static bool CanPaint(FrameState f)=>f==null||(!f.Parked&&Tagged(f)&&IsWindowVisible(f.H)&&!IsIconic(f.H)&&!Cloaked(f.H));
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
   if(span<=0||host==0||travel==lastTravel)return;
   // With two thumbnails only the source/destination clips change.
   bool move=painted==0||leaving==0||arriving==0;
   if(!Segment(leaving,x0,x)||!Segment(arriving,x1,x)||
     (move&&!SetWindowPos(host,-1,screen.X+x,screen.Y,span,screen.Height,0x0250))){Dispose();return;}
   painted++;lastTravel=travel;
  }
  public async Task Play(bool shortHop=false){
   if(host==0)return;
   double duration=shortHop?DesktopSlide.ShortDuration:DesktopSlide.Duration;
   if(!lifetime.Allows(duration)){Dispose();return;}
   var timer=Stopwatch.StartNew();
   while(host!=0){
    if(!lifetime.Allows()||!DesktopSlide.Connected(screen)||!CanPaint(outgoing)||!CanPaint(incoming)){Dispose();return;}
    double t=timer.Elapsed.TotalMilliseconds/duration;
    int last=screen.Width-(arriving==0?1:0);
    int travel=Math.Clamp((int)Math.Round(screen.Width*DesktopSlide.Ease(t)),1,last);
    Paint(travel);
    if(host==0)return;
    if(!await DesktopSlide.NextFrame()){Dispose();return;}
    if(test&&host!=0&&t>.2&&t<.85&&painted%3==0)ProbeTestWindow();
    if(travel==last)break;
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
   lifetime?.Dispose();
   if(host!=0)SetWindowPos(host,0,0,0,0,0,0x97);
   if(leaving!=0)DwmUnregisterThumbnail(leaving);
   if(arriving!=0)DwmUnregisterThumbnail(arriving);
   if(host!=0)DestroyWindow(host);
   host=leaving=arriving=0;
  }
 }
}
