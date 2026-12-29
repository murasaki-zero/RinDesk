using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Linq;
using D=System.Collections.Generic.Dictionary<string,object>;
namespace RinDesk {
partial class Hub {
 static D Clean(D input,string switches){
  var output=new D();
  foreach(string key in switches.Split(' '))if(input.TryGetValue(key,out object v)&&v is bool)output[key]=v;
  return output;
 }
 static void Value(D src,D dest,string name,int min,int max){
  if(src.TryGetValue(name,out object value)&&value is int number&&number>=min&&number<=max)dest[name]=number;
 }
 // No executable paths, history, account details or arbitrary commands in a profile.
 internal static D Profile(D options,D[] docs){
  var h=Clean(options,"dock stage start keys cursor taskView pins");
  var d=Clean(docs[0],"autoHide smartHide iconTiles magnification dockAllDisplays showStart showTrash showDownloads genie showMinimized clickShowsWindows jumpLists menuBar menuBarAutoHide menuBarSmartHide aiUsage menuBarMusic menuBarMusicVisualizer menuBarIslandHoverExpand menuBarSystemMonitor menuBarCircle menuBarAllDisplays menuBarIsland menuBarUsageWeekly menuBarUsagePercent showIndicators showRecents bounceOnOpen mascot");
  var t=Clean(docs[1],"TopBanners DesktopStacks MacKeys PerDisplay Lights AltTab Reverse MacNatural Smooth Shake Hud SnapPreview Corners");
  var g=Clean(docs[2],"stageList hideInactive clickDesktopClears minimizeToStrip lightFlights markPrevious allStages");
  Value(docs[0],d,"iconSize",24,96);Value(docs[0],d,"magnifiedSize",24,192);
  Value(docs[0],d,"dockEdgeGap",0,32);Value(docs[0],d,"dockWindowGap",0,32);
  string speed=Kit.Get(docs[0],"genieSpeed","");
  if(new[]{"normal","fast","faster"}.Contains(speed))d["genieSpeed"]=speed;
  Value(docs[2],g,"width",120,360);
  if(docs[2].TryGetValue("flightSpeed",out object s)&&(s is int||s is decimal||s is double)&&Convert.ToDouble(s)>=.5&&Convert.ToDouble(s)<=3)g["flightSpeed"]=s;
  return new D{{"RinDeskProfile",1},{"suite",h},{"dock",d},{"desktop",t},{"stage",g}};
 }
 static string[] Sections={"dock","desktop","stage"};
 void Export(){
  var dialog=new Microsoft.Win32.SaveFileDialog{FileName="RinDesk-偏好.json",Filter="RinDesk 偏好|*.json",AddExtension=true};
  if(dialog.ShowDialog(win)!=true)return;
  opts["taskView"]=Kit.Get(opts,"taskView",true);
  var profile=Profile(opts,data);
  Kit.Save(dialog.FileName,profile);
  Info("已导出偏好。目标机的快捷键路径和固定应用单独设置。");
 }
 void Import(){
  var dialog=new Microsoft.Win32.OpenFileDialog{Filter="RinDesk 偏好|*.json",CheckFileExists=true};
  if(dialog.ShowDialog(win)!=true)return;
  if(new FileInfo(dialog.FileName).Length>65536)throw new Exception("偏好文件过大。");
  var input=Kit.Read(dialog.FileName);
  if(Kit.Get(input,"RinDeskProfile",0)!=1)throw new Exception("请使用 RinDesk 导出的偏好文件。");
  var safe=Profile((D)input["suite"],Sections.Select(k=>(D)input[k]).ToArray());
  foreach(var pair in (D)safe["suite"])opts[pair.Key]=pair.Value;
  for(int i=0;i<3;i++)foreach(var pair in (D)safe[Sections[i]])data[i][pair.Key]=patch[i][pair.Key]=pair.Value;
  Find<RadioButton>("MainTab").IsChecked=true;
  Info("偏好已载入。请核对组件开关，再点击右侧按钮生效。");
 }
 void Adjust(string name,string field,int file,double min,double max,double step,double fallback){
  double current=data[file].TryGetValue(field,out object v)?Convert.ToDouble(v):fallback;
  var slider=new Slider{Width=177,Minimum=min,Maximum=max,TickFrequency=step,SmallChange=step,IsSnapToTickEnabled=true,Value=current,VerticalAlignment=VerticalAlignment.Center};
  var line=new StackPanel{Orientation=Orientation.Horizontal};
  var label=Text(current.ToString("0.##"),13,"#1365C8",true);label.Width=48;label.TextAlignment=TextAlignment.Right;
  line.Children.Add(slider);line.Children.Add(label);
  slider.ValueChanged+=(_,__)=>{double n=Math.Round(slider.Value,2);label.Text=n.ToString("0.##");data[file][field]=patch[file][field]=step==1?(object)(int)n:n;};
  Row(name,"",line);
 }
 void AnimationSpeed(){
  string[] values={"normal","fast","faster"};
  var choice=new ComboBox{Width=134,Padding=new Thickness(6,4,6,4),ItemsSource=new[]{"标准","快速","更快"},SelectedIndex=Array.IndexOf(values,Kit.Get(data[0],"genieSpeed","fast"))};
  choice.SelectionChanged+=(_,__)=>{if(choice.SelectedIndex>=0)data[0]["genieSpeed"]=patch[0]["genieSpeed"]=values[choice.SelectedIndex];};
  Row("最小化动画速度","",choice);
 }
}
}
