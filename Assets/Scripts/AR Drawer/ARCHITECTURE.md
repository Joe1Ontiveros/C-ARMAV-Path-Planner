# Unity-SwarmDraw — AR Drawer System Architecture

A HoloLens 2 / MRTK3 application that lets a user **draw 3D flight paths in mid-air for a swarm of MAVs** (Crazyflies and Starlings), then publishes those paths over ROS for execution on a real swarm. The system also performs spatial-mesh collision checking against the room and logs gaze/voice/click data for HCI experiments.

---

## 1. High-Level Component Map

```
                    ┌──────────────────────────────────────────────┐
                    │            HoloLens 2 (Unity / MRTK3)        │
                    └──────────────────────────────────────────────┘
                                       │
   ┌───────────────────────────────────┼────────────────────────────────────┐
   │                                   │                                    │
   ▼                                   ▼                                    ▼
ANCHORING / TF                  SWARM LOGIC                          EXPERIMENT METRICS
- DemoQR.cs                     - CF_server.cs   (manager/publisher)  - ExperimentLogger.cs
- uniformTFROS.cs               - CF_interactable.cs (per-MAV)        - SimpleEyeGaze.cs
- ARDmapper.cs (Scene Mesh)     - SimulationSetup.cs (sim spawn)      - TimeHandler.cs
                                - MAVobject.cs (sim sub)              - GlobalErrorHandler.cs
                                                                      - DebugUser.cs (UI debug)
                                       │
                                       ▼
                       ┌────────────────────────────────┐
                       │  ROS-TCP Connector  (ROSConnection)
                       └────────────────────────────────┘
                                       │
                                       ▼
                      ROS-side swarm controller (Crazyswarm / Starling)
```

The hub GameObject is **`ROSExamples`** — it owns `CF_server`, `uniformTFROS`, `ARDmapper`, and `SceneEnabler`. Most scripts still `GameObject.Find("ROSExamples")` to access them, but new code should pull references through [`SwarmContext`](SwarmContext.cs) (see §3) — a small service locator attached to `ROSExamples` that resolves and caches all four siblings + `DebugUser` at `Awake`.

The debug singleton GameObject is **`Statexp`** with `DebugUser` attached — every script resolves it the same way.

The root drone prefab is **`cf1`** — `CF_server.Start()` finds it and uses it as the `Instantiate` template for every new drone.

---

## 2. Coordinate-Frame & Anchoring Pipeline

The path that a single point takes from "Unity world space" to a "ROS FLU pose" is the spine of the system.

```
QR Code detected ─► WorldLocking/Trackables/ARMarker  (anchor)
                            └─► ROSExamples           (parent transform)
                                    └─► map           (orientation reference)
                                            └─► cf1, cf2, … starling_*  (drones)
```

### [DemoQR.cs](QRcodes/DemoQR.cs)
- Subscribes to `ARMarkerManager.markersChanged`.
- `HandleAddedMarker` sets this GameObject's transform to the QR center → seeds the WorldLocking anchor.
- `HandleUpdatedMarker` writes the decoded string to a `TextMeshProUGUI`.
- This anchoring is the origin everything else is positioned relative to.

### [uniformTFROS.cs](uniformTFROS.cs)
Single source of truth for ROS↔Unity transforms.
- `cachedParentTransform` — cached `ROSExamples` transform.
- `FromROS(Vector3 ps, Quaternion rot, bool inverse=false)` — the only conversion function:
  - **inverse=false** (ROS → Unity): swaps axes `(x,y,z) → (z,x,y)`, then `parentTransform.TransformPoint(...)` puts it in Unity world space.
  - **inverse=true** (Unity → ROS): `parentTransform.InverseTransformPoint(...)` to get local, then passes through (callers then `.To<FLU>()` afterwards).
- `FindCorrectParentTransform()` walks `WorldLocking → Trackables → ARMarker* → ROSExamples`, copies the `map` GameObject's rotation onto `ROSExamples`, caches and returns it.

### [ARDmapper.cs](ARDmapper.cs)
HoloLens **Scene Understanding** mesh → sparse point cloud → spatial-hash grid used for collision queries.

Key fields:
- `sceneRadius=10m`, `collisionThreshold=0.35m`, `pointSpacing=0.25m`, `meshLOD=Coarse`.
- `spatialGrid : Dictionary<Vector3Int, List<Vector3>>` — keyed by `(pos / 0.5f).floor()`.
- `cachedPointCloud` — flat list of all retained points.

Functions:
- `Init_1()` — manual init (avoids HoloLens crashes); calls `SetupXRTracking` (floor or unbounded origin), `SetupPointVisuals`, `FetchSpatial`.
- `SetupSpatialMeshForCollisionChecks()` → `InitializeSceneUnderstanding()` (requests `SceneObserver` access) → `UpdateScene()`.
- `UpdateScene()` — calls `SceneObserver.ComputeAsync` (re-using `currentScene` for delta), then `ProcessSceneToPointCloud`.
- `ProcessSceneToPointCloud()` — iterates `SceneObjects`, filters to `Wall|Platform|World` if `enableObstaclesOnly`, transforms each `ColliderMesh` via WMR→Unity matrix (`ConvertNumericsToUnityMatrix`, `ConvertRightHandedToLeftHanded`).
- `ExtractPointsFromMesh()` — decimates vertices by `pointSpacing`, inserts into `spatialGrid` and `cachedPointCloud`, enqueues for async draw; calls `PublishPointCloudROS()`.
- `CheckCollision(Vector3 point)` — checks 27 neighboring cells (-1..1 on x/y/z), returns true if any point within `collisionThreshold`. **This is the function `CF_server` calls before publishing.**
- `GetCollisionInfo(Vector3)` — returns the `CollisionInfo` struct (`IsColliding`, `Distance`, `ClosestPoint`).
- `PublishPointCloudROS()` — converts to `Point32Msg[]`, publishes a `PointCloud` to `/hololens/out_cloud`.
- `GetSceneToUnityTransformMatrix()` — gated by `ENABLE_WINMD_SUPPORT`; uses `SpatialGraphNode.FromStaticNodeId(currentScene.OriginSpatialGraphNodeId)` to anchor the Scene Understanding origin to Unity world.

---

## 3. Swarm Logic — Drones, Paths, and ROS

### [CF_server.cs](CF_server.cs) — central swarm manager
Lives on `ROSExamples`. Owns the dictionary of all drones and is the **only script that publishes path messages**.

Key state:
- `AllCF : Dictionary<string, GameObject>` — public registry of every spawned drone, keyed by name (`cf1`, `cf2`, `starling_test_1`...).
- `Allnames : List<string>` — parallel list for ordering.
- `root` — set to `GameObject.Find("cf1")` at startup; used as the prefab template.
- `parentTransform` — the `ROSExamples` transform from `uniformTFROS.FindCorrectParentTransform()`.
- `recently_interacted : CF_interactable` — last drone the user touched/selected; manual placement is routed here.
- `manualset : bool` — global manual/auto toggle that pushes down to every `CF_interactable.manual`.
- `Mapping : ARDmapper` — collision-check entry.
- `UI_notify : SceneEnabler` — UI controller reference.

#### Start()
1. Finds `cf1` and stores as `root`.
2. `ROSConnection.GetOrCreateInstance()`, then registers publishers via `RegisterPublisherSafely<T>` for: `/swarm_status`, `/launch`, `/path_all`, `/emergency`, `/path_all_crazyflie`, `/path_all_starling`, `/navgoals_crazyflie`, `/navgoals_starling`, `/UNITY/ORIGIN`, `/hololens_pose`, `/navgoal`, `hololens/interaction_time`.
3. Wires `debug`, `Tfr`, `UI_notify`, `Mapping`.
4. Adds `cf1` to `AllCF` and `Allnames`.

#### Drone spawning (called from voice/UI button via `UseTFfetch`)
- `UseTFfetch()` — enables `root`, finds the `map` TF node from ROS, calls `HandlePreMapObject(map)`, hides `root` again.
- `HandlePreMapObject(cfxr)` — iterates children of `map`. Each child is either a known drone (→ `UpdateExistingObject`) or a new one (→ `CreateNewObject`).
- `HandleCrazyFlie(cfx)` — same logic, for objects named `cf*`.
- `HandleHoloLensObject(cfx)` — stores HoloLens position into `HLpose`.
- `UpdateExistingObject(cfx, cfxobj)` — sets position to `parentTransform.position` (NOT additive), forces `y=0.25`, copies rotation. Avoids drift from accumulated offsets.
- `CreateNewObject(cfx, cf_type=false)`:
  - `parentTransform = Tfr.FindCorrectParentTransform()`.
  - Calls `Tfr.FromROS(... , false)` to convert ROS coords → Unity world.
  - `Instantiate(root, localPosition, localRotation, parentTransform)`.
  - Assigns a unique bright random color via `GetBrightRandomColor()` (rejection-loop against `selectedColors`).
  - Registers a per-drone publisher: `{name}_path_starling` or `{name}_path_crazyflie`.
  - Updates the `TMP_Text` child to show the name.
  - Inserts into `AllCF` + `Allnames`, sets `recently_interacted`.

#### Manual / autonomous mode
- `ManualMode()` — toggles `manualset`, then walks every `CF_interactable.manual` to match (setting the property triggers coroutine stop).
- `AddPathManual()` → `recently_interacted.ManualInstance()` (adds one waypoint at current pos).
- `RemovePathManual()` → `recently_interacted.DeleteLast()`.

#### Path publishing
- `Publish_Paths()` — the heart of the system:
  1. For each drone in `AllCF`, grab `CF_interactable.public_path`.
  2. For each pose in the path, convert `.From<FLU>()` to world space and call `Mapping.CheckCollision(pos)`. If collision, color that `objects_path[i]` capsule **red** and skip that drone.
  3. Otherwise bucket into `pathsCF` or `pathsST` based on whether the name contains `"cf"`.
  4. Publishes a single `PathListMsg(count, paths[], names[])` to `/path_all_starling` (note: Crazyflie bucket is collected but the publish line is currently commented/missing).
- `CheckPath()` — pre-flight scan; caps z to 0.9144m (3 ft); returns true on first collision found.
- `SpatialCollide(point)` — thin wrapper around `Mapping.CheckCollision`.
- `Delete_Paths()` — calls `cfInteractable.DeletePath()` on every drone, then `CullStrayPaths()` (destroys any GameObject whose name contains `"Path_"`), then re-runs `UseTFfetch`.

#### Other ROS commands (UI button entry points)
- `launch()` → publishes `/launch "DEMO"` → takeoff/land.
- `ExecuteAll()` → publishes `/launch "all"` (or `"all_nav"` if `swarm_nav`).
- `Emerg()` → publishes `/emergency "EM"`.
- `Fetch()` → publishes `/swarm_status "fetch"`.
- `End()` → publishes `/swarm_status "end"`.
- `FallBack()` → idle heartbeat: `/swarm_status "..."`.
- `AprilTagORIGIN()` — special path-origin override: hides `cf1`, sets `origin_setup=true` on its `CF_interactable`, reparents `this.transform` under a temporary anchor at the `NewOrigin` GameObject's pose.

---

### [CF_interactable.cs](CF_interactable.cs) — per-MAV behavior
Attached to every spawned drone GameObject. Handles:
- Drawing a path by following the drone as the user moves it.
- Per-drone manual-waypoint placement.
- The ROS `PoseStamped` packaging.

Key state:
- `public_path : Path` — the ROS path message, kept in sync with `objects_path`.
- `objects_path : List<GameObject>` — the visualized capsules + `LineRenderer` segments.
- `manual` **property** — backed by `_manual`. The setter has side effects: when toggled to `true`, it `StopCoroutine(autonomousCoroutine)` and clears `ActiveTrack`. This guarantees manual mode can never co-run with the recording coroutine.
- `ActiveTrack : bool` — controls the `IllustratePath` loop.
- `server : CF_server`, `Tfr : uniformTFROS`, `debug : DebugUser` — resolved in `Start()` from `ROSExamples` / `Statexp`.
- `origin_setup` — flag set by `CF_server.AprilTagORIGIN`. While true on `cf1`, `Update()` deactivates the GameObject every frame, ensuring `cf1` (the prefab template) stays hidden.

Path-building functions:
- `callself()` — kicks off autonomous tracking: registers as `server.recently_interacted`, sets `ActiveTrack=true`, starts `IllustratePath` coroutine. Skips if `manual==true`.
- `IllustratePath()` (coroutine):
  - Calls `PrepareAndEnsure()` (clears the existing path, re-initializes containers, resolves `parentTransform`).
  - Loops with `SPACING=0.15m`, `WAIT_S=0.35s`, `timeout<400`.
  - Each tick: read `Interactable.transform.position/rotation`; if it moved more than `SPACING` since the last point, call `BuildRosPoseStamped` → append; `SpawnPathPoint` → visualize.
  - Exits immediately if `manual` flips to true mid-loop.
- `ManualInstance()` — places one waypoint at the drone's current pose, preserving any existing `public_path.poses`; force-stops the autonomous coroutine first.
- `AppendPath(i, posestamps, objects_path)` — older external API; appends one point unconditionally; not currently called by the coroutine path.
- `DeleteLast()` — pops the last `PoseStamped` and destroys the corresponding capsule + `LineRenderer`.
- `DeletePath()` — destroys every capsule, clears `objects_path`, replaces `public_path` with an empty array (so `CF_server.Publish_Paths` can read it safely).

Helper functions:
- `PrepareAndEnsure()` — guards `Interactable`, `parentTransform`, `public_path`, `objects_path`. Returns `false` if `parentTransform` is unresolvable.
- `BuildRosPoseStamped(index, worldPos, worldRot, out header)`:
  - `Tfr.FromROS(worldPos, worldRot, true)` → ROS-relative.
  - `.To<FLU>()` on position and rotation.
  - Stamps with `TimeR((uint)(index+1), (uint)index)` and `frame_id="map"`.
- `SpawnPathPoint(index, lastWorldPos, worldPos, worldRot)`:
  - Creates a tiny `Capsule` named `Path_<dronename>_`.
  - If there's a previous point, draws a `LineRenderer` from prev → current (color gradient `c1=white` → `c2=blue`, width 0.0009).

Selection / timing:
- `Waypoint_Select()` / `GetFirstAndLastPoses()` — returns first & last points (in FLU), and color-codes them blue/red.
- `StartTimer()` / `EndTimer()` — measures user interaction span, publishes a CSV-style string to `hololens/interaction_time` on stop.

---

### [SwarmContext.cs](SwarmContext.cs) — service locator on `ROSExamples`
Drop-in replacement for the `GameObject.Find("ROSExamples").GetComponent<...>()` pattern that previously appeared in every script's `Start()`.
- `Instance` (static) — singleton, set in `Awake()`; second instance self-destructs.
- Public fields: `Server : CF_server`, `Tfr : uniformTFROS`, `Mapping : ARDmapper`, `UI : SceneEnabler`, `Debug : DebugUser`.
- `Resolve()` — pulls each component off the host GameObject (`GetComponent<>`); for `Debug`, falls back to `GameObject.Find("Statexp")` since that singleton lives on a separate object.
- `Dbg` (static) — null-safe shortcut: `SwarmContext.Dbg?.Log(...)` from anywhere.
- Not yet wired into existing scripts; they continue using the legacy `Find` pattern. New code should consume this instead.

---

### [SimulationSetup.cs](Simulation/SimulationSetup.cs) — desktop replay/sim
Spawns a parallel set of MAV visualizations driven by ROS simulation topics.
- `SetupMAVs()` — for each entry in `CF_server.AllCF` (skipping `cf1`), `Instantiate(mavPrefab, …)` named `MAV_<id>`; tracked in `spawnedMAVs`.
- `UpdateMAVPositions()` — syncs each `MAV_<id>` transform to its `AllCF[id]` counterpart, lazy-spawning if missing.
- `ClearMAVs()` — destroys all spawned MAVs.
- All three are `[ContextMenu]` so they can be triggered from the inspector.

### [MAVobject.cs](Simulation/MAVobject.cs) — simulated drone follower
One per simulated drone.
- Subscribes to `{name}_sim/position` (or `topicOverride`) of type `PoseStamped` via `EnsureRosAndSubscribe` coroutine (handles late ROS init).
- `ReceivePose(msg)` — converts `.From<FLU>()` and stores `targetPosition/Rotation` under `targetLock`.
- `Update()` — if `active_sim`, `Vector3.Lerp` / `Quaternion.Slerp` toward target, clamped by `Time.deltaTime * positionLerpSpeed`.
- `[ContextMenu] EnableSim/DisableSim`.

---

## 4. Experiment Metrics Layer

### [ExperimentLogger.cs](Experiment%20Metrics/ExperimentLogger.cs)
Production session logger — **singleton**, buffered, written to `Application.persistentDataPath`.
- `Awake()` — singleton + `InitializeFileSystem()` (creates `ExperimentScreenshots/` and `ExperimentData_<timestamp>.csv` with header `Timestamp,EventType,PosX,PosY,PosZ,RotX,RotY,RotZ,VoiceCmdCount,BtnClickCount,TimeSinceLastClick_Seconds`).
- `Start()` — resolves `GazeInteractor` (MRTK3) or `Camera.main`; calls `HookSpeechEvents()` (auto-subscribes `OnVoiceCommandRecognized` to `SpeechKeywordRecognitionHandler.globalEvent`); starts three coroutines.
- Three coroutines:
  - `LogGazeRoutine` — every `gazeLogInterval=0.5s` writes an `EyeGaze_Interval` row.
  - `ScreenshotRoutine` — every `screenshotInterval=20s` calls `ScreenCapture.CaptureScreenshot("ExperimentScreenshots/POV_<ts>.png")`.
  - `FlushBufferRoutine` — every `flushInterval=5s` writes `writeBuffer` to disk.
- `LogEvent(eventType, pos, rot, timeSinceClick)` — thread-safe `StringBuilder.Append` under `bufferLock`; sanitizes commas/newlines from the event type.
- `OnVoiceCommandRecognized()` — increments counter + log.
- `OnButtonClicked(name)` — increments counter + logs time-since-last-click.
- Lifecycle hooks `OnApplicationPause/Quit/Destroy` → `FinalizeSession(reason)` → emits `SessionEnd_*` / `SessionSummary_*` rows and flushes.

### [SimpleEyeGaze.cs](Experiment%20Metrics/SimpleEyeGaze.cs)
ROS-publishing gaze tracker (RViz/rosbag-friendly).
- Uses MRTK3 `GazeInteractor.rayOriginTransform` to build a `Ray`, `Physics.Raycast(maxRayDistance=5m)`.
- If `requireSpecificObject` and the hit is `objectOfInterest` (or any hit otherwise), buffers the hit point in `_unityPoints` (ring buffer, `maxCloudPoints=2000` with `_startIdx`).
- `publishInterval=0.5s` — publishes:
  1. `hololens/eyegaze_data` (`StringMsg` CSV).
  2. `hololens/eyegaze/point` (`PointStamped`).
  3. `hololens/eyegaze/pointcloud` (`PointCloud2`, manually serialized as 3 × `float32` per point).
- `UnityToRosFLU(u) = new Point(u.z, -u.x, u.y)` — coordinate flip baked in.
- `MakeHeader / UnixNow` — stamps with seconds + nanoseconds.

### [TimeHandler.cs](Experiment%20Metrics/TimeHandler.cs)
Periodic dump of every drone's last interaction time.
- `OnEnable` starts `CollectTimesEveryMinute` coroutine.
- Each cycle: `FetchInteractTimes(cfServer)` — walks `AllCF`, calls `CF_interactable.GetLastInteractionTime()`, formats `"name: yyyy-MM-dd HH:mm:ss.fff"`, logs to console (ROS publish is stubbed out in a comment).

### [GlobalErrorHandler.cs](Experiment%20Metrics/GlobalErrorHandler.cs)
- `[RuntimeInitializeOnLoadMethod(AfterSceneLoad)]` auto-creates a `DontDestroyOnLoad` host.
- Hooks `Application.logMessageReceived`; on `Error|Exception`, publishes `[type] message + stackTrace` as `StringMsg` to `/DEBUG_AR`.
- Wrapped in try/catch to prevent feedback loops.

### [DebugUser.cs](DebugUser.cs)
On-headset visual logger. Lives on `Statexp` GameObject.
- `Text_obj` → `TMP_Text` for in-AR display.
- `Log/LogWarning/LogError` — set the text and color (green/yellow/red), mirror to `Debug.Log*`.
- Falls back gracefully if `Text_obj` is unassigned.

### [SceneEnabler.cs](SceneEnabler.cs)
UI panel toggler — small but central to the user workflow.
- `HideDebugFPS/ShowDebugFPS` — toggles FPS panel + debug canvas.
- `ShowGuide/HideGuide` — tutorial overlay.
- `ShowWayPlace` — flips `manual` and shows/hides the waypoint placement plate (the gesture target for "manual mode" path drawing).
- Used by `CF_server.UI_notify` to surface state changes.

---

## 5. Custom ROS Message

`PathListMsg.cs` (in `Assets/Scripts/Swarm/msg/`) — `Swarm_msgs/PathList`:

```
int     length
nav_msgs/Path[]  pathlist
string[]         names
```

This is the bundle published on `/path_all_starling` (and intended `/path_all_crazyflie`): one entry per drone, with parallel `names[]` indices for the ROS side to match.

---

## 6. End-to-End Flow (single user action)

A canonical run: **User says "draw" → moves a drone → says "publish"**:

1. **Bootstrap** — `DemoQR` detects a QR; sets the WorldLocking anchor. `CF_server.Start` finds `cf1`, registers all ROS publishers, calls `FallBack()` (idle heartbeat).
2. **Discover drones** — voice command (via `SpeechKeywordRecognitionHandler`) calls `CF_server.UseTFfetch()`. That walks `map` TF children and `CreateNewObject` instantiates a colored `cf1` clone per drone, each parented under `ROSExamples`.
3. **Spatial mesh** — voice command calls `ARDmapper.Init_1()` → builds `spatialGrid` from Scene Understanding, publishes `/hololens/out_cloud`.
4. **Start drawing** — user grabs a drone (`CF_interactable.callself()`); `IllustratePath` coroutine begins. Every 0.35 s, if drone moved ≥0.15 m, it appends a `PoseStamped` (via `BuildRosPoseStamped` → `FromROS(inverse=true) → To<FLU>`) and spawns a connected capsule (`SpawnPathPoint`).
5. **Manual mode** — `CF_server.ManualMode()` flips every `CF_interactable.manual=true`; setter halts the coroutine. User calls `AddPathManual` to drop a waypoint at the drone's current location.
6. **Publish** — `CF_server.Publish_Paths()` runs through every drone, color-codes red on collision (`ARDmapper.CheckCollision`), skips colliding drones, and emits one `PathListMsg` to `/path_all_starling` (or its Crazyflie counterpart).
7. **Execute** — user fires `ExecuteAll()` → `/launch "all"`; ROS side executes; meanwhile `MAVobject` instances (if running) lerp their visualizations using incoming `<name>_sim/position`.
8. **Logging in parallel** — `ExperimentLogger` keeps writing CSV rows, `SimpleEyeGaze` keeps publishing gaze, `TimeHandler` dumps interaction times every minute, `GlobalErrorHandler` mirrors any thrown errors to `/DEBUG_AR`.

---

## 7. ROS Topic Map

| Topic | Type | Direction | Published by |
|---|---|---|---|
| `/swarm_status` | `Std.String` | Unity → ROS | CF_server (`Fetch`, `End`, `FallBack`) |
| `/launch` | `Std.String` | Unity → ROS | CF_server (`launch`, `ExecuteAll`) |
| `/emergency` | `Std.String` | Unity → ROS | CF_server (`Emerg`) |
| `/path_all_starling` | `Swarm.PathList` | Unity → ROS | CF_server (`Publish_Paths`) |
| `/path_all_crazyflie` | `Swarm.PathList` | (registered, not published in current code) | CF_server |
| `/navgoals_crazyflie`, `/navgoals_starling`, `/navgoal` | `Geometry.PoseArray` | registered | CF_server |
| `/UNITY/ORIGIN` | `Geometry.PoseStamped` | registered | CF_server |
| `/hololens_pose` | `Geometry.Pose` | registered | CF_server |
| `hololens/interaction_time` | `Std.String` | Unity → ROS | CF_interactable.EndTimer |
| `{name}_path_starling` / `{name}_path_crazyflie` | `Nav.Path` | registered per drone | CF_server.CreateNewObject |
| `{name}_sim/position` | `Geometry.PoseStamped` | ROS → Unity | MAVobject (subscribe) |
| `/hololens/out_cloud` | `Sensor.PointCloud` | Unity → ROS | ARDmapper |
| `hololens/eyegaze_data` | `Std.String` | Unity → ROS | SimpleEyeGaze |
| `hololens/eyegaze/point` | `Geometry.PointStamped` | Unity → ROS | SimpleEyeGaze |
| `hololens/eyegaze/pointcloud` | `Sensor.PointCloud2` | Unity → ROS | SimpleEyeGaze |
| `/DEBUG_AR` | `Std.String` | Unity → ROS | GlobalErrorHandler |
| `/HL_Position` | `Visualization.Marker` | registered | ARDmapper.StartMarkers |

---

## 8. Cross-Script Coupling Summary

```
CF_server  ──owns──►  AllCF dict ◄──reads──  SimulationSetup, TimeHandler
   │                                                   │
   ├──fetches──►  uniformTFROS (FromROS, FindCorrectParentTransform)
   ├──fetches──►  ARDmapper (CheckCollision, Init_1)
   ├──fetches──►  SceneEnabler (UI_notify)
   ├──fetches──►  DebugUser (Statexp)
   └──spawns──►   CF_interactable (one per drone)
                       │
                       ├──reports back──►  CF_server.recently_interacted
                       ├──uses──►  uniformTFROS (FromROS for ROS poses)
                       ├──reads──►  CF_server.Mapping (for parent transform fallback)
                       └──publishes──►  hololens/interaction_time

SimpleEyeGaze ──independent──► ROSConnection
ExperimentLogger ──hooks──► SpeechKeywordRecognitionHandler.globalEvent
                ──finds──► MRTK3 GazeInteractor
GlobalErrorHandler ──auto-created─► hooks Application.logMessageReceived
DemoQR ──drives──► WorldLocking anchor (which uniformTFROS reads)
```

The cleanest mental model: **`CF_server` is the orchestrator, `CF_interactable` is the per-drone behavior, `uniformTFROS` is the math, `ARDmapper` is the world, and the rest are observability layers.** Everything that crosses the Unity↔ROS boundary funnels through `ROSConnection.GetOrCreateInstance()` and the FLU conversion in `uniformTFROS.FromROS` + `.To<FLU>()`/`.From<FLU>()`.
