using System.Net.NetworkInformation;
using System.Text.RegularExpressions;
partial class Tools {
 [DllImport("pdh.dll")]static extern int PdhOpenQueryW(nint p,nint t,out nint h);
 [DllImport("pdh.dll")]static extern int PdhCloseQuery(nint h);
 [DllImport("pdh.dll",CharSet=CharSet.Unicode)]static extern int PdhAddEnglishCounterW(nint q,string name,nint t,out nint h);
 [DllImport("pdh.dll")]static extern int PdhCollectQueryData(nint h);
 [DllImport("pdh.dll")]static extern int PdhGetFormattedCounterArrayW(nint h,uint fmt,ref int len,out int count,nint p);
 [StructLayout(LayoutKind.Sequential)]struct ValueEntry{public nint name;public int status;public double value;}
 class Metrics:IDisposable {
  nint q; Dictionary<string,nint> counters=new();
  public Metrics(){
   if(PdhOpenQueryW(0,0,out q)!=0)throw new InvalidOperationException();
   void Add(string key,string path){if(PdhAddEnglishCounterW(q,path,0,out var c)==0)counters[key]=c;}
   Add("gpu",@"\GPU Engine(*)\Utilization Percentage");
   Add("cpu",@"\Process(*)\% Processor Time");Add("pid",@"\Process(*)\ID Process");
   Add("ram",@"\Process(*)\Working Set - Private");
   Add("r",@"\PhysicalDisk(*)\Disk Read Bytes/sec");Add("w",@"\PhysicalDisk(*)\Disk Write Bytes/sec");
   Add("idle",@"\PhysicalDisk(*)\% Idle Time");Add("q",@"\PhysicalDisk(*)\Current Disk Queue Length");
   Collect();
  }
  public void Dispose(){if(q!=0)PdhCloseQuery(q);q=0;}
  public void Collect(){if(PdhCollectQueryData(q)!=0)throw new InvalidOperationException();}
  public Dictionary<string,double> Data(string name){
   Dictionary<string,double> rows=new(StringComparer.OrdinalIgnoreCase);
   if(!counters.TryGetValue(name,out var h))return rows;
   int size=0;
   PdhGetFormattedCounterArrayW(h,0x8200,ref size,out _,0);
   if(size<=0||size>32000000)return rows;
   nint ptr=Marshal.AllocHGlobal(size);
   try{
    int stride=Marshal.SizeOf<ValueEntry>();
    if(PdhGetFormattedCounterArrayW(h,0x8200,ref size,out int count,ptr)!=0||count>size/stride)return rows;
    for(int i=0;i<count;i++){
     var a=Marshal.PtrToStructure<ValueEntry>(ptr+i*stride);if(a.status>1||a.name==0||!double.IsFinite(a.value))continue;
     string n=Marshal.PtrToStringUni(a.name);if(n is null or "_Total" or "Idle")continue;
     rows[n]=Math.Max(0,a.value);
    }
   }finally{Marshal.FreeHGlobal(ptr);}
   return rows;
  }
 }
 [DllImport("nvml.dll",EntryPoint="nvmlInit_v2"),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int NvInit();
 [DllImport("nvml.dll",EntryPoint="nvmlShutdown"),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int NvQuit();
 [DllImport("nvml.dll",EntryPoint="nvmlDeviceGetHandleByIndex_v2"),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int NvHandle(int i,out nint h);
 [DllImport("nvml.dll",EntryPoint="nvmlDeviceGetTemperature"),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int NvTemp(nint h,int kind,out int temp);
 static string GpuTemp(){
  try{if(NvInit()==0)try{if(NvHandle(0,out var d)==0&&NvTemp(d,0,out var t)==0)return t+" °C";}finally{NvQuit();}}catch{}
  return "无传感器";
 }
 static string CpuTemp(){
  foreach(string provider in new[]{"LibreHardwareMonitor","OpenHardwareMonitor"}){
   if(Process.GetProcessesByName(provider).Length==0)continue;
   try{
    dynamic locator=Activator.CreateInstance(Type.GetTypeFromProgID("WbemScripting.SWbemLocator"));
    dynamic server=locator.ConnectServer(".",@"root\"+provider);
    double max=0;
    foreach(dynamic row in server.ExecQuery("SELECT Name,Value,Identifier FROM Sensor WHERE SensorType='Temperature'")){
     if(((string)row.Identifier).Contains("cpu",StringComparison.OrdinalIgnoreCase)&&row.Value!=null)
      max=Math.Max(max,Convert.ToDouble(row.Value));
    }
    if(max>0&&max<130)return $"{max:0} °C";
   }catch{}
  }
  return "未接入传感器";
 }
 record Net(long Tick,long Down,long Up);
 static Net Network(){
  long rx=0,tx=0;
  foreach(var a in NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==OperationalStatus.Up&&
    n.NetworkInterfaceType is NetworkInterfaceType.Ethernet or NetworkInterfaceType.Wireless80211&&
    !Regex.IsMatch(n.Description,"VMware|Virtual|TAP-|Tunnel|Hyper-V|Loopback",RegexOptions.IgnoreCase))){
    try{var d=a.GetIPStatistics();rx+=d.BytesReceived;tx+=d.BytesSent;}catch{}
  }
  return new(Environment.TickCount64,rx,tx);
 }
 static string Speed(double b)=>b>=1048576?$"{b/1048576:0.0} MB/s":$"{Math.Max(0,b)/1024:0.#} KB/s";
 record Disk(string Id,string Read,string Write,string Active,string Queue);
 record Snap(string Down,string Up,List<Disk> Drives,string Cpu,string Gpu,List<(string name,double value)>[] Ranks);
 static string Friendly(string s)=>s.ToLowerInvariant() switch{
  "chrome"=>"Chrome","msedge"=>"Edge","explorer"=>"文件资源管理器","feishu"=>"飞书","bailongenhanced"=>"白龙桌宠",
  "dwm"=>"桌面窗口管理器","vmware-vmx"=>"VMware","mumuvmmheadless"=>"MuMu 虚拟机","svchost"=>"系统服务",_=>s};
 static Snap Read(Metrics data,Net prev,Net now){
  var ids=data.Data("pid");var names=new Dictionary<int,string>();
  foreach(var item in ids)names[(int)item.Value]=item.Key.Split('#')[0];
  List<(string,double)> Rank(string k,double unit)=>data.Data(k).GroupBy(a=>a.Key.Split('#')[0],StringComparer.OrdinalIgnoreCase)
    .Select(g=>(Friendly(g.Key),g.Sum(a=>a.Value)/unit)).Where(a=>a.Item2>0).OrderByDescending(a=>a.Item2).Take(5).ToList();
  var engines=new Dictionary<(string name,string engine),double>();
  foreach(var entry in data.Data("gpu")){
   if(entry.Value<=0)continue;
   var m=Regex.Match(entry.Key,@"^pid_(\d+)_(.*?_eng_\d+)_engtype_");if(!m.Success)continue;
   int id=int.Parse(m.Groups[1].Value);
   var key=(names.GetValueOrDefault(id,"PID "+id),m.Groups[2].Value);
   engines[key]=entry.Value+engines.GetValueOrDefault(key);
  }
  var gpu=engines.GroupBy(k=>k.Key.name).Select(g=>(Friendly(g.Key),Math.Min(100,g.Max(a=>a.Value)))).OrderByDescending(x=>x.Item2).Take(5).ToList();
  var r=data.Data("r");var wr=data.Data("w");var idle=data.Data("idle");var q=data.Data("q");
  var disks=new List<Disk>();foreach(var d in r.Keys.OrderBy(x=>x)){
   disks.Add(new(d,Speed(r[d]),wr.ContainsKey(d)?Speed(wr[d]):"—",idle.ContainsKey(d)?$"{Math.Clamp(100-idle[d],0,100):0}%":"—",q.ContainsKey(d)?q[d].ToString("0"):"—"));
  }
  var time=Math.Max(.1,(now.Tick-prev.Tick)/1000d);
  return new(Speed((now.Down-prev.Down)/time),Speed((now.Up-prev.Up)/time),disks,CpuTemp(),GpuTemp(),new[]{Rank("cpu",Environment.ProcessorCount),Rank("ram",1048576),gpu});
 }
 static StackPanel StatsView(Snap snap){
  var list=Stack();
  StackPanel Metric(string label,string value,Brush color)=>Stack(T(label,11.5,muted),T(value,16,color,true));
  list.Children.Add(Card(Group(2,Metric("↓  下载",snap.Down,blue),Metric("↑  上传",snap.Up,B("#087866")))));
  list.Children.Add(Card(Group(2,Metric("CPU 温度",snap.Cpu,ink),Metric("GPU 温度",snap.Gpu,ink)),10));
  list.Children.Add(H("磁盘实时状态"));
  var disks=Stack();
  foreach(var d in snap.Drives){
   var row=Row(T("磁盘 "+d.Id,13,ink,true),T($"活动 {d.Active}     队列 {d.Queue}",12,muted));
   var speed=Group(2,T("读  "+d.Read,12,blue),T("写  "+d.Write,12,B("#087866")));speed.Margin=new(0,3,0,8);
   disks.Children.Add(row);disks.Children.Add(speed);
  }
  if(snap.Drives.Count==0)disks.Children.Add(T("未获取磁盘性能计数器"));
  list.Children.Add(Card(disks,10));
  list.Children.Add(H("占用前五 · 同名进程合计"));
  string[] labels={"CPU","专用工作集","GPU 最忙引擎"};
  var percent=new[]{"#1677D4","#8057BE","#09806F"};
  for(int i=0;i<3;i++){
   var items=Stack(T(labels[i],13,B(percent[i]),true));int j=0;
   foreach(var (name,n) in snap.Ranks[i]){
    string val=i==1?(n>=1024?$"{n/1024:0.00} GB":$"{n:0} MB"):$"{n:0.0}%";
    var row=Row(T($"{++j}    {name}",12.5),T(val,12.5,ink,true));row.Margin=new(0,3,0,0);items.Children.Add(row);
   }
   if(j==0)items.Children.Add(T("暂无活动或计数器不可用",12,muted));
   list.Children.Add(Card(items,9));
  }
  return list;
 }
 bool sampling;
 async void Stats(){
  if(current=="性能详情"){CloseSheet();return;}
  var(w,p)=Sheet("性能详情",420);
  p.Children.Add(Card(T("正在采集应用、网络和各磁盘的实时数据…",13,muted)));
  var stop=new CancellationTokenSource();w.Closed+=(_,_)=>stop.Cancel();
  while(sampling&&panel==w)await Task.Delay(120);
  if(panel!=w)return;
  sampling=true;
  try{
   await Task.Run(async()=>{
    using var data=new Metrics();Net prev=Network();int ms=1050;
    while(!stop.IsCancellationRequested){
     await Task.Delay(ms,stop.Token);ms=2400;data.Collect();var now=Network();
     var sample=Read(data,prev,now);prev=now;
     await Dispatcher.InvokeAsync(()=>{if(panel==w){p.Children.Clear();p.Children.Add(StatsView(sample));if(w.Content is Border {Tag:LensFace {Night:true} lens})lens.Contrast(true);}});
    }
   });
  }catch(OperationCanceledException){}catch{if(panel==w){p.Children.Clear();p.Children.Add(Card(T("计数器暂不可用，请稍后重试")));}}
  finally{sampling=false;stop.Dispose();}
 }
}
