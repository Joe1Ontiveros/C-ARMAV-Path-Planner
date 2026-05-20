// using System.Collections;
// using System.Collections.Generic;
// using UnityEngine;
// using System;


// ///





// //  USE THIS THE SCENE/UNITY PROJECT WHERE THIS SCRIPT IS LOCATED! 








// //



using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System;
using Unity.Robotics.ROSTCPConnector.ROSGeometry;
using Point = RosMessageTypes.Geometry.PointMsg;
using Unity.Robotics.ROSTCPConnector;
using Path = RosMessageTypes.Nav.PathMsg;
using PoseStamped = RosMessageTypes.Geometry.PoseStampedMsg;
using Pose = RosMessageTypes.Geometry.PoseMsg;
using BoolStringPrimative = RosMessageTypes.Std.StringMsg;
using RosQuart = RosMessageTypes.Geometry.QuaternionMsg;
using Header = RosMessageTypes.Std.HeaderMsg;
using TimeR = RosMessageTypes.BuiltinInterfaces.TimeMsg;
using Str = RosMessageTypes.Std.StringMsg;

public class CF_interactable : MonoBehaviour
{
    private Header header;
    private uniformTFROS Tfr; 
    private DateTime lastInteractionTime;
    private TimeR timeros;
    [SerializeField]
    private MeshRenderer meshRenderer;
    private ROSConnection ros;
    public float interaction_status;
    public GameObject Interactable;
    public CF_server server;
    private List<PoseStamped> cflist = new List<PoseStamped>();
    public Color c1 = Color.white;
    public Color c2 = new Color(0, 0, 1, 1);
    private List<Path> Paths_to_pub = new List<Path>();
    public bool selected = false;
    public bool origin_setup = false;
    private bool ActiveTrack = false;
    private string StringParam;
    private PoseStamped postimed;
    private float timeStart;
    private int timeout = 0;
    private List<Vector3> positions_path = new List<Vector3>();
    private Pose newmsg;
    public Path public_path;
    public List<GameObject> objects_path = new List<GameObject>();
    private BoolStringPrimative ROSMsgStr;
    public string topicname;
    // public bool manual = false;   // REPLACED by property below
    private bool _manual = false;
    public bool manual
    {
        get => _manual;
        set
        {
            if (_manual == value) return;
            _manual = value;

            if (_manual)
            {
                // Disable autonomous tracking immediately
                if (autonomousCoroutine != null)
                {
                    StopCoroutine(autonomousCoroutine);
                    autonomousCoroutine = null;
                }
                ActiveTrack = false;
                debug?.Log("Manual mode ENABLED: autonomous path tracking disabled.");
            }
            else
            {
                debug?.Log("Manual mode DISABLED: autonomous tracking available.");
            }
        }
    }

    private Coroutine autonomousCoroutine; // track running coroutine

    private Transform parentTransform;
    private DebugUser debug;
    private bool timerStarted = false;
    private DateTime interactionStartTime;
    private List<DateTime> startTimes = new List<DateTime>();

    // Add this field to the class to track if path objects have been visualized
    private bool pathVisualized = false;

    void Start()
    {
        if (meshRenderer == null)
        {
            meshRenderer = GetComponent<MeshRenderer>();
        }
        ros = ROSConnection.GetOrCreateInstance();
        timeros = new TimeR(0, 0);
        header = new Header(2, timeros, "world");
        GameObject rosExamplesObject = GameObject.Find("ROSExamples");

        if (rosExamplesObject != null)
        {
            server = rosExamplesObject.GetComponent<CF_server>();
            if (server == null)
            {
                debug.LogError("CF_server component not found on ROSExamples object.");
            }

        }
        Interactable = null; // should be set by program on startup
        Tfr = rosExamplesObject.GetComponent<uniformTFROS>();
        
        debug = GameObject.Find("Statexp")?.GetComponent<DebugUser>();
        if (debug == null)
        {
            debug = gameObject.AddComponent<DebugUser>();
        }
    }
    public void DeleteLast(){
        if (public_path != null && public_path.poses.Length > 0)
        {
            int lastIndex = public_path.poses.Length - 1;
            PoseStamped lastPose = public_path.poses[lastIndex];
            // Remove the last pose from the public_path
            List<PoseStamped> posesList = new List<PoseStamped>(public_path.poses);
            posesList.RemoveAt(lastIndex);
            public_path.poses = posesList.ToArray();
            // Destroy the associated object and trail
            if (objects_path != null && objects_path.Count > lastIndex)
            {
                GameObject lastObject = objects_path[lastIndex];
                if (lastObject != null)
                {
                    LineRenderer lr = lastObject.GetComponent<LineRenderer>();
                    if (lr != null)
                    {
                        GameObject.Destroy(lr);
                    }
                    GameObject.Destroy(lastObject);
                }
                objects_path.RemoveAt(lastIndex);
            }
        }   
    }
    public void DeletePath()
    {
        // Clear all objects in objects_path
        if (objects_path != null)
        {
            foreach (GameObject pathObj in objects_path)
            {
                if (pathObj != null)
                {
                    Destroy(pathObj);
                }
            }
            objects_path.Clear();
        }
        // Reset objects_path as a new list
        objects_path = new List<GameObject>();
        // Reinitialize public_path as a new Path with an empty poses array
        public_path = new Path
        {
            header = new Header { frame_id = "map" },
            poses = Array.Empty<PoseStamped>()
        };
        // Log the deletion for debugging
        debug.Log($"Deleted path objects for {gameObject.name}. All associated objects cleared.");
    }
    public void Update()
    {
        if (origin_setup && gameObject.name == "cf1")
        {
            gameObject.SetActive(false);
        }
        else
        {
            gameObject.SetActive(true);
        } 
    }
    public void UpdateLastInteractionTime()
    {
        lastInteractionTime = DateTime.Now;
    }
    public float CheckTimestampAndAssignValue()
    {
        TimeSpan timeSinceLastInteraction = DateTime.Now - lastInteractionTime;
        double maxThresholdInSeconds = 24 * 60 * 60; // 24 hours in seconds
        double timeInSeconds = timeSinceLastInteraction.TotalSeconds;
        double value = 5.0 - (timeInSeconds / maxThresholdInSeconds) * 5.0;
        value = Math.Clamp(value, 0.0, 5.0); // Ensure the value is within the 0.0 to 5.0 range
        return (float)value;
    }
    public void AppendPath(int i, List<PoseStamped> posestamps, List<GameObject> objects_path)
    {
        i += 1;
        if (Interactable == null)
        {
            debug.LogWarning("Interactable was null. setting anew");
            Interactable = gameObject;
            return;
        }
        if (parentTransform == null)
        {
            parentTransform = Tfr.FindCorrectParentTransform();
            debug.LogWarning("parentTransform was null.  fetched anew.");
            return;
        }

        if (public_path == null)
        {
            debug.LogWarning("public_path is null. Initializing a new path.");
            public_path = new Path
            {
                header = new Header(),
                poses = new PoseStamped[0]
            };
        }
        if (objects_path == null)
        {
            objects_path = new List<GameObject>();
        }

        Vector3 worldPos = Interactable.transform.position;
        Quaternion worldRot = Interactable.transform.rotation;
        Vector3 lastPos = (objects_path.Count > 0) ? objects_path[objects_path.Count - 1].transform.position : worldPos;

        // Always add a new path point, regardless of spacing
        Header header;
        var rosStamped = BuildRosPoseStamped(i, worldPos, worldRot, out header);
        posestamps.Add(rosStamped);

        var pathObj = SpawnPathPoint(i, lastPos, worldPos, worldRot);
        objects_path.Add(pathObj);

        public_path = new Path(header, posestamps.ToArray());

        lastPos = worldPos;
        timeout++;
    }
    public void SetManualMode(bool enable)
    {
        manual = enable; // route through property to ensure side effects
    }

    public void callself()
    {
        if (manual)
        {
            debug.Log("Manual mode active: skipping autonomous coroutine start.");
            return;
        }

        if (Interactable == null)
        {
            Interactable = gameObject;
            debug.LogWarning("Interactable was null. Set to self.");
        }
        if (parentTransform == null)
        {
            if (server != null && server.Mapping != null)
            {
                parentTransform = server.Mapping.transform;
                debug.Log("parentTransform set from server.Mapping");
            }
            else
            {
                parentTransform = Tfr.FindCorrectParentTransform();
                debug.LogWarning("parentTransform was null. Fetched anew.");
            }
        }
        if (parentTransform == null)
        {
            debug.LogError("parentTransform is null and could NOT call self.");
            return;
        }

        if (server != null)
            server.recently_interacted = this;

        ActiveTrack = true;

        if (autonomousCoroutine != null)
            StopCoroutine(autonomousCoroutine);

        autonomousCoroutine = StartCoroutine(IllustratePath());
    }

    public void ManualInstance()
    {
        // Force-disable autonomous mode while placing manually
        if (ActiveTrack)
        {
            ActiveTrack = false;
            if (autonomousCoroutine != null)
            {
                StopCoroutine(autonomousCoroutine);
                autonomousCoroutine = null;
                debug.Log("Stopped autonomous coroutine for manual waypoint.");
            }
        }

        if (parentTransform == null)
            parentTransform = Tfr.FindCorrectParentTransform();
        if (parentTransform == null)
        {
            debug.LogError("ManualInstance: parentTransform is still null.");
            return;
        }
        if (Interactable == null)
            Interactable = gameObject;

        objects_path ??= new List<GameObject>();

        // Recover poses from existing public_path, if any, rather than an isolated list
        List<PoseStamped> currentPoses = new List<PoseStamped>();
        if (public_path != null && public_path.poses != null)
        {
            currentPoses.AddRange(public_path.poses);
        }

        Vector3 worldPos = Interactable.transform.position;
        Quaternion worldRot = Interactable.transform.rotation;
        Vector3 lastPos = (objects_path.Count > 0) ? objects_path[^1].transform.position : worldPos;

        Header header;
        var rosStamped = BuildRosPoseStamped(objects_path.Count, worldPos, worldRot, out header);
        currentPoses.Add(rosStamped);

        var pathObj = SpawnPathPoint(objects_path.Count, lastPos, worldPos, worldRot);
        objects_path.Add(pathObj);

        public_path = new Path(header, currentPoses.ToArray());

        debug.Log($"ManualInstance: Added path point at {worldPos} (total: {objects_path.Count})");
    }

    public void ToggleManual()
    {
        SetManualMode(!manual);
    }

public IEnumerator IllustratePath()
{
    if (manual)
    {
        debug.Log("Manual enabled, breaking...");
        ManualInstance();
        ActiveTrack = false;

        yield break;
    }

    if (!PrepareAndEnsure())
    {
        debug.LogError("parentTransform is null. Cannot illustrate path.");
        yield break;
    }
    const float SPACING = 0.15f;
    const float WAIT_S  = 0.35f;

    var posestamps = new List<PoseStamped>();
    Vector3 lastPos = Interactable.transform.position;
    bool createdAny = false;
    int i = 0;
    timeout = 0;

    debug.Log($"Creating the path for {gameObject.name}...");
    while (ActiveTrack && timeout < 400)
    {
        // Exit immediately if manual is toggled ON during the loop
        if (manual)
        {

            debug.Log("Manual toggled during autonomous tracking. Exiting coroutine.");
            yield break;
                // yield return;
            // return; // get out of this function no matter what
        }

        i++;
        Vector3 worldPos = Interactable.transform.position;
        Quaternion worldRot = Interactable.transform.rotation;
        if (Vector3.Distance(lastPos, worldPos) < SPACING)
        {
            yield return new WaitForSeconds(WAIT_S);
            continue;
        }
        Header header;
        var rosStamped = BuildRosPoseStamped(i, worldPos, worldRot, out header);
        posestamps.Add(rosStamped);

        var pathObj = SpawnPathPoint(i, lastPos, worldPos, worldRot);
        objects_path.Add(pathObj);

        public_path = new Path(header, posestamps.ToArray());
        createdAny = true;
        lastPos = worldPos;
        timeout++;
        yield return new WaitForSeconds(WAIT_S);
    }

    debug.Log($"Exiting Coroutine of {gameObject.name}");
}

/* ====================== Helpers (max 3) ====================== */
// #0: Prep containers and ensure Interactable/parentTransform
private bool PrepareAndEnsure()
{
    if (public_path != null) DeletePath();
    if (public_path == null)
    {
        debug.LogWarning("public_path is null. Initializing a new path.");
        public_path = new Path { header = new Header(), poses = new PoseStamped[0] };
    }

    if (objects_path == null) objects_path = new List<GameObject>();
    objects_path.Clear();

    if (Interactable == null)
    {
        Interactable = gameObject;
        debug.LogWarning("Interactable was null. Set to self.");
    }

    if (parentTransform == null)
    {
        if (server != null && server.parentTransform != null)
        {
            parentTransform = server.parentTransform;
            debug.Log("parentTransform set from server.Mapping");
        }
        else
        {
            parentTransform = Tfr.FindCorrectParentTransform();
            debug.LogWarning("parentTransform was null. Fetched anew.");
        }
    }

    return parentTransform != null;
}

// #1: Build a ROS-compatible PoseStamped via FromROS
private PoseStamped BuildRosPoseStamped(int index, Vector3 worldPos, Quaternion worldRot, out Header header)
{
    (Vector3 rosPos, Quaternion rosRot) = Tfr.FromROS(worldPos, worldRot, true); // return the reversed of the position (ROS-relative)

    // Convert to FLU before crafting Pose
    Point posFLU = rosPos.To<FLU>();
    RosQuart rotFLU = rosRot.To<FLU>();

    var stamp = new TimeR((uint)(index + 1), (uint)index);
    header = new Header { stamp = stamp, frame_id = "map" };

    var rosPose = new Pose(posFLU, rotFLU);
    return new PoseStamped(header, rosPose);
}

// #2: Spawn/visualize a capsule, color by spacing & collisions, and link to previous
private GameObject SpawnPathPoint(int index, Vector3 lastWorldPos, Vector3 worldPos, Quaternion worldRot)
{
    GameObject pathobj = GameObject.CreatePrimitive(PrimitiveType.Capsule);
    pathobj.name = $"Path_{gameObject.name}_";
    pathobj.transform.localScale -= new Vector3(0.99f, 0.99f, 0.99f);
    pathobj.transform.position = worldPos;
    pathobj.transform.rotation = worldRot;

    // Ensure a line is drawn between every consecutive pair of points
    if (objects_path.Count > 0)
    {
        LineRenderer lr = pathobj.AddComponent<LineRenderer>();
        lr.material = new Material(Shader.Find("Sprites/Default"));
        lr.startColor = c1;
        lr.endColor = c2;
        lr.startWidth = 0.0009f;
        lr.endWidth = 0.0009f;
        lr.positionCount = 2;
        lr.SetPosition(0, objects_path[objects_path.Count - 1].transform.position);
        lr.SetPosition(1, pathobj.transform.position);
    }

    // REMOVED 'objects_path.Add(pathobj);' because it's called by callers already.

    return pathobj;
}
    public void StartTimer()
    {
        if (!timerStarted)
        {
            interactionStartTime = DateTime.Now;
            timerStarted = true;
            startTimes.Add(interactionStartTime); // we add  the start time to the list
            debug.Log($"Interaction timer started at {interactionStartTime}");
        }
        else
        {
            debug.Log("Timer already started, ignoring subsequent triggers.");
        }
    }
    public DateTime GetLastInteractionTime()
    {
        return lastInteractionTime;
    }
    public void EndTimer()
    {
        if (timerStarted)
        {
            DateTime interactionEndTime = DateTime.Now;
            TimeSpan elapsedTime = interactionEndTime - interactionStartTime;
            timerStarted = false;
            // craft the string to publish
            string craftedMessage = $"Start Time: {interactionStartTime}, End Time: {interactionEndTime}, Total Time: {elapsedTime.TotalSeconds} seconds \n";
            debug.Log($"Interaction timer ended at {interactionEndTime}. Elapsed time: {elapsedTime.TotalSeconds} seconds.");
            debug.Log($"Publishing crafted message: {craftedMessage}");
            // publish the crafted message to a ROS topic
            PublishInteractionTime(craftedMessage);
        }
        else
        {
            debug.LogWarning("Timer was not started. Cannot end timer.");
        }
    }
    private void PublishInteractionTime(string message)
    {
        if (ros == null)
        {
            debug.LogError("ROSConnection instance is null. Cannot publish interaction time.");
            return;
        }
        Str msg = new Str(message);
        ros.Publish("hololens/interaction_time", msg); // Replace "/interaction_time" with your desired topic name
        debug.Log($"Published interaction time message: {message}");
    }
    public (Pose, Pose) Waypoint_Select()
    {
        selected = true;
        (Pose, Pose) waypoints = GetFirstAndLastPoses();
        selected = false;
        return waypoints;
    }
    public (Pose, Pose) GetFirstAndLastPoses()
    {
        if (objects_path == null || objects_path.Count == 0)
        {
            return (null, null);
        }
        Pose firstPose = new Pose
        {
            position = objects_path[0].transform.position.To<FLU>(),
            orientation = objects_path[0].transform.rotation.To<FLU>()
        };
        Pose lastPose = new Pose
        {
            position = objects_path[objects_path.Count - 1].transform.position.To<FLU>(),
            orientation = objects_path[objects_path.Count - 1].transform.rotation.To<FLU>()
        };
        objects_path[0].GetComponent<MeshRenderer>().material.color = Color.blue;
        objects_path[objects_path.Count - 1].GetComponent<MeshRenderer>().material.color = Color.red;
        return (firstPose, lastPose);
    }
}