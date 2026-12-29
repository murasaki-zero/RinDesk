using System.Windows.Media.Animation;
partial class Tools {
 [DllImport("user32",CharSet=CharSet.Unicode)]static extern nint FindWindowExW(nint parent,nint after,string cls,string title);
 [DllImport("user32")]static extern bool IsWindow(nint h);
 [DllImport("user32")]static extern bool ScreenToClient(nint h,ref Drawing.Point point);
 [DllImport("user32")]static extern nint WindowFromPoint(Drawing.Point point);
 [DllImport("user32")]static extern bool SetWindowPos(nint h,nint after,int x,int y,int w,int ht,uint flags);
 [DllImport("user32")]static extern uint GetDpiForWindow(nint h);
 static (nint root,nint list) DesktopHost(){
  nint root=0,list=0;
  EnumWindows((h,unused)=>{
   if(ClassOf(h) is not ("WorkerW" or "Progman"))return true;
   var d=FindWindowExW(h,0,"SHELLDLL_DefView",null);if(d==0)return true;
   var l=FindWindowExW(d,0,"SysListView32",null);if(l==0)return true;
   root=d;list=l;return false;
  },0);return(root,list);
 }
 // The Explorer visibility change is temporary. Also recover when this process is killed.
 static void GuardIcons(string[] args){
  if(args.Length!=4||!int.TryParse(args[1],out int pid)||!long.TryParse(args[2],out long list))return;
  try{
   using var signal=EventWaitHandle.OpenExisting(args[3]);
   using var control=Process.GetProcessById(pid);
   if(!string.Equals(control.MainModule?.FileName,Environment.ProcessPath,StringComparison.OrdinalIgnoreCase)||DesktopHost().list!=(nint)list)return;
   signal.Set();control.WaitForExit();
   if(DesktopHost().list==(nint)list&&!IsWindowVisible((nint)list))ShowWindowAsync((nint)list,5);
  }catch{}
 }
 static HwndSource Layer(nint root,int x,int y,int w,int ht,string title){
  var pt=new Drawing.Point(x,y);ScreenToClient(root,ref pt);
  var s=new HwndSource(new HwndSourceParameters(title){
   ParentWindow=root,WindowStyle=0x44000000,ExtendedWindowStyle=0x08000080,UsesPerPixelTransparency=true,
   PositionX=pt.X,PositionY=pt.Y,Width=w,Height=ht,AcquireHwndFocusInMenuMode=false
  });
  s.CompositionTarget.BackgroundColor=Colors.Transparent;
  s.CompositionTarget.RenderMode=RenderMode.SoftwareOnly;
  s.AddHook((nint h,int msg,nint wp,nint lp,ref bool used)=>{
    if(msg==0x21){used=true;return 3;}
    return 0;
  });
  return s;
 }
 static void ShowLayer(HwndSource layer){
  if(!SetWindowPos(layer.Handle,0,0,0,0,0,0x53))throw new InvalidOperationException();
 }
 HwndSource dockStacks,itemsLayer;
 nint host,listView,watched;
 bool changedVisibility,attaching;
 bool deskTest;int reshowCount;long authorizedUntil;
 void EnsureHidden(){
  if(!changedVisibility||listView==0||!IsWindowVisible(listView))return;
  if(Environment.TickCount64<authorizedUntil&&reshowCount++<4){ShowWindowAsync(listView,0);return;}
  ReportDesk("Explorer restored its list");DeskFailed();
 }
 void ReportDesk(string s){try{File.AppendAllText(Path.Combine(Home,"desktop.log"),DateTime.Now.ToString("T")+" "+s+Environment.NewLine);}catch{}}
 async void CheckLiveDesk(){
  deskTest=true;pref.DesktopStacks=true;
  try{
   Attach();for(int i=0;i<90&&attaching;i++)await Task.Delay(120);
   await Task.Delay(650);ReportDesk("ready="+(dockStacks!=null)+" active="+changedVisibility);
   if(dockStacks!=null&&changedVisibility){
     Expand(groups.Keys.First());await Task.Delay(900);
     ReportDesk("open="+(itemsLayer!=null&&IsWindowVisible(itemsLayer.Handle)));
     Expand(null);await Task.Delay(250);
     ReportDesk("close="+(itemsLayer==null));
   }
  }catch(Exception e){ReportDesk(e.ToString());}
  finally{Detach();Shutdown();}
 }
 string expanded;
 int page;
 DispatcherTimer verifyDesk,refreshDesk;
 List<FileSystemWatcher> watches=new();
 record DeskEntry(string Title,string Path,bool SystemItem=false);
 Dictionary<string,List<DeskEntry>> groups=new();
 int rowH=99,topY,rightX,baseY,capacity,baseX;
 double factor=1;
 int P(double n)=>(int)Math.Round(n*factor);
 // Keep all categories above the Dock even on short or high-DPI displays.
 // File grids retain their normal size; only the category rail scales down.
 double StripScale=>baseY<=topY||groups.Count==0?1:Math.Min(1,(baseY-topY)/(factor*rowH*groups.Count));
 int StripHeight=>P(StripScale*rowH*groups.Count);
 static readonly (string title,string id,string icon)[] systemDirs={
   ("此电脑","shell:MyComputerFolder","\uE7F8"),("回收站","shell:RecycleBinFolder","\uE74D"),("控制面板","shell:ControlPanelFolder","\uE713")};
 static string FileTitle(string f)=>Path.GetExtension(f).Equals(".lnk",StringComparison.OrdinalIgnoreCase)||Path.GetExtension(f).Equals(".url",StringComparison.OrdinalIgnoreCase)?Path.GetFileNameWithoutExtension(f):Path.GetFileName(f);
 void ReadGroups(){
  var files=DesktopFiles();
  var data=files.GroupBy(Kind).ToDictionary(g=>g.Key,g=>g.Select(f=>new DeskEntry(FileTitle(f),f)).ToList());
  data["系统"]=systemDirs.Select(s=>new DeskEntry(s.title,s.id,true)).ToList();
  groups=new();foreach(var k in new[]{"应用与快捷方式","文稿","图片","影音","压缩包","文件夹","其他文件","系统"})if(data.TryGetValue(k,out var rows))groups[k]=rows;
 }
 static FrameworkElement DeskIcon(DeskEntry entry,int side){
  if(!entry.SystemItem)return IconAt(entry.Path,side);
  var t=T(systemDirs.First(i=>i.id==entry.Path).icon,side*.67,blue);
  t.FontFamily=new FontFamily("Segoe Fluent Icons");t.HorizontalAlignment=HorizontalAlignment.Center;
  return new Border{Width=side,Height=side,CornerRadius=new(9),Background=white,Child=t};
 }
 static TextBlock Caption(string text,int width,bool folder){
  var t=T(text,12.5,white,true);t.Width=width;t.TextAlignment=TextAlignment.Center;
  t.Effect=new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=3,ShadowDepth=1,Opacity=1,Color=Colors.Black};
  if(!folder){t.TextWrapping=TextWrapping.Wrap;t.MaxHeight=35;}
  return t;
 }
 static Border DeskButton(FrameworkElement body,string title,bool active,Action click,Action right=null){
  Brush cold=active?B("#764A90EF"):B("#021A2333");
  var button=new Border{Background=cold,Child=body,CornerRadius=new(11),Cursor=Cursors.Hand,ToolTip=title};
  button.MouseEnter+=(_,_)=>button.Background=B("#773B6AB1");
  button.MouseLeave+=(_,_)=>button.Background=cold;
  button.MouseLeftButtonDown+=(_,e)=>{e.Handled=true;button.CaptureMouse();};
  button.MouseLeftButtonUp+=(_,e)=>{e.Handled=true;bool trapped=button.IsMouseCaptured;button.ReleaseMouseCapture();if(trapped&&button.IsMouseOver)button.Dispatcher.BeginInvoke(click);};
  if(right!=null)button.MouseRightButtonUp+=(_,e)=>{e.Handled=true;button.Dispatcher.BeginInvoke(right);};
  return button;
 }
 Canvas DrawStrip(){
  var strip=new Canvas{Width=118,Height=rowH*groups.Count};
  if(StripScale<1){
   strip.LayoutTransform=new ScaleTransform(StripScale,StripScale);
   strip.HorizontalAlignment=HorizontalAlignment.Right;
  }
  int n=0;
  foreach(var pair in groups){
   string group=pair.Key;var entries=pair.Value;
   var art=new Canvas{Width=96,Height=62,HorizontalAlignment=HorizontalAlignment.Center};
   var icon=StackArt(group,54);
   Canvas.SetLeft(icon,21);Canvas.SetTop(icon,4);art.Children.Add(icon);
   var count=T(entries.Count.ToString(),11,B("#143457"),true);count.TextAlignment=TextAlignment.Center;
   var badge=new Border{Child=count,MinWidth=19,Height=18,CornerRadius=new(9),Padding=new(4,0,4,0),
    Background=new LinearGradientBrush(Color.FromArgb(251,255,255,255),Color.FromArgb(233,213,233,255),90),
    BorderThickness=new(1),BorderBrush=B("#EAFFFFFF"),Effect=new System.Windows.Media.Effects.DropShadowEffect{Color=Color.FromRgb(0,20,64),ShadowDepth=1,BlurRadius=3,Opacity=.46}};
   Canvas.SetLeft(badge,64);Canvas.SetTop(badge,2);art.Children.Add(badge);
   var label=Caption(group,108,true);
   var back=new Border{Child=label,Padding=new(1,0,1,2),HorizontalAlignment=HorizontalAlignment.Center};
   var peek=new StackCursor();
   var cell=DeskButton(Stack(art,back),$"{group} · {entries.Count} 项，滚动浏览，右键设置",expanded==group,
    ()=>Expand(expanded==group?null:group,selection:peek.Index),Settings);
   if(expanded!=group)WireStackPeek(cell,art,icon,badge,count,label,entries,peek);
   cell.Width=116;cell.Height=rowH-2;Canvas.SetTop(cell,n++*rowH);strip.Children.Add(cell);
  }
  return strip;
 }
 void Launch(DeskEntry entry,bool reveal=false){
  try{
   if(reveal&&!entry.SystemItem)Process.Start(new ProcessStartInfo("explorer.exe","/select,\""+entry.Path+"\""){UseShellExecute=true});
   else if(entry.SystemItem)Process.Start("explorer.exe",entry.Path);
   else Process.Start(new ProcessStartInfo(entry.Path){UseShellExecute=true});
   Expand(null);
  }catch{Note("文件无法打开，请检查关联或权限");}
 }
 Canvas DrawFiles(List<DeskEntry> files,int rows,int cols,int selection=-1){
  var canvas=new Canvas{Width=112*cols,Height=rowH*rows+42};
  int size=rows*cols, pages=(files.Count+size-1)/size;
  page=selection>=0&&selection<files.Count?selection/size:Math.Clamp(page,0,pages-1);
  int i=0;
  foreach(var entry in files.Skip(page*size).Take(size)){
   var art=DeskIcon(entry,43);art.HorizontalAlignment=HorizontalAlignment.Center;art.Margin=new(0,3,0,5);
   var label=Caption(entry.Title,100,false);
   bool selected=page*size+i==selection;
   var cell=DeskButton(Stack(art,new Border{Child=label,Background=selected?blue:B("#600F1626"),CornerRadius=new(6),Padding=new(2,0,2,1)}),entry.Title,selected,()=>Launch(entry),()=>Launch(entry,true));
   cell.Width=108;cell.Height=rowH-1;
   Canvas.SetTop(cell,(i%rows)*rowH);Canvas.SetLeft(cell,(cols-1-i/rows)*112+2);canvas.Children.Add(cell);i++;
  }
  StackPanel bar=new(){Orientation=Orientation.Horizontal};
  void action(string text,Action go){
   var button=DeskButton(T(text,12,white,true),text,false,go);button.Padding=new(9,5,9,5);bar.Children.Add(button);
  }
  if(pages>1){
   action("‹",()=>Expand(expanded,(page-1+pages)%pages));bar.Children.Add(T($"{page+1} / {pages}",12,white,true));action("›",()=>Expand(expanded,(page+1)%pages));
  }
  action("收起  ›",()=>Expand(null));
  var tag=new Border{Child=bar,Background=B("#BD142135"),CornerRadius=new(13)};Canvas.SetRight(tag,3);Canvas.SetTop(tag,rowH*rows+4);canvas.Children.Add(tag);
  return canvas;
 }
 void Collapse(){
  expanded=null;page=0;itemsLayer?.Dispose();itemsLayer=null;
 }
 // Keep the host fixed. Each entry moves in local DIPs, so the icon hit boxes
 // follow the same transform on scaled displays. No per-frame layout or timers.
 double stackAnchor;
 static void FlowStack(Canvas files,double anchor,bool opening,Action finished=null){
  var duration=TimeSpan.FromMilliseconds(opening?380:226);
  int count=files.Children.Count;
  for(int i=0;i<count;i++){
   var cell=(FrameworkElement)files.Children[i];
   bool footer=i==count-1;
   double dx=footer?18:files.Width-Canvas.GetLeft(cell)-cell.Width*.5-12;
   double dy=footer?0:anchor-Canvas.GetTop(cell)-cell.Height*.5;
   double distance=Math.Sqrt(dx*dx+dy*dy);
   double wave=footer?1:Math.Min(1,distance/720);
   double lag=opening?wave*78:(1-wave)*37;
   var delay=TimeSpan.FromMilliseconds(lag);
   if(opening){
    cell.RenderTransformOrigin=new Point(.5,.5);
    cell.RenderTransform=new TransformGroup{Children={new ScaleTransform(),new TranslateTransform()}};
    cell.CacheMode=new BitmapCache();
   }
   if(cell.RenderTransform is not TransformGroup transforms)continue;
   var scale=(ScaleTransform)transforms.Children[0];
   var move=(TranslateTransform)transforms.Children[1];
   void Track(Animatable obj,DependencyProperty prop,double folded,double rest){
    double start=opening?folded:(double)obj.GetValue(prop);
    var anim=new DoubleAnimationUsingKeyFrames{FillBehavior=FillBehavior.Stop};
    anim.KeyFrames.Add(new LinearDoubleKeyFrame(start,TimeSpan.Zero));
    if(lag>0)anim.KeyFrames.Add(new LinearDoubleKeyFrame(start,delay));
    if(opening){
     double settle=rest-Math.Clamp((folded-rest)*.012,-2,2);
     anim.KeyFrames.Add(new SplineDoubleKeyFrame(settle,delay+TimeSpan.FromMilliseconds(296),new KeySpline(.21,.65,.29,1)));
     anim.KeyFrames.Add(new SplineDoubleKeyFrame(rest,delay+duration,new KeySpline(.31,0,.48,1)));
    }else{
     obj.SetValue(prop,folded);
     anim.KeyFrames.Add(new SplineDoubleKeyFrame(folded,delay+duration,new KeySpline(.44,.02,.78,.55)));
    }
    obj.BeginAnimation(prop,anim);
   }
   Track(move,TranslateTransform.XProperty,dx,0);
   Track(move,TranslateTransform.YProperty,dy,0);
   Track(scale,ScaleTransform.ScaleXProperty,footer?.88:.48,1);
   Track(scale,ScaleTransform.ScaleYProperty,footer?.88:.48,1);
   double opacity=opening?0:cell.Opacity;
   cell.Opacity=opening?1:0;
   var fade=new DoubleAnimationUsingKeyFrames{FillBehavior=FillBehavior.Stop};
   fade.KeyFrames.Add(new LinearDoubleKeyFrame(opacity,TimeSpan.Zero));
   fade.KeyFrames.Add(new LinearDoubleKeyFrame(opacity,delay+TimeSpan.FromMilliseconds(opening?0:58)));
   fade.KeyFrames.Add(new LinearDoubleKeyFrame(opening?1:0,delay+TimeSpan.FromMilliseconds(opening?155:216)));
   cell.BeginAnimation(UIElement.OpacityProperty,fade);
  }
  var clock=new DoubleAnimation(1,1,TimeSpan.FromMilliseconds(opening?466:272)){FillBehavior=FillBehavior.Stop};
  clock.Completed+=(_,_)=>{
   foreach(UIElement item in files.Children)item.CacheMode=null;
   finished?.Invoke();
  };
  files.BeginAnimation(UIElement.OpacityProperty,clock);
 }
 void Expand(string name,int index=0,bool animate=true,int selection=-1){
  if(dockStacks==null)return;
  bool motion=animate&&MotionEnabled;
  if(name==null&&motion&&expanded!=null&&itemsLayer?.RootVisual is Canvas old&&old.Children.Count>0&&old.Children[0].RenderTransform is TransformGroup){
   var retiring=itemsLayer;
   expanded=null;page=0;
   old.IsHitTestVisible=false;
   dockStacks.RootVisual=DrawStrip();
   FlowStack(old,stackAnchor,false,()=>{
    if(itemsLayer==retiring)Collapse();
   });
   return;
  }
  bool paging=name!=null&&name==expanded;
  Collapse();
  if(name!=null&&groups.TryGetValue(name,out var group)&&group.Count>0){
   expanded=name;page=index;
   var rows=Math.Min(capacity,group.Count);int cols=Math.Min(Math.Max(2,(rightX-baseX-P(36))/P(112)),(group.Count+rows-1)/rows);
   int source=topY+P(groups.Keys.ToList().IndexOf(name)*rowH*StripScale);
   int y=Math.Max(topY,Math.Min(source,baseY-P(rows*rowH+45)));
   var files=DrawFiles(group,rows,cols,selection);
   itemsLayer=Layer(host,rightX-P(112*cols+6),y,P(112*cols),P(rowH*rows+42),"Muelle.StackItems");
   stackAnchor=(source-y)/factor+rowH*StripScale*.5;
   itemsLayer.RootVisual=files;
   if(motion&&!paging)FlowStack(files,stackAnchor,true);
   ShowLayer(itemsLayer);
  }
  dockStacks.RootVisual=DrawStrip();
 }
 void Detach(){
  Collapse();dockStacks?.Dispose();dockStacks=null;
  if(changedVisibility&&listView!=0&&DesktopHost().list==listView&&!IsWindowVisible(listView))ShowWindowAsync(listView,5);
  changedVisibility=false;host=listView=0;
 }
 void RefreshStrip(){
  if(dockStacks==null)return;
  string old=expanded;int pg=page;Collapse();ReadGroups();
  if(!SetWindowPos(dockStacks.Handle,0,0,0,P(118),StripHeight,0x12))throw new InvalidOperationException();
  Expand(old,pg,false);
 }
 async void Attach(){
  if(attaching||!pref.DesktopStacks||test)return;
  attaching=true;
  try{
   var (d,l)=DesktopHost();if(l==0)return;
   Detach();
   if(!IsWindowVisible(l))return;
   var screen=Forms.Screen.PrimaryScreen.Bounds;
   host=d;listView=l;factor=Math.Max(1,GetDpiForWindow(host)/96d);
   topY=screen.Top+P(48);baseY=screen.Bottom-P(118);baseX=screen.Left;rightX=screen.Right-P(129);
   rowH=Math.Min(103,(int)((baseY-topY)/factor/8));if(rowH<86)rowH=86;
   capacity=Math.Max(2,(baseY-topY-P(46))/P(rowH));
   ReadGroups();
   dockStacks=Layer(host,rightX,topY,P(118),StripHeight,"Muelle.DesktopStacks");
   dockStacks.AddHook(StackWheel);
   dockStacks.RootVisual=DrawStrip();ShowLayer(dockStacks);
   if(deskTest)ReportDesk("show "+dockStacks.Handle+" style "+GetWindowLongW(dockStacks.Handle,-20).ToString("X"));
   if(watched!=l){
    var name="Local\\MuelleStackReady"+Guid.NewGuid().ToString("N");
    using var ready=new EventWaitHandle(false,EventResetMode.ManualReset,name);
    using var guard=Process.Start(new ProcessStartInfo(Environment.ProcessPath,$"--guard-icons {Environment.ProcessId} {l} {name}"){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden});
    if(!await Task.Run(()=>ready.WaitOne(7000)))throw new InvalidOperationException();
    watched=l;
   }
   if(!pref.DesktopStacks||dockStacks==null||host!=d||DesktopHost().list!=l){Detach();return;}
   ReportDesk("ready "+dockStacks.Handle+" style "+GetWindowLongW(dockStacks.Handle,-20).ToString("X")+" visible "+IsWindowVisible(dockStacks.Handle));
   if(!IsWindowVisible(dockStacks.Handle)||(GetWindowLongW(dockStacks.Handle,-20)&0x80000)==0)throw new InvalidOperationException("Desktop layer invisible");
   reshowCount=0;authorizedUntil=Environment.TickCount64+14000;changedVisibility=true;var hidden=ShowWindowAsync(listView,0);if(deskTest)ReportDesk("hide="+hidden);
   Later(500,()=>{if(changedVisibility&&listView==l)EnsureHidden();});
  }catch(Exception e){ReportDesk(e.ToString());DeskFailed();}finally{attaching=false;}
 }
 void DeskFailed(){
  Detach();pref.DesktopStacks=false;if(deskTest)return;Save();Note("桌面堆栈暂不可用，已恢复原桌面图标");
 }
 void StartDesk(){
  refreshDesk=new(){Interval=TimeSpan.FromMilliseconds(600)};
  refreshDesk.Tick+=(_,_)=>{refreshDesk.Stop();if(dockStacks!=null)try{RefreshStrip();}catch{DeskFailed();}};
  foreach(var dir in new[]{Environment.SpecialFolder.DesktopDirectory,Environment.SpecialFolder.CommonDesktopDirectory}){
   try{
    var watch=new FileSystemWatcher(Environment.GetFolderPath(dir)){NotifyFilter=NotifyFilters.FileName|NotifyFilters.DirectoryName|NotifyFilters.Attributes};
    void update(object sender,FileSystemEventArgs e)=>Dispatcher.BeginInvoke(()=>{if(dockStacks!=null){refreshDesk.Stop();refreshDesk.Start();}});
    watch.Created+=update;watch.Deleted+=update;watch.Renamed+=update;watch.Changed+=update;watch.EnableRaisingEvents=true;watches.Add(watch);
   }catch{}
  }
  verifyDesk=new(){Interval=TimeSpan.FromSeconds(3)};
  verifyDesk.Tick+=(_,_)=>{
   if(attaching||!pref.DesktopStacks)return;
   if(dockStacks==null||!IsWindow(host)||dockStacks.IsDisposed||!IsWindow(dockStacks.Handle)){Detach();Attach();return;}
   var r=Forms.Screen.PrimaryScreen.Bounds;
   if(r.Right-P(129)!=rightX||r.Bottom-P(118)!=baseY){Detach();Later(500,Attach);}
   else EnsureHidden();
  };
  Later(3300,()=>{verifyDesk.Start();Attach();});
 }
 void DesktopOutside(){
  if(expanded==null||!Down(1))return;
  nint hit=WindowFromPoint(Cursor());
  if(hit!=itemsLayer?.Handle&&hit!=dockStacks?.Handle)Expand(null);
 }
 void StopDesk(){verifyDesk?.Stop();refreshDesk?.Stop();foreach(var w in watches)w.Dispose();Detach();}
}
