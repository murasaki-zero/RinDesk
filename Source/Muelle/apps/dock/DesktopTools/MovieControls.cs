using RectI=System.Drawing.Rectangle;
partial class Tools {
 [DllImport("user32")]static extern bool SetWindowDisplayAffinity(nint h,int flags);
 static string MoviesDirectory{
  get{
   var home=Environment.GetFolderPath(Environment.SpecialFolder.MyVideos,Environment.SpecialFolderOption.DoNotVerify);
   if(string.IsNullOrEmpty(home))home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Videos");
   return Path.Combine(home,"Captures");
  }
 }
 CancellationTokenSource movieStop;
 Task movieJob;
 Window movieBadge;
 static RectI MovieCrop(RectI screen,RectI target){
  var clip=RectI.Intersect(screen,target);
  return new(clip.X-screen.X,clip.Y-screen.Y,clip.Width&~1,clip.Height&~1);
 }
 void StopMovie(bool exiting=false){
  if(movieStop==null)return;
  movieStop.Cancel();
  if(exiting)try{movieJob?.Wait(3600);}catch{}
 }
 void MovieSaved(string file){
  if(test||Dispatcher.HasShutdownStarted)return;
  var w=Float(324);w.ShowActivated=false;
  var title=T("录屏已保存",14,ink,true);var path=T("视频  /  Captures  ·  点击查看文件",12,muted);
  path.Margin=new(0,3,0,0);
  var btn=Btn(Stack(title,path),()=>{
   w.Close();
   try{Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe")){
    UseShellExecute=false,Arguments="/select,\""+file+"\""});}
   catch{Note("录屏保存在「视频」下的 Captures 文件夹");}
  },Brushes.Transparent,8);
  var close=Btn(T("×",16),w.Close,soft,6);close.Width=31;close.Height=34;close.VerticalAlignment=VerticalAlignment.Center;
  w.Content=Shell(Row(btn,close),8);
  Handle(w);Locate(w,Display);w.Show();Locate(w,Display,false,true);
  Later(6500,()=>{if(w.IsVisible)w.Close();});
 }
 async void RecordDisplay(RectI screen,RectI target,bool mouse){
  if(movieStop!=null)return;
  var crop=MovieCrop(screen,target);
  if(crop.Width<32||crop.Height<32){Note("录制范围过小，请重新框选");return;}
  using var stop=movieStop=new CancellationTokenSource();
  var tick=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(270)};
  var elapsed=new Stopwatch();
  string output=null;bool created=false;
  try{
   var monitor=MonitorFromPoint(new(screen.Left+screen.Width/2,screen.Top+screen.Height/2),0);
   if(monitor==0||!Forms.Screen.AllScreens.Any(s=>s.Bounds==screen))throw new InvalidOperationException();
   var w=movieBadge=Float(158);w.ShowActivated=false;w.Title="Muelle 正在录屏";
   var text=T("准备录制",12.5,white,true);text.TextAlignment=TextAlignment.Center;text.Width=73;
   var square=new Border{Width=12,Height=12,CornerRadius=new(3),Background=white};
   var disc=new Border{Background=B("#FF3D44"),CornerRadius=new(13),Width=25,Height=25,Child=square};
   var content=new StackPanel{Orientation=Orientation.Horizontal};content.Children.Add(disc);content.Children.Add(text);
   content.Children.Add(T("停止",12,white,true));
   var frame=new Border{Background=GlassEnabled?Wash(77,(0,"#DC414D5E"),(.42,"#BF101B2A"),(1,"#CE182438")):B("#F01A1D24"),CornerRadius=new(22),Padding=new(9,6,10,6),BorderThickness=new(1),BorderBrush=B("#9AFFFFFF")};
   frame.Child=content;frame.Cursor=Cursors.Hand;frame.ToolTip="停止录屏   Alt + Shift + 5";
   frame.MouseLeftButtonUp+=(_,_)=>StopMovie();
   w.Content=frame;
   var h=Handle(w);var scale=VisualTreeHelper.GetDpi(w).DpiScaleX;
   var top=screen.Top+(int)Math.Round(37*scale);
   int left=screen.Right-(int)Math.Round(178*scale);
   w.Left=left/scale;w.Top=top/scale;
   w.Show();
   SetWindowPos(h,-1,left,top,0,0,0x11);
   SetWindowDisplayAffinity(h,0x11);
   Microsoft.Win32.SessionSwitchEventHandler onSwitch=(_,e)=>{
    if(e.Reason is Microsoft.Win32.SessionSwitchReason.SessionLock or Microsoft.Win32.SessionSwitchReason.ConsoleDisconnect or Microsoft.Win32.SessionSwitchReason.RemoteDisconnect)
     Dispatcher.BeginInvoke(new Action(()=>{if(movieBadge==w)StopMovie();}));
   };
   w.Closed+=(_,_)=>{Microsoft.Win32.SystemEvents.SessionSwitch-=onSwitch;if(movieBadge==w)StopMovie();};
   Microsoft.Win32.SystemEvents.SessionSwitch+=onSwitch;
   tick.Tick+=(_,_)=>{
    if(stop.IsCancellationRequested){text.Text="保存中";return;}
    if(elapsed.IsRunning)text.Text=elapsed.Elapsed.ToString(elapsed.Elapsed.TotalHours>=1?@"hh\:mm\:ss":@"mm\:ss");
    if(!Forms.Screen.AllScreens.Any(s=>s.Bounds==screen)||ClassOf(GetForegroundWindow())=="LockScreenInputOcclusionFrame")StopMovie();
   };tick.Start();
   Directory.CreateDirectory(MoviesDirectory);
   output=Path.Combine(MoviesDirectory,$"录屏 {DateTime.Now:yyyy-MM-dd HH-mm-ss-fff}.mp4");
   using(var fresh=new FileStream(output,FileMode.CreateNew,FileAccess.Write))created=true;
   var job=movieJob=Task.Run(async()=>{
    var item=CaptureItem(monitor,true);
    if(item.Size.Width!=screen.Width||item.Size.Height!=screen.Height)throw new InvalidOperationException("display changed");
    await EncodeMovie(item,crop,output,stop.Token,()=>Dispatcher.BeginInvoke(new Action(()=>elapsed.Start())),mouse);
   });
   await job;
   if(new FileInfo(output).Length>0)MovieSaved(output);
   else if(!stop.IsCancellationRequested)Note("录制未生成视频，请重试");
  }catch{
   if(!stop.IsCancellationRequested)Note("录屏未完成，请检查磁盘空间和系统录屏权限");
  }finally{
   tick.Stop();var w=movieBadge;movieBadge=null;movieStop=null;movieJob=null;
   if(w?.IsVisible==true)w.Close();
   if(created)try{if(new FileInfo(output).Length==0)File.Delete(output);}catch{}
  }
 }
}
