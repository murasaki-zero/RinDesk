partial class Tools {
 // Category art stays independent of the first file's thumbnail or shell cache.
 static readonly Dictionary<string,ImageSource> stackImages=new();
 static ImageSource LoadStackArt(string name){
  var file=name switch{
   "应用与快捷方式"=>"Apps",
   "文稿"=>"TextEdit",
   "图片"=>"Photos",
   "其他文件"=>"Finder",
   "系统"=>"System Settings",
   _=>null
  };
  if(file!=null){
   try{
    using var stream=File.OpenRead(Path.Combine(Home,"StackIcons",file+".png"));
    var png=new BitmapImage();
    png.BeginInit();
    png.CacheOption=BitmapCacheOption.OnLoad;
    png.DecodePixelWidth=256;
    png.StreamSource=stream;
    png.EndInit();
    return png;
   }catch(Exception e) when(e is IOException or UnauthorizedAccessException or NotSupportedException or FileFormatException or ArgumentException or COMException){
    // A missing or damaged local override must not disable desktop stacks.
   }
  }
  return MakeStackArt(name);
 }
 static FrameworkElement StackArt(string name,double size){
  if(!stackImages.TryGetValue(name,out var drawing)){
   drawing=LoadStackArt(name);
   drawing.Freeze();
   stackImages[name]=drawing;
  }
  if(drawing is BitmapSource){
   // Account for the transparent margins in the Mac exports without changing layout.
   const double scale=66.0/54.0;
   var icon=new Image{Source=drawing,Width=size,Height=size,Stretch=Stretch.Uniform,
    RenderTransformOrigin=new Point(.5,.5),RenderTransform=new ScaleTransform(scale,scale)};
   RenderOptions.SetBitmapScalingMode(icon,BitmapScalingMode.HighQuality);
   return icon;
  }
  return new Image{Source=drawing,Width=size,Height=size,Stretch=Stretch.Uniform,
    Effect=new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=4,ShadowDepth=1.6,Direction=270,Opacity=.36,Color=Color.FromRgb(2,15,48)}};
 }
 static DrawingImage MakeStackArt(string kind){
  var image=new DrawingGroup();
  using var c=image.Open();
  c.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,100,100));
  LinearGradientBrush Grad(params string[] stops){
   var g=new LinearGradientBrush{StartPoint=new(.5,0),EndPoint=new(.5,1)};
   for(int i=0;i<stops.Length;i++)g.GradientStops.Add(new(((SolidColorBrush)B(stops[i])).Color,(double)i/(stops.Length-1)));
   return g;
  }
  Pen Stroke(Brush b,double s)=>new(b,s){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
  void Shape(string data,Brush b,Brush rim=null,double w=1)=>c.DrawGeometry(b,rim==null?null:Stroke(rim,w),Geometry.Parse(data));
  void Circle(double r,Brush fill,Brush edge=null,double w=1)=>c.DrawEllipse(fill,edge==null?null:Stroke(edge,w),new(50,50),r,r);
  void Line(double x,double y,double x2,double y2,Brush b,double w)=>c.DrawLine(Stroke(b,w),new(x,y),new(x2,y2));
  const string shell="M50 3 C73 3 82 3 90 11 C97 19 97 29 97 50 C97 72 97 81 89 89 C81 97 71 97 50 97 C29 97 19 97 11 89 C3 81 3 71 3 50 C3 29 3 19 11 11 C19 3 29 3 50 3Z";
  var frost=Grad("#FFFFFFFF","#F7FFFFFF","#CCF9FFFF");
  var glint=Grad("#FEFFFFFF","#47FFFFFF","#15FFFFFF","#AFFFFFFF");
  if(kind=="文件夹"){
   Shape("M3 26 Q3 13 15 13 H33 C42 13 43 22 52 22 H86 Q97 22 97 33 V75 Q97 86 86 86 H14 Q3 86 3 75Z",Grad("#99E6FF","#1590EE","#0773D7"),glint,1.8);
   c.DrawRoundedRectangle(Grad("#FEFFFF","#CEEEFF"),Stroke(B("#BBE8FF"),1),new Rect(8,27,84,46),6,6);
   c.DrawRoundedRectangle(Grad("#CEEFFF","#9DDFFF","#5EBFF9","#2396ED"),Stroke(B("#539BDA"),1),new Rect(2,31,96,57),9,9);
   c.DrawRoundedRectangle(Grad("#2CFFFFFF","#0447A8FC"),Stroke(glint,1.6),new Rect(3,32,94,55),8,8);
   Shape("M5 41 Q5 34 12 34 H88 Q95 34 95 41 V45 Q87 36 54 36 Q18 36 5 45 Z",Grad("#9CFFFFFF","#02FFFFFF"));
   return new DrawingImage(image);
  }
  var tint=kind switch{
   "应用与快捷方式"=>Grad("#55D5FF","#1897FB","#0066EC","#0047D7"),
   "文稿"=>Grad("#FFDA55","#FFA51D","#FF7913","#F8520C"),
   "图片"=>Grad("#FFFFFF","#FFFFFF","#F4F6FE"),
   "影音"=>Grad("#BA60FF","#942CEB","#5418C7"),
   "压缩包"=>Grad("#FFE686","#FFBB2B","#F78A09"),
   "系统"=>Grad("#EEF0F4","#B9C0C8","#8B929E"),
   _=>Grad("#92A2FF","#6665FA","#543ADC")
  };
  Shape(shell,tint,B("#49062753"),1.7);
  c.PushClip(Geometry.Parse(shell));
  Shape("M2 5 H98 V46 C75 22 39 71 1 48Z",Grad("#52FFFFFF","#03FFFFFF"));
  switch(kind){
   case "应用与快捷方式":{
    void Rod(double x1,double y1,double x2,double y2){
     Line(x1,y1+2,x2,y2+2,B("#4313479B"),10.2);
     Line(x1,y1,x2,y2,frost,10);
     Line(x1,y1-1.6,x2,y2-1.6,B("#D9FFFFFF"),5.5);
    }
    Rod(55.4,24.5,34,60); Rod(27,71,24.5,75.2);
    Rod(21,61,54.5,61);Rod(68.6,61,79,61);
    Rod(44.6,24.5,75.4,75.2);
    break;
   }
   case "文稿":{
    for(int i=0;i<3;i++)Line(24,36+i*11,46-i*5,36+i*11,B("#ECFFFFFF"),4.8);
    Line(24,73,70,73,B("#DFFFFFFF"),4.6);
    c.PushTransform(new RotateTransform(40,59,44));
    c.DrawRoundedRectangle(B("#39A73B00"),null,new Rect(53,13,15,53),5,5);
    c.DrawRoundedRectangle(frost,null,new Rect(51,11,15,52),5,5);
    Line(52,20,65,20,B("#FAB442"),2.8);
    Shape("M51 59 L66 59 L60 73 Q58.5 76 57 73 Z",frost);
    Line(52,62,65,62,B("#FD9517"),2.2);
    Line(55,25,55,57,white,3);c.Pop();break;
   }
   case "图片":{
    string[] petals={"FFAE05","F87816","FD4657","DA4692","7861D4","329CF5","27B99E","A5CB30"};
    for(int i=0;i<8;i++){
     c.PushTransform(new RotateTransform(i*45,50,50));
     var hue=petals[i];
     c.DrawRoundedRectangle(Grad("#F6"+hue,"#DC"+hue,"#99"+hue),Stroke(B("#73FFFFFF"),.8),new Rect(38.6,11,22.8,35.6),11.4,11.4);
     Shape("M40 23 A10 10 0 0 1 60 23 Q50 6 40 23",Grad("#69FFFFFF","#00FFFFFF"));
     c.Pop();
    }
    break;
   }
   case "系统":{
    var steel=Grad("#FFFFFF","#C7CED6","#F3F5F7","#90969E");
    Circle(40,B("#57606C"),B("#DBFFFFFF"),2);
    Circle(37,Grad("#0F1420","#343A43"),B("#777F88"),2.4);
    for(int i=0;i<36;i++){
     c.PushTransform(new RotateTransform(i*10,50,50));
     Line(50,15.5,50,21,B("#BEC6CD"),2.4);
     c.Pop();
    }
    Circle(28,Grad("#2C3037","#52565D"),steel,4.5);
    for(int i=0;i<9;i++){
     c.PushTransform(new RotateTransform(i*40,50,50));
     Shape("M46 22 H54 L53 36 L47 36 Z",steel);
     c.Pop();
    }
    Circle(15,Grad("#818891","#B4BBC1"),steel,4.4);
    Circle(10,Grad("#14161D","#50555D"),B("#333C43"),2);
    break;
   }
   case "压缩包":{
    Line(50,5,50,58,B("#40AE5600"),17);
    for(int i=0;i<9;i++){double x=i%2==0?45:51;Line(x,9+5*i,x+4,9+5*i,white,3.2);}
    c.DrawRoundedRectangle(frost,null,new Rect(37,49,26,32),7,7);
    Line(46,72,54,72,B("#FF9F1B"),5);
    break;
   }
   case "影音":{
    Circle(34,B("#25FBFEFF"),glint,2);
    Shape("M39 30 Q39 24 45 28 L74 46 Q80 50 74 54 L45 72 Q39 76 39 70 Z",frost,white,1.3);
    break;
   }
   default:{
    Shape("M17 42 L25 28 Q27 24 32 24 H68 Q73 24 75 28 L83 42",B("#62FFFFFF"),B("#BFFFFFFF"),2);
    Shape("M17 45 Q17 41 22 41 H78 Q83 41 83 45 V69 Q83 77 75 77 H25 Q17 77 17 69 Z",frost,white,1.3);
    foreach(int x in new[]{36,50,64})c.DrawEllipse(B("#6855E5"),null,new(x,59),4,4);break;
   }
  }
  c.Pop();
  Shape(shell,null,glint,1.65);
  Shape("M10 24 Q12 10 28 8 C42 7 58 7 74 8 Q88 10 90 24 C84 9 69 11 50 10 C31 11 15 9 10 24",Grad("#75FFFFFF","#06FFFFFF"));
  return new DrawingImage(image);
 }
}
