using RectI=System.Drawing.Rectangle;
partial class Tools {
 // Win+Shift+Arrow can change a window's display without any display-change
 // event. Accept only a complete move, never a drag, Stage Manager parking,
 // or a rectangle temporarily bisecting two displays.
 static OutputInfo? MovedOutput(FrameState f,OutputInfo[] outputs){
  if(outputs.Length<2||!f.Decorated||f.Parked||f.RestoreAfterDetach||f.RefitAfterRecall||
     !Tagged(f)||IsIconic(f.H)||Cloaked(f.H)||!IsWindowVisible(f.H))return null;
  var rect=BoundsOf(f.H);
  if(SameFrame(rect,f.Full)||!outputs.Any(o=>SameDevice(f,o)&&f.Full==o.Bounds))return null;
  if((GetWindowLongW(f.H,-16)&0xc00000)!=0||!f.Valid())return null;
  foreach(var o in outputs)if(!SameDevice(f,o)&&SameFrame(rect,o.Bounds))return o;
  return null;
 }
 void FollowMovedWindows(OutputInfo[] outputs){
  bool changed=false;
  foreach(var f in localFrames){
   if(MovedOutput(f,outputs) is not OutputInfo dest)continue;
   if(!f.Valid()||!Tagged(f)||!SameFrame(BoundsOf(f.H),dest.Bounds))continue;
   RebasePlacement(f,dest,(GetWindowLongW(f.H,-20)&0x80)!=0);
   changed=true;
  }
  if(changed){arrows.Clear();SaveLocal();}
 }
 async Task<bool> MoveFullWindow(FrameState f,OutputInfo dest){
  if(!ReadyForSpace(f)||!Fits(f)||f.Full==dest.Bounds||!CurrentOutputs().Contains(dest)||
     !SameDesktop(f,ActiveDesk())||!LayoutReady(f))return false;
  var peers=localFrames.Where(p=>p!=f&&p.HomeDesk==f.HomeDesk&&SameOutput(p,dest.Bounds)).ToArray();
  if(peers.Any(p=>!p.Parked&&!IsIconic(p.H)&&!ReadyForSpace(p)))return false;
  var h=f.H;var start=f.Full;var goal=dest.Bounds;
  var saved=(f.Place,f.Original,f.DeviceName,f.WorkArea,f.OutputDpi);
  bool ok=false,moved=false;
  // Keep other screens live. Entering an occupied destination uses the
  // normal switch transaction so that its previous space is still available.
  using var transition=DesktopSlide.Begin(goal,goal.X<start.X?-1:1,!test);
  try{
   if(!ReadyForSpace(f)||!Fits(f)||!CurrentOutputs().Contains(dest))return false;
   if(!SetWindowPos(h,0,goal.X,goal.Y,goal.Width,goal.Height,0x14))return false;
   moved=true;
   await DesktopSlide.NextFrame();
   if(!LayoutReady(f)||!Tagged(f)||!CurrentOutputs().Contains(dest)||ActiveDesk()!=f.HomeDesk)return false;
   if(!SameFrame(BoundsOf(h),goal)){
    if(Forms.Screen.FromHandle(h).Bounds!=goal||(GetWindowLongW(h,-16)&0xc00000)!=0||
       !SetWindowPos(h,0,goal.X,goal.Y,goal.Width,goal.Height,0x14))return false;
    await DesktopSlide.NextFrame();
   }
   if(!LayoutReady(f)||!Tagged(f)||!SameFrame(BoundsOf(h),goal)||(GetWindowLongW(h,-16)&0xc00000)!=0)return false;
   RebasePlacement(f,dest,(GetWindowLongW(h,-20)&0x80)!=0);
   SaveLocal();
   if(!await SelectLocal(peers,f,f.HomeDesk,GetForegroundWindow()==h?h:0))return false;
   ok=true;
   if(transition?.IsValid==true)await transition.Play(false,true);
   return true;
  }finally{
   if(moved&&!ok&&localFrames.Contains(f)){
    (f.Place,f.Original,f.DeviceName,f.WorkArea,f.OutputDpi)=saved;
    f.Full=start;
    if(Tagged(f)&&LayoutReady(f)&&OutputCurrent(f)&&ActiveDesk()==f.HomeDesk&&
       Forms.Screen.FromHandle(h).Bounds==goal&&(GetWindowLongW(h,-16)&0xc00000)==0)
     SetWindowPos(h,0,start.X,start.Y,start.Width,start.Height,0x14);
    SaveLocal();
   }
  }
 }
}
