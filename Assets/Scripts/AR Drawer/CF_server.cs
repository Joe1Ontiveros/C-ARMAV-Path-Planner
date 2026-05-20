using System.Collections;
using System.Collections.Generic;
using UnityEngine;
// using Console;
using System;
using Unity.Robotics.ROSTCPConnector;
using Unity.Robotics.ROSTCPConnector.ROSGeometry;
using Point = RosMessageTypes.Geometry.PointMsg;
using Path = RosMessageTypes.Nav.PathMsg;
using PoseStamped = RosMessageTypes.Geometry.PoseStampedMsg;
using PoseArray = RosMessageTypes.Geometry.PoseArrayMsg;
using poseROS = RosMessageTypes.Geometry.PoseMsg;
using Quart = RosMessageTypes.Geometry.QuaternionMsg;
using Random = System.Random;
using Str = RosMessageTypes.Std.StringMsg;
using PathList = RosMessageTypes.Swarm.PathListMsg;
using Empty = RosMessageTypes.Std.EmptyMsg;
using TimeR = RosMessageTypes.BuiltinInterfaces.TimeMsg;
using Marker = RosMessageTypes.Visualization.MarkerMsg;
using TMPro;
public class CF_server : MonoBehaviour
{
    [SerializeField]
    public SceneEnabler UI_notify;

    protected ROSConnection ros;
    protected TimeR timeros;
    public Dictionary<string, GameObject> AllCF = new Dictionary<string, GameObject>(); // for keeping track of the crazyflies in the game scene, public access needed
    protected Random rand = new Random();
    private uniformTFROS Tfr;
    protected GameObject Hololens; // set it to be the default camera of the scene by default (hololens view)
    private Quaternion OrientRS;
    private Marker mark = null;
    private DebugUser debug;
    public int DroneType; // 0 is crazyflie, 1 is mavstarling, 2+ defaults to crazyflie
    List<GameObject> objlist = new List<GameObject>();
    // List<Vector3> objvectors = new List<Vector3>();
    List<poseROS> cflist = new List<poseROS>();
    List<string> nametrack = new List<string>();
    [SerializeField]
    private bool emergency = false;
    public Color color;
    public GameObject root;
    public List<string> Allnames = new List<string>();
    private GameObject childtf = null;
    private Vector3 HLpose;
    public bool manualset = false;
    private bool swarm_nav = false;
    private Transform cachedParentTransform = null;
    private List<Color> selectedColors = new List<Color>();
    // helper/temp-declared vars
    public Transform parentTransform;
    private GameObject cfx;
    private GameObject cfxr;
    private TMP_Text textMesh;
    private List<GameObject> selectedCFs;
    private List<string> selectedCFNames;
    private GameObject origin_p;
    private List<Path> paths_crazyflie = new List<Path>();
    private List<string> cf_ids = new List<string>();
    public CF_interactable recently_interacted;
    // scene object to use: 
    [SerializeField]
    public ARDmapper Mapping;
    // Start is called before the first frame update
    // sets a world-anchor at the base of the optitrack node, so evey other object is relatively positioned to it, 
    // rather than to the hololens 2;
    void Start()
    {

        root = GameObject.Find("cf1");

        
        ros = ROSConnection.GetOrCreateInstance(); // Get ROS connection static instance
        RegisterPublisherSafely<Str>("/swarm_status");
        RegisterPublisherSafely<Str>("/launch");
        RegisterPublisherSafely<PathList>("/path_all");
        RegisterPublisherSafely<Str>("/emergency");
        RegisterPublisherSafely<PathList>("/path_all_crazyflie");
        RegisterPublisherSafely<PathList>("/path_all_starling");
        RegisterPublisherSafely<PoseArray>("/navgoals_crazyflie");
        RegisterPublisherSafely<PoseStamped>("/UNITY/ORIGIN");
        RegisterPublisherSafely<Str>("hololens/interaction_time");
        RegisterPublisherSafely<PoseArray>("/navgoals_starling");
        // ros.RegisterRosService<Str>("/enable_execution_hl2",HandleExpMode);
        RegisterPublisherSafely<poseROS>("/hololens_pose");
        RegisterPublisherSafely<PoseArray>("/navgoal"); // publish an array of nav goal position for each drone
        debug = GameObject.Find("Statexp")?.GetComponent<DebugUser>();
        if (debug == null)
        {
            debug = gameObject.AddComponent<DebugUser>();
        }
        FallBack();
        origin_p = GameObject.Find("ROSExamples");
        if (origin_p == null)
        {
            origin_p = this.gameObject; // Fallback to the object this script is attached to
        }
        Tfr = origin_p.GetComponent<uniformTFROS>();
        UI_notify = origin_p.GetComponent<SceneEnabler>();
        Mapping = origin_p.GetComponent<ARDmapper>();
        if (Mapping == null)
        {
            debug.LogError("ARDmapper component not found on ROSExamples GameObject.");
        }
        if (root == null)
        {
            debug.Log("failed to find cf1 root ");   
        }
        AllCF.Add(root.name, root);
        Allnames.Add(root.name);
    }
    void GenerateMapHierarchy()
    {
        // check if the hierarchy already exists
        Transform worldTracking = GameObject.Find("WorldLocking")?.transform;
        if (worldTracking == null)
        {
            worldTracking = new GameObject("WorldLocking").transform;
        }
        Transform trackables = worldTracking.Find("Trackables");
        if (trackables == null)
        {
            trackables = new GameObject("Trackables").transform;
            trackables.SetParent(worldTracking);
        }
        Transform arMarker = trackables.Find("ARMarker");
        if (arMarker == null)
        {
            arMarker = new GameObject("ARMarker").transform;
            arMarker.SetParent(trackables);
            arMarker.position = arMarker.position; // Adjust by 0.2032m on the y-axis
        }

        Transform rosExamples = arMarker.Find("ROSExamples");
        if (rosExamples == null)
        {
            rosExamples = new GameObject("ROSExamples").transform;
            rosExamples.SetParent(arMarker);
        }
        // Set the orientation of the parent to match the "map" GameObject
        Transform mapTransform = rosExamples.Find("map");
        if (mapTransform == null)
        {
            mapTransform = new GameObject("map").transform;
            mapTransform.SetParent(rosExamples);
        }
        // Set the position of the hierarchy to (0.5, 0.5, 0)
        worldTracking.position = new Vector3(0.5f, 0.5f, 0);
        // Attach a copy of root called starling_test_1
        GameObject emptyObject = new GameObject("starling_test_1");
        emptyObject.transform.SetParent(mapTransform);
        emptyObject.transform.localPosition = new Vector3(-0.05f, 1f, 0.05f);
        debug.Log("Map hierarchy created with WorldLocking, Trackables, ARMarker, ROSExamples, and map.");
    }

    bool RegisterPublisherSafely<T>(string topicname) where T : Unity.Robotics.ROSTCPConnector.MessageGeneration.Message
    {
        // de-registers and registers existing topics in-case of existing server instance
        // ros.Unsubscribe(topicname);
        // }   
        ros.RegisterPublisher<T>(topicname);
        return true;
    }
    public void UseTFfetch()
    {

        if (root != null)
        {
            root.SetActive(true);
        }
        else
        {
            debug.Log("root/root not found in UseTFfetch.");
        }
        childtf = GameObject.Find("map");
        if (childtf != null)
        {
            Debug.Log("handling object detected");
            debug.Log("handling object detected");
            if (childtf.name != "cf1" && childtf.name != "CF1")
            {
                HandlePreMapObject(childtf);
            }
        }
        else
        {
            debug.Log("map TF was not found!");
            debug.Log("map tf not found");
        }
        if (root != null)
        {
            root.SetActive(false);
        }

    }

    void ProcessChildren()
    {
        for (int i = 0; i < childtf.transform.childCount; i++)
        {
            GameObject cfx = childtf.transform.GetChild(i).gameObject;
            debug.Log($"Child read: {cfx.name}");
            if (cfx.name.Contains("cf"))
            {
                HandleCrazyFlie(cfx);
            }
            else if (cfx.name.Contains("map"))
            {
                HandlePreMapObject(cfx); // USE THE NED FRAME AS THE ORIGINs
            }
            else if (cfx.name.Contains("HoloLens"))
            {
                HandleHoloLensObject(cfx);
            }
        }
    }
    void HandleCrazyFlie(GameObject cfx)
    {
        if (AllCF.TryGetValue(cfx.name, out GameObject cfxobj))
        {
            debug.Log($"Found the object for detected MAV: {cfx.name}");
            UpdateExistingObject(cfx, cfxobj);
        }
        else
        {
            CreateNewObject(cfx, true);
        }
    }

    void HandlePreMapObject(GameObject cfxr)
    {
        if (cfxr != null)
        {
            for (int i = 0; i < cfxr.transform.childCount; i++)
            {
                GameObject cfx = cfxr.transform.GetChild(i).gameObject;
                if (AllCF.TryGetValue(cfx.name, out GameObject cfxobj))
                {
                    debug.Log($"Found the object for detected STARLING: {cfx.name}");
                    UpdateExistingObject(cfx, cfxobj);
                }
                else
                {
                    Debug.Log("making new MAV object...");
                    CreateNewObject(cfx);
                }
            }
        }
        else
        {
            debug.Log("cfxr is null.");
        }
    }
    void HandleHoloLensObject(GameObject cfx)
    {
        HLpose = cfx.transform.position;
        debug.Log("Recorded the position of the HoloLens 2");
        
    }
    // set to parent for the study only to have set positions/avoid errors 
    void UpdateExistingObject(GameObject cfx, GameObject cfxobj)
    {
        // Prevent continuous offset addition by always computing position relative to parent, not accumulating
        Vector3 unityWorldPosition = cfx.transform.position;
        Vector3 localPosition;
        if (parentTransform != null)
        {
            // Set position relative to parent, not adding to current position
            localPosition = parentTransform.position;
        }
        else
        {
            localPosition = unityWorldPosition;
        }
        // Ensure Y is slightly above 0 (0.25)
        localPosition.y = 0.25f;
        Quaternion localRotation = cfx.transform.rotation;
        // Directly set the object's position and rotation (no accumulation)
        cfxobj.transform.position = localPosition;
        cfxobj.transform.rotation = localRotation;
    }
    Color GetBrightRandomColor()
    {
        bool colorExists = true;
        while (colorExists)
        {
            float r = UnityEngine.Random.Range(0.5f, 1f);
            float g = UnityEngine.Random.Range(0.5f, 1f);
            float b = UnityEngine.Random.Range(0.5f, 1f);
            color = new Color(r, g, b);
            // see if the color already exists in the list of selected colors
            if (!selectedColors.Contains(color))
            {
                colorExists = false;
                selectedColors.Add(color);
            }
        }
        return color;
    }
    void CreateNewObject(GameObject cfx, bool cf_type = false)
    {
        debug.Log($"Creating new object---> {cfx.name}");
        debug.Log($"Original position: {cfx.transform.position}, rotation: {cfx.transform.rotation.eulerAngles}");
        parentTransform = Tfr.FindCorrectParentTransform();
        if (parentTransform.position.y < 0)
        {
            if (parentTransform != null)
            {
                parentTransform.position = new Vector3(parentTransform.position.x,0, parentTransform.position.z);
            }
        }
        if (root != null && parentTransform != null && cf_type == false)// starling transformations
        {
            (Vector3 localPosition, Quaternion localRotation) = Tfr.FromROS(cfx.transform.position, cfx.transform.rotation,false);
            GameObject cfxr = Instantiate(root, localPosition, localRotation, parentTransform);
            Renderer renderer = cfxr.GetComponent<Renderer>();
            if (renderer != null)
            {
                Color randomColor = GetBrightRandomColor();
                // Enable MeshRenderer for cfxr and all its children
                MeshRenderer meshRenderer = cfxr.GetComponent<MeshRenderer>();
                if (meshRenderer != null)
                {
                    meshRenderer.enabled = true;
                }
                foreach (MeshRenderer childMeshRenderer in cfxr.GetComponentsInChildren<MeshRenderer>(true))
                {
                    childMeshRenderer.enabled = true;
                }
                renderer.material.color = randomColor;
                renderer.material.SetColor("_WireColor", randomColor);
            }
            // Set the name of the new object to match the original
            cfxr.name = cfx.name;
            string topicname = $"{cfx.name}_path_starling"; // ending tag denotes if its a starling or crazyswarm MAV
            ros.RegisterPublisher<Path>(topicname);
            // new obj's position and rotation
            debug.Log($"New object position: {cfxr.transform.position}, rotation: {cfxr.transform.rotation.eulerAngles}");
            debug.Log($"New object's parent: {cfxr.transform.parent.name}");
            // Update the text component if it exists
            TMP_Text textMesh = cfxr.GetComponentInChildren<TMP_Text>();
            if (textMesh != null)
            {
                textMesh.text = cfx.name;
                textMesh.color = Color.red;
            }
            else
            {
                debug.LogWarning("TMP_Text component not found on the instantiated object.");
            }
            AllCF[cfx.name] = cfxr;
            Allnames.Add(cfx.name);
            // check for nullity
            if (AllCF[cfx.name] == null)
            {
                Debug.LogError($"Failed to add starling to the stack -> {cfx.name}");
            }
            debug.Log($"Successfully created interactable object for {cfx.name}, added to dictionary");
        }
        else
        {
            if (root == null)
                debug.Log("Root prefab is not assigned.");
            else
            {
                Vector3 unityWorldPosition = cfx.transform.position;
                Quaternion localRotation = cfx.transform.rotation;
                GameObject cfxr = Instantiate(root, unityWorldPosition, localRotation);
                Renderer renderer = cfxr.GetComponent<Renderer>();
                if (renderer != null)
                {
                    Color randomColor = GetBrightRandomColor();
                    renderer.material.color = randomColor;
                    renderer.material.SetColor("_WireColor", randomColor);
                }
                // Set the name of the new object to match the original
                cfxr.name = cfx.name;
                string topicname = $"{cfx.name}_path_crazyflie"; // ending tag denotes if its a starling or crazyswarm MAV
                ros.RegisterPublisher<Path>(topicname);
                // new obj's position and rotation
                debug.Log($"New object position: {cfxr.transform.position}, rotation: {cfxr.transform.rotation.eulerAngles}");
                debug.Log($"New object's parent: {cfxr.transform.parent.name}");
                // Update the text component if it exists
                TMP_Text textMesh = cfxr.GetComponentInChildren<TMP_Text>();
                if (textMesh != null)
                {
                    textMesh.text = cfx.name;
                    textMesh.color = Color.red;
                }
                else
                {
                    debug.LogWarning("TMP_Text component not found on the instantiated object.");
                }
                AllCF[cfx.name] = cfxr;
                Allnames.Add(cfx.name);
                debug.Log($"Successfully created interactable object for {cfx.name}, added to dictionary");
                // brute force add this to recently interacted for study ; 
                recently_interacted = cfxr.GetComponent<CF_interactable>();
            }
        }
    }

    public void disable_nav()
    {
        // disable nav goal publishing:
        swarm_nav = false;
        debug.Log("disabled nav_goal tasking for swarms");
    }
    public void AddPathManual()
    {
        // fetch the SELECTED object
        // then call appendpath() on it 
        if (recently_interacted == null)
        {
            debug.LogError("No object recently interacted..");
            return;
        }
        recently_interacted.ManualInstance();
    }
    public void RemovePathManual()
    {
        if (recently_interacted == null)
        {
            debug.LogError("No object recently interacted..");
            return;
        }
        recently_interacted.DeleteLast();
        debug.Log("succesfully removed the last placaed point");
    }
    public void ManualMode()
    {
        if (manualset == true)
        {
            manualset = false;
            debug.Log("set manual mode to false");
        }
        else
        {
            manualset = true;
            debug.Log("set manual mode to true");
        }
        foreach (KeyValuePair<string, GameObject> cf in AllCF)
        {
            CF_interactable cfInteractable = cf.Value.GetComponent<CF_interactable>();
            if (cfInteractable != null && manualset == true)
            {
                cfInteractable.manual = true;
            }
            else if (cfInteractable != null && manualset == false)
            {
                cfInteractable.manual = false;
            }
        }
    }
    private void FallBack()
    {
        // debug.Log("fallback called; no update was sent t/o the ros-side");
        if (emergency == false)
        {
            ros.Publish("/swarm_status", new Str("..."));
        }
        else
        {
            Emerg();
        }
    }
    public void launch()
    { // broadcast that we want to execute the uploaded trajectories (calls Fetch first then broadcast)
        debug.Log("Executing takeoff and land for the swarm");
        ros.Publish("/launch", new Str("DEMO"));
        FallBack();
    }
    void callback_emergency(Empty response)
    {
        debug.Log("Crazyswarm emergency ros service succesfully called");
    }
    public void Emerg()
    {// broadcast the emergency status in /swarm_stauts for the ros/linux side;
        debug.Log("the emergency function was called, broadcasting to swarm");
        //emergency = true; --> ENALBE IN CRAZYSWARM, DISABLED IN STARLING (WE HAVE REMOTE FAILSAFE)
        ros.Publish("/emergency", new Str("EM"));
    }
    public void ExecuteAll()
    { // broadcast that we want to execute the uploaded paths (calls Fetch first then broadcast)
        debug.Log("Executing swarm paths");
        if (swarm_nav = false)
        {
            ros.Publish("/launch", new Str("all"));// signals to MAVs to use the uploaded paths 
        }
        else
        {
            ros.Publish("/launch", new Str("all_nav")); // nav signals to MAVs to use nav goal and use the uplaoded pose arrays
        }

        FallBack();
    }
    public void Fetch()
    { // broadcast that a new path all topic was released
        debug.Log("calling fetch for the ros side [new path published]");
        ros.Publish("/swarm_status", new Str("fetch"));
        FallBack();
    }
    public void End()
    {
        debug.Log("calling end for swarm trajectories on the ros side [new path published]");
        ros.Publish("/swarm_status", new Str("end"));
        FallBack();
    }
    private DateTime interactionStartTime;
    private bool timerStarted = false;
    private List<DateTime> startTimes = new List<DateTime>(); // List to track all start times


    public void CullStrayPaths()
    {
        // Find and destroy only truly stray paths
        GameObject[] allobjs = UnityEngine.Object.FindObjectsOfType<GameObject>();
        foreach (GameObject obj in allobjs)
        {
            if (obj.activeInHierarchy && obj.name.Contains("Path_"))
            {
                Destroy(obj);
            }
        }
        debug.Log("removed all stray objects");
        UseTFfetch();
    }
    private bool isCF1Hidden = false; // Global flag to track CF1 visibility
    public void AprilTagORIGIN()
    {
        GameObject cf1 = GameObject.Find("CF1") ?? GameObject.Find("cf1");
        if (cf1 != null && !isCF1Hidden) // Check if CF1 exists and is not already hidden
        {
            Debug.Log("Found CF1 object - hiding it...");
            cf1.SetActive(false);
            isCF1Hidden = true; // Set the flag to prevent re-enabling CF1
            cf1.GetComponent<CF_interactable>().origin_setup = true;
            // Also remove from the AllCF dictionary if present
            if (AllCF.ContainsKey("CF1") || AllCF.ContainsKey("cf1"))
            {
                string key = AllCF.ContainsKey("CF1") ? "CF1" : "cf1";
                AllCF.Remove(key);
                Debug.Log($"Removed {key} from AllCF dictionary");
            }
        }
        GameObject OriginMark = GameObject.Find("NewOrigin");
        if (OriginMark == null)
        {
            debug.LogError("NewOrigin not found - cannot set April Tag origin");
            return;
        }
        var tempTransform = new GameObject().transform;
        tempTransform.parent = OriginMark.transform; // Anchor is parented to the detected QR Code transform with a position offset
        tempTransform.localPosition = Vector3.zero;
        tempTransform.localRotation = Quaternion.Euler(0, 0, 0); // Rotate OriginMark by 90 degrees on the y-axis
        tempTransform.parent = null;
        transform.parent = tempTransform;
        tempTransform.position = OriginMark.transform.position;
        tempTransform.rotation = OriginMark.transform.rotation;
        debug.Log("April Tag tracked OBJ rotated");
    }
    /*─────────────────────────────────────────────────────────────*/
    /*  main publisher for MAV PATHS                                       
    /*─────────────────────────────────────────────────────────────*/
    public void Publish_Paths()
    {
        Transform parentTf = Tfr.FindCorrectParentTransform();
        Vector3 originPos = parentTf ? parentTf.position : Vector3.zero;
        var pathsCF = new List<Path>();
        var pathsST = new List<Path>();
        var idsCF = new List<string>();
        var idsST = new List<string>();
        foreach (KeyValuePair<string, GameObject> kv in AllCF)
        {
            CF_interactable inter = kv.Value.GetComponent<CF_interactable>();
            if (inter == null || inter.public_path == null ||
                inter.public_path.poses == null || inter.public_path.poses.Length == 0)
                continue;   // nothing to send

            // Reset color before collision check
            if (inter.objects_path != null)
            {
                foreach (var obj in inter.objects_path)
                {
                    var rend = obj.GetComponent<Renderer>();
                    if (rend != null)
                    {
                        rend.material.color = Color.white; // or your default color
                    }
                }
            }

            int i = 0;
            var posut = inter.public_path.poses;
            bool hasCollision = false;
            foreach (var poseStamped in posut)
            {
                Vector3 pos = poseStamped.pose.position.From<FLU>();
            if (Mapping != null && Mapping.CheckCollision(pos))
                {
                    Debug.Log($"Collision detected for {kv.Key} at {pos}");
                    hasCollision = true;
                    var cfInteractable = kv.Value.GetComponent<CF_interactable>();
                    if (cfInteractable != null && cfInteractable.objects_path != null && i < cfInteractable.objects_path.Count)
                    {
                        var rend = cfInteractable.objects_path[i].GetComponent<Renderer>();
                        if (rend != null)
                        {
                            rend.material.color = Color.red;
                        }
                    }
                    break;
                }
                i++;
            }
            if (hasCollision)
                continue;
            Path outPath = new Path(inter.public_path.header, posut);
            if (kv.Key.Contains("cf"))          // Crazyflie bucket
            {
                pathsCF.Add(outPath);
                idsCF.Add(kv.Key);
            }
            else                                // Starling / PX4 bucket
            {
                pathsST.Add(outPath);
                idsST.Add(kv.Key);
            }
        }
        if (pathsST.Count > 0)
            ros.Publish("/path_all_starling",
                new PathList(pathsST.Count, pathsST.ToArray(), idsST.ToArray()));

        Debug.Log("Paths published with single parent-origin offset.");
    }
    private bool CheckPathForCollisions(Path path)
    {
        Debug.Log($"Checking path for collisions");
        foreach (PoseStamped poseStamped in path.poses)
        {
            Vector3 position = poseStamped.pose.position.From<FLU>();
            // Call ARDmapper's collision check
            if (Mapping != null && Mapping.CheckCollision(position))
            {
                debug.Log($"CALLED COLLISION CHECK FOR {position}");
                return true;
            }
        }
        return false;
    }
    public bool CheckPath()
    {
        Debug.Log("Checking collisions for ALL paths");
        foreach (KeyValuePair<string, GameObject> cf in AllCF)
        {
            if (cf.Value == null)
            {
                Debug.LogWarning($"GameObject is null for CF {cf.Key}");
                continue;
            }
            CF_interactable interactable = cf.Value.GetComponent<CF_interactable>();
            if (interactable == null)
            {
                Debug.LogWarning($"CF_interactable component missing on {cf.Key}");
                continue;
            }
            if (interactable.public_path == null || interactable.public_path.poses == null)
            {
                Debug.LogWarning($"public_path or poses is null for {cf.Key}");
                continue;
            }
            foreach (PoseStamped posed in interactable.public_path.poses)
            {
                Vector3 pos = posed.pose.position.From<FLU>();
                // Cap Z to 3 feet (0.9144 meters)
                if (pos.z > 0.9144f)
                {
                    pos.z = 0.9144f;
                }
                if (SpatialCollide(pos))
                {
                    debug.Log($"Collision detected for CF: {cf.Key}");
                    return true;
                }
            }
        }
        return false;
    }
    public bool SpatialCollide(Vector3 pointofcontact)
    {
        if (Mapping == null)
        {
            Debug.LogWarning("Mapping is null in SpatialCollide");
            return false;
        }
        return Mapping.CheckCollision(pointofcontact);
    }
    public void Delete_Paths()
    {
        debug.Log("path deletion called");
        foreach (KeyValuePair<string, GameObject> cf in AllCF)
        {
            if (cf.Value == null)
            {
                debug.LogError($"ERROR ON DELETE_PATHS: GameObject is null for CF {cf.Key}");
                continue;
            }
            var cfInteractable = cf.Value.GetComponent<CF_interactable>();
            if (cfInteractable == null)
            {
                debug.LogError($"ERROR ON DELETE_PATHS: CF_interactable is null for CF {cf.Key}");
                continue;
            }
            // --- remove the old visual/mesh path ------------------------------
            cfInteractable.DeletePath();
            // --- QUICK-FIX: ensure public_path is never null -------------------
            cfInteractable.public_path = new Path
            {
                header = new RosMessageTypes.Std.HeaderMsg             // optional – keep your usual frame_id
                {
                    frame_id = "map"
                },
                poses = Array.Empty<PoseStamped>()                      // safe, empty array
            };
            debug.Log($"accessed {cf.Value.name} for deletion of path and re-initialised");
        }
        debug.Log("all paths were deleted");
        CullStrayPaths();
        debug.Log("stray paths were deleted");
    }

    // the major issue is the invertion of X and Z axis on the unity side for outgoing paths
    // east-side facing elements and bootup : 
}
