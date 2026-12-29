partial class Tools {
 [DllImport("user32")]static extern nint SetWindowsHookExW(int type,Hook cb,nint mod,uint thread);
 [DllImport("user32")]static extern bool UnhookWindowsHookEx(nint hook);
 [DllImport("user32")]static extern nint CallNextHookEx(nint h,int code,nint wp,nint lp);
 [DllImport("kernel32")]static extern nint GetModuleHandleW(nint name);
 delegate nint Hook(int code,nint wp,nint lp);
 Hook keyCb,mouseCb;nint keyHook,mouseHook;
 volatile int wheelMode;
 int remaining;
 nint smoothTarget;
 int smoothPos,smoothKeys;
 DispatcherTimer glide;
 bool NaturalWheel=>pref.MacKeys?pref.MacNatural:pref.Reverse;
 int WheelDirection(int delta)=>NaturalWheel?-delta:delta;
 void ReleaseHooks(){
  wheelMode=0;
  var owner=keyDispatcher;
  if(owner!=null&&!owner.HasShutdownStarted){
   owner.BeginInvoke(DispatcherPriority.Send,new Action(()=>{
    glide?.Stop();
    if(mouseHook!=0)UnhookWindowsHookEx(mouseHook);
    if(keyHook!=0)UnhookWindowsHookEx(keyHook);
    mouseHook=keyHook=0;
    owner.BeginInvokeShutdown(DispatcherPriority.Send);
   }));
  }
 }
 void UpdateHooks(){
  if(!test&&keyDispatcher==null)InstallKeyHook();
  wheelMode=(NaturalWheel?1:0)|(pref.Smooth?2:0);
 }
 // Post normal window messages to the hit-tested HWND. Never inject a new
 // system mouse event from the low-level hook or synchronously wait for an app.
 static bool PostWheel(nint target,int msg,int delta,int mods,int xy)=>
    target!=0&&PostMessageW(target,msg,unchecked((delta<<16)|mods),xy);
 void QueueSmooth(nint target,int delta,int mods,int xy,int mode){
  if(mode!=wheelMode||Down(17))return;
  if(glide==null){
   glide=new DispatcherTimer(DispatcherPriority.Input){Interval=TimeSpan.FromMilliseconds(14)};
   glide.Tick+=(_,_)=>{
    if((wheelMode&2)==0||Down(17)||WindowFromPoint(Cursor())!=smoothTarget){remaining=0;glide.Stop();return;}
    int d=Math.Sign(remaining)*Math.Min(Math.Abs(remaining),Math.Max(11,Math.Abs(remaining)/3));
    remaining-=d;if(d!=0)PostWheel(smoothTarget,0x20A,d,smoothKeys,smoothPos);
    if(remaining==0)glide.Stop();
   };
  }
  if(smoothTarget!=target||Math.Sign(delta)!=Math.Sign(remaining))remaining=0;
  smoothTarget=target;smoothKeys=mods;smoothPos=xy;
  remaining=Math.Clamp(remaining+delta,-1440,1440);glide.Start();
 }
 bool RouteWheel(nint target,int msg,int raw,int mods,int xy){
  int mode=wheelMode;
  if(mode==0||target==0||raw==0||(mods&8)!=0)return false;
  int delta=(mode&1)!=0?-raw:raw;
  if(msg==0x20e||(mode&2)==0)return PostWheel(target,msg,delta,mods,xy);
  var owner=keyDispatcher;
  if(owner==null||owner.HasShutdownStarted)return false;
  owner.BeginInvoke(DispatcherPriority.Input,new Action(()=>QueueSmooth(target,delta,mods,xy,mode)));
  return true;
 }
 nint WheelAction(int code,nint msg,nint ptr){
  if(code>=0&&(int)msg is 0x201 or 0x204 or 0x207 or 0x20B){
   LayoutPointerDown(ptr);
   if(spaceStrip!=null)StripPointerDown(ptr);
  }
  if(code>=0&&wheelMode!=0&&((int)msg is 0x20A or 0x20E)&&!Down(17)&&!Down(91)&&!Down(92)){
   int x=Marshal.ReadInt32(ptr),y=Marshal.ReadInt32(ptr,4);
   int mods=(Down(16)?4:0)|(Down(1)?1:0)|(Down(2)?2:0)|(Down(4)?16:0);
   int xy=(x&0xffff)|(y<<16);
   if(RouteWheel(WindowFromPoint(new Drawing.Point(x,y)),(int)msg,Marshal.ReadInt32(ptr,8)>>16,mods,xy))return 1;
  }
  return CallNextHookEx(0,code,msg,ptr);
 }
 record Target(nint H,string Title,string File);
 static List<Target> Targets(){
  var apps=new List<Target>();var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  EnumWindows((h,_)=>{
   if(!IsWindowVisible(h)||(GetWindowLongW(h,-20)&0x8000080)!=0||GetWindow(h,4)!=0)return true;
   if(DwmGetWindowAttribute(h,14,out int cloaked,4)==0&&cloaked!=0)return true;
   GetWindowThreadProcessId(h,out int pid);if(pid==Environment.ProcessId||ClassOf(h) is "Progman" or "WorkerW" or "Shell_TrayWnd")return true;
   var text=new StringBuilder(180);if(GetWindowTextW(h,text,180)==0)return true;
   string path="";try{using var app=Process.GetProcessById(pid);path=app.MainModule?.FileName??"";}catch{}
   if(names.Add(path==""?pid.ToString():path))apps.Add(new(h,text.ToString(),path));
   return true;
  },0);return apps;
 }
 Window sw; List<Target> targets; int selected;StackPanel icons;TextBlock selectedTitle;
 void Switcher(){
  if(sw==null){
   targets=Targets();if(targets.Count==0)return;
   selected=0;var d=Display;int count=Math.Min(9,targets.Count);
   sw=Float(58+count*94);sw.ShowActivated=false;
   icons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
   selectedTitle=T("",14,ink,true);selectedTitle.TextAlignment=TextAlignment.Center;selectedTitle.Margin=new(4,7,4,1);
   sw.Content=Shell(Stack(icons,selectedTitle));Handle(sw);Locate(sw,d);sw.Show();Locate(sw,d,true);
   var tick=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(28)};
   tick.Tick+=(_,_)=>{
    if(sw==null){tick.Stop();return;}
    bool cancel=Down(27);
    if(cancel||!Down(18)){tick.Stop();Commit(!cancel);}
   };tick.Start();
  }
  selected=(selected+(Down(16)?-1:1)+targets.Count)%targets.Count;
  DrawTargets();
 }
 void DrawTargets(){
  icons.Children.Clear();
  int start=Math.Clamp(selected-4,0,Math.Max(0,targets.Count-9));
  for(int i=start;i<Math.Min(start+9,targets.Count);i++){
   var t=targets[i];int idx=i;
   var label=T(Path.GetFileNameWithoutExtension(t.File) is {Length:>0} name?name:t.Title,11.5,i==selected?blue:ink,true);
   label.TextAlignment=TextAlignment.Center;label.Margin=new(0,6,0,0);
   var button=Btn(Stack(IconAt(t.File,50),label),()=>{selected=idx;Commit(true);},i==selected?B("#E6CFE4FF"):GlassEnabled?glassCard:surface,8);
   button.Width=90;icons.Children.Add(button);
  }
  selectedTitle.Text=targets[selected].Title;
 }
 void Commit(bool apply){
  if(sw==null)return;
  sw.Close();sw=null;var h=targets[selected].H;
  if(apply&&IsWindowVisible(h)){if(IsIconic(h))ShowWindowAsync(h,9);SetForegroundWindow(h);}
 }
 Window cursorWin;
 void StartPointer(){
  var clock=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(66)};
  var last=Cursor();int reversals=0,direction=0,inside=-1;long change=0,entered=0,until=0;
  clock.Tick+=(_,_)=>{
   DesktopOutside();TickSpaceStrip();TickLights();
   if(!pref.Shake&&!pref.Corners&&cursorWin==null)return;
   var pt=Cursor();long now=Environment.TickCount64;
   if(pref.Shake){
    int dx=pt.X-last.X;last=pt;
    if(now-change>240){direction=0;reversals=0;}
    if(Math.Abs(dx)>61){
     if(direction!=0&&Math.Sign(dx)!=direction)reversals++;
     direction=Math.Sign(dx);change=now;
     if(reversals>=3){until=now+770;reversals=0;}
    }
   }
   if(until>now){
    if(cursorWin==null){
     cursorWin=Float(62,true);
     var path=new System.Windows.Shapes.Path{Data=Geometry.Parse("M3,3 L3,55 L17,42 L28,65 L37,60 L26,38 L46,38 Z"),Fill=B("#17191C"),Stroke=white,StrokeThickness=3,StrokeLineJoin=PenLineJoin.Round,Height=69};
     cursorWin.Content=path;Handle(cursorWin);
    }
    var dpi=VisualTreeHelper.GetDpi(cursorWin);
    cursorWin.Left=pt.X/dpi.DpiScaleX-3;cursorWin.Top=pt.Y/dpi.DpiScaleY-3;
    if(!cursorWin.IsVisible)cursorWin.Show();
   }else if(cursorWin!=null){cursorWin.Close();cursorWin=null;}
   if(!pref.Corners||Down(1)||Down(2))return;
   var r=Forms.Screen.FromPoint(pt).Bounds;int x=pt.X-r.Left<3?0:r.Right-pt.X<=3?1:-1,y=pt.Y-r.Top<3?0:r.Bottom-pt.Y<=3?1:-1;
   int n=x<0||y<0?-1:y*2+x;
   if(n!=inside){inside=n;entered=now;}
   if(n>=0&&now-entered>=600){
    entered=long.MaxValue;switch(n){case 0:Chord(9);break;case 1:CalendarPanel();break;case 2:Stacks();break;case 3:Chord(68);break;}
   }
  };clock.Start();
 }
}
