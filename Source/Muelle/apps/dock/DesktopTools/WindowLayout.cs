using RectI=System.Drawing.Rectangle;
partial class Tools {
 enum LayoutChoice { Left,Right,Top,Bottom,TopLeft,TopRight,BottomLeft,BottomRight,Center,Fill,Restore,Full,Move,Overview }
 // Only retain geometry and process identity, and only until the window is
 // manually moved or closed. A run of consecutive tiles has one undo point.
 sealed record LayoutOrigin(FrameState Before,RectI Last);
 readonly Dictionary<nint,LayoutOrigin> layouts=new();
 bool CanRestoreLayout(nint h){
  if(!layouts.TryGetValue(h,out var origin))return false;
  if(origin.Before.Valid()&&SameFrame(BoundsOf(h),origin.Last))return true;
  layouts.Remove(h);return false;
 }

 static RectI TileBounds(LayoutChoice choice,RectI work,RectI current,int dpi){
  int gap=Math.Clamp((int)Math.Round(8*Math.Max(dpi,96)/96d),0,Math.Max(0,(Math.Min(work.Width,work.Height)-2)/3));
  int x=work.Left+gap,y=work.Top+gap,w=work.Width-2*gap,h=work.Height-2*gap;
  if(choice==LayoutChoice.Center){
   int width=Math.Min(w,current.Width),height=Math.Min(h,current.Height);
   return new(x+(w-width)/2,y+(h-height)/2,width,height);
  }
  int halfX=(w-gap)/2,halfY=(h-gap)/2;
  if(choice is LayoutChoice.Left or LayoutChoice.TopLeft or LayoutChoice.BottomLeft)w=halfX;
  if(choice is LayoutChoice.Right or LayoutChoice.TopRight or LayoutChoice.BottomRight){
   x+=halfX+gap;w-=halfX+gap;
  }
  if(choice is LayoutChoice.Top or LayoutChoice.TopLeft or LayoutChoice.TopRight)h=halfY;
  if(choice is LayoutChoice.Bottom or LayoutChoice.BottomLeft or LayoutChoice.BottomRight){
   y+=halfY+gap;h-=halfY+gap;
  }
  return new(x,y,w,h);
 }
 static RectI MoveBounds(RectI current,OutputInfo from,OutputInfo to){
  // Preserve the logical window size, and its relative location even when
  // aspect ratios differ. A maximized window is maximized again on arrival.
  int Span(int value,int max)=>(int)Math.Clamp(Math.Round((double)value*to.Dpi/from.Dpi),1,max);
  int width=Span(current.Width,to.Work.Width),height=Span(current.Height,to.Work.Height);
  static int Offset(int pos,int limit,int room)=>(int)Math.Round(room*(limit>0?Math.Clamp((double)pos/limit,0,1):.5));
  return new(to.Work.X+Offset(current.X-from.Work.X,from.Work.Width-current.Width,to.Work.Width-width),
             to.Work.Y+Offset(current.Y-from.Work.Y,from.Work.Height-current.Height,to.Work.Height-height),width,height);
 }
 static RectI IncludeResizeBorder(RectI target,RectI window,RectI visible){
  // DWM's visible bounds exclude the transparent resizing frame.
  int Edge(int n)=>Math.Clamp(n,0,48);
  return RectI.FromLTRB(target.Left-Edge(visible.Left-window.Left),target.Top-Edge(visible.Top-window.Top),
    target.Right+Edge(window.Right-visible.Right),target.Bottom+Edge(window.Bottom-visible.Bottom));
 }
 static bool LayoutReady(FrameState f)=>f.Valid()&&!IsIconic(f.H)&&IsWindowVisible(f.H)&&
   !IsHungAppWindow(f.H)&&IsWindowEnabled(f.H)&&!Cloaked(f.H);
 static bool RestoreLayout(FrameState f){
  if(!LayoutReady(f)||!PrepareRestore(f))return false;
  if(f.Place.show==3||IsZoomed(f.H)){
   var placement=f.Place;
   // SetWindowPlacement(SW_SHOWMAXIMIZED) alone leaves an already
   // maximized window on the current monitor. Apply its saved normal
   // rectangle first so Windows chooses the original monitor again.
   if(placement.show==3&&IsZoomed(f.H)&&Forms.Screen.FromHandle(f.H).Bounds!=f.Full){
    var normal=placement;normal.show=4;normal.flags=0;normal.max=new(-1,-1);
    if(!SetWindowPlacement(f.H,ref normal)||!LayoutReady(f))return false;
   }
   return SetWindowPlacement(f.H,ref placement);
  }
  var r=f.Original;
  return SetWindowPos(f.H,0,r.X,r.Y,r.Width,r.Height,0x14);
 }
 async Task<bool> PositionLayout(FrameState before,LayoutChoice choice,OutputInfo from,OutputInfo target){
  var h=before.H;
  if(!LayoutReady(before))return false;
  if(IsZoomed(h)){
   var placement=before.Place;placement.show=4;placement.flags=0;
   if(!SetWindowPlacement(h,ref placement)||!await Until(()=>!IsZoomed(h),550))return false;
   await DesktopSlide.NextFrame();
  }
  if(!LayoutReady(before)||!DesktopSlide.Connected(target.Bounds))return false;
  var visible=VisibleFrame(h);
  var goal=choice==LayoutChoice.Move?MoveBounds(visible,from,target):
    TileBounds(choice,target.Work,visible,target.Dpi);
  if(goal.Width<150||goal.Height<100)return false;
  var outer=IncludeResizeBorder(goal,BoundsOf(h),visible);
  if(!SetWindowPos(h,0,outer.Left,outer.Top,outer.Width,outer.Height,0x14))return false;
  await DesktopSlide.NextFrame();
  if(!LayoutReady(before)||!DesktopSlide.Connected(target.Bounds))return false;
  // Recompute only the invisible frame after WM_DPICHANGED. Do not loop
  // against applications that enforce their own minimum window dimensions.
  if(choice==LayoutChoice.Move&&target.Dpi!=from.Dpi&&!SameFrame(VisibleFrame(h),goal)){
   outer=IncludeResizeBorder(goal,BoundsOf(h),VisibleFrame(h));
   if(!SetWindowPos(h,0,outer.Left,outer.Top,outer.Width,outer.Height,0x14))return false;
   await DesktopSlide.NextFrame();
  }
  if(!LayoutReady(before)||Forms.Screen.FromHandle(h).Bounds!=target.Bounds)return false;
  if(choice==LayoutChoice.Move&&before.Place.show==3){
   var placement=FrameState.Read(h).Place;placement.show=3;
   if(!SetWindowPlacement(h,ref placement)||!await Until(()=>IsZoomed(h),650))return false;
  }
  return LayoutReady(before)&&Forms.Screen.FromHandle(h).Bounds==target.Bounds;
 }

 async void RunLayout(Signal signal,LayoutChoice choice,string displayName=null){
  if(!ValidLight(signal))return;
  var h=signal.H;
  if(choice==LayoutChoice.Full){ToggleWindow(h);return;}
  if(choice==LayoutChoice.Overview){OpenSpaceStrip(Forms.Screen.FromHandle(h).Bounds);return;}
  if(signal.Full&&choice==LayoutChoice.Move){
   spaceBusy=true;
   try{
    var full=localFrames.FirstOrDefault(f=>f.H==h&&!f.Parked&&Tagged(f));
    var output=CurrentOutputs().FirstOrDefault(o=>o.Name==displayName);
    if(full==null||output.Bounds.IsEmpty||!await MoveFullWindow(full,output))
     Note("暂时无法移动全屏窗口，请检查显示器或应用弹窗");
   }catch{Note("无法移动全屏窗口，可在桌面设置中恢复窗口");}
   finally{spaceBusy=false;nextLights=0;}
   return;
  }
  if(signal.Full||Managed(h)||!AppWindow(h))return;
  spaceBusy=true;
  FrameState before=null;
  bool changing=false;
  try{
   before=FrameState.Read(h);
   var from=ReadOutput(Forms.Screen.FromHandle(h));
   var target=choice==LayoutChoice.Move?CurrentOutputs().FirstOrDefault(o=>o.Name==displayName):from;
   if(target.Bounds.IsEmpty||choice==LayoutChoice.Move&&target.Name==from.Name)return;
   if(GetForegroundWindow()!=h&&!SetForegroundWindow(h)){Note("请先激活窗口");return;}
   bool have=CanRestoreLayout(h);
   var origin=have?layouts[h].Before:before;
   if(choice==LayoutChoice.Restore){
    if(!have||!RestoreLayout(origin)){Note("无法恢复上次布局");return;}
    layouts.Remove(h);return;
   }
   changing=true;
   if(!await PositionLayout(before,choice,from,target))throw new InvalidOperationException();
   changing=false;
   if(layouts.Count>=48&&!have)layouts.Remove(layouts.Keys.First());
   layouts[h]=new(origin,BoundsOf(h));
  }catch{
   if(changing&&before!=null)try{RestoreLayout(before);}catch{}
   Note("窗口无法使用此布局，请检查应用尺寸限制和显示器状态");
  }finally{spaceBusy=false;nextLights=0;}
 }
}
