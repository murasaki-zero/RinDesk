using Shapes=System.Windows.Shapes;
partial class Tools {
 // Keep a recognizable fallback for protected or not-yet-seen spaces.
 static FrameworkElement SpacePicture(SpaceTile tile,out StackPanel lights){
  lights=null;
  var art=new Canvas{Width=144,Height=80,Clip=new RectangleGeometry(new Rect(0,0,144,80),10,10)};
  void Put(FrameworkElement child,double x,double y){
   Canvas.SetLeft(child,x);Canvas.SetTop(child,y);art.Children.Add(child);
  }
  if(tile.Preview!=null){
   art.Background=B("#20232C");
   var picture=new Image{Source=tile.Preview,Width=144,Height=80,Stretch=Stretch.Uniform};
   RenderOptions.SetBitmapScalingMode(picture,BitmapScalingMode.HighQuality);
   Put(picture,0,0);
   if(!tile.Desktop)Put(new Border{Width=20,Height=20,CornerRadius=new(5),Background=B("#CDF9FAFF"),
    Child=IconAt(tile.File,16)},120,56);
  }else if(tile.Desktop){
   art.Background=Wash(65,(0,"#AAE2FF"),(.43,"#DBC4FA"),(1,"#FFAE9B"));
   Put(new Shapes.Path{Data=Geometry.Parse("M0,23 C42,54 59,62 105,27 Q130,8 144,12 V80 H0Z"),
    Fill=Wash(78,(0,"#A38FFF"),(.45,"#6153EB"),(1,"#29438F"))},0,0);
   Put(new Shapes.Path{Data=Geometry.Parse("M0,39 C48,65 59,77 144,50 V80 H0Z"),
    Fill=Wash(62,(0,"#77EBFF"),(.4,"#4377E5"),(1,"#132D82"))},0,0);
   Put(new Border{Width=144,Height=5,Background=B("#96FFFFFF")},0,0);
   Put(new Border{Width=66,Height=12,CornerRadius=new(4),Background=glassCard,BorderBrush=rim,BorderThickness=new(.6)},39,64);
   int i=0;
   foreach(var c in new[]{"#2C8AF4","#FFF6DC","#40C67C","#FFA630","#FA6064","#D3C5FF","#4788FF"})
    Put(new Border{Width=7,Height=7,Background=B(c),CornerRadius=new(2)},41.5+i++*9,66.5);
  }else{
   art.Background=Wash(72,(0,"#E1F4FF"),(.6,"#F1F3FF"),(1,"#BCCCFA"));
   Put(new Border{Width=144,Height=12,Background=B("#A7FFFFFF")},0,0);
   lights=new StackPanel{Orientation=Orientation.Horizontal};
   foreach(var c in new[]{"#FF6059","#FFBE31","#2CC840"})
    lights.Children.Add(new Shapes.Ellipse{Width=3.5,Height=3.5,Fill=B(c),Margin=new(0,0,2.5,0)});
   Put(lights,7,4.25);
   var icon=IconAt(tile.File,32);
   icon.Effect=new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=5,ShadowDepth=2,Direction=270,Opacity=.18};
   Put(new Grid{Width=40,Height=40,Children={icon}},52,26);
  }
  return new Viewbox{Child=art,Stretch=Stretch.Uniform};
 }
 static void SpaceShift(TranslateTransform transform,DependencyProperty axis,double to,bool animate){
  double old=(double)transform.GetValue(axis);
  transform.BeginAnimation(axis,null);transform.SetValue(axis,to);
  if(!animate||!MotionEnabled||Math.Abs(old-to)<.25)return;
  transform.BeginAnimation(axis,new DoubleAnimation(old,to,TimeSpan.FromMilliseconds(135)){
   FillBehavior=FillBehavior.Stop,EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});
 }
 FrameworkElement SpaceStripContent(SpaceTile[] items,int current,int selected,double availableWidth,
   Action<int> pick,Action<int> exit,Action<int,int> reorder,Action<int> hover){
  if(items.Length==0)return new Border();
  double available=double.IsFinite(availableWidth)?Math.Max(1,availableWidth):items.Length*208d;
  double pitch=Math.Clamp(Math.Floor(available/items.Length),150,208);
  double height=Math.Ceiling((pitch-16)*80/144)+46;
  var row=new StackPanel{Orientation=Orientation.Horizontal,Background=Brushes.Transparent};
  var view=new ScrollViewer{Content=row,Focusable=false,Height=height,Width=Math.Min(available,pitch*items.Length),
   CanContentScroll=false,HorizontalScrollBarVisibility=ScrollBarVisibility.Hidden,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled};
  var tiles=new List<Grid>();var frames=new List<Border>();var shifts=new List<TranslateTransform>();
  var exits=new List<Button>();
  var stroke=B("#2080FF");var focus=B("#78B3FF");
  int chosen=Math.Clamp(selected,0,items.Length-1),hot=-1,source=-1,target=-1;
  bool dragging=false;
  double startOffset=0;Point origin=default,lastPointer=default;
  DispatcherTimer edge=null;
  void Highlight(int i){
   if(i<0||i>=tiles.Count)return;
   bool active=chosen==i;
   frames[i].BorderBrush=i==current?stroke:active?focus:rim;
   frames[i].BorderThickness=new(i==current?2.5:active?2:1);
   if(exits[i]!=null)exits[i].Visibility=hot==i&&!dragging?Visibility.Visible:Visibility.Hidden;
   SpaceShift(shifts[i],TranslateTransform.YProperty,active?-3:0,view.IsLoaded);
  }
  void Select(int i){
   if(i==chosen||source>=0)return;
   int prev=chosen;chosen=i;
   Highlight(prev);Highlight(i);hover(i);
  }
  void Scroll(double delta){
   view.ScrollToHorizontalOffset(Math.Clamp(view.HorizontalOffset+delta,0,view.ScrollableWidth));
  }
  void Reset(){
   if(source<0)return;
   edge?.Stop();
   int from=source;source=-1;target=-1;dragging=false;
   var tile=tiles[from];
   if(tile.IsMouseCaptured)tile.ReleaseMouseCapture();
   Panel.SetZIndex(tile,0);tile.Cursor=Cursors.Hand;tile.Opacity=1;
   for(int j=0;j<tiles.Count;j++){
    SpaceShift(shifts[j],TranslateTransform.XProperty,0,true);
    Highlight(j);
   }
  }
  void Drag(Point p){
   double dx=p.X-origin.X+view.HorizontalOffset-startOffset;
   dx=Math.Clamp(dx,-source*pitch,(items.Length-1-source)*pitch);
   SpaceShift(shifts[source],TranslateTransform.XProperty,dx,false);
   int next=Math.Clamp(source+(int)Math.Round(dx/pitch),0,items.Length-1);
   if(next!=target){
    target=next;
    for(int j=0;j<items.Length;j++){
     if(j==source)continue;
     double shift=j>source&&j<=target?-pitch:j<source&&j>=target?pitch:0;
     SpaceShift(shifts[j],TranslateTransform.XProperty,shift,true);
    }
   }
   if(view.ScrollableWidth<=0)return;
   bool left=p.X<24&&view.HorizontalOffset>0;
   bool right=p.X>view.ActualWidth-24&&view.HorizontalOffset<view.ScrollableWidth;
   if(!left&&!right){edge?.Stop();return;}
   if(edge==null){
    edge=new DispatcherTimer(DispatcherPriority.Input){Interval=TimeSpan.FromMilliseconds(36)};
    edge.Tick+=(_,_)=>{
     if(!dragging||!view.IsLoaded){edge.Stop();return;}
     var pt=Mouse.GetPosition(view);
     if(pt.X<24)Scroll(-16);else if(pt.X>view.ActualWidth-24)Scroll(16);
     Drag(pt);
    };
   }
   if(!edge.IsEnabled)edge.Start();
  }
  for(int index=0;index<items.Length;index++){
   int i=index;
   var item=items[i];
   var shift=new TranslateTransform();shifts.Add(shift);
   var tile=new Grid{Width=pitch,Height=height,Background=Brushes.Transparent,Cursor=Cursors.Hand,RenderTransform=shift};
   tiles.Add(tile);row.Children.Add(tile);
   var frame=new Border{Width=pitch-12,Height=(pitch-16)*80/144+4,Background=glassCard,CornerRadius=new(12),
    Child=SpacePicture(item,out var lamps),VerticalAlignment=VerticalAlignment.Center,Margin=new(0,0,0,18)};
   frames.Add(frame);tile.Children.Add(frame);
   var label=Centered(item.Name,12.5,ink,i==current);
   label.MaxWidth=pitch-26;
   var caption=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Bottom,Margin=new(0,0,0,4)};
   if(i==current)caption.Children.Add(new Shapes.Ellipse{Width=7,Height=7,Fill=stroke,Margin=new(0,0,5,0)});
   caption.Children.Add(label);tile.Children.Add(caption);
   System.Windows.Automation.AutomationProperties.SetName(tile,item.Name+(i==current?"，当前空间":""));
   Button leave=null;
   frame.ToolTip=item.Name+"  ·  拖动或按 Shift + ← / → 调整顺序";
   if(!item.Desktop){
    var symbol=Centered("\uE73F",12,white,true);
    symbol.FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
    leave=Btn(symbol,()=>exit(i),B("#EA26354E"),0,false);
    leave.Width=leave.Height=22;leave.Focusable=false;leave.HorizontalAlignment=HorizontalAlignment.Left;
    leave.VerticalAlignment=VerticalAlignment.Top;leave.Margin=new(2,(height-18-frame.Height)/2-6,0,0);
    leave.ToolTip="退出全屏，保留窗口";
    System.Windows.Automation.AutomationProperties.SetName(leave,"退出全屏 "+item.Name);
    tile.Children.Add(leave);
   }
   exits.Add(leave);Highlight(i);
   tile.MouseEnter+=(_,_)=>{hot=i;if(lamps!=null)lamps.Visibility=Visibility.Hidden;Highlight(i);};
   tile.MouseLeave+=(_,_)=>{if(hot==i)hot=-1;if(lamps!=null)lamps.Visibility=Visibility.Visible;Highlight(i);};
   tile.MouseLeftButtonDown+=(_,e)=>{
    if(source!=-1||leave?.IsMouseOver==true||!tile.CaptureMouse())return;
    e.Handled=true;origin=e.GetPosition(view);startOffset=view.HorizontalOffset;source=target=i;
   };
   tile.LostMouseCapture+=(_,_)=>{if(source==i)Reset();};
   tile.MouseMove+=(_,e)=>{
    var p=e.GetPosition(view);
    if(source<0){
     if(p!=lastPointer&&view.IsLoaded&&e.LeftButton==MouseButtonState.Released)Select(i);
     lastPointer=p;return;
    }
    if(source!=i||!tile.IsMouseCaptured)return;
    if(e.LeftButton!=MouseButtonState.Pressed){Reset();return;}
    if(!dragging){
     if(Math.Abs(p.X-origin.X)<SystemParameters.MinimumHorizontalDragDistance&&Math.Abs(p.Y-origin.Y)<SystemParameters.MinimumVerticalDragDistance)return;
     if(items.Length<=1){Reset();return;}
     dragging=true;Panel.SetZIndex(tile,1);tile.Cursor=Cursors.SizeAll;tile.Opacity=.88;Highlight(i);
    }
    Drag(p);e.Handled=true;
   };
   tile.MouseLeftButtonUp+=(_,e)=>{
    if(source!=i||!tile.IsMouseCaptured)return;
    e.Handled=true;
    int to=target;bool drop=dragging;
    var p=e.GetPosition(tile);
    bool inside=p.X>=0&&p.X<tile.ActualWidth&&p.Y>=0&&p.Y<tile.ActualHeight;
    Reset();
    if(drop){if(i!=to&&p.Y>=-16&&p.Y<=tile.ActualHeight+16)reorder(i,to);}
    else if(inside)pick(i);
   };
  }
  view.Loaded+=(_,_)=>{
   // Keyboard navigation can replace the row under an already tinted shell.
   foreach(var lens in FacesFromParent(view))if(lens.Night)lens.Contrast(true);
   lastPointer=Mouse.GetPosition(view);
   view.ScrollToHorizontalOffset(Math.Clamp((chosen+.5)*pitch-view.Width/2,0,view.ScrollableWidth));
  };
  view.PreviewMouseWheel+=(_,e)=>{
   e.Handled=true;
   if(source<0)Scroll(-pitch*e.Delta/120);
  };
  view.Unloaded+=(_,_)=>Reset();
  return view;
 }
}
