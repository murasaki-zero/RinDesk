using System.Windows.Automation;
using Windows.UI.Notifications.Management;
using Windows.UI.Notifications;
using RectI=System.Drawing.Rectangle;
partial class Tools {
 delegate void EventCallback(nint handle,uint evt,nint hwnd,int obj,int child,uint thread,uint timestamp);
 [DllImport("user32")]static extern nint SetWinEventHook(uint first,uint last,nint mod,EventCallback callback,uint pid,uint thread,uint flags);
 [DllImport("user32")]static extern bool UnhookWinEvent(nint hook);
 sealed record ToastFace(Notice Data,RectI Frame,Point Dismiss,Point Settings,AutomationElement View=null,AutomationElement Close=null,AutomationElement More=null);
 nint toastHost,toastEvents;
 int toastPid,toastEpoch,paintAttempts;
 long findAfter,moveAfter,readAfter,lastRead;
 RectI toastFrame,toastScreen;
 Drawing.Point destination;
 long firstPark,betweenCards;
 bool nativeOnly;
 bool bannerReading;
 EventCallback toastCallback;
 DispatcherTimer toastTimer;
 readonly List<Window> bannerWindows=new();
 static readonly string[] shellTitles={"新通知","New notification","新通知。","新しい通知","Nouvelle notification","Neue Benachrichtigung","Nueva notificación"};
 static nint NativeToasts(out int pid){
  pid=0;
  foreach(var title in shellTitles){
   var h=FindWindowW("Windows.UI.Core.CoreWindow",title);
   if(h==0||GetWindowThreadProcessId(h,out int p)==0)continue;
   try{using var proc=Process.GetProcessById(p);if(proc.ProcessName is "ShellExperienceHost" or "ShellHost"){pid=p;return h;}}catch{}
  }
  return 0;
 }
 void DropFaces(){
  foreach(var w in bannerWindows){w.Close();w.Content=null;}
  bannerWindows.Clear();
 }
 void ResetBanner(){
  ++toastEpoch;toastFrame=RectI.Empty;toastScreen=RectI.Empty;readAfter=moveAfter=lastRead=firstPark=0;paintAttempts=0;
  nativeOnly=false;betweenCards=0;DropFaces();
 }
 void UseShell([System.Runtime.CompilerServices.CallerLineNumber]int line=0){
  BannerTrace("shell line "+line);
  ++toastEpoch;nativeOnly=true;readAfter=0;DropFaces();
  if(toastHost!=0&&!toastFrame.IsEmpty&&GetWindowThreadProcessId(toastHost,out int pid)!=0&&pid==toastPid){
   var r=BoundsOf(toastHost);
   if(r.Height>=44&&r.Width>=180&&IsWindowVisible(toastHost)&&!Cloaked(toastHost))
    SetWindowPos(toastHost,0,destination.X,destination.Y,0,0,0x4015);
  }
 }
 void StopBanners(){
  toastTimer?.Stop();
  if(toastEvents!=0)UnhookWinEvent(toastEvents);
  if(!toastFrame.IsEmpty&&!nativeOnly)UseShell();
  toastHost=toastEvents=0;toastPid=0;findAfter=0;ResetBanner();
 }
 void StartBanners(bool check=false){
  if((test&&!check)||!pref.TopBanners)return;
  if(toastTimer==null){
   toastTimer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(90)};
   toastTimer.Tick+=(_,_)=>TickBanners();
   toastCallback=(_,evt,h,obj,child,thread,timestamp)=>{
    if(h!=toastHost||h==0)return;
    if(evt==0x800c)readAfter=Environment.TickCount64+115;
    if(evt==0x800b&&obj==0)Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(TickBanners));
   };
  }
  toastTimer.Start();TickBanners();
 }
 void TickBanners(){
  try{
   if(!pref.TopBanners||toastTimer?.IsEnabled!=true)return;
   long now=Environment.TickCount64;
   if(toastHost==0){
    if(now<findAfter)return;
    findAfter=now+3000;
    toastHost=NativeToasts(out toastPid);if(toastHost==0)return;
    toastEvents=SetWinEventHook(0x800b,0x800c,0,toastCallback,(uint)toastPid,0,2);
   }
   if(!GetWindowRect(toastHost,out var b)||GetWindowThreadProcessId(toastHost,out var pid)==0||pid!=toastPid){
    if(toastEvents!=0)UnhookWinEvent(toastEvents);
    toastEvents=toastHost=0;ResetBanner();return;
   }
   var r=RectI.FromLTRB(b.l,b.t,b.r,b.b);
   if(r.Height<44||r.Width<180||!IsWindowVisible(toastHost)||Cloaked(toastHost)){
    if(!toastFrame.IsEmpty){ResetBanner();RefreshActiveNotices();}
    return;
   }
   if(toastScreen.IsEmpty)toastScreen=Forms.Screen.FromRectangle(r).Bounds;
   var monitor=toastScreen;
   double scale=Math.Max(1,GetDpiForWindow(toastHost)/96d);
   bool beside=current=="通知中心"&&panel!=null&&monitor.IntersectsWith(BoundsOf(Handle(panel)));
   var target=new Drawing.Point(Math.Max(monitor.Left,monitor.Right-r.Width-(beside?(int)Math.Round(403*scale):0)),monitor.Top+(int)Math.Round(14*scale));
   bool changed=r.Size!=toastFrame.Size||target!=destination;
   if(changed){
    ++toastEpoch;DropFaces();paintAttempts=0;lastRead=0;moveAfter=0;
    firstPark=now;readAfter=now+80;
    RefreshActiveNotices();
   }
   toastFrame=r;destination=target;
   if(selection!=null||SystemParameters.HighContrast||r.Width>650*scale||r.Height>monitor.Height-36*scale){
    if(!nativeOnly)UseShell();
    return;
   }
   // Shell owns the notification lifetime. Its window outranks normal
   // topmost windows, so never draw the custom card over an on-screen host.
   if(!nativeOnly&&bannerWindows.Count==0&&now>betweenCards&&now-firstPark>1450){UseShell();return;}
   int x=nativeOnly?target.X:monitor.Right-r.Width;
   int y=nativeOnly?target.Y:Forms.SystemInformation.VirtualScreen.Bottom+40;
   if(r.X!=x||r.Y!=y){
    if(bannerWindows.Count>0){++toastEpoch;DropFaces();firstPark=now;paintAttempts=0;readAfter=now+80;}
    if(now>=moveAfter){
     moveAfter=now+115;
     if(!SetWindowPos(toastHost,0,x,y,0,0,0x4015)&&!nativeOnly)UseShell();
    }
    return;
   }
   if(nativeOnly||bannerReading)return;
   if((readAfter>0&&now>=readAfter&&now-lastRead>=210)||(bannerWindows.Count!=0&&now-lastRead>=730)){
    readAfter=0;lastRead=now;paintAttempts++;_=PaintBanners(toastHost,toastEpoch,r,scale);
   }
  }catch{UseShell();}
 }
 readonly System.Collections.Concurrent.ConcurrentQueue<string> probeLog=new();
 void BannerTrace(string step){if(test&&probeLog.Count<60)probeLog.Enqueue($"{Environment.TickCount64} {step}");}
 async Task<List<ToastFace>> VisibleBanners(nint host,RectI expected,ToastFace[] existing){
  var result=new List<ToastFace>();
  try{
   if(BoundsOf(host)!=expected)return result;
   BannerTrace("begin");var root=AutomationElement.FromHandle(host);
   var views=root.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.AutomationIdProperty,"NormalToastView"));
   int hidden=0;
   foreach(AutomationElement view in views){
    if(view.Current.IsOffscreen){hidden++;continue;}
    var r=view.Current.BoundingRectangle;
    if(r.IsEmpty||r.Width<180||r.Height<60)continue;
    var box=RectI.FromLTRB((int)Math.Round(r.Left),(int)Math.Round(r.Top),(int)Math.Round(r.Right),(int)Math.Round(r.Bottom));
    if(!expected.Contains(box))continue;
    var labels=new List<string>();string name=null;
    Point dismiss=default,settings=default;
    AutomationElement close=null,more=null;
    bool simple=true;
    var nodes=view.FindAll(TreeScope.Descendants,System.Windows.Automation.Condition.TrueCondition);
    foreach(AutomationElement node in nodes){
     var el=node.Current;if(el.IsOffscreen)continue;
     var id=el.AutomationId;
     if(el.ControlType==ControlType.Button){
      var b=el.BoundingRectangle;
      var center=new Point(b.X+b.Width/2-box.Left,b.Y+b.Height/2-box.Top);
      if(id=="DismissButton"){dismiss=center;close=node;}
      else if(id=="SettingsButton"){settings=center;more=node;}
      else simple=false;
     }else if(el.ControlType==ControlType.Text){
      if(id=="SenderName")name=el.Name;
      else if(!string.IsNullOrWhiteSpace(el.Name))labels.Add(el.Name.ReplaceLineEndings(" "));
     }else if(el.ControlType==ControlType.Edit||el.ControlType==ControlType.ComboBox||
              el.ControlType==ControlType.ProgressBar||el.ControlType==ControlType.Hyperlink)simple=false;
    }
    // Leave replies, media controls and action buttons uncovered.
    if(!simple){BannerTrace("actions");return null;}
    if(string.IsNullOrWhiteSpace(name)||labels.Count==0||dismiss.X<=0){BannerTrace("incomplete");return new();}
    if(!view.TryGetCurrentPattern(InvokePattern.Pattern,out _)||!close.TryGetCurrentPattern(InvokePattern.Pattern,out _)){BannerTrace("no invocation");return null;}
    var data=new Notice(0,DateTimeOffset.Now,name,name,labels.Take(3).ToArray());
    result.Add(new ToastFace(data,box,dismiss,settings,view,close,more));
   }
   BannerTrace($"views {views.Count} hidden {hidden} result {result.Count} height {result.Sum(v=>v.Frame.Height)}");
   if(expected.Height-result.Sum(v=>v.Frame.Height)>(64+result.Count*25)*Math.Max(1,GetDpiForWindow(host)/96d))return new();
  }catch(Exception ex){BannerTrace("read "+ex.GetType().Name);return new();}
  try{
   if(result.Count>0){
    bool same=result.Count==existing.Length&&result.Zip(existing).All(p=>SameContent(p.First,p.Second));
    if(same)return result;
    var api=UserNotificationListener.Current;
    if(api.GetAccessStatus()==UserNotificationListenerAccessStatus.Allowed){
     var items=await api.GetNotificationsAsync(NotificationKinds.Toast);
     for(int i=0;i<result.Count;i++){
      var face=result[i];
      var found=items.FirstOrDefault(item=>item.CreationTime>=DateTimeOffset.Now.AddMinutes(-1)&&item.AppInfo?.DisplayInfo.DisplayName==face.Data.Source);
      if(found!=null)result[i]=face with {Data=face.Data with {App=found.AppInfo}};
     }
    }
   }
  }catch{}
  return result;
 }
 bool noticeUpdatePending;
 void RefreshActiveNotices(){
  if(test||center?.Entering==true||noticeUpdatePending||noticeBody==null||current!="通知中心")return;
  noticeUpdatePending=true;var w=panel;
  Later(350,()=>{
   noticeUpdatePending=false;
   if(w!=null&&w==panel&&current=="通知中心"&&noticeBody!=null)_=ListNotices(w,noticeBody);
  });
 }
 static FrameworkElement BannerArt(ToastFace toast,double scale){
  var item=toast.Data;var frame=toast.Frame;
  double width=frame.Width/scale,height=frame.Height/scale;
  var surface=new Grid{Width=width+10,Height=height+10};
  var wash=GlassEnabled?glassFloat:Tools.surface;
  var panel=new Border{Background=wash,BorderBrush=rim,BorderThickness=new(1),CornerRadius=new(23),
    Effect=new System.Windows.Media.Effects.DropShadowEffect{Color=Color.FromRgb(12,28,52),Opacity=.19,BlurRadius=8,ShadowDepth=2}};
  surface.Children.Add(panel);
  var face=new Grid();
  face.Children.Add(new Border{CornerRadius=new(22),BorderThickness=new(1.4),
    BorderBrush=Wash(70,(0,"#FFFFFFFF"),(.2,"#1F60738D"),(.68,"#08FFFFFF"),(1,"#E3FFFFFF"))});
  var label=T(item.Source,12.5,second,true);
  var line=Row(label,T("现在",11.5,muted));
  double actions=toast.Settings.X>0?width-toast.Settings.X/scale:width-toast.Dismiss.X/scale;
  line.Margin=new(0,0,Math.Max(18,actions+4),2);
  var title=T(item.Lines[0],14,ink,true);
  var body=Stack(line,title);
  if(item.Lines.Length>1){
   var text=T(string.Join("  ",item.Lines.Skip(1)),13,second);
   text.TextWrapping=TextWrapping.Wrap;text.MaxHeight=height<103?19:37;text.Margin=new(0,2,0,0);
   body.Children.Add(text);
  }
  var mark=AppMark(item,44);mark.Margin=new(0,0,13,0);
  var content=Beside(mark,body);content.Margin=new(17,6,17,6);
  face.Children.Add(content);surface.Children.Add(face);
  var symbols=new Canvas();surface.Children.Add(symbols);
  void ActionMark(Point pos,string icon){
   if(pos.X<=0)return;
   var t=Centered(icon,11,second);t.FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
   var dot=new Border{Width=24,Height=24,CornerRadius=new(12),Child=t,Background=B("#A8FFFFFF"),BorderThickness=new(1),BorderBrush=B("#CAFFFFFF")};
   Canvas.SetLeft(dot,5+pos.X/scale-12);Canvas.SetTop(dot,5+pos.Y/scale-12);symbols.Children.Add(dot);
  }
  ActionMark(toast.Dismiss,"\uE711");ActionMark(toast.Settings,"\uE712");
  return surface;
 }
 static bool SameContent(ToastFace a,ToastFace b)=>a.Frame==b.Frame&&a.Data.Source==b.Data.Source&&a.Data.Lines.SequenceEqual(b.Data.Lines);
 static bool SameBanner(AutomationElement item,ToastFace face){
  var labels=new List<string>();var source="";
  foreach(AutomationElement node in item.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Text))){
   if(node.Current.IsOffscreen)continue;
   string text=node.Current.Name;
   if(node.Current.AutomationId=="SenderName")source=text;
   else if(!string.IsNullOrWhiteSpace(text))labels.Add(text.ReplaceLineEndings(" "));
  }
  return source==face.Data.Source&&labels.Take(3).SequenceEqual(face.Data.Lines);
 }
 async Task ActOnBanner(Window w,ToastFace face,int action){
  if(!bannerWindows.Contains(w)||!w.IsEnabled)return;
  w.IsEnabled=false;
  int epoch=toastEpoch;var host=toastHost;
  try{
   // Shell's settings flyout needs its anchor on screen.
   if(action==2){UseShell();epoch=toastEpoch;await Task.Delay(120);}
   if(epoch!=toastEpoch||toastHost!=host)return;
   bool invoked=await Task.Run(()=>{
    if(!IsWindowVisible(host)||Cloaked(host)||!SameBanner(face.View,face))return false;
    var node=action==1?face.Close:action==2?face.More:face.View;
    if(node==null||!node.TryGetCurrentPattern(InvokePattern.Pattern,out var pattern))return false;
    ((InvokePattern)pattern).Invoke();return true;
   });
   if(epoch!=toastEpoch)return;
   if(!invoked){UseShell();return;}
   if(test)actionsSent++;
   if(action!=2){
    ++toastEpoch;paintAttempts=0;firstPark=Environment.TickCount64;readAfter=firstPark+245;
    betweenCards=firstPark+4100;
    bannerWindows.Remove(w);w.Close();w.Content=null;
    RefreshActiveNotices();
   }
  }catch{if(epoch==toastEpoch)UseShell();}
  finally{if(bannerWindows.Contains(w))w.IsEnabled=true;}
 }
 static nint NoBannerFocus(nint h,int msg,nint wp,nint lp,ref bool handled){
  if(msg==0x21){handled=true;return 3;} // WM_MOUSEACTIVATE / MA_NOACTIVATE
  return 0;
 }
 void OpenBanner(ToastFace view,RectI bounds,double scale){
  var r=view.Frame;
  int x=destination.X+r.Left-bounds.Left-(int)Math.Round(11*scale);
  int y=destination.Y+r.Top-bounds.Top-(int)Math.Round(11*scale);
  var window=Float(r.Width/scale+22);
  window.ShowActivated=false;window.Title="Muelle.Banner";
  window.SizeToContent=SizeToContent.Manual;window.Height=r.Height/scale+22;
  window.Content=new Border{Padding=new(6),Child=BannerArt(view,scale),Cursor=Cursors.Hand};
  window.Left=x/scale;window.Top=y/scale;
  window.PreviewMouseLeftButtonDown+=(_,e)=>{
   var p=e.GetPosition(window);
   bool Hit(Point q)=>q.X>0&&Math.Abs(p.X-11-q.X/scale)<=16&&Math.Abs(p.Y-11-q.Y/scale)<=16;
   e.Handled=true;_=ActOnBanner(window,view,Hit(view.Dismiss)?1:Hit(view.Settings)?2:0);
  };
  bannerWindows.Add(window);
  var h=Handle(window);
  SetWindowLongW(h,-20,GetWindowLongW(h,-20)|0x08000000);
  HwndSource.FromHwnd(h).AddHook(NoBannerFocus);
  window.Tag=view;window.Show();
  SetWindowPos(h,-1,x,y,r.Width+(int)Math.Round(22*scale),r.Height+(int)Math.Round(22*scale),0x50);
 }
 async Task PaintBanners(nint host,int epoch,RectI bounds,double scale){
  bannerReading=true;
  try{
   var existing=bannerWindows.Select(w=>(ToastFace)w.Tag).ToArray();
   var views=await Task.Run(()=>VisibleBanners(host,bounds,existing));
   if(toastEpoch!=epoch||host!=toastHost||!pref.TopBanners||nativeOnly||Cloaked(host)||!IsWindowVisible(host))return;
   if(BoundsOf(host)!=bounds||bounds.Top<Forms.SystemInformation.VirtualScreen.Bottom){
    readAfter=Environment.TickCount64+90;return;
   }
   if(views==null){UseShell();return;}
   if(views.Count==0){
    var now=Environment.TickCount64;
    // The host remains open with no view between two queued notifications.
    // Leave room for the slide-out and the next view to finish loading.
    if(bannerWindows.Count>0&&paintAttempts>=2){DropFaces();firstPark=now;betweenCards=now+2450;}
    if(now<betweenCards||paintAttempts<4)readAfter=now+150;else UseShell();
    return;
   }
   paintAttempts=0;betweenCards=0;
   if(views.Count==existing.Length&&views.Zip(existing).All(p=>SameContent(p.First,p.Second)))return;
   DropFaces();
   BannerTrace("open");foreach(var view in views)OpenBanner(view,bounds,scale);BannerTrace("shown");
   if(test)observedFaces+=views.Count;
  }catch(Exception ex){BannerTrace("paint "+ex.GetType().Name);if(epoch==toastEpoch)UseShell();}
  finally{bannerReading=false;}
 }
 int observedFaces,actionsSent;
}
