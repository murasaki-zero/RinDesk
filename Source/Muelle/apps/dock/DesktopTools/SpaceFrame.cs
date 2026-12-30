using System.ComponentModel;
using RectI=System.Drawing.Rectangle;
partial class Tools {
 [StructLayout(LayoutKind.Sequential)]
 public struct Placement {
   public int size,flags,show;
   public Drawing.Point min,max;
   public Box normal;
 }
 [DllImport("user32",SetLastError=true)]static extern bool GetWindowPlacement(nint h,ref Placement value);
 [DllImport("user32",SetLastError=true)]static extern bool SetWindowPlacement(nint h,ref Placement value);
 [DllImport("user32",EntryPoint="SetWindowLongW",SetLastError=true)]static extern int ChangeStyle(nint h,int field,int value);
 [DllImport("user32")]static extern bool IsWindowEnabled(nint h);
 [DllImport("user32")]static extern bool IsHungAppWindow(nint h);
 [DllImport("user32")]static extern bool IsZoomed(nint h);
 [DllImport("user32")]static extern nint GetAncestor(nint h,int type);
 static RectI BoundsOf(nint h)=>GetWindowRect(h,out var b)?RectI.FromLTRB(b.l,b.t,b.r,b.b):RectI.Empty;
 static bool SameFrame(RectI a,RectI b)=>Math.Abs(a.Left-b.Left)<=3&&Math.Abs(a.Top-b.Top)<=3&&Math.Abs(a.Right-b.Right)<=3&&Math.Abs(a.Bottom-b.Bottom)<=3;
 static bool AppWindow(nint h,int testWindowPid=0){
  if(h==0||!IsWindow(h)||!IsWindowVisible(h)||!IsWindowEnabled(h)||IsIconic(h)||IsHungAppWindow(h)||GetAncestor(h,2)!=h||GetWindow(h,4)!=0)return false;
  if((GetWindowLongW(h,-20)&(test&&testWindowPid!=0?0x08000008:0x08000088))!=0||(GetWindowLongW(h,-16)&0x40000000)!=0)return false;
  if(ClassOf(h) is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "#32770" or "Windows.UI.Core.CoreWindow" or "XamlExplorerHostIslandWindow")return false;
  GetWindowThreadProcessId(h,out int pid);
  if(pid<5||pid==Environment.ProcessId)return false;
  try{
   using var p=Process.GetProcessById(pid);
   if(pid!=testWindowPid&&p.ProcessName.ToLowerInvariant() is "muelle" or "desktoptools" or "stagemanagerforwindows" or "lockapp" or "shellexperiencehost" or "searchhost" or "startmenuexperiencehost" or "textinputhost" or "dwm" or "taskmgr")return false;
   using var self=Process.GetCurrentProcess();if(p.SessionId!=self.SessionId)return false;
  }catch{return false;}
  return BoundsOf(h) is {Width:>=150,Height:>=100};
 }
 sealed class FrameState {
  public long HandleId {get;set;}
  public int Pid {get;set;}
  public long Birth {get;set;}
  public string Class {get;set;}
  public int OriginalStyle {get;set;}
  public Placement Place {get;set;}
  public RectI Original {get;set;}
  public RectI Full {get;set;}
  // Optional in journals written before per-output placement tracking.
  public string DeviceName {get;set;}
  public RectI WorkArea {get;set;}
  public int OutputDpi {get;set;}
  public bool RestoreAfterDetach {get;set;}
  public bool RefitAfterRecall {get;set;}
  public bool Decorated {get;set;}
  public bool BrowserFull {get;set;}
  public Guid HomeDesk {get;set;}
  // Last verified ordinary desktop, sampled immediately before parking.
  public Guid ParkOrigin {get;set;}
  public Guid StashDesk {get;set;}
  public bool Parked {get;set;}
  public bool BeforeDesktop {get;set;}
  [System.Text.Json.Serialization.JsonIgnore] public nint H=>(nint)HandleId;
  const int Trim=0x00C40000; // WS_CAPTION | WS_THICKFRAME
  static long Born(int pid){using var p=Process.GetProcessById(pid);return p.StartTime.ToFileTimeUtc();}
  public bool Valid(){
   try{return IsWindow(H)&&GetWindowThreadProcessId(H,out int pid)!=0&&pid==Pid&&ClassOf(H)==Class&&Born(pid)==Birth;}catch{return false;}
  }
  public static FrameState Read(nint h){
   var pos=new Placement{size=Marshal.SizeOf<Placement>()};
   if(!GetWindowPlacement(h,ref pos))throw new Win32Exception();
   GetWindowThreadProcessId(h,out int pid);
   var output=ReadOutput(Forms.Screen.FromHandle(h));
   return new(){HandleId=h,Pid=pid,Birth=Born(pid),Class=ClassOf(h),OriginalStyle=GetWindowLongW(h,-16),
    Place=pos,Original=BoundsOf(h),Full=output.Bounds,DeviceName=output.Name,WorkArea=output.Work,OutputDpi=output.Dpi};
  }
  static void Style(nint h,int style){
   if(GetWindowLongW(h,-16)==style)return;
   if(ChangeStyle(h,-16,style)==0&&Marshal.GetLastWin32Error()!=0)throw new Win32Exception();
  }
  public void Fill(){
   if(!Valid()||IsHungAppWindow(H)||!OutputCurrent(this))throw new InvalidOperationException();
   if(IsZoomed(H)||IsIconic(H)){
    var p=Place;p.show=4;p.flags=0;
    if(!SetWindowPlacement(H,ref p))throw new Win32Exception();
   }
   Decorated=true;
   Style(H,GetWindowLongW(H,-16)&~Trim);
   if(!SetWindowPos(H,0,Full.Left,Full.Top,Full.Width,Full.Height,0x34))throw new Win32Exception();
  }
  public bool Unfill(){
   if(!Valid())return true;
   if(IsHungAppWindow(H))return false;
   try{
    // Restore can run before the monitor change reaches the maintenance tick.
    if(!PrepareRestore(this))return false;
    if(!Decorated&&SameFrame(Original,BoundsOf(H))&&(Place.show!=3||IsZoomed(H)))return true;
    var p=Place;
    Style(H,(GetWindowLongW(H,-16)&~Trim)|(OriginalStyle&Trim));
    if(p.show==1&&!IsIconic(H)&&!IsZoomed(H)){
      if(!SetWindowPos(H,0,Original.X,Original.Y,Original.Width,Original.Height,0x34))return false;
    }else{
      if(!SetWindowPos(H,0,0,0,0,0,0x37))return false;
      if(!SetWindowPlacement(H,ref p))return false;
      if(!IsWindowVisible(H))ShowWindowAsync(H,p.show==3?3:4);
    }
    Decorated=false;
    return true;
   }catch{return false;}
  }
 }
}
