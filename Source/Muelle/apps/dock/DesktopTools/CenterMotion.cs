partial class Tools {
 sealed class CenterSurface {
  public Window Win;
  public FrameworkElement Root;
  public ScrollViewer Scroll;
  public Border Sky;
  public StackPanel Body=new();
  public TextBlock EditText=Centered("编辑",13,blue,true);
  public List<string> Order;
  public Dictionary<string,int> Sizes=new();
  public Dictionary<string,Grid> Slots=new();
  public ScrollViewer NoticeScroller;
  public Dictionary<string,FrameworkElement> Cards=new();
  public Dictionary<string,Action> Updates=new();
  public bool Editing;
  public Action CancelDrag;
  public StackPanel Notices;
  public TranslateTransform Slide=new();
  public Action<DateTime> Tick;
  public Action Midnight,ReleaseGlass;
  public DispatcherTimer Clock;
  public int Session;
  public bool Entering,Leaving;
  public DateTime Updated;
 }
 CenterSurface center;
 static bool MotionEnabled=>SystemParameters.ClientAreaAnimation&&!SystemParameters.HighContrast;
 void PrimeCenter(){
  if(center!=null||panel!=null||selection!=null||Dispatcher.HasShutdownStarted)return;
  try{PrepareCenter(Display);noticeBody=null;}catch{center=null;}
 }
 CenterSurface PrepareCenter(Forms.Screen screen){
  var w=Float(404);w.Title="Muelle 通知中心";
  if(centerProbe)w.ShowActivated=false;
  var c=new CenterSurface{Win=w,Sky=new Border(),Updated=DateTime.UtcNow};
  c.Sky.Tag=weather;
  LoadLayout(c);
  var section=NotificationSection(w);c.Notices=noticeBody;
  c.NoticeScroller=new ScrollViewer{Content=section,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
  c.NoticeScroller.PreviewMouseWheel+=(_,e)=>{
   var v=c.NoticeScroller;
   if((e.Delta>0&&v.VerticalOffset<=0)||(e.Delta<0&&v.VerticalOffset>=v.ScrollableHeight)){
    c.Scroll.ScrollToVerticalOffset(c.Scroll.VerticalOffset-e.Delta*.55);e.Handled=true;
   }
  };
  c.Cards["notices"]=Tile(c.NoticeScroller,new(11,10,11,12));
  foreach(var id in Catalog.Keys)RefreshCard(c,id);
  InstallCards(c);
  c.Tick(DateTime.UtcNow);
  EmptyCenter(c);
  var edit=Btn(c.EditText,()=>ToggleCards(c),B("#B3FFFFFF"),0);
  edit.Width=54;edit.Height=29;edit.ToolTip="编辑组件";
  OpenCenter(w,screen,c.Body,()=>RefreshCenter(c,true),out c.Scroll,edit:edit);
  c.Root=(FrameworkElement)w.Content;
  c.Root.RenderTransform=c.Slide;
  c.Clock=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromSeconds(1)};
  c.Clock.Tick+=(_,_)=>{
   if(panel!=w){c.Clock.Stop();return;}
   c.Tick(DateTime.UtcNow);c.Midnight();
   TickCards(c);
   if(!c.Editing&&c.Order.Contains("weather")&&DateTime.UtcNow-c.Updated>TimeSpan.FromMinutes(15))_=UpdateSky(c,false);
  };
  w.Deactivated+=(_,_)=>{if(panel==w)HideCenter(true);};
  w.Closed+=(_,_)=>{
   c.CancelDrag?.Invoke();
   c.Session++;c.Clock.Stop();c.ReleaseGlass?.Invoke();c.ReleaseGlass=null;
   if(panel==w){panel=null;current=null;}
   if(center==c)center=null;
   w.Content=null;
  };
  if(!test||centerProbe){
   c.Root.Measure(new Size(w.Width,screen.Bounds.Height));
   c.Root.Arrange(new Rect(new Point(),c.Root.DesiredSize));
   c.Root.UpdateLayout();
  }
  return center=c;
 }
 static void EmptyCenter(CenterSurface c){
  var state=(NoticeState)c.Notices.Tag;
  state.Open.Clear();state.More=state.Busy=false;state.Shown=Array.Empty<(uint,DateTimeOffset)>();
  state.Title.Text="通知";state.Clear.IsEnabled=false;state.Clear.Opacity=.52;
  c.Notices.Children.Clear();
  c.Notices.Children.Add(EmptyNotifications(test?"暂无新通知":"正在读取通知…"));
 }
 bool Active(CenterSurface c,int session)=>center==c&&panel==c.Win&&session==c.Session&&!c.Leaving;
 async Task UpdateSky(CenterSurface c,bool force){
  if(panel!=c.Win||test)return;
  c.Updated=DateTime.UtcNow;
  if(!force&&weather!=null&&DateTime.UtcNow-weather.Stamp<TimeSpan.FromMinutes(15)&&ReferenceEquals(c.Sky.Tag,weather))return;
  int session=c.Session;
  try{
   var data=await Forecast(force);
   if(!Active(c,session))return;
   c.Sky.Child=SkyCard(data,false,SizeOf(c,"weather"));c.Sky.Tag=data;
  }catch{
   if(!Active(c,session))return;
   c.Sky.Child=SkyCard(weather,true,SizeOf(c,"weather"));c.Sky.Tag=null;
  }
  (c.Win.Tag as Action)?.Invoke();
 }
 void RefreshCenter(CenterSurface c,bool force){
  if(test||panel!=c.Win||c.Entering)return;
  if(c.Editing)return;
  if(c.Order.Contains("weather"))_=UpdateSky(c,force);
  if(c.Order.Contains("notices"))_=ListNotices(c.Win,c.Notices);
 }
 static async Task<BitmapSource> ReadCenterGlass(Drawing.Rectangle bounds){
  try{return await Task.Run(()=>Grab(bounds)).ConfigureAwait(false);}catch{return null;}
 }
 static async Task<Backdrop> PrepareGlass(BitmapSource image,double scale){
  if(image==null)return null;
  try{return await Task.Run(()=>new Backdrop(image,scale)).ConfigureAwait(false);}catch{return null;}
 }
 async Task FinishCenter(CenterSurface c,int session,Task<Backdrop> capture){
  if(!Active(c,session))return;
  c.Entering=false;
  c.Slide.BeginAnimation(TranslateTransform.XProperty,null);c.Slide.X=0;
  c.Root.BeginAnimation(UIElement.OpacityProperty,null);c.Root.Opacity=1;
  c.Root.CacheMode=null;c.Root.IsHitTestVisible=true;
  c.Clock.Start();TickCards(c);RefreshCenter(c,false);
  var glass=await capture;
  if(Active(c,session)&&glass!=null)c.ReleaseGlass=FollowGlass(c.Win,c.Root,c.Scroll,glass);
 }
 void CalendarPanel(){
  if(current=="通知中心"){HideCenter(true);return;}
  CloseSheet();
  var screen=Display;var c=center??PrepareCenter(screen);
  if(c.Leaving)RestCenter(c);
  var w=panel=c.Win;current="通知中心";noticeBody=c.Notices;
  c.Midnight();c.Tick(DateTime.UtcNow);
  if(test&&!centerProbe)return;
  int session=++c.Session;
  // Reusing the same monitor should not cause four native window moves.
  var scale=VisualTreeHelper.GetDpi(w).DpiScaleY;
  double left=screen.Bounds.Right/scale-w.Width-10,topDip=screen.Bounds.Top/scale+37;
  if(w.Left!=left)w.Left=left;
  if(w.Top!=topDip)w.Top=topDip;
  c.Scroll.MaxHeight=Math.Min(853,Math.Max(265,screen.Bounds.Height/scale-184));
  int width=(int)Math.Ceiling(w.Width*scale),top=(int)Math.Round(w.Top*scale);
  var region=new Drawing.Rectangle((int)Math.Round(w.Left*scale),top,width,Math.Min(screen.Bounds.Bottom-top,(int)Math.Ceiling(941*scale)));
  c.Entering=true;
  c.Root.IsHitTestVisible=false;
  // Let WPF populate the cache on a frame whose alpha rounds to zero.
  // This avoids building the first five shadows mid-slide.
  c.Slide.X=308;c.Root.Opacity=.001;
  // Capture only while explicitly opening. The first transparent frame can be
  // laid out while the background is being read, before motion begins.
  var capture=SystemParameters.HighContrast?Task.FromResult<BitmapSource>(null):ReadCenterGlass(region);
  if(MotionEnabled)c.Root.CacheMode=new BitmapCache{SnapsToDevicePixels=false,RenderAtScale=scale};
  w.Show();
  if(!centerProbe){
   w.Activate();SetForegroundWindow(Handle(w));
   Later(750,()=>{if(Active(c,session)&&!w.IsActive&&GetForegroundWindow()!=Handle(w))HideCenter(false);});
  }
  _=EnterCenter(c,session,capture,scale);
 }
 async Task EnterCenter(CenterSurface c,int session,Task<BitmapSource> frame,double scale){
  var image=frame.IsCompleted||await Task.WhenAny(frame,Task.Delay(90))==frame?await frame:null;
  if(!Active(c,session))return;
  var capture=PrepareGlass(image,scale);
  await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.Loaded);
  if(!Active(c,session))return;
  if(!MotionEnabled){await FinishCenter(c,session,capture);return;}
  // Move the cached surface on the compositor. Do not move the HWND or
  // re-measure the five tiles on each frame.
  var move=new DoubleAnimationUsingKeyFrames();
  move.KeyFrames.Add(new LinearDoubleKeyFrame(308,TimeSpan.Zero));
  move.KeyFrames.Add(new SplineDoubleKeyFrame(-3,TimeSpan.FromMilliseconds(260),new KeySpline(.25,.51,.32,1)));
  move.KeyFrames.Add(new SplineDoubleKeyFrame(0,TimeSpan.FromMilliseconds(344),new KeySpline(.26,0,.4,1)));
  move.Completed+=(_,_)=>{if(Active(c,session)&&c.Entering)_=FinishCenter(c,session,capture);};
  c.Root.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(.14,1,TimeSpan.FromMilliseconds(103)){EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut}});
  c.Slide.BeginAnimation(TranslateTransform.XProperty,move);
  Later(540,()=>{if(Active(c,session)&&c.Entering)_=FinishCenter(c,session,capture);});
 }
 void HideCenter(bool animate){
  var c=center;if(c==null||panel!=c.Win)return;
  c.CancelDrag?.Invoke();
  panel=null;current=null;noticeGeneration++;noticeBody=null;
  int session=++c.Session;
  c.Entering=false;c.Leaving=true;c.Clock.Stop();c.Root.IsHitTestVisible=false;
  if(test&&!centerProbe){c.Win.Close();return;}
  if(!animate||!MotionEnabled||c.Root.Opacity<.02){RestCenter(c);return;}
  var duration=TimeSpan.FromMilliseconds(148);
  var slide=new DoubleAnimation(c.Slide.X,405,duration){EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseIn}};
  void End(){if(c.Session==session&&c.Leaving)RestCenter(c);}
  slide.Completed+=(_,_)=>End();
  c.Root.CacheMode??=new BitmapCache{RenderAtScale=VisualTreeHelper.GetDpi(c.Win).DpiScaleY};
  c.Root.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(c.Root.Opacity,0,duration));
  c.Slide.BeginAnimation(TranslateTransform.XProperty,slide);
  Later(275,End);
 }
 void RestCenter(CenterSurface c){
  c.Leaving=false;
  c.Win.Hide();
  c.Root.BeginAnimation(UIElement.OpacityProperty,null);c.Slide.BeginAnimation(TranslateTransform.XProperty,null);
  c.Root.Opacity=0;c.Root.CacheMode=null;c.Slide.X=0;
  c.ReleaseGlass?.Invoke();c.ReleaseGlass=null;
  if(c.Editing)ToggleCards(c);
  EmptyCenter(c);c.Scroll.ScrollToHome();
 }
}

