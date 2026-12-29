partial class Tools {
 // Keep high-resolution wheel deltas until a whole notch arrives. Direction
 // changes discard the previous fraction, including smooth-scroll tails.
 sealed class StackCursor {
  int pending;
  public int Index {get;private set;}=-1;
  public void Reset(){Index=-1;pending=0;}
  public bool Scroll(int delta,int count){
   if(count<=0||delta==0)return false;
   if(Math.Sign(pending)!=Math.Sign(delta))pending=0;
   pending+=delta;
   int steps=pending/120;pending%=120;
   if(steps==0)return false;
   int start=Index>=0?Index:steps>0?-1:0;
   int next=((start+steps)%count+count)%count;
   if(next==Index)return false;
   Index=next;return true;
  }
 }

 // Desktop layers cannot take keyboard focus. Route the two native wheel axes
 // only on the strip HWND, never through a new system-wide hook.
 nint StackWheel(nint hwnd,int message,nint wp,nint lp,ref bool handled){
  if(message is not (0x20A or 0x20E)||dockStacks?.RootVisual is not Canvas strip||
     (wp&0xffff)!=0||Down(18)||Down(91)||Down(92))return 0;
  var point=new Drawing.Point((short)lp,(short)(lp>>16));
  if(WindowFromPoint(point)!=hwnd)return 0;
  var local=strip.PointFromScreen(new Point(point.X,point.Y));
  if(local.Y<0||local.Y>=strip.Height)return 0;
  int row=(int)(local.Y/rowH);
  if(row>=strip.Children.Count||strip.Children[row] is not Border cell||
     cell.Tag is not Action<int> scroll||local.X<0||local.X>=cell.Width||
     local.Y-row*rowH>=cell.Height)return 0;
  int delta=(short)(wp>>16);
  handled=true;
  scroll(message==0x20A?-delta:delta);
  return 0;
 }

 static void WireStackPeek(Border cell,Canvas art,FrameworkElement icon,Border badge,
     TextBlock count,TextBlock label,List<DeskEntry> entries,StackCursor peek){
  string category=label.Text;
  var hint=cell.ToolTip;
  var frame=new Border{Width=54,Height=54,Visibility=Visibility.Collapsed};
  Canvas.SetLeft(frame,21);Canvas.SetTop(frame,4);art.Children.Insert(1,frame);
  void Browse(int delta){
   if(cell.IsMouseCaptured||!peek.Scroll(delta,entries.Count))return;
   var entry=entries[peek.Index];
   var thumb=DeskIcon(entry,44);
   thumb.VerticalAlignment=VerticalAlignment.Center;
   thumb.HorizontalAlignment=HorizontalAlignment.Center;
   icon.Visibility=Visibility.Hidden;
   frame.Child=thumb;frame.Visibility=Visibility.Visible;
   label.Text=entry.Title;
   count.Text=$"{peek.Index+1}/{entries.Count}";
   Canvas.SetLeft(badge,double.NaN);Canvas.SetRight(badge,1);
   cell.ToolTip=$"{entry.Title}\n单击展开并定位";
   if(!MotionEnabled)return;
   var slide=new TranslateTransform();
   thumb.RenderTransform=slide;
   slide.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(
    Math.Sign(delta)*9,0,TimeSpan.FromMilliseconds(145)){
    EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
  }
  cell.Tag=(Action<int>)Browse;
  cell.MouseLeave+=(_,_)=>{
   bool preview=peek.Index>=0;peek.Reset();
   if(!preview)return;
   frame.Visibility=Visibility.Collapsed;frame.Child=null;
   icon.Visibility=Visibility.Visible;
   label.Text=category;count.Text=entries.Count.ToString();
   Canvas.SetRight(badge,double.NaN);Canvas.SetLeft(badge,64);
   cell.ToolTip=hint;
  };
 }
}
