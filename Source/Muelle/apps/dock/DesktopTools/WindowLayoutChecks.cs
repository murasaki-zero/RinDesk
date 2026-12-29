using RectI=System.Drawing.Rectangle;
partial class Tools {
 [DllImport("user32")]static extern bool EnableWindow(nint hwnd,bool enabled);
 static void CheckLayoutMath(List<string> result){
  var sample=new RectI(-2400,0,800,600);
  var work=new RectI(-2560,-160,2559,1401);
  RectI At(LayoutChoice c)=>TileBounds(c,work,sample,144);
  var left=At(LayoutChoice.Left);var right=At(LayoutChoice.Right);
  var top=At(LayoutChoice.Top);var bottom=At(LayoutChoice.Bottom);
  if(left.X!=work.Left+12||right.Right!=work.Right-12||right.Left-left.Right!=12||
     top.Y!=work.Top+12||bottom.Bottom!=work.Bottom-12||bottom.Y-top.Bottom!=12||
     At(LayoutChoice.TopRight)!=RectI.Intersect(top,right)||At(LayoutChoice.TopLeft)!=RectI.Intersect(top,left)||
     At(LayoutChoice.BottomRight)!=RectI.Intersect(bottom,right)||At(LayoutChoice.BottomLeft)!=RectI.Intersect(bottom,left))
     throw new Exception("odd display quarter tiles");
  if(!work.Contains(At(LayoutChoice.Fill))||At(LayoutChoice.Center).Size!=sample.Size)
   throw new Exception("work area or centered size");
  var a=new OutputInfo("A",work,work,144,false);
  var b=new OutputInfo("B",new(0,0,1920,1080),new(0,28,1920,981),96,true);
  var target=MoveBounds(sample,a,b);
  if(!b.Work.Contains(target)||target.Width!=533||target.Height!=400||!SameFrame(sample,MoveBounds(target,b,a)))
   throw new Exception("move across mixed DPI outputs");
  var outer=IncludeResizeBorder(left,new(3,8,130,150),new(11,8,114,142));
  if(outer.Left!=left.Left-8||outer.Width!=left.Width+16||outer.Bottom!=left.Bottom+8)
   throw new Exception("DWM invisible frame");
  result.Add("negative origins, odd sizes, DPI, quarters and DWM frame OK");
 }
 async Task ExerciseLayouts(FrameState frame,OutputInfo other,Func<bool> untouched,List<string> result){
  var from=ReadOutput(Forms.Screen.FromHandle(frame.H));
  var start=BoundsOf(frame.H);
  foreach(var choice in new[]{LayoutChoice.Left,LayoutChoice.BottomRight,LayoutChoice.Center}){
   var goal=TileBounds(choice,from.Work,VisibleFrame(frame.H),from.Dpi);
   if(!await PositionLayout(frame,choice,from,from)||!await Until(()=>SameFrame(VisibleFrame(frame.H),goal),700)||!untouched())
    throw new Exception($"tile {choice} expected {goal} got {VisibleFrame(frame.H)}");
  }
  if(!await PositionLayout(frame,LayoutChoice.Move,from,other)||!untouched()||
    Forms.Screen.FromHandle(frame.H).Bounds!=other.Bounds)throw new Exception("move to second output");
  if(!RestoreLayout(frame)||!await Until(()=>SameFrame(start,BoundsOf(frame.H)))||!untouched())
   throw new Exception("undo cross-display tile");
  result.Add("temporary window tiles, centers, moves and restores without moving its neighbor OK");
  var p=frame.Place;p.show=3;
  if(!SetWindowPlacement(frame.H,ref p)||!await Until(()=>IsZoomed(frame.H),700))throw new Exception("maximize before move");
  await DesktopSlide.NextFrame();
  var maximized=FrameState.Read(frame.H);
  if(!await PositionLayout(maximized,LayoutChoice.Move,from,other)||!IsZoomed(frame.H)||!untouched())
   throw new Exception("maximize lost during display move");
  if(!RestoreLayout(maximized)||!await Until(()=>IsZoomed(frame.H)&&Forms.Screen.FromHandle(frame.H).Bounds==from.Bounds,750))
   throw new Exception("maximized undo on original display");
  p=frame.Place;p.show=4;
  if(!SetWindowPlacement(frame.H,ref p)||!await Until(()=>!IsZoomed(frame.H)&&SameFrame(start,BoundsOf(frame.H)),800)||!untouched())
   throw new Exception("normal placement after maximized move");
  result.Add("maximized move, undo, then unzoom on original display OK");
 }
}
