using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;
partial class Tools {
 [DllImport("d3d11")]static extern int D3D11CreateDevice(nint adapter,int type,nint software,uint flags,nint levels,int count,int sdk,out nint device,out int level,out nint context);
 [DllImport("d3d11")]static extern int CreateDirect3D11DeviceFromDXGIDevice(nint dxgi,out nint graphics);
 [DllImport("combase")]static extern int WindowsCreateString([MarshalAs(UnmanagedType.LPWStr)] string str,int length,out nint handle);
 [DllImport("combase")]static extern int WindowsDeleteString(nint handle);
 [DllImport("combase")]static extern int RoGetActivationFactory(nint name,ref Guid iid,out nint factory);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)]
 delegate int CreateCaptureItem(nint factory,nint hwnd,ref Guid iid,out nint item);
 static GraphicsCaptureItem ForWindow(nint hwnd)=>CaptureItem(hwnd,false);
 static GraphicsCaptureItem CaptureItem(nint hwnd,bool monitor){
  const string name="Windows.Graphics.Capture.GraphicsCaptureItem";
  Guid interop=new("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356"),iid=new("79C3F95B-31F7-4EC2-A464-632EF5D30760");
  nint text=0,factory=0,item=0;
  try{
   Marshal.ThrowExceptionForHR(WindowsCreateString(name,name.Length,out text));
   Marshal.ThrowExceptionForHR(RoGetActivationFactory(text,ref interop,out factory));
   // IGraphicsCaptureItemInterop::CreateForWindow / CreateForMonitor.
   var method=Marshal.GetDelegateForFunctionPointer<CreateCaptureItem>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(factory),(monitor?4:3)*IntPtr.Size));
   Marshal.ThrowExceptionForHR(method(factory,hwnd,ref iid,out item));
   return WinRT.MarshalInterface<GraphicsCaptureItem>.FromAbi(item);
  }finally{
   if(item!=0)Marshal.Release(item);
   if(factory!=0)Marshal.Release(factory);
   if(text!=0)WindowsDeleteString(text);
  }
 }
 static IDirect3DDevice ShotDevice(){
  nint d=0,c=0,g=0,x=0;
  try{
   Marshal.ThrowExceptionForHR(D3D11CreateDevice(0,1,0,0x20,0,0,7,out d,out _,out c));
   Guid iid=new("54EC77FA-1377-44E6-8C32-88FD5F44C84C");
   Marshal.ThrowExceptionForHR(Marshal.QueryInterface(d,in iid,out x));
   Marshal.ThrowExceptionForHR(CreateDirect3D11DeviceFromDXGIDevice(x,out g));
   return WinRT.MarshalInterface<IDirect3DDevice>.FromAbi(g);
  }finally{
   foreach(var p in new[]{g,x,c,d})if(p!=0)Marshal.Release(p);
  }
 }
 // A single frame of the selected HWND, including portions obscured by other apps.
 // Never substitute a desktop crop if a protected window refuses capture.
 static async Task<BitmapSource> WindowPicture(nint hwnd,int pid){
  if(!GraphicsCaptureSession.IsSupported()||!IsWindowVisible(hwnd)||IsIconic(hwnd)||Cloaked(hwnd)||
    GetWindowThreadProcessId(hwnd,out int owner)==0||owner!=pid)throw new InvalidOperationException();
  var item=ForWindow(hwnd);var size=item.Size;
  if(size.Width<2||size.Height<2||(long)size.Width*size.Height>48000000)throw new InvalidOperationException();
  using var device=ShotDevice();
  using var pool=Direct3D11CaptureFramePool.CreateFreeThreaded(device,DirectXPixelFormat.B8G8R8A8UIntNormalized,1,size);
  using var capture=pool.CreateCaptureSession(item);
  capture.IsCursorCaptureEnabled=false;
  var ready=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
  pool.FrameArrived+=(_,_)=>ready.TrySetResult(true);
  capture.StartCapture();
  await ready.Task.WaitAsync(TimeSpan.FromSeconds(2)).ConfigureAwait(false);
  using var frame=pool.TryGetNextFrame();
  if(frame==null||frame.ContentSize.Width!=size.Width||frame.ContentSize.Height!=size.Height)throw new InvalidOperationException();
  using var pic=await SoftwareBitmap.CreateCopyFromSurfaceAsync(frame.Surface);
  var bytes=new byte[checked(pic.PixelWidth*pic.PixelHeight*4)];
  var buffer=new Windows.Storage.Streams.Buffer((uint)bytes.Length);
  pic.CopyToBuffer(buffer);
  using(var reader=DataReader.FromBuffer(buffer))reader.ReadBytes(bytes);
  var result=BitmapSource.Create(pic.PixelWidth,pic.PixelHeight,96,96,PixelFormats.Bgra32,null,bytes,pic.PixelWidth*4);result.Freeze();return result;
 }
}
