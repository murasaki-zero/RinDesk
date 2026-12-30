partial class Tools {
 // Third-party hotkeys can activate an existing window without going through
 // our Dock. Observe the activation, not the application's keystrokes.
 nint appForegroundHook;
 EventCallback appForegroundCallback;
 int activationVersion;
 void WatchAppActivation(bool enable,int probePid=0){
  if(!enable){
   activationVersion++;
   if(appForegroundHook!=0)UnhookWinEvent(appForegroundHook);
   appForegroundHook=0;
   return;
  }
  if(appForegroundHook!=0)return;
  appForegroundCallback=(hook,evt,h,obj,child,thread,time)=>{
   if(hook!=appForegroundHook||h==0||obj!=0||child!=0||Dispatcher.HasShutdownStarted)return;
   int version=++activationVersion;
   if(GetWindowThreadProcessId(h,out int pid)==0||pid<=0||(test&&pid!=probePid))return;
   Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(()=>FollowAppActivation(h,pid,version,probePid)));
  };
  const uint foreground=3,skipOwnProcess=2;
  appForegroundHook=SetWinEventHook(foreground,foreground,0,appForegroundCallback,0,0,skipOwnProcess);
 }
 bool OrdinaryActivation(nint h,int probePid){
  if(!AppWindow(h,probePid)||Cloaked(h)||Managed(h)||(!test&&GetPropW(h,DisplayFlag)!=0))return false;
  // Avoid floating palettes and shell surfaces. A restored main window
  // can have a custom caption, but must still be a regular top-level app.
  int style=GetWindowLongW(h,-16);
  return (style&0xc00000)==0xc00000||CanResize(style);
 }
 async void FollowAppActivation(nint h,int pid,int version,int probePid){
  bool Current()=>version==activationVersion&&appForegroundHook!=0&&pref.PerDisplay&&selection==null&&
   GetForegroundWindow()==h&&GetWindowThreadProcessId(h,out int now)!=0&&now==pid;
  try{
   if(!Current()||spaceBusy||cycling||localFrames.All(f=>f.Parked||f.H==h))return;
   // Restores from the tray may issue several focus and placement events.
   // Coalesce them and decide using the destination HWND, not the pointer.
   await Task.Delay(32);
   if(!Current()||spaceBusy||cycling)return;
   if(IsIconic(h)||!IsWindowVisible(h)||Cloaked(h)){
    if(!await Until(()=>!Current()||(!IsIconic(h)&&IsWindowVisible(h)&&!Cloaked(h)),420))return;
   }
   if(!Current()||spaceBusy||cycling||!OrdinaryActivation(h,probePid))return;
   var screen=Forms.Screen.FromHandle(h).Bounds;
   if(!BoundsOf(h).IntersectsWith(screen)||!localFrames.Any(f=>!f.Parked&&f.Full==screen))return;
   var api=new SpaceApi();
   var home=api.Current;
   if(home==Guid.Empty||api.Locate(h)!=home||ReservedDesk(home))return;
   var outgoing=localFrames.Where(f=>!f.Parked&&f.HomeDesk==home&&f.Full==screen&&
     SameOutput(f,screen)&&Fits(f)).ToArray();
   if(outgoing.Length==0||!Current()||spaceBusy||cycling||Forms.Screen.FromHandle(h).Bounds!=screen)return;
   spaceBusy=true;
   try{
    // The caller is already visible. Do not capture its pixels into the
    // outgoing preview, move it, minimize it, or redirect focus afterwards.
    await SelectLocal(outgoing,null,home,0,()=>Current()&&Forms.Screen.FromHandle(h).Bounds==screen);
   }finally{spaceBusy=false;}
  }catch(COMException){}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}catch(IOException){}catch(UnauthorizedAccessException){}
 }
}
