using System.Runtime.InteropServices;
// ABI reference https://github.com/Ciantic/VirtualDesktopAccessor/blob/2024-01-25-windows11/src/interfaces.rs
// Shell COM bindings for the 22631 release. The public manager provides
// independent verification of where the window ended up. Do not guess an
// interface layout on an unknown build.
sealed class SpaceApi {
 [ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IService {
   [return:MarshalAs(UnmanagedType.IUnknown)]object QueryService(in Guid service,in Guid iid);
 }
 [ComImport,Guid("A5CD92FF-29BE-454C-8D04-D82879FB3F1B"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IWindows {
   [return:MarshalAs(UnmanagedType.Bool)]bool OnCurrent(nint h);
   Guid Location(nint h);
 }
 [ComImport,Guid("A871910E-6CC0-4E65-8B9B-458CE9115E30"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IDesk {
   [return:MarshalAs(UnmanagedType.Bool)]bool Visible(IView view);
   Guid Id();
 }
 [ComImport,Guid("92CA9DCD-5622-4BBA-A805-5E9F541BD8C9"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IArray {
   int Count();
   [return:MarshalAs(UnmanagedType.IUnknown)]object Item(int i,in Guid iid);
 }
 [ComImport,Guid("372E1D3B-38D3-42E4-A15B-8AB2B178F513"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IView {
    void _GetIids();void _Class();void _Level();void _SetFocus();void _Switch();void _InvokeBack();
    IntPtr Hwnd();
    void _7();void _8();void _9();void _10();void _11();void _12();void _13();
    void _14();void _15();void _16();void _17();void _18();void _19();void _20();void _21();
    Guid OwnerId();
 }
 [ComImport,Guid("1841C6D7-4F9D-42C0-AF41-8747538F10E5"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IViews {
   IArray All();void _Order();void _App();
   IView OfWindow(nint h);
 }
 [ComImport,Guid("4CE81583-1E4C-4632-A621-07A53543148F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IPins {
   void _Status();void _Pin();void _Unpin();
   [return:MarshalAs(UnmanagedType.Bool)]bool Pinned(IView view);
 }
 [ComImport,Guid("53F5CA0B-158F-4124-900C-057158060B27"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IDesktops{
   int Count();
   void Move(IView v,IDesk d);
   [return:MarshalAs(UnmanagedType.Bool)]bool Movable(IView v);
   IDesk Active();
   IArray All();
   void _Adjacent();
   void Switch(IDesk d);
   IDesk Add();
   void _Reorder();
   void Delete(IDesk d,IDesk fallback);
   IDesk Find(in Guid id);
 }
 readonly IDesktops desktops;
 readonly IWindows windows;
 readonly IViews views;
 readonly IPins pins;
 public SpaceApi(){
  if(Environment.OSVersion.Version.Build!=22631)throw new PlatformNotSupportedException("需要重新检查此 Windows 版本的桌面接口");
  var services=(IService)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("C2F03A33-21F5-47FA-B4BB-156362A2F239")));
  T Get<T>(string service=null) where T:class{
    var iid=typeof(T).GUID;var sid=service==null?iid:new Guid(service);
    return (T)services.QueryService(sid,iid);
  }
  desktops=Get<IDesktops>("C5E0CDCA-7B6E-41B2-9FC4-D93975CC467B");
  views=Get<IViews>();pins=Get<IPins>("B5A399E7-1C87-46B8-88E9-FC5747B171BD");
  windows=(IWindows)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("AA509086-5CA9-4C25-8F95-589D3C07B48A")));
 }
 public Guid Current=>desktops.Active().Id();
 public Guid Locate(nint h)=>windows.Location(h);
 public Guid[] List(){
   var ar=desktops.All();int count=ar.Count();
   if(count!=desktops.Count()||count<1||count>4096)throw new InvalidOperationException();
   Guid iid=typeof(IDesk).GUID;var ids=new Guid[count];
   for(int i=0;i<count;i++)ids[i]=((IDesk)ar.Item(i,iid)).Id();
   if(ids.Contains(Guid.Empty)||ids.Distinct().Count()!=count)throw new InvalidOperationException();
   return ids;
 }
 public bool CanMove(nint h){
  var view=views.OfWindow(h);
  return view!=null&&!pins.Pinned(view)&&desktops.Movable(view);
 }
 public Guid Create()=>desktops.Add().Id();
 public void Move(nint h,Guid dest){
   var view=views.OfWindow(h);
   if(view==null||pins.Pinned(view)||!desktops.Movable(view))throw new InvalidOperationException("窗口不允许移动");
   desktops.Move(view,desktops.Find(dest));
 }
 public void Switch(Guid dest){if(Current!=dest)desktops.Switch(desktops.Find(dest));}
 public string Describe(Guid id){
  var ar=views.All();int raw=0,here=0,normal=0,unknown=0,both=0;
  var d=desktops.Find(id);
  for(int i=0;i<ar.Count();i++){
   try{
    var v=(IView)ar.Item(i,typeof(IView).GUID);
    if(v.OwnerId()==id)raw++;
    if(d.Visible(v)&&!pins.Pinned(v))here++;
    if(Locate(v.Hwnd())==id)normal++;
   }catch{unknown++;}
  }
  int unmapped=0;
  EnumWindows((h,l)=>{if(!IsWindowVisible(h))return true;try{if(Locate(h)==id)both++;}catch{unmapped++;}return true;},0);
  return $"assigned={raw} total={ar.Count()} visible={here} located={normal} unknown={unknown} windows={both} unmapped={unmapped}";
 }
 public bool Occupied(Guid id){
   var ar=views.All();var count=ar.Count();
   for(int i=0;i<count;i++){
     var app=(IView)ar.Item(i,typeof(IView).GUID);
     if(app.OwnerId()==id)return true;
   }
   bool busy=false;
   bool complete=EnumWindows((h,lp)=>{
     if(!IsWindowVisible(h))return true;
     try{if(Locate(h)==id){busy=true;return false;}}catch(COMException){}
     return true;
   },0);
   return busy||!complete;
 }
 public bool RemoveEmpty(Guid created,Guid fallback){
   if(created==Guid.Empty||created==fallback||Current==created)return false;
   var ids=List();
   if(!ids.Contains(created)||!ids.Contains(fallback)||Occupied(created))return false;
   desktops.Delete(desktops.Find(created),desktops.Find(fallback));return true;
 }
}
