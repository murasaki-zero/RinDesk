partial class Tools {
 // Notification bodies are display-only. Only a registered AppsFolder identity can launch an app.
 [DllImport("kernel32",ExactSpelling=true)] static extern nint OpenProcess(uint access,bool inherit,int pid);
 [DllImport("kernel32",ExactSpelling=true)] static extern bool CloseHandle(nint h);
 [DllImport("kernel32",CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int GetApplicationUserModelId(nint h,ref uint len,StringBuilder id);
 [DllImport("kernel32",CharSet=CharSet.Unicode,ExactSpelling=true)] static extern bool QueryFullProcessImageNameW(nint h,uint flags,StringBuilder path,ref uint size);
 static bool ValidNoticeId(string id)=>!string.IsNullOrWhiteSpace(id)&&id.Length<=256&&id!="."&&id!=".."&&
   !id.Any(c=>char.IsControl(c)||"\\/:\"*?<>|".Contains(c));
 static bool SameNoticeId(string a,string b)=>!string.IsNullOrWhiteSpace(a)&&string.Equals(a,b,StringComparison.OrdinalIgnoreCase);
 static (bool found,string exe) RegisteredNoticeApp(string id,bool launch){
  if(!ValidNoticeId(id))return default;
  object app=null,folder=null,item=null;
  try{
   app=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
   folder=((dynamic)app).NameSpace("shell:AppsFolder");
   item=((dynamic)folder).ParseName(id);
   if(item==null||!SameNoticeId((string)((dynamic)item).ExtendedProperty("System.AppUserModel.ID"),id))return default;
   if(launch){((dynamic)item).InvokeVerb();return(true,null);}
   return(true,((dynamic)item).ExtendedProperty("System.Link.TargetParsingPath") as string);
  }catch{return default;}
  finally{foreach(var o in new[]{item,folder,app})if(o!=null&&Marshal.IsComObject(o))Marshal.ReleaseComObject(o);}
 }
 static (string id,string exe) NoticeProcess(int pid){
  var h=OpenProcess(0x1000,false,pid);
  if(h==0)return default;
  try{
   uint n=512;var id=new StringBuilder((int)n);
   string key=GetApplicationUserModelId(h,ref n,id)==0?id.ToString():null;
   n=2048;var path=new StringBuilder((int)n);
   return(key,QueryFullProcessImageNameW(h,0,path,ref n)?path.ToString():null);
  }finally{CloseHandle(h);}
 }
 static (nint H,int Pid) FindNoticeWindow(string id,string label,string path,nint[] parked=null){
  var cache=new Dictionary<int,(string id,string exe)>();
  (nint H,int Pid) match=default;
  int best=0;
  EnumWindows((h,_)=>{
   if(!IsWindowVisible(h)||(GetWindowLongW(h,-20)&0x08000080)!=0||GetWindow(h,4)!=0||!IsWindowEnabled(h)||IsHungAppWindow(h))return true;
   if(Cloaked(h)&&parked?.Contains(h)!=true)return true;
   GetWindowThreadProcessId(h,out int pid);
   if(pid<5||pid==Environment.ProcessId)return true;
   if(!cache.TryGetValue(pid,out var meta))cache[pid]=meta=NoticeProcess(pid);
   int score=0;
   if(SameNoticeId(id,meta.id))score=30;
   else if(SameNoticeId(path,meta.exe))score=20;
   else if(!id.Contains('!')&&string.IsNullOrEmpty(path)&&!string.IsNullOrEmpty(meta.exe)){
    string name=Path.GetFileNameWithoutExtension(meta.exe);
    if(SameNoticeId(name,label)||SameNoticeId(name,id)||(label,name.ToLowerInvariant()) is
       ("飞书","feishu") or ("微信","wechat" or "weixin") or ("Google Chrome","chrome") or ("Microsoft Edge","msedge"))score=10;
   }
   if(score==0)return true;
   if(!IsIconic(h)&&!Cloaked(h))score++;
   if(score>best){best=score;match=(h,pid);}
   return best<31;
  },0);
  return match;
 }
 bool openingNotice;
 static bool NoticeFocusAllowed(nint original,nint foreground,nint target,uint stamp,uint now)=>
  foreground!=0&&original!=0&&(foreground==original||foreground==target||stamp!=0&&now==stamp);
 async Task<bool> FocusNoticeWindow(nint h,int pid,Func<bool> current,nint owner,uint input){
  bool StillWanted()=>current()&&h!=0&&GetWindowThreadProcessId(h,out int p)!=0&&p==pid&&
   IsWindowVisible(h)&&IsWindowEnabled(h)&&!IsHungAppWindow(h)&&
   NoticeFocusAllowed(owner,GetForegroundWindow(),h,input,InputStamp());
  if(!StillWanted())return false;
  var f=localFrames.FirstOrDefault(t=>t.H==h&&t.Parked&&t.Valid());
  if(f!=null){
   if(spaceBusy)return false;
   spaceBusy=true;
   try{
    var desk=ActiveDesk();
    if(!SameDesktop(f,desk))return false;
    var frames=localFrames.Where(t=>SameDesktop(t,desk)&&SameOutput(t,f.Full)).ToArray();
    if(!frames.Contains(f)||!await SelectLocal(frames,f,desk,0))return false;
   }
   finally{spaceBusy=false;}
  }
  if(!StillWanted()||Cloaked(h))return false;
  if(IsIconic(h)){
   // Restore without stealing activation while waiting for the remote app.
   ShowWindowAsync(h,4);
   if(!await Until(()=>!IsIconic(h),600))return false;
  }
  if(!StillWanted()||Cloaked(h))return false;
  if(GetForegroundWindow()!=h)SetForegroundWindow(h);
  return await Until(()=>{var active=GetForegroundWindow();GetWindowThreadProcessId(active,out int p);return p==pid;},390);
 }
 async Task OpenNotice(Window w,StackPanel items,Notice n,int generation){
  bool Current()=>panel==w&&w.IsVisible&&noticeBody==items&&generation==noticeGeneration;
  if(openingNotice||!Current())return;
  openingNotice=true;
  try{
   var owner=GetForegroundWindow();var input=InputStamp();
   string id=n.App?.AppUserModelId??n.Key;
   var parked=localFrames.Where(t=>t.Parked&&t.Valid()).Select(t=>t.H).ToArray();
   var target=await Task.Run(()=>FindNoticeWindow(id,id.Contains('!')?n.Source:"",null,parked));
   if(!Current())return;
   if(target.H==0&&!id.Contains('!')){
    var entry=await Task.Run(()=>RegisteredNoticeApp(id,false));
    if(!Current())return;
    target=await Task.Run(()=>FindNoticeWindow(id,n.Source,entry.exe,parked));
   }
   if(!Current())return;
   bool done=target.H!=0&&await FocusNoticeWindow(target.H,target.Pid,Current,owner,input);
   if(!done&&Current()&&target.H==0){
    done=RegisteredNoticeApp(id,true).found;
    if(!done&&n.App?.Package is { } package){
     var entries=await package.GetAppListEntriesAsync();
     var entry=entries.FirstOrDefault(e=>SameNoticeId(e.AppUserModelId,id));
     if(entry!=null&&Current())done=await entry.LaunchAsync();
    }
   }
   if(!Current())return;
   if(done)HideCenter(true);
   else Note("无法打开此应用，可用右上角箭头查看系统通知");
  }catch{if(Current())Note("暂时无法打开此应用，请从系统通知重试");}
  finally{openingNotice=false;}
 }
}
