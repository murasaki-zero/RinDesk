partial class Tools {
 static void Pressure(bool history) {
  try {
   string data=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"RinDeskKit","Data","Pressure");
   if(!history){
    using var options=System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(data,"..","suite.json")));
    if(!options.RootElement.TryGetProperty("pressure",out var enabled)||enabled.ValueKind!=System.Text.Json.JsonValueKind.True)return;
   }
   string exe=null;
   foreach(string v in new[]{"314","313","312","311","310"}){
    foreach(string root in new[]{Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","Python"),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)}){
     var file=Path.Combine(root,"Python"+v,"pythonw.exe");
     if(File.Exists(file)){exe=file;break;}
    }
    if(exe!=null)break;
   }
   if(exe==null){if(history)MessageBox.Show("内存历史需要 Python 3.10 至 3.14 x64 和 Tk。请安装到默认路径并重新启动套件。","RinDesk");return;}
   if(history&&!File.Exists(Path.Combine(data,"pressure.db"))){MessageBox.Show("尚无历史记录，请确认记录已启用并稍后重试。","RinDesk");return;}
   var script=Path.Combine(AppContext.BaseDirectory,history?"history.py":"monitor.py");
   var info=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true};
   info.ArgumentList.Add("-I");info.ArgumentList.Add(script);
   info.ArgumentList.Add(Environment.ProcessId.ToString());
   Process.Start(info)?.Dispose();
  } catch(Exception ex){if(history)MessageBox.Show(ex.Message,"RinDesk");}
 }
}
