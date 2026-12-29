using Shape=System.Windows.Shapes;
using RectI=System.Drawing.Rectangle;
partial class Tools {
 partial class CaptureStudio {
  readonly Button[] modes=new Button[5];
  readonly string[] names={"截取整个屏幕","截取所选窗口","截取所选部分","录制整个屏幕","录制所选部分"};
  readonly Border bar,menu;
  readonly StackPanel choices=new();
  readonly TextBlock actionTitle=Centered("截取",14,white,true);
  readonly Button action,options;
  readonly Border hint;
  readonly TextBlock hintText=Centered("",12,white,true);
  static void Place(Canvas parent,UIElement child,double x,double y){
   parent.Children.Add(child);Canvas.SetLeft(child,x);Canvas.SetTop(child,y);
  }
  static Border Glass(UIElement content,double radius,Thickness padding){
   return new Border{Child=content,CornerRadius=new(radius),Padding=padding,
    Background=GlassEnabled?glassFloat:white,
    BorderThickness=new(1.2),BorderBrush=rim,
    Effect=new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=22,Color=Color.FromRgb(10,18,36),Direction=270,ShadowDepth=4,Opacity=.28}};
  }
  static UIElement Glyph(int mode){
   var canvas=new Canvas{Width=34,Height=30};
   bool area=mode==2||mode==4,record=mode>2;
   var stroke=B("#2A3443");
   var rect=new Shape.Rectangle{Width=30,Height=21,RadiusX=3.3,RadiusY=3.3,Stroke=stroke,StrokeThickness=1.8,
    Fill=area?Brushes.Transparent:Wash(70,(0,"#6CFDFEFF"),(1,"#4E9EC2F0"))};
   if(area)rect.StrokeDashArray=new DoubleCollection{2.4,1.65};
   Place(canvas,rect,1.5,3.5);
   if(mode==1){
    Place(canvas,new Shape.Rectangle{Width=28,Height=4,Fill=B("#49243445"),RadiusX=1.5,RadiusY=1.5},2.5,4.5);
    for(int i=0;i<3;i++)Place(canvas,new Shape.Ellipse{Width=1.9,Height=1.9,Fill=stroke},4.5+i*3.2,5.5);
    Place(canvas,new Shape.Path{Data=Geometry.Parse("M0,0 L2.5,12 5.2,9.1 8.5,13.8 11,12 7.9,7.6 12,6 Z"),Fill=stroke,Stroke=white,StrokeThickness=1,StrokeLineJoin=PenLineJoin.Round},19,13);
   }
   if(mode==0||mode==3)Place(canvas,new Shape.Path{Stroke=stroke,StrokeThickness=1.8,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,
     Data=Geometry.Parse("M16.5,24 L16.5,27.5 M10.5,27.5 H22.5")},0,0);
   if(record)Place(canvas,new Shape.Ellipse{Width=13,Height=13,Fill=B("#F44543"),Stroke=B("#FFF8FAFC"),StrokeThickness=2},21,16);
   else if(mode==2)foreach(var x in new[]{0,28})foreach(var y in new[]{2,21})
    Place(canvas,new Shape.Rectangle{Width=5,Height=5,Fill=white,Stroke=stroke,StrokeThickness=1.35,RadiusX=1,RadiusY=1},x,y);
   return canvas;
  }
  static Button Tool(UIElement content,string name,double width,Action click,bool highlight=true){
   var b=Btn(content,click,Brushes.Transparent,0,highlight);
   b.Width=width;b.Height=44;b.Margin=new(1,0,1,0);
   b.Focusable=false;
   if(content is FrameworkElement e){e.HorizontalAlignment=HorizontalAlignment.Center;e.VerticalAlignment=VerticalAlignment.Center;}
   System.Windows.Automation.AutomationProperties.SetName(b,name);return b;
  }
  static Border Divide()=>new(){Width=1,Height=29,Margin=new(8,0,8,0),Background=B("#3F354153"),VerticalAlignment=VerticalAlignment.Center};
  Border BuildBar(out Button go,out Button opts){
   var row=new StackPanel{Orientation=Orientation.Horizontal};
   var cross=new Shape.Path{Data=Geometry.Parse("M1 1 L10 10 M1 10 L10 1"),Width=12,Height=12,Stroke=B("#34404E"),StrokeThickness=1.75,
     StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round};
   var stop=new Border{Child=cross,Background=B("#2038475C"),Width=26,Height=26,CornerRadius=new(13)};
   row.Children.Add(Tool(stop,"取消截屏",38,Close));row.Children.Add(Divide());
   for(int i=0;i<5;i++){
    int which=i;
    if(i==3)row.Children.Add(Divide());
    var b=modes[i]=Tool(Glyph(i),names[i],56,()=>Change(which));
    b.MouseEnter+=(_,_)=>{
     if(menu.IsVisible||counting)return;
     hintText.Text=which is 2 or 4?names[which]+"  ·  拖动时按住空格平移\n方向键微调  ·  按住 Shift 每次移动 10 像素":names[which];
     hint.Visibility=Visibility.Visible;
     hint.Measure(new Size(320,90));
     var pt=b.TranslatePoint(new Point(b.ActualWidth/2,0),surface);
     Canvas.SetLeft(hint,Math.Clamp(pt.X-hint.DesiredSize.Width/2,monitor.X-bounds.X,
       Math.Max(monitor.X-bounds.X,monitor.Right-bounds.X-hint.DesiredSize.Width)));
     Canvas.SetTop(hint,Canvas.GetTop(bar)-hint.DesiredSize.Height-9);
    };
    b.MouseLeave+=(_,_)=>hint.Visibility=Visibility.Collapsed;
    row.Children.Add(b);
   }
   row.Children.Add(Divide());
   var label=new StackPanel{Orientation=Orientation.Horizontal};
   label.Children.Add(T("选项",14,ink,true));
   label.Children.Add(new Shape.Path{Data=Geometry.Parse("M1,1 L5,5 9,1"),Stroke=ink,StrokeThickness=1.7,
    Width=11,Height=7,Margin=new(7,2,0,0),StrokeLineJoin=PenLineJoin.Round,VerticalAlignment=VerticalAlignment.Center});
   opts=Tool(label,"截屏与录制选项",77,ToggleMenu);
   row.Children.Add(opts);
   go=Tool(actionTitle,"截取",80,Commit,false);
   go.Height=38;go.Margin=new(7,0,3,0);go.VerticalAlignment=VerticalAlignment.Center;
   go.MouseEnter+=(_,_)=>actionTitle.Opacity=.8;go.MouseLeave+=(_,_)=>actionTitle.Opacity=1;
   row.Children.Add(go);
   return Glass(row,22,new(8,7,8,7));
  }
  void UpdateBar(){
   var selected=Wash(90,(0,"#5975A4D9"),(1,"#76648DAF"));
   for(int i=0;i<5;i++)modes[i].Background=mode==i?selected:Brushes.Transparent;
   actionTitle.Text=Video?"录制":"截取";
   System.Windows.Automation.AutomationProperties.SetName(action,actionTitle.Text);
   action.Background=Video?Wash(90,(0,"#F55049"),(1,"#D9272F")):Wash(90,(0,"#268BFF"),(1,"#0066E7"));
   options.Background=menu.Visibility==Visibility.Visible?selected:Brushes.Transparent;
   action.IsEnabled=mode!=1||target!=null;
   action.Opacity=action.IsEnabled?1:.45;
  }
  void ShowOptions(){
   choices.Children.Clear();
   void Head(string s){
    var label=T(s,11.5,muted,true);label.Margin=new(11,7,8,4);choices.Children.Add(label);
   }
   void Choice(string name,bool check,Action fn){
    var tick=Centered(check?"✓":"",15,blue,true);tick.Width=24;
    var row=new StackPanel{Orientation=Orientation.Horizontal};
    row.Children.Add(tick);row.Children.Add(T(name,13.5,ink));
    var b=Btn(row,()=>{fn();ShowOptions();},Brushes.Transparent,5);
    b.Margin=new(0);b.Focusable=false;choices.Children.Add(b);
   }
   Head("计时器");
   foreach(int sec in new[]{0,5,10})Choice(sec==0?"无":sec+" 秒",delay==sec,()=>delay=sec);
   choices.Children.Add(new Border{Margin=new(10,6,10,1),Height=1,Background=B("#28324B63")});
   if(Video){
    Head("录屏  ·  无声 MP4");
    Choice("显示鼠标指针",includeMouse,()=>includeMouse=!includeMouse);
    var save=T("保存到「视频 / Captures」",12,muted);save.Margin=new(11,5,6,7);choices.Children.Add(save);
   }else{
    Head("截屏完成后");
    Choice("同时复制到剪贴板",copy,()=>copy=!copy);
    var post=T(app.pref.SnapPreview?"显示可拖动的缩略图":"直接打开标注编辑器",12,muted);
    post.Margin=new(11,5,6,7);choices.Children.Add(post);
   }
   hint.Visibility=Visibility.Collapsed;
   menu.Visibility=Visibility.Visible;Position();UpdateBar();
  }
  void HideOptions(){menu.Visibility=Visibility.Collapsed;UpdateBar();}
  void ToggleMenu(){if(menu.Visibility==Visibility.Visible)HideOptions();else ShowOptions();}
  readonly Dictionary<RectI,Brush> barGlass=new();
  void CoatBar(double scale){
   if(!GlassEnabled)return;
   var rect=new RectI(bounds.X+(int)Canvas.GetLeft(bar),bounds.Y+(int)Canvas.GetTop(bar),
     (int)Math.Ceiling(bar.DesiredSize.Width),(int)Math.Ceiling(bar.DesiredSize.Height));
   if(!barGlass.TryGetValue(rect,out var brush)){
    brush=Wash(85,(0,"#D9FFFFFF"),(.48,"#9DEBF5FF"),(1,"#C4E9F2FF"));
    // Sample just the toolbar footprint before showing the selection overlay.
    if(!win.IsVisible&&!test&&monitor.Contains(rect)){
     try{
      var lens=new Backdrop(Grab(rect),scale);
      var box=new Rect(0,0,rect.Width/scale,rect.Height/scale);
      var image=lens.Bend(box,22);
      var layers=new DrawingGroup();
      using(var dc=layers.Open()){
       dc.DrawImage(image,box);
       dc.DrawRectangle(Wash(90,(0,"#6DFFFFFF"),(.16,"#24FFFFFF"),(.54,"#0EEAF5FF"),(.91,"#20E4F2FF"),(1,"#6BFFFFFF")),null,box);
      }
      brush=new DrawingBrush(layers){Stretch=Stretch.Fill};brush.Freeze();
     }catch(Exception e) when(e is System.ComponentModel.Win32Exception or ArgumentException or InvalidOperationException or ExternalException or NotSupportedException){}
    }
    barGlass[rect]=brush;
   }
   bar.Background=brush;
  }
  void Position(){
   double scale=Math.Min(Math.Max(1,ScreenScale(monitor)),Math.Max(.47,(monitor.Width-36)/565d));
   void LocateOnScreen(Border panel,double offset,double bottom){
    panel.LayoutTransform=new ScaleTransform(scale,scale);
    panel.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
    double x=monitor.X-bounds.X+(monitor.Width-panel.DesiredSize.Width)*.5+offset*scale;
    Canvas.SetLeft(panel,Math.Round(Math.Clamp(x,monitor.X-bounds.X+5,Math.Max(monitor.X-bounds.X+5,monitor.Right-bounds.X-panel.DesiredSize.Width-5))));
    Canvas.SetTop(panel,Math.Round(bottom-panel.DesiredSize.Height));
   }
   LocateOnScreen(bar,0,monitor.Bottom-bounds.Y-37*scale);
   CoatBar(scale);
   if(menu.Visibility==Visibility.Visible)LocateOnScreen(menu,150,Canvas.GetTop(bar)-10*scale);
  }
 }
}
