using Windows.UI.Notifications;
partial class Tools {
 async Task BannerCheck(){
  var log=new List<string>();
  string token=Guid.NewGuid().ToString("N")[..7];
  pref.TopBanners=true;
  StartBanners(true);
  log.Add("found native "+(toastHost!=0)+" WinEvent="+(toastEvents!=0));
  try{
   var sender=ToastNotificationManager.CreateToastNotifier("app.muelle.settings");
   void Send(int id){
    var data=new global::Windows.Data.Xml.Dom.XmlDocument();
    data.LoadXml($"<toast><visual><binding template=\"ToastGeneric\"><text>Muelle 横幅自检 {id}/2</text><text>仅本机测试 · 无需操作 · {token}</text></binding></visual><audio silent=\"true\"/></toast>");
    sender.Show(new ToastNotification(data){Tag=token+id,Group="MuelleTest",ExpirationTime=DateTimeOffset.Now.AddSeconds(18)});
   }
   bool pass=false,noFocus=false,close=false,second=false;
   int overlap=0,samples=0;
   var warm=Float(165,true);warm.Left=-30000;warm.Content=Shell(T(""));warm.Show();warm.Close();
   Send(1);
   var before=Environment.TickCount64;
   string last="";var seen=new HashSet<string>();
   for(int i=0;i<246;i++){
    await Task.Delay(52);
    if(toastHost==0)continue;
    var rect=BoundsOf(toastHost);
    long elapsed=Environment.TickCount64-before;
    var status=$"{rect} shell={nativeOnly} count={bannerWindows.Count} cloak={Cloaked(toastHost)}";
    if(status!=last&&log.Count<40){log.Add($"{elapsed} "+status);last=status;}
    if(!second&&elapsed>=850){Send(2);second=true;}
    if(bannerWindows.Count>0){
     var window=bannerWindows.FirstOrDefault(w=>w.Tag is ToastFace t&&t.Data.Lines.Any(l=>l.Contains(token)));
     if(window==null)continue;
     foreach(var card in bannerWindows)
      if(card.Tag is ToastFace f&&f.Data.Lines.Any(l=>l.Contains(token))&&seen.Add(f.Data.Lines[0]))log.Add($"{elapsed} test identities seen {seen.Count}");
     if(Forms.Screen.AllScreens.Any(s=>s.Bounds.IntersectsWith(rect)))overlap++;
     samples++;
     var overlay=Handle(window);var box=BoundsOf(overlay);
     var hit=GetAncestor(WindowFromPoint(new Drawing.Point(box.Left+box.Width/2,box.Top+box.Height/2)),2);
     if(!pass&&hit==overlay&&box.Top>=toastScreen.Top&&box.Top<toastScreen.Top+toastScreen.Height/3&&box.Right>=toastScreen.Right-50){
      pass=true;
      noFocus=(GetWindowLongW(overlay,-20)&0x08000020)==0x08000000;
      log.Add($"card {box} hitCustom={pass} noFocus={noFocus}");
     }
     if(!close&&elapsed>=1950&&bannerWindows.Count>=1&&window.Tag is ToastFace face&&face.Data.Lines.Any(l=>l.Contains(token))){
      close=true;await ActOnBanner(window,face,1);log.Add("dispatched close on unique test toast");
     }
    }
    if(elapsed>9900&&bannerWindows.Count==0&&rect.Height==0)break;
   }
   log.Add($"samples={samples} overlaps={overlap} actions={actionsSent} faces={observedFaces} remaining={bannerWindows.Count}");
   if(observedFaces>=2&&seen.Count>=2&&actionsSent==1&&samples>=4&&pass&&noFocus&&overlap==0&&bannerWindows.Count==0)log.Add("top banner OK");
  }catch(Exception ex){log.Add(ex.GetType().Name+" "+ex.TargetSite?.Name);}
  finally{StopBanners();log.AddRange(probeLog);File.WriteAllLines(Path.Combine(AppContext.BaseDirectory,"notify-probe.txt"),log);Shutdown();}
 }
}
