//! `LARP_VIEW_SHAPES` (on by default; `0` disables): names placed buffer views
//! of per-frame memory whose shape is transient by a lock-free ring slot + epoch
//! instead of consuming a permanent run-long shape number. Eliminates the ~8 min
//! shape-table overflow & RAM/stutter cliff on long sessions.

use std::sync::OnceLock;
use std::sync::atomic::{
    AtomicU32, AtomicU64, AtomicUsize,
    Ordering::{AcqRel, Acquire, Relaxed, Release},
};

use super::View;

pub(super) fn enabled() -> bool {
    static ON: OnceLock<bool> = OnceLock::new();
    *ON.get_or_init(|| {
        let on = !std::env::var("LARP_VIEW_SHAPES")
            .ok()
            .is_some_and(|v| matches!(v.trim(), "0" | "off" | "false"));
        if on {
            tracing::info!(
                "view shapes: ring-slot naming active for transient per-frame buffer views \
                 (ring max {RING} slots, age {AGE} frames, LARP_VIEW_SHAPES=0 disables)"
            );
        }
        on
    })
}

/// Reserved shape number for records named by the ring (never assigned to permanent shapes).
pub(super) const FRAMED_SHAPE: u32 = (super::SHAPES - 1) as u32;
/// 524,288 slots max (~74 MiB max RAM, starts lazy at 262,144 = ~37 MiB RAM, 0 MiB VRAM).
const RING_BITS: u32 = 19;
const RING: usize = 1 << RING_BITS;
static LIMIT: AtomicUsize = AtomicUsize::new(1 << 18);
const EPOCH_BITS: u32 = super::PLACED_ADDRESS_BITS - RING_BITS;
/// Frames a slot's view must be idle before reuse.
const AGE: u64 = 300;
const PAGE: usize = 1 << 10;
const WORDS: usize = 31;

struct Slot {
    /// Epoch * 2, plus 1 while being written.
    seq: AtomicU64,
    /// Frame of last use + 1.
    used: AtomicU64,
    words: [AtomicU32; WORDS],
}

static PAGES: [OnceLock<Box<[Slot]>>; RING / PAGE] = [const { OnceLock::new() }; RING / PAGE];
static CURSOR: AtomicU64 = AtomicU64::new(0);

fn page(n: usize) -> &'static [Slot] {
    PAGES[n].get_or_init(|| {
        (0..PAGE)
            .map(|_| Slot {
                seq: AtomicU64::new(0),
                used: AtomicU64::new(0),
                words: [const { AtomicU32::new(0) }; WORDS],
            })
            .collect()
    })
}

fn encode(view: &View) -> Option<[u32; WORDS]> {
    let View::Placed(unordered, resource, desc) = view else {
        return None;
    };
    let mut w = [0u32; WORDS];
    w[0] = u32::from(*unordered);
    w[1..15].copy_from_slice(resource);
    w[15..].copy_from_slice(desc);
    Some(w)
}

fn decode(w: &[u32; WORDS]) -> View {
    let mut resource = [0u32; 14];
    let mut desc = [0u32; 16];
    resource.copy_from_slice(&w[1..15]);
    desc.copy_from_slice(&w[15..]);
    View::Placed(w[0] != 0, resource, desc)
}

fn now() -> u64 {
    crate::frame::current() + 1
}

/// Allocates a 40-bit ring name (`epoch << RING_BITS | idx`) for a transient per-frame view.
pub(super) fn name(view: &View) -> Option<u64> {
    let words = encode(view)?;
    let now = now();
    for tries in 0..192 {
        if tries > 0 && tries % 64 == 0 {
            let limit = LIMIT.load(Relaxed);
            if limit >= RING {
                break;
            }
            let _ = LIMIT.compare_exchange(limit, (limit * 2).min(RING), Relaxed, Relaxed);
        }
        let idx = CURSOR.fetch_add(1, Relaxed) as usize % LIMIT.load(Relaxed);
        let s = &page(idx / PAGE)[idx % PAGE];
        let seq = s.seq.load(Acquire);
        if seq & 1 != 0 {
            continue;
        }
        let used = s.used.load(Relaxed);
        if used != 0 && used + AGE > now {
            continue;
        }
        let epoch = match ((seq >> 1) + 1) & ((1 << EPOCH_BITS) - 1) {
            0 => 1,
            e => e,
        };
        if s.seq.compare_exchange(seq, epoch << 1 | 1, AcqRel, Relaxed).is_err() {
            continue;
        }
        for (a, w) in s.words.iter().zip(words) {
            a.store(w, Relaxed);
        }
        s.used.store(now, Relaxed);
        s.seq.store(epoch << 1, Release);
        return Some(epoch << RING_BITS | idx as u64);
    }
    None
}

/// Resolves a 40-bit ring name back to its `View`; `None` if the slot was recycled.
pub(super) fn view(name: u64) -> Option<View> {
    let idx = (name & (RING as u64 - 1)) as usize;
    let epoch = name >> RING_BITS;
    let s = PAGES[idx / PAGE].get()?.get(idx % PAGE)?;
    let seq = s.seq.load(Acquire);
    if seq != epoch << 1 {
        return None;
    }
    let w: [u32; WORDS] = std::array::from_fn(|k| s.words[k].load(Relaxed));
    std::sync::atomic::fence(Acquire);
    if s.seq.load(Relaxed) != seq {
        return None;
    }
    let now = now();
    if s.used.load(Relaxed) != now {
        s.used.store(now, Relaxed);
    }
    Some(decode(&w))
}

const SEEN_BITS: u32 = 20;
static SEEN: [AtomicU64; 1 << SEEN_BITS] = [const { AtomicU64::new(0) }; 1 << SEEN_BITS];

fn frames_to_number() -> u64 {
    static K: OnceLock<u64> = OnceLock::new();
    *K.get_or_init(|| {
        std::env::var("LARP_VIEW_SHAPES_FRAMES")
            .ok()
            .and_then(|v| v.trim().parse::<u64>().ok())
            .filter(|&k| k >= 2)
            .map_or(8, |k| k.min(255))
    })
}

/// Returns true once a shape hash has appeared in at least `frames_to_number()` distinct frames.
pub(super) fn recurring(h: u64) -> bool {
    let place = &SEEN[(h >> 8) as usize & ((1 << SEEN_BITS) - 1)];
    let frame = crate::frame::current() & 0xFF_FFFF;
    let mine = h >> 32 << 32;
    let mut was = place.load(Relaxed);
    loop {
        let count = if was >> 32 << 32 != mine {
            1
        } else if was & 0xFF_FFFF == frame {
            (was >> 24) & 0xFF
        } else {
            (((was >> 24) & 0xFF) + 1).min(255)
        };
        match place.compare_exchange_weak(was, mine | count << 24 | frame, Relaxed, Relaxed) {
            Ok(_) => return count >= frames_to_number(),
            Err(now) => was = now,
        }
    }
}
