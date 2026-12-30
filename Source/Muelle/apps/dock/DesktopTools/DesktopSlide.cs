using RectI=System.Drawing.Rectangle;
partial class Tools {
 // A single transient, double-width strip. Both views move by exactly the same
 // number of physical pixels. The two captures stay in memory for this move only.
 sealed partial class DesktopSlide:IDisposable {
  public const double Duration=285,ShortDuration=180;
  public static bool Enabled=>SystemParameters.ClientAreaAnimation&&!SystemParameters.HighContrast&&
   !Forms.SystemInformation.TerminalServerSession;
  [StructLayout(LayoutKind.Sequential)]
  struct MonitorArea {public int size;public Box screen,work;public uint flags;}
  [DllImport("user32",ExactSpelling=true)]static extern bool GetMonitorInfoW(nint monitor,ref MonitorArea info);
  public static bool Connected(RectI r){
   var monitor=MonitorFromPoint(new(r.X+r.Width/2,r.Y+r.Height/2),0);
   var info=new MonitorArea{size=Marshal.SizeOf<MonitorArea>()};
   return monitor!=0&&GetMonitorInfoW(monitor,ref info)&&
    r==RectI.FromLTRB(info.screen.l,info.screen.t,info.screen.r,info.screen.b);
  }
  // The owning UI thread must destroy its HWND. Keep this timer independent
  // of the application window being restored, which may take seconds to reply.
  public sealed class CoverLifetime:IDisposable {
   const int MaxMs=750;
   readonly long start=Environment.TickCount64;
   readonly DispatcherTimer timeout;
   public CoverLifetime(Action close){
    timeout=new DispatcherTimer(DispatcherPriority.Send){Interval=TimeSpan.FromMilliseconds(MaxMs)};
    timeout.Tick+=(_,_)=>{timeout.Stop();close();};
    timeout.Start();
   }
   public bool Allows(double ms=0)=>timeout.IsEnabled&&Environment.TickCount64-start+ms<MaxMs;
   public void Dispose()=>timeout.Stop();
  }
  // A gentle launch, with more time reserved for the deceleration at the end.
  public static double Ease(double t){
   t=Math.Clamp(t,0,1);
   return t*t*(6+t*(3*t-8));
  }
  public static async Task<bool> NextFrame(){
   var start=Stopwatch.GetTimestamp();
   if(await Task.Run(DwmFlush)!=0)return false;
   // Some drivers return immediately. Never spin on an idle compositor.
   if(Stopwatch.GetElapsedTime(start).TotalMilliseconds<3)await Task.Delay(5);
   return true;
  }
  const int Exclude=0x11;
  const uint Copy=0x00cc0020,IncludeLayers=0x40000000;
  [DllImport("user32")]static extern bool SetWindowDisplayAffinity(nint h,int flags);
  [DllImport("user32")]static extern bool ValidateRect(nint h,nint region);
  [DllImport("user32")]static extern nint GetDC(nint h);
  [DllImport("user32")]static extern int ReleaseDC(nint h,nint dc);
  [DllImport("gdi32")]static extern nint CreateCompatibleDC(nint original);
  [DllImport("gdi32")]static extern nint CreateCompatibleBitmap(nint dc,int w,int h);
  [DllImport("gdi32")]static extern nint SelectObject(nint dc,nint item);
  [DllImport("gdi32")]static extern bool DeleteDC(nint dc);
  [DllImport("gdi32")]static extern bool BitBlt(nint dest,int x,int y,int w,int h,nint src,int left,int top,uint op);
  [DllImport("gdi32")]static extern bool GdiFlush();
  [DllImport("gdi32")]static extern uint GetPixel(nint dc,int x,int y);
  delegate nint Subclass(nint h,int msg,nint w,nint l,nuint id,nuint data);
  [DllImport("comctl32")]static extern bool SetWindowSubclass(nint h,Subclass proc,nuint id,nuint data);
  [DllImport("comctl32")]static extern nint DefSubclassProc(nint h,int msg,nint w,nint l);
  readonly RectI bounds;
  readonly int step,initial,final;
  readonly Subclass handler;
  CoverLifetime lifetime;
  nint surface,strip,pixels,previous;
  int offset;
  public bool IsValid=>surface!=0&&lifetime?.Allows()==true&&BoundsOf(surface)==bounds&&Connected(bounds);
  public int Frames{get;private set;}
  public int Paired,Errors,Compared,Different;
  public bool Textured;
  readonly List<long> framesAt=new();
  public string Stats=>$"panorama {bounds.X} {step} frames={Frames} at={string.Join(',',framesAt)} paired={Paired} compared={Compared} errors={Errors} distinct={Different} textured={Textured}";
  DesktopSlide(RectI r,int direction){
   bounds=r;step=direction;initial=step>0?0:r.Width;final=r.Width-initial;offset=initial;handler=Messages;
  }
  public static DesktopSlide Begin(RectI r,int step,bool enabled){
   if(!enabled||!Enabled||step is not (-1 or 1)||
     !OperatingSystem.IsWindowsVersionAtLeast(10,0,19041)||r.Width<2||r.Height<2||(long)r.Width*r.Height>10000000||!Connected(r))return null;
   var slide=new DesktopSlide(r,step);
   try{if(slide.Start())return slide;}catch{}
   slide.Dispose();
   return null;
  }
  bool Capture(int start){
   var dc=GetDC(0);
   if(dc==0)return false;
   try{
    if(strip==0){
     strip=CreateCompatibleDC(dc);if(strip==0)return false;
     pixels=CreateCompatibleBitmap(dc,2*bounds.Width,bounds.Height);if(pixels==0)return false;
     previous=SelectObject(strip,pixels);if(previous==0||previous==-1)return false;
    }
    return BitBlt(strip,start,0,bounds.Width,bounds.Height,dc,bounds.Left,bounds.Top,Copy|IncludeLayers)&&GdiFlush();
   }finally{ReleaseDC(0,dc);}
  }
  bool Start(){
   if(!Capture(initial))return false;
   surface=CreateWindowExW(0x08000080,"STATIC","Muelle.DesktopSlide",unchecked((int)0x80000000),
      bounds.X,bounds.Y,bounds.Width,bounds.Height,0,0,GetModuleHandleW(0),0);
   if(surface==0||!SetWindowSubclass(surface,handler,1,0))return false;
   int one=1;
   DwmSetWindowAttribute(surface,3,ref one,4);DwmSetWindowAttribute(surface,33,ref one,4);
   // Exclude only our own temporary cover while obtaining the incoming view.
   if(!SetWindowDisplayAffinity(surface,Exclude))return false;
   lifetime=new CoverLifetime(Dispose);
   if(!SetWindowPos(surface,-1,bounds.X,bounds.Y,bounds.Width,bounds.Height,0x50)||!Blit())return false;
   ValidateRect(surface,0);
   return DwmFlush()==0&&IsValid;
  }
  nint Messages(nint h,int msg,nint w,nint l,nuint id,nuint data){
   if(msg==15&&h==surface){Blit();ValidateRect(h,0);return 0;}
   if(msg==0x82&&h==surface)surface=0; // WM_NCDESTROY
   if(msg==20)return 1;
   if(msg==0x21)return 3;
   if(msg==0x84)return -1;
   return DefSubclassProc(h,msg,w,l);
  }
  bool Blit(){
   if(surface==0||strip==0)return false;
   var dc=GetDC(surface);if(dc==0)return false;
   try{return BitBlt(dc,0,0,bounds.Width,bounds.Height,strip,offset,0,Copy)&&GdiFlush();}
   finally{ReleaseDC(surface,dc);}
  }
  public async Task Play(bool check,bool shortHop=false){
   double duration=shortHop?ShortDuration:Duration;
   try{
    if(!IsValid||!lifetime.Allows(duration)||!await NextFrame()||!IsValid)return;
    if(!Capture(final)||!SetWindowDisplayAffinity(surface,0)||!lifetime.Allows(duration))return;
    if(test&&check)CompareSides();
    var timer=Stopwatch.StartNew();
    while(IsValid){
     double t=timer.Elapsed.TotalMilliseconds/duration;
     double fraction=Ease(t);
     int next=initial+step*(int)Math.Round(bounds.Width*fraction);
     if(next!=offset){
      offset=next;
      if(!Blit())break;
      Frames++;if(test)framesAt.Add(timer.ElapsedMilliseconds);
     }
     if(!await NextFrame()||!IsValid)break;
     if(test&&check&&Paired==0&&fraction>.30&&fraction<.76)Probe();
     if(offset==final)break;
    }
   }finally{Dispose();}
  }
  // Test-only comparisons against the in-memory strip. Log only counts.
  void CompareSides(){
   var colors=new HashSet<uint>();
   for(int i=1;i<13;i++)for(int j=1;j<7;j++){
    int x=bounds.Width*i/13,y=bounds.Height*j/7;
    var a=GetPixel(strip,x,y);var b=GetPixel(strip,x+bounds.Width,y);
    if(a!=b)Different++;
    colors.Add(a);colors.Add(b);
   }
   Textured=colors.Count>=5;
  }
  void Probe(){
   int split=bounds.Width-offset;
   if(split<4||split>=bounds.Width-4||BoundsOf(surface)!=bounds)return;
   var dc=GetDC(0);if(dc==0)return;
   // A GetPixel on the desktop may synchronously read back a whole frame.
   // Transfer one row once, then sample our own bitmap for all four points.
   nint scan=0,line=0,old=0;
   bool ok=true;
   try{
    scan=CreateCompatibleDC(dc);if(scan==0)return;
    line=CreateCompatibleBitmap(dc,bounds.Width,1);if(line==0)return;
    old=SelectObject(scan,line);if(old==0||old==-1)return;
    int y=bounds.Height/2;
    if(!BitBlt(scan,0,0,bounds.Width,1,dc,bounds.Left,bounds.Top+y,Copy|IncludeLayers)||!GdiFlush())return;
    foreach(int x in new[]{split/3,split*2/3,split+offset/3,split+offset*2/3}){
      uint a=GetPixel(strip,x+offset,y),b=GetPixel(scan,x,0);
      Compared++;
      if(a==0xffffffff||b==0xffffffff||Enumerable.Range(0,3).Any(k=>Math.Abs((int)((a>>(8*k))&255)-(int)((b>>(8*k))&255))>8)){Errors++;ok=false;}
    }
    if(ok)Paired++;
   }finally{
    if(old!=0&&old!=-1)SelectObject(scan,old);
    if(line!=0)DeleteObject(line);
    if(scan!=0)DeleteDC(scan);
    ReleaseDC(0,dc);
   }
  }
  public void Dispose(){
   lifetime?.Dispose();
   if(surface!=0)DestroyWindow(surface);
   surface=0;
   if(strip!=0&&previous!=0&&previous!=-1)SelectObject(strip,previous);
   if(pixels!=0)DeleteObject(pixels);
   if(strip!=0)DeleteDC(strip);
   strip=pixels=previous=0;
   GC.KeepAlive(handler);
  }
 }
}
