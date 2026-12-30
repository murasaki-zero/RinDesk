partial class Tools {
 // Per-monitor parking design inspired by ch040602/per-monitor-virtual-desktop.
 // We leave Shell on the user's active desktop. A reserved desktop is created
 // only on first departure, for this specific window. Never take an existing one.
 static bool IsBrowser(FrameState f){
  try{
   using var p=Process.GetProcessById(f.Pid);
   return f.Class=="Chrome_WidgetWin_1"&&p.ProcessName.ToLowerInvariant() is "chrome" or "msedge" or "brave" or "vivaldi";
  }catch{return false;}
 }
 static bool BrowserFilled(FrameState f)=>Fits(f)&&(GetWindowLongW(f.H,-16)&0xc00000)==0;
 static bool NativeBrowserFull(FrameState f){
  // F11 is a toggle. During a monitor change a browser can already cover
  // the new monitor while the journal still describes the old rectangle.
  if((GetWindowLongW(f.H,-16)&0xc00000)!=0)return false;
  var frame=BoundsOf(f.H);
  return Forms.Screen.AllScreens.Any(s=>SameFrame(frame,s.Bounds));
 }
 static async Task<bool> BrowserMode(FrameState f,bool enter){
  if(!f.Valid()||!Tagged(f)||!IsBrowser(f)||IsHungAppWindow(f.H)||!IsWindowEnabled(f.H)||IsIconic(f.H)||Cloaked(f.H))return false;
  bool Settled()=>enter?BrowserFilled(f):(GetWindowLongW(f.H,-16)&0xc00000)!=0;
  if(NativeBrowserFull(f)==enter)return Settled();
  if(!await Until(()=>!Down(16)&&!Down(17)&&!Down(18)&&!Down(91)&&!Down(92),1800))return false;
  if(!f.Valid()||!Tagged(f)||Cloaked(f.H)||!IsWindowEnabled(f.H)||IsIconic(f.H)||!IsWindowVisible(f.H))return false;
  if(NativeBrowserFull(f)==enter)return Settled();
  if(enter&&(!OutputCurrent(f)||(GetWindowLongW(f.H,-16)&0xc00000)==0))return false;
  // F11 is sent only to the selected browser HWND, never to global input.
  if(!PostMessageW(f.H,0x100,0x7A,0x00570001))return false;
  PostMessageW(f.H,0x101,0x7A,unchecked((int)0xC0570001));
  if(!await Until(Settled,1400))return false;
  await Task.Delay(110);
  return f.Valid()&&Tagged(f)&&(enter?BrowserFilled(f):!NativeBrowserFull(f));
 }
 static void ReleaseStorage(FrameState f,int retry=0){
  var id=f.StashDesk;
  if(id==Guid.Empty||id==f.HomeDesk)return;
  try{
   var api=new SpaceApi();
   if(!api.List().Contains(id)||api.RemoveEmpty(id,f.HomeDesk)){f.StashDesk=Guid.Empty;return;}
  }catch{}
  if(retry<2&&!test)Later(600,()=>ReleaseStorage(f,retry+1));
 }
 static bool StoragePresent(FrameState f){
  if(!f.Parked||f.StashDesk==Guid.Empty||!f.Valid()||IsIconic(f.H))return false;
  try{return new SpaceApi().Locate(f.H)==f.StashDesk;}catch{return false;}
 }
 static bool SameDesktop(FrameState f,Guid current)=>f.HomeDesk==Guid.Empty||f.HomeDesk==current;
 static Guid ActiveDesk(){
  try{return new SpaceApi().Current;}catch{return Guid.Empty;}
 }
 static bool RebindDeletedHome(FrameState f,Guid[] ids,Guid active,Guid where,bool reserved){
  // A switch to a different existing desktop is never evidence of deletion.
  if(!f.Parked||reserved||active==Guid.Empty||f.HomeDesk==Guid.Empty||f.StashDesk==Guid.Empty||
     f.StashDesk==active||where!=f.StashDesk||ids.Contains(f.HomeDesk)||
     !ids.Contains(active)||!ids.Contains(f.StashDesk))return false;
  f.HomeDesk=f.ParkOrigin=active;
  return true;
 }
 bool ReservedDesk(Guid id)=>localFrames.Any(t=>t.StashDesk==id)||spaces.Any(t=>t.Own==id);
 // A regular desktop switch is not a reason to reassign an app. A visible
 // window moved in Task View is authoritative, as is the verified departure
 // desktop for a window still in its private storage slot.
 static bool MatchActualDesk(FrameState f,Guid where,Guid active,bool visible,bool reserved){
  if(where==Guid.Empty||active==Guid.Empty||reserved||active!=where||!visible||where==f.StashDesk)return false;
  if(!f.Parked&&f.HomeDesk==where)return false;
  f.Parked=false;f.HomeDesk=where;f.ParkOrigin=Guid.Empty;
  return true;
 }
 static bool RebindStoredFrame(FrameState f,Guid active,Guid where,bool reserved,bool orphan){
  if(!f.Parked||reserved||active==Guid.Empty||where==Guid.Empty||where!=f.StashDesk||active==where||active==f.HomeDesk)return false;
  if(f.ParkOrigin!=active&&(f.ParkOrigin!=Guid.Empty||!orphan))return false;
  f.HomeDesk=f.ParkOrigin=active;return true;
 }
 readonly Dictionary<long,(Guid home,Guid active,long since)> recoveryCandidates=new();
 bool RepairSpaceHomes(SpaceApi api,Guid active){
  if(active==Guid.Empty||ReservedDesk(active))return false;
  Guid[] ids=null;
  bool changed=false;
  var pending=new HashSet<long>();
  foreach(var f in localFrames){
   if(!Tagged(f)||!f.Valid())continue;
   try{
    bool visible=IsWindowVisible(f.H)&&!Cloaked(f.H)&&!IsIconic(f.H);
    if(f.HomeDesk==active&&((visible&&!f.Parked)||(!visible&&f.Parked&&Cloaked(f.H))))continue;
    var where=api.Locate(f.H);
    if(api.Current!=active||where==Guid.Empty||!Tagged(f)||!f.Valid())continue;
    if(MatchActualDesk(f,where,active,visible,false)){changed=true;continue;}
    if(where!=f.StashDesk||!Cloaked(f.H))continue;
    if(!f.Parked){f.Parked=true;changed=true;}
    if(f.HomeDesk==active)continue;
    ids??=api.List();
    if(!ids.Contains(active)||!ids.Contains(where))continue;
    if(RebindStoredFrame(f,active,where,false,false)||RebindDeletedHome(f,ids,active,where,false)){
     changed=true;continue;
    }
    // Legacy journals have no departure stamp. Require an empty former
    // desktop, a matching process on this output, and two stable samples.
    if(f.ParkOrigin!=Guid.Empty||!ids.Contains(f.HomeDesk)||
       localFrames.Any(t=>t!=f&&t.HomeDesk==f.HomeDesk)||
       !localFrames.Any(t=>t!=f&&t.HomeDesk==active&&t.Full==f.Full&&t.Pid==f.Pid&&t.Birth==f.Birth&&
         t.Class==f.Class&&Tagged(t)&&t.Valid())||api.Occupied(f.HomeDesk))continue;
    pending.Add(f.HandleId);
    if(!recoveryCandidates.TryGetValue(f.HandleId,out var prior)||prior.home!=f.HomeDesk||prior.active!=active){
     recoveryCandidates[f.HandleId]=(f.HomeDesk,active,Environment.TickCount64);continue;
    }
    if(Environment.TickCount64-prior.since>=4000&&api.Current==active&&Tagged(f)&&f.Valid()&&
       RebindStoredFrame(f,active,api.Locate(f.H),false,true))changed=true;
   }catch(COMException){/* A window may close during Task View changes. */}
  }
  foreach(var key in recoveryCandidates.Keys.Where(k=>!pending.Contains(k)).ToArray())recoveryCandidates.Remove(key);
  return changed;
 }
 // The shell can return the window itself, e.g. when its desktop is closed
 // in Task View. Honor that change and never shuttle an unrelated window.
 bool ReconcileFrame(FrameState f,SpaceApi api){
  if(!Tagged(f)||!f.Valid())return false;
  Guid where=api.Locate(f.H);
  if(where==Guid.Empty)return false;
  if(where!=f.HomeDesk&&where!=f.StashDesk&&MatchActualDesk(f,where,api.Current,
   IsWindowVisible(f.H)&&!Cloaked(f.H)&&!IsIconic(f.H),ReservedDesk(where)))return true;
  if(f.HomeDesk==Guid.Empty)f.HomeDesk=where;
  if(where==f.HomeDesk)f.Parked=false;
  else if(where==f.StashDesk&&where!=Guid.Empty)f.Parked=true;
  else return false;
  return true;
 }
 async Task<bool> TransferFrame(FrameState f,bool park){
  if(!Tagged(f)||!f.Valid()||IsHungAppWindow(f.H)||!IsWindowEnabled(f.H))return false;
  var api=new SpaceApi();
  if(!ReconcileFrame(f,api)||api.Current!=f.HomeDesk)return false;
  if(f.Parked==park)return true;
  if(!api.CanMove(f.H))return false;
  if(park){
   if(!SameOutput(f,f.Full)||Cloaked(f.H))return false;
   var ids=api.List();
   if(f.StashDesk==Guid.Empty||!ids.Contains(f.StashDesk)||api.Occupied(f.StashDesk)){
    Guid added=api.Create();
    if(added==Guid.Empty||ids.Contains(added))return false;
    f.StashDesk=added;
    SaveLocal();
   }
  }
  var dest=park?f.StashDesk:f.HomeDesk;
  if(dest==Guid.Empty||f.HomeDesk==f.StashDesk||!Tagged(f)||!f.Valid()||api.Current!=f.HomeDesk)return false;
  if(api.Locate(f.H)!=(park?f.HomeDesk:f.StashDesk))return false;
  // DWM transitions are disabled for this move only. No taskbar minimize
  // event, no system-wide animation setting changes and no global switch.
  const int TransitionsForcedDisabled=3;
  int one=1;
  bool reset=DwmGetWindowAttribute(f.H,TransitionsForcedDisabled,out int old,4)==0&&old==0&&
             DwmSetWindowAttribute(f.H,TransitionsForcedDisabled,ref one,4)==0;
  try{
   if(park){
    f.ParkOrigin=f.HomeDesk;
    PersistLocal();
    if(api.Current!=f.HomeDesk||!Tagged(f)||!f.Valid()||api.Locate(f.H)!=f.HomeDesk)return false;
   }
   api.Move(f.H,dest);
   if(!await Until(()=>api.Locate(f.H)==dest))return false;
   f.Parked=park;if(!park)f.ParkOrigin=Guid.Empty;SaveLocal();
   if(!await Until(()=>Cloaked(f.H)==park,850))return false;
   return api.Current==f.HomeDesk;
  }finally{
   if(reset&&f.Valid())DwmSetWindowAttribute(f.H,TransitionsForcedDisabled,ref old,4);
  }
 }
 async Task<bool> ParkFrame(FrameState f){
  if(f.Parked||IsIconic(f.H))return true;
  if(!Tagged(f)||!f.Valid()||!IsWindowVisible(f.H)||Cloaked(f.H)||!BoundsOf(f.H).IntersectsWith(f.Full))return false;
  return await TransferFrame(f,true);
 }
 async Task<bool> RecallFrame(FrameState f){
  if(!f.Parked&&!Cloaked(f.H))return true;
  return await TransferFrame(f,false);
 }
 // An explicit restore may follow a manual Task View move or a deleted
 // home desktop. Never move a user-relocated window out of its new space.
 static bool AdoptVisibleStorage(FrameState f,Guid where,Guid current,bool cloaked){
  if(cloaked||where==Guid.Empty||where!=current||where!=f.StashDesk)return false;
  // The user is working on the reserved desktop now. It is no longer ours
  // to remove, even if it later becomes empty or a cleanup retry is pending.
  f.StashDesk=Guid.Empty;f.HomeDesk=where;f.Parked=false;
  return true;
 }
 async Task<bool> RecallForRestore(FrameState f){
  if(!f.Parked&&!Cloaked(f.H)&&(f.StashDesk==Guid.Empty||ActiveDesk()!=f.StashDesk))return true;
  var api=new SpaceApi();
  var where=api.Locate(f.H);
  if(where==Guid.Empty||!Tagged(f)||!f.Valid())return false;
  if(AdoptVisibleStorage(f,where,api.Current,Cloaked(f.H))){SaveLocal();return true;}
  if(where!=f.StashDesk){
   if(where!=api.Current||Cloaked(f.H))return false;
   f.HomeDesk=where;f.Parked=false;SaveLocal();
   return true;
  }
  var ids=api.List();
  if(!ids.Contains(f.HomeDesk)){
   var active=api.Current;
   if(!RebindDeletedHome(f,ids,active,where,ReservedDesk(active)))return false;
   SaveLocal();
  }
  return await RecallFrame(f);
 }
}
