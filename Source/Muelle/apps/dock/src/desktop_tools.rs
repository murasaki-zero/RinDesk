//! The UI helper runs in this session only for the lifetime of the dock.
//! Send numeric actions, never pass file names or commands over the message bus.
use std::sync::atomic::{AtomicU32,Ordering};
use windows::{core::w,Win32::{Foundation::{WPARAM,LPARAM,RECT},UI::WindowsAndMessaging::{FindWindowW,GetWindowThreadProcessId,PostMessageW}}};
static CHILD:AtomicU32=AtomicU32::new(0);
pub fn start(){
    let Ok(exe)=std::env::current_exe() else{return};
    let Some(root)=exe.parent() else{return};
    let dir=root.join("DesktopTools");
    if let Ok(p)=std::process::Command::new(dir.join("DesktopTools.exe"))
        .arg(std::process::id().to_string()).current_dir(dir).spawn(){
        CHILD.store(p.id(),Ordering::Relaxed);
    }
}
pub fn send(cmd:usize,value:isize)->bool{
    let pid=CHILD.load(Ordering::Relaxed);
    if pid==0{return false}
    unsafe{
        let Ok(h)=FindWindowW(None,w!("Muelle.SurfaceBridge.1229")) else{return false};
        let mut id=0;
        GetWindowThreadProcessId(h,Some(&mut id));
        id==pid && PostMessageW(Some(h),0x8137,WPARAM(cmd),LPARAM(value)).is_ok()
    }
}
pub fn contrast(screen:RECT, fallback:bool)->bool{
    use std::{sync::Mutex, time::{Instant,Duration}};
    // Sample one short row on a worker. Cache with hysteresis to prevent flicker.
    static MAP:Mutex<Vec<(i32,i32,bool,Instant)>>=Mutex::new(Vec::new());
    let (x,y)=(screen.left,screen.top);
    let mut map=MAP.lock().unwrap();
    let idx=match map.iter().position(|e|e.0==x&&e.1==y){
        Some(i) if map[i].3.elapsed()<Duration::from_secs(4)=>return map[i].2,
        Some(i)=>i,
        None=>{map.push((x,y,fallback,Instant::now()));map.len()-1}
    };
    map[idx].3=Instant::now();
    let last=map[idx].2;
    let _=std::thread::Builder::new().name("bar-contrast".into()).spawn(move||{
        let width=screen.right-x;
        let mut values=Vec::new();
        for offset in [16,51,86]{
            if let Some([r,g,b])=muelle_shell::sample::row_color(x+width*offset/100,y+5,76){
                values.push((299*r as i32+587*g as i32+114*b as i32)/1000);
            }
        }
        if values.is_empty(){return}
        values.sort_unstable();
        let m=values[values.len()/2];
        if m<119||m>163{MAP.lock().unwrap()[idx].2=m>150;}
    });
    last
}
static HOT: [AtomicU32;3]=[const{AtomicU32::new(0)};3];
pub fn readings(val:[Option<u8>;3]){
    for (i,v) in val.iter().enumerate(){
        let Some(v)=v else{HOT[i].store(0,Ordering::Relaxed);continue};
        if *v>=[85,90,90][i]{HOT[i].fetch_add(1,Ordering::Relaxed);}
        else {HOT[i].store(0,Ordering::Relaxed);}
    }
}
pub fn hot(i:usize)->bool{HOT[i].load(Ordering::Relaxed)>=5}
