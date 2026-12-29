using RectI=System.Drawing.Rectangle;
partial class Tools {
 partial class CaptureStudio {
  public static void CheckMovement(Action<bool,string> check){
   var screen=new RectI(-1920,-80,1920,1080);
   var drag=new AreaDrag(screen,new(-600,480));
   var r=drag.At(new(-920,320));
   check(r==new RectI(-920,320,320,160),"reverse area selection");
   drag.Panning=true;
   check(drag.At(new(-980,520))==new RectI(-980,520,320,160),"space moves both ends");
   check(drag.At(new(-100,980))==new RectI(-320,840,320,160),"space clamps without shrinking");
   drag.Panning=false;
   check(drag.At(new(-100,980))==new RectI(-320,840,320,160),"space release keeps area");
   check(drag.At(new(-120,960))==new RectI(-340,820,340,180),"resume drawing from translated corner");
   var grip=new AreaDrag(screen,new(-920,320),0,r);
   grip.Panning=true;grip.At(new(-910,315));grip.Panning=false;
   check(grip.At(new(-900,325))==new RectI(-900,325,310,150),"resume grip resize after space");
   check(Nudge(r,screen,Key.Right,ModifierKeys.None,out var moved)&&moved.X==r.X+1,"one pixel nudge");
   check(Nudge(r,screen,Key.Up,ModifierKeys.Shift,out moved)&&moved.Y==r.Y-10,"shift nudge");
   check(Nudge(screen,screen,Key.Down,ModifierKeys.Shift,out moved)&&moved==screen,"nudge stays on monitor");
   check(!Nudge(r,screen,Key.Left,ModifierKeys.Control,out _)&&!Nudge(r,screen,Key.Enter,ModifierKeys.None,out _),"unrelated shortcuts pass through");
  }
  public static void CheckPalette(Tools owner,Action<bool,string> check){
   CheckMovement(check);
   foreach(var output in Forms.Screen.AllScreens){
    var b=output.Bounds;
    var monitor=MonitorFromPoint(new(b.Left+b.Width/2,b.Top+b.Height/2),0);
    // Validate the requested monitor identity and dimensions without starting a capture.
    var item=CaptureItem(monitor,true);
    check(item.Size.Width==b.Width&&item.Size.Height==b.Height,"monitor geometry "+output.DeviceName);
   }
   var screen=new RectI(0,0,840,492);
   var ui=new CaptureStudio(owner,screen,Display);
   ui.surface.Background=Wash(45,(0,"#84B6E0"),(.7,"#DEBCE9"),(1,"#333E77"));
   ((Viewbox)ui.win.Content).Height=screen.Height;
   ui.monitor=screen;ui.Position();
   var example=new ShotCandidate(0,0,new(56,44,710,337));
   ui.target=example;ui.Draw();ui.UpdateBar();
   Render("studio-window",ui.win);
   var layout=ui.bar.TransformToVisual(ui.surface).TransformBounds(new Rect(ui.bar.RenderSize));
   check(Math.Abs(layout.Left+layout.Width/2-420)<2&&layout.Bottom<=492&&layout.Height>=50,"toolbar centered and on-screen");
   ui.win.UpdateLayout();
   var point=ui.modes[3].TranslatePoint(new Point(20,20),ui.surface);
   check(ui.modes[3].IsAncestorOf(VisualTreeHelper.HitTest(ui.surface,point)?.VisualHit),"tool hit never selects underlying window");
   for(int i=0;i<5;i++){
    ui.modes[i].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    check(ui.mode==i&&ui.Video==(i>2)&&ui.Region==(i==2||i==4),"mode "+i);
   }
   ui.options.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Render("studio-options",ui.win);
   check(ui.menu.Visibility==Visibility.Visible&&ui.actionTitle.Text=="录制","silent recording choices");
   ui.HideOptions();Render("studio-rec",ui.win);
   var dual=new RectI(-1920,0,1920,1080);var initial=new RectI(-1877,60,330,209);
   check(Resize(initial,dual,new(-1800,92),new(-2173,12),8)==new RectI(-1920,0,330,209),"move stays on monitor");
   check(Resize(initial,dual,new(-1547,269),new(-1127,521),4)==new RectI(-1877,60,750,461),"drag corner");
   check(MovieCrop(dual,initial)==new RectI(43,60,330,208)&&MovieCrop(dual,dual)==new RectI(0,0,1920,1080),"native size and even crop on negative-origin display");
   var first=ui.choice;
   ui.VisitMonitor(dual);check(dual.Contains(ui.choice)&&ui.choice.Width>0,"new monitor default area");
   ui.choice=initial;ui.VisitMonitor(screen);check(ui.choice==first,"restore first monitor area");
   ui.VisitMonitor(dual);check(ui.choice==initial,"restore second monitor area");
   ui.Close();
  }
 }
 async Task ShotChecks(){
  var res=new List<string>();
  void Check(bool condition,string name){res.Add($"{name} {condition}");if(!condition)throw new Exception(name);}
  Window a=null,b=null;string temp=null;
  try{
   CaptureStudio.CheckPalette(this,Check);
   var demo=Float(562);
   var bounds=new Drawing.Rectangle(0,0,562,325);
   var sample=new ShotCandidate(0,0,new Drawing.Rectangle(69,42,339,211));
   var tile=PickerSurface(bounds,()=>sample,()=>new(245,131),out var paint);
   tile.Background=Wash(42,(0,"#A7C4EE"),(1,"#EBD6E5"));
   var baseWin=Card(T("   选取窗口",17,ink,true),15,white);baseWin.Width=339;baseWin.Height=211;baseWin.Margin=new(0);
   Canvas.SetLeft(baseWin,69);Canvas.SetTop(baseWin,42);tile.Children.Insert(0,baseWin);
   paint();demo.Content=tile;Render("picker",demo);demo.Close();
   Window New(string color,int x,int width,int height){
    var w=new Window{Width=width,Height=height,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,
     Background=B(color),Left=x,Top=146,ShowActivated=false,ShowInTaskbar=true,Topmost=true,Title="Muelle.ShotTest"};

    w.Show();return w;
   }
   a=New("#187CCA",163,330,202);
   b=New("#E6A43A",232,178,165);
   await Task.Delay(420);
   Check(!ShotWindows(Forms.SystemInformation.VirtualScreen).Any(v=>v.H==Handle(a)||v.H==Handle(b)),"own overlays excluded");
   var h=Handle(a);
   var image=await Task.Run(()=>WindowPicture(h,Environment.ProcessId));
   var handle=h;
   var moviePath=Path.Combine(AppContext.BaseDirectory,"test-pattern-"+Guid.NewGuid().ToString("N")+".mp4");
   using(var tmp=new FileStream(moviePath,FileMode.CreateNew,FileAccess.Write)){}
   try{
    using var stop=new CancellationTokenSource(11500);
    var encode=Task.Run(()=>EncodeMovie(ForWindow(handle),new(28,26,240,144),moviePath,stop.Token,()=>stop.CancelAfter(1700),false));
    for(int i=0;!encode.IsCompleted&&i<65;i++){await Task.Delay(80);a.Background=B(i%6<3?"#187CCA":"#36BC93");}
    await encode.WaitAsync(TimeSpan.FromSeconds(13));
    Check(new FileInfo(moviePath).Length>900,"cropped silent MP4");
   }finally{if(File.Exists(moviePath))File.Delete(moviePath);}
   a.Close();b.Close();a=b=null;
   Check(image.IsFrozen&&image.PixelWidth>=300&&image.PixelHeight>=180,"single window frame");
   var pixel=new byte[4];image.CopyPixels(new Int32Rect(image.PixelWidth/2,image.PixelHeight/2,1,1),pixel,4,0);
   Check(pixel[0]>150&&pixel[2]<80,"blue window, no amber overlap");
   var pack=DragPicture(image);temp=pack.name;
   Check(pack.payload.ContainsFileDropList()&&pack.payload.GetFileDropList()[0]==temp&&pack.payload.ContainsImage(),"drop image + file");
   var png=new BitmapImage();png.BeginInit();png.CacheOption=BitmapCacheOption.OnLoad;png.UriSource=new Uri(temp);png.EndInit();
   Check(png.PixelWidth==image.PixelWidth&&png.PixelHeight==image.PixelHeight,"PNG dimensions");
   DropCleanup(temp);Check(!File.Exists(temp),"cancelled drag cleanup");
   res.Add("shot checks OK");
  }catch(Exception e){res.Add(e.ToString());}
  finally{
   if(temp!=null)DropCleanup(temp);
   a?.Close();b?.Close();
   File.WriteAllLines(Path.Combine(AppContext.BaseDirectory,"shot-test.txt"),res);Shutdown();
  }
 }
}
