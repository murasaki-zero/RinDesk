using System;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Automation;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using D=System.Collections.Generic.Dictionary<string,object>;
namespace RinDesk {
partial class Hub {
 Window win;
 StackPanel body;
 bool busy;
 bool setup=>Kit.IsSetup;
 D opts;
 D[] data,patch;
 string[] keys;
 Dictionary<string,int> counts=new Dictionary<string,int>();
 T Find<T>(string n) where T:FrameworkElement=>(T)win.FindName(n);
 static Brush ColorOf(string hex)=>(Brush)new BrushConverter().ConvertFromString(hex);
 static TextBlock Text(string str,double size=13,string color="#172133",bool bold=false)=>new TextBlock{Text=str,FontSize=size,Foreground=ColorOf(color),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,TextWrapping=TextWrapping.Wrap};
 static Button Btn(string text,Action on){
  var b=new Button{Content=text,VerticalAlignment=VerticalAlignment.Center};
  b.Click+=(_,__)=>Try(on);return b;
 }
 static void Try(Action on){try{on();}catch(Exception e){MessageBox.Show(e.Message,"RinDesk",MessageBoxButton.OK,MessageBoxImage.Warning);}}
 void Title(string text){
  var t=Text(text,12,"#586984",true);t.Margin=new Thickness(5,10,0,7);body.Children.Add(t);
 }
 void Row(string name,string desc,FrameworkElement control=null){
  var line=new DockPanel();
  if(control!=null){
   control.VerticalAlignment=VerticalAlignment.Center;
   control.Margin=new Thickness(18,0,0,0);DockPanel.SetDock(control,Dock.Right);
   AutomationProperties.SetName(control,name);control.ToolTip=desc;
   line.Children.Add(control);
  }
  var block=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
  block.Children.Add(Text(name,13.5,"#192842",true));
  if(desc.Length>0){
   var t=Text(desc,12,"#62718A");t.Margin=new Thickness(0,3,0,0);block.Children.Add(t);
  }
  line.Children.Add(block);
  body.Children.Add(new Border{CornerRadius=new CornerRadius(12),Background=Brushes.White,BorderBrush=ColorOf("#E2E8F0"),BorderThickness=new Thickness(1),Padding=new Thickness(16,11,16,11),Margin=new Thickness(0,0,0,6),Child=line});
 }
 void Toggle(string name,string desc,string field,int file=-1,bool fallback=true){
  D source=file<0?opts:data[file];
  var box=new CheckBox{IsChecked=Kit.Get(source,field,fallback)};
  box.Click+=(_,__)=>{source[field]=box.IsChecked==true;if(file>=0)patch[file][field]=source[field];};
  Row(name,desc,box);
 }
 void Info(string text){Find<TextBlock>("Status").Text=text;}
 void Load(){
  opts=Kit.Options();
  data=new D[3];patch=new[]{new D(),new D(),new D()};
  for(int i=0;i<3;i++)data[i]=setup?Kit.Defaults(i):Kit.Read(Kit.Config[i]);
  keys=Kit.ReadKeys();
 }
 void RunWorker(Action work,Action done){
  if(busy)return;
  busy=true;win.IsEnabled=false;
  Thread t=new Thread(()=>{
   Exception error=null;
   try{work();}catch(Exception e){error=e;}
   win.Dispatcher.BeginInvoke(new Action(()=>{
    busy=false;win.IsEnabled=true;
    if(error!=null){Info("操作未完成，详情请看提示。");MessageBox.Show(win,error.Message,"RinDesk",MessageBoxButton.OK,MessageBoxImage.Warning);}
    else Try(done);
   }));
  });
  t.SetApartmentState(ApartmentState.STA);t.Start();
 }
 void Progress(string s){win.Dispatcher.BeginInvoke(new Action(()=>Info(s)));}
 void Save(){
  if(!setup&&(!Kit.Installed||Kit.IsSetup))return;
  string status="";
  Info(setup?"正在检查安装环境…":"正在应用更改…");
  RunWorker(()=>{
   if(setup)Kit.Install(opts,patch,keys,Progress);else Kit.Apply(opts,patch,keys,Progress);
   Progress("正在检查选中的组件…");
   for(int retry=0;retry<14;retry++){Thread.Sleep(350);status=Kit.Health();if(status.Length==0)break;}
  },()=>{
   if(setup){
    MessageBox.Show(win,"安装完成。桌面已有「RinDesk 控制台」和「RinDesk 一键启动」。\n\n按 Alt + Shift + M 调整桌面工具。第一次打开通知中心时，请按 Windows 提示允许读取通知。"+(status.Length==0?"":"\\n\\n"+status),"RinDesk");
    win.Close();
   }else{Load();ShowPage();Info(status.Length==0?"已保存。独立组件已按新设置启动。":status);}
  });
 }
 void Overview(){
  Title(setup?"选择组件  ·  安装到当前 Windows 用户":"随套件启动");
  Toggle("Muelle 程序坞与桌面工具","顶部岛、聚焦搜索、资源监控、控制中心和通知中心","dock");
  Toggle("内存压力历史","本机记录进程名、PID 和内存，最多约 14 天。需 Python 和桌面工具","pressure",-1,false);
  Toggle("台前调度","每块屏幕独立管理窗口组，左侧浮动显示","stage");
  Toggle("Mac 风格指针","启用 10 种指针。关闭时恢复原来的鼠标设置","cursor");
  Toggle("F 区与翻页键","自动匹配应用，未匹配的按键继续使用原功能","keys");
  Toggle("登录 Windows 后自动启动","通过当前用户的启动文件夹运行，不依赖 Codex","start");
  if(setup){
   var f=Kit.Discover();
   Toggle("迁移程序坞固定顺序","识别到 "+f.Count(v=>v.Length>0)+" / 15 个应用。可在「快捷键」查看未找到的应用","pins");
  }else{
   Title("更多选项");
   Row("程序坞与菜单栏","更改大小、放大、位置、搜索和外观",Btn("Muelle 设置",()=>Kit.Run(Kit.Settings)));
   Row("桌面工具","切换按键、堆栈、红绿灯、独立全屏和触发角",Btn("桌面设置",Kit.OpenDesktop));
   Row("台前调度","调整侧栏、窗口切换、显示器和语言",Btn("调度设置",()=>{
    if(!Kit.Running(Kit.Stage))throw new Exception("请先启动台前调度。");
    Kit.Run(Kit.Stage);
   }));
  }
 }
 void Desktop(){
  Title("程序坞和顶部菜单栏");
  Adjust("图标大小","iconSize",0,24,96,1,45);
  Adjust("放大后大小","magnifiedSize",0,48,160,1,124);
  AnimationSpeed();
  Toggle("顶部菜单栏","显示灵动岛、音乐、系统状态和时间","menuBar",0);
  Toggle("多屏菜单栏","所有显示器均显示顶部菜单栏","menuBarAllDisplays",0);
  Toggle("智能隐藏程序坞","窗口接近时收起，移至屏幕边缘时显示","smartHide",0);
  Toggle("AI 剩余额度","读取新电脑登录的服务，显示剩余比例和重置倒计时","aiUsage",0);
  Toggle("最小化动画","将窗口收进程序坞","genie",0);
  Title("桌面工具  ·  需要启用 Muelle");
  Toggle("桌面堆栈","按文件类型归类，右侧单击向左展开。原文件位置保持不变","DesktopStacks",1);
  Toggle("窗口红绿灯","在支持的窗口左上方显示关闭、最小化和全屏按钮","Lights",1);
  Toggle("每块屏幕独立切换","Ctrl + ← / → 切换有全屏窗口的屏幕","PerDisplay",1);
  Toggle("通知横幅","普通通知显示在右上角，带回复按钮的通知保留系统操作","TopBanners",1);
  Toggle("音量与亮度提示","音量显示在顶部岛下方，亮度显示在屏幕下方","Hud",1);
  Toggle("截图缩略图","截图后可直接拖到聊天窗口","SnapPreview",1);
  Toggle("晃动放大指针","快速摇动鼠标定位指针","Shake",1);
  Toggle("屏幕触发角","鼠标在四角停留 0.6 秒触发相应操作","Corners",1,false);
  Title("台前调度");
  Adjust("侧栏宽度","width",2,120,360,1,200);
  Adjust("切换速度（倍）","flightSpeed",2,.5,3,.1,1);
  Toggle("显示当前窗口组实时列表","如出现显卡闪屏，建议关闭","stageList",2,false);
 }
 void Keyboard(){
  Title("键位模式");
  Toggle("Mac 键位","Alt + 反引号随时切换。左 Alt 作 Command，右 Alt 作 Option，Win 保留开始菜单","MacKeys",1,false);
  Toggle("Mac 模式自然滚动","Windows 模式会恢复其原来的滚动方向","MacNatural",1);
  Toggle("Ctrl + ↑ 打开任务视图","需要启用 F 区与翻页键","taskView",-1);
  Title("应用快捷键  ·  选择本机的应用程序");
  for(int i=0;i<5;i++){
   int k=i;var name=Kit.KeyNames[i];
   string item=keys[k];
   var buttons=new StackPanel{Orientation=Orientation.Horizontal};
   buttons.Children.Add(Btn("选择",()=>{
    var pick=new Microsoft.Win32.OpenFileDialog{Title="选择 "+name+" 对应的应用",Filter="Windows 应用程序|*.exe",CheckFileExists=true};
    if(pick.ShowDialog(win)==true){keys[k]=pick.FileName;RedrawKeys();}
   }));
   var clear=Btn("清空",()=>{keys[k]="";RedrawKeys();});clear.Margin=new Thickness(5,0,0,0);buttons.Children.Add(clear);
   string label=item==""?"未绑定，保留原键位":item.StartsWith("shell:")?"Codex · Microsoft Store":item+(File.Exists(item)?"":"  （路径失效）");
   Row(name+"   ·   "+new[]{"飞书","FTLauncher","MuMu","Codex","Antigravity"}[i],label,buttons);
  }
  if(setup){
   var missing=Kit.Discover().Select((s,i)=>s.Length==0?Kit.PinNames[i]:"").Where(s=>s.Length>0);
   Row("程序坞暂未找到",missing.Any()?string.Join("、",missing):"已找到全部应用");
  }else{
   var report=Path.Combine(Kit.Data,"keys-status.txt");
   if(File.Exists(report))Row("最近一次快捷键注册",string.Join("    ",File.ReadAllLines(report)));
  }
 }
 void RedrawKeys(){
  var sc=Find<ScrollViewer>("Scroll");double y=sc.VerticalOffset;body.Children.Clear();Keyboard();sc.ScrollToVerticalOffset(y);
 }
 void Help(){
  Title("跨电脑同步");
  var controls=new StackPanel{Orientation=Orientation.Horizontal};
  controls.Children.Add(Btn("导出偏好",Export));var read=Btn("载入偏好",Import);read.Margin=new Thickness(7,0,0,0);controls.Children.Add(read);
  Row("风格偏好文件","迁移主要开关、图标大小和动画速度。应用路径、账号和历史记录留在本机",controls);
  if(!setup){
   Title("运行与恢复");
   Row("暂停套件","正常退出程序坞、台前调度及快捷键。指针和自启按上次保存的设置保留",Btn("停止运行",()=>RunWorker(Kit.Stop,()=>Info("已停止，可点击「启动套件」恢复。"))));
   Row("检查新电脑的快捷键","重新匹配五个应用，保存后生效",Btn("重新匹配",()=>{
    var a=Kit.Discover();keys=new[]{a[3],a[14],a[10],a[5],a[6],keys[5]};Find<RadioButton>("KeyTab").IsChecked=true;
   }));
   Row("安装目录","查看说明、许可文件和版本信息",Btn("打开文件夹",()=>Process.Start("explorer.exe","\""+Kit.Here+"\"")));
   var del=Btn("卸载套件",Uninstall);del.Foreground=ColorOf("#CA3444");del.Background=ColorOf("#FDE9EC");
   Row("卸载并恢复","关闭组件，恢复安装前的鼠标和配置，移除套件创建的快捷方式",del);
  }
  Title("操作速查");
  Row("Ctrl + Alt + ←     通知中心","显示上海天气、四地时钟、日历和本机通知。清除操作会同步移除 Windows 通知");
  Row("Alt + Shift + 4 / 5     截图","4 自选区域，5 悬停选择窗口。完成后可拖走缩略图");
  Row("Ctrl + Alt + Enter     全屏","冲突时使用 Ctrl + Alt + Shift + F。Ctrl + ← / → 切换当前显示器的全屏空间");
  Row("Alt + Shift + M     桌面设置","Alt + Shift + V 临时查看本机剪贴板历史。Alt + Shift + D 查看桌面堆栈");
  Row("Ctrl + F     聚焦搜索","沿用这套桌面的搜索键位，可在 Muelle 设置中调整，避免占用应用内查找");
  Title("安装与隐私");
  Row("Windows 11 x64","桌面工具已自带 .NET 运行环境。部分设置窗口需要 Microsoft Edge WebView2。",Btn("WebView2 官网",()=>Process.Start("https://developer.microsoft.com/microsoft-edge/webview2/")));
  Row("按需联网","天气使用上海公开预报。额度功能使用目标机登录的服务。内存深度分析首次使用时可下载微软 RAMMap。安装包不含个人历史、账号或登录凭据。");
  Row("已有独立版时","先正常退出旧版并关闭它的自启。安装时备份原配置。卸载时恢复安装前的版本。");
 }
 void ShowPage(){
  body.Children.Clear();Find<ScrollViewer>("Scroll").ScrollToHome();
  if(Find<RadioButton>("MainTab").IsChecked==true)Overview();
  else if(Find<RadioButton>("DeskTab").IsChecked==true)Desktop();
  else if(Find<RadioButton>("KeyTab").IsChecked==true)Keyboard();
  else Help();
 }
 static void Uninstall(){
  if(!Kit.Installed)throw new Exception("未找到套件。");
  if(MessageBox.Show("确认卸载 RinDesk 并恢复安装前的设置？安装后调整的套件设置将被移除。","恢复桌面",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
  string path=Path.Combine(Path.GetTempPath(),"RinDesk-Remove-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(path);
  string exe=Path.Combine(path,"Remove.exe");
  File.Copy(Kit.Hub,exe);
  Kit.Run(exe,"--finish "+Process.GetCurrentProcess().Id);
  Application.Current.Shutdown();
 }
 void Init(){
  using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("ui"))win=(Window)XamlReader.Load(s);
  win.MaxHeight=Math.Max(510,SystemParameters.WorkArea.Height-18);win.MaxWidth=Math.Max(716,SystemParameters.WorkArea.Width-18);
  Load();body=Find<StackPanel>("Body");
  Find<TextBlock>("TitleBar").Text=setup?"RinDesk  桌面套件":"RinDesk  控制台";
  Find<TextBlock>("Hint").Text=setup?"一次安装，按这台电脑的应用与屏幕自动适配":"集中调整程序坞、台前调度和桌面工具";
  var play=Find<Button>("Play");play.Visibility=setup?Visibility.Collapsed:Visibility.Visible;
  play.Content="启动套件";play.Click+=(_,__)=>RunWorker(Kit.Start,()=>Info("已启动选中的组件。"));
  var apply=Find<Button>("Apply");apply.Content=setup?"一键安装并启动":"保存并应用";
  apply.Click+=(_,__)=>Try(()=>{keys[5]=Kit.Get(opts,"taskView",true)?"on":"";Save();});
  Info(setup?"仅安装到当前用户。将备份现有配置，可随时卸载恢复。":"保存后会重启桌面组件。其他应用保持运行。");
  foreach(string tag in new[]{"MainTab","DeskTab","KeyTab","HelpTab"})Find<RadioButton>(tag).Checked+=(_,__)=>Try(ShowPage);
  win.Closing+=(_,e)=>{if(busy)e.Cancel=true;};
  ShowPage();
 }
 void Preview(string path){
  Init();win.Width=844;win.Height=754;win.ShowActivated=false;win.Left=-25000;win.Top=-20000;win.WindowStartupLocation=WindowStartupLocation.Manual;
  win.Show();
  foreach(string tab in new[]{"MainTab","DeskTab","KeyTab","HelpTab"}){
   Find<RadioButton>(tab).IsChecked=true;win.UpdateLayout();
   var v=(FrameworkElement)win.Content;
   var img=new RenderTargetBitmap((int)v.ActualWidth,(int)v.ActualHeight,96,96,PixelFormats.Pbgra32);img.Render(v);
   var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(img));using(var f=File.Create(Path.Combine(path,tab+".png")))png.Save(f);
  }
  win.Close();
 }
 [STAThread] public static int Main(string[] args){
  string mode=args.ElementAtOrDefault(0)??"";
  try{
   if(mode=="--lab"&&Kit.IsSetup){Console.SetOut(new StreamWriter(Console.OpenStandardOutput(),new UTF8Encoding(false)){AutoFlush=true});Console.SetError(Console.Out);return LabCheck.Run(args.Length==2&&args[1]=="preview");}
   if(mode=="--finish"&&args.Length==2&&!Kit.IsSetup){
    try{using(var p=Process.GetProcessById(int.Parse(args[1])))if(!p.WaitForExit(10000))throw new IOException("控制台仍在运行。");}catch(ArgumentException){}
    Kit.Remove();MessageBox.Show("已卸载并恢复安装前的配置。","RinDesk");return 0;
   }
   if(!Kit.IsSetup&&mode=="--start"){Kit.Start();return 0;}
   var wpf=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
   if(!Kit.IsSetup&&mode=="--uninstall"){Uninstall();return 0;}
   if(Kit.IsSetup&&Kit.Installed){Kit.Run(Kit.Hub);return 0;}
   if(!Kit.IsSetup&&!Kit.Installed)throw new IOException("请从安装包启动。");
   using(var lockHandle=new Mutex(true,@"Local\RinDeskKit.Manage.1",out bool owns)){
    if(!owns){MessageBox.Show("已打开控制台，请切回原窗口。","RinDesk");return 0;}
    var gui=new Hub();gui.Init();gui.win.ShowDialog();wpf.Shutdown();
   }
   return 0;
  }catch(Exception e){
   if(mode=="--lab")Console.Error.WriteLine(e.ToString());else MessageBox.Show(e.Message,"RinDesk",MessageBoxButton.OK,MessageBoxImage.Warning);
   return 1;
  }
 }
 internal static void CheckView(string path){var app=new Application();new Hub().Preview(path);}
}
}
