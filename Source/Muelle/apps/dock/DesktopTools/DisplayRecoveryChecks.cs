partial class Tools {
 static void CheckDisplayRecovery(List<string> result){
  void Verify(bool ok,string name){
   if(!ok)throw new InvalidOperationException("Display recovery: "+name);
  }
  Guid home=Guid.NewGuid(),stash=Guid.NewGuid(),other=Guid.NewGuid();
  var frame=new FrameState{HomeDesk=home,StashDesk=stash,Parked=true};
  Verify(!AdoptVisibleStorage(frame,stash,home,false)&&!AdoptVisibleStorage(frame,other,other,false)&&
   !AdoptVisibleStorage(frame,stash,stash,true)&&frame.Parked&&frame.HomeDesk==home&&frame.StashDesk==stash,
   "do not claim hidden or user desktops");
  Verify(AdoptVisibleStorage(frame,stash,stash,false)&&!frame.Parked&&frame.StashDesk==Guid.Empty&&frame.HomeDesk==stash,
   "active storage becomes user-owned");
  Verify(!AdoptVisibleStorage(frame,Guid.Empty,Guid.Empty,false),"empty id cannot be adopted");
  var stranded=new FrameState{HomeDesk=home,StashDesk=stash,Parked=true};
  var live=new[]{other,stash};
  Verify(!RebindDeletedHome(stranded,new[]{home,other,stash},other,stash,false)&&
   !RebindDeletedHome(stranded,live,other,other,false)&&!RebindDeletedHome(stranded,live,other,stash,true)&&
   !RebindDeletedHome(stranded,live,stash,stash,false)&&!RebindDeletedHome(stranded,new[]{other},other,stash,false)&&
   stranded.HomeDesk==home,"never claim unrelated or reserved desktops");
  Verify(RebindDeletedHome(stranded,live,other,stash,false)&&stranded.HomeDesk==other&&stranded.StashDesk==stash&&
   stranded.Parked&&RoutesOnDesktop(stranded.HomeDesk,other),"recover only our own parked window after home deletion");
  var old=new FrameState{HomeDesk=home,StashDesk=stash,Parked=true};
  Verify(!RebindStoredFrame(old,other,stash,false,false)&&!RebindStoredFrame(old,other,other,false,true)&&
   !RebindStoredFrame(old,other,stash,true,true)&&RebindStoredFrame(old,other,stash,false,true)&&
   old.Parked&&old.HomeDesk==other,"verified orphan in existing empty desktop");
  Verify(!RebindStoredFrame(old,home,stash,false,true)&&!MatchActualDesk(old,home,home,false,false)&&
   !MatchActualDesk(old,home,home,true,true)&&!MatchActualDesk(old,stash,stash,true,false),
   "preserve intentionally separate spaces and storage");
  Verify(MatchActualDesk(old,home,home,true,false)&&!old.Parked&&old.HomeDesk==home&&old.ParkOrigin==Guid.Empty,
   "adopt a manually recovered window on its visible desktop");
  old.Parked=true;old.ParkOrigin=other;
  Verify(RebindStoredFrame(old,other,stash,false,false)&&old.HomeDesk==other,"recover verified parking origin");
  result.Add("existing empty desktop, verified origin and visible recovery OK");
  Verify(RecalledWindowedBrowser(true,true,0x00cf0000)&&!RecalledWindowedBrowser(false,true,0x00cf0000)&&
   !RecalledWindowedBrowser(true,false,0x00cf0000)&&!RecalledWindowedBrowser(true,true,0),
   "native browser exit during parking, never mistake initial entry for recall");
  Verify(!RoutesOnDesktop(frame.HomeDesk,home)&&RoutesOnDesktop(frame.HomeDesk,stash)&&
   !RoutesOnDesktop(frame.HomeDesk,Guid.Empty)&&!RoutesOnDesktop(Guid.Empty,Guid.Empty),"editing shortcuts on other desktops");
  Verify(UndoCanMinimize(1,1,2,100,101)&&UndoCanMinimize(1,2,2,100,100)&&
   !UndoCanMinimize(1,2,2,100,101)&&!UndoCanMinimize(1,3,2,100,100)&&!UndoCanMinimize(1,2,2,0,0),
   "rollback respects a new foreground window");
  Verify(NoticeFocusAllowed(1,1,2,100,101)&&NoticeFocusAllowed(1,2,2,100,101)&&
   !NoticeFocusAllowed(1,3,2,100,101)&&!NoticeFocusAllowed(1,3,2,0,0)&&!NoticeFocusAllowed(1,0,2,100,100),
   "notice recall respects a click on another display");
  result.Add("active storage, deleted home, parked browser exit, per-desktop routes, minimize rollback and notice focus guards OK");
 }
}
