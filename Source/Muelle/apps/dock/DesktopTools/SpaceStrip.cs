using RectI=System.Drawing.Rectangle;
partial class Tools {
 sealed record SpaceTile(nint H,string Name,string File,bool Desktop,BitmapSource Preview=null);
 // Slot zero identifies the desktop, irrespective of its visual position.
 static int[] SpaceOrder(FrameState[] frames){
  var order=Enumerable.Range(1,frames.Length).OrderBy(i=>!frames[i-1].BeforeDesktop).ToList();
  order.Insert(frames.Count(f=>f.BeforeDesktop),0);
  return order.ToArray();
 }
 sealed class StripSession {
  public RectI Screen,Hit;
  public Guid Home;
  public nint Foreground;
  public FrameState[] Frames;
  public SpaceTile[] Tiles;
  public int Current,Selected;
  public double Available;
  public Border Slot;
  public HwndSource Host;
 }
 volatile StripSession spaceStrip;
 SpaceTile[] StripTiles(FrameState[] frames){
  // Keep document, chat and tab titles out of the switcher and the journal.
  var tiles=new List<SpaceTile>{new(0,"桌面","",true)};
  foreach(var f in frames){
   string file="",name="应用";
   try{
    using var p=Process.GetProcessById(f.Pid);
    name=p.ProcessName;file=p.MainModule?.FileName??"";
   }catch{}
   name=name.ToLowerInvariant() switch{
    "chrome"=>"Chrome","msedge"=>"Microsoft Edge","explorer"=>"文件资源管理器",
    "winword"=>"Word","excel"=>"Excel","powerpnt"=>"PowerPoint","code"=>"Visual Studio Code",
    "firefox"=>"Firefox","notepad"=>"记事本",_=>name
   };
   tiles.Add(new(f.H,name,file,false));
  }
  foreach(var group in tiles.Skip(1).Select((item,i)=>(item.Name,Index:i+1)).GroupBy(t=>t.Name).Where(g=>g.Count()>1)){
   int number=0;
   foreach(var item in group)tiles[item.Index]=tiles[item.Index] with{Name=$"{item.Name}  {++number}"};
  }
  return SpaceOrder(frames).Select(i=>tiles[i] with{Preview=PreviewFor(frames[0],i==0?null:frames[i-1])}).ToArray();
 }
 static bool StripShortcut(int key,bool ctrl,bool shift,bool win,bool alt,bool mac,bool independent,bool enabled,bool here)
  =>key==38&&ctrl&&!shift&&!alt&&!win&&mac&&independent&&enabled&&here;
 bool RouteStripInput(int key){
  if(Dispatcher.HasShutdownStarted)return false;
  if(consumed[key])return true;
  var s=spaceStrip;
  if(s==null){
   if(key!=38||!pref.PerDisplay||!pref.MacKeys||!pref.SpaceStrip||!Down(17))return false;
   var pos=Cursor();
   var rect=spaceOutputs.FirstOrDefault(r=>r.Contains(pos));
   if(!StripShortcut(key,true,Down(16),Down(91)||Down(92),Down(18),pref.MacKeys,pref.PerDisplay,pref.SpaceStrip,!rect.IsEmpty))return false;
   consumed[key]=true;
   Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(()=>OpenSpaceStrip(rect)));
   return true;
  }
  if(key is 16 or 17 or 160 or 161 or 162 or 163)return false;
  bool handle=key==27||(!Down(18)&&!Down(91)&&!Down(92)&&key is 13 or 32 or 37 or 38 or 39 or 40);
  if(handle)consumed[key]=true;
  bool move=Down(16);
  Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(()=>{
   if(spaceStrip!=s)return;
   if(!handle||key is 27 or 38){CloseSpaceStrip();return;}
   if(key is 13 or 32 or 40){PickStrip(s,s.Selected,false);return;}
   int n=s.Tiles.Length;
   if(move){SortStrip(s,s.Selected,Math.Clamp(s.Selected+(key==37?-1:1),0,n-1));return;}
   s.Selected=(s.Selected+n+(key==37?-1:1))%n;
   DrawStrip(s);
  }));
  return handle;
 }
 void StripPointerDown(nint ptr){
  var s=spaceStrip;
  if(s==null||ptr==0||Dispatcher.HasShutdownStarted||s.Hit.Contains(Marshal.ReadInt32(ptr),Marshal.ReadInt32(ptr,4)))return;
  Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(()=>{if(spaceStrip==s)CloseSpaceStrip();}));
 }
 void TickSpaceStrip(){
  var s=spaceStrip;
  if(s==null)return;
  if(GetForegroundWindow()!=s.Foreground||!pref.PerDisplay||spaceBusy||selection!=null||
    !spaceOutputs.Contains(s.Screen)||!DesktopSlide.Connected(s.Screen)||s.Frames.Any(f=>!Tagged(f)||!IsWindow(f.H))||
    (keyHook==0&&Down(27))||(mouseHook==0&&(Down(1)||Down(2))&&!s.Hit.Contains(Cursor())&&Mouse.Captured==null))
   CloseSpaceStrip();
 }
 void CloseSpaceStrip(){
  var s=spaceStrip;spaceStrip=null;
  s?.Host?.Dispose();nextLights=0;
 }
 bool CurrentStrip(StripSession s)=>s==spaceStrip&&!spaceBusy&&!cycling&&selection==null&&
  s.Home==ActiveDesk()&&s.Foreground==GetForegroundWindow()&&DesktopSlide.Connected(s.Screen)&&
  s.Frames.SequenceEqual(localFrames.Where(f=>SameDesktop(f,s.Home)&&SameOutput(f,s.Screen)));
 async void PickStrip(StripSession s,int index,bool exit){
  if(s!=spaceStrip)return;
  var valid=index>=0&&index<s.Tiles.Length&&(!exit||!s.Tiles[index].Desktop)&&CurrentStrip(s);
  CloseSpaceStrip();
  if(!valid)return;
  var target=s.Frames.FirstOrDefault(f=>f.H==s.Tiles[index].H);
  if(target==null&&!s.Tiles[index].Desktop)return;
  spaceBusy=true;
  try{
   if(!test)await DesktopSlide.NextFrame();
   if(s.Home!=ActiveDesk()||s.Foreground!=GetForegroundWindow()||!DesktopSlide.Connected(s.Screen)||
      target!=null&&(!localFrames.Contains(target)||!SameOutput(target,s.Screen)))return;
   if(!exit){await CycleLocal(s.Screen,1,target,true);return;}
   if(!await ReturnLocal(target))Note("无法退出全屏，请先处理应用弹窗");
  }catch{Note("空间已变化，请重新打开空间栏");}
  finally{spaceBusy=false;}
 }
 // Reorder only slots belonging to this output and virtual desktop.
 // Other displays may have entries interleaved with ours.
 bool ReorderFrames(FrameState[] frames,int from,int to){
  if(from<0||from>frames.Length||to<0||to>frames.Length||from==to)return false;
  var slots=frames.Select(f=>localFrames.IndexOf(f)).ToArray();
  if(slots.Any(i=>i<0)||!slots.SequenceEqual(slots.Distinct().Order()))return false;
  var flags=frames.Select(f=>f.BeforeDesktop).ToArray();
  var order=SpaceOrder(frames).ToList();var moving=order[from];
  order.RemoveAt(from);order.Insert(to,moving);
  var desktop=order.IndexOf(0);
  var ordered=order.Where(i=>i!=0).Select(i=>frames[i-1]).ToList();
  for(int i=0;i<slots.Length;i++){
   ordered[i].BeforeDesktop=i<desktop;localFrames[slots[i]]=ordered[i];
  }
  try{SaveLocal();}catch{
   for(int i=0;i<slots.Length;i++){frames[i].BeforeDesktop=flags[i];localFrames[slots[i]]=frames[i];}
   return false;
  }
  ordered.CopyTo(frames);return true;
 }
 void SortStrip(StripSession s,int from,int to){
  if(!CurrentStrip(s)){if(s==spaceStrip)CloseSpaceStrip();return;}
  var active=s.Tiles[s.Current];
  if(!ReorderFrames(s.Frames,from,to))return;
  s.Selected=to;
  var tiles=s.Tiles.ToList();var tile=tiles[from];tiles.RemoveAt(from);tiles.Insert(to,tile);
  s.Tiles=tiles.ToArray();s.Current=tiles.IndexOf(active);DrawStrip(s);
 }
 void DrawStrip(StripSession s){
  s.Slot.Child=SpaceStripContent(s.Tiles,s.Current,s.Selected,s.Available,
   i=>PickStrip(s,i,false),i=>PickStrip(s,i,true),(from,to)=>SortStrip(s,from,to),i=>s.Selected=i);
 }
 async void OpenSpaceStrip(RectI screen){
  if(spaceStrip!=null||!pref.PerDisplay||spaceBusy||cycling||selection!=null||!UsableDesktop())return;
  StripSession s=null;
  try{
   var output=CurrentOutputs().FirstOrDefault(o=>o.Bounds==screen);
   var home=ActiveDesk();
   if(output.Bounds.IsEmpty||home==Guid.Empty)return;
   var frames=localFrames.Where(f=>SameDesktop(f,home)&&SameOutput(f,screen)).ToArray();
   if(frames.Length==0)return;
   var owner=GetForegroundWindow();
   if(owner==0)return;
   var area=output.Work;
   var scale=output.Dpi/96d;
   if(area.Width/scale<240||area.Height/scale<180)return;
   CloseLayoutMenu();ClearLights();
   int currentIndex=CurrentLocal(frames,screen);
   RememberSpace(screen,home,currentIndex==0?null:frames[currentIndex-1],null);
   int idx=Array.IndexOf(SpaceOrder(frames),currentIndex);
   s=new StripSession{Screen=screen,Home=home,Foreground=owner,Frames=frames,Tiles=StripTiles(frames),
    Current=idx,Selected=idx,Available=area.Width/scale-68,Slot=new Border()};
   DrawStrip(s);
   var shell=Shell(s.Slot,9);
   var root=new Grid{UseLayoutRounding=true};
   System.Windows.Documents.TextElement.SetFontFamily(root,new FontFamily("Segoe UI Variable Text, Microsoft YaHei UI"));
   root.Children.Add(shell);root.Measure(new Size(area.Width/scale,area.Height/scale));
   root.Width=Math.Ceiling(root.DesiredSize.Width);root.Height=Math.Ceiling(root.DesiredSize.Height);
   int w=(int)Math.Ceiling(root.Width*scale),h=(int)Math.Ceiling(root.Height*scale);
   var box=new RectI(area.Left+(area.Width-w)/2,Math.Min(area.Bottom-h,Math.Max(area.Top,screen.Top+(int)(25*scale))),w,h);
   int margin=(int)Math.Round(shell.Margin.Left*scale);
   s.Hit=RectI.Inflate(box,-margin,-margin);
   s.Host=new HwndSource(new HwndSourceParameters("RinDesk.SpaceStrip"){
    WindowStyle=unchecked((int)0x80000000),ExtendedWindowStyle=0x08000080,UsesPerPixelTransparency=true,
    PositionX=box.X,PositionY=box.Y,Width=box.Width,Height=box.Height,AcquireHwndFocusInMenuMode=false
   });
   spaceStrip=s;
   s.Host.AddHook((nint hwnd,int msg,nint wp,nint lp,ref bool handled)=>{
    if(msg==0x84&&!s.Hit.Contains(Cursor())){handled=true;return -1;}
    return NoBannerFocus(hwnd,msg,wp,lp,ref handled);
   });
   s.Host.CompositionTarget.BackgroundColor=Colors.Transparent;
   s.Host.RootVisual=new Viewbox{Stretch=Stretch.Uniform,Child=root};
   BitmapSource image=null;
   if(shell.Tag is LensFace){
    var shot=ReadCenterGlass(box);
    if(await Task.WhenAny(shot,Task.Delay(75))==shot)image=await shot;
   }
   if(spaceStrip!=s)return;
   if(!CurrentStrip(s)||!SetWindowPos(s.Host.Handle,-1,box.Left,box.Top,box.Width,box.Height,0x50)){
    CloseSpaceStrip();return;
   }
   if(MotionEnabled){
    var lift=new TranslateTransform();root.RenderTransform=lift;
    var time=TimeSpan.FromMilliseconds(145);
    lift.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(-8,0,time){
     EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
    root.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(.4,1,time){FillBehavior=FillBehavior.Stop});
   }
   var lens=await PrepareGlass(image,scale);
   if(lens!=null&&spaceStrip==s){
    await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.Loaded);
    if(spaceStrip==s)await Refract(root,lens,()=>spaceStrip!=s);
   }
   await FillMissingPreviews(s);
  }catch{
   if(s!=null&&s==spaceStrip)CloseSpaceStrip();
   Note("暂时无法打开空间栏");
  }
 }
}
