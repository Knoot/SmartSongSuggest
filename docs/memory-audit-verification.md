# Memory audit verification

Static follow-up to `SmartSongSuggest-memory-audit.md`. This is not a Unity
heap capture or a gameplay performance measurement.

| Item | Disposition | Evidence and remaining work |
|---|---|---|
| SSS-01 | Confirmed, deferred | `LevelDetailViewController.AttachTo` binds a static controller and subscribes without a matching detach. Repeated attachment is possible, but the live scene lifetime and BSML-owned objects need checking before changing ownership. |
| SSS-02 | Partially fixed | `LevelDetailPatch` now exits on failure or inactive owner, and `Oldest100ActivePlayer` no longer waits indefinitely for Core. The tab's binding wait and flow progress callbacks still need scene-close/retry testing. |
| SSS-03 | Fixed at UI publication boundary | `SongSuggestManager.Init` publishes Core and readiness after settings are prepared. The internal static Core context still exists during construction; this is not a general shutdown protocol. |
| SSS-04 | Confirmed shared state; deferred | Core generators and score writes share `operationLock`. Verify overlapping entry points, navigation and completion in game before redesigning admission or making score persistence asynchronous. Network traffic during a map after startup remains a defect if observed. |
| SSS-05 | Partially fixed | A failed Core constructor now clears its own static library, without clearing a different active library. Cleanup after a later UI setup failure or plugin shutdown still needs an ownership contract. |
| SSS-06 | Confirmed retention; deferred | Core retains the last `RankedSongSuggest`. Its progress and result consumers must be preserved; use a retention capture to identify which graph fields can safely be cleared. |
| SSS-07 | Confirmed allocation; deferred | `GenerateLinks` sorts and materializes before truncation. A bounded selection needs proof of equivalent ordering (including ties) and a measured win. |
| SSS-08 | Partially optimized | `ApplyBeatLeaderDataset` copies supported scores directly instead of serializing and reparsing the population. Copies still isolate mutable score objects. Repeated loads and the derived leaderboard round trip remain candidates; do not remove them without verifying indexing, recovery and bias filtering. |
| SSS-09 | Partially optimized | Dataset SHA-256 now streams the file instead of allocating an entire byte array. JSON buffering and checkpoint cadence are unchanged; measure them separately before changing persistence. |
| SSS-10 | Confirmed; deferred | The level detail getter calls the inserting `GetID` API. A read-only view path must preserve the identity needed for explicit actions on unranked maps. Verify those actions in-game before switching the lookup. |
| SSS-11 | No per-request leak established; deferred | `WebDownloader` reuses a synchronous client. Safe cancellation and disposal require draining current work and stopping new work first; do not dispose a client under a running worker. |
| SSS-12 | Policy decision | Expired bans are excluded from active results but retained. Do not delete user history without agreeing on retention semantics. |
| SSS-13 | Already covered | `BeatLeaderDataset.Commit` verifies the new generation before cleaning obsolete directories. Existing tests cover failed commit, successful cleanup and recovery. This is disk usage, not managed heap. |

Validation: UI Release build against Beat Saber 1.40.8 passed. Core offline
suite passed 1572 checks. No in-game smoke test, allocation trace or measured
FPS improvement is claimed. Runtime changes are patch releases: UI 2.3.3
and Core 2.5.2.
