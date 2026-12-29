partial class Tools {
 static bool centerProbe;
 async Task MeasureCenter(){
  var log=new List<string>();
  try{
   log.Add($"animation={SystemParameters.ClientAreaAnimation} tier={RenderCapability.Tier>>16}");
   var warm=Stopwatch.StartNew();PrimeCenter();log.Add($"prepare={warm.Elapsed.TotalMilliseconds:F1}");await Task.Delay(125);
   for(int i=0;i<3;i++){
    var stamp=Stopwatch.StartNew();
    var sample=new List<(double ms,double x,double opacity)>();

    void Record(object sender,EventArgs e){
     if(panel?.Content is FrameworkElement view)
      sample.Add((stamp.Elapsed.TotalMilliseconds,view.RenderTransform.Value.OffsetX,view.Opacity));
    }
    CompositionTarget.Rendering+=Record;
    try{
     if(!RouteCenterKey(37,true,true,false,false))throw new Exception("shortcut");
     await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.Background);
     consumed[37]=false;
     var w=panel??throw new Exception("missing panel");var root=(FrameworkElement)w.Content;
     var show=stamp.Elapsed.TotalMilliseconds;
     await Task.Delay(610);
     var settled=stamp.Elapsed.TotalMilliseconds;
     var end=root.RenderTransform.Value.OffsetX;
     var stable=root.Opacity==1&&Math.Abs(end)<.1;
     var loaded=Faces(root).Count(v=>v.Face.Background is ImageBrush);
     DisplayNotices(center.Notices,new[]{new Notice(100,DateTimeOffset.Now,"test","本机测试",new[]{"动画测试"})},(_,_)=>Task.CompletedTask);
     CalendarPanel();
     await Task.Delay(325);
     var frames=sample.Where(f=>f.ms<settled).ToArray();
     var visible=frames.Where(f=>f.opacity>.05&&f.x<400).ToArray();
     var entering=visible.TakeWhile(f=>f.ms<visible.First().ms+345).ToArray();
     var gaps=entering.Zip(entering.Skip(1),(a,b)=>b.ms-a.ms).ToArray();
     log.Add($"cycle {i} key-to-show={show:F1} visible={visible.First().ms:F1} glass={loaded} frames={frames.Length} moving={frames.Count(f=>Math.Abs(f.x)>.2)} max-gap={gaps.DefaultIfEmpty().Max():F1} settled={stable} closed={!w.IsVisible} remaining={panel!=null}");
     log.Add(string.Join(" ",frames.Take(31).Select(f=>$"{f.ms:F0}/{f.x:F1}/{f.opacity:F2}")));
     if(!stable||w.IsVisible||panel!=null||((NoticeState)center.Notices.Tag).Shown.Length>0||center.Clock.IsEnabled||center.ReleaseGlass!=null||center.Notices.Children.Count!=1||
       Faces(root).Any(v=>v.Face.Background is ImageBrush))throw new Exception("panel state");
     if(MotionEnabled&&(!entering.Any(f=>f.x<0)||entering.Length<4))throw new Exception("missing movement");
    }finally{CompositionTarget.Rendering-=Record;}
   }
   CalendarPanel();await Task.Delay(123);CalendarPanel();await Task.Delay(45);CalendarPanel();await Task.Delay(640);
   if(center.Entering||center.Leaving||panel!=center.Win||!center.Win.IsVisible||center.Root.Opacity!=1)throw new Exception("reopen");
   CloseSheet();if(center.Win.IsVisible||center.Clock.IsEnabled)throw new Exception("close");
   log.Add("rapid reopen OK");
   CalendarPanel();CalendarPanel();await Task.Delay(135);
   if(panel!=null||center.Clock.IsEnabled||center.Win.IsVisible)throw new Exception("interrupted");
   log.Add("early cancel OK");log.Add("center checks OK");
  }catch(Exception ex){log.Add("FAIL "+ex.ToString());}
  finally{File.WriteAllLines(Path.Combine(AppContext.BaseDirectory,"center-test.txt"),log);Shutdown();}
 }
}
