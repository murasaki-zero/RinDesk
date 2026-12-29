using NAudio.CoreAudioApi;
using System.Windows.Automation;
partial class Tools {
 [ComImport,Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")]class OutputPolicy {}
 [ComImport,Guid("F8679F50-850A-41CF-9C72-430F290290C8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IRoute {
  void GetMixFormat();void GetDeviceFormat();void ResetFormat();void SetFormat();void GetPeriod();void SetPeriod();
  void GetShare();void SetShare();void GetValue();void SetValue();
  [PreserveSig]int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)]string id,int role);
 }
 static (string,string,List<(string id,string name)>) AudioList(){
  using var mm=new MMDeviceEnumerator();
  using var speaker=mm.GetDefaultAudioEndpoint(DataFlow.Render,Role.Multimedia);
  using var console=mm.GetDefaultAudioEndpoint(DataFlow.Render,Role.Console);
  var list=new List<(string,string)>();
  foreach(var dev in mm.EnumerateAudioEndPoints(DataFlow.Render,DeviceState.Active))using(dev)list.Add((dev.ID,dev.FriendlyName));
  return(speaker.ID,console.ID,list);
 }
 void Outputs(){
  var (w,p)=Sheet("声音输出",410);
  try{
   var (currentId,console,list)=AudioList();
   p.Children.Add(H("默认播放设备 · 不改变通信设备"));
   foreach(var item in list){
    var t=T(item.name,13,item.id==currentId?blue:ink,true);t.TextWrapping=TextWrapping.Wrap;
    p.Children.Add(Btn(Row(t,T(item.id==currentId?"✓":"",16,blue)),()=>{
     try{
      var route=(IRoute)new OutputPolicy();
      Marshal.ThrowExceptionForHR(route.SetDefaultEndpoint(item.id,0));
      try{Marshal.ThrowExceptionForHR(route.SetDefaultEndpoint(item.id,1));}
      catch{route.SetDefaultEndpoint(console,0);throw;}
      CloseSheet();Later(350,()=>{try{Note(AudioList().Item1==item.id?"已切换到 "+item.name:"设备切换未生效");}catch{Note("设备不可用");}});
     }catch{Note("当前设备无法切换");}
    }));
   }
  }catch{p.Children.Add(Card(T("未找到可用的播放设备。")));}
 }
 List<Window> warm=new();
 void Warm(){
  if(warm.Count>0){foreach(var w in warm)w.Close();warm.Clear();Note("夜间暖色已关闭");return;}
  foreach(var display in Forms.Screen.AllScreens){
   var r=display.Bounds;var overlay=Float(r.Width,true);overlay.SizeToContent=SizeToContent.Manual;overlay.Height=r.Height;
   overlay.Left=r.Left;overlay.Top=r.Top;overlay.Background=B("#20FF860B");Handle(overlay);
   var scale=VisualTreeHelper.GetDpi(overlay);
   overlay.Left=r.Left/scale.DpiScaleX;overlay.Top=r.Top/scale.DpiScaleY;
   overlay.Height=r.Height/scale.DpiScaleY;overlay.Width=r.Width/scale.DpiScaleX;
   overlay.Show();warm.Add(overlay);
  }
  Note("夜间暖色已开启 · 再点一次关闭");
 }
 bool toggling;
 async void Quiet(){
  if(toggling)return;
  toggling=true;
  try{
   Chord(78);
   bool ok=await Task.Run(()=>{
    for(int turn=0;turn<8;turn++){
     Thread.Sleep(140);
     var h=GetForegroundWindow();GetWindowThreadProcessId(h,out var pid);
     try{
      using var proc=Process.GetProcessById(pid);
      if(proc.ProcessName!="ShellExperienceHost"&&proc.ProcessName!="ShellHost"&&proc.ProcessName!="StartMenuExperienceHost")continue;
      var win=AutomationElement.FromHandle(h);
      var buttons=win.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button));
      foreach(AutomationElement b in buttons){
       string name=b.Current.Name;
       if(name.Length>65||b.Current.IsOffscreen||!b.Current.IsEnabled||
          !(name.Contains("请勿打扰")||name.Contains("免打扰")||name.Contains("勿扰模式")||name.Contains("do not disturb",StringComparison.OrdinalIgnoreCase)))continue;
       if(h!=GetForegroundWindow())return false;
       if(b.TryGetCurrentPattern(TogglePattern.Pattern,out var tp))((TogglePattern)tp).Toggle();
       else if(b.TryGetCurrentPattern(InvokePattern.Pattern,out var ip))((InvokePattern)ip).Invoke();
       else continue;
       Thread.Sleep(180);if(h==GetForegroundWindow())Chord(78);return true;
      }
     }catch{}
    }
    return false;
   });
   Note(ok?"已切换系统勿扰模式":"请点系统通知面板右上角的勿扰按钮");
  }finally{toggling=false;}
 }
}
