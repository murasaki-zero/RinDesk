using Windows.UI.Notifications.Management;
using Windows.UI.Notifications;
partial class Tools {
 async Task CheckRemoval(){
  var log=new List<string>();
  const string app="app.muelle.settings";
  string tag="Rm"+Guid.NewGuid().ToString("N")[..8],marker="Muelle 清除自检 "+tag;
  try{
   var api=UserNotificationListener.Current;
   log.Add("access "+api.GetAccessStatus());
   var start=DateTimeOffset.Now.AddSeconds(-1);
   var sender=ToastNotificationManager.CreateToastNotifier(app);
   for(int i=0;i<3;i++){
    var data=new global::Windows.Data.Xml.Dom.XmlDocument();
    data.LoadXml($"<toast><visual><binding template=\"ToastGeneric\"><text>{marker}</text><text>静默自检 {i+1}</text></binding></visual><audio silent=\"true\"/></toast>");
    sender.Show(new ToastNotification(data){Tag=tag+i,Group="MuelleTest",ExpirationTime=start.AddSeconds(20),SuppressPopup=true});
    await Task.Delay(120);
   }
   await Task.Delay(640);
   async Task<(uint Id,DateTimeOffset Created)[]> Mine(){
    var list=await api.GetNotificationsAsync(NotificationKinds.Toast);
    return list.Where(n=>n.CreationTime>=start&&n.AppInfo?.AppUserModelId==app&&ReadNotice(n)?.Lines[0]==marker)
     .Select(n=>(n.Id,n.CreationTime)).ToArray();
   }
   var batch=await Mine();
   log.Add($"test present {batch.Length}");
   if(batch.Length!=3)return;
   try{log.Add("get single "+(api.GetNotification(batch[0].Id)?.CreationTime==batch[0].Created));}
   catch(Exception e){log.Add("single "+e.GetType().Name+" "+e.HResult.ToString("X"));}
   int keep=await RemoveBatch(api,new[]{(batch[0].Id,batch[0].Created.AddSeconds(-20))});
   int count=(await Mine()).Length;
   int left=await RemoveBatch(api,batch[..2]);
   var remaining=await Mine();
   log.Add($"before={count} failed={left} remaining={remaining.Length}");
   int single=await RemoveBatch(api,batch[2..]);
   if(keep==0&&count==3&&left==0&&remaining.SequenceEqual(batch[2..])&&single==0&&(await Mine()).Length==0)log.Add("remove OK");
  }catch(Exception e){log.Add($"{e.GetType().Name} {e.HResult:X} {e.TargetSite?.Name}");}
  finally{File.WriteAllLines(Path.Combine(AppContext.BaseDirectory,"remove-test.txt"),log);Shutdown();}
 }
}
