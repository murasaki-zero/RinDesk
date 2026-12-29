partial class Tools {
 [DllImport("dwmapi")]static extern int DwmSetWindowAttribute(nint hwnd,int attribute,ref int value,int size);
 static Color Tone(string hex)=>(Color)ColorConverter.ConvertFromString(hex);
 static LinearGradientBrush Wash(double angle,params (double At,string Hex)[] stops){
  var brush=new LinearGradientBrush{StartPoint=new(0,0),EndPoint=new(Math.Cos(angle*Math.PI/180),Math.Sin(angle*Math.PI/180))};
  foreach(var s in stops)brush.GradientStops.Add(new GradientStop(Tone(s.Hex),s.At));
  brush.Freeze();return brush;
 }
 static readonly Brush rim=Wash(58,(0,"#FCFFFFFF"),(.27,"#8CFFFFFF"),(.54,"#2EA0AAB6"),(.82,"#6AFFFFFF"),(1,"#DBFFFFFF"));
 static readonly Brush crystal=Wash(64,(0,"#4DFFFFFF"),(.21,"#14FFFFFF"),(.52,"#06F7FCFF"),(.88,"#0FF4FAFF"),(1,"#34FFFFFF"));
 static readonly Brush second=B("#425169");
 static Border Tile(UIElement child,Thickness padding,Brush tint=null,double radius=25){
  var inner=new Border{CornerRadius=new(radius-1),Padding=padding,Child=child,Background=tint??crystal};
  var lens=new LensFace{Inner=inner,Face=new Border{Background=B("#BFD8E6F4"),CornerRadius=new(radius-1),IsHitTestVisible=false},Radius=radius-1};
  var layers=new Grid();layers.Children.Add(lens.Face);layers.Children.Add(inner);
  var reflect=new Border{CornerRadius=new(radius-1),BorderThickness=new(1.15),BorderBrush=Wash(63,(0,"#CAFFFFFF"),(.18,"#2DFFFFFF"),(.62,"#1823405E"),(1,"#75FFFFFF")),IsHitTestVisible=false};
  layers.Children.Add(reflect);
  var glint=new RadialGradientBrush{RadiusX=.42,RadiusY=.82};
  glint.GradientStops.Add(new(Colors.White,0));
  glint.GradientStops.Add(new(Tone("#ABFFFFFF"),.42));
  glint.GradientStops.Add(new(Tone("#00FFFFFF"),1));
  var sheen=new RadialGradientBrush{RadiusX=.39,RadiusY=.77};
  sheen.GradientStops.Add(new(Tone("#26FFFFFF"),0));
  sheen.GradientStops.Add(new(Tone("#00FFFFFF"),1));
  var edge=new Border{BorderBrush=glint,BorderThickness=new(1.5),CornerRadius=new(radius-1),Background=sheen,IsHitTestVisible=false,Visibility=Visibility.Hidden};
  layers.Children.Add(edge);
  // A local highlight refracts along the bevel, only in response to pointer movement.
  long lastMove=0;
  layers.MouseMove+=(_,e)=>{
   long now=Environment.TickCount64;
   if(now-lastMove<32||layers.ActualWidth<1||layers.ActualHeight<1)return;
   lastMove=now;
   var p=e.GetPosition(layers);
   var point=new Point(p.X/layers.ActualWidth,p.Y/layers.ActualHeight);
   glint.Center=glint.GradientOrigin=sheen.Center=sheen.GradientOrigin=point;
   edge.Visibility=Visibility.Visible;
  };
  layers.MouseLeave+=(_,_)=>edge.Visibility=Visibility.Hidden;
  var tile=new Border{CornerRadius=new(radius),BorderThickness=new(1.1),BorderBrush=rim,Child=layers,Margin=new(0,0,0,10),Tag=lens};
  lens.Face.Effect=new System.Windows.Media.Effects.DropShadowEffect{Direction=270,ShadowDepth=2,BlurRadius=8,Opacity=.19,Color=Color.FromRgb(17,34,60)};
  return tile;
 }
 static TextBlock Centered(string text,double size,Brush color=null,bool bold=false){
  var v=T(text,size,color,bold);v.TextAlignment=TextAlignment.Center;return v;
 }
 static Button CenterIcon(string code,string hint,Action go,double size=29,bool clear=false){
  var t=Centered(code,12.5,ink);t.FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
  var b=Btn(t,go,clear?Brushes.Transparent:B("#A9FFFFFF"),0);
  b.Width=b.Height=size;b.ToolTip=hint;b.Margin=new(2,0,2,0);
  System.Windows.Automation.AutomationProperties.SetName(b,hint);
  return b;
 }
 bool OpenCenter(Window w,Forms.Screen display,StackPanel content,Action refresh,out ScrollViewer view,bool verify=false,Button edit=null){
  var head=T("通知中心",18,ink,true);
  var actions=Group(2,CenterIcon("\uE72C","更新天气和通知",refresh),CenterIcon("\uE711","关闭  Esc",CloseCenter));
  var tools=new StackPanel{Orientation=Orientation.Horizontal};
  if(edit!=null)tools.Children.Add(edit);
  tools.Children.Add(actions);
  void CloseCenter(){if(w.IsVisible&&panel==w)HideCenter(true);}
  var title=Tile(Row(head,tools),new Thickness(17,7,7,7),null,24);
  if(!test||verify||centerProbe)Handle(w);
  var scale=VisualTreeHelper.GetDpi(w).DpiScaleY;
  view=new ScrollViewer{Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
    MaxHeight=Math.Min(853,Math.Max(265,display.Bounds.Height/scale-184)),PanningMode=PanningMode.VerticalOnly};
  var root=new Border{Padding=new(10,7,10,4),Child=Stack(title,view),Background=Brushes.Transparent};
  w.Content=root;
  w.PreviewKeyDown+=(_,e)=>{
   if(e.Key!=Key.Escape)return;
   e.Handled=true;
   if(e.IsRepeat)return;
   if(center?.Win==w&&CancelCardAction(center))return;
   CloseCenter();
  };
  return w.AllowsTransparency;
 }
}
