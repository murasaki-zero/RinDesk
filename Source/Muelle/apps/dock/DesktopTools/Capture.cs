using Microsoft.Win32;
partial class Tools {
 Window preview;
 [DllImport("gdi32")]static extern bool DeleteObject(nint h);
 void Editor(BitmapSource source){
  var display=Display.WorkingArea;
  double zoom=Math.Min(1,Math.Min(display.Width*.72/source.PixelWidth,display.Height*.69/source.PixelHeight));
  int width=Math.Max(376,(int)(zoom*source.PixelWidth+72));
  var(w,p)=Sheet("截图标注",width,true,true);
  var canvas=new InkCanvas{Width=source.PixelWidth,Height=source.PixelHeight,Background=new ImageBrush(source),UseCustomCursor=true,Cursor=Cursors.Pen};
  canvas.DefaultDrawingAttributes.Color=Color.FromRgb(240,64,50);canvas.DefaultDrawingAttributes.Width=canvas.DefaultDrawingAttributes.Height=4/zoom;
  BitmapSource Edited(){
   var result=new RenderTargetBitmap(source.PixelWidth,source.PixelHeight,96,96,PixelFormats.Pbgra32);
   var v=new DrawingVisual();using(var ctx=v.RenderOpen()){ctx.DrawImage(source,new Rect(0,0,source.PixelWidth,source.PixelHeight));canvas.Strokes.Draw(ctx);}
   result.Render(v);return result;
  }
  void SaveFile(){
   var dialog=new SaveFileDialog{Filter="PNG 图片|*.png",FileName="窗口截图 "+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".png"};
   if(dialog.ShowDialog(w)!=true)return;
   try{var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(Edited()));using var f=File.Create(dialog.FileName);png.Save(f);CloseSheet();}
   catch{Note("保存失败");}
  }
  p.Children.Add(Group(5,Link("红笔",()=>canvas.DefaultDrawingAttributes.Color=Colors.OrangeRed),Link("蓝笔",()=>canvas.DefaultDrawingAttributes.Color=Colors.DodgerBlue),Link("撤销",()=>{if(canvas.Strokes.Count>0)canvas.Strokes.RemoveAt(canvas.Strokes.Count-1);}),Link("复制",()=>{Clipboard.SetImage(Edited());CloseSheet();}),Link("保存",SaveFile)));
  p.Children.Add(new Viewbox{Width=source.PixelWidth*zoom,Height=source.PixelHeight*zoom,Child=canvas});
 }
}

