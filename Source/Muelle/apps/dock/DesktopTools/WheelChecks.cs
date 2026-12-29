partial class Tools {
 async Task CheckWheel(){
  var results=new List<string>();
  void Check(bool ok,string name){results.Add(name+" "+ok);if(!ok)throw new InvalidOperationException(name);}
  var events=new List<(int delta,int msg,int mods,int xy)>();
  try{
   using var sink=new HwndSource(new HwndSourceParameters("Muelle.WheelReceiver"){WindowStyle=unchecked((int)0x80000000),ExtendedWindowStyle=0x80,Width=20,Height=20});
   sink.AddHook((nint h,int msg,nint wp,nint lp,ref bool handled)=>{
    if(msg is 0x20A or 0x20E){events.Add(((int)wp>>16,msg,(int)wp&65535,(int)lp));handled=true;}return 0;
   });
   pref=new Prefs();InstallKeyHook();UpdateHooks();
   var original=keyDispatcher;var hook=mouseHook;var target=sink.Handle;
   Check(hook!=0&&keyHook!=0,"installed");
   async Task Pulse(int n,int expected,bool mac,int msg=0x20a,int mods=0){
    events.Clear();
    int coords=unchecked((245<<16)|(-118&65535));
    bool handled=await keyDispatcher.InvokeAsync(()=>RouteWheel(target,msg,n,mods,coords));
    if(!handled)PostWheel(target,msg,n,mods,coords);
    await Until(()=>events.Count>0);
    Check(handled==mac&&events.Count==1&&events.Single()==(expected,msg,mods,coords),$"{n} => {expected} mods={mods} exactly once");
   }
   await Pulse(120,120,false);
   var watch=Stopwatch.StartNew();SwitchLayout();watch.Stop();
   results.Add($"switch {watch.Elapsed.TotalMilliseconds:F2}ms");
   await Pulse(120,-120,true);await Pulse(-120,120,true);await Pulse(28,-28,true);await Pulse(120,-120,true,0x20e);
   await Pulse(120,120,false,0x20a,8);
   SwitchLayout();await Pulse(-120,-120,false);
   for(int i=0;i<12;i++)SwitchLayout();
   Check(keyDispatcher==original&&mouseHook==hook&&!pref.MacKeys,"same hooks");
   results.Add("wheel checks OK");
  }catch(Exception e){results.Add(e.ToString());}
  finally{
   ReleaseHooks();
   File.WriteAllLines(Path.Combine(AppContext.BaseDirectory,"wheel-test.txt"),results);Shutdown();
  }
 }
 async Task WheelPage(){
  var result=new List<string>();void Check(bool ok,string name){result.Add(name+" "+ok);if(!ok)throw new InvalidOperationException(name);}
  var dir=AppContext.BaseDirectory;
  var path=Path.Combine(dir,"Blank-"+Guid.NewGuid().ToString("N"));
  var page=Path.Combine(dir,"wheel.html");
  File.WriteAllText(page,"<!doctype html><meta charset=utf-8><title>ScrollTest0</title><style>body{background:linear-gradient(#7cb4ef,#457ac7);height:4500px;color:white;font:20px system-ui;padding:50px}</style>滚动方向测试<script>onscroll=()=>document.title='ScrollTest'+Math.round(window.scrollY)</script>");
  var web=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Google","Chrome","Application","chrome.exe");
  var info=new ProcessStartInfo(web){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden};
  foreach(var a in new[]{"--user-data-dir="+path,"--window-position=220,160","--window-size=768,525","--no-first-run","--no-default-browser-check","--disable-background-networking","--disable-component-update","--disable-sync","--disable-extensions","--new-window",new Uri(page).AbsoluteUri})info.ArgumentList.Add(a);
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
   SetWindowPos(h,-1,220,160,768,525,0x50);await Task.Delay(400);
   var frame=BoundsOf(h);
   result.Add($"frame {frame} visible={IsWindowVisible(h)} cloaked={Cloaked(h)}");
   int x=frame.Left+frame.Width/2,y=frame.Top+frame.Height/2;
   var pt=new Drawing.Point(x,y);
   if(GetAncestor(WindowFromPoint(pt),2)!=h)SetWindowPos(h,-1,0,0,0,0,0x13);
   result.Add($"class={ClassOf(WindowFromPoint(pt))}");
   Check(await Until(()=>GetAncestor(WindowFromPoint(pt),2)==h,1250),"test window visible");
   int Offset(){
    if(GetWindowThreadProcessId(h,out var owner)==0||owner!=host.Id)return -1;
    var title=new StringBuilder(90);GetWindowTextW(h,title,90);string t=title.ToString();
    if(!t.StartsWith("ScrollTest"))return -1;
    return int.TryParse(new string(t.Skip(10).TakeWhile(char.IsDigit).ToArray()),out int val)?val:-1;
   }
   Check(await Until(()=>Offset()==0,1600),"start at top");
   pref=new Prefs();InstallKeyHook();UpdateHooks();SwitchLayout();
   async Task Scroll(int delta){
    var ptr=Marshal.AllocHGlobal(32);
    try{
     Marshal.WriteInt32(ptr,0,x);Marshal.WriteInt32(ptr,4,y);Marshal.WriteInt32(ptr,8,delta<<16);
     Check(await keyDispatcher.InvokeAsync(()=>GetAncestor(WindowFromPoint(pt),2)==h&&WheelAction(0,0x20a,ptr)==1),"delivered to test page");
    }finally{Marshal.FreeHGlobal(ptr);}
   }
   await Scroll(120);await Task.Delay(420);int moved=Offset();
   result.Add($"chrome hit {ClassOf(WindowFromPoint(pt))} offset={moved}");
   Check(moved>0,"Mac wheel up scrolls down");
   await Scroll(-120);Check(await Until(()=>Offset()<moved&&Offset()>=0,1500),"Mac wheel down scrolls up");
   var shot=await Task.Run(()=>WindowPicture(h,host.Id));
   Check(shot.PixelWidth>=500&&shot.PixelHeight>=340,"Chrome capture");
   result.Add("browser wheel OK");
  }catch(Exception e){result.Add(e.ToString());}
  finally{
   ReleaseHooks();
   if(h!=0&&GetWindowThreadProcessId(h,out int id)!=0&&id==host.Id&&!host.HasExited)PostMessageW(h,16,0,0);
   await Task.Delay(430);
   File.WriteAllLines(Path.Combine(dir,"wheel-page.txt"),result);
   Shutdown();
  }
 }
}
