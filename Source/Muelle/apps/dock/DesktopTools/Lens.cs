partial class Tools {
 // Refract the area behind each tile. One in-memory backdrop per opening;
 // a change of tile geometry, not a frame timer, triggers an update.
 sealed class Backdrop {
  readonly byte[] pixels,detail;
  readonly int width,height,smallW,smallH;
  const int Block=5;
  public readonly double Scale;
  public Backdrop(BitmapSource frame,double scale){
   Scale=scale;
   width=frame.PixelWidth;height=frame.PixelHeight;
   pixels=new byte[width*height*4];frame.CopyPixels(pixels,width*4,0);
   smallW=(width+Block-1)/Block;smallH=(height+Block-1)/Block;
   detail=new byte[smallW*smallH*3];
   for(int sy=0;sy<smallH;sy++)for(int sx=0;sx<smallW;sx++){
    int r=0,g=0,b=0,n=0;
    for(int y=sy*Block;y<Math.Min((sy+1)*Block,height);y++)for(int x=sx*Block;x<Math.Min((sx+1)*Block,width);x++){
     int i=(y*width+x)*4;r+=pixels[i+2];g+=pixels[i+1];b+=pixels[i];n++;
    }
    int idx=(sy*smallW+sx)*3;
    detail[idx]=(byte)(b/n);detail[idx+1]=(byte)(g/n);detail[idx+2]=(byte)(r/n);
   }
  }
  double Sample(double x,double y,int channel){
   x=Math.Clamp((x+0.5)/Block-0.5,0,smallW-1);y=Math.Clamp((y+0.5)/Block-0.5,0,smallH-1);
   int x0=(int)x,y0=(int)y,x1=Math.Min(x0+1,smallW-1),y1=Math.Min(y0+1,smallH-1);
   double dx=x-x0,dy=y-y0;
   double p=detail[(y0*smallW+x0)*3+channel]*(1-dx)+detail[(y0*smallW+x1)*3+channel]*dx;
   double q=detail[(y1*smallW+x0)*3+channel]*(1-dx)+detail[(y1*smallW+x1)*3+channel]*dx;
   return p*(1-dy)+q*dy;
  }
  public bool Dark(Rect box){
   double l=0;
   for(int y=0;y<5;y++)for(int x=0;x<9;x++){
    double u=(box.X+box.Width*(x+.5)/9)*Scale,v=(box.Y+box.Height*(y+.5)/5)*Scale;
    l+=.0722*Sample(u,v,0)+.7152*Sample(u,v,1)+.2126*Sample(u,v,2);
   }
   return l/45<153;
  }
  public BitmapSource Bend(Rect box,double corner,bool dark=false,bool panel=false){
   int w=Math.Clamp((int)Math.Round(box.Width),2,850),h=Math.Clamp((int)Math.Round(box.Height),2,1300);
   var data=new byte[w*h*4];
   double radius=Math.Min(corner,Math.Min(w,h)*.5);
   for(int y=0;y<h;y++)for(int x=0;x<w;x++){
    double dx=x+.5-w*.5,dy=y+.5-h*.5;
    double ax=Math.Abs(dx)-w*.5+radius,ay=Math.Abs(dy)-h*.5+radius;
    double nx=Math.Max(ax,0),ny=Math.Max(ay,0);
    double len=Math.Sqrt(nx*nx+ny*ny);
    double depth=Math.Max(0,radius-len-Math.Min(Math.Max(ax,ay),0));
    if(len>.001){nx/=len;ny/=len;}else{nx=ax>=ay?1:0;ny=1-nx;}
    nx*=Math.Sign(dx);ny*=Math.Sign(dy);
    double edge=Math.Max(0,1-depth/12);
    double bend=edge*edge*(11+2*edge);
    double sx=(box.X+x+.5-nx*bend-dx*.013)*Scale;
    double sy=(box.Y+y+.5-ny*bend-dy*.013)*Scale;
    int k=(Math.Clamp((int)sy,0,height-1)*width+Math.Clamp((int)sx,0,width-1))*4;
    double incidence=nx*.59+ny*.81;
    double light=edge*(incidence*26-10)+Math.Max(0,1-depth/2.4)*(49-incidence*71);
    double clarity=panel?.18+.72*edge:.10+.81*edge;
    // Lift dark regions under text, retaining the hue of lighter backgrounds.
    double b=Sample(sx,sy,0),g=Sample(sx,sy,1),r=Sample(sx,sy,2);
    double luma=.0722*b+.7152*g+.2126*r;
    double lift=luma<146?(146-luma)/(245-luma):0;
    double whiteMix=panel?(.01+.85*lift)*(1-edge):(.025+.92*lift)*(1-.90*edge);
    // Keep shadows dark in the night palette. Roll off bright highlights under white type.
    double gain=dark?Math.Min(1,104/Math.Max(1,luma)):1;
    int i=(y*w+x)*4;
    for(int ch=0;ch<3;ch++){
     double blurred=ch==0?b:ch==1?g:r;
     double value=(luma+1.22*(blurred-luma))*(1-clarity)+pixels[k+ch]*clarity;
     double reflection=ch==0?248:ch==1?241:235;
     if(dark){
      double tint=ch==0?16:ch==1?7:3;
      value=value*(gain+(1-gain)*edge)*.89+tint;
     }else value=value*(1-whiteMix)+reflection*whiteMix;
     data[i+ch]=(byte)Math.Clamp(value+light,0,255);
    }
    data[i+3]=255;
   }
   var image=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,data,w*4);image.Freeze();return image;
  }
 }
 sealed class LensFace {
  public Rect Box=Rect.Empty;
  public Border Face,Inner;
  public bool Night;
  static readonly Brush nightGlass=Wash(67,(0,"#2DDAEAFF"),(.16,"#0E8BBAFF"),(.59,"#10001230"),(1,"#26031B40"));
  static readonly System.Runtime.CompilerServices.ConditionalWeakTable<TextBlock,Brush> originals=new();
  public void Contrast(bool dark){
   Night=dark;
   if(Inner.Background!=crystal&&Inner.Background!=nightGlass)return;
   Inner.Background=dark?nightGlass:crystal;
   void Paint(DependencyObject node){
    if(node is Border card&&(card.Background==glassCard||card.Background==darkCard))
     card.Background=dark?darkCard:glassCard;
    if(node is ButtonBase btn&&btn.Background!=Brushes.Transparent){
     if(btn.Background!=glassAction&&btn.Background!=darkAction)return;
     btn.Background=dark?darkAction:glassAction;
    }
    if(node is Canvas)return;
    if(node is TextBlock t){
     if(t.Foreground==null)return;
     var original=originals.GetValue(t,x=>x.Foreground);
     if(original==ink||original==second||original==muted||original==blue)
      t.Foreground=dark?(original==blue?B("#A5DCFF"):white):original;
     else if(original is SolidColorBrush accent){
      var tone=accent.Color.ToString() switch{
       "#FF087866" or "#FF09806F"=>"#94FFDE",
       "#FF1677D4"=>"#A5DCFF",
       "#FF8057BE"=>"#E7CAFF",
       _=>null
      };
      if(tone!=null)t.Foreground=dark?B(tone):original;
     }
     return;
    }
    foreach(var child in LogicalTreeHelper.GetChildren(node))if(child is DependencyObject d)Paint(d);
   }
   Paint(Inner);
  }
  public double Radius;
 }
 static IEnumerable<LensFace> FacesFromParent(DependencyObject node){
  for(var parent=LogicalTreeHelper.GetParent(node);parent!=null;parent=LogicalTreeHelper.GetParent(parent))
   if(parent is Border {Tag:LensFace lens}){yield return lens;yield break;}
 }
 static IEnumerable<LensFace> Faces(DependencyObject node){
  if(node is Border {Tag:LensFace lens}){yield return lens;yield break;}
  foreach(var child in LogicalTreeHelper.GetChildren(node))
   if(child is DependencyObject d)foreach(var l in Faces(d))yield return l;
 }
 static async Task<int> Refract(FrameworkElement root,Backdrop backdrop,Func<bool> cancelled=null){
  var items=new List<(LensFace lens,Rect box)>();
  foreach(var lens in Faces(root)){
   var face=lens.Face;
   if(face.ActualWidth<1||face.ActualHeight<1)continue;
   var box=new Rect(face.TranslatePoint(new(0,0),root),face.RenderSize);
   if(box.Bottom<0||box.Top>root.ActualHeight)continue;
   if(box==lens.Box){if(lens.Night)lens.Contrast(true);continue;}
   lens.Box=box;items.Add((lens,box));
  }
  if(items.Count==0)return 0;
  var frames=await Task.Run(()=>items.Select(it=>{
   bool dark=backdrop.Dark(it.box);
   return (picture:backdrop.Bend(it.box,it.lens.Radius,dark,true),dark);
  }).ToArray());
  if(cancelled?.Invoke()==true)return 0;
  for(int i=0;i<items.Count;i++){
   var (lens,box)=items[i];
   if(lens.Box!=box)continue;
   bool first=lens.Face.Background is not ImageBrush;
   lens.Contrast(frames[i].dark);
   var fill=new ImageBrush(frames[i].picture){Stretch=Stretch.Fill,Opacity=.88};fill.Freeze();lens.Face.Background=fill;
   if(first&&!lens.Night&&cancelled!=null&&MotionEnabled){
    var veil=new Border{Background=B("#BFD8E6F4"),CornerRadius=lens.Face.CornerRadius,IsHitTestVisible=false};
    lens.Face.Child=veil;
    var fade=new DoubleAnimation(1,0,TimeSpan.FromMilliseconds(125));
    fade.Completed+=(_,_)=>{if(lens.Face.Child==veil)lens.Face.Child=null;};
    veil.BeginAnimation(UIElement.OpacityProperty,fade);
   }
  }
  return frames.Length;
 }
 static Action FollowGlass(Window w,FrameworkElement root,ScrollViewer scroller,Backdrop layer){
  bool closed=false,working=false,dirty=true;
  var deferred=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(40)};
  async void Paint(){
   deferred.Stop();
   if(closed||working||!dirty)return;
   dirty=false;working=true;
   try{await Refract(root,layer,()=>closed);}catch{}finally{working=false;if(!closed&&dirty)deferred.Start();}
  }
  void Queue(){
   if(closed)return;
   dirty=true;if(!working&&!deferred.IsEnabled)deferred.Start();
  }
  void Scrolled(object sender,ScrollChangedEventArgs e)=>Queue();
  void Resized(object sender,SizeChangedEventArgs e)=>Queue();
  w.Tag=(Action)Queue;
  deferred.Tick+=(_,_)=>Paint();
  scroller.ScrollChanged+=Scrolled;
  root.SizeChanged+=Resized;
  Queue();
  return ()=>{
   closed=true;w.Tag=null;deferred.Stop();
   scroller.ScrollChanged-=Scrolled;root.SizeChanged-=Resized;
   foreach(var lens in Faces(root)){
    lens.Contrast(false);lens.Box=Rect.Empty;lens.Face.Child=null;lens.Face.Background=B("#BFD8E6F4");
   }
  };
 }
}
