partial class Tools {
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]struct SHInfo{
  public nint icon;public int index;public uint attributes;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)]public string display;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=80)]public string type;
 }
 [DllImport("shell32",CharSet=CharSet.Unicode)]static extern nint SHGetFileInfoW(string path,uint attr,out SHInfo data,uint size,uint flags);
 [DllImport("user32")]static extern bool DestroyIcon(nint icon);
 static readonly Dictionary<string,ImageSource> cache=new();
 static FrameworkElement IconAt(string path,int side){
  try{
   if(!string.IsNullOrEmpty(path)){
    if(!cache.TryGetValue(path,out var img)){
     if(SHGetFileInfoW(path,0,out var fi,(uint)Marshal.SizeOf<SHInfo>(),0x100)!=0&&fi.icon!=0){
      try{img=Imaging.CreateBitmapSourceFromHIcon(fi.icon,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());img.Freeze();
       if(cache.Count>190)cache.Clear();cache[path]=img;}finally{DestroyIcon(fi.icon);}
     }
    }
    if(img!=null)return new Image{Width=side,Height=side,Source=img,Stretch=Stretch.Uniform};
   }
  }catch{}
  var t=T("\uE8A5",side*.7,blue);t.FontFamily=new FontFamily("Segoe Fluent Icons");t.Height=side;t.HorizontalAlignment=HorizontalAlignment.Center;return t;
 }
 static string Kind(string f)=>Directory.Exists(f)?"文件夹":Path.GetExtension(f).ToLowerInvariant() switch{
  ".lnk" or ".url" or ".exe" or ".appref-ms"=>"应用与快捷方式",
  ".png" or ".jpg" or ".jpeg" or ".gif" or ".bmp" or ".webp" or ".heic" or ".svg"=>"图片",
  ".docx" or ".doc" or ".pdf" or ".pptx" or ".ppt" or ".xlsx" or ".xls" or ".csv" or ".txt" or ".md" or ".rtf"=>"文稿",
  ".zip" or ".rar" or ".7z" or ".gz"=>"压缩包",
  ".wav" or ".mp3" or ".flac" or ".mp4" or ".mkv" or ".avi" or ".mov"=>"影音",
  _=>"其他文件"};
 static string[] DesktopFiles(){
  var files=new List<string>();
  foreach(var dir in new[]{Environment.SpecialFolder.DesktopDirectory,Environment.SpecialFolder.CommonDesktopDirectory}){
   try{files.AddRange(Directory.EnumerateFileSystemEntries(Environment.GetFolderPath(dir),"*",new EnumerationOptions{AttributesToSkip=FileAttributes.Hidden|FileAttributes.System,IgnoreInaccessible=true}));}catch{}
  }
  return files.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(f=>Path.GetFileName(f),StringComparer.CurrentCultureIgnoreCase).ToArray();
 }
 void Stacks(){
  if(!test&&pref.DesktopStacks&&dockStacks!=null){
    CloseSheet();AfterRelease(()=>{if(ClassOf(GetForegroundWindow()) is not ("WorkerW" or "Progman" or "SHELLDLL_DefView"))Chord(68);});
    return;
  }
  var(w,p)=Sheet("桌面堆栈",485);
  var files=DesktopFiles();var groups=files.GroupBy(Kind).OrderByDescending(g=>g.Count()).ToList();
  void Open(string f){try{Process.Start(new ProcessStartInfo(f){UseShellExecute=true});CloseSheet();}catch{Note("无法打开，请检查文件关联。");}}
  void DisplayGroup(string title,IEnumerable<string> group,int page=0){
   p.Children.Clear();p.Children.Add(Row(Link("‹  全部堆栈",HomePage),T(title,14,ink,true)));
   var grid=new UniformGrid{Columns=4,Margin=new(0,10,0,0)};
   foreach(var f in group.Skip(page*48).Take(48)){
    string name=Path.GetExtension(f).Equals(".lnk",StringComparison.OrdinalIgnoreCase)?Path.GetFileNameWithoutExtension(f):Path.GetFileName(f);
    var t=T(name,12);t.TextAlignment=TextAlignment.Center;t.Margin=new(0,7,0,0);
    var b=Btn(Stack(IconAt(f,35),t),()=>Open(f));b.ToolTip=name;grid.Children.Add(b);
   }
   p.Children.Add(grid);
   if(page>0)p.Children.Add(Link("上一页",()=>DisplayGroup(title,group,page-1)));
   if(group.Count()>(page+1)*48)p.Children.Add(Link("下一页",()=>DisplayGroup(title,group,page+1)));
  }
  void HomePage(){
   p.Children.Clear();p.Children.Add(Row(T($"{files.Length} 个项目，按类型分组",12,muted),Link("打开桌面",()=>Open(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)))));
   var grid=new UniformGrid{Columns=2,Margin=new(0,10,0,0)};
   foreach(var group in groups){
    var stack=StackArt(group.Key,60);stack.Margin=new(0,5,0,12);
    grid.Children.Add(Btn(Stack(stack,Row(T(group.Key,13,ink,true),T(group.Count().ToString(),13,blue,true))),()=>DisplayGroup(group.Key,group),GlassEnabled?glassAction:soft,14));
   }
   if(groups.Count%2==1){
    var sign=T("▦",24,blue,true);sign.HorizontalAlignment=HorizontalAlignment.Center;sign.Height=57;sign.VerticalAlignment=VerticalAlignment.Center;
    var more=T("全部项目",13,blue,true);more.TextAlignment=TextAlignment.Center;
    grid.Children.Add(Btn(Stack(sign,more),()=>DisplayGroup("全部项目",files),GlassEnabled?glassAction:soft,14));
   }
   p.Children.Add(grid);
  }
  HomePage();
 }
}
