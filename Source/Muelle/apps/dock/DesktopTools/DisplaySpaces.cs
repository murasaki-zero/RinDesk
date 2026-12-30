using RectI=System.Drawing.Rectangle;
partial class Tools {
 // One ordinary desktop plus an ordered set of full-screen windows per display.
 // Nothing on the other output is moved, cloaked, restyled or minimized.
 const string DisplayFlag="Muelle.DisplayFrame.1";
 [DllImport("user32",CharSet=CharSet.Unicode,ExactSpelling=true)]static extern bool SetPropW(nint h,string name,nint value);
 [DllImport("user32",CharSet=CharSet.Unicode,ExactSpelling=true)]static extern nint GetPropW(nint h,string name);
 [DllImport("user32",CharSet=CharSet.Unicode,ExactSpelling=true)]static extern nint RemovePropW(nint h,string name);
 static bool Tagged(FrameState f)=>GetPropW(f.H,DisplayFlag)==f.Pid;
 readonly List<FrameState> localFrames=new();
 string LocalFile=>Path.Combine(Home,"display-frames.json");
 static bool Cloaked(nint h)=>DwmGetWindowAttribute(h,14,out int v,4)==0&&v!=0;
 static bool SameOutput(FrameState f,RectI screen){
  if(f.Full!=screen||!OutputCurrent(f)||!Tagged(f)||!f.Valid()||!IsWindowVisible(f.H))return false;
  if(f.Parked)return true;
  if(Cloaked(f.H))return false;
  if(IsIconic(f.H))return Forms.Screen.FromHandle(f.H).Bounds==screen;
  var bounds=BoundsOf(f.H);
  // Stage Manager parks windows outside the work area. Never borrow a live
  // window from a different output, even when the original monitor was removed.
  return bounds.IntersectsWith(screen)?Forms.Screen.FromRectangle(bounds).Bounds==screen:
         !Forms.Screen.AllScreens.Any(s=>bounds.IntersectsWith(s.Bounds));
 }
 // Publish only immutable rectangles to the keyboard hook. Keep a single
 // manager on the UI thread while there are frames, and reconnect if Explorer
 // restarts. Task View normally changes the foreground window. Recheck idle
 // desktops too, e.g. when a pinned application keeps focus across a switch.
 SpaceApi routeApi;
 Guid routeDesk;
 nint routeOwner;
 long routeCheckAt,repairCheckAt;
 static bool RoutesOnDesktop(Guid home,Guid active)=>active!=Guid.Empty&&home==active;
 void PublishSpaceRoutes(Guid active){
  routeDesk=active;
  PublishParkedWindows(active);
  spaceOutputs=localFrames.Where(f=>RoutesOnDesktop(f.HomeDesk,active)&&OutputCurrent(f)).Select(f=>f.Full).Distinct().ToArray();
 }
 void RefreshSpaceRoutes(bool framesChanged=false){
  if(localFrames.Count==0){
   PublishParkedWindows(Guid.Empty);
   routeApi=null;routeDesk=Guid.Empty;spaceOutputs=Array.Empty<RectI>();return;
  }
  long now=Environment.TickCount64;
  var owner=GetForegroundWindow();
  if(!framesChanged&&owner==routeOwner&&now<routeCheckAt)return;
  routeOwner=owner;routeCheckAt=now+2800;
  Guid active;
  try{
   active=(routeApi??=new SpaceApi()).Current;
   if(!framesChanged&&!spaceBusy&&(active!=routeDesk||now>=repairCheckAt)){
    repairCheckAt=now+4500;
    if(RepairSpaceHomes(routeApi,active)){
     TrimPreviews();
     PublishSpaceRoutes(active);
     PersistLocal();
     return;
    }
   }
  }
  catch{routeApi=null;active=Guid.Empty;}
  if(framesChanged||active!=routeDesk)PublishSpaceRoutes(active);
 }
 void SaveLocal(){
  if(!test)WatchAppActivation(localFrames.Count!=0);
  TrimPreviews();
  RefreshSpaceRoutes(true);
  PersistLocal();
 }
 void PersistLocal(){
  if(test)return;
  if(localFrames.Count==0){File.Delete(LocalFile);return;}
  File.WriteAllText(LocalFile+".new",JsonSerializer.Serialize(localFrames,SpaceOptions));
  File.Move(LocalFile+".new",LocalFile,true);
 }
 void PruneLocal(){
  var dead=localFrames.Where(f=>!Tagged(f)||!f.Valid()).ToArray();
  foreach(var f in dead){localFrames.Remove(f);ReleaseStorage(f);}
  if(dead.Length>0)SaveLocal();
 }
 // Chrome may leave its own fullscreen via F11 or its in-page exit
 // control. Hand back the group without toggling the browser a second time.
 void DetectBrowserExit(){
  foreach(var f in localFrames.ToArray()){
   if(!f.BrowserFull||f.Parked||!OutputCurrent(f)||!Tagged(f)||!IsWindowVisible(f.H)||Cloaked(f.H)||IsIconic(f.H))continue;
   if((GetWindowLongW(f.H,-16)&0xc00000)!=0xc00000||!f.Valid())continue;
   if(SameFrame(BoundsOf(f.H),f.Full)&&!IsZoomed(f.H))continue;
   RemovePropW(f.H,DisplayFlag);
   localFrames.Remove(f);SaveLocal();ReleaseStorage(f);
  }
 }
 void StartDisplays(){
  try{
   if(File.Exists(LocalFile)){
    var saved=JsonSerializer.Deserialize<FrameState[]>(File.ReadAllText(LocalFile),SpaceOptions);
    if(saved!=null)foreach(var f in saved)
     if(f!=null&&Tagged(f)&&f.Valid()&&f.Place.size==Marshal.SizeOf<Placement>()&&f.Decorated&&localFrames.All(t=>t.H!=f.H))localFrames.Add(f);
    try{
     var api=new SpaceApi();
     foreach(var f in localFrames)try{ReconcileFrame(f,api);}catch(COMException){}
     RepairSpaceHomes(api,api.Current);
    }catch{}
    SaveLocal();
   }
  }catch{Note("上次的全屏记录读取失败");}
  var maintenance=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(720)};
  int pass=0;
  maintenance.Tick+=async(_,_)=>{
   if(spaceBusy||localFrames.Count==0)return;
   try{
    if(appForegroundHook==0)WatchAppActivation(true);
    await CheckDisplayTopology();
    if(spaceBusy)return;
    RefreshSpaceRoutes();
    DetectBrowserExit();if(++pass%6==0)PruneLocal();
   }catch{}
  };
  maintenance.Start();
 }
 async Task<bool> ReturnLocal(FrameState f){
  if(Tagged(f)&&f.Valid()){
   if(!IsWindowVisible(f.H)||!IsWindowEnabled(f.H)||IsHungAppWindow(f.H)||!await RecallForRestore(f))return false;
   if(!Tagged(f)||!f.Valid())return false;
   if(IsIconic(f.H)){
    ShowWindowAsync(f.H,4);
    if(!await Until(()=>!IsIconic(f.H)))return false;
   }
   if(f.BrowserFull){
    if(!await BrowserMode(f,false))return false;
    if((f.Place.show==3?!IsZoomed(f.H):!SameFrame(BoundsOf(f.H),f.Original))&&!f.Unfill())return false;
   }else if(!f.Unfill())return false;
   if(f.Place.show==3&&!await Until(()=>IsZoomed(f.H),700))return false;
   if(Tagged(f))RemovePropW(f.H,DisplayFlag);
  }
  localFrames.Remove(f);SaveLocal();ReleaseStorage(f);return true;
 }
 static bool Fits(FrameState f)=>!f.Parked&&f.Valid()&&!Cloaked(f.H)&&IsWindowVisible(f.H)&&!IsIconic(f.H)&&SameFrame(BoundsOf(f.H),f.Full);
 static bool CanResize(int style)=>(style&0x50000)!=0;
 static bool RecalledWindowedBrowser(bool wasParked,bool browser,int style)=>
  wasParked&&browser&&(style&0xc00000)==0xc00000;
 bool ReleasedBrowser(FrameState f)=>f.BrowserFull&&!f.Decorated&&!localFrames.Contains(f)&&
  !Tagged(f)&&f.Valid()&&IsWindowVisible(f.H)&&!Cloaked(f.H)&&!IsIconic(f.H);
 bool KeepWindowedBrowser(FrameState f,nint focus){
  // Native F11 ended while this browser was parked. Let it return as an
  // ordinary window, without sending a second toggle or taking another screen.
  if(!ReadyForSpace(f)||!IsBrowser(f)||Cloaked(f.H)||f.Parked||ActiveDesk()!=f.HomeDesk)return false;
  var bounds=BoundsOf(f.H);
  var screens=CurrentOutputs();
  if(screens.Length==0)return false;
  if(!screens.Any(s=>ReachableCaption(bounds,s.Work)||IsZoomed(f.H)&&bounds.Contains(s.Work))){
   if(!PrepareRestore(f)||!Tagged(f))return false;
   var r=f.Original;
   if(!SetWindowPos(f.H,0,r.Left,r.Top,r.Width,r.Height,0x14))return false;
   bounds=BoundsOf(f.H);
   if(!screens.Any(s=>ReachableCaption(bounds,s.Work)))return false;
  }
  if(!ReadyForSpace(f)||Cloaked(f.H)||!RecalledWindowedBrowser(true,f.BrowserFull,GetWindowLongW(f.H,-16)))return false;
  if(Forms.Screen.FromHandle(f.H).Bounds==f.Full){
   if(!SetWindowPos(f.H,0,0,0,0,0,0x13))return false;
   if(MayFocus(focus,f))SetForegroundWindow(f.H);
  }
  if(!Tagged(f)||RemovePropW(f.H,DisplayFlag)==0)return false;
  f.Decorated=false;f.RefitAfterRecall=false;
  localFrames.Remove(f);SaveLocal();ReleaseStorage(f);
  return true;
 }
 async Task<bool> BringLocal(FrameState f,nint focus){
  if(!ReadyForSpace(f)||!SameOutput(f,f.Full))return false;
  var h=f.H;bool wasParked=f.Parked;
  if(!await RecallFrame(f))return false;
  if(IsIconic(h)){
   ShowWindowAsync(h,4);
   if(!await Until(()=>!IsIconic(h)))return false;
   await Task.Delay(90);
  }
  if(RecalledWindowedBrowser(wasParked,f.BrowserFull,GetWindowLongW(h,-16))){
   // Chromium may briefly restore the caption during a monitor transition.
   await Task.Delay(110);
   if(RecalledWindowedBrowser(wasParked,f.BrowserFull,GetWindowLongW(h,-16)))return KeepWindowedBrowser(f,focus);
  }
  if(!ReadyForSpace(f)||!RetargetRecalledFrame(f)||!SameOutput(f,f.Full))return false;
  if(!BoundsOf(h).IntersectsWith(f.Full)){
   if(!MayFocus(focus,f)||!SetForegroundWindow(h)||!await Until(()=>BoundsOf(h).IntersectsWith(f.Full)))return false;
   await Task.Delay(190);
  }
  if(!SameOutput(f,f.Full))return false;
  if(f.BrowserFull){
   if(MayFocus(focus,f))SetForegroundWindow(h);
   if(!await BrowserMode(f,true))return false;
  }else if(!Fits(f))f.Fill();
  if(!ReadyForSpace(f)||!SameDesktop(f,ActiveDesk())||!SetWindowPos(h,0,0,0,0,0,0x13))return false;
  if(MayFocus(focus,f))SetForegroundWindow(h);
  await Task.Delay(40);
  return Fits(f);
 }
 async Task<bool> EnterLocal(nint h,int testPid=0){
  if(!AppWindow(h,testPid)||Cloaked(h)){Note("请选择普通应用窗口");return false;}
  var f=FrameState.Read(h);
  if(!CanResize(f.OriginalStyle)||(!IsZoomed(h)&&SameFrame(f.Original,f.Full))){
   Note("窗口已全屏或不支持调整大小");return false;
  }
  if(!f.Valid()||!f.Original.IntersectsWith(f.Full))return false;
  try{
   var api=new SpaceApi();
   f.HomeDesk=api.Current;
   if(ReservedDesk(f.HomeDesk)){Note("当前是全屏暂存桌面，请先返回普通桌面");return false;}
   if(f.HomeDesk==Guid.Empty||f.HomeDesk!=api.Locate(f.H)||!api.CanMove(f.H)){Note("此窗口固定在所有桌面，无法独立切换");return false;}
  }catch{Note("当前窗口无法连接虚拟桌面");return false;}
  if(!SetPropW(h,DisplayFlag,f.Pid)){Note("当前应用不允许修改窗口，请检查权限");return false;}
  // F11 hides the entire browser UI, including vertical tabs. Record the
  // selected mode on entry so an existing F11 session still exits correctly.
  f.Decorated=true;f.BrowserFull=!pref.KeepBrowserTabs&&IsBrowser(f);localFrames.Add(f);
  try{
   SaveLocal(); // journal the original placement before removing the caption
   var frames=localFrames.Where(t=>SameDesktop(t,f.HomeDesk)&&SameOutput(t,f.Full)).ToArray();
   if(!await SelectLocal(frames,f,f.HomeDesk,GetForegroundWindow()))
    throw new InvalidOperationException(test?$"failed to bring {BoundsOf(h)} target={f.Full} iconic={IsIconic(h)} visible={IsWindowVisible(h)}":"");
  }catch{
   var ok=await ReturnLocal(f);
   if(test)throw;
   Note(ok&&!undoIncomplete?"这个窗口不支持独立全屏":"请到桌面设置中点「恢复窗口」");return false;
  }
  return true;
 }
 void ToggleSpace()=>ToggleWindow(GetForegroundWindow());
 async void ToggleWindow(nint h){
  if(spaceBusy||selection!=null||!UsableDesktop()||h==0)return;
  var f=localFrames.FirstOrDefault(t=>t.H==h&&Tagged(t)&&t.Valid());
  if(f==null&&(!pref.PerDisplay||spaces.Any(t=>t.Frame.H==h&&t.Frame.Valid()))){
   if(GetForegroundWindow()!=h&&!SetForegroundWindow(h)){Note("请先激活窗口");return;}
   ToggleNativeSpace();return;
  }
  spaceBusy=true;
  try{
   PruneLocal();
   if(!test&&GetForegroundWindow()!=h&&!SetForegroundWindow(h)){Note("请先激活窗口");return;}
   var output=Forms.Screen.FromHandle(h).Bounds;
   using var transition=DesktopSlide.Begin(output,f==null?1:-1,!test&&selection==null&&(f==null||!f.Parked&&f.Full==output));
   if(f==null)RememberSpace(output,ActiveDesk(),null,transition);
   bool ok=f==null?await EnterLocal(h):await ReturnLocal(f);
   if(!ok){if(f!=null)Note("暂时无法退出全屏，请稍后再试");return;}
   if(transition?.IsValid==true)await transition.Play(false,true);
  }catch{Note("操作未完成，可在桌面设置中恢复窗口");}
  finally{spaceBusy=false;}
 }

 int CurrentLocal(FrameState[] frames,RectI screen){
  int active=0;
  EnumWindows((h,arg)=>{
   if(!IsWindowVisible(h)||IsIconic(h)||(!test&&(GetWindowLongW(h,-20)&0x08000088)!=0)||GetWindow(h,4)!=0)return true;
   var r=BoundsOf(h);
   if(r.Width<150||r.Height<90||!r.IntersectsWith(screen)||Cloaked(h))return true;
   int i=Array.FindIndex(frames,f=>f.H==h);
   if(i>=0){active=i+1;return false;}
   if(!test&&Forms.Screen.FromHandle(h).Bounds==screen&&AppWindow(h))return false;
   return true;
  },0);
  return active;
 }
 async Task<bool> CycleLocal(RectI screen,int step,FrameState directTarget=null,bool direct=false){
  PruneLocal();
  var currentDesk=ActiveDesk();
  if(currentDesk!=routeDesk)PublishSpaceRoutes(currentDesk);
  if(currentDesk==Guid.Empty||!Forms.Screen.AllScreens.Any(s=>s.Bounds==screen))return false;
  foreach(var frame in localFrames.Where(t=>t.Full==screen&&t.Parked&&!Cloaked(t.H)))
   try{ReconcileFrame(frame,new SpaceApi());}catch{}
  var frames=localFrames.Where(f=>SameDesktop(f,currentDesk)&&SameOutput(f,screen)).ToArray();
  if(frames.Length==0){Note("此屏暂无全屏窗口，点绿色按钮即可添加");return false;}
  var current=CurrentLocal(frames,screen);
  var order=SpaceOrder(frames);
  int position=Array.IndexOf(order,current);
  var next=order[(position+step+order.Length)%order.Length];
  if(direct){
   next=directTarget==null?0:Array.IndexOf(frames,directTarget)+1;
   if(directTarget!=null&&next==0)return false;
   if(next==current)return true;
   step=Math.Sign(Array.IndexOf(order,next)-position);
  }
  var fg=GetForegroundWindow();
  nint focus=!test&&fg!=0&&Forms.Screen.FromHandle(fg).Bounds==screen?fg:0;
  var target=next>0?frames[next-1]:null;
  var previous=current>0?frames[current-1]:null;
  var desktopFocus=target==null&&previous!=null&&focus==previous.H?FindDesktopFocus(screen):0;
  var lastInput=InputStamp();
  bool animate=!test||browserProbe||slideTiming;
  // A cloaked window cannot reliably supply a live DWM thumbnail. Cover
  // this output only and capture its destination after the handoff instead.
  bool hidden=target!=null&&(target.Parked||Cloaked(target.H)||IsIconic(target.H));
  using var panorama=DesktopSlide.Begin(screen,step,animate&&(current==0||next==0||hidden));
  RememberSpace(screen,currentDesk,previous,panorama);
  using var slide=new DisplaySlide(screen,step,previous,target,animate&&panorama==null&&!hidden);
  if(next>0&&panorama==null&&!hidden)await slide.Play();
  if(!await SelectLocal(frames,target,currentDesk,focus)){
   Note(undoIncomplete?"部分窗口未恢复，请在桌面设置中点「恢复窗口」":"暂时无法切换，请检查窗口或弹窗");return false;
  }
  if(desktopFocus!=0)FollowDesktop(desktopFocus,focus,screen,currentDesk,lastInput);
  if(panorama!=null)await panorama.Play(browserProbe,arrows.Count>0);
  else if(next==0)await slide.Play();
  if(slideTiming&&panorama!=null)slideProbes.Add(panorama.Stats);
  if(browserProbe&&panorama!=null){
   slideCount+=panorama.Frames;
   slideProbes.Add(panorama.Stats);
   if(panorama.Paired>0&&panorama.Different>0&&panorama.Textured)pairedSlides++;
  }else if(browserProbe){
   slideCount+=slide.Frames;
   slideProbes.Add($"slide {step} solid samples={slide.SolidProbes} blank samples={slide.BlankProbes} other={slide.OtherProbes} skipped={slide.SkippedProbes} tint={slide.Tint:X}");
  }
  return true;
 }
 readonly Queue<(RectI Screen,int Step,long Time)> arrows=new();
 bool cycling,slideTiming;
 async void CycleAt(Drawing.Point pt,int step){
  if(!pref.PerDisplay||selection!=null||arrows.Count>=4)return;
  var output=Forms.Screen.FromPoint(pt).Bounds;
  if(!output.Contains(pt))return;
  arrows.Enqueue((output,step,Environment.TickCount64));
  if(cycling)return;
  cycling=true;
  try{
   while(arrows.Count>0){
    var request=arrows.Dequeue();
    // A rapid second press can arrive while Windows is still restoring the
    // first window. Keep it tied to the output under the pointer at keydown.
    if(spaceBusy&&!await Until(()=>!spaceBusy,1500))break;
    if(!test&&!UsableDesktop()&&!await Until(UsableDesktop,360))break;
    if(!pref.PerDisplay||selection!=null||spaceBusy)break;
    if(Environment.TickCount64-request.Time>1800)continue;
    spaceBusy=true;
    try{await CycleLocal(request.Screen,request.Step);}
    finally{spaceBusy=false;}
   }
  }catch{Note("切换未完成，请检查窗口是否响应");}
  finally{arrows.Clear();cycling=false;}
 }
}

