//! `LARP_FEED_ON_STALL` (on by default; `0` disables): feeds the title's 30 s
//! watchdog once a second whenever no frame has begun for 10 s AND a legitimate
//! layer wait is open (`larp_gpu::our_wait_open`), capped at 300 s per stall.

use std::sync::atomic::{AtomicU64, AtomicUsize, Ordering::Relaxed};
use std::time::{Duration, Instant};

const AFTER_S: u64 = 10;
const FEED_MOST_S: u64 = 300;

static HEARTBEAT: AtomicUsize = AtomicUsize::new(0);
static STARTED: AtomicU64 = AtomicU64::new(0);

fn enabled() -> bool {
    !std::env::var("LARP_FEED_ON_STALL")
        .ok()
        .is_some_and(|v| matches!(v.trim(), "0" | "off" | "false"))
}

pub fn start(heartbeat: usize) {
    if !enabled() || heartbeat == 0 || STARTED.swap(1, Relaxed) != 0 {
        return;
    }
    HEARTBEAT.store(heartbeat, Relaxed);
    tracing::info!(
        "stall feed: active (feeds title watchdog during layer waits past {AFTER_S} s, cap {FEED_MOST_S} s; LARP_FEED_ON_STALL=0 disables)"
    );
    let _ = std::thread::Builder::new()
        .name("larp-stall-feed".into())
        .spawn(watch);
}

fn watch() {
    let mut frame = larp_gpu::frame::current();
    let mut since = Instant::now();
    let mut fed_this = 0u64;
    let mut said = false;
    loop {
        std::thread::sleep(Duration::from_secs(1));
        let now = larp_gpu::frame::current();
        if now != frame {
            if said {
                tracing::info!(
                    "stall feed: frames resumed after {} s (frame {frame}); fed {fed_this} s",
                    since.elapsed().as_secs()
                );
            }
            frame = now;
            since = Instant::now();
            fed_this = 0;
            said = false;
            continue;
        }
        let s = since.elapsed().as_secs();
        if s < AFTER_S {
            continue;
        }
        if larp_gpu::our_wait_open() {
            if fed_this < FEED_MOST_S {
                let at = HEARTBEAT.load(Relaxed);
                // SAFETY: aligned 8-byte watchdog heartbeat word in title image.
                unsafe { (*(at as *const AtomicU64)).fetch_add(1, Relaxed) };
                fed_this += 1;
                if !said {
                    tracing::warn!(
                        "stall feed: no frame for {s} s (frame {frame}) while layer wait open; feeding watchdog (max {FEED_MOST_S} s)"
                    );
                }
            } else if fed_this == FEED_MOST_S {
                fed_this += 1;
                tracing::warn!("stall feed: reached {FEED_MOST_S} s cap; stopping watchdog feed");
            }
        }
        said = true;
    }
}
