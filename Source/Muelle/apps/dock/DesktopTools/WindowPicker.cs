using RectI=System.Drawing.Rectangle;
partial class Tools {
 record ShotCandidate(nint H,int Pid,RectI Frame);
 static List<ShotCandidate> ShotWindows(RectI r){
  var hits=new List<ShotCandidate>();
  EnumWindows((h,_)=>{
   if(!IsWindowVisible(h)||IsIconic(h)||(GetWindowLongW(h,-20)&0x08000080)!=0||Cloaked(h))return true;
   if(ClassOf(h) is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "Windows.UI.Core.CoreWindow" or "XamlExplorerHostIslandWindow")return true;
   if(GetWindowThreadProcessId(h,out var pid)==0||pid==Environment.ProcessId)return true;
   var frame=VisibleFrame(h);
   if(frame.Width>=64&&frame.Height>=48&&frame.IntersectsWith(r))hits.Add(new(h,pid,frame));
   return true;
  },0);
  return hits;
 }
 bool takingWindow;
 static Canvas PickerSurface(RectI area,Func<ShotCandidate> pick,Func<Drawing.Point> pointer,out Action refresh,Func<bool> pointerOnStage=null){
  var surface=new Canvas{Width=area.Width,Height=area.Height,ClipToBounds=true,Background=B("#01000000")};
  var shade=new Border{Background=B("#69747F90"),CornerRadius=new(8),BorderThickness=new(2),BorderBrush=B("#DDF8FAFF"),IsHitTestVisible=false};
  var camera=new System.Windows.Shapes.Path{Fill=white,Stroke=B("#E5273041"),StrokeThickness=1.5,
    Data=Geometry.Parse("F0 M3 7 H8 L11 3 H19 L22 7 H27 Q30 7 30 10 V23 Q30 26 27 26 H3 Q0 26 0 23 V10 Q0 7 3 7 Z M9 16 A6 6 0 1 0 21 16 A6 6 0 1 0 9 16 Z")};
  var caption=T("单击截取窗口   ·   Esc 取消",12.5,white,true);
  var flag=Card(caption,9,B("#E21B2130"),13);
  surface.Children.Add(shade);surface.Children.Add(camera);surface.Children.Add(flag);
  refresh=()=>{
   var pt=pointer();var target=pick();
   camera.Visibility=pointerOnStage?.Invoke()==false?Visibility.Collapsed:Visibility.Visible;
   flag.Visibility=pointerOnStage==null?Visibility.Visible:Visibility.Collapsed;
   var screen=Forms.Screen.FromPoint(pt).Bounds;
   shade.Visibility=target==null?Visibility.Collapsed:Visibility.Visible;
   if(target!=null){
    var f=target.Frame;
    Canvas.SetLeft(shade,f.X-area.Left);Canvas.SetTop(shade,f.Y-area.Top);shade.Width=f.Width;shade.Height=f.Height;
   }
   caption.Text=target==null?"移到要截取的窗口   ·   Esc 取消":"单击截取窗口   ·   Esc 取消";
   Canvas.SetLeft(camera,pt.X-area.Left-15);Canvas.SetTop(camera,pt.Y-area.Top-14);
   Canvas.SetLeft(flag,Math.Clamp(pt.X-94,screen.Left+5,Math.Max(screen.Left+5,screen.Right-214))-area.Left);
   Canvas.SetTop(flag,(pt.Y>screen.Bottom-78?pt.Y-65:pt.Y+24)-area.Top);
  };
  refresh();return surface;
 }
 void SelectWindow(){
  if(selection!=null||takingWindow||movieStop!=null)return;
  try{new CaptureStudio(this,Forms.SystemInformation.VirtualScreen,Display).Open();}
  catch{var w=selection;selection=null;w?.Close();Note("无法启动截屏工具，请重试");}
 }
}
