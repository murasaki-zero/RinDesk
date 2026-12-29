partial class Tools {
 async Task CheckNotificationGroups(List<string> result){
  void Verify(bool ok,string msg){if(!ok)throw new InvalidOperationException(msg);result.Add(msg+" OK");}
  DateTimeOffset now=DateTimeOffset.Now;
  var list=new List<Notice>();
  for(int i=0;i<11;i++)list.Add(new Notice((uint)i,now.AddMinutes(-i-2),"mail","邮件",new[]{"周末出行计划","附件已更新，出发时间改为上午十点。"}));
  list.Add(new(21,now.AddSeconds(-31),"calendar","日历",new[]{"日程提醒","下午 3 点 · 设计讨论"}));
  list.Add(new(22,now.AddMinutes(-20),"notes","备忘录",new[]{"购物清单","还有 3 项待办"}));
  list.Add(new(23,now.AddMinutes(-21),"other","邮件",new[]{"收件箱更新"}));
  list.Reverse();
  var all=GroupNotices(list);
  Verify(all.Count==4&&all[0][0].Id==21&&all[1].Length==11&&all[1][0].Id==0,"group by app id, latest first, more than eight");
  var w=Float(404);
  var section=NotificationSection(w);
  var body=noticeBody;var state=(NoticeState)body.Tag;
  var opened=new List<uint>();
  void Draw()=>DisplayNotices(body,list.ToArray(),(n,box)=>{list.Remove(n);Draw();return Task.CompletedTask;},n=>opened.Add(n.Id));
  void ClickCard(int group,int card,int action=0){
   var hit=(Grid)((Border)((StackPanel)body.Children[group]).Children[card]).Child;
   ((Button)hit.Children[action]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  }
  var face=new Border{Padding=new(10),Child=Tile(section,new(13,10,13,11))};
  w.Content=face;
  Draw();
  Verify(await DemoLenses(w)==1,"stack lens");
  Render("notice-groups",w);
  ClickCard(0,0);
  Verify(opened.SequenceEqual(new uint[]{21})&&list.Count==14,"single opens without dismiss");
  var slot=(StackPanel)body.Children[1];
  var preview=(Grid)((Border)slot.Children[0]).Child;
  var head=(Button)preview.Children[preview.Children.Count-1];
  head.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Verify(slot.Children.Count==12&&state.Open.Contains("mail"),"expand latest stack");
  Verify(opened.Count==1,"expand does not launch");
  ClickCard(1,1);
  Verify(opened.SequenceEqual(new uint[]{21,0}),"expanded card opens own app");
  Draw();
  slot=(StackPanel)body.Children[1];
  Verify(slot.Children.Count==12,"preserve expansion after refresh");
  var toggle=(Button)((Grid)((Grid)slot.Children[0]).Children[1]).Children[1];
  toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Verify(slot.Children.Count==1&&!state.Open.Any(),"collapse stack");
  ClickCard(2,0,1);
  Verify(list.Count==13&&!list.Any(n=>n.Id==22)&&opened.Count==2,"remove never launches");
  Verify(!ValidNoticeId("https://example.org")&&!ValidNoticeId(@"C:\example.exe")&&!ValidNoticeId("shell:AppsFolder"),"no command or URL dispatch");
  var probeId="OpenAI.Codex_2p2nqsd0c76g0!App";
  var probe=FindNoticeWindow(probeId,"",null);
  result.Add($"local ChatGPT routing probe (read only) window={probe.H!=0}, registered={RegisteredNoticeApp(probeId,false).found}");
  int times=0;
  Func<Task> act=async()=>{times++;await Task.Delay(50);list.Clear();Draw();};
  await Task.WhenAll(ClearFromButton(state,act),ClearFromButton(state,act));
  Verify(list.Count==0&&times==1&&!state.Clear.IsEnabled&&body.Children.Count==1,"one clear includes hidden stacks, ignores repeated clicks");
  w.Close();noticeBody=null;
  var toast=Float(396);
  var sample=new ToastFace(new Notice(32,now,"mail","邮件",new[]{"周末出行计划","附件已更新，出发时间改为上午十点。"}),new(0,0,364,109),new(337,23),new(297,23));
  toast.Content=new Border{Background=Wash(65,(0,"#8CA7C1"),(1,"#E2E1F8")),Padding=new(11),Child=BannerArt(sample,1)};
  Render("banner-preview",toast);toast.Close();
 }
}
