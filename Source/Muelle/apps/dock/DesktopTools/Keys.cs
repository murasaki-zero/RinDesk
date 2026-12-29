partial class Tools {
 // Intercept only defined combinations. No keyboard history and no toggled OS key state.
 [StructLayout(LayoutKind.Sequential)]struct Stroke{
  public ushort vk,scan;public uint flags,time;public nuint extra;
 }
 [StructLayout(LayoutKind.Explicit,Size=40)]struct InputEvent{
  [FieldOffset(0)]public uint type;
  [FieldOffset(8)]public Stroke key;
 }
 [DllImport("user32",SetLastError=true)]static extern uint SendInput(uint n,[In] InputEvent[] keys,int size);
 const int LC=0xA2,LA=0xA4,RA=0xA5,WIN=91;
 static InputEvent Event(int vk,bool up=false)=>new(){type=1,key=new(){vk=(ushort)vk,flags=(up?2u:0u)|(vk==RA||vk==WIN||vk>=33&&vk<=46?1u:0u)}};
 enum Operation{Pass,Control,Plain,Alt,Desktop,Minimize}
 record struct Binding(Operation Op,int Key=0);
 static Binding MapKey(int k,bool left,bool right,bool ctrl,bool shift,bool win){
  if(win||left&&right)return default;
  if(!left&&!right){
   if(ctrl&&!shift&&k is 37 or 39)return new(Operation.Desktop,k);
   return default;
  }
  if(right){
   if(k is 37 or 39 or 8 or 46)return new(Operation.Control,k);
   return default;
  }
  if(ctrl)return default;
  if(shift&&k is 52 or 53 or 68 or 86 or 77)return default;
  if(k is 9 or 192 or 164 or 165)return default;
  return k switch {
   32 when !shift=>new(Operation.Alt,70),
   81 when !shift=>new(Operation.Alt,115),
   77 or 72 when !shift=>new(Operation.Minimize),
   37=>new(Operation.Plain,36),39=>new(Operation.Plain,35),
   38=>new(Operation.Control,36),40=>new(Operation.Control,35),
   219=>new(Operation.Alt,37),221=>new(Operation.Alt,39),
   90 when shift=>new(Operation.Control,89),
   8=>new(Operation.Control,8),
   >=65 and <=90 or >=48 and <=57 or 187 or 189 or 191 or 188 or 190 or 13=>new(Operation.Control,k),
   _=>default
  };
 }
 static InputEvent[] ChordSequence(Binding b,bool opt,bool ctrl,bool shift){
  int alt=opt?RA:LA;
  if(b.Op==Operation.Desktop)return new[]{Event(WIN),Event(b.Key),Event(b.Key,true),Event(WIN,true)};
  if(b.Op==Operation.Alt)return new[]{Event(b.Key),Event(b.Key,true)};
  // Restore held modifiers in the same SendInput batch, including after a repeat.
  var batch=new List<InputEvent>(10);
  bool redo=b.Key==89&&shift;
  if(!ctrl)batch.Add(Event(LC));
  batch.Add(Event(alt,true));
  if(b.Op==Operation.Plain&&!ctrl)batch.Add(Event(LC,true));
  int shiftKey=Down(161)?161:160;
  if(redo)batch.Add(Event(shiftKey,true));
  batch.Add(Event(b.Key));batch.Add(Event(b.Key,true));
  if(redo)batch.Add(Event(shiftKey));
  if(b.Op==Operation.Plain&&!ctrl)batch.Add(Event(LC));
  batch.Add(Event(alt));if(!ctrl)batch.Add(Event(LC,true));
  return batch.ToArray();
 }
 readonly bool[] consumed=new bool[256];
 // The hook runs on its own thread. Publish immutable monitor rectangles on
 // add/exit so the hook never enumerates apps, calls COM or waits for the UI.
 volatile Drawing.Rectangle[] spaceOutputs=Array.Empty<Drawing.Rectangle>();
 static bool LocalKey(bool perDisplay,bool mac,bool ctrl,bool win,bool shift,bool alt,bool onOutput=false)
  =>perDisplay&&ctrl&&!shift&&!alt&&(mac||win||onOutput);
 bool RouteSpaceArrow(int k,bool ctrl,bool win,bool shift,bool alt,Drawing.Point point){
  if(k is not (37 or 39)||!ctrl||shift||alt||!pref.PerDisplay)return false;
  bool here=false;
  foreach(var rect in spaceOutputs)if(rect.Contains(point)){here=true;break;}
  if(!LocalKey(pref.PerDisplay,pref.MacKeys,ctrl,win,shift,alt,here))return false;
  if(!consumed[k]){
   consumed[k]=true;
   Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(()=>CycleAt(point,k==37?-1:1)));
  }
  return true;
 }
 // The system already owns this chord on some PCs. Handle only the
 // unshifted Ctrl+Alt+Left press in the existing low-level hook.
 static bool CenterKey(int key,bool ctrl,bool alt,bool shift,bool win)=>key==37&&ctrl&&alt&&!shift&&!win;
 bool RouteCenterKey(int key,bool ctrl,bool alt,bool shift,bool win){
  if(!CenterKey(key,ctrl,alt,shift,win))return false;
  if(!consumed[key]){
   consumed[key]=true;
   Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(CalendarPanel));
  }
  return true;
 }
 nint KeyAction(int code,nint message,nint ptr){
  if(code<0||(Marshal.ReadInt32(ptr,8)&0x10)!=0)return CallNextHookEx(0,code,message,ptr);
  int k=Marshal.ReadInt32(ptr);
  if(k<0||k>=256)return CallNextHookEx(0,code,message,ptr);
  bool up=(int)message is 0x101 or 0x105;
  if(up){
   if(consumed[k]){consumed[k]=false;return 1;}
   return CallNextHookEx(0,code,message,ptr);
  }
  if((spaceStrip!=null||k==38)&&RouteStripInput(k))return 1;
  if(k==27&&RouteLayoutEscape())return 1;
  if(k==37&&RouteCenterKey(k,Down(17),Down(18),Down(16),Down(91)||Down(92)))return 1;
  if(k is 37 or 39&&consumed[k])return 1;
  if(k==9&&pref.AltTab&&Down(18)&&!Down(17)&&!Down(91)&&!Down(92)){
    Dispatcher.BeginInvoke(()=>Switcher());consumed[k]=true;return 1;
  }
  if(k is 37 or 39&&RouteSpaceArrow(k,Down(17),Down(91)||Down(92),Down(16),Down(18),Cursor()))return 1;
  if(!pref.MacKeys||k>=160&&k<=165||k==91||k==92)return CallNextHookEx(0,code,message,ptr);
  bool l=Down(LA),r=Down(RA),ctrl=Down(17),shift=Down(16);
  Binding b=MapKey(k,l,r,ctrl,shift,Down(91)||Down(92));
  if(b.Op==Operation.Pass)return CallNextHookEx(0,code,message,ptr);
  if(b.Op==Operation.Minimize){
   var h=GetForegroundWindow();
   if(!consumed[k]&&h!=0&&ClassOf(h) is not ("WorkerW" or "Progman" or "Shell_TrayWnd"))ShowWindowAsync(h,6);
   consumed[k]=true;return 1;
  }
  if(consumed[k]&&(k==81||b.Op==Operation.Desktop))return 1;
  var seq=ChordSequence(b,r,ctrl,shift&&k==90);
  if(SendInput((uint)seq.Length,seq,40)==0)return CallNextHookEx(0,code,message,ptr);
  consumed[k]=true;return 1;
 }
 Dispatcher keyDispatcher;
 void InstallKeyHook(){
  var ready=new ManualResetEventSlim(false);
  keyCb=test?(c,w,l)=>CallNextHookEx(0,c,w,l):KeyAction;
  mouseCb=test?(c,w,l)=>CallNextHookEx(0,c,w,l):WheelAction;
  var thread=new Thread(()=>{
   keyDispatcher=Dispatcher.CurrentDispatcher;
   keyHook=SetWindowsHookExW(13,keyCb,GetModuleHandleW(0),0);
   if(keyHook!=0)mouseHook=SetWindowsHookExW(14,mouseCb,GetModuleHandleW(0),0);
   ready.Set();if(keyHook!=0)Dispatcher.Run();
  }){IsBackground=true,Name="Muelle keys"};
  thread.SetApartmentState(ApartmentState.STA);thread.Start();ready.Wait();ready.Dispose();
  if(mouseHook==0&&!test)Note("滚轮增强未启用，保留系统滚动");
  if(keyHook==0){pref.PerDisplay=false;pref.AltTab=false;pref.MacKeys=false;Note("键位切换不可用，保留 Windows 键位");}
 }
 long layoutEpoch;
 void WriteMode(){
  if(test)return;
  try{File.WriteAllText(Path.Combine(Home,"session.txt"),$"{DateTime.Now:s} • keys {string.Join(',',keys)} • perDisplay={pref.PerDisplay} lights={pref.Lights} hook={keyHook!=0} center={keyHook!=0} mac={pref.MacKeys} natural={NaturalWheel} wheel={mouseHook!=0} banners={pref.TopBanners} shell={toastHost!=0}");}catch{}
 }
 void SwitchLayout(){
  pref.MacKeys=!pref.MacKeys;UpdateHooks();
  if(!test){
   long epoch=++layoutEpoch;
   Later(120,()=>{if(epoch==layoutEpoch){Save();WriteMode();}});
  }
  if(current=="桌面设置")Settings();
  Note((pref.MacKeys?"Mac 键位    ⌘ 左 Alt  ⌥ 右 Alt":"Windows 键位")+"   ·   "+(NaturalWheel?(mouseHook==0?"滚轮未连接":"自然滚动"):"标准滚动"));
 }
}
