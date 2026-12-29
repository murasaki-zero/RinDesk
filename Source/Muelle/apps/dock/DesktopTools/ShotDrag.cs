partial class Tools {
 static readonly string dropRoot=Path.Combine(Path.GetTempPath(),"Muelle-ShotDrag");
 static void DropCleanup(string path){
  try{
   if(string.Equals(Path.GetDirectoryName(path),dropRoot,StringComparison.OrdinalIgnoreCase)&&
      Path.GetExtension(path)==".png"&&Guid.TryParseExact(Path.GetFileNameWithoutExtension(path),"N",out _))File.Delete(path);
  }catch{}
 }
 static void ClearStaleDrops(){
  try{
   if(!Directory.Exists(dropRoot)||(File.GetAttributes(dropRoot)&FileAttributes.ReparsePoint)!=0)return;
   foreach(var file in Directory.EnumerateFiles(dropRoot,"*.png",SearchOption.TopDirectoryOnly))
    if(DateTime.UtcNow-File.GetLastWriteTimeUtc(file)>TimeSpan.FromMinutes(10))DropCleanup(file);
  }catch{}
 }
 static (DataObject payload,string name) DragPicture(BitmapSource src){
  Directory.CreateDirectory(dropRoot);
  if((File.GetAttributes(dropRoot)&FileAttributes.ReparsePoint)!=0)throw new IOException();
  var name=Path.Combine(dropRoot,Guid.NewGuid().ToString("N")+".png");
  try{
   var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(src));
   using(var f=new FileStream(name,FileMode.CreateNew,FileAccess.Write,FileShare.None))png.Save(f);
   var data=new DataObject();
   data.SetFileDropList(new System.Collections.Specialized.StringCollection{name});
   data.SetImage(src);
   return (data,name);
  }catch{DropCleanup(name);throw;}
 }
 static void ForgetAfterDrop(string name){
  // An app can defer opening a dropped file until after the OLE drop returns.
  _=Task.Run(async()=>{await Task.Delay(TimeSpan.FromMinutes(10));DropCleanup(name);});
 }
 void EnableDrag(Window w,FrameworkElement handle,BitmapSource src,Action edit,Action<bool> setBusy){
  Point? start=null;handle.Cursor=Cursors.Hand;handle.ToolTip="拖到对话框发送图片，单击标注";
  handle.PreviewMouseLeftButtonDown+=(_,e)=>{
   e.Handled=true;
   if(handle.CaptureMouse())start=e.GetPosition(handle);
  };
  handle.LostMouseCapture+=(_,_)=>start=null;
  handle.PreviewMouseLeftButtonUp+=(_,e)=>{
   e.Handled=true;bool click=start!=null&&handle.IsMouseOver;
   start=null;handle.ReleaseMouseCapture();if(click)edit();
  };
  handle.PreviewMouseMove+=(_,e)=>{
   if(!start.HasValue||e.LeftButton!=MouseButtonState.Pressed)return;
   var distance=e.GetPosition(handle)-start.Value;
   if(Math.Abs(distance.X)<SystemParameters.MinimumHorizontalDragDistance&&Math.Abs(distance.Y)<SystemParameters.MinimumVerticalDragDistance)return;
   start=null;handle.ReleaseMouseCapture();e.Handled=true;setBusy(true);
   string file=null;bool accepted=false;
   try{
    var package=DragPicture(src);file=package.name;
    if(Mouse.LeftButton!=MouseButtonState.Pressed)return;
    w.Hide();
    accepted=(DragDrop.DoDragDrop(handle,package.payload,DragDropEffects.Copy)&DragDropEffects.Copy)!=0;
   }catch{Note("无法拖动这张截图，可以改用复制");}
   finally{
    setBusy(false);
    if(file!=null){if(accepted)ForgetAfterDrop(file);else DropCleanup(file);}
    if(preview==w){if(accepted)w.Close();else if(!w.IsVisible)w.Show();}
   }
  };
 }
}
