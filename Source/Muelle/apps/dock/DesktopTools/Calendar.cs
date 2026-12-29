partial class Tools {
 static void AfterRelease(Action action,int count=0){
  if(!Down(18)&&!Down(16)&&!Down(17))action();
  else if(count<100)Later(35,()=>AfterRelease(action,count+1));
 }
 static Border CalendarMonth(out Action rollover,int size=1){
  if(size==0){
   var day=Centered("",55,ink,true);var monthLabel=Centered("",14,blue,true);
   var weekday=Centered("",16,second);
   void Stamp(){var d=DateTime.Today;day.Text=d.Day.ToString();monthLabel.Text=d.ToString("yyyy 年 M 月");weekday.Text=d.ToString("dddd",new System.Globalization.CultureInfo("zh-CN"));}
   Stamp();rollover=Stamp;var small=Stack(monthLabel,day,weekday);small.Height=144;day.Margin=new(0,2,0,4);
   return Tile(small,new(12,18,12,12));
  }
  var grid=Stack();
  DateTime today=DateTime.Today;
  DateTime month=new(today.Year,today.Month,1);
  void Draw(){
   grid.Children.Clear();
   var nav=new StackPanel{Orientation=Orientation.Horizontal};
   nav.Children.Add(CenterIcon("\uE76B","上个月",()=>{month=month.AddMonths(-1);Draw();},25,true));
   var home=Btn(Centered("今天",11.5,blue,true),()=>{month=new(today.Year,today.Month,1);Draw();},B("#BFFFFFFF"),4);
   home.Width=44;home.Margin=new(0);nav.Children.Add(home);
   nav.Children.Add(CenterIcon("\uE76C","下个月",()=>{month=month.AddMonths(1);Draw();},25,true));
   var header=Row(T(month.ToString("yyyy 年 M 月"),15,ink,true),nav);header.Margin=new(7,0,0,4);grid.Children.Add(header);
   var days=new UniformGrid{Columns=7};
   void Add(string s,Brush fg,bool active=false,bool caption=false){
    var t=Centered(s,size==2?16:caption?11:12.5,fg,active||caption);
    days.Children.Add(new Border{HorizontalAlignment=HorizontalAlignment.Center,Height=size==2?42:caption?22:25,Width=size==2?42:25,CornerRadius=new(21),Background=active?B("#FA454F"):Brushes.Transparent,Child=t});
   }
   foreach(char ch in "一二三四五六日")Add(ch.ToString(),muted,false,true);
   int offset=((int)month.DayOfWeek+6)%7;
   int n=7*((offset+DateTime.DaysInMonth(month.Year,month.Month)+6)/7);
   for(int i=0;i<n;i++){
    var date=month.AddDays(i-offset);bool active=date==today;
    Add(date.Day.ToString(),active?white:date.Month!=month.Month?B("#96A1B3"):i%7>=5?muted:ink,active);
   }
   grid.Children.Add(days);
   foreach(var lens in FacesFromParent(grid))if(lens.Night)lens.Contrast(true);
  }
  Draw();
  rollover=()=>{
   if(today==DateTime.Today)return;
   if(month.Year==today.Year&&month.Month==today.Month)month=new(DateTime.Today.Year,DateTime.Today.Month,1);
   today=DateTime.Today;Draw();
  };
  return Tile(grid,new(11,10,11,11));
 }
}
