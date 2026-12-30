using RectI=System.Drawing.Rectangle;
partial class Tools {
 // The bitmap belongs to one space on one output. Never serialize it or
 // activate an app on a storage desktop to take another picture.
 readonly record struct PreviewKey(Guid Home,RectI Screen,FrameState Window);
 readonly Dictionary<PreviewKey,BitmapSource> previews=new();
 [DllImport("user32")]static extern bool GetWindowDisplayAffinity(nint h,out uint flags);
 static bool PreviewAllowed(FrameState f)=>f==null||Tagged(f)&&f.Valid()&&
   (!GetWindowDisplayAffinity(f.H,out uint flags)||flags==0);
 BitmapSource PreviewFor(FrameState group,FrameState window){
  var key=new PreviewKey(group.HomeDesk,group.Full,window);
  if(!PreviewAllowed(window))previews.Remove(key);
  return previews.GetValueOrDefault(key);
 }
 void TrimPreviews(){
  foreach(var key in previews.Keys.ToArray())
   if(!localFrames.Any(f=>f.Full==key.Screen&&f.HomeDesk==key.Home&&(key.Window==null||key.Window==f)))
    previews.Remove(key);
 }
 void RememberSpace(RectI screen,Guid home,FrameState window,DesktopSlide slide){
  var key=new PreviewKey(home,screen,window);
  if(home==Guid.Empty||!PreviewAllowed(window)||window!=null&&!Fits(window)){previews.Remove(key);return;}
  try{
   var image=DesktopSlide.Miniature(screen,slide);
   if(image==null)return;
   previews.Remove(key);
   if(previews.Count>=24)previews.Remove(previews.Keys.First());
   previews[key]=image;
  }catch(ExternalException){}catch(ArgumentException){}
 }
 // After a helper restart the journal survives, but there are no saved
 // pixels. Ask only the verified parked HWND to paint, off the UI thread.
 [DllImport("user32")]static extern bool PrintWindow(nint hwnd,nint dc,uint flags);
 bool readingParked;
 static BitmapSource ReadParkedPreview(FrameState f,RectI screen){
  if(!PreviewAllowed(f)||!Cloaked(f.H)||IsHungAppWindow(f.H)||!SameFrame(BoundsOf(f.H),screen)||
     (long)screen.Width*screen.Height>10000000)return null;
  using var bitmap=new Drawing.Bitmap(screen.Width,screen.Height,System.Drawing.Imaging.PixelFormat.Format24bppRgb);
  using var graphics=Drawing.Graphics.FromImage(bitmap);
  var dc=graphics.GetHdc();
  try{
   if(!PrintWindow(f.H,dc,2)||!PreviewAllowed(f))return null;
   return DesktopSlide.Miniature(screen,null,dc);
  }finally{graphics.ReleaseHdc(dc);}
 }
 async Task FillMissingPreviews(StripSession s){
  if(readingParked||s!=spaceStrip)return;
  readingParked=true;
  try{
   foreach(var f in s.Frames.ToArray()){
    if(s!=spaceStrip)return;
    if(!f.Parked||PreviewFor(f,f)!=null||!StoragePresent(f))continue;
    var image=await Task.Run(()=>ReadParkedPreview(f,s.Screen));
    if(s!=spaceStrip||!CurrentStrip(s))return;
    if(image==null||!f.Parked||!PreviewAllowed(f)||previews.Count>=24)continue;
    int i=Array.FindIndex(s.Tiles,t=>t.H==f.H);
    if(i<0)continue;
    previews[new(s.Home,s.Screen,f)]=image;
    s.Tiles[i]=s.Tiles[i] with{Preview=image};
    if(Mouse.Captured==null&&!Down(1))DrawStrip(s);
   }
  }catch(Exception){/* The last visible frame or the icon remains usable. */}
  finally{readingParked=false;}
 }
 sealed partial class DesktopSlide {
  [DllImport("gdi32")]static extern int SetStretchBltMode(nint dc,int mode);
  [DllImport("gdi32")]static extern bool StretchBlt(nint dc,int x,int y,int w,int h,nint src,int sx,int sy,int sw,int sh,uint op);
  public static BitmapSource Miniature(RectI screen,DesktopSlide slide,nint source=0){
   if(!Connected(screen))return null;
   int w=Math.Clamp((int)Math.Round(360d*screen.Width/Math.Max(screen.Width,screen.Height)),1,360);
   int h=Math.Clamp((int)Math.Round(360d*screen.Height/Math.Max(screen.Width,screen.Height)),1,360);
   bool cached=slide!=null&&slide.strip!=0&&slide.bounds==screen;
   nint src=cached?slide.strip:source!=0?source:GetDC(0);
   if(src==0)return null;
   nint dc=0,bmp=0,old=0;
   try{
    dc=CreateCompatibleDC(src);if(dc==0)return null;
    bmp=CreateCompatibleBitmap(src,w,h);if(bmp==0)return null;
    old=SelectObject(dc,bmp);if(old==0||old==-1)return null;
    SetStretchBltMode(dc,4);
    if(!StretchBlt(dc,0,0,w,h,src,cached?slide.initial:source!=0?0:screen.Left,cached||source!=0?0:screen.Top,
       screen.Width,screen.Height,Copy)||!GdiFlush())return null;
    SelectObject(dc,old);old=0;
    var image=Imaging.CreateBitmapSourceFromHBitmap(bmp,0,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
    image.Freeze();return image;
   }finally{
    if(old!=0&&old!=-1)SelectObject(dc,old);
    if(bmp!=0)DeleteObject(bmp);
    if(dc!=0)DeleteDC(dc);
    if(!cached&&source==0)ReleaseDC(0,src);
   }
  }
 }
}
