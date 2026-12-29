partial class Tools {
 // Only the window and desktops created by an explicit toggle are tracked.
 // Do not retain process names, titles, or document contents.
 sealed class Space {
  public Guid From{get;set;}
  public Guid Own{get;set;}
  public FrameState Frame{get;set;}
  public bool NativeFull{get;set;}
 }
 static readonly JsonSerializerOptions SpaceOptions=new(){IncludeFields=true};
 string SpaceFile=>Path.Combine(Home,"full-screen.json");
 readonly List<Space> spaces=new();
 DispatcherTimer spaceTimer;
 bool spaceBusy;
 static async Task<bool> Until(Func<bool> read,int limit=1100){
  var begin=Environment.TickCount64;
  do{
   try{if(read())return true;}catch(COMException){}
   await Task.Delay(65);
  }while(Environment.TickCount64-begin<limit);
  return false;
 }
 void SaveSpaces(){
  if(test)return;
  if(spaces.Count==0){File.Delete(SpaceFile);spaceTimer?.Stop();return;}
  File.WriteAllText(SpaceFile+".tmp",JsonSerializer.Serialize(spaces,SpaceOptions));
  File.Move(SpaceFile+".tmp",SpaceFile,true);
  spaceTimer?.Start();
 }
 void StartSpaces(){
  spaceTimer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(1650)};
  spaceTimer.Tick+=(_,_)=>CheckClosed();
  if(!File.Exists(SpaceFile))return;
  try{
   var stored=JsonSerializer.Deserialize<Space[]>(File.ReadAllText(SpaceFile),SpaceOptions);
   if(stored!=null)foreach(var slot in stored){
    if(slot?.Frame==null||slot.Own==Guid.Empty||slot.From==Guid.Empty||slot.From==slot.Own
      ||slot.Frame.Place.size!=Marshal.SizeOf<Placement>()||!slot.Frame.Valid())continue;
    spaces.Add(slot);
   }
   SaveSpaces();
  }catch{}
 }
 static bool UsableDesktop(){
  var h=GetForegroundWindow();if(h==0)return false;
  return ClassOf(h) is not ("Windows.UI.Core.CoreWindow" or "LockScreenInputOcclusionFrame");
 }
 async void CheckClosed(){
  if(spaceBusy||spaces.Count==0)return;
  var ended=spaces.FirstOrDefault(t=>!IsWindow(t.Frame.H));
  if(ended==null||!UsableDesktop())return;
  spaceBusy=true;
  try{
   var api=new SpaceApi();
   var ids=api.List();
   if(ids.Contains(ended.Own)&&ids.Contains(ended.From)&&!api.Occupied(ended.Own)){
    if(api.Current==ended.Own){
     api.Switch(ended.From);await Until(()=>api.Current==ended.From);
    }
    api.RemoveEmpty(ended.Own,ended.From);
   }
   spaces.Remove(ended);SaveSpaces();
  }catch{spaces.Remove(ended);try{SaveSpaces();}catch{}}
  finally{spaceBusy=false;}
 }
 static int IndexOf(Guid[] ids,Guid id)=>Array.IndexOf(ids,id)+1;
 async Task<bool> Leave(SpaceApi api,Space t,bool follow){
  var f=t.Frame;
  var ids=api.List();
  if(f.Valid()){
    if(!IsWindowVisible(f.H)||IsHungAppWindow(f.H))return false;
    var where=api.Locate(f.H);
    if(!ids.Contains(where))return false;
    bool back=where==t.Own&&ids.Contains(t.From);
    if(back){
     api.Move(f.H,t.From);
     if(!await Until(()=>api.Locate(f.H)==t.From))return false;
     where=t.From;
    }
    // If the user has moved it manually, honour that choice.
    if(follow&&api.Current==t.Own&&where!=t.Own&&ids.Contains(where)){
      api.Switch(where);
      if(!await Until(()=>api.Current==where))return false;
    }
    if(!t.NativeFull&&!f.Unfill())return false;
    if(!t.NativeFull&&f.Place.show==3&&!await Until(()=>IsZoomed(f.H),600))return false;
    if(follow&&api.Current==where)SetForegroundWindow(f.H);
  }
  // Never remove a user's original space, a different space, or an occupied space.
  if(ids.Contains(t.Own)&&ids.Contains(t.From)&&api.Current!=t.Own){
   await Task.Delay(240);
   try{api.RemoveEmpty(t.Own,t.From);}catch(COMException){}
  }
  spaces.Remove(t);SaveSpaces();
  return true;
 }
 async Task Enter(SpaceApi api,nint h){
  if(!AppWindow(h)){Note("请先选中一个普通应用窗口");return;}
  var initial=api.Current;
  var ids=api.List();
  if(!ids.Contains(initial)||api.Locate(h)!=initial||!api.CanMove(h)){
    Note("此窗口已固定或不支持跨桌面移动");return;
  }
  var f=FrameState.Read(h);
  var same=SameFrame(f.Original,f.Full)&&f.Place.show!=3;
  if(!same&&(f.OriginalStyle&0x40000)==0&&(f.OriginalStyle&0x10000)==0){
    Note("固定尺寸窗口不适合全屏");return;
  }
  if(GetForegroundWindow()!=h||!f.Valid())return;
  var added=api.Create();
  if(added==Guid.Empty||ids.Contains(added))throw new InvalidOperationException();
  var t=new Space{From=initial,Own=added,Frame=f,NativeFull=same};
  spaces.Add(t);
  try{
   SaveSpaces();
   if(!f.Valid()||api.Current!=initial||GetForegroundWindow()!=h)throw new InvalidOperationException();
   api.Move(h,added);
   if(!await Until(()=>api.Locate(h)==added))throw new InvalidOperationException();
   if(api.Current!=initial&&api.Current!=added)throw new InvalidOperationException();
   api.Switch(added);
   if(!await Until(()=>api.Current==added&&api.Locate(h)==added))throw new InvalidOperationException();
   await Task.Delay(130);
   if(!f.Valid()||api.Current!=added)throw new InvalidOperationException();
   if(!same){
    f.Decorated=true;SaveSpaces();f.Fill();
    await Task.Delay(220);
    if(!f.Valid()||!SameFrame(BoundsOf(h),f.Full)||!IsWindowVisible(h))throw new InvalidOperationException();
   }
   if(api.Current==added){
    SetForegroundWindow(h);
    Note($"全屏桌面  {IndexOf(api.List(),added)}    ·    "+(pref.MacKeys?"Ctrl + ← / →":"Win + Ctrl + ← / →"));
   }
  }catch{
   try{
    if(await Leave(api,t,true)){Note("窗口不支持独立全屏，已撤销本次操作");return;}
   }catch{}
   Note("全屏未完成，请在桌面设置中点「恢复窗口」");
  }
 }
 async void ToggleNativeSpace(){
  if(spaceBusy||selection!=null||!UsableDesktop())return;
  var h=GetForegroundWindow();spaceBusy=true;
  try{
   var api=new SpaceApi();
   var t=spaces.FirstOrDefault(s=>s.Frame.H==h&&s.Frame.Valid());
   if(t==null&&!AppWindow(h))t=spaces.FirstOrDefault(s=>s.Own==api.Current&&s.Frame.Valid());
   if(t==null){await Enter(api,h);return;}
   bool returned=await Leave(api,t,true);
   Note(returned?"已退出独立全屏":"窗口暂时无法恢复，请稍后再试");
  }catch(PlatformNotSupportedException){Note("当前系统版本暂不支持独立全屏");}
   catch{Note("此窗口无法切换，请检查权限和桌面状态");}
  finally{spaceBusy=false;}
 }
 async void RestoreSpaces(){
  if(spaceBusy)return;
  CloseSheet();spaceBusy=true;
  try{
   if(spaces.Count+localFrames.Count==0){Note("没有待恢复的全屏窗口");return;}
   foreach(var f in localFrames.ToArray().Reverse())await ReturnLocal(f);
   if(spaces.Count==0){Note(localFrames.Count==0?"已恢复全屏窗口":"仍有窗口无法恢复，请检查应用是否响应");return;}
   var api=new SpaceApi();
   foreach(var t in spaces.ToArray().Reverse()){
    try{await Leave(api,t,true);}catch{}
   }
   Note(spaces.Count+localFrames.Count==0?"已恢复全屏窗口":"仍有窗口无法恢复，请检查应用是否响应");
  }catch{Note("暂时无法连接到虚拟桌面");}
  finally{spaceBusy=false;}
 }
}
