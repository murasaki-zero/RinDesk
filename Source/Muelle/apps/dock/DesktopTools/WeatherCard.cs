using System.Net.Http;
using System.Globalization;
using Dot=System.Windows.Shapes.Ellipse;
using StrokeLine=System.Windows.Shapes.Line;
using VectorPath=System.Windows.Shapes.Path;
partial class Tools {
 record Hourly(DateTime Time,int Degrees,int Code,bool Day);
 record CitySky(Hourly Now,int High,int Low,int Humidity,List<Hourly> Hours,DateTime Stamp);
 static CitySky weather;
 static readonly HttpClient http=new(){Timeout=TimeSpan.FromSeconds(8)};
 static string SkyText(int n)=>n switch{
  0=>"晴",1=>"晴间多云",2=>"多云",3=>"阴",45 or 48=>"雾",>=95=>"雷阵雨",>=71 and <=77 or 85 or 86=>"雪",>=80 and <=82=>"阵雨",>=51 and <=57=>"小雨",_=>"雨"};
 static async Task<CitySky> Forecast(bool force=false){
  if(!force&&weather!=null&&DateTime.UtcNow-weather.Stamp<TimeSpan.FromMinutes(15))return weather;
  const string uri="https://api.open-meteo.com/v1/forecast?latitude=31.23&longitude=121.47&current=temperature_2m,weather_code,relative_humidity_2m,is_day&hourly=temperature_2m,weather_code,is_day&daily=temperature_2m_max,temperature_2m_min&forecast_days=2&timezone=Asia%2FShanghai";
  using var doc=JsonDocument.Parse(await http.GetStringAsync(uri));
  var cur=doc.RootElement.GetProperty("current");var daily=doc.RootElement.GetProperty("daily");var hourly=doc.RootElement.GetProperty("hourly");
  int Round(JsonElement item)=>(int)Math.Round(item.GetDouble(),MidpointRounding.AwayFromZero);
  DateTime Local(JsonElement item)=>DateTime.ParseExact(item.GetString(),"yyyy-MM-dd'T'HH:mm",CultureInfo.InvariantCulture);
  var now=new Hourly(Local(cur.GetProperty("time")),Round(cur.GetProperty("temperature_2m")),cur.GetProperty("weather_code").GetInt32(),cur.GetProperty("is_day").GetInt32()==1);
  var slots=new List<Hourly>{now};
  var times=hourly.GetProperty("time");
  for(int i=0;i<times.GetArrayLength()&&slots.Count<6;i++){
   var when=Local(times[i]);if(when<=now.Time)continue;
   slots.Add(new(when,Round(hourly.GetProperty("temperature_2m")[i]),hourly.GetProperty("weather_code")[i].GetInt32(),hourly.GetProperty("is_day")[i].GetInt32()==1));
  }
  if(slots.Count!=6)throw new InvalidDataException("Hourly forecast incomplete");
  weather=new(now,Round(daily.GetProperty("temperature_2m_max")[0]),Round(daily.GetProperty("temperature_2m_min")[0]),cur.GetProperty("relative_humidity_2m").GetInt32(),slots,DateTime.UtcNow);
  return weather;
 }
 static void At(Canvas canvas,UIElement element,double x,double y){
  Canvas.SetLeft(element,x);Canvas.SetTop(element,y);canvas.Children.Add(element);
 }
 static StrokeLine Seg(double x1,double y1,double x2,double y2,Brush color,double width)=>new(){X1=x1,Y1=y1,X2=x2,Y2=y2,Stroke=color,StrokeThickness=width,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round};
 static FrameworkElement SkySymbol(int code,bool day,double size){
  var c=new Canvas{Width=44,Height=40};
  if(code<=2){
   var orb=new Canvas{Width=30,Height=30};
   if(day){
    for(int i=0;i<8;i++){
     double r=i*Math.PI/4,x=Math.Cos(r),y=Math.Sin(r);
     orb.Children.Add(Seg(15+x*11.6,15+y*11.6,15+x*14.3,15+y*14.3,B("#FFD349"),2.5));
    }
    At(orb,new Dot{Width=18,Height=18,Fill=Wash(75,(0,"#FFF38B"),(1,"#FFB609"))},6,6);
   }else At(orb,new VectorPath{Fill=B("#FFF4C9"),Data=Geometry.Parse("M 10,2 A 14,14 0 1 0 29,20 Q 9,22 10,2 Z")},0,0);
   At(c,orb,code==0?7:1,code==0?5:0);
  }
  if(code!=0){
   var cloud=new VectorPath{Data=Geometry.Parse("M 9,22 C -1,22 -2,9 7,8 C 9,-3 24,-3 27,6 C 38,4 42,21 31,22 Z"),Fill=Wash(84,(0,"#FFFFFF"),(.7,"#F3F8FF"),(1,"#D5E8FD"))};
   At(c,cloud,code<3?5:3,code<=3?10:4);
   if(code>=95)At(c,new VectorPath{Fill=B("#FFFF75"),Data=Geometry.Parse("M7,0 L0,9 H5 L2,16 L15,5 H9 L13,0 Z")},14,23);
   else if(code==45||code==48){
    c.Children.Add(Seg(5,30,32,30,white,2.4));c.Children.Add(Seg(13,36,38,36,white,2.4));
   }else if(code>3){
    for(int i=0;i<3;i++){
     double x=13+i*9;
     if(code is >=71 and <=77 or 85 or 86)At(c,new Dot{Width=4,Height=4,Fill=white},x-2,30+i%2*4);
     else c.Children.Add(Seg(x,29,x-3,35+i%2*3,B("#83E6FF"),3));
    }
   }
  }
  return new Viewbox{Width=size,Height=size,Child=c,HorizontalAlignment=HorizontalAlignment.Center};
 }
 static FrameworkElement SkyCard(CitySky sky,bool failed=false,int size=1){
  bool day=sky?.Now.Day??true;
  var tint=day?Wash(72,(0,"#B019457C"),(.48,"#94215592"),(.78,"#8621599C"),(1,"#91336E9F"))
              :Wash(64,(0,"#DD192443"),(.45,"#CA253A79"),(.8,"#B9445278"),(1,"#B576526D"));
  var baseGrid=new Grid();
  var haze=new RadialGradientBrush{Center=new(.8,.05),GradientOrigin=new(.84,.04),RadiusX=.61,RadiusY=.67};
  haze.GradientStops.Add(new(Tone(day?"#3AFFFDE7":"#34D5DCFF"),0));
  haze.GradientStops.Add(new(Tone("#00EEF8FF"),1));
  baseGrid.Children.Add(new Border{Background=haze,CornerRadius=new(21)});
  var p=Stack();p.Margin=new(16,12,16,12);baseGrid.Children.Add(p);
  var location=T("上海",16,white,true);
  string small=sky==null?(failed?"天气暂不可用":"正在更新天气"):failed?"上次更新 "+sky.Now.Time.ToString("HH:mm"):"Open-Meteo";
  if(size==0){
   p.Height=150;
   p.Children.Add(location);
   if(sky!=null){
    p.Children.Add(Row(T($"{sky.Now.Degrees}°",39,white),SkySymbol(sky.Now.Code,day,34)));
    p.Children.Add(T(SkyText(sky.Now.Code),14,white,true));
    var range=T($"最高 {sky.High}°   最低 {sky.Low}°",12,white);range.Margin=new(0,7,0,0);p.Children.Add(range);
   }else p.Children.Add(T(small,13,white));
   return Tile(baseGrid,new(0),tint);
  }
  if(size==2)p.MinHeight=273;
  var right=T(small,10.5,B("#EFFFFFFF"));right.HorizontalAlignment=HorizontalAlignment.Right;
  p.Children.Add(Row(location,right));
  if(sky==null){
   var msg=T(failed?"点击右上角刷新重试":"正在获取逐小时预报…",13,white);msg.Height=114;p.Children.Add(msg);
  }else{
   var temperature=T($"{sky.Now.Degrees}°",size==2?62:46,white);temperature.FontFamily=new FontFamily("Segoe UI Variable Display");temperature.Margin=new(0,-5,0,0);
   var icon=SkySymbol(sky.Now.Code,day,39);icon.Margin=new(0,0,10,0);
   var description=T(SkyText(sky.Now.Code)+(sky.Humidity>0?$"   ·   湿度 {sky.Humidity}%":""),13,white,true);
   var hi=T($"最高 {sky.High}°    最低 {sky.Low}°",12.5,white);hi.Margin=new(0,2,0,0);
   hi.TextAlignment=description.TextAlignment=TextAlignment.Right;
   var now=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
   now.Children.Add(icon);now.Children.Add(Stack(description,hi));
   var row=Row(temperature,now);row.Margin=new(0,-3,0,1);p.Children.Add(row);
   p.Children.Add(new Border{Height=1,Background=B("#46FFFFFF"),Margin=new(0,0,0,7)});
   var hours=new UniformGrid{Columns=size==2?3:6};int i=0;
   foreach(var h in sky.Hours){
    var symbol=SkySymbol(h.Code,h.Day,22);symbol.Margin=new(0,4,0,2);
    var item=Stack(Centered(i++==0?"现在":$"{h.Time:HH} 时",11.5,white,true),symbol,Centered(h.Degrees+"°",13,white,true));
    item.ToolTip=$"{h.Time:M 月 d 日 HH:mm}   {SkyText(h.Code)}   {h.Degrees}°C";if(size==2)item.Margin=new(0,6,0,6);hours.Children.Add(item);
   }
   p.Children.Add(hours);
  }
  return Tile(baseGrid,new(0),tint);
 }
}
