//! Sample PDH off the menu bar thread. Combine per-process counters by
//! physical engine before taking the busiest engine across all adapters.
use std::collections::HashMap;
use std::ptr::{null, null_mut};
use std::sync::{Arc, atomic::{AtomicU8, Ordering}, mpsc::{sync_channel, SyncSender}};
use windows_sys::Win32::System::Performance::*;

pub(super) struct Meter {
    tx: SyncSender<()>,
    last: Arc<AtomicU8>,
}

impl Meter {
    pub(super) fn start() -> Option<Self> {
        let (tx, rx) = sync_channel(1);
        let last = Arc::new(AtomicU8::new(255));
        let value = last.clone();
        std::thread::Builder::new().name("gpu-meter".into()).spawn(move || {
            let mut query = Query::open();
            while rx.recv().is_ok() {
                let reading = query.as_mut().and_then(Query::sample);
                value.store(reading.unwrap_or(255), Ordering::Relaxed);
                if reading.is_none() { query = Query::open(); }
            }
        }).ok()?;
        Some(Self { tx, last })
    }

    pub(super) fn tick(&self) {
        let _ = self.tx.try_send(());
    }

    pub(super) fn get(&self) -> Option<u8> {
        let n = self.last.load(Ordering::Relaxed);
        (n <= 100).then_some(n)
    }
}

struct Query { handle: PDH_HQUERY, counter: PDH_HCOUNTER }

impl Drop for Query {
    fn drop(&mut self) {
        // SAFETY: Only this worker owns the live query, including its counter.
        unsafe { PdhCloseQuery(self.handle); }
    }
}

impl Query {
    fn open() -> Option<Self> {
        let path: Vec<u16> = r"\GPU Engine(*)\Utilization Percentage".encode_utf16().chain([0]).collect();
        let mut handle = null_mut();
        // SAFETY: Null data source selects the local machine, path is terminated.
        unsafe {
            if PdhOpenQueryW(null(), 0, &mut handle) != 0 { return None; }
            let mut q = Self { handle, counter: null_mut() };
            if PdhAddEnglishCounterW(handle, path.as_ptr(), 0, &mut q.counter) != 0
                || PdhCollectQueryData(handle) != 0 { return None; }
            Some(q)
        }
    }

    fn sample(&mut self) -> Option<u8> {
        // SAFETY: The query remains open; PDH writes items and their strings
        // into one aligned buffer. Validate offsets before reading each name.
        unsafe {
            if PdhCollectQueryData(self.handle) != 0 { return None; }
            let (mut bytes, mut count) = (0, 0);
            if PdhGetFormattedCounterArrayW(self.counter, PDH_FMT_DOUBLE, &mut bytes, &mut count, null_mut()) != PDH_MORE_DATA
                || bytes == 0 || bytes > 16*1024*1024 { return None; }
            let mut storage = vec![0u64; (bytes as usize).div_ceil(8)];
            let ptr = storage.as_mut_ptr().cast::<PDH_FMT_COUNTERVALUE_ITEM_W>();
            if PdhGetFormattedCounterArrayW(self.counter, PDH_FMT_DOUBLE, &mut bytes, &mut count, ptr) != 0
                || count as usize > storage.len()*8 / size_of::<PDH_FMT_COUNTERVALUE_ITEM_W>() { return None; }
            let mut engines = HashMap::new();
            let start = ptr as usize;
            let end = start + storage.len()*8;
            for item in std::slice::from_raw_parts(ptr, count as usize) {
                let addr = item.szName as usize;
                if item.FmtValue.CStatus > 1 || addr < start || addr >= end || addr % 2 != 0 { continue; }
                let name = std::slice::from_raw_parts(item.szName, ((end - addr)/2).min(512));
                let Some(len) = name.iter().position(|&c| c == 0) else {continue};
                let name = String::from_utf16_lossy(&name[..len]);
                let Some((_, engine)) = name.split_once("_luid_") else {continue};
                let value = item.FmtValue.Anonymous.doubleValue;
                if value.is_finite() && value >= 0.0 {
                    *engines.entry(engine.to_owned()).or_insert(0.0) += value;
                }
            }
            engines.into_values().reduce(f64::max).map(|v| v.round().clamp(0.0, 100.0) as u8)
        }
    }
}

