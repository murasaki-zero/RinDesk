using Windows.ApplicationModel.DataTransfer;
using WinClip=Windows.ApplicationModel.DataTransfer.Clipboard;
using Windows.UI.Notifications.Management;
partial class Tools {
 // Do not register a clipboard listener. Windows owns storage, removal and sync policy.
 async void History(){
  var(w,p)=Sheet("剪贴板历史",435,true);p.Children.Add(H("选择一项以重新复制 · 历史记录由 Windows 管理"));
  try{
   if(WinClip.IsHistoryEnabled()){
    var r=await WinClip.GetHistoryItemsAsync();
    if(panel!=w)return;
    if(r.Status==ClipboardHistoryItemsResultStatus.Success){
     foreach(var item in r.Items.Take(25)){
      var c=item.Content;string title="";try{
       if(c.Contains(StandardDataFormats.Text))title=(await c.GetTextAsync()).Trim().ReplaceLineEndings(" ");
       else if(c.Contains(StandardDataFormats.Bitmap))title="图片";
       else if(c.Contains(StandardDataFormats.StorageItems))title="文件";else continue;
      }catch{continue;}
      if(panel!=w)return;
      if(title.Length>170)title=title[..170]+"…";
      var t=T(title);t.TextWrapping=TextWrapping.Wrap;t.MaxHeight=50;
      p.Children.Add(Btn(Stack(T(item.Timestamp.LocalDateTime.ToString("MM/dd  HH:mm"),11,muted),t),()=>{
        try{if(WinClip.SetHistoryItemAsContent(item)==SetHistoryItemAsContentStatus.Success){CloseSheet();Note("已复制");return;}}catch{}
        Note("该条目已不可用");
      }));
     }
     if(p.Children.Count==1)p.Children.Add(Card(T("暂无历史记录")));
     return;
    }
   }
  }catch{}
  if(panel==w){
   p.Children.Add(Card(T("系统历史未开启或无法读取，未创建额外记录。",12,muted)));
   p.Children.Add(Link("打开 Windows 剪贴板历史",()=>{CloseSheet();AfterRelease(()=>Chord(86));}));
  }
 }
 static TextBlock EmptyNotifications(string msg){
  var t=T(msg,12.5,muted);t.Margin=new(0,4,0,4);return t;
 }
 int noticeGeneration;
 static Border NoticeCard(string source,DateTime when,string[] texts,Func<Border,Task> dismiss,out Button remove,Action open=null,FrameworkElement icon=null){
  var name=T(source,11.5,second,true);
  var time=T(when.ToString(when.Date==DateTime.Today?"HH:mm":"M/d HH:mm"),11,muted);
  var msg=T(texts[0],13,ink,true);msg.Margin=new(0,1,0,1);
  var box=Card(null,10,B("#89FFFFFF"),16);box.Margin=new(0,4,0,3);
  var x=CenterIcon("\uE711","移除这条通知",async()=>{
   if(!box.IsEnabled)return;
   box.IsEnabled=false;
   try{await dismiss(box);}finally{box.IsEnabled=true;}
  },23);
  remove=x;
  x.Margin=new(5,-2,0,-2);
  x.Opacity=0;x.IsHitTestVisible=false;
  var meta=Row(time,open==null?x:new Border{Width=28,Height=19},0);
  var row=Stack(Row(name,meta),msg);if(texts.Length>1)row.Children.Add(T(texts[1],12,second));
  FrameworkElement content=icon==null?row:Beside(icon,row);
  if(open==null)box.Child=content;
  else{
   var launch=Btn(content,()=>{if(box.IsEnabled)open();},Brushes.Transparent,10);
   launch.Margin=new(0);launch.ToolTip="打开 "+source;
   System.Windows.Automation.AutomationProperties.SetName(launch,"打开 "+source);
   x.HorizontalAlignment=HorizontalAlignment.Right;x.VerticalAlignment=VerticalAlignment.Top;x.Margin=new(0,8,10,0);
   box.Padding=new(0);
   var hit=new Grid();hit.Children.Add(launch);hit.Children.Add(x);box.Child=hit;
  }
  void Reveal(){
   bool show=box.IsMouseOver||box.IsKeyboardFocusWithin||SystemParameters.HighContrast;
   x.IsHitTestVisible=show;x.Opacity=show?1:0;
  }
  box.MouseEnter+=(_,_)=>Reveal();box.MouseLeave+=(_,_)=>Reveal();
  box.IsKeyboardFocusWithinChanged+=(_,_)=>Reveal();Reveal();
  return box;
 }
 static async Task SlideNotice(Border card){
  if(!SystemParameters.ClientAreaAnimation)return;
  var move=new TranslateTransform();card.RenderTransform=move;
  var duration=TimeSpan.FromMilliseconds(140);
  move.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(0,Math.Max(60,card.ActualWidth*.38),duration){EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseIn}});
  card.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(1,0,duration));
  await Task.Delay(duration);
 }
 async Task DismissNotice(Window w,StackPanel items,Border box,uint id,DateTimeOffset created,int generation){
  if(test||panel!=w||!w.IsVisible||generation!=noticeGeneration)return;
  try{
   var listener=UserNotificationListener.Current;
   if(listener.GetAccessStatus()!=UserNotificationListenerAccessStatus.Allowed){Note("没有移除通知的权限");return;}
   // A refresh or a replaced toast must never turn a click on an old row
   // into a dismissal of a new notification.
   if(items.Tag is NoticeState {Busy:true})return;
   int left=await RemoveBatch(listener,new[]{(id,created)});
   if(panel!=w||!w.IsVisible||generation!=noticeGeneration)return;
   if(left==0)await SlideNotice(box);
   else Note("Windows 仍保留了这条通知");
   if(panel==w&&generation==noticeGeneration)await ListNotices(w,items);
  }catch{
   if(panel==w){Note("暂时无法移除这条通知");await ListNotices(w,items);}
  }
 }
}
