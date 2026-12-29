use std::ffi::c_void;
type Handle=*mut c_void;
#[repr(C,packed)]
struct Physical{handle:Handle,name:[u16;128]}
#[repr(C)]
#[derive(Clone,Copy)]
struct Point{x:i32,y:i32}
#[link(name="user32")]
unsafe extern "system" {
 fn MonitorFromPoint(pt:Point,flags:u32)->Handle;
}
#[link(name="dxva2")]
unsafe extern "system" {
 fn GetNumberOfPhysicalMonitorsFromHMONITOR(h:Handle,n:*mut u32)->i32;
 fn GetPhysicalMonitorsFromHMONITOR(h:Handle,n:u32,m:*mut Physical)->i32;
 fn DestroyPhysicalMonitor(h:Handle)->i32;
 fn GetMonitorBrightness(h:Handle,min:*mut u32,current:*mut u32,max:*mut u32)->i32;
 fn SetMonitorBrightness(h:Handle,level:u32)->i32;
 fn GetVCPFeatureAndVCPFeatureReply(h:Handle,code:u8,kind:*mut u32,level:*mut u32,max:*mut u32)->i32;
 fn SetVCPFeature(h:Handle,code:u8,level:u32)->i32;
}
impl Drop for Physical{
 fn drop(&mut self){unsafe{DestroyPhysicalMonitor(self.handle);}}
}
impl Physical{
 fn at(x:i32,y:i32)->Option<Self>{
    // Only control a single physical panel at an unambiguous desktop point.
    unsafe{
     let h=MonitorFromPoint(Point{x,y},0);
     let mut n=0;
     if h.is_null()||GetNumberOfPhysicalMonitorsFromHMONITOR(h,&mut n)==0||n!=1{return None}
     let mut p=Self{handle:std::ptr::null_mut(),name:[0;128]};
     if GetPhysicalMonitorsFromHMONITOR(h,1,&mut p)==0{return None}
     Some(p)
    }
 }
 fn read(&self)->Option<(u32,u32,u32,bool)> {
   let (mut a,mut b,mut c,mut kind)=(0,0,0,0);
   unsafe {
    let high=GetMonitorBrightness(self.handle,&mut a,&mut b,&mut c)!=0;
    if !high {
     a=0;
     if GetVCPFeatureAndVCPFeatureReply(self.handle,0x10,&mut kind,&mut b,&mut c)==0||kind!=1{return None}
    }
    (c>a&&b>=a&&b<=c&&c<=65535).then_some((a,b,c,high))
   }
 }
 fn change(&self,want:Option<u8>)->Option<u8>{
    let (a,b,c,high)=self.read().or_else(||{
        std::thread::sleep(std::time::Duration::from_millis(140));self.read()
    })?;
    let value=if let Some(target)=want{
      let level=a+((c-a)*u32::from(target.min(100))+50)/100;
      if level!=b {
       // DP panels can temporarily NACK queries immediately after a write.
       std::thread::sleep(std::time::Duration::from_millis(45));
       let mut last=None;
       for attempt in 0..2 {
          let ok=unsafe{if high {SetMonitorBrightness(self.handle,level)}else{SetVCPFeature(self.handle,0x10,level)}};
          for delay in [165,140,220] {
             std::thread::sleep(std::time::Duration::from_millis(delay));
             if let Some((_,v,_,_))=self.read(){
                 last=Some(v);
                 if v==level{break}
             }
          }
          if last==Some(level)||ok!=0||attempt==1 { break }
       }
       last?
      }else{b}
    }else{b};
    Some(((value.saturating_sub(a)*100+(c-a)/2)/(c-a)).min(100) as u8)
 }
}

use std::sync::{Mutex,atomic::{AtomicU64,Ordering}};
use std::time::Duration;
use windows::Devices::Radios::{Radio,RadioKind,RadioState,RadioAccessStatus};
use windows::Win32::System::WinRT::{RoInitialize,RoUninitialize,RO_INIT_MULTITHREADED};

static VERSION:AtomicU64=AtomicU64::new(1);
pub(super) fn revision()->u64{VERSION.load(Ordering::Acquire)}
fn changed(){VERSION.fetch_add(1,Ordering::Release);}

pub(super) fn switch_theme() -> windows::core::Result<()> {
    use windows::{core::w, Win32::{
        Foundation::{LPARAM, WPARAM},
        System::Registry::*,
        UI::WindowsAndMessaging::{HWND_BROADCAST, SMTO_ABORTIFHUNG, SendMessageTimeoutW, WM_SETTINGCHANGE},
    }};
    let old = muelle_shell::system::uses_light_theme();
    // SAFETY: HKCU only, fixed DWORD data and static UTF-16 names.
    unsafe {
        let mut key = HKEY::default();
        RegOpenKeyExW(HKEY_CURRENT_USER,
            w!("Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize"),
            None, KEY_SET_VALUE, &mut key).ok()?;
        let set = |name, light: bool| RegSetValueExW(key, name, None, REG_DWORD,
            Some(&u32::from(light).to_le_bytes())).ok();
        let result = set(w!("SystemUsesLightTheme"), !old).and_then(|_| {
            set(w!("AppsUseLightTheme"), !old).inspect_err(|_| {
                let _ = set(w!("SystemUsesLightTheme"), old);
            })
        });
        let _ = RegCloseKey(key);
        result?;
    }
    changed();
    // Broadcast off the compositor thread. The string is static for the entire send.
    let _ = std::thread::Builder::new().name("theme-notify".into()).spawn(|| unsafe {
        let _ = SendMessageTimeoutW(HWND_BROADCAST, WM_SETTINGCHANGE, WPARAM(0),
            LPARAM(w!("ImmersiveColorSet").as_ptr() as isize), SMTO_ABORTIFHUNG, 300, None);
    });
    Ok(())
}

#[derive(Clone,Copy,Default)]
pub(super) struct Light{
    point:Option<(i32,i32)>,
    pub value:Option<u8>,
    pub message:&'static str,
    running:bool,
    pending:Option<u8>,
}

static LIGHTS:Mutex<[Light;2]>=Mutex::new([Light{point:None,value:None,message:"读取中",running:false,pending:None};2]);
pub(super) fn lights()->[Light;2]{*LIGHTS.lock().unwrap()}

fn update(i:usize, pt:Option<(i32,i32)>, target:Option<u8>){
    let mut all=LIGHTS.lock().unwrap();
    let s=&mut all[i];
    if let Some(level)=target {
        if s.point.is_none()||s.value.is_none()||s.value==target{return}
        s.value=Some(level);
        s.pending=target;
        changed();
    }else{
        if s.running{return}
        if s.point!=pt{s.value=None;}
        s.point=pt;
        s.message=if pt.is_some(){"读取中"}else{"未连接"};
    }
    if s.running||s.point.is_none(){return}
    s.running=true;
    let (x,y)=s.point.unwrap();
    if std::thread::Builder::new().name("panel-ddc".into()).spawn(move||{
        loop{
            let want=LIGHTS.lock().unwrap()[i].pending.take();
            let panel=Physical::at(x,y);
            let result=panel.as_ref().and_then(|p|p.change(want));
            let mut all=LIGHTS.lock().unwrap();
            let state=&mut all[i];
            if state.pending.is_some(){continue}
            state.running=false;
            state.message=match (want,result){
                (_,None)=>"请检查 DDC/CI",
                (Some(n),Some(r)) if n.abs_diff(r)>2=>"未生效",
                _=>"",
            };
            state.value=result;
            changed();
            break
        }
    }).is_err(){s.running=false;s.message="读取失败";s.value=None;changed();}
}
pub(super) fn adjust(i:usize,n:u8){
    if lights()[i].value!=Some(n) {crate::desktop_tools::send(2+i,n as isize);}
    update(i,None,Some(n))
}
pub(super) fn scan(){
    let mut displays=muelle_shell::system::monitors();
    displays.sort_by_key(|d|{let r=d.screen;(r.left!=0||r.top!=0,r.left,r.top)});
    for i in 0..2 {
        let pt=displays.get(i).map(|m|{let r=m.screen;((r.left+r.right)/2,(r.top+r.bottom)/2)});
        update(i,pt,None);
    }
    radio_job(None);
    changed();
}

#[derive(Clone,Copy,Debug,PartialEq,Eq)]
pub(super) enum Power{On,Off,Missing,Blocked,Checking,Failed,Denied,Changing}
impl Power{
    pub fn label(self)->&'static str{match self{
        Self::On=>"已开启",Self::Off=>"已关闭",Self::Missing=>"未检测到设备",Self::Blocked=>"系统已禁用",
        Self::Checking=>"读取中",Self::Failed=>"未生效 · 重试",Self::Denied=>"未获授权",Self::Changing=>"切换中…"
    }}
    pub fn can_tap(self)->bool{matches!(self,Self::On|Self::Off|Self::Denied|Self::Failed)}
}
static POWER:Mutex<([Power;2],bool)>=Mutex::new(([Power::Checking;2],false));
pub(super) fn radios()->[Power;2]{POWER.lock().unwrap().0}
fn power(r:&Radio)->Power{
    match r.State(){
        Ok(RadioState::On)=>Power::On,Ok(RadioState::Off)=>Power::Off,
        Ok(RadioState::Disabled)=>Power::Blocked,_=>Power::Failed,
    }
}
pub(super) fn toggle(i:usize){radio_job(Some(i))}
fn radio_job(which:Option<usize>){
    let mut data=POWER.lock().unwrap();
    if data.1{return}
    if let Some(i)=which{
        if !data.0[i].can_tap(){return}
        data.0[i]=Power::Changing;
    }
    data.1=true;
    drop(data);
    changed();
    // Start the permission request on the menu thread only after a click.
    let access=which.map(|_|Radio::RequestAccessAsync());
    if std::thread::Builder::new().name("center-radio".into()).spawn(move||{
        let init=unsafe{RoInitialize(RO_INIT_MULTITHREADED)}.is_ok();
        let mut out=[Power::Failed;2];
        if init {
            let allowed=access.is_some_and(|op|op.and_then(|v|v.join()).ok()==Some(RadioAccessStatus::Allowed));
            if let Ok(list)=Radio::GetRadiosAsync().and_then(|v|v.join()){
                out=[Power::Missing;2];
                for r in list{
                    let i=match r.Kind(){Ok(RadioKind::WiFi)=>0,Ok(RadioKind::Bluetooth)=>1,_=>continue};
                    if out[i]!=Power::Missing{continue}
                    let initial=power(&r);
                    out[i]=initial;
                    if Some(i)!=which||!matches!(initial,Power::On|Power::Off){continue}
                    if !allowed{out[i]=Power::Denied;continue}
                    let (state,expected)=if initial==Power::On{(RadioState::Off,Power::Off)}else{(RadioState::On,Power::On)};
                    out[i]=match r.SetStateAsync(state).and_then(|op|op.join()){
                        Ok(RadioAccessStatus::Allowed)=>{
                            for _ in 0..20{
                                if power(&r)==expected{break}
                                std::thread::sleep(Duration::from_millis(100));
                            }
                            if power(&r)==expected{expected}else{Power::Failed}
                        }
                        Ok(_)=>Power::Denied,Err(_)=>Power::Failed,
                    }
                }
            }
            unsafe{RoUninitialize()};
        }
        *POWER.lock().unwrap()=(out,false);
        changed();
    }).is_err(){*POWER.lock().unwrap()=([Power::Failed;2],false);changed();}
}

