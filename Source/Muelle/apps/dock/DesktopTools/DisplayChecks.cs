partial class Tools {
 async Task DisplayChecks(bool integrated){
  var processes=new List<Process>();
  var windows=new List<nint>();
  List<string> result=new();
  void Check(bool condition,string what){result.Add(what+" "+condition);if(!condition)throw new InvalidOperationException(what);}
  async Task<(nint h,int pid)> Make(bool second){
   string token=Guid.NewGuid().ToString("N");nint h=0;
   var host=Process.Start(new ProcessStartInfo(Environment.ProcessPath,(integrated?(second?"--tagged-secondary ":"--tagged-target "):(second?"--display-secondary ":"--display-target "))+token){
    UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden
   });
   processes.Add(host);
   await Until(()=>(h=FindWindowW(null,"Muelle temporary window "+token))!=0,6000);
   GetWindowThreadProcessId(h,out int pid);
   Check(h!=0&&pid==host.Id,"temporary target");
   windows.Add(h);
   await Task.Delay(410);
   if(!IsWindowVisible(h))ShowWindowAsync(h,4);
   await Until(()=>AppWindow(h,pid),1100);
   result.Add($"state visible={IsWindowVisible(h)} iconic={IsIconic(h)} ex={GetWindowLongW(h,-20):X} owner={GetWindow(h,4)} {BoundsOf(h)}");
   await Task.Delay(250);
   Check(AppWindow(h,pid),"eligible");
   return(h,pid);
  }
  // Exercise the hook's arrow entry point from a worker thread, including
  // keyup and UI dispatch, without injecting input into the user's apps.
  bool Arrow(Drawing.Rectangle bounds,int key,bool repeat=false){
   var pt=new Drawing.Point(bounds.X+bounds.Width/2,bounds.Y+bounds.Height/2);
   if(!RouteSpaceArrow(key,true,false,false,false,pt))return false;
   if(repeat&&!RouteSpaceArrow(key,true,false,false,false,pt))return false;
   var data=Marshal.AllocHGlobal(24);
   try{
    Marshal.WriteInt32(data,0,key);Marshal.WriteInt32(data,8,0x81);
    return KeyAction(0,0x101,data)==1&&!consumed[key];
   }finally{Marshal.FreeHGlobal(data);}
  }
  try{
   CheckTopologyMath(result);
   CheckDisplayRecovery(result);
   CheckLayoutMath(result);
   pref.PerDisplay=true;pref.MacKeys=false;
   var a=await Make(false);
   var b=await Make(true);
   var c=await Make(false);
   if(integrated){
    await Task.Delay(1700);
    Check(windows.All(h=>GetPropW(h,DisplayFlag)!=0&&(GetWindowLongW(h,-20)&0x80)==0),"Stage Manager tag on ordinary windows");
   }
   var original=FrameState.Read(a.h);var secondary=FrameState.Read(b.h);
   var left=original.Full;var right=secondary.Full;
   result.Add("displays "+left+" and "+right);
   Check(left!=right,"independent displays");
   Check(FocusStillHere(a.h,a.h,c.h,left,left)&&FocusStillHere(a.h,c.h,c.h,left,left),"focus follows allowed handoff");
   Check(!FocusStillHere(a.h,b.h,c.h,right,left)&&!FocusStillHere(a.h,b.h,c.h,left,left)&&!FocusStillHere(0,c.h,c.h,left,left),"no stale focus after a switch");
   var desktopBefore=new SpaceApi().Current;
   bool OtherUnchanged()=>secondary.Valid()&&BoundsOf(b.h)==secondary.Original&&GetWindowLongW(b.h,-16)==secondary.OriginalStyle&&IsWindowVisible(b.h)&&!IsIconic(b.h);
   await ExerciseLayouts(original,ReadOutput(Forms.Screen.FromHandle(b.h)),OtherUnchanged,result);
   var light=new Signal{H=a.h,Pid=a.pid};
   try{
    LocateLight(light,VisibleFrame(a.h),false,Environment.TickCount64);
    Check(light.Position.Width>=64&&light.Position.Height>=22,"light placement");
    Check(light.Frame.Contains(light.Position),"normal lights inside");
    LocateLight(light,new Drawing.Rectangle(145,187,610,412),false,Environment.TickCount64);
    Check(light.Frame.Contains(light.Position)&&light.Position.Y>=193,"custom lights inside");
    LocateLight(light,left,true,Environment.TickCount64);
    Check(light.Frame.Contains(light.Position)&&light.HoverOnly,"fullscreen lights inside");
    var row=new StackPanel{Background=B("#FFFDFD")};
    foreach(bool on in new[]{false,true}){
     var face=LightFace(on,on,on,i=>{});face.Width=64;face.Height=22;face.Margin=new(6);
     row.Children.Add(face);
    }
    var w=Float(94,true);w.Content=row;Render("buttons",w);w.Close();
   }finally{light.Dispose();}
   result.Add($"before {BoundsOf(a.h)} cloaked={Cloaked(a.h)} target={AppWindow(a.h,a.pid)} frame={FrameState.Read(a.h).Full}");
   var originalDesktops=new SpaceApi().List();
   Check(await EnterLocal(a.h,a.pid),"green full");
   Check(Fits(localFrames[0])&&OtherUnchanged(),"other untouched on entry");
   var screenA=ReadOutput(Forms.Screen.FromHandle(a.h));var screenB=ReadOutput(Forms.Screen.FromHandle(b.h));
   var visiting=localFrames[0];
   Check(await MoveFullWindow(visiting,screenB)&&Fits(visiting)&&visiting.Full==right&&OtherUnchanged()&&
    spaceOutputs.SequenceEqual(new[]{right}),"move live full screen without moving neighbor");
   Check(SetWindowPos(a.h,0,left.X,left.Y,left.Width,left.Height,0x14),"external screen move");
   await DesktopSlide.NextFrame();
   await CheckDisplayTopology();
   Check(Fits(visiting)&&visiting.Full==left&&OtherUnchanged()&&spaceOutputs.SequenceEqual(new[]{left}),"follow external move and migrate key routes");
   Check(!await Task.Run(()=>Arrow(right,37)),"Windows editing on empty screen");
   slideTiming=integrated;
   Check(await Task.Run(()=>Arrow(left,37,true)),"Windows Ctrl Left routed with autorepeat");
   Check(await Until(()=>!cycling&&StoragePresent(localFrames[0]),1900)&&OtherUnchanged(),"desktop left / untouched right");
   var parked=localFrames[0];
   Check(parked.ParkOrigin==desktopBefore,"departure desktop captured");
   parked.HomeDesk=Guid.NewGuid();
   var probeApi=new SpaceApi();
   Check(RepairSpaceHomes(probeApi,desktopBefore)&&parked.HomeDesk==desktopBefore&&StoragePresent(parked)&&OtherUnchanged(),
    "automatic home repair keeps other screen untouched");
   SaveLocal();
   Check(DockTarget(parked.H,desktopBefore)==parked&&spaceOutputs.Contains(left),"repaired window reachable from Dock and arrows");
   Check(!await CycleLocal(right,1)&&StoragePresent(localFrames[0])&&OtherUnchanged(),"empty side does not borrow");
   Check(await Task.Run(()=>Arrow(left,39)),"Windows Ctrl Right from ordinary desktop");
   Check(await Until(()=>!cycling&&Fits(localFrames[0]),1900)&&OtherUnchanged(),"resume / untouched right");
   slideTiming=false;
   Check(await Task.Run(()=>Arrow(left,37)&&Arrow(left,39)),"fast opposite directions");
   await Task.Delay(110);
   Check(await Until(()=>!cycling&&Fits(localFrames[0]),2300)&&OtherUnchanged(),"rapid roundtrip");
   pref.MacKeys=true;
   Check(await Task.Run(()=>Arrow(left,37))&&await Until(()=>!cycling&&StoragePresent(localFrames[0]),1900),"Mac Ctrl Left");
   Check(await Task.Run(()=>Arrow(left,39))&&await Until(()=>!cycling&&Fits(localFrames[0]),1900),"Mac Ctrl Right");
   pref.MacKeys=false;
   Check(await EnterLocal(c.h,c.pid)&&StoragePresent(localFrames[0])&&Fits(localFrames[1])&&OtherUnchanged(),"two on one screen");
   // Simulate a modal dialog on the outgoing window. Only disable our test HWND.
   Check(GetWindowThreadProcessId(c.h,out int owner)!=0&&owner==c.pid,"modal test ownership");
   EnableWindow(c.h,false);
   try{
    Check(!await CycleLocal(left,-1)&&StoragePresent(localFrames[0])&&Fits(localFrames[1])&&OtherUnchanged(),"busy window preserves both spaces");
   }finally{if(GetWindowThreadProcessId(c.h,out owner)!=0&&owner==c.pid)EnableWindow(c.h,true);}
   slideTiming=integrated;
   Check(await CycleLocal(left,-1)&&Fits(localFrames[0])&&StoragePresent(localFrames[1])&&OtherUnchanged(),"previous same screen");
   Check(await EnterLocal(b.h,b.pid)&&Fits(localFrames[0])&&Fits(localFrames[2]),"two screens fullscreen");
   if(integrated){
    // Use an independent, tagged test process as a shortcut-launched app.
    var extra=await Make(false);
    var target=FrameState.Read(extra.h);
    var caller=GetForegroundWindow();
    try{
     WatchAppActivation(true,extra.pid);
     Check(appForegroundHook!=0,"activation hook ready");
     Check(!OrdinaryActivation(a.h,a.pid),"activation ignores managed full screen");
     Check(target.Valid()&&SetForegroundWindow(extra.h),"activation test foreground");
     Check(await Until(()=>!spaceBusy&&StoragePresent(localFrames[0]),2100),"activation returns to desktop");
     Check(GetForegroundWindow()==extra.h&&SameFrame(target.Original,BoundsOf(extra.h))&&
       Fits(localFrames[2])&&StoragePresent(localFrames[1])&&new SpaceApi().Current==desktopBefore,
       "activation preserves caller, other screen and Windows desktop");
    }finally{
     WatchAppActivation(false);
     if(GetForegroundWindow()==extra.h&&caller!=0)SetForegroundWindow(caller);
     if(target.Valid())PostMessageW(extra.h,16,0,0);
    }
    slideTiming=false;
    Check(await CycleLocal(left,1,localFrames[0],true)&&Fits(localFrames[0])&&Fits(localFrames[2]),"activation resumes full screen");
    slideTiming=integrated;
   }
   var snap=BoundsOf(b.h);var style=GetWindowLongW(b.h,-16);
   Check(await CycleLocal(left,1)&&StoragePresent(localFrames[0])&&Fits(localFrames[1])&&Fits(localFrames[2])&&BoundsOf(b.h)==snap&&style==GetWindowLongW(b.h,-16),"cycle primary keeps secondary full");
   slideTiming=integrated;
   Check(await Task.Run(()=>Arrow(right,37))&&await Until(()=>!cycling&&StoragePresent(localFrames[2]),1900)&&Fits(localFrames[1])&&StoragePresent(localFrames[0]),"Ctrl Left on secondary keeps primary full");
   Check(await Task.Run(()=>Arrow(right,39))&&await Until(()=>!cycling&&Fits(localFrames[2]),1900)&&Fits(localFrames[1]),"Ctrl Right resumes secondary");
   slideTiming=false;
   result.AddRange(slideProbes);
   if(integrated)Check(slideProbes.Count==6,"dual-screen panoramas including parked targets");
   await CheckSpaceStrip(left,right,result);
   Check(new SpaceApi().Current==desktopBefore,"Windows desktop unchanged");
   Check(await ReturnLocal(localFrames[2]),"exit secondary");
   await Task.Delay(130);
   Check(OtherUnchanged(),"secondary restored");
   Check(await ReturnLocal(localFrames[1])&&await ReturnLocal(localFrames[0]),"restore active and parked");
   await Task.Delay(130);
   Check(SameFrame(BoundsOf(a.h),original.Original)&&GetWindowLongW(a.h,-16)==original.OriginalStyle&&OtherUnchanged()&&localFrames.Count==0,"exact restore");
   Check(await Until(()=>new SpaceApi().List().SequenceEqual(originalDesktops),2200),"no leftover storage desktops");
   Check(windows.All(h=>GetPropW(h,DisplayFlag)==0&&GetPropW(h,ParkedFlag)==0)&&dockMarkers.Count==0,"all tags cleared");
   Check(!await Task.Run(()=>Arrow(left,37)||Arrow(right,39)),"Windows text arrows restored");
   // Only send window commands to our own temporary process.
   Check(GetWindowThreadProcessId(c.h,out var childPid)!=0&&childPid==c.pid,"command target");
   Check(WindowCommand(c.h,1)&&await Until(()=>IsIconic(c.h)),"yellow minimizes");
   Check(GetWindowThreadProcessId(c.h,out childPid)!=0&&childPid==c.pid&&WindowCommand(c.h,0)&&await Until(()=>!IsWindow(c.h)),"red requests close");
   Check(GetWindowThreadProcessId(a.h,out var customPid)!=0&&customPid==a.pid,"custom target");
   SetWindowLongW(a.h,-16,GetWindowLongW(a.h,-16)&~0x80000);
   Check(LightTarget(a.h,false)&&(GetWindowLongW(a.h,-16)&0x80000)==0,"custom frame lights");
   Check(WindowCommand(a.h,1)&&await Until(()=>IsIconic(a.h)),"custom yellow");
   Check(GetWindowThreadProcessId(a.h,out customPid)!=0&&customPid==a.pid&&WindowCommand(a.h,0)&&await Until(()=>!IsWindow(a.h)),"custom red");
   result.Add("display checks OK");
  }catch(Exception e){
   result.Add(e.ToString());
   foreach(var f in localFrames)result.Add($"iconic={IsIconic(f.H)} cloaked={Cloaked(f.H)} actual={BoundsOf(f.H)} screen={Forms.Screen.FromHandle(f.H).Bounds} want={f.Full}");
  }finally{
   foreach(var h in windows)if(GetWindowThreadProcessId(h,out int id)!=0&&processes.Any(p=>p.Id==id&&!p.HasExited))PostMessageW(h,16,0,0);
   foreach(var p in processes)p.Dispose();
   if(localFrames.Count>0){await Task.Delay(440);foreach(var f in localFrames)ReleaseStorage(f);}
   File.WriteAllLines(Path.Combine(AppContext.BaseDirectory,"display-test.txt"),result);
   Shutdown();
  }
 }
}
