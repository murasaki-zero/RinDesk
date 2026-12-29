using PtI=System.Drawing.Point;
using RectI=System.Drawing.Rectangle;
using Shape=System.Windows.Shapes;
partial class Tools {
 [DllImport("user32")]static extern nint SendMessageTimeoutW(nint h,int msg,nint w,nint l,int flags,int timeout,out nint result);
 [DllImport("user32")]static extern int GetWindowTextLengthW(nint h);
 static bool DragZone(nint h,int x,int y){
  int coord=(x&65535)|((y&65535)<<16);
  return SendMessageTimeoutW(h,0x84,0,coord,0x22,8,out nint hit)!=0&&hit==2;
 }
 static RectI VisibleFrame(nint h){
  return DwmGetWindowAttribute(h,9,out Box b,16)==0?RectI.FromLTRB(b.l,b.t,b.r,b.b):BoundsOf(h);
 }
 static bool LightTarget(nint h,bool managed){
  if(!IsWindowVisible(h)||IsIconic(h)||(GetWindowLongW(h,-20)&0x08000088)!=0||GetWindow(h,4)!=0)return false;
  int style=GetWindowLongW(h,-16);
  if(!managed&&((style&0xc00000)!=0xc00000||!CanResize(style)))return false;
  if(GetWindowTextLengthW(h)==0||!IsWindowEnabled(h)||Cloaked(h))return false;
  var rect=BoundsOf(h);
  return rect.Width>=305&&rect.Height>=115&&Forms.Screen.FromRectangle(rect).Bounds.IntersectsWith(rect);
 }
 // Vector buttons share one small non-activating transparent surface per window.
 static FrameworkElement LightFace(bool expanded,bool full,bool hover,Action<int> click,Signal signal=null){
  var row=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
  var capsule=new Border{CornerRadius=new(5),Background=expanded?B("#F5F4F4F6"):Brushes.Transparent,Child=row};
  var marks=new List<Shape.Path>();
  var dots=new List<Shape.Ellipse>();
  string[] glyphs={"M 3.4 3.4 L 9.6 9.6 M 3.4 9.6 L 9.6 3.4","M 2.7 6.5 H 10.3",
    full?"M 6 6 H 1.8 L 6 1.8 Z M 7 7 H 11.2 L 7 11.2 Z":"M 2.5 2.5 H 8 L 2.5 8 Z M 10.5 10.5 H 5 L 10.5 5 Z"};
  Brush[] colors={B("#FF5F57"),B("#FFBD2E"),B("#28C840")},strokes={B("#DF4942"),B("#DFA01B"),B("#19A92F")};
  var gray=B("#C3C4C8");var edge=B("#9FA1A6");
  var zoom=Geometry.Parse("M 3 5.8 H 5.8 V 3 H 7.2 V 5.8 H 10 V 7.2 H 7.2 V 10 H 5.8 V 7.2 H 3 Z");
  for(int i=0;i<3;i++){
   int which=i;
   var tile=new Border{Width=20,Height=20,Background=Brushes.Transparent,Cursor=Cursors.Hand};
   if(which==2&&signal!=null){
    tile.MouseEnter+=(_,_)=>signal.GreenHot=true;
    tile.MouseLeave+=(_,_)=>signal.GreenHot=false;
    tile.MouseRightButtonDown+=(_,e)=>e.Handled=true;
    tile.MouseRightButtonUp+=(_,e)=>{e.Handled=true;if(signal.GreenHot)click(4);};
   }
   var dot=new Grid{Width=13,Height=13};
   var disc=new Shape.Ellipse{Fill=colors[i],Stroke=strokes[i],StrokeThickness=.65};
   dots.Add(disc);dot.Children.Add(disc);
   var mark=new Shape.Path{Data=Geometry.Parse(glyphs[i]),Stroke=B("#A3231714"),StrokeThickness=i==2?.5:1.3,Fill=i==2?B("#A3231714"):null,Opacity=hover?1:0};
   marks.Add(mark);dot.Children.Add(mark);tile.Child=dot;
   bool armed=false,optionAtPress=false;
   tile.MouseLeftButtonDown+=(_,e)=>{
    e.Handled=true;optionAtPress=Down(RA);armed=tile.CaptureMouse();
   };
   tile.LostMouseCapture+=(_,_)=>armed=false;
   tile.MouseLeftButtonUp+=(_,e)=>{
    e.Handled=true;var pt=e.GetPosition(tile);
    bool fire=armed&&pt.X>=0&&pt.Y>=0&&pt.X<tile.ActualWidth&&pt.Y<tile.ActualHeight;
    tile.ReleaseMouseCapture();
    if(!fire)return;
    if(which==2){
     // Never turn an Option-click into full screen if the key was released early.
     if(optionAtPress!=Down(RA))return;
     if(optionAtPress){if(!full)click(3);return;}
    }
    click(which);
   };
   row.Children.Add(tile);
  }
  var green=marks[2].Data;
  void Refresh(){
   bool color=hover||signal==null||signal.Active;
   for(int i=0;i<dots.Count;i++){
    dots[i].Fill=color?colors[i]:gray;dots[i].Stroke=color?strokes[i]:edge;
    marks[i].Opacity=hover?1:0;
   }
   marks[2].Data=!full&&signal?.Option==true?zoom:green;
  }
  if(signal!=null)signal.Refresh=Refresh;
  row.MouseEnter+=(_,_)=>{hover=true;Refresh();};
  row.MouseLeave+=(_,_)=>{hover=false;Refresh();};
  Refresh();
  return capsule;
 }
 sealed class Signal:IDisposable{
  public nint H;public int Pid;public HwndSource Layer;
  public bool Full,HoverOnly,Crowded,Shown;
  public bool Active,Option,GreenHot;
  public Action Refresh;
  public RectI Frame,Position;
  public long CheckedAt;
  public void Hide(){
   if(Shown&&Layer!=null)SetWindowPos(Layer.Handle,0,0,0,0,0,0x97);
   Shown=GreenHot=false;
  }
  public void Dispose(){Layer?.Dispose();Layer=null;Refresh=null;Shown=GreenHot=false;}
 }
 readonly Dictionary<nint,Signal> lights=new();
 long nextLights;
 nint lastActive;
 void ClearLights(){
  CloseLayoutMenu();layoutHover=null;
  foreach(var s in lights.Values)s.Dispose();
  lights.Clear();nextLights=0;
 }
 bool Managed(nint h)=>localFrames.Any(f=>f.H==h)||spaces.Any(f=>f.Frame.H==h);
 bool ValidLight(Signal s){
  var h=s.H;
  return !spaceBusy&&selection==null&&!Down(16)&&pref.Lights&&s.Shown&&s.Layer!=null&&
    lights.TryGetValue(h,out var current)&&s==current&&GetWindowThreadProcessId(h,out int pid)!=0&&pid==s.Pid&&
    LightTarget(h,s.Full)&&VisibleFrame(h)==s.Frame&&s.Full==Managed(h)&&!IsHungAppWindow(h);
 }
 void LightClick(Signal s,int which){
  var h=s.H;
  if(!ValidLight(s)||WindowFromPoint(Cursor())!=s.Layer.Handle)return;
  if(which==4){if(!Down(RA))OpenLayoutMenu(s);return;}
  CloseLayoutMenu();
  if(which==2){ToggleWindow(h);return;}
  if(which==3){
   if(s.Full||!Down(RA))return;
   if((GetWindowLongW(h,-16)&0x10000)==0||!PostMessageW(h,0x112,IsZoomed(h)?0xf120:0xf030,0))
    Note("当前窗口不支持最大化或还原");
   return;
  }
  if(!WindowCommand(h,which))Note("当前应用不允许此操作");
 }
 static bool WindowCommand(nint h,int which){
  if(which is not (0 or 1))return false;
  // Custom Chromium frames may omit WS_SYSMENU while remaining resizable.
  if((GetWindowLongW(h,-16)&0x80000)==0)
   return which==0?PostMessageW(h,0x10,0,0):ShowWindowAsync(h,6);
  return PostMessageW(h,0x112,which==0?0xf060:0xf020,0);
 }
 static void LocateLight(Signal s,RectI r,bool full,long now){
  var h=s.H;double scale=Math.Max(1,GetDpiForWindow(h)/96.0);
  int Dip(int v)=>(int)Math.Round(v*scale);
  var monitor=Forms.Screen.FromHandle(h);
  var screen=monitor.Bounds;
  var old=(s.Crowded,s.Full,s.HoverOnly);
  s.Frame=r;s.Full=full;s.CheckedAt=now;
  s.Crowded=false;s.HoverOnly=full;
  int x=r.Left+Dip(8),y=r.Top+Dip(6);
  if(!full){
   int center=r.Top+Dip(17);
   bool safe=false;
   foreach(int start in new[]{8,32}){
    int left=r.Left+Dip(start);
    if(DragZone(h,left+Dip(4),center)&&DragZone(h,left+Dip(32),center)&&DragZone(h,left+Dip(60),center)){
     x=left;safe=true;break;
    }
   }
   // Custom tab strips offer no HTCAPTION area. Stay inside the frame;
   // holding Shift temporarily reveals the app's own controls.
   s.Crowded=!safe;
  }
  if(full)y=Math.Max(r.Top+Dip(6),screen.Top+Dip(33));
  x=Math.Max(x,screen.Left+Dip(6));
  y=Math.Max(y,screen.Top+Dip(5));
  if((s.Crowded,s.Full,s.HoverOnly)!=old)s.Dispose();
  s.Position=new RectI(x,y,Dip(64),Dip(22));
 }
 void PresentLight(Signal s,PtI cursor,bool moving,bool refresh,bool active,bool option){
  var h=s.H;var r=s.Frame;var pos=s.Position;
  if(!IsWindowVisible(h)||IsIconic(h)||!IsWindowEnabled(h)||VisibleFrame(h)!=r){s.Hide();return;}
  bool hot=s.HoverOnly&&cursor.X>=r.Left&&cursor.X<pos.Right+pos.Height&&cursor.Y>=r.Top-9&&cursor.Y<pos.Bottom+12;
  if(!r.Contains(pos)||(s.HoverOnly&&!hot&&layoutMenu?.Target!=s)||(moving&&!s.Shown)||Down(16)){s.Hide();return;}
  if(!s.Shown&&!Forms.SystemInformation.VirtualScreen.Contains(pos)){s.Hide();return;}
  if(s.Active!=active||s.Option!=option){
   s.Active=active;s.Option=option;
   s.Refresh?.Invoke();
  }
  if(s.Layer==null){
   var src=new HwndSource(new HwndSourceParameters("Muelle.WindowLights"){
    WindowStyle=unchecked((int)0x80000000),ExtendedWindowStyle=0x08000080,UsesPerPixelTransparency=true,
    PositionX=pos.X,PositionY=pos.Y,Width=pos.Width,Height=pos.Height,AcquireHwndFocusInMenuMode=false
   });
   s.Layer=src;
   src.CompositionTarget.BackgroundColor=Colors.Transparent;
   src.CompositionTarget.RenderMode=RenderMode.SoftwareOnly;
   src.AddHook((nint hwnd,int msg,nint w,nint l,ref bool used)=>{
    if(msg==0x21){used=true;return 3;}
    return 0;
   });
   src.RootVisual=LightFace(s.Crowded||s.HoverOnly,s.Full,false,i=>LightClick(s,i),s);
  }
  if(!refresh&&s.Shown)return;
  var self=s.Layer.Handle;
  var prev=GetWindow(h,3);
  // Place immediately above this window, never make the lights topmost.
  if(prev!=self&&(GetWindowLongW(prev,-20)&8)!=0)prev=0;
  if(s.Shown&&BoundsOf(self)==pos&&prev==self)return;
  s.Shown=SetWindowPos(self,prev==self?0:prev,pos.X,pos.Y,pos.Width,pos.Height,0x50u|(prev==self?4u:0u));
 }
 void ScanLights(long now){
  var candidates=new List<nint>();
  EnumWindows((h,arg)=>{if(LightTarget(h,Managed(h)))candidates.Add(h);return true;},0);
  var seen=new HashSet<nint>();
  foreach(var h in candidates){
   GetWindowThreadProcessId(h,out int pid);
   if(!lights.TryGetValue(h,out var s)||s.Pid!=pid){
    if(!AppWindow(h))continue;
    s?.Dispose();s=new Signal{H=h,Pid=pid};lights[h]=s;
   }
   bool full=Managed(h);var r=VisibleFrame(h);
   if(!full&&!IsZoomed(h)&&SameFrame(r,Forms.Screen.FromHandle(h).Bounds))continue;
   if(s.Frame!=r||s.Full!=full||now-s.CheckedAt>4500)LocateLight(s,r,full,now);
   seen.Add(h);
  }
  foreach(var h in lights.Keys.Where(x=>!seen.Contains(x)).ToArray()){lights[h].Dispose();lights.Remove(h);}
 }
 void TickLights(){
  if(test)return;
  if(spaceStrip!=null){if(lights.Count!=0||layoutMenu!=null)ClearLights();return;}
  if(!pref.Lights){if(lights.Count>0||layoutMenu!=null)ClearLights();return;}
  var now=Environment.TickCount64;var active=GetForegroundWindow();
  if(active==0||selection!=null){if(lights.Count>0)ClearLights();return;}
  bool moving=Down(1);
  bool scan=!moving&&(active!=lastActive||now>=nextLights);
  try{
   if(scan){
    lastActive=active;nextLights=now+840;
    ScanLights(now);
   }
   var pt=Cursor();bool option=Down(RA);Signal green=null;
   foreach(var s in lights.Values){
    if(!scan&&!moving&&!s.HoverOnly&&!s.Shown)continue;
    bool zoom=option&&!s.Full&&s.Position.Contains(pt)&&(GetWindowLongW(s.H,-16)&0x10000)!=0;
    PresentLight(s,pt,moving,scan,s.H==active,zoom);
    if(s.Shown&&s.GreenHot&&s.Position.Contains(pt))green=s;
    if(!s.Shown&&!s.HoverOnly&&!moving&&!Down(16))nextLights=Math.Min(nextLights,now+120);
   }
   TickLayoutMenu(green,pt,now,active);
  }catch{ClearLights();lastActive=active;nextLights=now+2500;}
 }
}

