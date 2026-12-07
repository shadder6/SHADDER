//! SHADDER Reloaded: release builds bypass `GlobalAlloc` counting wrappers to
//! eliminate per-allocation atomic/lock overhead on hot recording and submit threads.

/// Bytes of the layer's own allocations alive (0 when counting is off).
pub(crate) fn live() -> u64 {
    0
}

/// Big blocks alive (empty when counting is off).
pub(crate) fn big_blocks() -> String {
    String::new()
}
