using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Net;
using System.Windows.Forms;

class MemorySnapshot {
 static readonly string Dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"RinDeskKit\Data");
 const string Hash="75CC24D4C0957995D56799E1A3118C3F074A5D920A1A796B0A81CE33DFD02B2F";
 static string Digest(string path){using(var f=File.OpenRead(path))using(var a=SHA256.Create())return BitConverter.ToString(a.ComputeHash(f)).Replace("-","");}
 static bool Prepare(string exe){
  if(File.Exists(exe))return Digest(exe)==Hash;
  if(MessageBox.Show("深度分析需要微软 RAMMap。是否从微软官网下载已验证版本？首次运行需自行接受微软许可，并确认系统的管理员提示。分析仅在本机进行，结束后删除原始快照。","RinDesk · 内存分析",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return false;
  var zip=Path.Combine(Dir,Guid.NewGuid()+".zip");var tmp=zip+".tmp";
  try{
   using(var w=new WebClient())w.DownloadFile("https://download.sysinternals.com/files/RAMMap.zip",zip);
   using(var z=ZipFile.OpenRead(zip))z.GetEntry("RAMMap64.exe").ExtractToFile(tmp);
   if(Digest(tmp)!=Hash)throw new Exception("微软发布的文件已变化，请更新套件后再试。");
   File.Move(tmp,exe);return true;
  }finally{File.Delete(zip);File.Delete(tmp);}
 }
 static int Hex(byte x){int v=x-'0';if(v>=0&&v<=9)return v;v=(x|32)-'a';if(v>=0&&v<=5)return v+10;throw new InvalidDataException();}
 static ulong Word(byte[] a,int i){
  ulong n=0;for(int j=i+14;j>=i;j-=2)n=(n<<8)|(byte)(Hex(a[j])*16+Hex(a[j+1]));return n;
 }
 static void ReadAll(Stream f,byte[] b,int count){for(int i=0;i<count;){int n=f.Read(b,i,count-i);if(n<=0)throw new EndOfStreamException();i+=n;}}
 static long[] Parse(string path,long locked){
  var system=new HashSet<string>("dwm.exe fontdrvhost.exe winlogon.exe csrss.exe sihost.exe svchost.exe runtimebroker.exe taskhostw.exe ctfmon.exe shellexperiencehost.exe startmenuexperiencehost.exe searchhost.exe textinputhost.exe applicationframehost.exe explorer.exe".Split(' '));
  var apps=new HashSet<ulong>();var guest=new HashSet<ulong>();var vmkeys=new HashSet<ulong>();
  var pr=new Regex(@"<Process Key=""(\d+)"" Name=""([^""]*)"" ProcessId=""\d+"" SessionId=""(\d+)"">");
  var vf=new Regex(@"<File Key=""(-?\d+)"" Path=""[^""]*\.vmem""",RegexOptions.IgnoreCase);
  using(var f=File.OpenRead(path)){
   var buffer=new byte[48*16384];string carry="",stats="";long begin=-1;
   while(f.Position<f.Length){
    int n=f.Read(buffer,0,buffer.Length);if(n==0)break;
    var s=carry+Encoding.ASCII.GetString(buffer,0,n);
    foreach(Match m in pr.Matches(s)){
     var name=m.Groups[2].Value.ToLowerInvariant();var id=ulong.Parse(m.Groups[1].Value);var sid=m.Groups[3].Value;
     if(name.StartsWith("vmware-vmx"))guest.Add(id);
     else if(sid!="0"&&sid!="4294967295"&&!system.Contains(name)&&!name.StartsWith("rammap"))apps.Add(id);
    }
    foreach(Match m in vf.Matches(s))vmkeys.Add(unchecked((ulong)long.Parse(m.Groups[1].Value)));
    var a=s.IndexOf("<PageUseCounts>",StringComparison.Ordinal);
    if(a>=0&&s.Length>=a+2063)stats=s.Substring(a+15,2048);
    int p=s.IndexOf("<PfnDatabase>",StringComparison.Ordinal);
    if(p>=0){begin=f.Position-s.Length+p+13;break;}
    carry=s.Substring(Math.Max(0,s.Length-32768));
   }
   if(begin<0||stats.Length!=2048||apps.Count==0)throw new InvalidDataException("不支持此快照格式。");
   byte[] raw=Encoding.ASCII.GetBytes(stats);
   long[] counts=new long[128],y=new long[16],check=new long[128];
   for(int i=0;i<128;i++){counts[i]=checked((long)Word(raw,i*16));if((i%8)>=3&&i%8!=5)y[i/8]+=counts[i];}
   long pages=counts.Sum(),vmmap=0,priv=0,vmproc=0;
   f.Position=begin+384;
   if(pages<=0||pages>(f.Length-f.Position)/48)throw new InvalidDataException();
   while(pages>0){
    int count=(int)Math.Min(pages,buffer.Length/48);ReadAll(f,buffer,count*48);
    for(int i=0;i<count*48;i+=48){
     ulong u=Word(buffer,i);int use=(int)(u&15),state=(int)(u>>4&7);
     check[use*8+state]++;
     if(use==0&&state==6){ulong id=(u>>9)&0x7fffffff;if(apps.Contains(id))priv++;if(guest.Contains(id))vmproc++;}
     if(vmkeys.Count>0&&use==1&&state>=3&&state!=5&&vmkeys.Contains(Word(buffer,i+32)&~15UL))vmmap++;
    }
    pages-=count;
   }
   if(!counts.SequenceEqual(check))throw new InvalidDataException("页数校验失败。");
   long vl=guest.Count>0?Math.Min(y[10],Math.Max(0,locked)/4096):0,vm=vmmap+vmproc+vl,shared=y[1]+y[2]-vmmap,total=y.Sum();
   var result=new long[]{priv,vm,total-priv-vm-shared,shared,vmmap,vl,vmproc,total};
   if(result.Min()<0)throw new InvalidDataException();
   return result.Select(x=>x*4096).ToArray();
  }
 }
 [STAThread] static int Main(string[] args){
  string file=null;
  try{
   if(args.Length==2&&args[0]=="--verify"){Console.WriteLine(string.Join(",",Parse(args[1],0)));return 0;}
   if(args.Length!=1)return 1;
   var locked=long.Parse(args[0]);Directory.CreateDirectory(Dir);
   string exe=Path.Combine(Dir,"RAMMap64.exe");if(!Prepare(exe))return 1;
   file=Path.Combine(Dir,Guid.NewGuid()+".rmp");
   using(var p=Process.Start(new ProcessStartInfo(exe,"\""+file+"\""){UseShellExecute=true,WindowStyle=ProcessWindowStyle.Normal})){p.WaitForExit();if(p.ExitCode!=0)return 2;}
   var val=Parse(file,locked);
   File.WriteAllText(Path.Combine(Dir,"memory.tsv"),DateTime.Now.ToString("MM'/'dd HH':'mm")+"\t"+string.Join("\t",val),new UTF8Encoding(false));return 0;
  }catch(Exception e){if(args.Length==2){Console.WriteLine(e.Message);return 3;}MessageBox.Show("无法完成内存分析。"+e.Message,"RinDesk");return 1;}
  finally{try{if(file!=null)File.Delete(file);}catch{}}
 }
}
