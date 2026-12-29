using Microsoft.Win32;
partial class Tools {
 Window selection;
 static Drawing.Rectangle RectBetween(Drawing.Point a,Drawing.Point b,Drawing.Rectangle region)=>
    Drawing.Rectangle.Intersect(region,Drawing.Rectangle.FromLTRB(Math.Min(a.X,b.X),Math.Min(a.Y,b.Y),Math.Max(a.X,b.X),Math.Max(a.Y,b.Y)));
 static BitmapSource Grab(Drawing.Rectangle r){
  if(r.Width<2||r.Height<2||(long)r.Width*r.Height>48000000)throw new ArgumentException();
  using var pic=new Drawing.Bitmap(r.Width,r.Height,System.Drawing.Imaging.PixelFormat.Format32bppRgb);
  using(var g=Drawing.Graphics.FromImage(pic))g.CopyFromScreen(r.Location,Drawing.Point.Empty,r.Size);
  var handle=pic.GetHbitmap();
  try{var bitmap=Imaging.CreateBitmapSourceFromHBitmap(handle,0,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());bitmap.Freeze();return bitmap;}
  finally{DeleteObject(handle);}
 }
 void RequestShot(bool region){
  if(movieStop!=null&&!region){StopMovie();return;}
  if(selection!=null){var overlay=selection;selection=null;overlay.Close();return;}
  if(takingWindow)return;
  bool closed=preview?.IsVisible==true||hud?.IsVisible==true||panel!=null;
  preview?.Close();preview=null;hud?.Hide();if(panel!=null)CloseSheet();
  void Begin(){if(region)SelectArea();else SelectWindow();}
  if(closed)Later(95,Begin);else Begin();
 }
 void SelectArea(){
  if(selection!=null)return;
  try{
   var area=Forms.SystemInformation.VirtualScreen;
   var src=Grab(area);
   var w=selection=Float(area.Width);
   w.SizeToContent=SizeToContent.Manual;w.Left=area.X;w.Top=area.Y;w.Height=area.Height;
   w.Cursor=Cursors.Cross;w.Background=Brushes.Black;
   var surface=new Canvas{Width=area.Width,Height=area.Height,ClipToBounds=true,Background=new ImageBrush(src){Stretch=Stretch.Fill}};
   var shade=new System.Windows.Shapes.Path{Fill=B("#66050B18"),IsHitTestVisible=false};
   var outer=new RectangleGeometry(new Rect(0,0,area.Width,area.Height));shade.Data=outer;
   var frame=new System.Windows.Shapes.Rectangle{Stroke=white,StrokeThickness=1.5,IsHitTestVisible=false};
   var size=T("拖动框选  ·  按住空格平移  ·  Esc 取消",13,white,true);var flag=Card(size,8,B("#DD172234"),9);flag.IsHitTestVisible=false;
   surface.Children.Add(shade);surface.Children.Add(frame);surface.Children.Add(flag);
   w.Content=new Viewbox{Stretch=Stretch.Fill,Child=surface};
   CaptureStudio.AreaDrag drag=null;
   void Paint(){
    var pt=Cursor();
    if(drag!=null){
     var r=drag.At(pt);
     var box=new Rect(r.X-area.X,r.Y-area.Y,r.Width,r.Height);
     shade.Data=new CombinedGeometry(GeometryCombineMode.Exclude,outer,new RectangleGeometry(box));
     Canvas.SetLeft(frame,box.X);Canvas.SetTop(frame,box.Y);frame.Width=box.Width;frame.Height=box.Height;
     size.Text=$"{r.Width} × {r.Height} px";
    }
    flag.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
    Canvas.SetLeft(flag,Math.Clamp(pt.X-area.X+16,0,Math.Max(0,area.Width-flag.DesiredSize.Width-6)));
    Canvas.SetTop(flag,Math.Clamp(pt.Y-area.Y+19,0,Math.Max(0,area.Height-flag.DesiredSize.Height-6)));
   }
   void Pan(bool held){
    Paint();drag.Panning=held;w.Cursor=held?Cursors.SizeAll:Cursors.Cross;
   }
   w.Closing+=(_,_)=>{if(selection==w)selection=null;};
   w.Closed+=(_,_)=>{if(w.IsMouseCaptured)w.ReleaseMouseCapture();w.Content=null;surface.Background=null;};
   w.PreviewKeyDown+=(_,e)=>{
    if(e.Key==Key.Escape){e.Handled=true;w.Close();}
    else if(e.Key==Key.Space&&drag!=null){e.Handled=true;if(!e.IsRepeat)Pan(true);}
   };
   w.PreviewKeyUp+=(_,e)=>{if(e.Key==Key.Space&&drag!=null){e.Handled=true;Pan(false);}};
   w.MouseRightButtonDown+=(_,_)=>w.Close();
   w.Deactivated+=(_,_)=>{if(selection==w){selection=null;w.Close();}};
   w.MouseLeftButtonDown+=(_,_)=>{if(w.CaptureMouse()){drag=new CaptureStudio.AreaDrag(area,Cursor());Paint();}};
   w.MouseMove+=(_,_)=>Paint();
   w.MouseLeftButtonUp+=(_,_)=>{
    if(drag==null||selection!=w)return;
    var r=drag.At(Cursor());drag=null;w.ReleaseMouseCapture();w.Close();
    if(r.Width<3||r.Height<3)return;
    var crop=new CroppedBitmap(src,new Int32Rect(r.X-area.Left,r.Y-area.Top,r.Width,r.Height));
    int stride=(crop.PixelWidth*crop.Format.BitsPerPixel+7)/8;
    byte[] data=new byte[stride*crop.PixelHeight];crop.CopyPixels(data,stride,0);
    var bitmap=BitmapSource.Create(crop.PixelWidth,crop.PixelHeight,96,96,crop.Format,crop.Palette,data,stride);bitmap.Freeze();
    Preview(bitmap,Forms.Screen.FromRectangle(r),false);
   };
   Handle(w);var dpi=VisualTreeHelper.GetDpi(w);
   w.Width=area.Width/dpi.DpiScaleX;w.Height=area.Height/dpi.DpiScaleY;
   Paint();w.Show();SetWindowPos(Handle(w),-1,area.X,area.Y,area.Width,area.Height,0x40);w.Activate();SetForegroundWindow(Handle(w));
  }catch{selection?.Close();selection=null;Note("无法启动框选，请重试");}
 }
 static bool SavePicture(Window owner,BitmapSource src){
  var dlg=new SaveFileDialog{Filter="PNG 图片|*.png",FileName="截图 "+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".png"};
  if(dlg.ShowDialog(owner)!=true)return false;
  var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(src));using var f=File.Create(dlg.FileName);png.Save(f);return true;
 }
 void Preview(BitmapSource src,Forms.Screen display,bool app){
  if(!pref.SnapPreview){Editor(src);return;}
  preview?.Close();var w=preview=Float(app?511:282);w.ShowActivated=false;
  bool busy=false;
  w.Closed+=(_,_)=>{if(preview==w)preview=null;w.Content=null;};
  void Edit(){w.Close();Editor(src);}
  void Copy(){try{Clipboard.SetImage(src);w.Close();Note("截图已复制");}catch{Note("暂时无法复制，请重试");}}
  void SaveNow(){busy=true;try{if(SavePicture(w,src))w.Close();}catch{Note("无法保存截图");}finally{busy=false;}}
  void Again(){w.Close();Later(120,SelectArea);}
  var thumb=new Image{Source=src,Stretch=Stretch.Uniform,MaxHeight=app?69:144,Width=app?112:220};
  var drag=new Border{Child=thumb,CornerRadius=new(9),Padding=new(4),Background=GlassEnabled?glassAction:white};
  EnableDrag(w,drag,src,Edit,b=>busy=b);
  if(app){
   var close=Link("×",w.Close);close.ToolTip="丢弃截图";
   var actions=Group(4,Link("框选",Again),Link("标注",Edit),Link("复制",Copy),Link("保存",SaveNow));
   var header=Row(T("拖动缩略图",14,ink,true),T($"{src.PixelWidth} × {src.PixelHeight}",11,muted));
   header.Margin=new(5,2,6,6);var area=Stack(header,actions);area.Width=287;area.VerticalAlignment=VerticalAlignment.Center;
   var controls=new StackPanel{Orientation=Orientation.Horizontal};
   controls.Children.Add(drag);controls.Children.Add(area);controls.Children.Add(close);close.VerticalAlignment=VerticalAlignment.Center;
   w.Content=Shell(controls,10);
  }else w.Content=Shell(Stack(drag,Group(4,Link("标注",Edit),Link("复制",Copy),Link("保存",SaveNow),Link("丢弃",w.Close))),10);
  w.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape)w.Close();};
  if(test){Render(app?"current":"selected",w);w.Close();return;}
  Handle(w);Locate(w,display,false,true);w.Show();Locate(w,display,false,true);
  var timeout=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};int left=16;
  timeout.Tick+=(_,_)=>{if(!w.IsVisible&&!busy){timeout.Stop();return;}if(busy||w.IsMouseOver){left=10;return;}if(--left<=0){timeout.Stop();w.Close();}};
  w.Closed+=(_,_)=>timeout.Stop();timeout.Start();
 }
}
