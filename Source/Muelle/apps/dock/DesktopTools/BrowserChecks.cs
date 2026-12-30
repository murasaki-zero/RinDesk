partial class Tools {
 bool browserProbe;
 int slideCount,pairedSlides;
 readonly List<string> slideProbes=new();
 async Task BrowserChecks(){
  var result=new List<string>();void Check(bool ok,string name){result.Add(name+" "+ok);if(!ok)throw new InvalidOperationException(name);}
  var dir=AppContext.BaseDirectory;
  var path=Path.Combine(dir,"Blank-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(Path.Combine(path,"Default"));
  File.WriteAllText(Path.Combine(path,"Default","Preferences"),
   """{"vertical_tabs":{"enabled":true,"collapsed_state":true,"enabled_first_time":true}}""");
  pref.KeepBrowserTabs=true;
  var page=Path.Combine(dir,"solid.html");
  File.WriteAllText(page,"<!doctype html><meta charset=utf-8><title>Muelle Full Screen Check</title><style>html,body{background:#194b78;margin:0;height:100%}</style>");
  var web=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Google","Chrome","Application","chrome.exe");
  var info=new ProcessStartInfo(web){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden};
  foreach(var a in new[]{"--user-data-dir="+path,"--window-position=220,160","--window-size=768,525","--no-first-run","--no-default-browser-check","--disable-background-networking","--disable-component-update","--disable-sync","--disable-extensions","--disable-backgrounding-occluded-windows","--new-window",new Uri(page).AbsoluteUri})info.ArgumentList.Add(a);
  nint h=0;
  using var host=Process.Start(info);
  try{
   var api=new SpaceApi();var start=api.Current;var before=api.List();
   await Until(()=>{
    EnumWindows((w,_)=>{
     if(GetWindowThreadProcessId(w,out int pid)==0||pid!=host.Id||ClassOf(w)!="Chrome_WidgetWin_1"||BoundsOf(w).Width<300||GetWindow(w,4)!=0)return true;
     h=w;return false;
    },0);
    return h!=0;
   },8200);
   Check(h!=0&&GetWindowThreadProcessId(h,out int p)!=0&&p==host.Id,"isolated process");
   Check(SetPropW(h,DisplayFlag,host.Id),"test isolation");
   if(!IsWindowVisible(h))ShowWindowAsync(h,4);
   await Task.Delay(950);
   var origin=FrameState.Read(h);var output=origin.Full;
   Check(api.CanMove(h)&&api.Locate(h)==start,"movable browser");
   Check(await EnterLocal(h),"browser toggle");
   var f=localFrames.Single();
   await Task.Delay(550);
   Check(!f.BrowserFull&&BrowserFilled(f),"window fills display without native F11");
   var first=ReadOutput(Forms.Screen.FromHandle(h));
   var other=CurrentOutputs().FirstOrDefault(o=>o.Bounds!=first.Bounds);
   if(!other.Bounds.IsEmpty){
    Check(await MoveFullWindow(f,other)&&BrowserFilled(f)&&f.Full==other.Bounds,"move browser to second screen");
    Check(await MoveFullWindow(f,first)&&BrowserFilled(f)&&f.Full==first.Bounds,"return browser to first screen");
   }
   result.Add("full bounds "+BoundsOf(h));
   await Task.Delay(1500);
   var hit=GetAncestor(WindowFromPoint(new Drawing.Point(output.Left+230,output.Top+12)),2);
   var side=GetAncestor(WindowFromPoint(new Drawing.Point(output.Left+48,output.Top+212)),2);
   result.Add($"top exposed={hit==h} left exposed={side==h}");
   var tabs=await Task.Run(()=>{
    var root=System.Windows.Automation.AutomationElement.FromHandle(h);
    var items=root.FindAll(System.Windows.Automation.TreeScope.Descendants,
     new System.Windows.Automation.PropertyCondition(System.Windows.Automation.AutomationElement.ControlTypeProperty,System.Windows.Automation.ControlType.TabItem));
    return items.Cast<System.Windows.Automation.AutomationElement>().Select(t=>t.Current.BoundingRectangle).ToArray();
   });
   Check(tabs.Any(t=>!t.IsEmpty&&t.Width>0&&t.Height>0&&t.Left>=output.Left&&t.Left<output.Left+96&&t.Top>output.Top+55),"vertical tab on left edge");
   Check(f.Valid()&&Fits(f),"settled browser bounds");
   // Sample only the isolated test window, without activating it.
   bool raised=!DisplaySlide.ReadReference(h,output)&&SetWindowPos(h,-1,0,0,0,0,0x13);
   try{Check(await Until(()=>DisplaySlide.ReadReference(h,output),1200),"test reference");}
   finally{if(raised&&f.Valid())SetWindowPos(h,-2,0,0,0,0,0x13);}
   result.Add($"reference {DisplaySlide.TestColor:X}");
   Check(await CycleLocal(output,-1),"depart");
   await Task.Delay(240);
   Check(api.Current==start&&StoragePresent(f)&&Cloaked(h)&&!IsIconic(h),"other desktop, not minimized");
   result.Add("parked style "+GetWindowLongW(h,-16).ToString("X")+" rect "+BoundsOf(h));
   Check(await CycleLocal(output,1),"return");
   await Task.Delay(250);
   Check(api.Current==start&&api.Locate(h)==start&&BrowserFilled(f)&&!f.BrowserFull,"window mode retained");
   result.Add("composited steps "+slideCount);
   result.AddRange(slideProbes);
   slideProbes.Clear();
   browserProbe=false;slideTiming=true;
   Check(await CycleLocal(output,-1)&&await CycleLocal(output,1)&&BrowserFilled(f),"production motion without pixel readback");
   slideTiming=false;
   result.AddRange(slideProbes);
   var restored=await ReturnLocal(f);
   if(!restored)result.Add($"F11 restore state enabled={IsWindowEnabled(h)} foreground={GetForegroundWindow()==h} tagged={Tagged(f)} filled={BrowserFilled(f)} visible={IsWindowVisible(h)} iconic={IsIconic(h)} pending keys={Down(16)||Down(17)||Down(18)||Down(91)||Down(92)}");
   Check(restored,"leave full screen");
   await Task.Delay(410);
   Check(!Tagged(f)&&SameFrame(BoundsOf(h),origin.Original)&&(GetWindowLongW(h,-16)&0xc00000)!=0,"original placement and browser chrome restored");
   Check(api.List().SequenceEqual(before),"desktop list restored");
   pref.KeepBrowserTabs=false;
   if(origin.Valid())SetForegroundWindow(h);
   await Task.Delay(250);
   Check(await EnterLocal(h)&&localFrames.Single().BrowserFull,"optional native F11");
   Check(await BrowserMode(localFrames.Single(),false),"browser own F11 exit");
   DetectBrowserExit();
   Check(localFrames.Count==0&&!Tagged(origin),"native exit returns stage ownership");
   Check(pairedSlides==2,"both panes move together in both directions");
   result.Add("browser checks OK");
  }catch(Exception e){result.Add(e.ToString());}
  finally{
   if(h!=0&&GetWindowThreadProcessId(h,out int id)!=0&&id==host.Id&&!host.HasExited)PostMessageW(h,16,0,0);
   await Task.Delay(550);
   foreach(var f in localFrames)ReleaseStorage(f);
   File.WriteAllLines(Path.Combine(dir,"browser-test.txt"),result);
   Shutdown();
  }
 }
}
