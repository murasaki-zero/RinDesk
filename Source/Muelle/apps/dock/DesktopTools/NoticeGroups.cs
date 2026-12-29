using Windows.UI.Notifications.Management;
using Windows.UI.Notifications;
using AppInfo=Windows.ApplicationModel.AppInfo;
partial class Tools {
 sealed record Notice(uint Id,DateTimeOffset Created,string Key,string Source,string[] Lines,AppInfo App=null);
 sealed class NoticeState {
  public Button Clear;
  public TextBlock Title;
  public HashSet<string> Open=new(StringComparer.OrdinalIgnoreCase);
  public (uint Id,DateTimeOffset Created)[] Shown=Array.Empty<(uint,DateTimeOffset)>();
  public bool Busy;
  public bool More;
 }
 StackPanel noticeBody;
 static Notice ReadNotice(UserNotification n){
  try{
   var app=n.AppInfo;var label=app?.DisplayInfo?.DisplayName;
   if(string.IsNullOrWhiteSpace(label))label="Windows";
   var key=app?.AppUserModelId;
   var lines=n.Notification.Visual.GetBinding("ToastGeneric")?.GetTextElements()
     .Select(t=>t.Text?.Replace("\n"," ").Replace("\r"," ").Trim()).Where(t=>!string.IsNullOrWhiteSpace(t)).Take(3).ToArray();
   if(lines==null||lines.Length==0)lines=new[]{"新通知"};
   return new(n.Id,n.CreationTime,string.IsNullOrEmpty(key)?label:key,label,lines,app);
  }catch{return null;}
 }
 static async Task LoadLogo(Border host,AppInfo app,int size){
  try{
   var icon=app.DisplayInfo.GetLogo(new global::Windows.Foundation.Size(64,64));
   using var stream=await icon.OpenReadAsync();
   using var input=stream.AsStreamForRead();
   var bmp=new BitmapImage();bmp.BeginInit();bmp.CacheOption=BitmapCacheOption.OnLoad;
   bmp.DecodePixelWidth=size*2;bmp.StreamSource=input;bmp.EndInit();bmp.Freeze();
   if(bmp.PixelWidth>0){host.Child=new Image{Source=bmp,Stretch=Stretch.Uniform};host.Background=B("#6AFFFFFF");}
  }catch{}
 }
 static Border AppMark(Notice item,int size){
  string[] hues={"#347BF7","#DC556F","#8659D9","#129787","#4170BC","#CF7322"};
  uint val=0;foreach(char ch in item.Key)val=unchecked(val*31+ch);
  var letter=System.Globalization.StringInfo.GetNextTextElement(item.Source);
  var label=Centered(letter,Math.Round(size*.48),white,true);
  var mark=new Border{Width=size,Height=size,VerticalAlignment=VerticalAlignment.Center,Background=B(hues[val%hues.Length]),CornerRadius=new(size*.27),
   Child=label,Padding=new(2),Margin=new(0,0,10,0)};
  if(item.App!=null)_=LoadLogo(mark,item.App,size);
  return mark;
 }
 static Grid Beside(UIElement icon,FrameworkElement label){
  var g=new Grid();g.ColumnDefinitions.Add(new(){Width=GridLength.Auto});g.ColumnDefinitions.Add(new());
  g.Children.Add(icon);Grid.SetColumn(label,1);g.Children.Add(label);
  label.VerticalAlignment=VerticalAlignment.Center;
  return g;
 }
 static List<Notice[]> GroupNotices(IEnumerable<Notice> list)=>list.Where(n=>n!=null)
  .OrderByDescending(m=>m.Created).GroupBy(m=>m.Key,StringComparer.OrdinalIgnoreCase).Select(g=>g.ToArray()).ToList();
 static Border StackPreview(Notice[] messages,Action expand){
  var first=messages[0];
  var group=new Grid{Margin=new(0,4,0,5),Cursor=Cursors.Hand};
  for(int depth=Math.Min(2,messages.Length-1);depth>0;depth--){
   group.Children.Add(new Border{CornerRadius=new(17),Margin=new(depth*8,depth*11,depth*8,9-depth*4),Background=B(depth==2?"#56FFFFFF":"#A9FFFFFF"),
    BorderThickness=new(1),BorderBrush=B("#B7FFFFFF")});
  }
  var badge=Centered(messages.Length.ToString(),11.5,blue,true);
  var counter=new Border{CornerRadius=new(10),Padding=new(6,1,6,1),Background=B("#D6E6F1FF"),Child=badge};
  var time=T(first.Created.LocalDateTime.ToString(first.Created.LocalDateTime.Date==DateTime.Today?"HH:mm":"M/d HH:mm"),11,second);
  var right=new StackPanel{Orientation=Orientation.Horizontal};
  time.Margin=new(2,0,7,0);right.Children.Add(time);right.Children.Add(counter);
  var more=Centered("\uE70D",10,second);more.FontFamily=new FontFamily("Segoe Fluent Icons");more.Margin=new(5,0,0,0);right.Children.Add(more);
  var txt=Stack(Row(T(first.Source,12,second,true),right),T(first.Lines[0],13,ink,true));
  if(first.Lines.Length>1)txt.Children.Add(T(first.Lines[1],12,second));
  var top=Btn(Beside(AppMark(first,35),txt),expand,B("#85F6F9FF"),11);
  top.Margin=new(0,0,0,9);top.ToolTip=$"展开 {first.Source} 的 {messages.Length} 条通知";
  System.Windows.Automation.AutomationProperties.SetName(top,top.ToolTip.ToString());
  group.Children.Add(top);
  return new Border{Child=group};
 }
 static void DisplayNotices(StackPanel body,Notice[] all,Func<Notice,Border,Task> dismiss,Action<Notice> activate=null){
  var state=(NoticeState)body.Tag;
  state.Shown=all.Select(n=>(n.Id,n.Created)).ToArray();
  var groups=GroupNotices(all);
  state.Title.Text=all.Length==0?"通知":$"通知  {all.Length}";
  state.Clear.IsEnabled=!state.Busy&&all.Length>0;state.Clear.Opacity=state.Clear.IsEnabled?1:.52;
  body.Children.Clear();
  if(all.Length==0){body.Children.Add(EmptyNotifications("暂无新通知"));return;}
  void RenderGroup(StackPanel host,Notice[] messages){
   host.Children.Clear();
   var first=messages[0];
   if(messages.Length>1){
    void Toggle(){
     if(!state.Open.Remove(first.Key))state.Open.Add(first.Key);
     RenderGroup(host,messages);
    }
    if(!state.Open.Contains(first.Key)){
     host.Children.Add(StackPreview(messages,Toggle));return;
    }
    var collapse=Btn(Centered("收起  ⌃",11.5,blue,true),Toggle,B("#A9FFFFFF"),5);
    collapse.Margin=new(0);collapse.Width=58;
    var head=Beside(AppMark(first,25),Row(T($"{first.Source}   {messages.Length}",13,ink,true),collapse));
    head.Margin=new(4,7,2,4);host.Children.Add(head);
   }
   foreach(var item in messages){
    var mark=messages.Length==1?AppMark(item,34):null;
    var box=NoticeCard(item.Source,item.Created.LocalDateTime,item.Lines,c=>dismiss(item,c),out _,
     activate==null?null:()=>{if(!state.Busy)activate(item);},mark);
    host.Children.Add(box);
   }
  }
  foreach(var group in groups.Take(state.More?int.MaxValue:3)){
   var slot=Stack();RenderGroup(slot,group);body.Children.Add(slot);
  }
  if(groups.Count>3){
   var text=Centered(state.More?"收起其他应用":$"再显示 {groups.Count-3} 个应用",12,blue,true);
   body.Children.Add(Btn(text,()=>{state.More=!state.More;DisplayNotices(body,all,dismiss,activate);},Brushes.Transparent,7));
  }
 }
 static async Task ClearFromButton(NoticeState state,Func<Task> clear){
  if(state.Busy||!state.Clear.IsEnabled)return;
  state.Busy=true;state.Clear.IsEnabled=false;
  try{await clear();}finally{state.Busy=false;}
 }
 // Keep the identities from the list the user actually saw, including collapsed groups.
 // The Shell bulk clear call can fail even when per-item removal is available.
 static async Task<int> RemoveBatch(UserNotificationListener listener,(uint Id,DateTimeOffset Created)[] batch){
  var pending=batch.ToHashSet();
  if(pending.Count==0)return 0;
  var live=await listener.GetNotificationsAsync(NotificationKinds.Toast);
  pending.IntersectWith(live.Select(n=>(n.Id,n.CreationTime)));
  if(pending.Count==0)return 0;
  int count=0;
  foreach(var target in pending){
   try{
    var current=listener.GetNotification(target.Id);
    if(current!=null&&current.CreationTime==target.Created)listener.RemoveNotification(target.Id);
   }catch(Exception){ /* Already gone or protected. Reconcile against Shell below. */ }
   if(++count%8==0)await Task.Delay(1);
  }
  foreach(int wait in new[]{130,300}){
   await Task.Delay(wait);
   var after=await listener.GetNotificationsAsync(NotificationKinds.Toast);
   pending.IntersectWith(after.Select(n=>(n.Id,n.CreationTime)));
   if(pending.Count==0)break;
  }
  return pending.Count;
 }
 async Task ClearCenter(Window w,StackPanel items){
  if(test||panel!=w||!w.IsVisible||items!=noticeBody)return;
  var state=(NoticeState)items.Tag;
  try{
   var listener=UserNotificationListener.Current;
   if(listener.GetAccessStatus()!=UserNotificationListenerAccessStatus.Allowed){Note("没有清除通知的权限");return;}
   ++noticeGeneration;
   int left=await RemoveBatch(listener,state.Shown);
   if(left==0){state.Open.Clear();state.More=false;}
   else if(panel==w)Note($"还有 {left} 条通知未移除，可在 Windows 通知中心查看");
  }catch(UnauthorizedAccessException){Note("Windows 未授权移除通知");}
  catch{if(panel==w)Note("暂时无法核对通知，正在刷新列表");}
  finally{
   if(panel==w&&w.IsVisible){
    state.Busy=false;await ListNotices(w,items);
   }
  }
 }
 StackPanel NotificationSection(Window w){
  var state=new NoticeState{Title=T("通知",14,ink,true)};
  var body=Stack();body.Tag=state;noticeBody=body;
  var clear=state.Clear=Btn(Centered("清除全部",12,blue,true),()=>_=ClearFromButton(state,()=>ClearCenter(w,body)),B("#BFFFFFFF"),5);
  clear.Width=73;clear.Margin=new(0,0,6,0);clear.ToolTip="清除 Windows 通知中心内的所有通知";clear.IsEnabled=false;clear.Opacity=.52;
  var system=CenterIcon("\uE8A7","打开 Windows 通知中心",()=>{CloseSheet();AfterRelease(()=>Chord(78));},27);
  var actions=new StackPanel{Orientation=Orientation.Horizontal};actions.Children.Add(clear);actions.Children.Add(system);
  var head=Row(state.Title,actions);head.Margin=new(0,0,0,4);
  w.Closed+=(_,_)=>{if(noticeBody==body){noticeBody=null;noticeGeneration++;}body.Children.Clear();};
  return Stack(head,body);
 }
 async Task ListNotices(Window w,StackPanel items,bool request=false){
  if(center!=null&&(center.Editing||!center.Order.Contains("notices")))return;
  if(test||center?.Entering==true||panel!=w||items!=noticeBody||items.Tag is not NoticeState state||state.Busy)return;
  int generation=++noticeGeneration;
  try{
   var listener=UserNotificationListener.Current;
   var status=listener.GetAccessStatus();
   if(request&&status==UserNotificationListenerAccessStatus.Unspecified)status=await listener.RequestAccessAsync();
   if(panel!=w||generation!=noticeGeneration)return;
   if(status!=UserNotificationListenerAccessStatus.Allowed){
    items.Children.Clear();state.Clear.IsEnabled=false;
    if(!request&&status==UserNotificationListenerAccessStatus.Unspecified)
     items.Children.Add(Link("允许在这里显示通知",()=>_=ListNotices(w,items,true)));
    else items.Children.Add(EmptyNotifications("系统未授权预览，可用右上角按钮打开 Windows 通知"));
    return;
   }
   var list=await listener.GetNotificationsAsync(NotificationKinds.Toast);
   if(panel!=w||generation!=noticeGeneration)return;
   var entries=list.Select(ReadNotice).Where(x=>x!=null).ToArray();
   DisplayNotices(items,entries,(n,box)=>DismissNotice(w,items,box,n.Id,n.Created,generation),n=>_=OpenNotice(w,items,n,generation));
   (w.Tag as Action)?.Invoke();
  }catch{if(panel==w&&generation==noticeGeneration){
   items.Children.Clear();state.Clear.IsEnabled=false;items.Children.Add(EmptyNotifications("暂时无法读取通知，请稍后刷新"));
  }}
 }
}
