use anyhow::Result;
use std::{sync::{Mutex,atomic::{AtomicU64,Ordering}},time::Instant,os::windows::process::CommandExt};
use windows::{UI::Composition::VisualCollection,Win32::System::SystemInformation::{GlobalMemoryStatusEx,MEMORYSTATUSEX}};
use super::{island::IslandGeometry,paint::{add_panel_text,add_panel_text_right,add_rounded_box,rgba}};
use crate::gfx::Gfx;


fn monitor_dir()->std::path::PathBuf {
    std::path::PathBuf::from(std::env::var_os("LOCALAPPDATA").unwrap_or_default()).join("RinDeskKit").join("Data").join("Pressure")
}
pub(super) fn open_history(){
    if let Ok(exe)=std::env::current_exe() {
        let _=std::process::Command::new(exe.with_file_name("DesktopTools").join("DesktopTools.exe"))
            .arg("--pressure-history").creation_flags(0x08000000).spawn();
    }
}
static PRESSURE:AtomicU64=AtomicU64::new(3);
fn read_pressure(){
    let path=monitor_dir().join("level");
    let level=std::fs::metadata(&path).and_then(|m|m.modified()).ok()
        .and_then(|t|t.elapsed().ok()).filter(|d|d.as_secs()<95)
        .and_then(|_|std::fs::read_to_string(path).ok())
        .and_then(|s|s.trim().parse::<u64>().ok()).unwrap_or(3);
    PRESSURE.store(level,Ordering::Relaxed);
}
pub(super) fn pressure()->(&'static str,windows::UI::Color){
    match PRESSURE.load(Ordering::Relaxed) {
        0=>("压力正常",rgba(33,191,121,255)),
        1=>("压力较高",rgba(244,178,29,255)),
        2=>("压力严重",rgba(247,74,76,255)),
        _=>("记录未更新",rgba(145,151,162,240)),
    }
}
type Sample=(Instant,[Option<u8>;3]);
static HISTORY:Mutex<Vec<Sample>>=Mutex::new(Vec::new());
static VERSION:AtomicU64=AtomicU64::new(0);
pub(super) fn revision()->u64 { VERSION.load(Ordering::Relaxed) }
pub(super) fn record(values:[Option<u8>;3]){
    read_pressure();
    if let Ok(mut h)=HISTORY.lock(){
        h.retain(|(t,_)| t.elapsed().as_secs()<60);
        h.push((Instant::now(),values));
        VERSION.fetch_add(1,Ordering::Relaxed);
    }
}

type Rows=[(&'static str,String);4];
fn memory()->Rows {
    let mut m=MEMORYSTATUSEX {dwLength:size_of::<MEMORYSTATUSEX>() as u32,..Default::default()};
    // SAFETY: initialized length, writable local status.
    let ok=unsafe{GlobalMemoryStatusEx(&mut m)}.is_ok();
    let gb=|n:u64|if ok{format!("{:.1} GB",n as f64/1073741824.)}else{"—".into()};
    [("正在使用",gb(m.ullTotalPhys.saturating_sub(m.ullAvailPhys))),("可用",gb(m.ullAvailPhys)),("物理内存",gb(m.ullTotalPhys)),("已提交 / 上限",format!("{} / {}",gb(m.ullTotalPageFile.saturating_sub(m.ullAvailPageFile)),gb(m.ullTotalPageFile)))]
}
fn model()->String{
    #[cfg(target_arch="x86_64")]
    {
        use std::arch::x86_64::__cpuid;
        let mut bytes=Vec::new();
        for i in 2..=4 {
            let r=__cpuid(0x80000000+i);
            for v in [r.eax,r.ebx,r.ecx,r.edx]{bytes.extend(v.to_le_bytes());}
        }
        let name=String::from_utf8_lossy(&bytes).replace("(R)","").replace("(TM)","");
        return name.split(" CPU").next().unwrap_or("").trim_matches('\0').trim().chars().take(28).collect()
    }
    #[cfg(not(target_arch="x86_64"))]
    std::env::consts::ARCH.into()
}

#[derive(Default)]
struct Nvidia { started:Option<Instant>, busy:bool, rows:Option<Rows> }
static CARD: Mutex<Nvidia>=Mutex::new(Nvidia{started:None,busy:false,rows:None});
fn read_card()->Option<Rows>{
    let path=std::path::PathBuf::from(std::env::var_os("SystemRoot")?).join(r"System32\nvidia-smi.exe");
    let out=std::process::Command::new(path).args(["--query-gpu=name,temperature.gpu,memory.used,memory.total,utilization.gpu","--format=csv,noheader,nounits"]).creation_flags(0x08000000).output().ok()?;
    if !out.status.success(){return None}
    let text=String::from_utf8_lossy(&out.stdout);
    let v:Vec<_>=text.lines().next()?.split(',').map(str::trim).collect();
    let [name,temp,used,total,util]=v.as_slice() else{return None};
    Some([("独立显卡",name.trim_start_matches("NVIDIA ").into()),("独显占用",format!("{util}%")),("核心温度",format!("{temp} °C")),("显存用量",format!("{used} / {total} MiB"))])
}
fn gpu()->Rows{
    let mut c=CARD.lock().unwrap();
    if !c.busy && c.started.is_none_or(|t| t.elapsed().as_millis()>=1850){
        if c.started.is_none_or(|t| t.elapsed().as_secs()>6){c.rows=None;}
        c.started=Some(Instant::now());
        c.busy=std::thread::Builder::new().name("gpu-details".into()).spawn(||{
            let rows=read_card();
            let mut c=CARD.lock().unwrap();
            c.rows=rows;
            c.busy=false;
            VERSION.fetch_add(1,Ordering::Relaxed);
        }).is_ok();
    }
    c.rows.clone().unwrap_or_else(||[("独立显卡",if c.busy{"读取中…"}else{"不可用"}.into()),("独显占用","—".into()),("核心温度","—".into()),("显存用量","—".into())])
}

pub(super) fn draw(gfx:&Gfx,layers:&VisualCollection,g:IslandGeometry,i:usize,value:&str)->Result<()>{
    let px=|v|g.px(v);
    let ink=g.ink();
    let right=g.width-px(20.);
    let left=|s:&str,y:f32,size:f32,bold:bool,a:f32|add_panel_text(gfx,layers,s,px(20.),px(y),g.scale,size,bold,ink,a);
    let end=|s:&str,y:f32,size:f32,bold:bool|add_panel_text_right(gfx,layers,s,right,px(y),g.scale,size,bold,ink,1.);
    left(["CPU 使用率","内存使用率","GPU 最忙引擎"][i],17.,15.,true,1.)?;
    if i==1 {
        let (state,color)=pressure();
        add_rounded_box(&gfx.compositor,layers,px(119.),px(24.),px(8.),px(8.),px(4.),color,None)?;
        add_panel_text(gfx,layers,state,px(133.),px(19.),g.scale,12.,true,ink,0.96)?;
    }
    end(value,11.,22.,true)?;
    let accent=[rgba(54,147,247,230),rgba(155,106,241,230),rgba(19,179,154,230)][i];
    let neutral=if g.light {rgba(0,0,0,17)}else{rgba(255,255,255,26)};
    let mut bins=[None;30];
    if let Ok(h)=HISTORY.lock(){
        let now=Instant::now();
        for (t,v) in h.iter(){
            let age=now.duration_since(*t).as_secs()/2;
            if age<30 {bins[29-age as usize]=v[i];}
        }
    }
    let mut sum=0u32;
    let mut count=0;
    let mut peak=0;
    let stride=(right-px(20.)+px(3.))/30.;
    for (k,v) in bins.iter().enumerate(){
        let x=(px(20.)+k as f32*stride).round();
        let w=(stride-px(3.)).round();
        add_rounded_box(&gfx.compositor,layers,x,px(54.),w,px(54.),px(3.),neutral,None)?;
        if let Some(n)=v{
            sum+=*n as u32;count+=1;peak=peak.max(*n);
            let height=px(54.*(*n as f32)/100.).max(px(2.));
            add_rounded_box(&gfx.compositor,layers,x,px(108.)-height,w,height,px(3.).min(height/2.),accent,None)?;
        }
    }
    left("最近 60 秒",114.,11.,false,0.7)?;
    end("现在",114.,11.,false)?;
    add_rounded_box(&gfx.compositor,layers,px(20.),px(140.),right-px(20.),px(1.),0.,neutral,None)?;
    let rows=match i{
        0=>[("处理器",model()),("逻辑处理器",std::thread::available_parallelism().map_or_else(|_|"—".into(),|v|v.to_string())),("一分钟平均",if count>0{format!("{}%",(sum+count/2)/count)}else{"—".into()}),("一分钟峰值",if count>0{format!("{peak}%")}else{"—".into()})],
        1=>memory(),
        _=>gpu()
    };
    for (j,(label,data)) in rows.iter().enumerate(){
        let y=151.+26.*j as f32;
        left(label,y,13.,false,0.75)?;
        end(data,y,13.,true)?;
    }
    if i == 1 {
        add_rounded_box(&gfx.compositor, layers, px(20.), px(259.), right-px(20.), px(1.), 0., neutral, None)?;
        left("应用实时排行", 272., 13., true, 1.)?;
        add_rounded_box(&gfx.compositor,layers,right-px(82.),px(268.),px(82.),px(24.),px(10.),neutral,None)?;
        add_panel_text_right(gfx,layers,"压力历史  ›",right-px(10.),px(271.),g.scale,12.,true,ink,1.)?;
        let (apps, pending) = visible_apps();
        if apps.is_empty() {
            left(if pending {"正在读取…"} else {"暂无可用数据"}, 308., 13., false, 0.7)?;
        }
        let cut = apps.len().saturating_sub(2);
        let (ranked, categories) = apps.split_at(cut);
        for (j, (name, bytes)) in ranked.iter().enumerate() {
            let y = 302. + j as f32 * 27.;
            left(&app_label(name), y, 13., false, 0.96)?;
            let w = px(52. * (*bytes as f32 / apps[0].1 as f32)).max(px(3.));
            add_rounded_box(&gfx.compositor, layers, px(174.), px(y+7.), px(52.), px(5.), px(2.), neutral, None)?;
            add_rounded_box(&gfx.compositor, layers, px(174.), px(y+7.), w, px(5.), px(2.).min(w/2.), accent, None)?;
            end(&amount(*bytes), y, 13., true)?;
        }
        let bottom = 302. + cut as f32 * 27.;
        add_rounded_box(&gfx.compositor, layers, px(20.), px(bottom), right-px(20.), px(1.), 0., neutral, None)?;
        for (k, (name, bytes)) in categories.iter().enumerate() {
            let y = bottom + 11. + k as f32 * 26.;
            left(name, y, 13., false, 0.86)?;
            let display = if *bytes == 0 && k != 0 {"—".to_string()} else {amount(*bytes)};
            end(&display, y, 13., true)?;
        }
        let header=527.;
        add_rounded_box(&gfx.compositor,layers,px(20.),px(header),right-px(20.),px(1.),0.,neutral,None)?;
        let status=SNAP_STATUS.load(Ordering::SeqCst);
        let action=match status {1=>"采集中…",2=>"重试快照",_=>"刷新快照"};
        add_rounded_box(&gfx.compositor,layers,right-px(65.),px(header+8.),px(65.),px(23.),px(10.),neutral,None)?;
        add_panel_text_right(gfx,layers,action,right-px(9.),px(header+11.),g.scale,11.,true,ink,1.)?;
        if let Some((stamp,n))=snapshot_rows(){
            left(&format!("分类估算  ·  {stamp}"),header+10.,12.,true,0.95)?;
            let colors=[rgba(154,107,239,238),rgba(60,148,240,235),rgba(244,157,68,235),rgba(35,182,154,235)];
            let mut x=px(20.);
            for (j,label) in ["应用占用","虚拟机占用","系统占用","文件映射与共享内存"].iter().enumerate(){
                let width=(right-px(20.))*n[j] as f32/n[7] as f32;
                if width>=px(2.) {
                    add_rounded_box(&gfx.compositor,layers,x,px(header+40.),width-px(1.),px(7.),0.,colors[j],None)?;
                }
                x+=width;
                let y=header+56.+j as f32*24.;
                add_rounded_box(&gfx.compositor,layers,px(20.),px(y+5.),px(8.),px(8.),px(4.),colors[j],None)?;
                add_panel_text(gfx,layers,label,px(35.),px(y),g.scale,13.,false,ink,0.93)?;
                if j==1 {
                    add_panel_text(gfx,layers,&format!("含映射 {}",amount(n[4])),px(116.),px(y+1.),g.scale,11.,false,ink,0.7)?;
                }
                end(&amount(n[j]),y,13.,true)?;
            }
            left("快照合计",header+154.,11.,false,0.68)?;
            end(&amount(n[7]),header+154.,11.,false)?;
        } else {
            left("内存分类",header+10.,13.,true,1.)?;
            left("点击刷新快照，需管理员确认",header+57.,12.,false,0.8)?;
        }
    }
    let oy=if i==1{706.}else{260.};
    add_rounded_box(&gfx.compositor,layers,px(15.),px(oy),g.width-px(30.),px(33.),px(11.),neutral,None)?;
    left(if crate::desktop_tools::hot(i){"持续高负载 · 查看进程"}else{"应用排行 · 磁盘 · 网速 · 温度"},oy+7.,13.,true,0.93)?;
    end("›",oy+3.,18.,false)?;
    Ok(())
}


use windows::Win32::{
    Foundation::CloseHandle,
    System::{
        ProcessStatus::{GetProcessMemoryInfo, PROCESS_MEMORY_COUNTERS_EX2},
        RemoteDesktop::{ProcessIdToSessionId, WTSEnumerateProcessesW, WTSFreeMemory},
        Threading::{GetCurrentProcessId, OpenProcess, PROCESS_QUERY_LIMITED_INFORMATION},
    },
};

fn top_apps() -> Vec<(String, usize)> {
    let mut totals = std::collections::BTreeMap::<String, usize>::new();
    let mut session = 0;
    let mut vm_ids = Vec::new();
    let mut processes = std::ptr::null_mut();
    let mut count = 0;
    // SAFETY: WTS owns the entries and name strings until WTSFreeMemory.
    // Query-only handles are closed immediately after reading the counters.
    unsafe {
        if ProcessIdToSessionId(GetCurrentProcessId(), &mut session).is_err()
            || WTSEnumerateProcessesW(None, 0, 1, &mut processes, &mut count).is_err()
            || processes.is_null()
        {
            return Vec::new();
        }
        for p in std::slice::from_raw_parts(processes, count as usize) {
            if p.SessionId != session || p.pProcessName.is_null() { continue; }
            let Ok(image) = p.pProcessName.to_string() else {continue};
            match image.to_ascii_lowercase().as_str() {
                "vmware-vmx.exe" | "vmware-vmx-debug.exe" | "vmware-vmx-stats.exe" => {
                    vm_ids.push(p.ProcessId);
                    continue;
                }
                "dwm.exe" | "fontdrvhost.exe" | "winlogon.exe" | "csrss.exe" | "sihost.exe" |
                "svchost.exe" | "runtimebroker.exe" | "taskhostw.exe" | "ctfmon.exe" |
                "shellexperiencehost.exe" | "startmenuexperiencehost.exe" | "searchhost.exe" |
                "textinputhost.exe" | "applicationframehost.exe" | "explorer.exe" => continue,
                _ => {}
            }
            let Ok(handle) = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, p.ProcessId) else { continue };
            let mut m = PROCESS_MEMORY_COUNTERS_EX2 {
                cb: size_of::<PROCESS_MEMORY_COUNTERS_EX2>() as u32,
                ..Default::default()
            };
            let ok = GetProcessMemoryInfo(handle, (&raw mut m).cast(), m.cb).is_ok();
            let _ = CloseHandle(handle);
            if !ok || m.PrivateWorkingSetSize == 0 { continue; }
            let name = image.to_lowercase();
            let stem = name.strip_suffix(".exe").unwrap_or(&name);
            if !stem.is_empty() {
                *totals.entry(stem.to_owned()).or_default() += m.PrivateWorkingSetSize;
            }
        }
        WTSFreeMemory(processes.cast());
    }
    let mut rows: Vec<_> = totals.into_iter().collect();
    rows.sort_by_key(|(_, bytes)| std::cmp::Reverse(*bytes));
    if rows.is_empty() {return rows;}
    let n = vm_ids.len();
    let vm = vm_reading(vm_ids);
    let sum = rows.iter().map(|r| r.1).sum::<usize>();
    let other = rows.iter().skip(6).map(|r| r.1).sum();
    rows.truncate(6);
    rows.push(("其他应用".into(), other));
    let mut m = MEMORYSTATUSEX {dwLength: size_of::<MEMORYSTATUSEX>() as u32, ..Default::default()};
    // SAFETY: m is writable with the required structure size.
    let used = unsafe { GlobalMemoryStatusEx(&mut m) }.ok()
        .map(|_| m.ullTotalPhys.saturating_sub(m.ullAvailPhys) as usize);
    let residual = used.and_then(|v| v.checked_sub(sum));
    let vm = vm.filter(|v| residual.is_none_or(|r| v.bytes <= r));
    let (label, locked) = match vm {
        Some(v) => (format!("虚拟机 · 锁定 {}", v.time), v.bytes),
        None if n == 0 => ("虚拟机 · 未运行".to_string(), 0),
        None => ("虚拟机 · 暂无读数".to_string(), 0),
    };
    rows.push((label, locked));
    rows
}

fn app_label(stem: &str) -> String {
    match stem {
        "chrome" => "Google Chrome",
        "msedge" => "Microsoft Edge",
        "explorer" => "文件资源管理器",
        "code" => "Visual Studio Code",
        "chatgpt" => "ChatGPT",
        "qq" => "QQ",
        "weixin" | "wechat" => "微信",
        "msedgewebview2" => "Edge WebView2",
        "firefox" => "Firefox",
        "dwm" => "桌面窗口管理器",
        "feishu" => "飞书",
        _ => {
            let mut chars = stem.chars();
            let mut label = chars.next().unwrap_or_default().to_uppercase().to_string();
            label.push_str(chars.as_str());
            let mut units = 0;
            for (pos, c) in label.char_indices() {
                units += if c.is_ascii() {1} else {2};
                if units > 16 {return format!("{}…", &label[..pos]);}
            }
            return label;
        }
    }.to_owned()
}

fn amount(bytes: usize) -> String {
    let mb = bytes as f64 / 1048576.;
    if mb >= 1024. { format!("{:.2} GB", mb / 1024.) } else { format!("{mb:.0} MB") }
}

#[derive(Clone, Debug)]
struct VmReading { bytes: usize, time: String, stamp: i64 }

fn read_locked(line: &str, count: usize) -> Option<VmReading> {
    let (_, fields) = line.split_once("MemSched: caller ")?;
    let (_, stats) = fields.split_once(" numvm ")?;
    let (n, rest) = stats.split_once(" locked pages: num ")?;
    if n.parse::<usize>().ok()? != count { return None; }
    let pages = rest.split_whitespace().next()?.parse::<usize>().ok()?;
    let t = chrono::DateTime::parse_from_rfc3339(line.split_whitespace().next()?).ok()?;
    let age = chrono::Utc::now().timestamp() - t.timestamp();
    if !(0..=2700).contains(&age) || pages == 0 {return None;}
    Some(VmReading {
        bytes: pages.checked_mul(4096)?,
        time: t.with_timezone(&chrono::Local).format("%H:%M").to_string(),
        stamp: t.timestamp(),
    })
}

fn vm_sample(count: usize) -> Option<VmReading> {
    use std::io::{Seek, SeekFrom, Read};
    let tool = std::path::Path::new(r"C:\Program Files (x86)\VMware\VMware Workstation\vmrun.exe");
    let out = std::process::Command::new(tool).args(["-T","ws","list"])
        .creation_flags(0x08000000).output().ok()?;
    if !out.status.success() { return None; }
    let text = String::from_utf8_lossy(&out.stdout);
    let paths: Vec<_> = text.lines().filter(|s| s.to_ascii_lowercase().ends_with(".vmx")).collect();
    if paths.len() != count { return None; }
    // Each caller reports the global locked page count. Never sum duplicate reports.
    paths.into_iter().filter_map(|path| {
        let path = std::path::Path::new(path);
        if !path.is_absolute() { return None; }
        let mut f = std::fs::File::open(path.with_file_name("vmware.log")).ok()?;
        let start = f.metadata().ok()?.len().saturating_sub(512 * 1024);
        f.seek(SeekFrom::Start(start)).ok()?;
        let mut buf = Vec::new();
        f.take(512 * 1024).read_to_end(&mut buf).ok()?;
        String::from_utf8_lossy(&buf).lines().rev().find_map(|s| read_locked(s, count))
    }).max_by_key(|r| r.stamp)
}

type VmCache = (Instant, Vec<u32>, Option<VmReading>);
static VM_CACHE: Mutex<Option<VmCache>> = Mutex::new(None);
fn vm_reading(mut ids: Vec<u32>) -> Option<VmReading> {
    let mut cache = VM_CACHE.lock().ok()?;
    if ids.is_empty() { *cache = None; return None; }
    ids.sort_unstable();
    if let Some((t, prev, val)) = cache.as_ref()
        && *prev == ids && t.elapsed().as_secs() < 60 {
        return val.clone().filter(|r| chrono::Utc::now().timestamp()-r.stamp <= 2700);
    }
    let value = vm_sample(ids.len());
    *cache = Some((Instant::now(), ids, value.clone()));
    value
}
struct AppList {
    requested: Option<Instant>,
    pending: bool,
    rows: Vec<(String, usize)>,
}

static APPS: Mutex<AppList> = Mutex::new(AppList {
    requested: None,
    pending: false,
    rows: Vec::new(),
});

fn visible_apps() -> (Vec<(String, usize)>, bool) {
    let mut cache = APPS.lock().unwrap();
    if !cache.pending && cache.requested.is_none_or(|t| t.elapsed().as_millis() >= 1750) {
        if cache.requested.is_none_or(|t| t.elapsed().as_secs() > 5) {
            cache.rows.clear();
        }
        cache.requested = Some(Instant::now());
        cache.pending = std::thread::Builder::new().name("memory-ranking".into()).spawn(|| {
            let rows = top_apps();
            let mut cache = APPS.lock().unwrap();
            cache.rows = rows;
            cache.pending = false;
            VERSION.fetch_add(1, Ordering::Relaxed);
        }).is_ok();
    }
    (cache.rows.clone(), cache.pending)
}

static SNAP_STATUS: std::sync::atomic::AtomicU8 = std::sync::atomic::AtomicU8::new(0);

fn snapshot_file() -> std::path::PathBuf {
    std::path::PathBuf::from(std::env::var_os("LOCALAPPDATA").unwrap_or_default())
        .join(r"RinDeskKit\Data\memory.tsv")
}
fn snapshot_rows() -> Option<(String, Vec<usize>)> {
    let content = std::fs::read_to_string(snapshot_file()).ok()?;
    let mut parts = content.trim().split('\t');
    let stamp = parts.next()?;
    let vals:Vec<usize> = parts.map(str::parse).collect::<Result<_,_>>().ok()?;
    if vals.len()!=8 || stamp.len()!=11 || vals[7]==0 || vals[..4].iter().map(|n| *n as u128).sum::<u128>()!=vals[7] as u128 {return None;}
    Some((stamp.to_string(),vals))
}

// RAMMap runs only on an explicit click. Only the signed scanner asks for
// elevation; parsing runs as the desktop user, with no persistent service.
pub(super) fn refresh_snapshot() {
    if SNAP_STATUS.swap(1,Ordering::SeqCst)==1 {return;}
    VERSION.fetch_add(1,Ordering::Relaxed);
    let job=std::thread::Builder::new().name("rammap-snapshot".into()).spawn(|| {
        let locked = VM_CACHE.lock().ok().and_then(|guard| guard.as_ref()
            .and_then(|(_,_,v)|v.as_ref()).filter(|v|chrono::Utc::now().timestamp()-v.stamp <= 2700)
            .map(|v|v.bytes)).unwrap_or(0);
        let ok=std::env::current_exe().ok().is_some_and(|p| {
            std::process::Command::new(p.with_file_name("MemorySnapshot.exe"))
                .arg(locked.to_string()).creation_flags(0x08000000)
                .output().is_ok_and(|o|o.status.success())
        });
        SNAP_STATUS.store(if ok {0} else {2},Ordering::SeqCst);
        VERSION.fetch_add(1,Ordering::Relaxed);
    });
    if job.is_err(){SNAP_STATUS.store(2,Ordering::SeqCst);}
}

const DRIVE_FIXED: u32 = 3;
const SSD_CACHE_TTL_SECS: u64 = 10;

#[derive(Clone, Debug, PartialEq, Eq)]
pub(super) struct DriveSpace {
    pub letter: char,
    pub label: String,
    pub free_bytes: u64,
    pub total_bytes: u64,
}

impl DriveSpace {
    pub(super) fn used_bytes(&self) -> u64 {
        self.total_bytes.saturating_sub(self.free_bytes)
    }

    pub(super) fn used_percent(&self) -> u8 {
        if self.total_bytes == 0 {
            return 0;
        }
        let pct = (u128::from(self.used_bytes()) * 100 + u128::from(self.total_bytes) / 2)
            / u128::from(self.total_bytes);
        pct.min(100) as u8
    }
}

fn read_fixed_drives() -> Vec<DriveSpace> {
    use windows::{
        Win32::Storage::FileSystem::{
            GetDiskFreeSpaceExW, GetDriveTypeW, GetLogicalDrives, GetVolumeInformationW,
        },
        core::HSTRING,
    };

    // SAFETY: Standard Win32 read-only filesystem queries on local drive roots.
    let mask = unsafe { GetLogicalDrives() };
    let mut drives = Vec::new();
    for bit in 0..26u8 {
        if mask & (1u32 << bit) == 0 {
            continue;
        }
        let letter = (b'A' + bit) as char;
        let root = HSTRING::from(format!("{letter}:\\"));
        // SAFETY: `root` is a valid NUL-terminated wide path.
        if unsafe { GetDriveTypeW(&root) } != DRIVE_FIXED {
            continue;
        }
        let mut free_bytes = 0u64;
        let mut total_bytes = 0u64;
        // SAFETY: Output pointers refer to writable local u64 variables.
        let ok = unsafe {
            GetDiskFreeSpaceExW(&root, Some(&mut free_bytes), Some(&mut total_bytes), None)
        }
        .is_ok();
        if !ok || total_bytes == 0 {
            continue;
        }
        let mut name_buf = [0u16; 64];
        // SAFETY: Buffer is writable for `name_buf.len()` UTF-16 code units.
        let label = unsafe {
            GetVolumeInformationW(&root, Some(&mut name_buf), None, None, None, None)
        }
        .ok()
        .map(|()| {
            let end = name_buf
                .iter()
                .position(|&ch| ch == 0)
                .unwrap_or(name_buf.len());
            String::from_utf16_lossy(&name_buf[..end]).trim().to_owned()
        })
        .unwrap_or_default();
        drives.push(DriveSpace {
            letter,
            label,
            free_bytes: free_bytes.min(total_bytes),
            total_bytes,
        });
    }
    drives
}

static SSD_CACHE: Mutex<Option<(Instant, Vec<DriveSpace>)>> = Mutex::new(None);

pub(super) fn ssd_drives() -> Vec<DriveSpace> {
    if let Ok(guard) = SSD_CACHE.lock()
        && let Some((stamp, drives)) = guard.as_ref()
        && stamp.elapsed().as_secs() < SSD_CACHE_TTL_SECS
    {
        return drives.clone();
    }
    let drives = read_fixed_drives();
    if let Ok(mut guard) = SSD_CACHE.lock() {
        *guard = Some((Instant::now(), drives.clone()));
    }
    drives
}

pub(super) fn refresh_ssd() {
    let drives = read_fixed_drives();
    if let Ok(mut guard) = SSD_CACHE.lock() {
        *guard = Some((Instant::now(), drives));
    }
    VERSION.fetch_add(1, Ordering::Relaxed);
}

pub(super) fn ssd_summary() -> Option<String> {
    let drives = ssd_drives();
    let total: u64 = drives.iter().map(|d| d.total_bytes).sum();
    if total == 0 {
        return None;
    }
    let used: u64 = drives.iter().map(DriveSpace::used_bytes).sum();
    let pct = ((u128::from(used) * 100 + u128::from(total) / 2) / u128::from(total)).min(100) as u8;
    Some(format!("{pct}%"))
}

pub(super) fn ssd_panel_height() -> f32 {
    let count = ssd_drives().len().max(1) as f32;
    88.0 + count * 60.0 + 12.0
}

fn format_storage(bytes: u64) -> String {
    const GIB: u64 = 1024 * 1024 * 1024;
    const TIB: u64 = 1024 * GIB;
    if bytes >= TIB {
        format!("{:.2} TB", bytes as f64 / TIB as f64)
    } else if bytes >= GIB {
        format!("{:.1} GB", bytes as f64 / GIB as f64)
    } else {
        format!("{:.0} MB", bytes as f64 / (1024.0 * 1024.0))
    }
}

pub(super) fn draw_ssd(gfx: &Gfx, layers: &VisualCollection, g: IslandGeometry) -> Result<()> {
    let px = |v| g.px(v);
    let ink = g.ink();
    let right = g.width - px(20.0);
    let neutral = if g.light {
        rgba(0, 0, 0, 17)
    } else {
        rgba(255, 255, 255, 26)
    };
    let left = |s: &str, y: f32, size: f32, bold: bool, a: f32| {
        add_panel_text(gfx, layers, s, px(20.0), px(y), g.scale, size, bold, ink, a)
    };
    let end = |s: &str, y: f32, size: f32, bold: bool, a: f32| {
        add_panel_text_right(gfx, layers, s, right, px(y), g.scale, size, bold, ink, a)
    };

    let drives = ssd_drives();
    let total_bytes: u64 = drives.iter().map(|d| d.total_bytes).sum();
    let free_bytes: u64 = drives.iter().map(|d| d.free_bytes).sum();
    let total_used = total_bytes.saturating_sub(free_bytes);
    let total_pct_text = if total_bytes > 0 {
        let pct =
            ((u128::from(total_used) * 100 + u128::from(total_bytes) / 2) / u128::from(total_bytes))
                .min(100) as u8;
        format!("{pct}%")
    } else {
        "—".to_owned()
    };

    left("SSD 空间", 17.0, 15.0, true, 1.0)?;
    end(&total_pct_text, 11.0, 22.0, true, 1.0)?;
    left(
        &format!(
            "{} 个磁盘 · 总剩余 {} / {}",
            drives.len(),
            format_storage(free_bytes),
            format_storage(total_bytes)
        ),
        44.0,
        11.5,
        false,
        0.72,
    )?;
    add_rounded_box(
        &gfx.compositor,
        layers,
        px(20.0),
        px(70.0),
        right - px(20.0),
        px(1.0),
        0.0,
        neutral,
        None,
    )?;

    if drives.is_empty() {
        left("未检测到固定磁盘", 88.0, 13.0, false, 0.7)?;
        return Ok(());
    }

    let bar_w = right - px(20.0);
    for (idx, d) in drives.iter().enumerate() {
        let y = 84.0 + idx as f32 * 60.0;
        let pct = d.used_percent();
        let title = if d.label.is_empty() {
            format!("{}:", d.letter)
        } else {
            format!("{}: {}", d.letter, d.label)
        };
        left(&title, y, 13.0, true, 0.96)?;
        end(&format!("{pct}%"), y, 13.0, true, 1.0)?;

        let bar_color = if pct >= 90 {
            rgba(235, 87, 87, 235)
        } else if pct >= 80 {
            rgba(244, 157, 68, 235)
        } else {
            rgba(54, 147, 247, 230)
        };
        add_rounded_box(
            &gfx.compositor,
            layers,
            px(20.0),
            px(y + 22.0),
            bar_w,
            px(6.0),
            px(3.0),
            neutral,
            None,
        )?;
        let fill_w = (bar_w * (pct as f32 / 100.0)).max(px(3.0)).min(bar_w);
        add_rounded_box(
            &gfx.compositor,
            layers,
            px(20.0),
            px(y + 22.0),
            fill_w,
            px(6.0),
            px(3.0).min(fill_w / 2.0),
            bar_color,
            None,
        )?;

        left(
            &format!("剩余 {}", format_storage(d.free_bytes)),
            y + 34.0,
            11.5,
            false,
            0.85,
        )?;
        end(
            &format!(
                "{} / {}",
                format_storage(d.used_bytes()),
                format_storage(d.total_bytes)
            ),
            y + 34.0,
            11.5,
            false,
            0.65,
        )?;
    }

    Ok(())
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn format_storage_scales_mb_gb_and_tb() {
        const MIB: u64 = 1024 * 1024;
        const GIB: u64 = 1024 * MIB;
        const TIB: u64 = 1024 * GIB;
        assert_eq!(format_storage(512 * MIB), "512 MB");
        assert_eq!(format_storage(76 * GIB + 6 * GIB / 10), "76.6 GB");
        assert_eq!(format_storage(TIB + 8 * TIB / 10), "1.80 TB");
    }

    #[test]
    fn drive_space_used_percent_handles_normal_zero_and_full() {
        let empty = DriveSpace {
            letter: 'X',
            label: String::new(),
            free_bytes: 0,
            total_bytes: 0,
        };
        assert_eq!(empty.used_bytes(), 0);
        assert_eq!(empty.used_percent(), 0);

        let normal = DriveSpace {
            letter: 'C',
            label: "Windows".into(),
            free_bytes: 25,
            total_bytes: 100,
        };
        assert_eq!(normal.used_bytes(), 75);
        assert_eq!(normal.used_percent(), 75);

        let full = DriveSpace {
            letter: 'E',
            label: String::new(),
            free_bytes: 0,
            total_bytes: 500,
        };
        assert_eq!(full.used_bytes(), 500);
        assert_eq!(full.used_percent(), 100);
    }
}
