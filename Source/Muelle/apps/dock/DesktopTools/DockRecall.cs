partial class Tools {
 // Hint for the Dock only. The receiver verifies the window against its own
 // journal and Explorer before bringing anything out of storage.
 const string ParkedFlag="Muelle.ParkedDisplay.1";
 readonly Dictionary<nint,int> dockMarkers=new();
 void PublishParkedWindows(Guid active){
  bool Eligible(FrameState f)=>f.Parked&&f.StashDesk!=Guid.Empty&&f.StashDesk!=f.HomeDesk&&
   RoutesOnDesktop(f.HomeDesk,active)&&OutputCurrent(f)&&Tagged(f)&&f.Valid();
  foreach(var pair in dockMarkers.ToArray()){
   if(localFrames.Any(f=>f.H==pair.Key&&f.Pid==pair.Value&&Eligible(f)))continue;
   if(GetPropW(pair.Key,ParkedFlag)==pair.Value&&GetWindowThreadProcessId(pair.Key,out int pid)!=0&&pid==pair.Value)
    RemovePropW(pair.Key,ParkedFlag);
   dockMarkers.Remove(pair.Key);
  }
  if(active==Guid.Empty)return;
  foreach(var f in localFrames){
   if(!Eligible(f))continue;
   if(GetPropW(f.H,ParkedFlag)==f.Pid||SetPropW(f.H,ParkedFlag,f.Pid))dockMarkers[f.H]=f.Pid;
  }
 }
 FrameState DockTarget(nint h,Guid active){
  if(h==0||active==Guid.Empty||!dockMarkers.TryGetValue(h,out int pid)||GetPropW(h,ParkedFlag)!=pid)return null;
  var f=localFrames.FirstOrDefault(t=>t.H==h&&t.Pid==pid);
  if(f==null||!f.Parked||f.HomeDesk!=active||f.StashDesk==active||!ReadyForSpace(f)||!Cloaked(h)||!StoragePresent(f))return null;
  return f;
 }
 async void RecallDockWindow(nint h,nint owner,uint input){
  try{await TryDockRecall(h,owner,input);}
  catch{Note("窗口状态已变化，请从空间栏重新选择");}
 }
 async Task<bool> TryDockRecall(nint h,nint owner,uint input){
  if(spaceBusy||cycling||selection!=null||!pref.PerDisplay||!dockMarkers.ContainsKey(h))return false;
  var active=ActiveDesk();
  var f=DockTarget(h,active);
  if(f==null||!NoticeFocusAllowed(owner,GetForegroundWindow(),h,input,InputStamp()))return false;
  CloseSpaceStrip();CloseLayoutMenu();
  if(localFrames.Any(t=>t!=f&&t.Parked&&t.Full==f.Full&&t.Pid==f.Pid&&DockTarget(t.H,active)!=null)){
   OpenSpaceStrip(f.Full);
   return true;
  }
  spaceBusy=true;
  try{
   if(!await CycleLocal(f.Full,1,f,true))return false;
   if(!test&&f.Valid()&&!Cloaked(h)&&!IsIconic(h)&&ActiveDesk()==active&&
      GetForegroundWindow()!=h&&NoticeFocusAllowed(owner,GetForegroundWindow(),h,input,InputStamp()))
    SetForegroundWindow(h);
   return true;
  }finally{spaceBusy=false;}
 }
}
