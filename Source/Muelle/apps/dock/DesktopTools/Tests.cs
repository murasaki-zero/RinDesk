partial class Tools {
 void CheckStackPeek(Action<bool,string> check){
  var cursor=new StackCursor();
  check(!cursor.Scroll(40,3)&&!cursor.Scroll(40,3)&&cursor.Scroll(40,3)&&cursor.Index==0,"one smooth notch");
  check(!cursor.Scroll(80,3)&&cursor.Scroll(-120,3)&&cursor.Index==2,"reverse and wrap");
  cursor.Reset();
  check(cursor.Index==-1&&!cursor.Scroll(120,0)&&cursor.Scroll(-240,3)&&cursor.Index==1,"reset and multiple steps");
  var saved=groups;int oldPage=page,oldY=baseY;
  try{
   var files=systemDirs.Select(x=>new DeskEntry(x.title,x.id,true)).ToList();
   groups=new(){{"系统",files}};
   var strip=DrawStrip();
   var cell=(Border)strip.Children[0];
   var browse=(Action<int>)cell.Tag;
   object hint=cell.ToolTip;
   browse(-120);
   check(cell.ToolTip.ToString().Contains(files[2].Title),"reverse peek without launching");
   cell.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice,0){RoutedEvent=UIElement.MouseLeaveEvent});
   check(cell.ToolTip==hint,"leaving restores category");
   DrawFiles(files,1,2,2);
   check(page==1,"locate preview on second page");
   for(int i=1;i<8;i++)groups.Add(i.ToString(),files);
   baseY=topY+500;
   check(StripScale<1&&StripHeight==500,"short display fits the full strip");
  }finally{groups=saved;page=oldPage;baseY=oldY;}
 }
 [DllImport("user32",CharSet=CharSet.Unicode)]static extern nint FindWindowW(string cls,string title);
 static void Render(string file,Window w){
   var box=(FrameworkElement)w.Content;
   box.Measure(new Size(w.Width,2000));int h=(int)Math.Ceiling(box.DesiredSize.Height);
   box.Arrange(new Rect(0,0,w.Width,h));box.UpdateLayout();
   var dest=new RenderTargetBitmap((int)w.Width,h,96,96,PixelFormats.Pbgra32);dest.Render(box);
   var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(dest));using var f=File.Create(Path.Combine(AppContext.BaseDirectory,file+".png"));png.Save(f);
 }
 async void RunTests(string[] args){
  var result=new List<string>();
  void Check(bool ok,string name){result.Add($"{name} {ok}");if(!ok)throw new Exception(name);}
  try{
   try{
    var service=new SpaceApi();
    var ids=service.List();
    result.Add("Native desktops: "+ids.Length+" current "+Array.IndexOf(ids,service.Current));
   }catch(Exception e){result.Add("Virtual desktops unavailable "+e);}
   Check(MapKey(67,true,false,false,false,false)==new Binding(Operation.Control,67)&&MapKey(37,false,true,false,false,false)==new Binding(Operation.Control,37)&&MapKey(39,false,false,true,false,false).Op==Operation.Desktop,"keys");
   Check(MapKey(91,false,false,false,false,true).Op==Operation.Pass&&MapKey(53,true,false,false,true,false).Op==Operation.Pass&&MapKey(192,true,false,false,false,false).Op==Operation.Pass,"preserved");
   Check(RectBetween(new(2400,600),new(1700,150),new(0,0,3840,1080))==new Drawing.Rectangle(1700,150,700,450),"dual rectangle");
   var sampleImage=BitmapSource.Create(128,80,96,96,PixelFormats.Bgr32,null,Enumerable.Repeat((byte)166,128*80*4).ToArray(),128*4);
   Preview(sampleImage,Display,true);Preview(sampleImage,Display,false);
   CheckTopologyMath(result);
   CheckDisplayRecovery(result);
   CheckLayoutMath(result);
   CheckStackPeek(Check);
   ReadGroups();var rail=Float(118);rail.Content=DrawStrip();Render("rail",rail);rail.Close();
   var onDesk=Float(118);
   onDesk.Content=new Border{Background=new LinearGradientBrush(Color.FromRgb(213,199,255),Color.FromRgb(36,79,151),80),Child=DrawStrip()};
   Render("desktop-categories",onDesk);onDesk.Close();
   var gallery=Float(448);
   var grid=new UniformGrid{Columns=4,Background=B("#61709B")};
   foreach(var name in new[]{"应用与快捷方式","文稿","图片","文件夹","其他文件","系统","影音","压缩包"}){
    var cell=StackArt(name,88);cell.Margin=new(10);grid.Children.Add(cell);
   }
   gallery.Content=grid;Render("stack-icons",gallery);gallery.Close();
   Check(stackImages.Count==8,"8 category icons");
   var hostCheck=DesktopHost();Check(hostCheck.list!=0,"shell");
   using(var child=Layer(hostCheck.root,-120,-120,72,72,"Muelle.LayerTest")){
    child.RootVisual=new Border{Background=Brushes.Blue,Height=72,Width=72};ShowLayer(child);
    Check(IsWindowVisible(child.Handle)&&(GetWindowLongW(child.Handle,-20)&0x80000)!=0,"desktop transparency");
   }
   Check(MapKey(13,true,false,true,false,false).Op==Operation.Pass&&MapKey(70,true,false,true,true,false).Op==Operation.Pass&&MapKey(39,false,false,true,false,true).Op==Operation.Pass,"fullscreen toggle and native switching");
   Check(LocalKey(true,false,true,true,false,false)&&LocalKey(true,true,true,false,false,false)&&!LocalKey(true,false,true,false,false,false)&&!LocalKey(false,true,true,true,false,false)&&!LocalKey(true,true,true,false,true,false),"local arrows and Windows editing");
   Check(LocalKey(true,false,true,false,false,false,true)&&!LocalKey(true,false,true,false,true,false,true)&&!LocalKey(true,false,true,false,false,true,true)&&!LocalKey(true,false,false,false,false,false,true),"Ctrl arrows only while local fullscreen exists");
   Check(Kind("abc.PDF")=="文稿"&&Kind("demo.png")=="图片","categories");
   Check(IconAt(Environment.SystemDirectory,36) is Image,"icon");
   var count=DesktopFiles().Length;result.Add("desktop count "+count);
   var forecast=await Forecast();Check(forecast.Hours.Count==6&&forecast.Hours[1].Time>forecast.Now.Time,"weather");
   var zones=cities.Select(v=>TimeZoneInfo.FindSystemTimeZoneById(v.Zone)).ToArray();
   Check(zones.Select(t=>t.GetUtcOffset(new DateTime(2026,1,8,12,0,0,DateTimeKind.Utc)).Hours).SequenceEqual(new[]{8,0,-5,-8})&&zones.Select(t=>t.GetUtcOffset(new DateTime(2026,7,8,12,0,0,DateTimeKind.Utc)).Hours).SequenceEqual(new[]{8,1,-4,-7}),"world clock winter and summer");
   var backup=pref;pref=new Prefs();
   Check(WheelDirection(120)==120,"Windows wheel");
   pref.MacKeys=true;Check(WheelDirection(120)==-120&&WheelDirection(-120)==120,"Mac natural wheel");
   pref.MacKeys=false;Check(WheelDirection(-120)==-120,"Windows wheel restored");
   Check(!CenterKey(37,true,false,false,false)&&!CenterKey(39,true,true,false,false)&&!CenterKey(37,true,true,true,false),"center key exclusions");
   foreach(bool mac in new[]{false,true}){
    pref.MacKeys=mac;
    Check(await Task.Run(()=>RouteCenterKey(37,true,true,false,false)&&RouteCenterKey(37,true,true,false,false))&&await Until(()=>current=="通知中心"),"Ctrl Alt Left toggle "+mac);
    consumed[37]=false;
    Check(await Task.Run(()=>RouteCenterKey(37,true,true,false,false))&&await Until(()=>panel==null),"center dismiss "+mac);consumed[37]=false;
   }
   pref=backup;
   var devices=AudioList();Check(devices.Item3.Count>0,"audio");
   Check(new OutputPolicy() is IRoute,"route");
   Check(Targets().Count>0,"switcher");
   result.Add("history enabled "+global::Windows.ApplicationModel.DataTransfer.Clipboard.IsHistoryEnabled());
   try{result.Add("notifications "+global::Windows.UI.Notifications.Management.UserNotificationListener.Current.GetAccessStatus());}
   catch(Exception e){result.Add("notification status "+e.GetType().Name);}
   var sample=await Task.Run(()=>{using var m=new Metrics();var n=Network();Thread.Sleep(1350);m.Collect();return Read(m,n,Network());});
   result.Add("CPU "+sample.Cpu+" GPU "+sample.Gpu+" disks "+sample.Drives.Count+" ranks "+string.Join("/",sample.Ranks.Select(a=>a.Count)));
   Check(sample.Drives.Count>0&&sample.Ranks[0].Count>0&&sample.Ranks[1].Count>0,"counters");
   var layout=Shell(Stack(T("性能详情",19,ink,true),StatsView(sample)));
   layout.Measure(new Size(420,1300));layout.Arrange(new Rect(0,0,420,layout.DesiredSize.Height));layout.UpdateLayout();
   result.Add("layout "+layout.ActualHeight);
   var temp=new HwndSource(new HwndSourceParameters("Muelle.SurfaceBridge.Test"){WindowStyle=unchecked((int)0x80000000),ExtendedWindowStyle=0x80,Height=0,Width=0});
   Check(FindWindowW(null,"Muelle.SurfaceBridge.Test")==temp.Handle,"bridge");temp.Dispose();
   await CheckIsland(result);await CheckCenterSurface(result);await CheckDismiss(result);await CheckNotificationGroups(result);
   Settings();Render("settings",panel);
   CalendarPanel();Check(await DemoLenses(panel)==5,"five refracting panels");Render("weather",panel);
   Stacks();Render("stacks",panel);
   var(w,p)=Sheet("性能详情",420);p.Children.Add(StatsView(sample));Render("meters",w);
   CloseSheet();result.Add("render OK");
  }catch(Exception e){result.Add("FAIL "+e.ToString());}
  File.WriteAllLines(Path.Combine(AppContext.BaseDirectory,"test.txt"),result);
  Shutdown(result.Any(s=>s.StartsWith("FAIL"))?1:0);
 }
}

