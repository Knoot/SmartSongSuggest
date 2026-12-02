# Gameplay performance verification

Scope: `SmartSongSuggest-gameplay-performance.md` only. Source baseline: UI
`1a2c83c`, Core `ef0fded`. This is a static review, not a Unity profile.

## SSS-PERF-01: startup

**Accepted startup risk (non-critical).** `SongSuggestManager.Init` constructs Core in
`Task.Run`. No gameplay gate was found on this startup path. Core checks and
loads caches in its constructor, and the ten-second BeatLeader startup delay
does not check whether a map is active. The work can overlap gameplay, but
there is no evidence here of a Unity-thread wait or measurable frame impact.
Successful initialization is a one-time startup operation. No change or
dedicated measurement is required for this item unless a startup issue is reported.
The verification steps below are retained for that case.

The installed Core DLL in the BSManager 1.40.8 instance and the workspace
Release DLL have different SHA-256 hashes. Do not attribute a trace from the
installed DLL to the workspace sources. Build UI and Core together, then
verify both installed DLL hashes before recording the baseline.

1. Use the same map, modifiers, VR settings and bundled dataset on each run.
   Disable PPPredictor for the initial comparison.
2. Record runs with the mod off, with the mod on after Ready, and with an
   immediate map start while initialization is active. Separate cold cache,
   warm cache, and refresh/recovery cases; use a disposable game profile
   for testing damaged caches.
3. Correlate Core phase logs with gameplay entry, CPU/GPU P95 and P99 frame
   times, missed frames and GC pauses. Repeat variable runs.
4. If refresh is implicated, defer only confirmed optional work at a safe
   boundary and retest Pause, Restart and return to menu. Do not delay map
   entry, abort a cache commit or publish partially initialized Core state.

## Other checks from the first proposal

- **Post-startup network requests during gameplay are a defect.** Except for
  one-time startup initialization, SmartSongSuggest must not send requests
  while a map is active, including Pause and Restart. This does not depend on
  measurable frame drops. Verify whether menu-triggered generation or sync can
  keep sending requests after map entry. Defer optional network work to the
  menu without blocking Unity or losing score writes.
- **SSS-PERF-02: deferred by measurement.** The score completion path calls
  Core synchronously, and score writes and generators share
  `operationLock`. Verify that gameplay can actually be reached while a
  generator holds it and measure the wait at completion before adding a queue.
- **SSS-PERF-03: deferred by measurement.** Capture live heap and frame times
  before and after generation. Neither total allocations nor working set alone
  identifies unnecessary retention or proves a gameplay regression.
- **SSS-PERF-04: confirmed/fixed for level detail.** The wait now stops when
  initialization fails or the view is no longer active, and reuses the yield
  instruction. The next view activation can retry attachment. Release build
  passed; failure, retry and scene transitions still need an in-game smoke test.
  No frame-time improvement has been measured.
