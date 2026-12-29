partial class Tools {
 [DllImport("user32")]static extern bool PostMessageW(nint h,int msg,nint w,nint l);
 void TestHost(string token,bool zoom,bool isolate=false,bool tagged=false){
  var w=new Window{Width=560,Height=350,Left=105,Top=138,ShowInTaskbar=true,ShowActivated=false,Opacity=0,Title="Muelle temporary window "+token};
  if(zoom){w.Left=Forms.Screen.AllScreens.Last().WorkingArea.Left+200;}
  if(tagged)w.SourceInitialized+=(_,_)=>SetPropW(Handle(w),DisplayFlag,Environment.ProcessId);
  if(isolate){
   // Keep non-activating test windows out of the live Stage Manager catalog.
   w.SourceInitialized+=(_,_)=>{var h=Handle(w);SetWindowLongW(h,-20,(GetWindowLongW(h,-20)|0x80)&~0x40000);};
  }
  w.Closed+=(_,_)=>Shutdown();w.Show();
  Later(28000,()=>Shutdown());
 }
 async Task Exercise(bool zoom=false){
  string token=Guid.NewGuid().ToString("N");
  var result=new List<string>();void Check(bool condition,string title){result.Add(title+" "+condition);if(!condition)throw new InvalidOperationException(title);}
  SpaceApi api=null;Guid initial=Guid.Empty,created=Guid.Empty;Guid[] ids=null;FrameState frame=null;nint h=0;
  using var host=Process.Start(new ProcessStartInfo(Environment.ProcessPath,(zoom?"--space-max-target ":"--space-target ")+token){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden});
  try{
   api=new SpaceApi();initial=api.Current;ids=api.List();
   Check(ids.Contains(initial),"source");
   for(int i=0;i<55;i++){await Task.Delay(100);h=FindWindowW(null,"Muelle temporary window "+token);if(h!=0)break;}
   GetWindowThreadProcessId(h,out var pid);
   Check(pid==host.Id&&h!=0,"test window");
   if(!IsWindowVisible(h))ShowWindowAsync(h,4);await Task.Delay(780);
   if(zoom){if(!IsZoomed(h)){var pos=FrameState.Read(h).Place; pos.show=3;SetWindowPlacement(h,ref pos);await Task.Delay(340);}Check(IsZoomed(h),"maximized");}
   result.Add("visible "+IsWindowVisible(h)+" ex "+GetWindowLongW(h,-20).ToString("X")+" area "+BoundsOf(h));Check(AppWindow(h,host.Id),"eligible");Check(api.Locate(h)==initial,"initial window");Check(api.CanMove(h),"movable");
   frame=FrameState.Read(h);result.Add("show="+frame.Place.show+" flags="+frame.Place.flags+" normal "+frame.Place.normal.l+","+frame.Place.normal.t);
   var fs=JsonSerializer.Deserialize<FrameState>(JsonSerializer.Serialize(frame,Fields),Fields);
   Check(fs.Valid()&&fs.Full==frame.Full&&fs.Place.normal.l==frame.Place.normal.l,"rollback record");
   created=api.Create();result.Add("test id "+created);
   Check(created!=Guid.Empty&&!ids.Contains(created),"new desktop");
   await Task.Delay(250);Check(api.Current==initial,"no activation");
   result.Add("fresh occupied "+api.Occupied(created));
   api.Move(h,created);
   await Task.Delay(400);Check(api.Locate(h)==created,"moved");
   Check(api.Occupied(created)&&!api.RemoveEmpty(created,initial),"protected when occupied");
   frame.Fill();await Task.Delay(300);
   result.Add("bounds "+BoundsOf(h)+" expected "+frame.Full);
   Check(SameFrame(BoundsOf(h),frame.Full),"borderless");
   result.Add("before unfill "+api.Describe(created)+" visible "+IsWindowVisible(h));
   var step=new Space{From=initial,Own=created,Frame=frame};
   spaces.Add(step);
   Check(await Leave(api,step,false),"restore function");
   await Task.Delay(500);
   result.Add("after unfill visible "+IsWindowVisible(h)+" rect "+BoundsOf(h));
   if(api.Locate(h)!=initial)api.Move(h,initial);
   await Task.Delay(300);Check(api.Locate(h)==initial,"returned");Check(SameFrame(BoundsOf(h),frame.Original),"geometry restored");
  }catch(Exception e){result.Add(e.ToString());}
  finally{
   try{
    if(frame?.Valid()==true){if(frame.Decorated)frame.Unfill();if(api.Locate(h)==created&&created!=Guid.Empty)api.Move(h,initial);}
   }catch(Exception e){result.Add(e.Message);}
   if(!host.HasExited){if(h!=0&&GetWindowThreadProcessId(h,out int owner)!=0&&owner==host.Id)PostMessageW(h,16,0,0);await Task.WhenAny(host.WaitForExitAsync(),Task.Delay(1400));}
   try{
    if(created!=Guid.Empty&&!ids.Contains(created)&&api.List().Contains(created)&&api.Current!=created){
     await Task.Delay(250);
     result.Add("cleanup "+api.RemoveEmpty(created,initial));
    }
    if(ids!=null)result.Add("original list "+ids.SequenceEqual(api.List())+" original active "+(api.Current==initial));
   }catch(Exception e){result.Add(e.ToString());}
   File.WriteAllLines(Path.Combine(AppContext.BaseDirectory,zoom?"max-test.log":"space-test.log"),result);
   Shutdown();
  }
 }
 static readonly JsonSerializerOptions Fields=new(){IncludeFields=true};
}
