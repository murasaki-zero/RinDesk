partial class Tools {
 static BitmapSource DemoGlass(int w,int h){
  var v=new DrawingVisual();
  using(var dc=v.RenderOpen()){
   dc.DrawRectangle(Wash(65,(0,"#9583D9"),(.35,"#EEC6DE"),(.61,"#8397EE"),(1,"#274778")),null,new Rect(0,0,w,h));
   for(int i=0;i<12;i++){
    var s=Geometry.Parse($"M-30 {i*110+140} Q 130 {i*110-87} 232 {i*110+38} T 470 {i*110-20}");
    dc.DrawGeometry(null,new Pen(B(i%2==0?"#66F5F8FF":"#61254993"),15),s);
   }
  }
  var img=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);img.Render(v);img.Freeze();return img;
 }
 static async Task<int> DemoLenses(Window w){
  var root=(FrameworkElement)w.Content;
  root.Measure(new Size(404,1500));int height=(int)Math.Ceiling(root.DesiredSize.Height);
  root.Arrange(new Rect(0,0,404,height));root.UpdateLayout();
  var image=DemoGlass(404,height);
  ((Border)root).Background=new ImageBrush(image);
  var layer=new Backdrop(image,1);
  int placed=await Refract(root,layer);
  if(await Refract(root,layer)!=0)throw new Exception("idle repaint");
  return placed;
 }
 async Task CheckDismiss(List<string> result){
  var list=Stack();int removed=0;
  var a=NoticeCard("日历",DateTime.Now,new[]{"会议提醒","十分钟后开始"},async box=>{removed++;await SlideNotice(box);list.Children.Remove(box);},out var x);
  var b=NoticeCard("提醒事项",DateTime.Now,new[]{"查看今天的日程"},_=>throw new Exception("wrong notice"),out _);
  list.Children.Add(a);list.Children.Add(b);
  var w=Float(380);
  w.Content=new Border{Padding=new(10),Child=list,Background=Wash(35,(0,"#ADBCE8"),(1,"#DAE4FE"))};
  x.Opacity=1;x.IsHitTestVisible=true;Render("notice-hover",w);
  x.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  if(!await Until(()=>list.Children.Count==1)||list.Children[0]!=b||removed!=1)throw new Exception("wrong notification");
  w.Close();result.Add("dismiss one of two simulated notices OK");
 }
 void CheckCardActions(List<string> result){
  if(!test)throw new InvalidOperationException("Widget checks require test mode");
  var c=new CenterSurface{Win=Float(404),Order=new(){"clock","calendar","disk"},Scroll=new()};
  c.Scroll.Content=c.Body;
  c.Scroll.VerticalScrollBarVisibility=ScrollBarVisibility.Hidden;
  foreach(string id in c.Order){c.Cards[id]=new Border();c.Sizes[id]=0;}
  void Verify(bool ok,string name){if(!ok)throw new Exception("Widget "+name);}
  void Menu(string id,string header){
   var item=c.Slots[id].ContextMenu.Items.OfType<MenuItem>().Single(x=>Equals(x.Header,header));
   item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
  }
  IEnumerable<Button> Buttons(DependencyObject root){
   if(root is Button b){yield return b;yield break;}
   foreach(var el in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
    foreach(var item in Buttons(el))yield return item;
  }
  try{
   InstallCards(c);
   c.Scroll.Measure(new Size(384,125));c.Scroll.Arrange(new Rect(0,0,384,125));c.Scroll.UpdateLayout();
   var clock=c.Slots["clock"];var shift=(TranslateTransform)clock.RenderTransform;
   int Target(double x,double y)=>DropIndex(c,clock,new Point(x,y),shift);
   shift.X=200;
   Verify(Target(260,40)==1&&Target(20,40)==0,"drag hit testing uses original positions");
   Verify(Target(-1,40)==-1&&Target(390,40)==-1&&Target(20,141)==-1,"reject outside and clipped rows");
   Menu("clock","编辑组件");
   Verify(c.Editing&&CardKeyTarget(c,"clock",Key.Right)==1&&CardKeyTarget(c,"calendar",Key.Left)==0,"paired keys");
   Verify(CardKeyTarget(c,"calendar",Key.Right)==-1&&CardKeyTarget(c,"disk",Key.Left)==-1,"no horizontal row crossing");
   c.CancelDrag=()=>c.CancelDrag=null;
   Verify(CancelCardAction(c)&&c.Editing&&c.CancelDrag==null,"escape cancels drag first");
   Verify(CancelCardAction(c)&&!c.Editing&&!CancelCardAction(c),"escape finishes editing then closes");
   Menu("clock","移除世界时钟");Menu("disk","移除系统盘");Menu("calendar","移除日历");
   Verify(c.Order.Count==0&&c.Body.Children.Count==1,"empty layout");
   Buttons(c.Body).Single().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   var add=Buttons(c.Body).Single(b=>System.Windows.Automation.AutomationProperties.GetName(b)=="添加世界时钟");
   add.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Verify(c.Editing&&c.Order.SequenceEqual(new[]{"clock"})&&SizeOf(c,"clock")==0,"restore last hidden card with size");
   Menu("clock","完成编辑");Verify(!c.Editing,"finish from menu");
   result.Add("widget menu, empty layout, keyboard, cancel and drag bounds OK");
  }finally{c.Win.Close();}
 }
 async Task CheckCenterSurface(List<string> result){
  CheckCardActions(result);
  var w=Float(404);
  w.ShowActivated=false;w.Topmost=false;w.Left=-13000;w.Top=-14000;w.Title="Muelle.CenterSurfaceCheck";
  var d=Display;
  try{
   var body=Stack(SkyCard(weather),WorldClocks(out var tick),CalendarMonth(out var roll));
   tick(DateTime.UtcNow);
   for(int i=0;i<6;i++)body.Children.Add(Tile(T("预览",13),new(15)));
   var ready=OpenCenter(w,d,body,()=>{},out _,true);
   w.Show();await Task.Delay(250);
   var h=Handle(w);
   int hr=DwmGetWindowAttribute(h,38,out int kind,4);
   var actual=await DemoLenses(w);
   result.Add($"transparent={ready} backdrop={kind} lenses={actual} height={w.ActualHeight:0}");
   if(!ready||actual<4||(hr==0&&kind==3)||w.ActualHeight>d.Bounds.Height-80||w.ActualHeight<240)throw new InvalidOperationException("Notification surface");
  }finally{w.Close();}
 }
}
