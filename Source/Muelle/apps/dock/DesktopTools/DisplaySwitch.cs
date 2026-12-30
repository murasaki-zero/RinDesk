using RectI=System.Drawing.Rectangle;
partial class Tools {
 [StructLayout(LayoutKind.Sequential)]struct LastInput{public uint size,tick;}
 [DllImport("user32")]static extern bool GetLastInputInfo(ref LastInput input);
 static uint InputStamp(){
  var stamp=new LastInput{size=(uint)Marshal.SizeOf<LastInput>()};
  return GetLastInputInfo(ref stamp)?stamp.tick:0;
 }
 static nint FindDesktopFocus(RectI screen){
  nint found=0;
  EnumWindows((h,_)=>{
   if(!IsWindowVisible(h)||IsIconic(h)||GetPropW(h,DisplayFlag)!=0||Cloaked(h)||
      Forms.Screen.FromHandle(h).Bounds!=screen||!BoundsOf(h).IntersectsWith(screen)||!AppWindow(h))return true;
   found=h;return false;
  },0);
  return found;
 }
 static void FollowDesktop(nint candidate,nint outgoing,RectI screen,Guid home,uint stamp){
  // Explorer may give an app on another monitor focus when it hides the
  // foreground window. Only correct this when no new input has intervened.
  if(test||candidate==0||candidate==GetForegroundWindow()||!AppWindow(candidate)||Cloaked(candidate)||
     Forms.Screen.FromHandle(candidate).Bounds!=screen||ActiveDesk()!=home)return;
  if(GetForegroundWindow()==outgoing||stamp!=0&&InputStamp()==stamp)SetForegroundWindow(candidate);
 }
 // A request may spend time waiting for an animation or for Explorer. A user
 // clicking the other screen in the meantime owns focus, even on rollback.
 static bool FocusStillHere(nint source,nint now,nint target,RectI from,RectI output)=>
  source!=0&&now!=0&&from==output&&(source==now||now==target);
 static bool MayFocus(nint owner,FrameState f){
  if(test||owner==0||!Tagged(f)||!f.Valid()||!OutputCurrent(f))return false;
  var now=GetForegroundWindow();
  return now!=0&&FocusStillHere(owner,now,f.H,Forms.Screen.FromHandle(now).Bounds,f.Full)
         &&SameDesktop(f,ActiveDesk())&&GetForegroundWindow()==now;
 }

 // Record only the windows participating in this switch. A move can fail
 // AFTER Explorer has already moved a window, e.g. while waiting for DWM.
 // Reconcile the actual desk before compensating in reverse order.
 bool undoIncomplete;
 readonly record struct PreviousFrame(FrameState Frame,bool Parked,bool Iconic);
 static bool UndoCanMinimize(nint owner,nint active,nint target,uint stamp,uint now)=>
  owner!=0&&active!=0&&(active==owner||active==target&&stamp!=0&&stamp==now);
 async Task<bool> UndoMoves(List<PreviousFrame> moves,Guid home,nint owner,uint stamp){
  bool restored=true;
  foreach(var (frame,parked,iconic) in moves.AsEnumerable().Reverse()){
   try{
    if(!Tagged(frame)||!frame.Valid())continue;
    var api=new SpaceApi();
    if(!ReconcileFrame(frame,api)||api.Current!=home){restored=false;continue;}
    if(parked!=frame.Parked&&!await TransferFrame(frame,parked)){restored=false;continue;}
    if(!iconic||parked||IsIconic(frame.H))continue;
    // BringLocal may have restored an originally minimized target before
    // the outgoing app refused to move. Never minimize a newly focused app.
    if(!ReadyForSpace(frame)||!SameOutput(frame,frame.Full)||api.Current!=home||api.Locate(frame.H)!=home||
       !UndoCanMinimize(owner,GetForegroundWindow(),frame.H,stamp,InputStamp())){restored=false;continue;}
    if(!ShowWindowAsync(frame.H,7)||!await Until(()=>!Tagged(frame)||IsIconic(frame.H),700))restored=false;
   }catch{restored=false;}
  }
  try{SaveLocal();}catch{restored=false;}
  return restored;
 }

 static bool ReadyForSpace(FrameState frame)=>Tagged(frame)&&frame.Valid()&&OutputCurrent(frame)&&
  IsWindowVisible(frame.H)&&IsWindowEnabled(frame.H)&&!IsHungAppWindow(frame.H);

 async Task<bool> SelectLocal(FrameState[] frames,FrameState target,Guid home,nint focus,Func<bool> stillWanted=null){
  undoIncomplete=false;
  if(home==Guid.Empty||ActiveDesk()!=home)return false;
  var outgoing=frames.Where(f=>f!=target&&!f.Parked&&!IsIconic(f.H)).ToArray();
  if((target!=null&&!ReadyForSpace(target))||outgoing.Any(f=>!ReadyForSpace(f)))return false;
  var moves=new List<PreviousFrame>();
  nint owner=GetForegroundWindow();uint stamp=InputStamp();
  bool committed=false;
  try{
   if(target!=null){
    moves.Add(new(target,target.Parked,IsIconic(target.H)));
    if(!await BringLocal(target,focus))return false;
   }
   foreach(var other in outgoing){
    if(stillWanted!=null&&!stillWanted())return false;
    if(!ReadyForSpace(other)||!SameOutput(other,other.Full))return false;
    moves.Add(new(other,false,false));
    if(!await ParkFrame(other))return false;
   }
   if(ActiveDesk()!=home||target!=null&&!ReleasedBrowser(target)&&(!Fits(target)||!ReadyForSpace(target)))return false;
   if(stillWanted!=null&&!stillWanted())return false;
   committed=true;return true;
  }finally{
   if(!committed){
    undoIncomplete=!await UndoMoves(moves,home,owner,stamp);
    var previous=outgoing.FirstOrDefault(f=>f.H==focus);
    if(previous!=null&&!previous.Parked&&target!=null&&stamp!=0&&InputStamp()==stamp&&GetForegroundWindow()==target.H&&
       MayFocus(target.H,previous))SetForegroundWindow(previous.H);
   }
  }
 }

 async Task<bool> ReturnAllLocal(){
  arrows.Clear();
  foreach(var f in localFrames.ToArray().Reverse()){
   try{await ReturnLocal(f);}catch{/* Retain this window's journal and continue with the others. */}
  }
  return localFrames.Count==0;
 }
 async Task<bool> DisableLocalSpaces(){
  if(spaceBusy||cycling){Note("正在切换空间，请稍后再试");return false;}
  spaceBusy=true;
  try{
   if(await ReturnAllLocal())return true;
   Note("部分全屏窗口未能恢复，已保留独立切换。请关闭弹窗后重试。");
   return false;
  }finally{spaceBusy=false;}
 }
}
