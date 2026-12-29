using RectI=System.Drawing.Rectangle;
using Pixel=System.Drawing.Point;
using Shape=System.Windows.Shapes;
partial class Tools {
 [DllImport("shcore")]static extern int GetDpiForMonitor(nint monitor,int type,out uint dx,out uint dy);
 static double ScreenScale(RectI screen)=>GetDpiForMonitor(MonitorFromPoint(new(screen.Left+screen.Width/2,screen.Top+screen.Height/2),2),0,out var dpi,out _)==0?dpi/96d:1;
 partial class CaptureStudio {
  readonly Tools app;
  readonly RectI bounds;
  RectI monitor,choice,prior;
  int mode=1,delay;
  bool copy,closed,counting,includeMouse=true,waiting;
  bool Video=>mode>=3;
  bool Region=>mode is 2 or 4;
  AreaDrag drag;
  readonly Dictionary<RectI,RectI> regions=new();
  ShotCandidate pressed,target;
  List<ShotCandidate> hits=new();
  readonly Window win;
  readonly Canvas surface,stage,picker;
  readonly Action paint;
  readonly Border[] grips=new Border[8];
  readonly Border outline,dimensions;
  readonly Shape.Path shade;
  readonly TextBlock size=Centered("",12,white,true);
  readonly DispatcherTimer refresh=new(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(340)};
  public CaptureStudio(Tools app,RectI area,Forms.Screen display){
   this.app=app;bounds=area;monitor=display.Bounds;
   win=Float(area.Width);win.SizeToContent=SizeToContent.Manual;win.Left=area.X;win.Top=area.Y;win.Height=area.Height;
   win.Title="Muelle 截屏与录制";win.Cursor=Cursors.Arrow;
   surface=new Canvas{Width=area.Width,Height=area.Height,ClipToBounds=true};
   stage=new Canvas{Width=area.Width,Height=area.Height,Background=B("#01000000"),ClipToBounds=true};
   surface.Children.Add(stage);
   picker=PickerSurface(area,()=>target,Cursor,out paint,()=>stage.IsMouseOver);
   picker.IsHitTestVisible=false;stage.Children.Add(picker);
   shade=new Shape.Path{Fill=B("#72091323"),IsHitTestVisible=false};
   outline=new Border{BorderBrush=white,BorderThickness=new(1.5),IsHitTestVisible=false};
   stage.Children.Add(shade);stage.Children.Add(outline);
   for(int i=0;i<grips.Length;i++){
    var dot=grips[i]=new Border{Background=white,BorderBrush=B("#83263042"),BorderThickness=new(1),Width=10,Height=10,CornerRadius=new(5),IsHitTestVisible=false};
    stage.Children.Add(dot);
   }
   dimensions=Card(size,7,B("#E2212733"),10);dimensions.Margin=new(0);dimensions.IsHitTestVisible=false;
   stage.Children.Add(dimensions);
   bar=BuildBar(out action,out options);
   menu=Glass(choices,18,new(6));menu.Width=224;menu.Visibility=Visibility.Collapsed;
   hint=Card(hintText,8,B("#F2232934"),11);hint.Margin=new(0);hint.Visibility=Visibility.Collapsed;hint.IsHitTestVisible=false;
   surface.Children.Add(bar);surface.Children.Add(menu);surface.Children.Add(hint);
   win.Content=new Viewbox{Stretch=Stretch.Fill,Child=surface};
   win.PreviewKeyDown+=(_,e)=>{
    if(e.Key==Key.Escape){e.Handled=true;if(menu.IsVisible)HideOptions();else Close();return;}
    if(counting)return;
    if(drag!=null){
     if(e.Key==Key.Space){e.Handled=true;if(!e.IsRepeat)Pan(true);}
     return;
    }
    if(Region&&!menu.IsVisible&&Mouse.Captured==null&&
       Nudge(choice,monitor,e.Key,Keyboard.Modifiers,out var moved)){
     e.Handled=true;
     if(choice!=moved){choice=moved;Draw();stage.Cursor=ShapeFor(Part(choice,Cursor()));}
     return;
    }
    if(e.IsRepeat||Keyboard.Modifiers!=ModifierKeys.None)return;
    if(e.Key==Key.Enter){e.Handled=true;if(menu.IsVisible)HideOptions();else Commit();}
    else if(e.Key==Key.Space&&!Video){e.Handled=true;Change(mode==1?2:1);}
    else if(e.Key>=Key.D1&&e.Key<=Key.D5){e.Handled=true;Change(e.Key-Key.D1);}
   };
   win.PreviewKeyUp+=(_,e)=>{if(e.Key==Key.Space&&drag!=null){e.Handled=true;Pan(false);}};
   win.MouseRightButtonDown+=(_,_)=>Close();
   win.MouseMove+=(_,_)=>Move(Cursor());
   win.PreviewMouseLeftButtonUp+=(_,_)=>{if(!stage.IsMouseOver&&!stage.IsMouseCaptured){pressed=null;waiting=false;}};
   stage.MouseLeftButtonDown+=(_,e)=>{e.Handled=true;Press(Cursor(),e.ClickCount);};
   stage.MouseLeftButtonUp+=(_,e)=>{e.Handled=true;Release(Cursor());};
   stage.LostMouseCapture+=(_,_)=>{
    if(drag!=null&&!closed&&!counting){choice=prior;Draw();}
    drag=null;waiting=false;pressed=null;
   };
   win.Deactivated+=(_,_)=>{if(!closed)Close();};
   win.Closing+=(_,_)=>{closed=true;refresh.Stop();if(app.selection==win)app.selection=null;};
   win.Closed+=(_,_)=>{if(stage.IsMouseCaptured)stage.ReleaseMouseCapture();win.Content=null;};
   refresh.Tick+=(_,_)=>{
    if(closed||counting)return;
    if(Forms.SystemInformation.VirtualScreen!=bounds||!Forms.Screen.AllScreens.Any(s=>s.Bounds==monitor)){Close();return;}
    if(mode==1){hits=ShotWindows(bounds);Move(Cursor());}
   };
  }
  public void Open(){
   app.selection=win;
   Position();Change(1);
   Handle(win);var dpi=VisualTreeHelper.GetDpi(win);win.Width=bounds.Width/dpi.DpiScaleX;win.Height=bounds.Height/dpi.DpiScaleY;
   win.Show();if(closed)return;
   SetWindowPos(Handle(win),-1,bounds.X,bounds.Y,bounds.Width,bounds.Height,0x40);
   win.Activate();SetForegroundWindow(Handle(win));
   if(!closed){Move(Cursor());refresh.Start();}
  }
  void Close(){if(closed)return;closed=true;win.Close();}
  ShotCandidate Hit(Pixel p)=>hits.FirstOrDefault(i=>i.Frame.Contains(p));
  void Change(int which){
   if(counting||closed)return;
   mode=which;pressed=null;drag=null;waiting=false;
   menu.Visibility=hint.Visibility=Visibility.Collapsed;
   if(mode==1){
    hits=ShotWindows(bounds);
    target=hits.FirstOrDefault(x=>x==target&&x.Frame.IntersectsWith(monitor))??(stage.IsMouseOver?Hit(Cursor()):null)??hits.FirstOrDefault(x=>x.Frame.IntersectsWith(monitor));
   }
   if(Region&&choice.IsEmpty)DefaultRegion();
   Draw();UpdateBar();
  }
  void VisitMonitor(RectI other){
   if(choice.Width>=12&&choice.Height>=12&&monitor.Contains(choice))regions[monitor]=choice;
   monitor=other;
   if(!regions.TryGetValue(other,out choice)&&Region)DefaultRegion();
  }
  void DefaultRegion(){
   int w=monitor.Width*3/5,h=monitor.Height*3/5;
   choice=new(monitor.X+(monitor.Width-w)/2,monitor.Y+(monitor.Height-h)/2,w&~1,h&~1);
  }
  void Draw(){
   bool area=Region;
   picker.Visibility=mode==1?Visibility.Visible:Visibility.Collapsed;
   shade.Visibility=outline.Visibility=dimensions.Visibility=mode==1?Visibility.Collapsed:Visibility.Visible;
   foreach(var grip in grips)grip.Visibility=area?Visibility.Visible:Visibility.Collapsed;
   if(mode==1){stage.Cursor=Cursors.None;paint();return;}
   stage.Cursor=area?Cursors.Cross:Cursors.Arrow;
   var r=area?choice:monitor;
   var box=new Rect(r.X-bounds.X,r.Y-bounds.Y,r.Width,r.Height);
   shade.Data=new CombinedGeometry(GeometryCombineMode.Exclude,new RectangleGeometry(new Rect(0,0,bounds.Width,bounds.Height)),new RectangleGeometry(box));
   outline.Width=box.Width;outline.Height=box.Height;
   Canvas.SetTop(outline,box.Y);Canvas.SetLeft(outline,box.X);
   for(int i=0;i<8;i++){
    var pt=Grip(r,i);
    Canvas.SetLeft(grips[i],pt.X-bounds.X-5);Canvas.SetTop(grips[i],pt.Y-bounds.Y-5);
   }
   size.Text=area?$"{(Video?r.Width&~1:r.Width)} × {(Video?r.Height&~1:r.Height)} px":(Video?"录制整个屏幕  ·  无声":"截取整个屏幕");
   dimensions.Measure(new Size(350,90));
   double x=box.X+(box.Width-dimensions.DesiredSize.Width)/2;
   Canvas.SetLeft(dimensions,Math.Clamp(x,monitor.X-bounds.X,Math.Max(monitor.X-bounds.X,monitor.Right-bounds.X-dimensions.DesiredSize.Width)));
   Canvas.SetTop(dimensions,box.Y-monitor.Y+bounds.Y>50?box.Y-40:box.Y+12);
  }
  static Pixel Grip(RectI r,int i)=>new(i is 0 or 6 or 7?r.Left:i is 2 or 3 or 4?r.Right:r.Left+r.Width/2,
     i<=2?r.Top:i is 4 or 5 or 6?r.Bottom:r.Top+r.Height/2);
  static int Part(RectI r,Pixel p){
   for(int i=0;i<8;i++){var g=Grip(r,i);if(Math.Abs(p.X-g.X)<=9&&Math.Abs(p.Y-g.Y)<=9)return i;}
   return r.Contains(p)?8:9;
  }
  static Cursor ShapeFor(int part)=>part switch {0 or 4=>Cursors.SizeNWSE,2 or 6=>Cursors.SizeNESW,1 or 5=>Cursors.SizeNS,3 or 7=>Cursors.SizeWE,8=>Cursors.SizeAll,_=>Cursors.Cross};
  static RectI ShiftArea(RectI r,RectI limit,int dx,int dy)=>new(
   Math.Clamp(r.X+dx,limit.Left,limit.Right-r.Width),
   Math.Clamp(r.Y+dy,limit.Top,limit.Bottom-r.Height),r.Width,r.Height);
  static bool Nudge(RectI r,RectI limit,Key key,ModifierKeys modifiers,out RectI moved){
   moved=r;
   if(modifiers is not (ModifierKeys.None or ModifierKeys.Shift))return false;
   int step=modifiers==ModifierKeys.Shift?10:1;
   int dx=key==Key.Left?-step:key==Key.Right?step:0;
   int dy=key==Key.Up?-step:key==Key.Down?step:0;
   if(dx==0&&dy==0)return false;
   moved=ShiftArea(r,limit,dx,dy);
   return true;
  }
  static RectI Resize(RectI r,RectI limit,Pixel start,Pixel p,int part){
   if(part==8)return ShiftArea(r,limit,p.X-start.X,p.Y-start.Y);
   p=new(Math.Clamp(p.X,limit.Left,limit.Right),Math.Clamp(p.Y,limit.Top,limit.Bottom));
   if(part==9)return RectBetween(start,p,limit);
   int x=r.Left,y=r.Top,right=r.Right,bottom=r.Bottom;
   if(part is 0 or 6 or 7)x=Math.Min(p.X,right-12);
   if(part is 2 or 3 or 4)right=Math.Max(p.X,x+12);
   if(part<=2)y=Math.Min(p.Y,bottom-12);
   if(part is 4 or 5 or 6)bottom=Math.Max(p.Y,y+12);
   return RectI.FromLTRB(x,y,right,bottom);
  }
  // Keep both ends of a reverse selection. After a pan hits an edge the
  // physical pointer can be away from the active corner or resize handle.
  public sealed class AreaDrag {
   readonly RectI limit;
   Pixel anchor,active,last;
   RectI current;
   public readonly int Part;
   public bool Panning;
   public AreaDrag(RectI limit,Pixel p,int part=9,RectI selection=default){
    this.limit=limit;Part=part;
    anchor=last=p;
    active=part<8?Grip(selection,part):p;
    current=part==9?new RectI(p.X,p.Y,0,0):selection;
   }
   public RectI At(Pixel p){
    if(last==p)return current;
    int dx=p.X-last.X,dy=p.Y-last.Y;
    if(Panning||Part==8){
     var moved=Resize(current,limit,last,p,8);
     anchor.Offset(moved.X-current.X,moved.Y-current.Y);
     active.Offset(moved.X-current.X,moved.Y-current.Y);
     current=moved;
    }else{
     active.Offset(dx,dy);
     current=Resize(current,limit,anchor,active,Part);
     if(Part<8)active=Grip(current,Part);
    }
    last=p;
    return current;
   }
  }
  void Pan(bool held){
   choice=drag.At(Cursor());drag.Panning=held;Draw();
   stage.Cursor=ShapeFor(held?8:drag.Part);
  }
  void Move(Pixel p){
   if(closed||counting)return;
   if(stage.IsMouseCaptured&&drag!=null){
    choice=drag.At(p);Draw();stage.Cursor=ShapeFor(drag.Panning?8:drag.Part);return;
   }
   if(!stage.IsMouseOver||menu.IsVisible){
    if(mode==1)paint();
    return;
   }
   if(!monitor.Contains(p)&&!waiting){
    var other=Forms.Screen.FromPoint(p).Bounds;
    if(other.Contains(p)){VisitMonitor(other);Position();Draw();}
   }
   if(mode==1){
    var found=Hit(p);
    if(target!=found){target=found;action.IsEnabled=target!=null;action.Opacity=target!=null?1:.45;}
    paint();
   }else if(Region)stage.Cursor=ShapeFor(Part(choice,p));
  }
  void Press(Pixel p,int count){
   if(counting||closed)return;
   if(menu.IsVisible){HideOptions();return;}
   Move(p);
   if(Region){
    int part=Part(choice,p);prior=choice;
    if(part==8&&count>1&&!Video){Commit();return;}
    if(stage.CaptureMouse())drag=new AreaDrag(monitor,p,part,choice);
   }else if(!Video){
    waiting=true;pressed=mode==1?Hit(p):null;
   }
  }
  void Release(Pixel p){
   if(counting||closed)return;
   if(Region){
    if(drag==null)return;
    choice=drag.At(p);
    if(choice.Width<(Video?32:12)||choice.Height<(Video?32:12))choice=prior;
    drag=null;stage.ReleaseMouseCapture();Draw();Move(p);return;
   }
   if(Video||!waiting)return;
   waiting=false;
   if(mode==1){
    hits=ShotWindows(bounds);
    if(pressed==null||Hit(p)!=pressed){pressed=null;Move(p);return;}
    target=pressed;pressed=null;
   }else if(!monitor.Contains(p))return;
   Commit();
  }
  async void Commit(){
   if(closed||counting||app.takingWindow||mode==1&&target==null)return;
   var window=mode==1?target:null;
   var rect=Region?choice:monitor;
   if(Video&&(rect.Width<32||rect.Height<32)){app.Note("录制范围至少需要 32 × 32 像素");return;}
   counting=true;refresh.Stop();
   try{
    if(delay>0){
     stage.Visibility=bar.Visibility=menu.Visibility=Visibility.Collapsed;
     surface.Background=B("#01000000");
     hint.Visibility=Visibility.Visible;hintText.FontSize=16;
     Canvas.SetTop(hint,monitor.Y-bounds.Y+46);
     for(int i=delay;i>0;i--){
      hintText.Text=$"{i} 秒后{(Video?"录制":"截取")}    Esc 取消";
      hint.Measure(new Size(320,96));Canvas.SetLeft(hint,monitor.X-bounds.X+(monitor.Width-hint.DesiredSize.Width)/2);
      await Task.Delay(1000);if(closed)return;
     }
    }
    Close();app.takingWindow=true;
    try{
     await Task.Delay(68);await Task.Run(DwmFlush);
     if(app.Dispatcher.HasShutdownStarted)return;
     if(!Forms.Screen.AllScreens.Any(s=>s.Bounds==monitor)){app.Note("显示器布局已改变，请重新选择屏幕");return;}
     if(Video){app.RecordDisplay(monitor,rect,includeMouse);return;}
     var src=window!=null?await Task.Run(()=>WindowPicture(window.H,window.Pid)):await Task.Run(()=>Grab(rect));
     if(copy)try{Clipboard.SetImage(src);}catch{app.Note("复制失败，可从预览重新复制");}
     app.Preview(src,Forms.Screen.FromRectangle(window?.Frame??rect),window!=null);
    }finally{app.takingWindow=false;}
   }catch{Close();app.Note("无法截取，请再试一次或换用区域模式");}
  }
 }
}
