using System;
using System.IO;
using System.Text;
using System.Linq;
using D=System.Collections.Generic.Dictionary<string,object>;
namespace RinDesk {
class LabCheck{
 static void Verify(bool b,string n){if(!b)throw new Exception(n);Console.WriteLine(n+" OK");}
 internal static int Run(bool preview){
  Kit.Lab=true;
  var lab=Path.Combine(Path.GetTempPath(),"RinDesk-Test-"+Guid.NewGuid().ToString("N"));
  Kit.Local=Path.Combine(lab,"测试 用户","Local");Kit.Roam=Path.Combine(lab,"测试 用户","Roaming");
  Kit.Desk=Path.Combine(lab,"Desktop");Kit.Boot=Path.Combine(lab,"Startup");
  Directory.CreateDirectory(lab);
  Console.WriteLine(lab);
  if(preview){Hub.CheckView(lab);return 0;}
  var dirty=new D{{"pinned","private"},{"iconSize",45},{"genieSpeed","fast"},{"autoUpdate",true}};
  var redacted=(D)Hub.Profile(new D(),new[]{dirty,new D(),new D()})["dock"];
  var roundFile=Path.Combine(lab,"偏好.json");
  Kit.Save(roundFile,Hub.Profile(new D{{"keys",true}},new[]{dirty,new D{{"MacKeys",false}},new D{{"flightSpeed",1.5}}}));
  var round=Kit.Read(roundFile);
  Verify(Kit.Get((D)round["dock"],"iconSize",0)==45&&Kit.Get((D)round["desktop"],"MacKeys",true)==false&&Convert.ToDouble(((D)round["stage"])["flightSpeed"])==1.5,"profile JSON round trip");
  File.Delete(roundFile);
  Verify(redacted.Count==2&&redacted.ContainsKey("genieSpeed")&&redacted.ContainsKey("iconSize"),"profile allowlist");
  var original=new byte[]{239,187,191,123,125,10};
  var cfg=Kit.Config;
  foreach(var file in new[]{cfg[0],cfg[2]}){Directory.CreateDirectory(Path.GetDirectoryName(file));File.WriteAllBytes(file,original);}
  var opts=Kit.Options();var patch=new[]{new D(),new D(),new D()};
  var keys=new[]{"","","","","","on"};
  Kit.Install(opts,patch,keys,Console.WriteLine);
  Verify(Kit.Installed&&File.Exists(Kit.Dock)&&File.Exists(Kit.Keys)&&File.Exists(Kit.Stage)&&File.Exists(Kit.Tools),"install and catalog");
  Verify(Kit.ReadKeys().SequenceEqual(keys),"missing bindings left blank");
  Verify(!Kit.Get(Kit.Read(cfg[0]),"autoUpdate",true)&&Kit.Get(Kit.Read(cfg[1]),"TopBanners",false)&&!Kit.Get(Kit.Read(cfg[2]),"stageList",true),"defaults");
  dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
  dynamic link=shell.CreateShortcut(Kit.AutoLink);
  Verify(string.Equals((string)link.TargetPath,Kit.Hub,StringComparison.OrdinalIgnoreCase)&&(string)link.Arguments=="--start","shortcut target and arguments");
  Verify(File.Exists(Kit.AutoLink)&&File.Exists(Kit.ManageLink)&&File.Exists(Kit.StartLink),"startup and desktop plan");
  var originalDock=Kit.Read(cfg[0]);originalDock["testField"]="留存";Kit.Save(cfg[0],originalDock);
  patch[1]["MacKeys"]=false;patch[0]["menuBarAllDisplays"]=false;
  opts["start"]=false;opts["stage"]=false;opts["cursor"]=false;
  Kit.Apply(opts,patch,keys,Console.WriteLine);
  Verify(!Kit.Get(Kit.Read(cfg[1]),"MacKeys",true)&&!Kit.Get(Kit.Read(cfg[0]),"menuBarAllDisplays",true)&&!File.Exists(Kit.AutoLink)&&!Kit.Get(Kit.Options(),"stage",true)&&Kit.Get(Kit.Read(cfg[0]),"testField","")=="留存","settings merge");
  try{Kit.Apply(opts,patch,new[]{"oops"},Console.WriteLine);throw new Exception("rollback was skipped");}catch(IOException){}
  Verify(Kit.ReadKeys().SequenceEqual(keys)&&Kit.Installed,"rollback on invalid configuration");
  string extra=Path.Combine(Kit.Here,"keep.txt");Kit.Write(extra,"safe");
  Kit.Remove();
  Verify(File.ReadAllBytes(cfg[0]).SequenceEqual(original)&&File.ReadAllBytes(cfg[2]).SequenceEqual(original)&&!File.Exists(cfg[1]),"byte-exact restore");
  Verify(!File.Exists(Kit.Hub)&&!File.Exists(Kit.StartLink)&&!File.Exists(Kit.AutoLink)&&!File.Exists(Kit.ManageLink)&&File.Exists(extra),"uninstall retains unrelated file");
  File.Delete(extra);
  foreach(var f in new[]{cfg[0],cfg[2]}) File.Delete(f);
  foreach(var d in Directory.GetDirectories(lab,"*",SearchOption.AllDirectories).OrderByDescending(p=>p.Length).Concat(new[]{lab}))
   if(!Directory.EnumerateFileSystemEntries(d).Any())Directory.Delete(d,false);
  Console.WriteLine("sandbox OK");return 0;
 }
}
}
