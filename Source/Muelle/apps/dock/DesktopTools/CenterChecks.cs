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
 async Task CheckCenterSurface(List<string> result){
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
