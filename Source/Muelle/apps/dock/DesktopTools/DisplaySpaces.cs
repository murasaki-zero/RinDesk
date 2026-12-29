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
  if(f.Full!=screen||!Tagged(f)||!f.Valid()||!IsWindowVisible(f.H))return false;
  if(f.Parked)return true;
  if(Cloaked(f.H))return false;
  if(IsIconic(f.H))return Forms.Screen.FromHandle(f.H).Bounds==screen;
  var bounds=BoundsOf(f.H);
  // Stage Manager parks windows outside the work area. Never borrow a live
  // window from a different output, even when the original monitor was removed.
  return bounds.IntersectsWith(screen)?Forms.Screen.FromRectangle(bounds).Bounds==screen:
         !Forms.Screen.AllScreens.Any(s=>bounds.IntersectsWith(s.Bounds));
 }
 void SaveLocal(){
  spaceOutputs=localFrames.Select(f=>f.Full).Distinct().ToArray();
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
   if(!f.BrowserFull||f.Parked||!Tagged(f)||!IsWindowVisible(f.H)||Cloaked(f.H)||IsIconic(f.H))continue;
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
    foreach(var f in localFrames)try{ReconcileFrame(f,new SpaceApi());}catch{}
    SaveLocal();
   }
  }catch{Note("上次的全屏记录读取失败");}
  var maintenance=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(720)};
  int pass=0;
  maintenance.Tick+=(_,_)=>{
   if(spaceBusy||localFrames.Count==0)return;
   try{DetectBrowserExit();if(++pass%6==0)PruneLocal();}catch{}
  };
  maintenance.Start();
 }
 async Task<bool> ReturnLocal(FrameState f){
  if(Tagged(f)&&f.Valid()){
   if(!IsWindowVisible(f.H)||IsHungAppWindow(f.H)||!await RecallFrame(f))return false;
   if(IsIconic(f.H)){
    ShowWindowAsync(f.H,4);
    if(!await Until(()=>!IsIconic(f.H)))return false;
   }
   if(f.BrowserFull){
    if(!await BrowserMode(f,false))return false;
    if(f.Place.show!=3&&!SameFrame(BoundsOf(f.H),f.Original)&&!f.Unfill())return false;
   }else if(!f.Unfill())return false;
   if(f.Place.show==3&&!await Until(()=>IsZoomed(f.H),700))return false;
   if(Tagged(f))RemovePropW(f.H,DisplayFlag);
  }
  localFrames.Remove(f);SaveLocal();ReleaseStorage(f);return true;
 }
 static bool Fits(FrameState f)=>!f.Parked&&f.Valid()&&!Cloaked(f.H)&&IsWindowVisible(f.H)&&!IsIconic(f.H)&&SameFrame(BoundsOf(f.H),f.Full);
 static bool CanResize(int style)=>(style&0x50000)!=0;
 async Task<bool> BringLocal(FrameState f,bool focus){
  if(!SameOutput(f,f.Full)||IsHungAppWindow(f.H)||!IsWindowEnabled(f.H))return false;
  var h=f.H;
  if(!await RecallFrame(f))return false;
  if(IsIconic(h)){
   ShowWindowAsync(h,4);
   if(!await Until(()=>!IsIconic(h)))return false;
   await Task.Delay(90);
  }
  if(!SameOutput(f,f.Full))return false;
  if(!BoundsOf(h).IntersectsWith(f.Full)){
   if(test||!focus||!SetForegroundWindow(h)||!await Until(()=>BoundsOf(h).IntersectsWith(f.Full)))return false;
   await Task.Delay(190);
  }
  if(!SameOutput(f,f.Full))return false;
  if(f.BrowserFull){
   if(!test&&focus)SetForegroundWindow(h);
   if(!await BrowserMode(f,true))return false;
  }else if(!Fits(f))f.Fill();
  if(!SetWindowPos(h,0,0,0,0,0,0x13))return false; // non-topmost, no activation
  if(!test&&focus)SetForegroundWindow(h);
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
   if(api.Current!=api.Locate(f.H)||!api.CanMove(f.H)){Note("此窗口固定在所有桌面，无法独立切换");return false;}
  }catch{Note("当前窗口无法连接虚拟桌面");return false;}
  if(!SetPropW(h,DisplayFlag,f.Pid)){Note("当前应用不允许修改窗口，请检查权限");return false;}
  f.Decorated=true;f.BrowserFull=IsBrowser(f);f.HomeDesk=ActiveDesk();localFrames.Add(f);
  try{
   SaveLocal(); // journal the original placement before removing the caption
   if(!await BringLocal(f,true))throw new InvalidOperationException(test?$"failed to bring {BoundsOf(h)} target={f.Full} iconic={IsIconic(h)} visible={IsWindowVisible(h)}":"");
  }catch{
   if(test)throw;
   var ok=await ReturnLocal(f);
   Note(ok?"这个窗口不支持独立全屏":"请到桌面设置中点「恢复窗口」");return false;
  }
  foreach(var other in localFrames.Where(g=>g!=f&&SameOutput(g,f.Full)).ToArray())
   if(!other.Parked&&!IsIconic(other.H)&&SameDesktop(other,f.HomeDesk)&&!await ParkFrame(other)){
    await ReturnLocal(f);Note("原全屏窗口暂时无法切出");return false;
   }
  Note("当前屏全屏    ·    Ctrl + ← / →  切换");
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
   if(f!=null){if(!test&&GetForegroundWindow()!=h)SetForegroundWindow(h);if(!await ReturnLocal(f))Note("暂时无法退出全屏，请稍后再试");}
   else await EnterLocal(h);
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
   if(!test&&(GetWindowLongW(h,-16)&0xc00000)==0xc00000&&Forms.Screen.FromHandle(h).Bounds==screen&&AppWindow(h))return false;
   return true;
  },0);
  return active;
 }
 async Task<bool> CycleLocal(RectI screen,int step){
  PruneLocal();
  var currentDesk=ActiveDesk();
  foreach(var frame in localFrames.Where(t=>t.Full==screen&&t.Parked&&!Cloaked(t.H)))
   try{ReconcileFrame(frame,new SpaceApi());}catch{}
  var frames=localFrames.Where(f=>SameDesktop(f,currentDesk)&&SameOutput(f,screen)).ToArray();
  if(frames.Length==0){Note("此屏暂无全屏窗口，点绿色按钮即可添加");return false;}
  var current=CurrentLocal(frames,screen);
  var next=(current+step+frames.Length+1)%(frames.Length+1);
  var fg=GetForegroundWindow();
  bool focus=!test&&fg!=0&&Forms.Screen.FromHandle(fg).Bounds==screen;
  bool animate=!test||browserProbe||slideTiming;
  using var panorama=DesktopSlide.Begin(screen,step,animate&&(current==0||next==0));
  using var slide=new DisplaySlide(screen,step,current>0?frames[current-1]:null,next>0?frames[next-1]:null,animate&&panorama==null);
  if(next>0){
   await slide.Play();
   var f=frames[next-1];bool wasParked=f.Parked;
   try{
    if(!await BringLocal(f,focus))throw new InvalidOperationException();
   }catch{
    if(wasParked&&!f.Parked)await ParkFrame(f);
    Note("暂时无法切到这个全屏窗口");return false;
   }
  }
  for(int i=0;i<frames.Length;i++){
   if(i+1==next)continue;
   if(!await ParkFrame(frames[i])){
    Note("窗口正忙，请先处理弹窗");return false;
   }
  }
  if(panorama!=null)await panorama.Play(browserProbe);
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
 readonly Queue<(RectI Screen,int Step)> arrows=new();
 bool cycling,slideTiming;
 async void CycleAt(Drawing.Point pt,int step){
  if(!pref.PerDisplay||selection!=null||arrows.Count>=4)return;
  arrows.Enqueue((Forms.Screen.FromPoint(pt).Bounds,step));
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
    spaceBusy=true;
    try{await CycleLocal(request.Screen,request.Step);}
    finally{spaceBusy=false;}
   }
  }catch{Note("切换未完成，请检查窗口是否响应");}
  finally{arrows.Clear();cycling=false;}
 }
}

