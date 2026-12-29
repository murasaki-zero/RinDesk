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
 static async Task<bool> BrowserMode(FrameState f,bool enter){
  if(!f.Valid()||!Tagged(f)||!IsBrowser(f)||IsHungAppWindow(f.H)||!IsWindowEnabled(f.H)||IsIconic(f.H)||Cloaked(f.H))return false;
  if(BrowserFilled(f)==enter)return true;
  if(!await Until(()=>!Down(16)&&!Down(17)&&!Down(18)&&!Down(91)&&!Down(92),1800))return false;
  if(!f.Valid()||!Tagged(f)||Cloaked(f.H))return false;
  // F11 is sent only to the selected browser HWND, never to global input.
  if(!PostMessageW(f.H,0x100,0x7A,0x00570001))return false;
  PostMessageW(f.H,0x101,0x7A,unchecked((int)0xC0570001));
  if(!await Until(()=>enter?BrowserFilled(f):!BrowserFilled(f),1400))return false;
  await Task.Delay(110);
  return f.Valid()&&BrowserFilled(f)==enter;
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
 // The shell can return the window itself, e.g. when its desktop is closed
 // in Task View. Honor that change and never shuttle an unrelated window.
 bool ReconcileFrame(FrameState f,SpaceApi api){
  if(!Tagged(f)||!f.Valid())return false;
  Guid where=api.Locate(f.H);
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
   api.Move(f.H,dest);
   if(!await Until(()=>api.Locate(f.H)==dest))return false;
   f.Parked=park;SaveLocal();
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
}
