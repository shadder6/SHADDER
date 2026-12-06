//! `LARP_CARD_WAIT` (on by default; `0` disables): sliced 1 s GPU fence waits
//! with `GetDeviceRemovedReason()` detection and a bounded wait (`LARP_CARD_WAIT_BOUND_S`,
//! default 30 s) so TDR / device removal never hangs forever in release builds.

use std::sync::OnceLock;
use std::sync::atomic::Ordering::Relaxed;
use std::time::{Duration, Instant};

use windows::Win32::Foundation::{HANDLE, WAIT_TIMEOUT};
use windows::Win32::System::Threading::{INFINITE, WaitForSingleObject};

fn enabled() -> bool {
    static ON: OnceLock<bool> = OnceLock::new();
    *ON.get_or_init(|| {
        !std::env::var("LARP_CARD_WAIT")
            .ok()
            .is_some_and(|v| matches!(v.trim(), "0" | "off" | "false"))
    })
}

fn bound() -> Option<Duration> {
    static BOUND: OnceLock<u64> = OnceLock::new();
    let s = *BOUND.get_or_init(|| {
        std::env::var("LARP_CARD_WAIT_BOUND_S")
            .ok()
            .and_then(|v| v.trim().parse().ok())
            .unwrap_or(30)
    });
    (s > 0).then(|| Duration::from_secs(s))
}

pub(super) fn wait(event: HANDLE, what: &str) {
    if !enabled() {
        // SAFETY: an event of ours.
        unsafe { WaitForSingleObject(event, INFINITE) };
        return;
    }
    let started = Instant::now();
    loop {
        // SAFETY: an event of ours.
        if unsafe { WaitForSingleObject(event, 1000) } != WAIT_TIMEOUT {
            return;
        }
        // SAFETY: plain D3D12 query.
        if let Some(host) = super::host()
            && unsafe { host.device.GetDeviceRemovedReason() }.is_err()
        {
            tracing::error!(
                what,
                ms = started.elapsed().as_millis() as u64,
                "card wait: host GPU device removed while waiting"
            );
            return;
        }
        if let Some(b) = bound()
            && started.elapsed() >= b
        {
            super::fail(format_args!(
                "card wait: {what} timed out after {} s (LARP_CARD_WAIT_BOUND_S); host submissions started {}, finished {}",
                started.elapsed().as_secs(),
                super::STARTED.load(Relaxed),
                super::FINISHED.load(Relaxed),
            ));
        }
    }
}
