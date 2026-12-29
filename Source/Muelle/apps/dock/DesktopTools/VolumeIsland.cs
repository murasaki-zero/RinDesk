using RectI=System.Drawing.Rectangle;
partial class Tools {
 // The panel has a 13 DIP transparent shadow margin. Position the visible
 // capsule eight DIPs below the menu, even when switching monitors mid-press.
 static int IslandHeight(Forms.Screen screen,double scale){
  int reserved=screen.WorkingArea.Top-screen.Bounds.Top;
  return reserved>=20*scale&&reserved<=54*scale?reserved:(int)Math.Round(28*scale);
 }
 void PlaceVolume(Forms.Screen screen){
  var h=Handle(hud);var r=screen.Bounds;
  void Align(){
   double s=Math.Max(1,GetDpiForWindow(h)/96d);
   int x=r.Left+(r.Width-(int)Math.Round(hud.Width*s))/2;
   int y=r.Top+IslandHeight(screen,s)-(int)Math.Round(5*s);
   SetWindowPos(h,-1,x,y,0,0,0x11);
  }
  Align();
  if(!hud.IsVisible)hud.Show();
  Align();
 }
 [DllImport("user32")]static extern nint GetShellWindow();
 [DllImport("user32")]static extern bool GetWindowBand(nint h,out uint band);
 const string IndicatorClass="XamlExplorerHostIslandWindow";
 static bool IsIndicator(nint h){
  if(h==0||GetWindowThreadProcessId(h,out int pid)==0||GetWindowThreadProcessId(GetShellWindow(),out int shell)==0||
    pid!=shell||ClassOf(h)!=IndicatorClass||!GetWindowBand(h,out uint band)||band!=18)return false;
  var r=BoundsOf(h);var s=Math.Max(1,GetDpiForWindow(h)/96d);
  return r.Width>=100*s&&r.Width<=410*s&&r.Height>=30*s&&r.Height<=145*s;
 }
 static nint IndicatorHost(){
  nint h=0;
  for(int i=0;i<32;i++){
   h=FindWindowExW(0,h,IndicatorClass,null);
   if(h==0||IsIndicator(h))return h;
  }
  return 0;
 }
 DispatcherTimer volumeWatch;
 long volumeSince;
 nint indicator;
 RectI previousIndicator;
 int indicatorY;
 void RestoreIndicator(){
  volumeWatch?.Stop();
  try{
   if(!previousIndicator.IsEmpty&&IsIndicator(indicator)&&BoundsOf(indicator).Top==indicatorY)
    SetWindowPos(indicator,0,previousIndicator.X,previousIndicator.Y,0,0,0x4015);
  }catch(EntryPointNotFoundException){}
  previousIndicator=RectI.Empty;indicator=0;
 }
 // Only follow the short-lived Explorer hardware flyout after a volume
 // change. Never hide the host, change its region, or alter keyboard input.
 void WatchSystemVolume(){
  try{
   volumeSince=Environment.TickCount64;
   if(indicator==0)indicator=IndicatorHost();
   if(volumeWatch==null){
    volumeWatch=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(45)};
    volumeWatch.Tick+=(_,_)=>FollowIndicator();
   }
   volumeWatch.Start();FollowIndicator();
  }catch(EntryPointNotFoundException){RestoreIndicator();}
 }
 void FollowIndicator(){
  try{
   var elapsed=Environment.TickCount64-volumeSince;
   if(elapsed>4500||!pref.Hud){RestoreIndicator();return;}
   if(indicator==0&&elapsed<500)indicator=IndicatorHost();
   if(!IsIndicator(indicator)||!IsWindowVisible(indicator)||Cloaked(indicator)){
    if(elapsed>=550||!previousIndicator.IsEmpty)RestoreIndicator();
    return;
   }
   var r=BoundsOf(indicator);
   if(!previousIndicator.IsEmpty&&r.Top==indicatorY)return;
   var monitor=Forms.Screen.FromRectangle(r).Bounds;
   double scale=Math.Max(1,GetDpiForWindow(indicator)/96d);
   if(elapsed>1050||r.Bottom<monitor.Bottom-185*scale||Math.Abs(r.Left+r.Width/2-monitor.Left-monitor.Width/2)>60*scale)return;
   previousIndicator=r;indicatorY=Forms.SystemInformation.VirtualScreen.Bottom+48;
   if(!SetWindowPos(indicator,0,r.Left,indicatorY,0,0,0x4015))RestoreIndicator();
  }catch{RestoreIndicator();}
 }
 async Task CheckIsland(List<string> result){
  var old=pref.Hud;pref.Hud=true;
  try{
   foreach(var screen in Forms.Screen.AllScreens){
    ShowHud(1,12,screen);await Task.Delay(115);
    var r=BoundsOf(Handle(hud));var s=GetDpiForWindow(Handle(hud))/96d;
    double y=(r.Top-screen.Bounds.Top-IslandHeight(screen,s))/s+13;
    if(Math.Abs(y-8)>2||Math.Abs(r.Left+r.Width/2-screen.Bounds.Left-screen.Bounds.Width/2)>2)
     throw new InvalidOperationException("volume alignment "+r);
    result.Add($"island {r} gap={y:F0} OK");
   }
   ShowHud(2,25);await Task.Delay(90);
   if(BoundsOf(Handle(hud)).Top<Display.Bounds.Top+Display.Bounds.Height/2)throw new InvalidOperationException("brightness moved");
   try{result.Add("system volume indicator identified "+(IndicatorHost()!=0));}catch(EntryPointNotFoundException){}
  }finally{hudTimeout?.Stop();hud?.Hide();pref.Hud=old;}
 }
}
