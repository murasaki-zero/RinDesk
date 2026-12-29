using RectI=System.Drawing.Rectangle;
partial class Tools {
 async Task CheckSpaceStrip(RectI screen,RectI other,List<string> log){
  void Require(bool ok,string name){
   if(!ok)throw new InvalidOperationException("space strip "+name);
   log.Add("space strip "+name+" OK");
  }
  bool Shortcut(bool ctrl=true,bool mac=true,bool independent=true,bool enabled=true,bool here=true,bool alt=false)=>
   StripShortcut(38,ctrl,false,false,alt,mac,independent,enabled,here);
  Require(Shortcut()&&!Shortcut(ctrl:false)&&!Shortcut(mac:false)&&!Shortcut(independent:false)&&
    !Shortcut(enabled:false)&&!Shortcut(here:false)&&!Shortcut(alt:true),"scoped shortcut");
  var original=localFrames.ToArray();
  var first=original[0];var second=original[1];var neighbor=original[2];
  bool NeighborIntact()=>localFrames[2]==neighbor&&neighbor.Full==other&&Fits(neighbor);
  var source=GetForegroundWindow();
  OpenSpaceStrip(screen);
  if(!await Until(()=>spaceStrip!=null&&IsWindowVisible(spaceStrip.Host.Handle),1500))
   throw new InvalidOperationException("space strip did not open");
  var s=spaceStrip;
  try{
   Require(screen.Contains(s.Hit)&&!other.IntersectsWith(s.Hit)&&s.Tiles.Length==3&&s.Current==2&&
    s.Tiles[0].Desktop&&s.Tiles[1].H==first.H&&s.Tiles[2].H==second.H&&
    s.Tiles[1].Name!=s.Tiles[2].Name&&GetForegroundWindow()==source,"physical bounds, distinct labels and no activation");
   Require(!ReorderFrames(s.Frames,0,1)&&!ReorderFrames(s.Frames,1,0),"desktop stays first");
   SortStrip(s,1,2);
   Require(s.Current==1&&localFrames[0]==second&&s.Frames[1]==first&&s.Tiles[1].H==second.H&&NeighborIntact(),"screen-only reorder");
   SortStrip(s,2,1);
   Require(s.Current==2&&localFrames.SequenceEqual(original),"undo reorder");
   PickStrip(s,1,false);
   Require(await Until(()=>!spaceBusy,1900)&&spaceStrip==null&&Fits(first)&&StoragePresent(second)&&NeighborIntact(),"direct pick");
   Require(!await CycleLocal(screen,1,neighbor,true)&&Fits(first)&&NeighborIntact(),"reject other-screen target");
   Require(await CycleLocal(screen,1,null,true)&&StoragePresent(first)&&StoragePresent(second)&&NeighborIntact(),"go to desktop");
   var home=ActiveDesk();
   Require(DockTarget(first.H,home)==first&&DockTarget(second.H,home)==second&&DockTarget(neighbor.H,home)==null&&
     DockTarget(first.H,Guid.NewGuid())==null&&DockTarget(0,home)==null,"dock validates ownership and desktop");
   PublishSpaceRoutes(Guid.Empty);
   Require(GetPropW(first.H,ParkedFlag)==0&&DockTarget(first.H,home)==null,"dock withdraws stale marker");
   PublishSpaceRoutes(home);
   Require(await CycleLocal(screen,1,second,true)&&StoragePresent(first)&&Fits(second)&&NeighborIntact(),"jump over a parked app");
   Require(GetPropW(second.H,ParkedFlag)==0&&GetPropW(first.H,ParkedFlag)==first.Pid&&
    await TryDockRecall(first.H,GetForegroundWindow(),InputStamp())&&Fits(first)&&StoragePresent(second)&&
    GetPropW(first.H,ParkedFlag)==0&&NeighborIntact(),"dock recalls only the parked window");
   Require(await TryDockRecall(second.H,GetForegroundWindow(),InputStamp())&&StoragePresent(first)&&Fits(second)&&NeighborIntact(),"dock returns to previous space");
   OpenSpaceStrip(other);
   Require(await Until(()=>spaceStrip!=null&&IsWindowVisible(spaceStrip.Host.Handle),1200)&&
    spaceStrip.Tiles.Length==2&&spaceStrip.Tiles[1].H==neighbor.H&&other.Contains(spaceStrip.Hit),"second display only");
   if(!RouteStripInput(27))throw new InvalidOperationException("escape not handled");
   consumed[27]=false;
   Require(await Until(()=>spaceStrip==null,700)&&Fits(second)&&NeighborIntact(),"escape without changes");
   OpenSpaceStrip(screen);
   Require(await Until(()=>spaceStrip!=null&&IsWindowVisible(spaceStrip.Host.Handle),1200),"reopen without activating");
   var again=spaceStrip;
   if(!RouteStripInput(37))throw new InvalidOperationException("strip Left not handled");
   consumed[37]=false;
   Require(await Until(()=>again.Selected==1,550)&&Fits(second)&&StoragePresent(first),"arrow selects without committing");
   PickStrip(again,1,true);
   Require(await Until(()=>!spaceBusy,1700)&&first.Valid()&&!Tagged(first)&&!Cloaked(first.H)&&
    !localFrames.Contains(first)&&SameFrame(BoundsOf(first.H),first.Original)&&Fits(second),"leave full screen keeps parked window open");
   Require(await EnterLocal(first.H,first.Pid),"re-enter released app");
   var replacement=localFrames.Single(f=>f.H==first.H);
   // Restore the fixture order expected by the following checks.
   localFrames.Remove(replacement);localFrames.Insert(0,replacement);SaveLocal();
   Require(await CycleLocal(screen,1,second,true)&&Fits(second)&&StoragePresent(replacement)&&NeighborIntact(),"restore original order and selection");
  }finally{CloseSpaceStrip();}
 }
}
