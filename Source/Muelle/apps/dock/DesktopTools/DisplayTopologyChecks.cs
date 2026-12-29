using RectI=System.Drawing.Rectangle;
partial class Tools {
 static void CheckTopologyMath(List<string> result){
  static void Require(bool ok,string title){
   if(!ok)throw new InvalidOperationException("display mapping: "+title);
  }
  var a=new OutputInfo("A",new(0,0,1920,1080),new(0,28,1920,1000),96,true);
  var b=new OutputInfo("B",new(-1920,0,1920,1080),new(-1920,28,1920,1000),96,false);
  var moved=new OutputInfo("B",new(1920,-250,2560,1440),new(1950,-210,2530,1360),144,false);
  FrameState Frame()=>new(){
   DeviceName=b.Name,Full=b.Bounds,WorkArea=b.Work,OutputDpi=b.Dpi,
   Original=new(-1820,128,800,600),Place=new Placement{show=1,normal=new Box{l=-1820,t=100,r=-1020,b=700}}
  };
  var f=Frame();
  Require(Destination(f,new[]{a,moved},a.Bounds)==moved,"follow device after rearrange");
  Require(Destination(f,new[]{a},RectI.Empty)==a,"parked fallback");
  Require(Destination(f,new[]{a,moved with{Name="C"}},moved.Bounds).Name=="C","follow visible displaced window");
  RebasePlacement(f,moved,false);
  Require(f.Original==new RectI(2100,-60,1200,900),"scale once in physical coordinates");
  Require(f.Place.normal.l==2070&&f.Place.normal.t==-100,"workspace offset");
  RebasePlacement(f,moved,false);
  Require(f.Original==new RectI(2100,-60,1200,900),"stable repeated restore");
  RebasePlacement(f,b,false);
  Require(f.Original==Frame().Original&&f.Place.normal.t==100,"round trip");
  var legacy=Frame();legacy.OutputDpi=0;legacy.DeviceName=null;legacy.WorkArea=RectI.Empty;
  Require(Destination(legacy,new[]{a,b},a.Bounds)==b,"legacy by bounds");
  RebasePlacement(legacy,b,false);
  Require(legacy.Original==Frame().Original&&legacy.Place.normal.t==100,"legacy placement");
  var clipped=RebaseRect(new(1919,50,900,1600),a.Work,a.Work,1);
  Require(a.Work.Contains(clipped)&&ReachableCaption(clipped,a.Work),"one-pixel sliver");
  result.Add("display remap, negative origins, workspace, DPI, disconnect and legacy restore OK");
 }
}
