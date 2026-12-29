using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using Windows.Media.Core;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;
using Windows.Storage;
using RectI=System.Drawing.Rectangle;
partial class Tools {
 [DllImport("user32")] static extern nint MonitorFromPoint(Drawing.Point p,uint flags);
 [DllImport("d3d11")] static extern int CreateDirect3D11SurfaceFromDXGISurface(nint surface,out nint result);
 // A frame-pool surface is owned by Windows and can be recycled as soon as
 // the frame closes. Give the encoder an independent texture of just the selection.
 static class VideoTexture {
  [StructLayout(LayoutKind.Sequential)] struct Desc {
   public uint width,height,mips,array,format,count,quality,usage,bind,cpu,misc;
  }
  [StructLayout(LayoutKind.Sequential)] struct Region {public uint left,top,front,right,bottom,back;}
  [UnmanagedFunctionPointer(CallingConvention.StdCall)]delegate int Query(nint self,ref Guid iid,out nint output);
  [UnmanagedFunctionPointer(CallingConvention.StdCall)]delegate void Get(nint self,out nint output);
  [UnmanagedFunctionPointer(CallingConvention.StdCall)]delegate int Create(nint self,ref Desc d,nint init,out nint output);
  [UnmanagedFunctionPointer(CallingConvention.StdCall)]delegate void Copy(nint self,nint dest,uint sub,uint x,uint y,uint z,nint input,uint srcSub,ref Region box);
  [UnmanagedFunctionPointer(CallingConvention.StdCall)]delegate int Protect(nint self,int on);
  static T Method<T>(nint obj,int offset) where T:Delegate=>Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(obj),offset*IntPtr.Size));
  static nint QI(nint ptr,string guid){
   Guid iid=new(guid);Marshal.ThrowExceptionForHR(Marshal.QueryInterface(ptr,in iid,out var obj));return obj;
  }
  public static IDirect3DSurface Extract(IDirect3DSurface surface,RectI crop){
   var desc=surface.Description;
   if(crop.Left<0||crop.Top<0||crop.Right>desc.Width||crop.Bottom>desc.Height||desc.Format!=DirectXPixelFormat.B8G8R8A8UIntNormalized)throw new InvalidOperationException("capture bounds");
   nint view=0,access=0,input=0,device=0,ctx=0,mt=0,output=0,dxgi=0,result=0;
   try{
    view=WinRT.MarshalInterface<IDirect3DSurface>.FromManaged(surface);
    access=QI(view,"A9B3D012-3DF2-4EE3-B8D1-8695F457D3C1");
    Guid tex=new("6F15AAF2-D208-4E89-9AB4-489535D34F9C");
    Marshal.ThrowExceptionForHR(Method<Query>(access,3)(access,ref tex,out input));
    Method<Get>(input,3)(input,out device); // ID3D11DeviceChild::GetDevice
    Method<Get>(device,40)(device,out ctx); // ID3D11Device::GetImmediateContext
    mt=QI(ctx,"9B7E4E00-342C-4106-A19F-4F2704F689F0");
    Method<Protect>(mt,5)(mt,1); // ID3D11Multithread::SetMultithreadProtected
    var d=new Desc{width=(uint)crop.Width,height=(uint)crop.Height,mips=1,array=1,format=(uint)desc.Format,count=1,bind=0x28};
    Marshal.ThrowExceptionForHR(Method<Create>(device,5)(device,ref d,0,out output)); // CreateTexture2D
    var box=new Region{left=(uint)crop.Left,top=(uint)crop.Top,right=(uint)crop.Right,bottom=(uint)crop.Bottom,back=1};
    Method<Copy>(ctx,46)(ctx,output,0,0,0,0,input,0,ref box); // CopySubresourceRegion
    dxgi=QI(output,"CAFCB56C-6AC3-4889-BF47-9E23BBD260EC");
    Marshal.ThrowExceptionForHR(CreateDirect3D11SurfaceFromDXGISurface(dxgi,out result));
    return WinRT.MarshalInterface<IDirect3DSurface>.FromAbi(result);
   }finally{
    foreach(var p in new[]{result,dxgi,output,mt,ctx,device,input,access,view})if(p!=0)Marshal.Release(p);
   }
  }
 }
 // The current frame may be referenced by several samples while the screen
 // is still. Release its GPU allocation when both the source and encoder finish.
 sealed class MovieFrame(IDirect3DSurface surface){
  int refs=1;
  public void Release(){if(Interlocked.Decrement(ref refs)==0)surface.Dispose();}
  void FreeSample(MediaStreamSample sample,object args){
   sample.Processed-=FreeSample;Release();
  }
  public MediaStreamSample Make(TimeSpan time,TimeSpan duration){
   var sample=MediaStreamSample.CreateFromDirect3D11Surface(surface,time);
   sample.Duration=duration;
   Interlocked.Increment(ref refs);sample.Processed+=FreeSample;
   return sample;
  }
 }
 static async Task EncodeMovie(GraphicsCaptureItem item,RectI crop,string output,CancellationToken cancel,Action started,bool mouse){
  var size=item.Size;
  if(crop.Width<32||crop.Height<32||crop.Right>size.Width||crop.Bottom>size.Height||crop.X<0||crop.Y<0||
      (crop.Width|crop.Height)%2!=0)throw new ArgumentException("region");
  using var device=ShotDevice();
  using var pool=Direct3D11CaptureFramePool.CreateFreeThreaded(device,DirectXPixelFormat.B8G8R8A8UIntNormalized,2,size);
  using var session=pool.CreateCaptureSession(item);
  session.IsCursorCaptureEnabled=mouse;
  const int fps=30;
  uint width=(uint)crop.Width,height=(uint)crop.Height;
  var input=VideoEncodingProperties.CreateUncompressed(MediaEncodingSubtypes.Bgra8,width,height);
  input.FrameRate.Numerator=fps;input.FrameRate.Denominator=1;
  var stream=new MediaStreamSource(new VideoStreamDescriptor(input)){BufferTime=TimeSpan.Zero,IsLive=true};
  var profile=MediaEncodingProfile.CreateMp4(VideoEncodingQuality.HD1080p);profile.Audio=null;
  var video=profile.Video;video.Width=width;video.Height=height;
  video.FrameRate.Numerator=fps;video.FrameRate.Denominator=1;
  video.Bitrate=(uint)Math.Clamp(5L*width*height,1250000L,36000000L);
  var transcoder=new MediaTranscoder{HardwareAccelerationEnabled=true};
  var file=await StorageFile.GetFileFromPathAsync(output);
  using var sink=await file.OpenAsync(FileAccessMode.ReadWrite);
  var gate=new object();Exception failed=null;
  var clock=new Stopwatch();TimeSpan next=TimeSpan.Zero,step=TimeSpan.FromSeconds(1d/fps);
  MovieFrame latest=null;
  using var finish=CancellationTokenSource.CreateLinkedTokenSource(cancel);
  using var ready=new ManualResetEventSlim();
  void OnClosed(GraphicsCaptureItem sender,object args){try{finish.Cancel();}catch(ObjectDisposedException){}}
  item.Closed+=OnClosed;
  pool.FrameArrived+=(_,_)=>{try{ready.Set();}catch(ObjectDisposedException){}};
  stream.Starting+=(_,e)=>e.Request.SetActualStartPosition(TimeSpan.Zero);
  void Pull(MediaStreamSource sender,MediaStreamSourceSampleRequestedEventArgs args){
   lock(gate){
    try{
     var delay=next-clock.Elapsed;
     if(delay>TimeSpan.Zero)finish.Token.WaitHandle.WaitOne((int)Math.Ceiling(delay.TotalMilliseconds));
     if(finish.IsCancellationRequested)return;
     using var frame=pool.TryGetNextFrame();
     if(frame!=null){
      if(frame.ContentSize.Width!=size.Width||frame.ContentSize.Height!=size.Height){finish.Cancel();return;}
      var fresh=VideoTexture.Extract(frame.Surface,crop);
      latest?.Release();latest=new MovieFrame(fresh);
     }
     if(latest==null)throw new InvalidOperationException("no first frame");
     bool first=!clock.IsRunning;
     var position=first?TimeSpan.Zero:clock.Elapsed;
     args.Request.Sample=latest.Make(position,step);
     if(first){clock.Start();started();}
     next=position-next<step?next+step:position+step;
    }catch(Exception e){failed=e;finish.Cancel();}
   }
  }
  stream.SampleRequested+=Pull;
  try{
   var plan=await transcoder.PrepareMediaStreamSourceTranscodeAsync(stream,sink,profile);
   if(!plan.CanTranscode)throw new InvalidOperationException(plan.FailureReason.ToString());
   if(cancel.IsCancellationRequested)return;
   session.StartCapture();
   if(!ready.Wait(3500,finish.Token))throw new TimeoutException("capture");
   await plan.TranscodeAsync();
   if(failed!=null)throw new InvalidOperationException("encoder",failed);
   if(!clock.IsRunning)throw new InvalidOperationException("empty video");
  }finally{
   finish.Cancel();stream.SampleRequested-=Pull;item.Closed-=OnClosed;
   lock(gate){latest?.Release();latest=null;}
  }
 }
}
