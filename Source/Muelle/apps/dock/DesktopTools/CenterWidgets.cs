partial class Tools {
 // The editor works with stable IDs; hiding a card never deletes its underlying data.
 static readonly string[] DefaultCards={"weather","clock","notices","calendar"};
 static readonly Dictionary<string,(string title,string glyph)> Catalog=new(){
  ["weather"]=("天气","\uE706"),["clock"]=("世界时钟","\uE917"),["notices"]=("通知","\uEA8F"),
  ["calendar"]=("日历","\uE787"),["memory"]=("内存","\uE9D9"),["disk"]=("系统盘","\uEDA2"),["network"]=("实时网速","\uE701")
 };
 static string LayoutFile=>Path.Combine(Home,"widgets.json");
 static int SizeOf(CenterSurface c,string id)=>c.Sizes.GetValueOrDefault(id,1);
 sealed class LayoutData {
  public List<string> Order{get;set;}
  public Dictionary<string,int> Sizes{get;set;}
 }
 static void LoadLayout(CenterSurface c){
  c.Order=DefaultCards.ToList();
  // Render checks count the default panels. Never depend on the user's layout.
  if(test&&!centerProbe)return;
  try{
   var json=File.ReadAllText(LayoutFile);
   var saved=json.TrimStart().StartsWith("[")?new LayoutData{Order=JsonSerializer.Deserialize<List<string>>(json)}:JsonSerializer.Deserialize<LayoutData>(json);
   if(saved?.Order==null)return;
   var valid=saved.Order.Where(k=>k!=null&&Catalog.ContainsKey(k)).Distinct().ToList();
   if(valid.Count>0||saved.Order.Count==0)c.Order=valid;
   if(saved.Sizes!=null)foreach(var (key,n) in saved.Sizes)
    if(Catalog.ContainsKey(key)&&n is >=0 and <=2)c.Sizes[key]=n;
  }catch(Exception e)when(e is IOException or JsonException or UnauthorizedAccessException){}
 }
 static void SaveCards(List<string> cards,Dictionary<string,int> sizes){
  var temp=LayoutFile+".tmp";
  File.WriteAllText(temp,JsonSerializer.Serialize(new LayoutData{Order=cards,Sizes=sizes}));
  File.Move(temp,LayoutFile,true);
 }
 [StructLayout(LayoutKind.Sequential)]
 struct MemoryStatus{public uint length,load;public ulong total,free,limit,left,virt,available,extended;}
 [DllImport("kernel32.dll")]static extern bool GlobalMemoryStatusEx(ref MemoryStatus info);
 static FrameworkElement MeterCard(CenterSurface c,string id){
  int size=SizeOf(c,id);
  var value=T("—",size==0?24:size==2?38:21,ink,true);
  var detail=T("",12,second);
  var line=new Border{Height=6,CornerRadius=new(3),Background=B("#240D2445"),Margin=new(0,10,0,7)};
  var progress=new ScaleTransform(0,1);
  line.Child=new Border{Background=Wash(0,(0,"#0078FF"),(1,"#18BBA4")),CornerRadius=new(3),RenderTransform=progress};
  var title=T(Catalog[id].title,14,ink,true);
  var body=size==1?Stack(Row(title,value),line,detail):Stack(title,value,line,detail);
  if(size!=1){value.Margin=new(0,size==0?12:20,0,4);detail.TextWrapping=TextWrapping.Wrap;}
  var plot=new System.Windows.Shapes.Polyline{Stroke=blue,StrokeThickness=2.4,StrokeLineJoin=PenLineJoin.Round};
  var points=new Queue<double>();
  if(size==2){
   var graph=new Canvas{Width=340,Height=96,Margin=new(0,9,0,0)};
   for(int y=0;y<=96;y+=32)graph.Children.Add(new System.Windows.Shapes.Line{X2=340,Y1=y,Y2=y,Stroke=B("#40B6D4F9")});
   graph.Children.Add(plot);body.Children.Add(graph);
   body.Children.Add(T(id=="network"?"下载速度趋势":"使用率趋势",12,second));
  }
  void Sample(double n){
   if(size!=2)return;
   points.Enqueue(n);while(points.Count>40)points.Dequeue();
   double hi=id=="network"?Math.Max(1024,points.Max()):1;
   var path=new PointCollection();
   if(points.Count==1)path.Add(new Point(0,96-96*n/hi));
   int i=0;foreach(var v in points)path.Add(new Point(points.Count==1?340:i++*340d/(points.Count-1),96-96*v/hi));
   plot.Points=path;
  }
  if(id=="network")line.Visibility=Visibility.Collapsed;
  detail.Margin=new(0,id=="network"?6:0,0,0);
  Net prev=null;
  long next=0;
  c.Updates[id]=()=>{
   long now=Environment.TickCount64;
   if(now<next)return;
   next=now+(id=="disk"?10000:900);
   try{
    if(id=="network"){
     var sample=Network();
     if(prev!=null&&sample.Tick>prev.Tick&&sample.Tick-prev.Tick<5000){
      var sec=(sample.Tick-prev.Tick)/1000d;
      Sample(Math.Max(0,(sample.Down-prev.Down)/sec));value.Text="↓ "+Speed((sample.Down-prev.Down)/sec);
      detail.Text="上传   ↑ "+Speed((sample.Up-prev.Up)/sec);
     }else{value.Text="—";detail.Text="正在采样…";}
     prev=sample;return;
    }
    double total,free;
    if(id=="memory"){
     var m=new MemoryStatus{length=64};
     if(!GlobalMemoryStatusEx(ref m))throw new IOException();
     total=m.total;free=m.free;
    }else{
     var disk=new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory));
     total=disk.TotalSize;free=disk.AvailableFreeSpace;
    }
    double used=Math.Clamp(1-free/Math.Max(1,total),0,1);
    value.Text=used.ToString("0%");
    progress.ScaleX=used;Sample(used);
    detail.Text=$"可用 {free/1073741824:0.0} GB     共 {total/1073741824:0.0} GB";
   }catch{value.Text="—";detail.Text="暂时无法读取";progress.ScaleX=0;}
  };
  body.MinHeight=size==0?151:size==2?276:0;
  return Tile(body,new(16,11,16,13));
 }
 static void TickCards(CenterSurface c){
  foreach(var id in c.Order)if(c.Updates.TryGetValue(id,out var tick))tick();
 }
 static void RefreshCard(CenterSurface c,string id){
  int size=SizeOf(c,id);
  switch(id){
   case "weather":
    c.Sky.Child=SkyCard(weather,false,size);c.Cards[id]=c.Sky;break;
   case "clock":
    c.Cards[id]=WorldClocks(out c.Tick,size);c.Tick(DateTime.UtcNow);break;
   case "calendar":c.Cards[id]=CalendarMonth(out c.Midnight,size);break;
   case "notices":
    c.NoticeScroller.Height=size==0?150:size==2?297:double.NaN;
    c.NoticeScroller.VerticalScrollBarVisibility=size==1?ScrollBarVisibility.Disabled:ScrollBarVisibility.Hidden;
    ((NoticeState)c.Notices.Tag).Clear.Visibility=size==0?Visibility.Collapsed:Visibility.Visible;
    break;
   default:c.Cards[id]=MeterCard(c,id);break;
  }
 }
 void InstallCards(CenterSurface c){
  c.CancelDrag?.Invoke();
  // Detach before reparenting: cards retain clock state, calendar selection and notices.
  foreach(var id in c.Slots.Keys.Except(c.Order))foreach(var lens in Faces(c.Slots[id])){
   lens.Box=Rect.Empty;
   lens.Contrast(false);
   lens.Face.Child=null;
   lens.Face.Background=B("#BFD8E6F4");
  }
  foreach(var slot in c.Slots.Values)slot.Children.Clear();
  c.Slots.Clear();c.Body.Children.Clear();
  if(c.Editing){
   var reset=Btn(Centered("恢复默认",12,blue,true),()=>ChangeCards(c,DefaultCards.ToList(),new()),B("#CCFFFFFF"),6);
   c.Body.Children.Add(Tile(Row(T("拖动或用方向键排序，点选尺寸",13,ink,true),reset),new(12,6,10,6)));
  }
  Grid row=null;
  foreach(string id in c.Order){
   var size=SizeOf(c,id);
   var slot=new Grid{Background=Brushes.Transparent,VerticalAlignment=VerticalAlignment.Top};
   c.Slots[id]=slot;
   var card=c.Cards[id];
   card.Height=size==0?(id=="weather"?190:180):double.NaN;
   card.IsHitTestVisible=!c.Editing;
   slot.Children.Add(card);
   if(c.Editing){
    slot.RowDefinitions.Add(new(){Height=GridLength.Auto});
    slot.RowDefinitions.Add(new(){Height=GridLength.Auto});
    var tools=EditTools(c,id);Grid.SetRow(tools,1);slot.Children.Add(tools);
   }
   slot.ContextMenu=SizeMenu(c,id);
   WireDrag(c,id,slot);
   if(size!=0){row=null;c.Body.Children.Add(slot);continue;}
   if(row==null){
    row=new Grid();
    row.ColumnDefinitions.Add(new());row.ColumnDefinitions.Add(new(){Width=new GridLength(10)});row.ColumnDefinitions.Add(new());
    row.Children.Add(slot);c.Body.Children.Add(row);
   }else{Grid.SetColumn(slot,2);row.Children.Add(slot);row=null;}
  }
  if(c.Editing)AddGallery(c);
  else if(c.Order.Count==0)c.Body.Children.Add(Tile(Btn(Centered("＋  添加组件",14,blue,true),()=>ToggleCards(c),B("#96FFFFFF"),10),new(10)));
  TickCards(c);
  (c.Win.Tag as Action)?.Invoke();
 }
 static readonly string[] SizeLabels={"小","中","大"};
 ContextMenu SizeMenu(CenterSurface c,string id){
  var menu=new ContextMenu();
  for(int i=0;i<3;i++){
   int size=i;
   var item=new MenuItem{Header=SizeLabels[i]+"号",IsChecked=SizeOf(c,id)==i};
   item.Click+=(_,_)=>ResizeCard(c,id,size);menu.Items.Add(item);
  }
  menu.Items.Add(new Separator());
  var edit=new MenuItem{Header=c.Editing?"完成编辑":"编辑组件"};
  edit.Click+=(_,_)=>ToggleCards(c);menu.Items.Add(edit);
  var remove=new MenuItem{Header="移除"+Catalog[id].title};
  remove.Click+=(_,_)=>RemoveCard(c,id);menu.Items.Add(remove);
  return menu;
 }
 void RemoveCard(CenterSurface c,string id){
  int index=c.Order.IndexOf(id);
  if(index<0)return;
  ChangeCards(c,c.Order.Where(k=>k!=id).ToList());
  if(c.Editing&&c.Order.Count>0)c.Slots[c.Order[Math.Min(index,c.Order.Count-1)]].Focus();
 }
 FrameworkElement EditTools(CenterSurface c,string id){
  var group=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
  for(int i=0;i<3;i++){
   int size=i;bool active=SizeOf(c,id)==i;
   var btn=Btn(Centered(SizeLabels[i],12,active?white:ink,true),()=>ResizeCard(c,id,size),active?blue:B("#DBFFFFFF"),0,!active);
   btn.Width=34;btn.Height=26;
   string label=Catalog[id].title+" · "+SizeLabels[i]+"号";
   btn.ToolTip=label;System.Windows.Automation.AutomationProperties.SetName(btn,label);
   group.Children.Add(btn);
  }
  group.Children.Add(CenterIcon("\uE738","移除"+Catalog[id].title,()=>RemoveCard(c,id),26));
  group.Margin=new(0,-6,0,10);
  return group;
 }
 void ResizeCard(CenterSurface c,string id,int n){
  if(SizeOf(c,id)==n)return;
  var sizes=new Dictionary<string,int>(c.Sizes){[id]=n};
  ChangeCards(c,c.Order,sizes);
 }
 void ToggleCards(CenterSurface c){
  c.Editing=!c.Editing;
  c.EditText.Text=c.Editing?"完成":"编辑";
  InstallCards(c);
  if(!c.Editing&&panel==c.Win)RefreshCenter(c,false);
  c.Scroll.ScrollToHome();
 }
 bool CancelCardAction(CenterSurface c){
  if(c.CancelDrag!=null){c.CancelDrag();return true;}
  if(!c.Editing)return false;
  ToggleCards(c);return true;
 }
 void ChangeCards(CenterSurface c,List<string> order,Dictionary<string,int> sizes=null){
  sizes??=c.Sizes;
  try{if(!test)SaveCards(order,sizes);}
  catch(Exception e)when(e is IOException or UnauthorizedAccessException){Note("暂时无法保存组件排列");return;}
  var old=c.Sizes;c.Sizes=sizes;c.Order=order;
  foreach(string id in Catalog.Keys)if(old.GetValueOrDefault(id,1)!=SizeOf(c,id))RefreshCard(c,id);
  InstallCards(c);
 }
 void MoveCard(CenterSurface c,int from,int to){
  if(from==to||from<0||from>=c.Order.Count||to<0||to>=c.Order.Count)return;
  var next=c.Order.ToList();string id=next[from];next.RemoveAt(from);next.Insert(to,id);ChangeCards(c,next);
 }
 static int CardKeyTarget(CenterSurface c,string id,Key key){
  int i=c.Order.IndexOf(id);
  if(i<0)return -1;
  int dest=key switch{Key.Up or Key.Left=>i-1,Key.Down or Key.Right=>i+1,_=>-1};
  if(dest<0||dest>=c.Order.Count)return -1;
  // Horizontal moves only swap the two small cards sharing a row.
  if(key is Key.Left or Key.Right){
   var slot=c.Slots[id];
   if(slot.Parent is not Grid row||c.Slots[c.Order[dest]].Parent!=row)return -1;
  }
  return dest;
 }
 static bool InCardViewport(CenterSurface c,Point p)=>
  p.X>=0&&p.X<c.Scroll.ActualWidth&&p.Y>=0&&p.Y<c.Scroll.ActualHeight;
 static int DropIndex(CenterSurface c,Grid slot,Point p,TranslateTransform shift){
   if(!InCardViewport(c,c.Body.TranslatePoint(p,c.Scroll)))return -1;
   for(int i=0;i<c.Order.Count;i++){
    var other=c.Slots[c.Order[i]];
    var pos=other.TranslatePoint(new Point(),c.Body);
    if(other==slot)pos-=new Vector(shift.X,shift.Y);
    if(p.X>=pos.X&&p.X<pos.X+other.ActualWidth&&p.Y>=pos.Y&&p.Y<pos.Y+other.ActualHeight)return i;
   }
   return -1;
 }
 void WireDrag(CenterSurface c,string id,Grid slot){
  Point start=default;bool armed=false,dragging=false;int dest=-1;
  var shift=new TranslateTransform();slot.RenderTransform=shift;
  var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(22)};
  if(c.Editing){
   slot.Cursor=Cursors.SizeAll;slot.Focusable=true;
   System.Windows.Automation.AutomationProperties.SetName(slot,Catalog[id].title+"，方向键排序，Delete 移除");
   slot.PreviewKeyDown+=(_,e)=>{
    if(!slot.IsKeyboardFocused||Keyboard.Modifiers!=ModifierKeys.None||c.CancelDrag!=null)return;
    if(e.Key==Key.Delete){e.Handled=true;if(!e.IsRepeat)RemoveCard(c,id);return;}
    if(e.Key is not (Key.Up or Key.Down or Key.Left or Key.Right))return;
    e.Handled=true;
    MoveCard(c,c.Order.IndexOf(id),CardKeyTarget(c,id,e.Key));
    c.Slots[id].Focus();
    c.Slots[id].BringIntoView();
   };
  }
  void Reset(){
   if(!armed)return;
   armed=dragging=false;timer.Stop();c.CancelDrag=null;
   if(slot.IsMouseCaptured)slot.ReleaseMouseCapture();
   shift.X=shift.Y=0;slot.Opacity=1;dest=-1;
   foreach(var s in c.Slots.Values){s.Background=Brushes.Transparent;Panel.SetZIndex(s,0);}
   if(slot.Parent is Grid row)Panel.SetZIndex(row,0);
  }
  void Track(){
   var p=Mouse.GetPosition(c.Body);
   shift.X=slot.ActualWidth<250?p.X-start.X:0;shift.Y=p.Y-start.Y;
   int target=DropIndex(c,slot,p,shift);
   if(target==dest)return;
   if(dest>=0)c.Slots[c.Order[dest]].Background=Brushes.Transparent;
   dest=target;
   if(dest>=0&&c.Order[dest]!=id)c.Slots[c.Order[dest]].Background=B("#AF258BFF");
  }
  timer.Tick+=(_,_)=>{
   if(!slot.IsMouseCaptured||!slot.IsLoaded||Mouse.LeftButton!=MouseButtonState.Pressed){Reset();return;}
   var point=Mouse.GetPosition(c.Scroll);
   if(!InCardViewport(c,point))return;
   double y=point.Y;
   if(y<32||y>c.Scroll.ActualHeight-32){
    c.Scroll.ScrollToVerticalOffset(c.Scroll.VerticalOffset+(y<32?-10:10));Track();
   }
  };
  slot.PreviewMouseLeftButtonDown+=(_,e)=>{
   if(c.CancelDrag!=null||(!c.Editing&&e.StylusDevice!=null))return;
   for(var x=e.OriginalSource as DependencyObject;x!=null&&x!=slot;x=x is Visual?VisualTreeHelper.GetParent(x):LogicalTreeHelper.GetParent(x))
    if(x is ButtonBase or System.Windows.Controls.Primitives.ScrollBar)return;
   if(c.Editing)slot.Focus();
   if(!slot.CaptureMouse())return;
   start=e.GetPosition(c.Body);armed=true;c.CancelDrag=Reset;
  };
  slot.PreviewMouseMove+=(_,e)=>{
   if(!armed)return;
   if(!slot.IsMouseCaptured||e.LeftButton!=MouseButtonState.Pressed){Reset();return;}
   if(!dragging){
    if((e.GetPosition(c.Body)-start).Length<7)return;
    dragging=true;
    dest=-1;Panel.SetZIndex(slot,9);if(slot.Parent is Grid row)Panel.SetZIndex(row,9);
    slot.Opacity=.82;timer.Start();
   }
   Track();e.Handled=true;
  };
  slot.LostMouseCapture+=(_,_)=>Reset();
  slot.Unloaded+=(_,_)=>Reset();
  slot.PreviewMouseLeftButtonUp+=(_,e)=>{
   if(!armed)return;
   if(!dragging||!slot.IsMouseCaptured){Reset();return;}
   e.Handled=true;Track();
   int target=dest;
   Reset();MoveCard(c,c.Order.IndexOf(id),target);
  };
 }
 void AddGallery(CenterSurface c){
  var body=c.Body;
  var gallery=new UniformGrid{Columns=2,Margin=new(0,9,0,0)};
  foreach(var key in Catalog.Keys.Except(c.Order)){
   var meta=Catalog[key];
   var glyph=Centered(meta.glyph,16,blue);glyph.FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");glyph.Width=26;
   var add=Btn(Row(Beside(glyph,T(meta.title,13,ink,true)),T("＋",16,blue,true)),()=>ChangeCards(c,c.Order.Append(key).ToList()),B("#8AFFFFFF"),8);
   System.Windows.Automation.AutomationProperties.SetName(add,"添加"+meta.title);gallery.Children.Add(add);
  }
  body.Children.Add(Tile(Stack(T(gallery.Children.Count>0?"添加组件":"已添加全部组件",15,ink,true),gallery),new(14,14,14,11)));
  (c.Win.Tag as Action)?.Invoke();
 }
}

