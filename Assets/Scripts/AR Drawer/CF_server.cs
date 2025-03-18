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
using PointCloud = RosMessageTypes.Sensor.PointCloudMsg;
using Empty = RosMessageTypes.Std.EmptyMsg;
using TimeR = RosMessageTypes.BuiltinInterfaces.TimeMsg;
using Marker = RosMessageTypes.Visualization.MarkerMsg;
// handles the main functions for CrazySwarm/Communication between the HoloLens 3D objects, and its associated MAV.
using TextMeshProUGUI = TMPro.TextMeshProUGUI;
using TMPro;

// QR/CODE/origin handlers:

// using Microsoft.MixedReality.OpenXR.ARSubsystems;
using System;
using Unity.Collections;
using UnityEngine;
// using UnityEngine.XR.ARFoundation;





public class CF_server : MonoBehaviour
{
    [SerializeField]
    public SceneEnabler UI_notify;
    protected ROSConnection ros;
    protected TimeR timeros;
    public Dictionary<string, GameObject> AllCF = new Dictionary<string, GameObject>(); // for keeping track of the crazyflies in the game scene, public access needed
    protected Random rand = new Random();
    protected GameObject cube; // temp ref for in-game objects
    protected GameObject Hololens; // set it to be the default camera of the scene by default (hololens view)
    private Quaternion OrientRS;
    private Marker mark = null;
    public string mocap_mode = "def";
    protected GameObject Boundary;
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
    private GameObject HoloLensPOS;
    private Vector3 HLpose;
    private bool swarm_nav = false;
    private List<Color> selectedColors = new List<Color>();

    // helper/temp-declared vars
    private Transform parentTransform;
    private GameObject cfx;
    private GameObject cfxr;
    // private GameObject cfxr;
    private GameObject starling; 
    public bool individual = false;
    private bool test = false;
    private TMP_Text textMesh;

    private List<GameObject> selectedCFs;
    private List<string> selectedCFNames;
    private GameObject origin_p;
    private bool experimental;
    private List<Path> paths_crazyflie = new List<Path>();
    private List<Path> paths_starling = new List<Path>();
    private List<string> cf_ids = new List<string>();
    private List<string> starling_ids = new List<string>();

    // Start is called before the first frame update
    // sets a world-anchor at the base of the optitrack node, so evey other object is relatively positioned to it, 
    // rather than to the hololens 2;
    void TEST_CF(){
        if(!AllCF.ContainsKey("cf1")){ // demo/sim mode for two crazyflies 
            GameObject cfob = GameObject.Find("cf1"); // temp ref for getting position -> ensure baselink is the only one
            
            // AllCF.Add(cfob.name,cfob);
            // for testing only:
            AllCF.Add("cf1",cfob);
            Allnames.Add("cf1");
            // GameObject cfobr = GameObject.Find("cf4"); // temp ref for getting position -> ensure baselink is the only one
            // AllCF.Add("cf4",cfobr);
            // Allnames.Add("cf4");
            // Allnames.Add(cfob.name);
            // debug.Log("Test mode is true, no-TF fetch called");
        } // for object in the world tag , tag the ones called "cf#" as cf for ease of access later , maybe use a dictionary?
    }
    public void set_test(){
        if(test == false){
            test = true;
        }
        else{
            test = false;
        }
    }
    void Start()
    {   
        ros = ROSConnection.GetOrCreateInstance(); // Get ROS connection static instance
        ros.RegisterPublisher<Str>("/swarm_status");
        ros.RegisterPublisher<Str>("/launch");
        ros.RegisterPublisher<PathList>("/path_all");
        ros.RegisterPublisher<Str>("/emergency");

        ros.RegisterPublisher<PathList>("/path_all");
        ros.RegisterPublisher<poseROS>("/hololens_pose");
        ros.RegisterPublisher<PathList>("/path_all_crazyflie");
        ros.RegisterPublisher<PathList>("/path_all_starling");
        ros.RegisterPublisher<PoseArray>("/navgoals_crazyflie");
        ros.RegisterPublisher<PoseArray>("/navgoals_starling");
        // ros.RegisterRosService<Str>("/enable_execution_hl2",HandleExpMode);
        ros.RegisterPublisher<poseROS>("/hololens_pose");
        ros.RegisterPublisher<poseROS>("/mav_sim_service");
        ros.RegisterPublisher<PoseArray>("/navgoal"); // publish an array of nav goal position for each drone
        debug = GameObject.Find("Statexp")?.GetComponent<DebugUser>();
        if (debug == null)
        {
            debug = gameObject.AddComponent<DebugUser>();
        }
        FallBack();
        origin_p = GameObject.Find("ROSExamples");
        root = GameObject.Find("cf1");
            
        mocap_mode="SwarmTF";
        AllCF.Add(root.name,root);
        Allnames.Add(root.name);
        // await a few seconds to load/ge
        // UseTFfetch(); // attempt first fetch at start
    }

    // redone TF-fetch function(s):


  
    public void HandleExpMode(Str msg){
        if(msg.data == "enable"){
            experimental = false;
        }
        else{
            experimental = true;
        }
    }

    public void UseTFfetch()
    {
        GameObject cf1 = GameObject.Find("cf1");
        if (cf1 != null)
        {
            cf1.SetActive(true);
        }
        childtf = GameObject.Find("map");
        if (childtf != null)
        {
            HandlePreMapObject(childtf);
        }
        else
        {
            debug.Log("map tf not found");
        }

        if (cf1 != null)
        {
            cf1.SetActive(false);
        }
        
    }

    void ProcessChildren()
    {
        for (int i = 0; i < childtf.transform.childCount; i++)
        {
            GameObject cfx = childtf.transform.GetChild(i).gameObject;
            debug.Log($"Child read: {cfx.name}");
            if(cfx.name.Contains("cf")){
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
            CreateNewObject(cfx,true);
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
        HLpose = ConvertRightHandedToLeftHandedVector(cfx.transform.position);
        debug.Log("Recorded the position of the HoloLens 2");
    }
    void UpdateExistingObject(GameObject cfx, GameObject cfxobj)
    {
        // Vector3 unityWorldPosition = cfx.transform.position;
        // Vector3 localPosition;
        (Vector3 localPosition, Quaternion localRotation) = FromROS(cfx.transform.position, cfx.transform.rotation, parentTransform.position);
        localPosition.y = .45f;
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
            // Check if the color already exists in the list of selected colors
            if (!selectedColors.Contains(color))
            {
                colorExists = false;
                selectedColors.Add(color);
            }
        }

        return color;
    }

    void CreateNewObject(GameObject cfx,bool cf_type = false)
    {
        debug.Log($"Creating new object---> {cfx.name}");

        // Log the original position and rotation
        debug.Log($"Original position: {cfx.transform.position}, rotation: {cfx.transform.rotation.eulerAngles}");
        // Vector3 unityWorldPosition = cfx.transform.position.From<FLU>();
        // Find the correct parent transform
        parentTransform = FindCorrectParentTransform();

        if (root != null && parentTransform != null && cf_type == false)// starling transformations
        {
            
            (Vector3 localPosition, Quaternion localRotation) = FromROS(cfx.transform.position, cfx.transform.rotation, parentTransform.position);
            GameObject cfxr = Instantiate(root, localPosition, localRotation, parentTransform);
            Renderer renderer = cfxr.GetComponent<Renderer>();
            if (renderer != null)
            {
                Color randomColor = GetBrightRandomColor();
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
            debug.Log($"Successfully created interactable object for {cfx.name}, added to dictionary");
        }
        else
        {
            if (root == null)
                debug.Log("Root prefab is not assigned.");
            else{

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
            }
        }
    }
    public (Vector3, Quaternion) FromROS(Vector3 ps, Quaternion rot,Vector3 parentTf,bool inverse = false)
    {
        Vector3 position;
        Quaternion rotation;

        if (!inverse)
        {
            position = new Vector3(-ps.y, 0.5f, ps.x) + parentTf; // ROS TO UNITY with fixed height
            rotation = Quaternion.Inverse(rot);

        }
        else
        {
            position = new Vector3(ps.z, ps.x, -ps.y) -  parentTf; // UNITY TO ROS
            rotation = Quaternion.Inverse(rot);
        }
        // Adjust the y position based on the specific requirements
        // position.y = ps.y; // Set y to the original y value from the input position
        return (position, rotation);
    }
    public void disable_nav(){
        // disable nav goal publishing:
        swarm_nav = false;
        debug.Log("disabled nav_goal tasking for swarms");
    }

    Transform FindCorrectParentTransform()
    {
        Transform worldTracking = GameObject.Find("WorldLocking")?.transform;
        if (worldTracking == null)
        {
            debug.Log("WorldLocking object not found in the scene.");
            return null;
        }

        Transform trackables = worldTracking.Find("Trackables");
        if (trackables == null)
        {
            debug.Log("Trackables object not found under WorldTracking.");
            return null;
        }

        Transform arMarker = null;
        foreach (Transform child in trackables)
        {
            if (child.name.StartsWith("ARMarker"))
            {
                arMarker = child;
                break;
            }
        }

        if (arMarker == null)
        {
            debug.Log("No ARMarker found under Trackables.");
            return null;
        }
        else
        {
            arMarker.position = arMarker.position + new Vector3(-0.2032f, 0, 0); // Adjust by 0.2032m on the y-axis
        }

        Transform rosExamples = arMarker.Find("ROSExamples");
        if (rosExamples == null)
        {
            debug.Log("ROSExamples not found under ARMarker.");
            return null;
        }


        // Set the orientation of the parent to match the "map" GameObject
        Transform mapTransform = GameObject.Find("map")?.transform;
        if (mapTransform != null)
        {
            rosExamples.rotation = mapTransform.rotation;
        }

        debug.Log($"Found correct parent: {rosExamples.name}");
        return rosExamples;
    }


    void HandleTestMode()
    {
        TEST_CF();
        try
        {
            AllCF[root.name].name = root.name;
            debug.Log("Check for cf1 was true, repositioned");
        }
        catch (KeyNotFoundException ex)
        {
            debug.Log("Check for cf1 was false, hiding the original object, enable it if debugging");
            root.SetActive(false);
        }
        debug.Log("UseTFfetch finished successfully");
    }

    private void FallBack(){
        // debug.Log("fallback called; no update was sent t/o the ros-side");
        if(emergency==false){
            ros.Publish("/swarm_status",new Str("..."));
        }
        else{
            Emerg();
        }
    }
    public void launch(){ // broadcast that we want to execute the uploaded trajectories (calls Fetch first then broadcast)
        debug.Log("Executing takeoff and land for the swarm");
        ros.Publish("/launch",new Str("DEMO"));
        FallBack();
    }
     // below handles the creation of 3D markers for Rviz/outside ROS visualizations on what the HoloLens sees as MAV's
    private Marker market_init(int i){ // create a marker to publish using the id 
        ros.RegisterPublisher<Marker>($"/CF_READ_{i}"); // use pose since marker results in buffer errors 
        timeros = new TimeR((uint)(1+1),(uint)1);
        Marker mark = new Marker(); // initialize the marker for later usage/publishing
        mark.header.frame_id = "world";
        mark.header.stamp = timeros;
        mark.type=Marker.SPHERE;
        mark.pose = new poseROS();
        // mark.pose.orientation = new RosQuart();
        mark.scale.x = 0.15f;
        mark.scale.y = 0.1f;
        mark.scale.z = 0.1f;
        mark.color.a = 1;
        mark.color.b = 1;
        mark.id = i;
        debug.Log($"created a marker publisher obj for with index {i}]");
        return mark;
    }

    public void ROS_Pos_Read(){
        List<Marker> markers_toPub = new List<Marker>();
        int i=0;
        foreach(KeyValuePair<string,GameObject> cf in AllCF){
            Marker Cf_b = market_init(i); // create and return the marker 
            Cf_b.pose.position = LeftToRightVect(cf.Value.transform.position).To<FLU>(); // set the positioin just as uploaded in the /pose
            ros.Publish($"/CF_READ_{i}",Cf_b); // publish using the name set in market_Init(i) for hte ith sepcific marker 
            debug.Log($"published : /CF_READ_{i}");
            i++;
        }
    }   
    void callback_emergency(Empty response)
    {
        debug.Log("Crazyswarm emergency ros service succesfully called");
    }
    public void Emerg(){// broadcast the emergency status in /swarm_stauts for the ros/linux side;
        debug.Log("the emergency function was called, broadcasting to swarm");
        //emergency = true; --> ENALBE IN CRAZYSWARM, DISABLED IN STARLING (WE HAVE REMOTE FAILSAFE)
        ros.Publish("/emergency",new Str("EM"));
    }
    public void ExecuteAll(){ // broadcast that we want to execute the uploaded paths (calls Fetch first then broadcast)
        debug.Log("Executing swarm paths");
        if(swarm_nav = false){
            ros.Publish("/launch",new Str("all"));// signals to MAVs to use the uploaded paths 
        }
        else{
            ros.Publish("/launch",new Str("all_nav")); // nav signals to MAVs to use nav goal and use the uplaoded pose arrays
        }
        
        FallBack();
    }
    public void Fetch(){ // broadcast that a new path all topic was released
        debug.Log("calling fetch for the ros side [new path published]"); 
        ros.Publish("/swarm_status",new Str("fetch"));
        FallBack();
    }
    public void End(){
        debug.Log("calling end for swarm trajectories on the ros side [new path published]"); 
        ros.Publish("/swarm_status",new Str("end"));
        FallBack();
    }
    public void SwitchTF_type(){
        // for debugging: switch from the mocap_optitrack translated world transform, to the one created by the crazyswarm 
        // works if the hover_swarm.launch is set to mocap mode
        mocap_mode = "SwarmTF";
        debug.Log("switched mocap mode succesfully");
    }
    //-------------------------------------------------
    // START OF: VOXL2  Starling implement for HoloLens 2 control
    public void Optitrack_Mapping(){
        // maps the origin of the hololens space in relation to the 1st initialized crazyflie and the 
        // tf position of the hololens device (optitrack)
        // a vector transform occurs from the position of and the position of the crazyflie/MAV
        // converted to Unity-based vector3 first 
        int transformLayer = LayerMask.NameToLayer("Transform");
        Vector3 NewOrigin = GameObject.Find("NewOrigin").transform.position;
        // Calculate the offset as the difference between the NewOrigin and the current position
        Vector3 offset = NewOrigin - Vector3.zero;
        // cube = GameObject.Find("NewOrigin");
        // A re-allignment of all objects in the 3d-space is done to the new calculated origin
        // foreach (GameObject obj in UnityEngine.Object.FindObjectsOfType(typeof(GameObject)))
        // {
        //     if (obj.layer == transformLayer && obj != cube)
        //     {
        //     obj.transform.localPosition = obj.transform.localPosition - offset;
        //     // apply the rotation offset too
        //     }
        // }
        // debug.Log("skipping optitrack map for now, ");
        // current issues: Origin is shifted each time
        // deleting (trsh button) and other functions do not abide by the original origin, (so path creation/etc. wont either
    }

    public void CullStrayPaths()
    {
        // we handle paths that sometimes lose parent/object association and are stray (un-accessible with code)
        GameObject[] allobjs = UnityEngine.Object.FindObjectsOfType<GameObject>();
        foreach(GameObject obj in allobjs)
        {
            if(obj.activeInHierarchy && obj.name.Contains("Path_"))
            {
                // remove the object and handle 
                Destroy(obj);
            }
        }
        debug.Log("removed all stray objects");
        //    for(Object obj in )
    }

    public void AprilTagORIGIN(){
        GameObject OriginMark = GameObject.Find("NewOrigin");
        var tempTransform = new GameObject().transform;
        tempTransform.parent = OriginMark.transform; // anchor is parented to the detected QR Code transform with a position offset
        tempTransform.localPosition = Vector3.zero;
        // tempTransform.localRotation = Quaternion.Euler(0, 0, 0); // Rotate OriginMark by 90 degrees on the y-axis
        tempTransform.parent = null;
        transform.parent = tempTransform;
        tempTransform.position = OriginMark.transform.position;
        tempTransform.rotation = OriginMark.transform.rotation;
        debug.Log("April Tag tracked OBJ rotated");
    }
    public void Publish_Paths(){
        List<Path> paths_crazyflie = new List<Path>();
        List<Path> paths_starling = new List<Path>();
        List<string> cf_ids = new List<string>();
        List<string> starling_ids = new List<string>();
        // the dictionary contains all the objects/MAV represents, here we seperate and publish to the respective handler for either UAV
        foreach (KeyValuePair<string, GameObject> cf in AllCF) // we seperate both of the MAVs types to handle their respective methods of control (optitrack vs PX4)
        {
            Path pathrc = cf.Value.GetComponent<CF_interactable>().public_path;
            if (cf.Value.name.Contains("cf"))
            {
                paths_crazyflie.Add(pathrc);
                cf_ids.Add(cf.Key);
            }
            else
            {
                paths_starling.Add(pathrc);
                starling_ids.Add(cf.Key);
            }
        }   
        int indexx = 0;
        //PathList published_all_cf = new PathList(paths_crazyflie.Count, paths_crazyflie.ToArray(), cf_ids.ToArray());
        PathList published_all_star = new PathList(paths_starling.Count, paths_starling.ToArray(), starling_ids.ToArray());

         //foreach (Path pathr in paths_crazyflie.ToArray())
        //{
         //   indexx += 1;
         //   string topicname = cf_ids[indexx - 1] + "_path_starling";
            // ros.RegisterPublisher<Path>(topicname);
         //   ros.Publish(topicname, pathr);
        //}

        foreach (Path pathr in paths_starling.ToArray())
        {
            indexx += 1;
            string topicname = starling_ids[indexx - 1] + "_path_starling";
            // ros.RegisterPublisher<Path>(topicname);
            ros.Publish(topicname, pathr);
        }

        // if (paths_crazyflie.Count > 0)
        // {
        //    ros.Publish("/path_all_crazyflie", published_all_cf);
        // }
        // else
        // {
        //    debug.Log("No crazyflie paths were detected");
        // }

        if (paths_starling.Count > 0)
        {
            ros.Publish("/path_all_starling", published_all_star);
        }
        else
        {
            debug.Log("No starling/PX4 MAV paths were detected");
        }
    }
    // public void Simulate_Path(){
    //     // a customer MAV-simulation is visualized with a small 3D-DRONE
    //     // following the path with physics applied to it
    //     poseROS currentpose = new poseROS();
    //     currentpose.position = starling.transform.position.To<FLU>();
    //     // publish the current position of the starling to a specific service/topic call, this will create a 
    //     // call for the px4 gazebo simulation (sitl simulation) to start and the starling local position is published and updated on the hololens 
    //     // ros.RegisterPublisher<poseROS>("/mav_sim_service");
    //     // ros.Publish("/mav_sim_service",currentpose);
    //     // ros.Subscribe<poseROS>("/mav_sim_feedback",SimAV);
    // }  
    public bool CheckPath(){
        foreach(KeyValuePair<string,GameObject> cf in AllCF){
                Path path = cf.Value.GetComponent<CF_interactable>().public_path;
            foreach(PoseStamped posed in path.poses){
                if(SpatialCollide(posed.pose.position.From<FLU>())){
                    debug.Log("Collision detected for CF: " + cf.Key);
                    return true;
                }
            }
        }
        return false;
    }
    public bool SpatialCollide(Vector3 pointofcontact){
        // Convert the point of contact from world space to local space
        // Vector3 localPoint = cube.transform.InverseTransformPoint(pointofcontact);
        // // Check if the Boundary object is not null and has a MeshCollider component
        // if (Boundary != null && Boundary.GetComponent<MeshCollider>() != null)
        // {
        //     Check if the local point is inside the spatial mesh
        //     if (Boundary.GetComponent<MeshCollider>().bounds.Contains(localPoint))
        //     {
        //         return true;
        //         debug.Log("Point is inside the spatial mesh");
        //     }
        //     else
        //     {
        //         debug.Log("Point is outside the spatial mesh");
        //         return false;
        //     }
        // }
        // else
        // {
        //     debug.Log("Boundary object or MeshCollider component is null");
        // }
        return false;
    }
   

    public void Delete_Paths(){ // alternative to pathvisual delete, since we have access to all the CF's here;
        debug.Log("path deletion called");
        foreach(KeyValuePair<string,GameObject> cf in AllCF){
            cf.Value.GetComponent<CF_interactable>().DeletePath();
            debug.Log($"accessed {cf.Value.name} for deletion of path");
        }
        debug.Log("all path's were deleted");
        CullStrayPaths();
        debug.Log("Stray path's were deleted");
    }
    // ^  TODO: fix paths not deleted on re-couritine/interacted again [they become null and inaccessible], also edit interaction to allow for continuing 
    // a path instead of restarting
    public void NavSwarm_Goal(){
        // we call publish paths but with the command flag as navgoal
        // on the ros side we will handle the removing of middle points nad only get the first and last point as the nav goal start and end
        // positions
        PoseArray poseArray_cf = new PoseArray();
        PoseArray poseArray_star = new PoseArray();

        List<poseROS> temparr_cf = new List<poseROS>();
        List<poseROS> temparr_star = new List<poseROS>();

        poseArray_cf.header.frame_id = "map";
        poseArray_star.header.frame_id = "map";
        foreach (KeyValuePair<string, GameObject> cf in AllCF)
        {
            if (cf.Value.name.Contains("cf")){
                poseROS pose = new poseROS();
                pose.position = cf.Value.transform.position.To<FLU>();
                pose.orientation = cf.Value.transform.rotation.To<FLU>();
                temparr_cf.Add(pose);
            }
            else{
                poseROS pose = new poseROS();
                pose.position = cf.Value.transform.position.To<FLU>();
                pose.orientation = cf.Value.transform.rotation.To<FLU>();
                temparr_star.Add(pose);
            }
        }
        // the nav gaol is the current spot of the 3d-interactable,
        // each tied to a cf as we do in the path creation
        // slate for publishing:
        poseArray_cf.poses = temparr_cf.ToArray();   
        poseArray_star.poses = temparr_star.ToArray();   
        ros.Publish("/navgoals_crazyflie", poseArray_cf); // publish an array of nav goal position for each drone
        ros.Publish("/navgoals_starling", poseArray_star); // publish an array of nav goal position for each drone
        swarm_nav = true;
    }
    private Vector3 ConvertRightHandedToLeftHandedVector(Vector3 rightHandedVector)
    {      // keep the z since it is uniform, but convert the rest and multiply by *-1
    // the inputted ros vector3 was (X=ros_Y*-1,Y=ros_Z,Z=ros_X)
        //Vector3 From_ROSVECT= new Vector3(rightHandedVector.y*-1,rightHandedVector.z,rightHandedVector.x*-1);
        return rightHandedVector;
      //  return From_ROSVECT;w
    } // works currently, Z and Y are kept positive but swapped, x is inverted [ X Y Z ] -> [-X Z Y] 
    private Vector3 LeftToRightVect(Vector3 leftVect){
        // original: Vector3(rightHandedVector.z*1,rightHandedVector.y*1,rightHandedVector.x*1); // conversion is done by swapping the z and y axis of the input
        // the inputted ros vector3 was (X=ros_Y*-1,Y=ros_Z,Z=ros_X) 
        // keep the z coordinate positive, since that is uniform, but convert the x and y accordingly & multiply by -1: 
        // return new Vector3(leftVect.x,leftVect.y*-1,leftVect.z); // conversion is done by swapping the z and y axis of the input
        debug.Log("returned vector3 def");
        return leftVect;
    }
    // SWARM CO-OPERATION METHODS: 
    // the following methods attmept to novice swarm-controls, a series of commands executed in unison based on placed waypoints and 
    // environmental information from the environment, Only works with the StarlingSwarm
    // public void Swarm_Group(){ --> removed for time-sake, all control methods will be multi-UAV/swarm based
    //     // we activate a method of swarm intelligence where the swarm 
    //     // controls two Crazyflies at the same time by selecting them using a button
    //     // or assigning them to groups
    //     List<GameObject> selectedCFs = new List<GameObject>();
    //     List<string> selectedCFNames = new List<string>();
    //     debug.Log("Selected Crazyflies:");
    //     foreach (string cfName in selectedCFNames)
    //     {
            
    //         debug.Log($"name: {cfName}, interacted:");
    //     }
    // }
    private Vector3 ToVector(Point Msg){
        // OrientRS = Msg.orientation.From<FLU>();
        return Msg.From<FLU>();
        // returnpu LocalTrzansform(Msg.From<FLU>());
    }
}
// code-refactor needed, think about using a namespace/mega class here in c#, that handles each object/path, etc. 
// reduce the number of for loops and while loops, write custom Path[] message type on both sides for lesser loops and lag
// Keep note, on the linux side; Path[] == PathList.msg , where the subclass name is .paths
// achieved near-ground truth call for cf_posmin, Optitrack is detecting it as being above (0.5 meters, instead of 0/near zero for the Z-axis, )
// reminder to start the hololens at the x & y position labeled by the pink tape, (small offset to the right is detected too)
// face the door when starting app
// look into how to fix the tf transform 
// begin interface/re-strucuture of code <- do not restruct until end, need working demo!!
