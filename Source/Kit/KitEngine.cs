using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Security.Cryptography;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Diagnostics;
using System.Reflection;
using System.Web.Script.Serialization;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using D=System.Collections.Generic.Dictionary<string,object>;

namespace RinDesk {
internal static class Kit {
 public const string Version="1.1.0";
 static readonly JavaScriptSerializer Json=new JavaScriptSerializer{MaxJsonLength=4000000};
 static readonly Encoding U8=new UTF8Encoding(false);
 static string Home(Environment.SpecialFolder f)=>Environment.GetFolderPath(f);
 public static string Local=Home(Environment.SpecialFolder.LocalApplicationData),Roam=Home(Environment.SpecialFolder.ApplicationData);
 public static string Desk=Home(Environment.SpecialFolder.DesktopDirectory),Boot=Home(Environment.SpecialFolder.Startup);
 public static string Root=>Path.Combine(Local,"RinDeskKit");
 public static string Data=>Path.Combine(Root,"Data");
 public static string Orig=>Path.Combine(Root,"Original");
 public static string Here=>Path.Combine(Root,"Current");
 public static string Hub=>Path.Combine(Here,"RinDesk.exe");
 public static string Dock=>Path.Combine(Here,@"Apps\Muelle\muelle.exe");
 public static string Stage=>Path.Combine(Here,@"Apps\Stage\StageManagerForWindows.exe");
 public static string Keys=>Path.Combine(Here,@"Apps\Keys\PageKeyLauncher.exe");
 public static string Settings=>Path.Combine(Here,@"Apps\Muelle\muelle-settings.exe");
 public static string Tools=>Path.Combine(Here,@"Apps\Muelle\DesktopTools\DesktopTools.exe");
 public static string[] Config=>new[]{Path.Combine(Roam,@"Muelle\config.json"),Path.Combine(Local,@"Muelle\DesktopTools\preferences.json"),Path.Combine(Local,@"Stage Manager\settings.json")};
 public static string State=>Path.Combine(Data,"suite.json");
 public static string KeyFile=>Path.Combine(Data,"keys.ini");
 public static string ManageLink=>Path.Combine(Desk,"RinDesk 控制台.lnk");
 public static string StartLink=>Path.Combine(Desk,"RinDesk 一键启动.lnk");
 public static string AutoLink=>Path.Combine(Boot,"RinDesk 自启.lnk");
 public static bool Installed=>File.Exists(Hub)&&File.Exists(State)&&File.Exists(Path.Combine(Orig,"complete"));
 public static bool IsSetup=>Assembly.GetExecutingAssembly().GetManifestResourceInfo("payload")!=null;
 public static bool Lab;
 const string Uninstall=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\RinDeskKit";
 public static string[] KeyNames={"F1","F2","F3","PageUp","PageDown","Ctrl + ↑"};
 public static string[] PinNames={"文件资源管理器","Microsoft Edge","Steam","飞书","QQ","Codex","Antigravity","ZCode","网易游戏","Chrome","MuMu","MAAEnd","VGN","任务管理器","FTLauncher"};
 public static D Read(string path)=>File.Exists(path)?Json.Deserialize<D>(File.ReadAllText(path,U8)):new D();
 public static T Get<T>(D obj,string field,T fallback)=>obj!=null&&obj.TryGetValue(field,out object v)&&v is T t?t:fallback;
 public static void Write(string path,string content){
  Directory.CreateDirectory(Path.GetDirectoryName(path));
  string temp=path+"."+Guid.NewGuid().ToString("N")+".new";
  try{File.WriteAllText(temp,content,U8);if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);}
  finally{if(File.Exists(temp))File.Delete(temp);}
 }
 public static void Save(string path,object value)=>Write(path,Json.Serialize(value));
 public static string Digest(string path){using(var f=File.OpenRead(path))using(var a=SHA256.Create())return BitConverter.ToString(a.ComputeHash(f)).Replace("-","");}
 static Stream Resource(string key)=>Assembly.GetExecutingAssembly().GetManifestResourceStream(key);
 public static string Preset(string file){
  string name="Defaults/"+file;
  if(!IsSetup)return File.ReadAllText(Path.Combine(Here,name),U8);
  using(var f=Resource("payload"))using(var zip=new ZipArchive(f,ZipArchiveMode.Read))using(var r=new StreamReader(zip.GetEntry(name).Open(),U8))return r.ReadToEnd();
 }
 static string[] Found;
 static bool HasStore(string name){
  try{dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
      return shell.NameSpace("shell:AppsFolder").ParseName(name.Substring(@"shell:AppsFolder\".Length))!=null;}catch{return false;}
 }
 public static string[] Discover(){
  if(Found!=null)return Found;
  var items=Json.Deserialize<string[]>(Preset("pins.json"));
  for(int i=0;i<items.Length;i++){
   string p=Environment.ExpandEnvironmentVariables(items[i]);
   if(p.StartsWith("shell:",StringComparison.OrdinalIgnoreCase)){items[i]=HasStore(p)?p:"";continue;}
   if(i==2&&File.Exists(Path.Combine(Home(Environment.SpecialFolder.ProgramFilesX86),@"Steam\steam.exe")))p=Path.Combine(Home(Environment.SpecialFolder.ProgramFilesX86),@"Steam\steam.exe");
   if(!File.Exists(p)){
    string exe=Path.GetFileName(p);
    foreach(string hive in new[]{"HKEY_CURRENT_USER","HKEY_LOCAL_MACHINE"}){
     string app=Registry.GetValue(hive+@"\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\"+exe,"","") as string;
     if(app!=null&&File.Exists(app.Trim('"'))){p=app.Trim('"');break;}
    }
   }
   items[i]=File.Exists(p)?p:"";
  }
  return Found=items;
 }
 public static string[] ReadKeys(){
  if(File.Exists(KeyFile)){var a=File.ReadAllLines(KeyFile,U8);if(a.Length==6)return a;}
  var p=Discover();return new[]{p[3],p[14],p[10],p[5],p[6],"on"};
 }
 public static D Defaults(int i)=>Json.Deserialize<D>(Preset(new[]{"dock.json","preferences.json","stage.json"}[i]));
 public static D Options()=>Installed?Read(State):new D{{"start",true},{"stage",true},{"cursor",true},{"keys",true},{"dock",true},{"pins",true}};
 static bool Same(string a,string b)=>String.Equals(a,b,StringComparison.OrdinalIgnoreCase);
 static void PlainFolder(string path){
  for(var d=new DirectoryInfo(path);d!=null&&!Same(d.FullName,Local);d=d.Parent)
   if(d.Exists&&(d.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("目标目录包含链接，操作已取消。");
 }
 static string Safe(string root,string sub){
  var p=Path.GetFullPath(Path.Combine(root,sub));
  if(!p.StartsWith(root+@"\",StringComparison.OrdinalIgnoreCase)||sub.Contains(":")||sub.Contains(".."))throw new IOException("文件路径无效。");
  return p;
 }
 static Dictionary<string,string> Expected(){
  var map=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  using(var r=new StreamReader(Resource("index"),U8)){
   string line;while((line=r.ReadLine())!=null)if(line.Length>65)map.Add(line.Substring(65),line.Substring(0,64));
  }
  return map;
 }
 internal static void Unpack(string folder){
  var map=Expected();Directory.CreateDirectory(folder);
  using(var f=Resource("payload"))using(var z=new ZipArchive(f,ZipArchiveMode.Read)){
   foreach(var e in z.Entries){
    var dest=Safe(folder,e.FullName);
    if(!map.TryGetValue(e.FullName,out string hash))throw new IOException("安装包文件清单不一致。");
    Directory.CreateDirectory(Path.GetDirectoryName(dest));
    e.ExtractToFile(dest);
    if(!Same(Digest(dest),hash))throw new IOException("文件校验失败 "+e.FullName);
    map.Remove(e.FullName);
   }
  }
  if(map.Count>0)throw new IOException("安装包不完整。");
 }
 static void DeleteOwned(string folder){
  if(!Directory.Exists(folder))return;
  PlainFolder(folder);
  var inventory=Path.Combine(folder,"files.txt");
  if(!File.Exists(inventory))throw new IOException("缺少安装记录，已保留原目录。");
  var files=File.ReadAllLines(inventory,U8).Select(s=>Safe(folder,s)).ToList();
  var dirs=new HashSet<string>();
  foreach(var p in files){
   string parent=Path.GetDirectoryName(p);PlainFolder(parent);
   while(!Same(parent,folder)){dirs.Add(parent);parent=Path.GetDirectoryName(parent);}
   if(File.Exists(p))File.Delete(p);
  }
  File.Delete(inventory);
  foreach(var d in dirs.OrderByDescending(p=>p.Length).Concat(new[]{folder}))
   if(Directory.Exists(d)&&!Directory.EnumerateFileSystemEntries(d).Any())try{Directory.Delete(d,false);}catch(IOException){}catch(UnauthorizedAccessException){}
 }
 public static bool Running(string path){
  if(Lab)return false;
  foreach(var proc in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(path)))using(proc){
   try{if(!proc.HasExited&&proc.SessionId==Process.GetCurrentProcess().SessionId&&Same(proc.MainModule.FileName,path))return true;}catch{}
  }
  return false;
 }
 static void Conflicts(){
  if(Lab)return;
  foreach(var exe in new[]{Dock,Stage,Tools,Keys,Settings}){
   foreach(var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe)))using(p){
    if(p.HasExited||p.SessionId!=Process.GetCurrentProcess().SessionId)continue;
    if(!Same(p.MainModule.FileName,exe))throw new IOException("检测到独立版 "+p.ProcessName+" 正在运行。请先退出它并关闭其原有自启，以免重复运行。");
   }
  }
 }
 public static Process Run(string path,string args=""){
  if(Lab)return null;
  if(!File.Exists(path))throw new IOException("找不到 "+Path.GetFileName(path));
  return Process.Start(new ProcessStartInfo(path,args){WorkingDirectory=Path.GetDirectoryName(path),UseShellExecute=true});
 }
 static void StartOne(string exe){if(!Running(exe))Run(exe);}
 static void StopOne(string path,string arg="--quit"){
  if(!Running(path))return;
  using(var p=Run(path,arg))p?.WaitForExit(4000);
  for(int i=0;i<100&&Running(path);i++)Thread.Sleep(110);
  if(Running(path))throw new IOException("等待 "+Path.GetFileName(path)+" 正常退出超时，未强制关闭。");
 }
 public static void Stop(){
  if(Lab)return;
  StopOne(Keys,"--stop");StopOne(Stage);StopOne(Dock);
  for(int i=0;i<75&&Running(Tools);i++)Thread.Sleep(110);
  if(Running(Tools))throw new IOException("桌面工具尚未退出，请稍后重试。");
 }
 public static string Health(){
  if(Lab)return "";
  var config=Read(State);
  var waiting=new List<string>();
  if(Get(config,"dock",true)){
   if(!Running(Dock))waiting.Add("Muelle");
   else if(!Running(Tools))waiting.Add("桌面工具");
  }
  if(Get(config,"stage",true)&&!Running(Stage))waiting.Add("台前调度");
  if(Get(config,"keys",true)&&!Running(Keys))waiting.Add("快捷键");
  return waiting.Count==0?"":"尚未检测到 "+string.Join("、",waiting)+"，请稍后点击「启动套件」重试。";
 }
 public static void Start(){
  if(!Installed)throw new IOException("未找到完整的安装记录。");
  Conflicts();var o=Read(State);
  if(Get(o,"dock",true))StartOne(Dock);
  if(Get(o,"stage",true))StartOne(Stage);
  if(Get(o,"keys",true))StartOne(Keys);
 }
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]public static extern IntPtr FindWindow(string cls,string title);
 [DllImport("user32.dll")]public static extern int GetWindowThreadProcessId(IntPtr h,out int id);
 [DllImport("user32.dll")]public static extern bool PostMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
 public static void OpenDesktop(){
  if(!Running(Dock))throw new InvalidOperationException("请先启动程序坞。");
  IntPtr h=FindWindow(null,"Muelle.SurfaceBridge.1229");GetWindowThreadProcessId(h,out int id);
  if(h==IntPtr.Zero||!Same(Process.GetProcessById(id).MainModule.FileName,Tools)||!PostMessage(h,0x8137,(IntPtr)15,IntPtr.Zero))
   throw new InvalidOperationException("桌面工具尚未就绪，请稍后重试。");
 }
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern bool SystemParametersInfo(int action,int param,IntPtr data,int flags);
 static string[] Cursors=>Directory.GetFiles(Path.Combine(Here,"Cursors"),"*.cur");
 const string Mouse=@"Control Panel\Cursors";
 static void Cursor(bool enable){
  string path=Path.Combine(Orig,"cursors.json");
  if(Lab){Write(Path.Combine(Data,"cursor-test"),enable?"on":"off");return;}
  if(!enable&&!File.Exists(path))return;
  using(var key=Registry.CurrentUser.OpenSubKey(Mouse,true)){
   var state=Read(path);
   if(enable){
    foreach(var file in Cursors){
     var name=Path.GetFileNameWithoutExtension(file);
     var value=key.GetValue(name,null,RegistryValueOptions.DoNotExpandEnvironmentNames);
     if(Same(value as string,file)&&state.ContainsKey(name))continue;
     state[name]=new D{{"exists",value!=null},{"kind",value==null?1:(int)key.GetValueKind(name)},{"value",value}};
    }
    Save(path,state);
   }
   foreach(var file in Cursors){
    var name=Path.GetFileNameWithoutExtension(file);
    if(enable)key.SetValue(name,file,RegistryValueKind.String);
    else if(state.ContainsKey(name)&&Same(key.GetValue(name) as string,file)){
     var old=(D)state[name];
     if((bool)old["exists"])key.SetValue(name,old["value"],(RegistryValueKind)(int)old["kind"]);
     else key.DeleteValue(name,false);
    }
   }
   SystemParametersInfo(0x57,0,IntPtr.Zero,2);
  }
 }
 static void Link(string file,string args,bool enable){
  if(Lab)Directory.CreateDirectory(Path.GetDirectoryName(file));
  dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
  dynamic s=shell.CreateShortcut(file);
  if(File.Exists(file)&&!Same((string)s.TargetPath,Hub)){
   if(enable)throw new IOException("已有其他同名快捷方式 "+Path.GetFileName(file));return;
  }
  if(!enable){if(File.Exists(file))File.Delete(file);return;}
  s.TargetPath=Hub;s.Arguments=args;s.WorkingDirectory=Here;s.IconLocation=Hub+",0";s.Description="RinDesk · 桌面套件";s.Save();
 }
 static void Register(bool enable){
  Link(ManageLink,"",enable);Link(StartLink,"--start",enable);
  if(!enable)Link(AutoLink,"--start",false);
  if(Lab)return;
  if(enable){
   using(var k=Registry.CurrentUser.CreateSubKey(Uninstall)){
    k.SetValue("DisplayName","RinDesk · 桌面套件");k.SetValue("DisplayVersion",Version);
    k.SetValue("InstallLocation",Here);k.SetValue("DisplayIcon",Hub+",0");
    k.SetValue("UninstallString","\""+Hub+"\" --uninstall");
    k.SetValue("NoModify",1,RegistryValueKind.DWord);
   }
  }else{
   using(var k=Registry.CurrentUser.OpenSubKey(Uninstall)){
    if(k==null||!Same(k.GetValue("InstallLocation") as string,Here))return;
   }
   Registry.CurrentUser.DeleteSubKey(Uninstall,false);
  }
 }
 static void Snapshot(string folder,IEnumerable<string> files){
  Directory.CreateDirectory(folder);int i=0;
  foreach(var f in files){
   if(File.Exists(f))File.Copy(f,Path.Combine(folder,i+".save"),false);
   i++;
  }
  Write(Path.Combine(folder,"complete"),Version);
 }
 static void Restore(string folder,IEnumerable<string> files){
  if(!File.Exists(Path.Combine(folder,"complete")))throw new IOException("缺少原设置备份。");
  int i=0;
  foreach(var f in files){
   string source=Path.Combine(folder,i+".save");
   if(File.Exists(source)){
    Directory.CreateDirectory(Path.GetDirectoryName(f));File.Copy(source,f,true);
   }else if(File.Exists(f))File.Delete(f);
   i++;
  }
 }
 static void ClearSnapshot(string folder,int count){
  for(int i=0;i<count;i++)File.Delete(Path.Combine(folder,i+".save"));
  File.Delete(Path.Combine(folder,"complete"));
  if(Directory.Exists(folder)&&!Directory.EnumerateFileSystemEntries(folder).Any())Directory.Delete(folder,false);
 }
 static void WriteProfile(D opts,D[] deltas,string[] keys,bool fresh){
  var paths=Config;
  for(int i=0;i<paths.Length;i++){
   var doc=fresh?Defaults(i):Read(paths[i]);
   foreach(var pair in deltas[i])doc[pair.Key]=pair.Value;
   if(i==0){
    doc["autoUpdate"]=false;doc["checkUpdates"]=false;
    if(fresh){
     var pins=Discover();
     if(keys[0].Length!=0)pins[3]=keys[0];if(keys[1].Length!=0)pins[14]=keys[1];
     if(keys[2].Length!=0)pins[10]=keys[2];if(keys[3].Length!=0)pins[5]=keys[3];if(keys[4].Length!=0)pins[6]=keys[4];
     doc["pinned"]=Get(opts,"pins",true)?pins.Where(x=>!String.IsNullOrEmpty(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray():new[]{pins[0]};
    }
   }
   if(i==2)doc["checkUpdates"]=false;
   Save(paths[i],doc);
  }
  if(keys.Length!=6||keys.Any(x=>x.Contains("\r")||x.Contains("\n")))throw new IOException("快捷键列表格式错误。");
  Write(KeyFile,string.Join("\r\n",keys)+"\r\n");
  Save(State,opts);
  Cursor(Get(opts,"cursor",true));Link(AutoLink,"--start",Get(opts,"start",true));
 }
 public static void Install(D opts,D[] deltas,string[] keys,Action<string> progress){
  if(!IsSetup)throw new IOException("请使用一体安装包。");
  if(!Environment.Is64BitOperatingSystem||!Environment.Is64BitProcess)throw new IOException("需要 64 位 Windows。");
  Conflicts();
  if(!Lab){
   foreach(string shortcut in new[]{AutoLink,StartLink,ManageLink})if(File.Exists(shortcut))throw new IOException("已有同名快捷方式，请先检查 "+shortcut);
   using(var k=Registry.CurrentUser.OpenSubKey(Uninstall))if(k!=null)throw new IOException("已有 RinDesk 安装记录，请先检查。");
  }
  PlainFolder(Root);
  if((Directory.Exists(Here)&&Directory.EnumerateFileSystemEntries(Here).Any())||Directory.Exists(Orig)||File.Exists(State))throw new IOException("检测到已有套件或未完成的恢复操作，请检查 "+Root);
  string temp=Here;
  Directory.CreateDirectory(temp);
  var names=Expected().Keys.ToArray();
  Write(Path.Combine(temp,"files.txt"),string.Join("\n",names));
  bool backed=false,published=false;
  try{
   progress("正在解包并逐个校验文件…");Unpack(temp);
   progress("正在备份这台电脑的桌面设置…");Snapshot(Orig,Config);backed=true;
   published=true;
   WriteProfile(opts,deltas,keys,true);Register(true);
   progress("正在启动已选组件…");Start();
  }catch{
   if(published){
    Stop();Register(false);Cursor(false);File.Delete(Path.Combine(Orig,"cursors.json"));
   }
   if(backed){Restore(Orig,Config);ClearSnapshot(Orig,Config.Length);}
   if(published){File.Delete(State);File.Delete(KeyFile);}
   DeleteOwned(temp);
   throw;
  }
 }
 public static void Apply(D opts,D[] deltas,string[] keys,Action<string> progress){
  Conflicts();
  if(Running(Settings))throw new IOException("请先关掉 Muelle 设置窗口，再保存控制台修改。");
  var files=Config.Concat(new[]{State,KeyFile}).ToArray();
  var before=Read(State);
  var temp=Path.Combine(Root,"Apply-"+Guid.NewGuid().ToString("N"));
  progress("正在保存当前布局并切换组件…");Stop();Snapshot(temp,files);
  try{WriteProfile(opts,deltas,keys,false);Start();}
  catch{
   Stop();Restore(temp,files);Cursor(Get(before,"cursor",false));Link(AutoLink,"--start",Get(before,"start",false));Start();throw;
  }
  ClearSnapshot(temp,files.Length);
 }
 public static void Remove(){
  if(!Installed)throw new IOException("未找到完整安装记录。");
  if(Running(Settings))throw new IOException("请先关闭 Muelle 设置。");
  if(Running(Hub))throw new IOException("请先关掉 RinDesk 控制台，再从 Windows 已安装应用卸载。");
  PlainFolder(Root);Stop();Cursor(false);
  Restore(Orig,Config);Register(false);
  DeleteOwned(Here);
  foreach(var n in new[]{"suite.json","keys.ini","keys-status.txt","cursor-test","RAMMap64.exe","memory.tsv"})File.Delete(Path.Combine(Data,n));
  File.Delete(Path.Combine(Orig,"cursors.json"));ClearSnapshot(Orig,Config.Length);
  foreach(var d in new[]{Data,Root})if(Directory.Exists(d)&&!Directory.EnumerateFileSystemEntries(d).Any())try{Directory.Delete(d,false);}catch(IOException){}catch(UnauthorizedAccessException){}
 }
}
}
