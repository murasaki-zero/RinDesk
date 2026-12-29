using RectI=System.Drawing.Rectangle;
partial class Tools {
 // A single transient, double-width strip. Both views move by exactly the same
 // number of physical pixels. There is no background capture or disk cache.
 sealed class DesktopSlide:IDisposable {
  public const double Duration=255;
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
  nint surface,strip,pixels,previous;
  int offset;
  public int Frames{get;private set;}
  public int Paired,Errors,Compared,Different;
  public bool Textured;
  readonly List<long> framesAt=new();
  public string Stats=>$"panorama {bounds.X} {step} frames={Frames} at={string.Join(',',framesAt)} paired={Paired} compared={Compared} errors={Errors} distinct={Different} textured={Textured}";
  DesktopSlide(RectI r,int direction){
   bounds=r;step=direction;initial=step>0?0:r.Width;final=r.Width-initial;offset=initial;handler=Messages;
  }
  public static DesktopSlide Begin(RectI r,int step,bool enabled){
   if(!enabled||!SystemParameters.ClientAreaAnimation||SystemParameters.HighContrast||Forms.SystemInformation.TerminalServerSession||
     !OperatingSystem.IsWindowsVersionAtLeast(10,0,19041)||r.Width<2||r.Height<2||(long)r.Width*r.Height>10000000)return null;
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
   if(!SetWindowPos(surface,-1,bounds.X,bounds.Y,bounds.Width,bounds.Height,0x50)||!Blit())return false;
   return DwmFlush()==0&&BoundsOf(surface)==bounds;
  }
  nint Messages(nint h,int msg,nint w,nint l,nuint id,nuint data){
   if(msg==15&&h==surface){Blit();ValidateRect(h,0);return 0;}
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
  public async Task Play(bool check){
   if(surface==0||BoundsOf(surface)!=bounds||!Forms.Screen.AllScreens.Any(s=>s.Bounds==bounds))return;
   DwmFlush();
   if(!Capture(final))return;
   if(!SetWindowDisplayAffinity(surface,0))return;
   if(test&&check)CompareSides();
   var timer=Stopwatch.StartNew();
   while(surface!=0){
    double t=Math.Clamp(timer.Elapsed.TotalMilliseconds/Duration,0,1);
    double fraction=t*t*(3-2*t);
    offset=initial+step*(int)Math.Round(bounds.Width*fraction);
    if(!Blit())break;
    Frames++;if(test)framesAt.Add(timer.ElapsedMilliseconds);
    // Wait for the compositor without blocking keyboard and mouse hooks.
    var before=timer.ElapsedMilliseconds;
    await Task.Run(DwmFlush);
    if(test&&check&&Paired==0&&fraction>.30&&fraction<.76)Probe();
    if(t>=1)break;
    if(timer.ElapsedMilliseconds-before<3)await Task.Delay(4);
   }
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
   bool ok=true;
   try{
    foreach(int x in new[]{split/3,split*2/3,split+offset/3,split+offset*2/3}){
     foreach(int y in new[]{bounds.Height/2}){
      int left=bounds.Left+x,top=bounds.Top+y;
      uint a=GetPixel(strip,x+offset,y),b=GetPixel(dc,left,top);
      Compared++;
      if(a==0xffffffff||b==0xffffffff||Enumerable.Range(0,3).Any(k=>Math.Abs((int)((a>>(8*k))&255)-(int)((b>>(8*k))&255))>8)){Errors++;ok=false;}
     }
    }
    if(ok)Paired++;
   }finally{ReleaseDC(0,dc);}
  }
  public void Dispose(){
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
