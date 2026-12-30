global using System;
global using System.Collections.Generic;
global using System.Diagnostics;
global using System.IO;
global using System.Linq;
global using System.Runtime.InteropServices;
global using System.Text;
global using System.Threading;
global using System.Threading.Tasks;
global using System.Windows;
global using System.Windows.Controls;
global using System.Windows.Controls.Primitives;
global using System.Windows.Input;
global using System.Windows.Interop;
global using System.Windows.Media;
global using System.Windows.Media.Animation;
global using System.Windows.Media.Imaging;
global using System.Windows.Threading;
global using Forms=System.Windows.Forms;
global using Drawing=System.Drawing;
global using System.Text.Json;
global using static Native;
using System.Windows.Shapes;
using Path=System.IO.Path;

static class Native {
 [DllImport("user32")] public static extern bool RegisterHotKey(nint h,int id,int mod,int vk);
 [DllImport("user32")] public static extern bool UnregisterHotKey(nint h,int id);
 [DllImport("user32")] public static extern nint GetForegroundWindow();
 [DllImport("user32")] public static extern bool SetForegroundWindow(nint h);
 [DllImport("user32")] public static extern bool SetProcessDpiAwarenessContext(nint ctx);
 [DllImport("user32")] public static extern short GetAsyncKeyState(int vk);
 [DllImport("user32")] public static extern int GetWindowLongW(nint h,int i);
 [DllImport("user32")] public static extern int SetWindowLongW(nint h,int i,int a);
 [DllImport("user32")] public static extern void keybd_event(byte vk,byte scan,uint flags,nuint info);
 [DllImport("user32")] public static extern bool GetCursorPos(out Drawing.Point point);
 [DllImport("user32")] public static extern bool IsWindowVisible(nint h);
 [DllImport("user32")] public static extern bool IsIconic(nint h);
 [DllImport("user32")] public static extern int GetWindowThreadProcessId(nint h,out int p);
 [DllImport("user32")] public static extern bool ShowWindowAsync(nint h,int n);
 [DllImport("user32")] public static extern bool EnumWindows(Callback cb,nint arg);
 [DllImport("user32",CharSet=CharSet.Unicode)] public static extern int GetWindowTextW(nint h,[Out] StringBuilder t,int n);
 [DllImport("user32",CharSet=CharSet.Unicode)] public static extern int GetClassNameW(nint h,[Out] StringBuilder name,int len);
 [DllImport("user32")] public static extern nint GetWindow(nint h,int cmd);
 [DllImport("user32")] public static extern bool GetWindowRect(nint h,out Box r);
 [DllImport("dwmapi")] public static extern int DwmGetWindowAttribute(nint h,int id,out int v,int size);
 [DllImport("dwmapi")] public static extern int DwmGetWindowAttribute(nint h,int id,out Box v,int size);
 public struct Box{public int l,t,r,b;}
 public delegate bool Callback(nint h,nint arg);
 public static bool Down(int k)=>GetAsyncKeyState(k)<0;
 public static Drawing.Point Cursor(){GetCursorPos(out var p);return p;}
 public static Forms.Screen Display=>Forms.Screen.FromPoint(Cursor());
 public static nint Handle(Window w)=>new WindowInteropHelper(w).EnsureHandle();
 public static string ClassOf(nint h){var b=new StringBuilder(140);GetClassNameW(h,b,b.Capacity);return b.ToString();}
 public static void Chord(byte key){
  if(Down(0x12)||Down(0x11))return;
  bool own=!Down(91)&&!Down(92);
  if(own)keybd_event(91,0,0,0);keybd_event(key,0,0,0);keybd_event(key,0,2,0);if(own)keybd_event(91,0,2,0);
 }
}
class Prefs {
 public bool TopBanners{get;set;}=true;
 public bool DesktopStacks{get;set;}=true;
 public bool MacKeys{get;set;}
 public bool PerDisplay{get;set;}=true;
 public bool KeepBrowserTabs{get;set;}=true;
 public bool SpaceStrip{get;set;}=true;
 public bool Lights{get;set;}=true;
 public bool AltTab{get;set;}
 public bool Reverse{get;set;}
 public bool MacNatural{get;set;}=true;
 public bool Smooth{get;set;}
 public bool Shake{get;set;}=true;
 public bool Hud{get;set;}=true;
 public bool SnapPreview{get;set;}=true;
 public bool Corners{get;set;}
}
partial class Tools:Application {
 static readonly string Home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Muelle","DesktopTools");
 static string Config=>Path.Combine(Home,"preferences.json");
 Prefs pref=new();
 HwndSource bridge;
 Window panel,hud;
 Process parent;
 string current;
 readonly List<int> keys=new();
 static bool test;
 // Keep default text panels lighter than the live desktop. Image and capture layers
 // are deliberately excluded; only the surrounding chrome uses these brushes.
 static readonly Brush glassCard=Wash(76,(0,"#59FFFFFF"),(.47,"#34E6F3FF"),(1,"#4DDCF1FF"));
 static readonly Brush darkCard=Wash(78,(0,"#31DFECFF"),(.42,"#240A1527"),(1,"#34152D4C"));
 static readonly Brush darkAction=Wash(80,(0,"#47BED6FF"),(.42,"#3B0F233C"),(1,"#4A182948"));
 static readonly Brush glassAction=Wash(77,(0,"#C4FFFFFF"),(.54,"#9FEAF5FF"),(1,"#B2F1F7FF"));
 static readonly Brush glassFloat=Wash(79,(0,"#DCFFFFFF"),(.12,"#B8F3F9FF"),(.52,"#A3EEF6FF"),(.93,"#B0E7F2FF"),(1,"#D9FFFFFF"));
 static bool GlassEnabled{
  get{
   if(SystemParameters.HighContrast)return false;
   try{return Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","EnableTransparency",1) is not 0;}
   catch{return false;}
  }
 }
 static readonly Brush ink=B("#19212F"),muted=B("#566277"),blue=B("#0968D7"),surface=B("#F7F9FC"),line=B("#DEE4ED"),soft=B("#EDF2F9"),white=Brushes.White;
 static Brush B(string hex){var b=(SolidColorBrush)new BrushConverter().ConvertFromString(hex);b.Freeze();return b;}
 static TextBlock T(string text,double size=13,Brush fg=null,bool bold=false)=>new(){
  Text=text,FontSize=size,Foreground=fg??ink,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
  VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
 static StackPanel Stack(params UIElement[] list){var s=new StackPanel();foreach(var x in list)s.Children.Add(x);return s;}
 static Grid Row(UIElement left,UIElement right,double gap=8){
  var g=new Grid();g.ColumnDefinitions.Add(new());g.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
  if(left is FrameworkElement f)f.Margin=new Thickness(0,0,gap,0);
  Grid.SetColumn(right,1);g.Children.Add(left);g.Children.Add(right);return g;
 }
 static Border Card(UIElement content,double pad=13,Brush bg=null,double radius=15)=>new(){Background=bg??(SystemParameters.HighContrast?white:glassCard),CornerRadius=new(radius),Padding=new(pad),Margin=new(0,0,0,9),Child=content};
 static Button Btn(UIElement content,Action go,Brush bg=null,double pad=11,bool highlight=true){
  var b=new Button{Background=bg??(SystemParameters.HighContrast?white:glassAction),BorderThickness=new(0),Padding=new(pad),HorizontalContentAlignment=HorizontalAlignment.Stretch,Content=content,Cursor=Cursors.Hand,Margin=new(2,2,2,3)};
  var border=new FrameworkElementFactory(typeof(Border));border.SetValue(Border.CornerRadiusProperty,new CornerRadius(11));
  border.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Control.BackgroundProperty));border.SetValue(Border.PaddingProperty,new TemplateBindingExtension(Control.PaddingProperty));
  var presenter=new FrameworkElementFactory(typeof(ContentPresenter));presenter.SetValue(ContentPresenter.ContentProperty,new TemplateBindingExtension(ContentControl.ContentProperty));border.AppendChild(presenter);
  var tpl=new ControlTemplate(typeof(Button)){VisualTree=border};
  border.Name="plate";
  var hover=new Trigger{Property=UIElement.IsMouseOverProperty,Value=true};hover.Setters.Add(new Setter(Border.BackgroundProperty,B("#DAEAFE"),"plate"));if(highlight)tpl.Triggers.Add(hover);
  if(highlight){
   var active=new MultiTrigger();
   active.Conditions.Add(new Condition(UIElement.IsMouseOverProperty,true));
   active.Conditions.Add(new Condition(Control.BackgroundProperty,darkAction));
   active.Setters.Add(new Setter(Border.BackgroundProperty,B("#B32B61AF"),"plate"));
   tpl.Triggers.Add(active);
  }
  b.Template=tpl;b.Click+=(_,_)=>go();return b;
 }
 static Button Link(string s,Action go){
  var text=T(s,12,blue,true);text.TextAlignment=TextAlignment.Center;
  return Btn(text,go,SystemParameters.HighContrast?soft:glassAction,8);
 }
 static ToggleButton Switch(bool on) {
  var ctrl=new ToggleButton{Width=38,Height=23,IsChecked=on,VerticalAlignment=VerticalAlignment.Center,Cursor=Cursors.Hand};
  var track=new FrameworkElementFactory(typeof(Border),"track");
  track.SetValue(Border.CornerRadiusProperty,new CornerRadius(12));
  track.SetValue(Border.BackgroundProperty,B("#BBC4D1"));track.SetValue(Border.PaddingProperty,new Thickness(2));
  var knob=new FrameworkElementFactory(typeof(Border),"dot");
  knob.SetValue(Border.HeightProperty,19d);knob.SetValue(Border.WidthProperty,19d);
  knob.SetValue(Border.BackgroundProperty,white);knob.SetValue(Border.CornerRadiusProperty,new CornerRadius(10));
  knob.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Left);
  track.AppendChild(knob);
  var tpl=new ControlTemplate(typeof(ToggleButton)){VisualTree=track};
  var active=new Trigger{Property=ToggleButton.IsCheckedProperty,Value=true};
  active.Setters.Add(new Setter(Border.BackgroundProperty,B("#1B82F2"),"track"));
  active.Setters.Add(new Setter(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Right,"dot"));
  tpl.Triggers.Add(active);ctrl.Template=tpl;return ctrl;
 }
 static TextBlock H(string s){var t=T(s,12,muted,true);t.Margin=new(5,10,0,6);return t;}
 static UniformGrid Group(int cols,params UIElement[] cells){var g=new UniformGrid{Columns=cols};foreach(var c in cells)g.Children.Add(c);return g;}
 static void Later(int ms,Action fn){var t=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(ms)};t.Tick+=(_,_)=>{t.Stop();fn();};t.Start();}
 static Window Float(double width,bool passive=false){
  var w=new Window{Title="Muelle",WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,AllowsTransparency=true,Background=Brushes.Transparent,ShowInTaskbar=false,Topmost=true,ShowActivated=!passive,SizeToContent=SizeToContent.Height,Width=width,FontFamily=new FontFamily("Segoe UI Variable Text, Microsoft YaHei UI"),UseLayoutRounding=true,WindowStartupLocation=WindowStartupLocation.Manual};
  w.SourceInitialized+=(_,_)=>{var h=Handle(w);SetWindowLongW(h,-20,GetWindowLongW(h,-20)|0x80|(passive?0x8000020:0));};
  return w;
 }
 static Border Shell(UIElement inner,int padding=16){
  if(!GlassEnabled){
   var solid=Card(inner,padding,surface,22);solid.Margin=new(13);solid.BorderThickness=new(1);solid.BorderBrush=line;
   return solid;
  }
  var root=Tile(inner,new Thickness(Math.Max(0,padding-1)),null,22);
  root.Margin=new(13);
  var lens=(LensFace)root.Tag;
  lens.Face.Background=glassFloat;
  lens.Face.Effect=new System.Windows.Media.Effects.DropShadowEffect{Color=Color.FromRgb(12,24,48),BlurRadius=14,ShadowDepth=3,Opacity=.22,Direction=270};
  return root;
 }
 // Sample once after the initial layout, before revealing the sheet. Only the
 // sheet's rectangle is read. Its backing image lives for the window lifetime.
 static async void RevealSheet(Window w,Border root){
  try{
   await w.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.Loaded);
   if(!w.IsVisible||root.Tag is not LensFace lens)return;
   var dpi=VisualTreeHelper.GetDpi(root);
   var pt=root.PointToScreen(new Point());
   var bounds=new Drawing.Rectangle((int)Math.Round(pt.X),(int)Math.Round(pt.Y),
    (int)Math.Ceiling(root.ActualWidth*dpi.DpiScaleX),(int)Math.Ceiling(root.ActualHeight*dpi.DpiScaleY));
   var shot=ReadCenterGlass(bounds);
   if(await Task.WhenAny(shot,Task.Delay(85))!=shot)return;
   var image=await shot;
   if(image==null||!w.IsVisible)return;
   w.Opacity=1;
   var layer=await PrepareGlass(image,dpi.DpiScaleX);
   if(layer==null||!w.IsVisible)return;
   await Refract(root,layer,()=>!w.IsVisible);
   if(!w.IsVisible)return;
   // Live performance rows and paged folder contents can change after opening.
   if(lens.Night){
    var body=lens.Inner;
    SizeChangedEventHandler update=(_,_)=>lens.Contrast(true);
    body.SizeChanged+=update;
    w.Closed+=(_,_)=>body.SizeChanged-=update;
   }
  }catch(Exception e)when(e is InvalidOperationException or ArgumentException or ExternalException or NotSupportedException or OperationCanceledException){
   // The translucent fallback is already in place if the monitor disappears.
  }finally{if(w.IsVisible)w.Opacity=1;}
 }
 static void Locate(Window w,Forms.Screen d,bool center=false,bool lower=false){
  var r=d.Bounds;var scale=VisualTreeHelper.GetDpi(w);
  w.Left=(center?(r.Left+r.Right)/2d/scale.DpiScaleX-w.Width/2:r.Right/scale.DpiScaleX-w.Width-1);
  w.Top=lower?r.Bottom/scale.DpiScaleY-w.ActualHeight-94:center?(r.Top+r.Height*.44)/scale.DpiScaleY-w.ActualHeight/2:r.Top/scale.DpiScaleY+27;
 }
 void CloseSheet(){
  if(center!=null&&panel==center.Win){HideCenter(false);return;}
  var w=panel;panel=null;current=null;w?.Close();
 }
 (Window,StackPanel) Sheet(string title,int width=386,bool center=false,bool keep=false){
  CloseSheet();var d=Display;var w=panel=Float(width);current=title;var body=Stack();
  var close=Btn(T("×",16,muted),CloseSheet,soft,5);close.Width=29;close.Height=29;
  var head=Row(T(title,19,ink,true),close);head.Margin=new(5,0,2,10);
  var sc=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Content=body,MaxHeight=Math.Min(805,d.Bounds.Height/VisualTreeHelper.GetDpi(w).DpiScaleY-205)};
  w.Content=Shell(Stack(head,sc));w.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape)CloseSheet();};
  if(!keep)w.Deactivated+=(_,_)=>{if(panel==w)CloseSheet();};
  w.Closed+=(_,_)=>{if(panel==w){panel=null;current=null;}};
  if(test)return (w,body);
  // Recheck focus if another program refuses foreground activation.
  Later(650,()=>{if(panel==w&&!keep&&!w.IsActive&&GetForegroundWindow()!=Handle(w))CloseSheet();});
  var sheet=(Border)w.Content;
  if(sheet.Tag is LensFace)w.Opacity=.001;
  Handle(w);Locate(w,d);w.Show();Locate(w,d,center);
  if(sheet.Tag is LensFace)RevealSheet(w,sheet);
  if(center)w.SizeChanged+=(_,_)=>Locate(w,d,true);
  w.Activate();SetForegroundWindow(Handle(w));
  return (w,body);
 }
 void Note(string text){
  if(test)return;
  var w=Float(354,true);var t=T(text,13,ink,true);t.TextWrapping=TextWrapping.Wrap;w.Content=Shell(t);
  Handle(w);Locate(w,Display);w.Show();Locate(w,Display,true,true);Later(2350,w.Close);
 }
 TextBlock hudText,hudIcon; Border hudBar;DispatcherTimer hudTimeout;
 void ShowHud(int kind,int n,Forms.Screen target=null){
  if(!pref.Hud)return;
  if(hud==null){
   hud=Float(315,true);hudIcon=T("",19,ink);hudIcon.FontFamily=new FontFamily("Segoe Fluent Icons");hudText=T("",13,ink,true);
   var meter=new Grid{Width=149,Height=7,VerticalAlignment=VerticalAlignment.Center,Margin=new(9,0,10,0)};
   meter.Children.Add(new Border{CornerRadius=new(4),Background=B("#DCE4F0")});
   hudBar=new Border{CornerRadius=new(4),Background=blue,HorizontalAlignment=HorizontalAlignment.Left};meter.Children.Add(hudBar);
   var row=new StackPanel{Orientation=Orientation.Horizontal};foreach(UIElement c in new UIElement[]{hudIcon,meter,hudText})row.Children.Add(c);
   hud.Content=Shell(row,13);Handle(hud);
   hudTimeout=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(1050)};
   hudTimeout.Tick+=(_,_)=>{hudTimeout.Stop();hud.Hide();};
  }
  hudIcon.Text=kind==1?(n<=0?"\uE74F":"\uE995"):"\uE706";
  hudText.Text=(kind==1?"":kind==2?"主 ":"副 ")+(n<0?"静音":n+"%");
  hudBar.Width=Math.Clamp(n,0,100)*1.49;
  var screen=target??Display;
  if(kind==1){
   PlaceVolume(screen);
   if(!test)WatchSystemVolume();
  }else{
   RestoreIndicator();
   if(!hud.IsVisible){Locate(hud,screen);hud.Show();}
   Locate(hud,screen,true,true);
  }
  hudTimeout.Stop();hudTimeout.Start();
 }
 void Save(){
  if(test)return;
  try{File.WriteAllText(Config+".new",JsonSerializer.Serialize(pref));File.Move(Config+".new",Config,true);}
  catch{Note("设置保存失败，请检查用户目录。");}
 }
 void Settings(){
  var(w,p)=Sheet("桌面设置",415);
  p.Children.Add(Group(3,Link("桌面堆栈",Stacks),Link("性能详情",Stats),Link("剪贴板",History)));
  p.Children.Add(H("快捷操作"));
  if(!keys.Contains(1)&&!test)p.Children.Add(Card(T("Alt + 反引号已被其他程序占用",12,muted)));
  void Option(string s,string desc,bool on,Action<bool> set){
   var check=Switch(on);
   check.Click+=(_,_)=>{set(check.IsChecked==true);UpdateHooks();Save();WriteMode();};
   var label=T(desc,11.5,muted);label.TextWrapping=TextWrapping.Wrap;label.Margin=new(0,3,0,0);
   p.Children.Add(Card(Row(Stack(T(s,13,ink,true),label),check),11));
  }
  Option("桌面分类堆栈","主屏右侧，滚轮浏览，单击展开并定位。关闭后恢复原图标。",pref.DesktopStacks,v=>{pref.DesktopStacks=v;if(v)Attach();else Detach();});
  Option("Mac 键位  ·  Alt + 反引号","左 Alt 为 ⌘，右 Alt 为 ⌥。Ctrl + 左右切桌面，Win 仍打开开始菜单。",pref.MacKeys,v=>{pref.MacKeys=v;Later(50,Settings);});
  Option("窗口红绿灯","悬停或右键绿灯可平铺和移屏，单击切换全屏，右 Alt 点绿灯可最大化。Shift 暂时隐藏。",pref.Lights,v=>{pref.Lights=v;if(!v)ClearLights();});
  var independent=Switch(pref.PerDisplay);
  independent.Click+=async(_,_)=>{
   bool enable=independent.IsChecked==true;
   independent.IsEnabled=false;
   try{
    if(!enable&&!await DisableLocalSpaces()){independent.IsChecked=pref.PerDisplay;return;}
    pref.PerDisplay=enable;UpdateHooks();Save();WriteMode();
    if(panel==w)Settings();
   }finally{independent.IsEnabled=true;}
  };
  var explain=T("Ctrl + ← / → 切换指针所在屏幕，其他屏幕保持原样。关闭前将恢复独立全屏窗口。",11.5,muted);
  explain.TextWrapping=TextWrapping.Wrap;explain.Margin=new(0,3,0,0);
  p.Children.Add(Card(Row(Stack(T("每块屏幕独立切换",13,ink,true),explain),independent),11));
  if(pref.PerDisplay)Option("全屏保留浏览器标签栏","绿灯和全屏快捷键保留标签与地址栏。关闭后，下次进入全屏使用浏览器的 F11 模式。",pref.KeepBrowserTabs,v=>pref.KeepBrowserTabs=v);
  if(pref.PerDisplay&&pref.MacKeys)Option("本屏空间栏  ·  Ctrl + ↑","当前屏有独立全屏应用时打开，拖动排序。关闭后保留原有快捷键。",pref.SpaceStrip,v=>pref.SpaceStrip=v);
  var sub=T(pref.PerDisplay?"Ctrl + ← / →  切换当前屏":(pref.MacKeys?"Ctrl":"Win + Ctrl")+" + ← / →  切换所有屏幕",12,muted);
  sub.Margin=new(0,4,0,0);
  var combo=keys.Contains(8)?"Ctrl + Alt + Shift + F":"Ctrl + Alt + Enter";
  var block=Stack(T("独立全屏  ·  "+combo,13,ink,true),sub);
  if(!test&&!keys.Contains(7)&&!keys.Contains(8))block.Children.Add(T("快捷键已被占用",12,muted));
  if(!test&&spaces.Count+localFrames.Count>0)block.Children.Add(T($"已管理 {spaces.Count+localFrames.Count} 个全屏窗口",11,muted));
  p.Children.Add(Card(Row(block,Link("恢复窗口",RestoreSpaces)),11));
  Option("大图标 Alt + Tab","默认保留 Windows 原生应用切换器",pref.AltTab,v=>pref.AltTab=v);
  Option("自然滚动  ·  "+(pref.MacKeys?"Mac 键位":"Windows 键位"),"两种键位分别记忆滚动方向。Ctrl + 滚轮仍用于缩放。",NaturalWheel,v=>{if(pref.MacKeys)pref.MacNatural=v;else pref.Reverse=v;});
  Option("平滑滚动","渐进滚动，部分应用可能不支持小步长",pref.Smooth,v=>pref.Smooth=v);
  Option("晃动放大指针","快速左右晃动鼠标，可在双屏定位",pref.Shake,v=>pref.Shake=v);
  Option("音量和亮度浮窗","音量显示在当前屏幕顶部岛下方，亮度显示在底部",pref.Hud,v=>{pref.Hud=v;if(!v){hud?.Hide();RestoreIndicator();}});
  Option("截图预览","4 框选，5 打开截图工具栏。拖动时按住空格平移选区。",pref.SnapPreview,v=>pref.SnapPreview=v);
  Option("右上角通知横幅","普通通知使用 Mac 样式。带回复或操作的通知保留系统按钮。",pref.TopBanners,v=>{pref.TopBanners=v;if(v)StartBanners();else StopBanners();});
  Option("触发角","左上调度中心，右上通知中心，左下桌面堆栈，右下显示桌面。停留 0.6 秒",pref.Corners,v=>pref.Corners=v);
  p.Children.Add(Card(Row(Stack(T("通知中心",13,ink,true),T("Ctrl + Alt + ←   ·   两种键位通用",12,muted)),Link("打开",CalendarPanel)),11));
  p.Children.Add(H("Alt + Shift 快捷键"));
  foreach(var x in new[]{(2,"D   桌面堆栈"),(3,"V   剪贴板"),(4,"4   自选区域截图"),(6,"5   截图工具栏 / 停止录屏"),(5,"M   桌面设置")})
    p.Children.Add(Row(T(x.Item2),T(test?"预览":keys.Contains(x.Item1)?"可用":"快捷键冲突",12,muted)));
 }
 void DispatchAction(int cmd,int value=0){
  if(cmd>=1&&cmd<=3){ShowHud(cmd,value);return;}
  switch(cmd){
   case 10:Outputs();break;case 11:Warm();break;case 12:Quiet();break;case 13:Stacks();break;
   case 14:Stats();break;case 15:Settings();break;case 19:CalendarPanel();break;
  }
 }
 nint Msg(nint hwnd,int msg,nint wp,nint lp,ref bool handled){
  if(msg==0x8137&&wp==20){
   handled=true;
   var owner=GetForegroundWindow();uint input=InputStamp();
   Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(()=>RecallDockWindow(lp,owner,input)));
   return 0;
  }
  if(msg==0x8137){handled=true;int k=(int)wp,v=(int)lp;Dispatcher.BeginInvoke(()=>DispatchAction(k,v));}
  if(msg==0x312){handled=true;switch((int)wp){
   case 1:SwitchLayout();break;case 2:Stacks();break;case 3:History();break;case 4:RequestShot(true);break;case 5:Settings();break;case 6:RequestShot(false);break;case 7:case 8:ToggleSpace();break;
  }}
  return 0;
 }
 protected override void OnStartup(StartupEventArgs e){
  base.OnStartup(e);
  Directory.CreateDirectory(Home);
  try{pref=JsonSerializer.Deserialize<Prefs>(File.ReadAllText(Config))??new();}catch{}
  if(test){RunTests(e.Args);return;}
  if(e.Args.Length==2&&e.Args[0] is "--tagged-target" or "--tagged-secondary"){TestHost(e.Args[1],e.Args[0]=="--tagged-secondary",false,true);return;}
  if(e.Args.Length==2&&e.Args[0] is "--display-target" or "--display-secondary"){TestHost(e.Args[1],e.Args[0]=="--display-secondary",true);return;}
  if(e.Args.Length==2&&e.Args[0] is "--space-target" or "--space-max-target"){TestHost(e.Args[1],e.Args[0]=="--space-max-target");return;}
  if(e.Args.Length==1&&e.Args[0]=="--space-info"){
    var api=new SpaceApi();
    File.WriteAllLines(Path.Combine(AppContext.BaseDirectory,"info.txt"),api.List().Select(id=>$"{id} {id==api.Current} {api.Describe(id)}"));
    Shutdown();return;
  }
  if(e.Args.Length==1&&e.Args[0] is "--space-check" or "--max-check"){test=true;_=Exercise(e.Args[0]=="--max-check");return;}
  if(e.Args.Length==1&&e.Args[0]=="--center-check"){test=centerProbe=true;_=MeasureCenter();return;}
  if(e.Args.Length==1&&e.Args[0]=="--remove-check"){test=true;_=CheckRemoval();return;}
  if(e.Args.Length==1&&e.Args[0]=="--banner-check"){test=true;_=BannerCheck();return;}
  if(e.Args.Length==1&&e.Args[0]=="--shot-check"){test=true;_=ShotChecks();return;}
  if(e.Args.Length==1&&e.Args[0]=="--wheel-page"){test=true;_=WheelPage();return;}
  if(e.Args.Length==1&&e.Args[0]=="--wheel-check"){test=true;_=CheckWheel();return;}
  if(e.Args.Length==1&&e.Args[0]=="--browser-check"){test=true;browserProbe=true;_=BrowserChecks();return;}
  if(e.Args.Length==1&&e.Args[0] is "--display-check" or "--integrated-check"){test=true;_=DisplayChecks(e.Args[0]=="--integrated-check");return;}
  if(e.Args.Length==1&&e.Args[0]=="--desk-check"){CheckLiveDesk();return;}
  if(e.Args.Length!=1||!int.TryParse(e.Args[0],out int id)){Shutdown();return;}
  parent=Process.GetProcessById(id);
  if(!parent.ProcessName.Equals("muelle",StringComparison.OrdinalIgnoreCase)){Shutdown();return;}
  parent.Exited+=(_,_)=>Dispatcher.BeginInvoke(Shutdown);parent.EnableRaisingEvents=true;
  bridge=new HwndSource(new HwndSourceParameters("Muelle.SurfaceBridge.1229"){WindowStyle=unchecked((int)0x80000000),ExtendedWindowStyle=0x80,Height=0,Width=0});
  bridge.AddHook(Msg);
  foreach(var k in new[]{(1,1,192),(2,5,68),(3,5,86),(4,5,52),(5,5,77),(6,5,53),(7,3,13)}){
    if(RegisterHotKey(bridge.Handle,k.Item1,k.Item2|0x4000,k.Item3))keys.Add(k.Item1);
  }
  if(!keys.Contains(7)&&RegisterHotKey(bridge.Handle,8,0x4007,70))keys.Add(8);
  File.WriteAllText(Path.Combine(Home,"session.txt"),$"{DateTime.Now:s} • keys {string.Join(',',keys)}");
  if(!test)_=Task.Run(()=>Pressure(false));
  _=Task.Run(ClearStaleDrops);StartPointer();UpdateHooks();StartDesk();StartSpaces();StartDisplays();StartBanners();
  WriteMode();
  Later(3800,()=>Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(PrimeCenter)));
 }
 protected override void OnExit(ExitEventArgs e){
  WatchAppActivation(false);
  PublishParkedWindows(Guid.Empty);
  CloseSpaceStrip();
  StopMovie(true);RestoreIndicator();StopBanners();ClearLights();StopDesk();ReleaseHooks();if(bridge!=null){foreach(int k in keys)UnregisterHotKey(bridge.Handle,k);bridge.Dispose();}
  base.OnExit(e);
 }
 [STAThread] static void Main(string[] args){
  SetProcessDpiAwarenessContext(-4);
  if(args.Length==1&&args[0]=="--pressure-history"){Pressure(true);return;}
  if(args.Length>0&&args[0]=="--guard-icons"){GuardIcons(args);return;}
  test=args.Length>0&&args[0]=="--test";
  var app=new Tools{ShutdownMode=ShutdownMode.OnExplicitShutdown};
  app.DispatcherUnhandledException+=(_,e)=>{
   try{File.AppendAllText(Path.Combine(Home,"errors.log"),DateTime.Now.ToString("s")+" "+e.Exception.GetType().Name+" "+e.Exception.TargetSite?.Name+"\n");}catch{}
   e.Handled=true;if(test||app.bridge==null)app.Shutdown(1);
  };
  Environment.ExitCode=app.Run();
 }
}

