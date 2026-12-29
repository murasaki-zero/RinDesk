using RectI=System.Drawing.Rectangle;
partial class Tools {
 readonly record struct OutputInfo(string Name,RectI Bounds,RectI Work,int Dpi,bool Primary);
 static OutputInfo ReadOutput(Forms.Screen screen){
  var bounds=screen.Bounds;
  var work=RectI.Intersect(screen.WorkingArea,bounds);
  int dpi=(int)Math.Round(ScreenScale(bounds)*96);
  return new(screen.DeviceName,bounds,work.Width>0&&work.Height>0?work:bounds,dpi>0?dpi:96,screen.Primary);
 }
 static bool SameDevice(FrameState f,OutputInfo output)=>string.IsNullOrEmpty(f.DeviceName)
  ?f.Full==output.Bounds:string.Equals(f.DeviceName,output.Name,StringComparison.OrdinalIgnoreCase);
 static bool OutputCurrent(FrameState f){
  if(f.RestoreAfterDetach)return false;
  foreach(var s in Forms.Screen.AllScreens){
   if(s.Bounds!=f.Full)continue;
   var output=ReadOutput(s);
   if(SameDevice(f,output)&&(f.OutputDpi<=0||output.Dpi==f.OutputDpi))return true;
  }
  return false;
 }
 static OutputInfo[] CurrentOutputs()=>Forms.Screen.AllScreens.Where(s=>s.Bounds.Width>0&&s.Bounds.Height>0).Select(ReadOutput).ToArray();
 static OutputInfo Destination(FrameState f,OutputInfo[] outputs,RectI actual){
  foreach(var output in outputs)if(SameDevice(f,output))return output;
  // A parked or minimized window's rectangle may belong to a disconnected
  // screen. Honor Windows' placement of a live window, else use primary.
  var fallback=outputs[0];long best=0;
  foreach(var output in outputs){
   var hit=RectI.Intersect(actual,output.Bounds);long area=(long)hit.Width*hit.Height;
   if(area>best||area==best&&output.Primary){fallback=output;best=area;}
  }
  return fallback;
 }
 static bool ReachableCaption(RectI r,RectI work){
  if(r.Width<=0||r.Height<=0)return false;
  var caption=new RectI(r.X,r.Y,r.Width,Math.Min(36,r.Height));
  var hit=RectI.Intersect(caption,work);
  return hit.Width>=Math.Min(96,r.Width)&&hit.Height>=Math.Min(20,r.Height);
 }
 static RectI RebaseRect(RectI r,RectI from,RectI work,double scale){
  if(from==work&&scale==1&&ReachableCaption(r,work))return r;
  int width=(int)Math.Clamp(Math.Round(r.Width*scale),1,work.Width);
  int height=(int)Math.Clamp(Math.Round(r.Height*scale),1,work.Height);
  var x=work.Left+Math.Round(((double)r.X-from.Left)*scale);
  var y=work.Top+Math.Round(((double)r.Y-from.Top)*scale);
  return new((int)Math.Clamp(x,work.Left,work.Right-width),(int)Math.Clamp(y,work.Top,work.Bottom-height),width,height);
 }
 static void RebasePlacement(FrameState f,OutputInfo target,bool toolWindow){
  // GetWindowRect uses physical screen coordinates. WINDOWPLACEMENT for an
  // ordinary app uses workspace coordinates, excluding top/left app bars.
  var oldWork=f.WorkArea.Width>0&&f.WorkArea.Height>0?f.WorkArea:f.Full==target.Bounds?target.Work:f.Full;
  double scale=f.OutputDpi>0?(double)target.Dpi/f.OutputDpi:1;
  var p=f.Place;var n=p.normal;
  var normal=RectI.FromLTRB(n.l,n.t,n.r,n.b);
  if(!toolWindow)normal.Offset(oldWork.X-f.Full.X,oldWork.Y-f.Full.Y);
  if(normal.Width<=0||normal.Height<=0)normal=f.Original;
  normal=RebaseRect(normal,oldWork,target.Work,scale);
  if(!toolWindow)normal.Offset(target.Bounds.X-target.Work.X,target.Bounds.Y-target.Work.Y);
  p.normal=new Box{l=normal.Left,t=normal.Top,r=normal.Right,b=normal.Bottom};
  if(f.Full!=target.Bounds)p.max=new(-1,-1);
  f.Place=p;
  f.Original=RebaseRect(f.Original,oldWork,target.Work,scale);
  f.Full=target.Bounds;f.DeviceName=target.Name;f.WorkArea=target.Work;f.OutputDpi=target.Dpi;
 }
 static bool PrepareRestore(FrameState f){
  var outputs=CurrentOutputs();if(outputs.Length==0||f.Original.Width<=0||f.Original.Height<=0)return false;
  var target=MovedOutput(f,outputs)??Destination(f,outputs,IsIconic(f.H)?RectI.Empty:BoundsOf(f.H));
  RebasePlacement(f,target,(GetWindowLongW(f.H,-20)&0x80)!=0);
  return f.Valid();
 }
 bool RetargetRecalledFrame(FrameState f){
  if(!f.RefitAfterRecall)return true;
  if(f.Parked||!Tagged(f)||!f.Valid()||!OutputCurrent(f)||IsIconic(f.H)||Cloaked(f.H)||
     !IsWindowVisible(f.H)||IsHungAppWindow(f.H)||!IsWindowEnabled(f.H))return false;
  if(!SameFrame(BoundsOf(f.H),f.Full)){
   // Only an already borderless, managed window may be repositioned here.
   // Never toggle browser F11 or activate the destination from maintenance.
   if((GetWindowLongW(f.H,-16)&0xc00000)!=0)return false;
   var r=f.Full;
   if(!SetWindowPos(f.H,0,r.Left,r.Top,r.Width,r.Height,0x14)||!SameFrame(BoundsOf(f.H),r))return false;
  }
  f.RefitAfterRecall=false;SaveLocal();return true;
 }
 long topologyRetryAt;
 async Task CheckDisplayTopology(){
  if(spaceBusy||localFrames.Count==0)return;
  var outputs=CurrentOutputs();if(outputs.Length==0)return;
  FollowMovedWindows(outputs);
  bool Changed(FrameState f)=>!outputs.Any(o=>SameDevice(f,o)&&f.Full==o.Bounds&&f.OutputDpi==o.Dpi&&f.WorkArea==o.Work);
  bool retry=Environment.TickCount64>=topologyRetryAt;
  if(!localFrames.Any(f=>Changed(f)||retry&&(f.RestoreAfterDetach||f.RefitAfterRecall&&!f.Parked)))return;
  spaceBusy=true;
  try{
   topologyRetryAt=Environment.TickCount64+3600;
   foreach(var f in localFrames.ToArray()){
    if(!Tagged(f)||!f.Valid())continue;
    try{
     if(Changed(f)){
      bool visible=!f.Parked&&!IsIconic(f.H)&&!Cloaked(f.H)&&IsWindowVisible(f.H);
      var actual=visible?BoundsOf(f.H):RectI.Empty;
      var target=Destination(f,outputs,actual);
      bool removed=!SameDevice(f,target);
      bool refit=removed||f.Full!=target.Bounds||f.OutputDpi>0&&f.OutputDpi!=target.Dpi;
      if(refit){
       arrows.Clear();
       f.RestoreAfterDetach|=removed&&!f.Parked&&!f.BrowserFull;
       f.RefitAfterRecall=!f.RestoreAfterDetach;
      }
      RebasePlacement(f,target,(GetWindowLongW(f.H,-20)&0x80)!=0);
      SaveLocal();
     }
     if(f.Parked||(!f.RestoreAfterDetach&&!f.RefitAfterRecall)||Cloaked(f.H)||IsIconic(f.H)||!IsWindowVisible(f.H)||IsHungAppWindow(f.H)||!IsWindowEnabled(f.H))continue;
     if(f.RestoreAfterDetach){
      if(!await ReturnLocal(f)&&localFrames.Contains(f)){f.Decorated=true;SaveLocal();}
     }else if(f.RefitAfterRecall)RetargetRecalledFrame(f);
    }catch{
     // A temporarily unavailable window retains its tag and journal entry.
     // Keep trying the other outputs, retry this one on the next pass.
    }
   }
  }finally{spaceBusy=false;}
 }
}
