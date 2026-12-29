using RoundFace=System.Windows.Shapes.Ellipse;
partial class Tools {
 static readonly (string City,string Zone)[] cities={
  ("上海","China Standard Time"),("伦敦","GMT Standard Time"),
  ("纽约","Eastern Standard Time"),("洛杉矶","Pacific Standard Time")};
 sealed class CityClock {
  readonly TimeZoneInfo zone;
  readonly Canvas face=new(){Width=68,Height=68,HorizontalAlignment=HorizontalAlignment.Center};
  readonly RotateTransform hour=new(0,34,34),minute=new(0,34,34),secondHand=new(0,34,34);
  readonly TextBlock digital=Centered("",12,second);
  readonly TextBlock relative=Centered("",10.5,muted);
  bool? night;
  public readonly StackPanel Widget;
  public CityClock(string city,string tz){
   zone=TimeZoneInfo.FindSystemTimeZoneById(tz);
   var label=Centered(city,12.5,ink,true);label.Margin=new(0,7,0,2);
   digital.FontFamily=new FontFamily("Segoe UI Variable Text");digital.FontSize=13.5;
   Widget=Stack(face,label,digital,relative);
  }
  void Dial(bool dark){
   face.Children.Clear();
   var black=B("#142033");Brush fg=dark?white:black;
   var disc=new RoundFace{Width=68,Height=68,
    Fill=dark?Wash(67,(0,"#3D475C"),(.55,"#1D2434"),(1,"#151B2A")):Wash(70,(0,"#FFFFFF"),(.67,"#FCFEFF"),(1,"#EFF4FF")),
    Stroke=dark?B("#667084"):B("#CAD5E0"),StrokeThickness=.8};
   disc.Effect=new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=5,ShadowDepth=1,Opacity=.17,Color=Color.FromRgb(24,38,65)};
   face.Children.Add(disc);
   // Draw once on day/night transitions. Only the hand rotations change on ticks.
   var dial=new DrawingGroup();
   using(var dc=dial.Open()){
    var heavy=new Pen(dark?B("#E7EFFD"):B("#3D4C67"),1);
    var fine=new Pen(dark?B("#7F899D"):B("#9DAAC0"),.62);
    for(int n=0;n<60;n++){
     double a=n*Math.PI/30,x=Math.Sin(a),y=-Math.Cos(a),r=n%5==0?28.25:30.45;
     dc.DrawLine(n%5==0?heavy:fine,new(34+r*x,34+r*y),new(34+31.9*x,34+31.9*y));
    }
    dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,68,68));
   }
   dial.Freeze();
   face.Children.Add(new Image{Source=new DrawingImage(dial),Width=68,Height=68});
   foreach(int n in new[]{12,3,6,9}){
    double a=n*Math.PI/6;
    var t=Centered(n.ToString(),9.5,fg,true);t.Width=16;t.Height=15;
    At(face,t,26+21.5*Math.Sin(a),26-21.5*Math.Cos(a));
   }
   void Hand(double end,double tail,double weight,Brush brush,RotateTransform rot){
    var hand=Seg(34,34+tail,34,34-end,brush,weight);hand.RenderTransform=rot;
    face.Children.Add(hand);
   }
   Hand(15,2,3,fg,hour);Hand(24,3,1.95,fg,minute);
   var red=B("#FF7331");Hand(28,6,1,red,secondHand);
   At(face,new RoundFace{Width=4,Height=4,Fill=red},32,32);
  }
  public DateTime Update(DateTime utc,DateTime shanghai){
   var local=TimeZoneInfo.ConvertTimeFromUtc(utc,zone);
   bool dark=local.Hour<6||local.Hour>=18;
   if(night!=dark){night=dark;Dial(dark);}
   hour.Angle=(local.Hour%12+local.Minute/60d)*30;
   minute.Angle=local.Minute*6+.1*local.Second;
   secondHand.Angle=local.Second*6;
   string time=local.ToString("HH:mm");
   if(digital.Text!=time){
    digital.Text=time;
    var gap=(int)(local-shanghai).TotalHours;
    string day=local.Date<shanghai.Date?"昨天":local.Date>shanghai.Date?"明天":"今天";
    relative.Text=gap==0?"今天":day+"  "+(gap<0?"−":"+")+Math.Abs(gap)+" 时";
    Widget.ToolTip=local.ToString("M 月 d 日  HH:mm")+"  "+zone.Id;
   }
   return local;
  }
 }
 static Border WorldClocks(out Action<DateTime> update,int size=1){
  var clocks=cities.Take(size==0?2:4).Select(x=>new CityClock(x.City,x.Zone)).ToArray();
  var grid=new UniformGrid{Columns=size==1?4:2};
  foreach(var c in clocks){if(size==2)c.Widget.Margin=new(0,6,0,6);grid.Children.Add(c.Widget);}
  var title=T("世界时钟",14,ink,true);title.Margin=new(5,0,0,10);
  var sh=TimeZoneInfo.FindSystemTimeZoneById(cities[0].Zone);
  update=utc=>{var home=TimeZoneInfo.ConvertTimeFromUtc(utc,sh);foreach(var c in clocks)c.Update(utc,home);};
  return Tile(Stack(title,grid),new(10,12,10,11));
 }
}
