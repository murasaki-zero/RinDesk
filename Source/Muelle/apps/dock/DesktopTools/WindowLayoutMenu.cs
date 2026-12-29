using PtI=System.Drawing.Point;
using RectI=System.Drawing.Rectangle;
partial class Tools {
 // Menus never acquire foreground focus. Only publish the session reference
 // to the existing input hook. It never traverses UI objects or waits on WPF.
 sealed class LayoutPopup {
  public Signal Target;
  public HwndSource Host;
  public nint Foreground,LightHandle;
  public RectI Bounds,Anchor,Frame;
  public long LeaveAfter;
 }
 volatile LayoutPopup layoutMenu;
 Signal layoutHover;
 long layoutAt;
 void DismissFromHook(LayoutPopup popup){
  Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(()=>{
   if(layoutMenu==popup)CloseLayoutMenu();
  }));
 }
 bool RouteLayoutEscape(){
  if(Dispatcher.HasShutdownStarted||keyDispatcher==null||keyDispatcher.HasShutdownStarted)return false;
  if(consumed[27])return true;
  var popup=layoutMenu;
  if(popup==null)return false;
  DismissFromHook(popup);consumed[27]=true;
  return true;
 }
 void LayoutPointerDown(nint data){
  var popup=layoutMenu;
  if(popup==null||data==0||Dispatcher.HasShutdownStarted)return;
  int x=Marshal.ReadInt32(data),y=Marshal.ReadInt32(data,4);
  if(!popup.Bounds.Contains(x,y))DismissFromHook(popup);
 }
 void CloseLayoutMenu(){
  var old=layoutMenu;
  if(old==null)return;
  layoutMenu=null;
  old.Host.Dispose();
 }
 bool SameLayoutTarget(LayoutPopup m,nint foreground){
  var s=m.Target;
  return s.Shown&&s.Layer?.Handle==m.LightHandle&&s.Position==m.Anchor&&s.Frame==m.Frame&&
   foreground==m.Foreground&&!spaceBusy&&selection==null&&pref.Lights&&!Down(RA)&&!Down(16);
 }
 void TickLayoutMenu(Signal green,PtI cursor,long now,nint active){
  if(green!=layoutHover){layoutHover=green;layoutAt=now+450;}
  if(layoutMenu is {} popup){
   if(!SameLayoutTarget(popup,active)||(keyHook==0&&Down(27))){
    CloseLayoutMenu();return;
   }
   // The shadow and a brief grace period bridge the gap to the first row.
   if(green==popup.Target||popup.Bounds.Contains(cursor))popup.LeaveAfter=now+240;
   else if(now>=popup.LeaveAfter||Down(1)||Down(2))CloseLayoutMenu();
   return;
  }
  if(green==null)return;
  if(Down(RA)||Down(1)||Down(2)||spaceBusy){layoutAt=now+450;return;}
  if(now>=layoutAt)OpenLayoutMenu(green);
 }
 static RectI LayoutMenuBounds(RectI area,RectI anchor,int width,int height,int inset){
  width=Math.Clamp(width,1,area.Width);height=Math.Clamp(height,1,area.Height);
  int x=anchor.Left+anchor.Width*52/64-width/2;
  int y=anchor.Bottom-inset;
  if(y+height>area.Bottom){
   int above=anchor.Top-height+inset;
   if(above>=area.Top)y=above;
   else x=anchor.Right+width-inset<=area.Right?anchor.Right-inset:anchor.Left-width+inset;
  }
  return new(Math.Clamp(x,area.Left,area.Right-width),Math.Clamp(y,area.Top,area.Bottom-height),width,height);
 }
 void InvokeLayoutMenu(LayoutPopup popup,LayoutChoice choice,string display){
  if(popup==null||layoutMenu!=popup)return;
  var target=popup.Target;
  bool valid=SameLayoutTarget(popup,GetForegroundWindow())&&ValidLight(target)&&
   WindowFromPoint(Cursor())==popup.Host.Handle&&(!target.Full||choice is LayoutChoice.Full or LayoutChoice.Move or LayoutChoice.Overview);
  CloseLayoutMenu();
  if(valid)RunLayout(target,choice,display);
 }
 async void OpenLayoutMenu(Signal s){
  layoutHover=s;layoutAt=long.MaxValue;
  if(layoutMenu?.Target==s)return;
  CloseLayoutMenu();
  LayoutPopup popup=null;
  try{
   if(!ValidLight(s)||Down(RA)||Down(1)||WindowFromPoint(Cursor())!=s.Layer.Handle)return;
   var foreground=GetForegroundWindow();if(foreground==0)return;
   var screen=Forms.Screen.FromPoint(Cursor());
   var area=RectI.Intersect(screen.Bounds,screen.WorkingArea);
   if(area.Width<120||area.Height<120)return;
   var outputs=Forms.Screen.AllScreens;
   var current=Forms.Screen.FromHandle(s.H).DeviceName;
   var others=outputs.Select((d,i)=>(d.DeviceName,Label:d.Primary?"主显示器":$"显示器 {i+1}",d.Bounds))
    .Where(d=>d.DeviceName!=current&&(!s.Full||localFrames.Any(f=>f.H==s.H&&!f.Parked&&Tagged(f)))).ToArray();
   var content=LayoutContents(s.Full,!s.Full&&CanRestoreLayout(s.H),others,(c,d)=>InvokeLayoutMenu(popup,c,d));
    if(pref.PerDisplay&&spaceOutputs.Contains(screen.Bounds)){
     var overview=Btn(Centered("本屏空间栏",12,ink,true),()=>InvokeLayoutMenu(popup,LayoutChoice.Overview,null),glassCard,7);
     overview.Focusable=false;overview.Margin=new(2,4,2,2);content.Children.Add(overview);
    }
   var sheet=Shell(content,10);
   var root=new Grid{Width=280,UseLayoutRounding=true};
   System.Windows.Documents.TextElement.SetFontFamily(root,new FontFamily("Segoe UI Variable Text, Microsoft YaHei UI"));
   root.Children.Add(sheet);
   root.Measure(new Size(280,double.PositiveInfinity));
   double height=Math.Ceiling(root.DesiredSize.Height);root.Height=height;
   double scale=Math.Min(ScreenScale(screen.Bounds),Math.Min(area.Width/280d,area.Height/height));
   var box=LayoutMenuBounds(area,s.Position,(int)Math.Ceiling(280*scale),(int)Math.Ceiling(height*scale),(int)Math.Round(8*scale));
   var host=new HwndSource(new HwndSourceParameters("RinDesk.WindowLayout"){
    WindowStyle=unchecked((int)0x80000000),ExtendedWindowStyle=0x08000080,UsesPerPixelTransparency=true,
    PositionX=box.X,PositionY=box.Y,Width=box.Width,Height=box.Height,AcquireHwndFocusInMenuMode=false
   });
   // The transparent drop shadow can overlap the green button. Leave these
   // pixels click-through so a normal click still toggles full screen.
   int margin=(int)Math.Round(sheet.Margin.Left*scale);
   var hit=RectI.Inflate(box,-margin,-margin);
   popup=new LayoutPopup{Host=host,Foreground=foreground,Target=s,Frame=s.Frame,LightHandle=s.Layer.Handle,
    Anchor=s.Position,Bounds=hit,LeaveAfter=Environment.TickCount64+280};
   layoutMenu=popup;
   host.AddHook((nint hwnd,int msg,nint w,nint l,ref bool handled)=>{
    if(msg==0x84&&!hit.Contains(Cursor())){handled=true;return -1;}
    return NoBannerFocus(hwnd,msg,w,l,ref handled);
   });
   host.CompositionTarget.BackgroundColor=Colors.Transparent;
   host.RootVisual=new Viewbox{Stretch=Stretch.Uniform,Child=root};
   BitmapSource image=null;
   if(sheet.Tag is LensFace){
    var shot=ReadCenterGlass(box);
    if(await Task.WhenAny(shot,Task.Delay(70))==shot)image=await shot;
   }
   if(layoutMenu!=popup)return;
   if(!SameLayoutTarget(popup,GetForegroundWindow())||!ValidLight(s)||
      !SetWindowPos(host.Handle,-1,box.Left,box.Top,box.Width,box.Height,0x50)){
    CloseLayoutMenu();return;
   }
   if(MotionEnabled)root.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(.45,1,TimeSpan.FromMilliseconds(105)){FillBehavior=FillBehavior.Stop});
   var lens=await PrepareGlass(image,scale);
   if(lens!=null&&layoutMenu==popup){
    await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.Loaded);
    if(layoutMenu==popup)await Refract(root,lens,()=>layoutMenu!=popup);
   }
  }catch(Exception ex)when(ex is InvalidOperationException or ArgumentException or ExternalException or OperationCanceledException or NotSupportedException or System.ComponentModel.Win32Exception){
   if(popup!=null&&layoutMenu==popup)CloseLayoutMenu();
  }
 }

 // Miniature frames use the same left-to-right order as the command labels.
 static FrameworkElement PartitionIcon(double x,double y,double width,double height){
  var mini=new Canvas{Width=28,Height=19,HorizontalAlignment=HorizontalAlignment.Center};
  mini.Children.Add(new Border{Width=28,Height=19,CornerRadius=new(4),Background=B("#ACF4FAFF"),
   BorderBrush=B("#9E4162A1"),BorderThickness=new(1)});
  var fill=new Border{Width=23*width-(width<1?.6:0),Height=14*height-(height<1?.6:0),
   Background=Wash(80,(0,"#4DA9FF"),(1,"#176BEC")),CornerRadius=new(1.8)};
  Canvas.SetLeft(fill,2.5+23*x+(x==0?0:.6));Canvas.SetTop(fill,2.5+14*y+(y==0?0:.6));
  mini.Children.Add(fill);return mini;
 }
 static StackPanel LayoutContents(bool full,bool restore,(string DeviceName,string Label,RectI Bounds)[] displays,Action<LayoutChoice,string> run){
  var body=new StackPanel();
  var bg=SystemParameters.HighContrast?soft:glassAction;
  Button Command(UIElement content,string label,LayoutChoice choice,string device=null){
   var button=Btn(content,()=>run(choice,device),bg,0);
   button.Focusable=false;button.Margin=new(2);
   System.Windows.Automation.AutomationProperties.SetName(button,label);
   return button;
  }
  Button Region(string label,LayoutChoice choice,double x,double y,double width,double height){
   var text=Centered(label,11,ink,true);text.Margin=new(0,3,0,0);
   var row=Stack(PartitionIcon(x,y,width,height),text);row.Margin=new(0,7,0,5);
   return Command(row,label,choice);
  }
  Button Simple(string label,LayoutChoice choice){
   var text=Centered(label,12,ink,true);text.Margin=new(0,7,0,7);
   return Command(text,label,choice);
  }
  void Title(string label){
   var title=T(label,12,ink,true);title.Margin=new(6,6,6,5);body.Children.Add(title);
  }
  if(!full){
   Title("移动与调整大小");
   body.Children.Add(Group(4,
    Region("左半屏",LayoutChoice.Left,0,0,.5,1),Region("右半屏",LayoutChoice.Right,.5,0,.5,1),
    Region("上半屏",LayoutChoice.Top,0,0,1,.5),Region("下半屏",LayoutChoice.Bottom,0,.5,1,.5),
    Region("左上",LayoutChoice.TopLeft,0,0,.5,.5),Region("右上",LayoutChoice.TopRight,.5,0,.5,.5),
    Region("左下",LayoutChoice.BottomLeft,0,.5,.5,.5),Region("右下",LayoutChoice.BottomRight,.5,.5,.5,.5)));
   var reset=Simple("还原",LayoutChoice.Restore);
   if(!restore){reset.IsEnabled=false;reset.Opacity=.5;}
   body.Children.Add(Group(3,Simple("居中",LayoutChoice.Center),Simple("填充",LayoutChoice.Fill),reset));
  }
  string caption=full?"退出全屏":"进入全屏";
  var glyph=Centered("\uE740",14,white);glyph.FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
  if(full)glyph.Text="\uE73F";
  var badge=new Border{Width=23,Height=23,Child=glyph,Background=B("#159956"),CornerRadius=new(12),Margin=new(0,0,8,0)};
  var action=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,Margin=new(6,6,6,6)};
  action.Children.Add(badge);action.Children.Add(T(caption,13,ink,true));
  body.Children.Add(Command(action,caption,LayoutChoice.Full));
  if(displays.Length!=0){
   Title("移到其他显示器");
   var list=new StackPanel();
   foreach(var d in displays){
    var icon=Centered("\uE7F4",15,blue);icon.FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");icon.Margin=new(0,0,7,0);
    var label=new StackPanel{Orientation=Orientation.Horizontal};
    label.Children.Add(icon);label.Children.Add(T(d.Label,12,ink,true));
    var row=Row(label,T($"{d.Bounds.Width} × {d.Bounds.Height}",11,muted));
    row.Margin=new(11,7,11,7);
    list.Children.Add(Command(row,"移到"+d.Label,LayoutChoice.Move,d.DeviceName));
   }
   if(displays.Length<=3)body.Children.Add(list);
   else body.Children.Add(new ScrollViewer{Content=list,MaxHeight=114,Focusable=false,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  }
  return body;
 }
}
