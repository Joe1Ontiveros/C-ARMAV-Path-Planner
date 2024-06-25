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
// handles the main functions for CrazySwarm/Communication between the HoloLens 3D objects, and its associated crazyflie.

public class CF_server : MonoBehaviour
{
    protected ROSConnection ros;
    protected TimeR timeros;

    public Dictionary<string, GameObject> AllCF = new Dictionary<string, GameObject>(); // for keeping track of the crazyflies in the game scene, public access needed
    protected Random rand = new Random();
    protected GameObject cube; // temp ref for in-game objects
    protected GameObject Hololens; // set it to be the default camera of the scene by default (hololens view)
    private Quart OrientRS;
    private Marker mark = null;
    public string mocap_mode = "def";
    protected GameObject Boundary;
    public int DroneType; // 0 is crazyflie, 1 is mavstarling, 2+ defaults to crazyflie
    List<GameObject> objlist = new List<GameObject>();
    // List<Vector3> objvectors = new List<Vector3>();
    Vector3 HoloStart_pos = new Vector3(0,0,0);
    List<poseROS> cflist = new List<poseROS>();
    List<string> nametrack = new List<string>();
    [SerializeField]
    private bool emergency = false;
    public GameObject root;
    public List<string> Allnames = new List<string>();
    private GameObject childtf = null;
    private poseROS posemsg;
    List<object> Instn = new List<object>();

    private GameObject starling; 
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
            Debug.Log("Test mode is true, no-TF fetch called");
        } // for object in the world tag , tag the ones called "cf#" as cf for ease of access later , maybe use a dictionary?
    }
    void Start()
    {   
        ros = ROSConnection.GetOrCreateInstance(); // Get ROS connection static instance
        ros.RegisterPublisher<Str>("/swarm_status");
        ros.RegisterPublisher<Str>("/launch");
        ros.RegisterPublisher<Str>("/emergency");
        ros.RegisterPublisher<PoseArray>("/navgoal"); // publish an array of nav goal position for each drone
        // ros.RegisterPublishe<poseROS>("/starling_simcheck");
    
        ros.Subscribe<PoseStamped>("/hololens",updateHLpose); // subscribe to the hololens pose topic
        // ros.RegisterRosService<Empty, Empty>("/emergency");
        Debug.Log("fetching the crazyswarm [UseTFfetch called]");
        //UseTFfetch();
        FallBack();
        mocap_mode="SwarmTF";


        // await a few seconds to load/get data
        
        UseTFfetch(); // attempt first fetch at start
    }
    // Command/Button function methods:
    public void UseTFfetch(){ // using the tf world, parent the cf object to the detected cf -> null errors/cant reach root, would be best method if fixable!
        // for demo only: 
        bool test = false;
        // we will stick to this rather than pose calling and fetching for ease of use and creation of reference list for path array
        try{
            childtf = GameObject.Find("world");
            Transform ctf = childtf.transform;
            Debug.Log("Found a world tf object, reading children");
        }
        catch (NullReferenceException){
            Debug.Log("No world tf found, adding basic CF1 to the dict for testing instead");
           test = true;
        }
        if(test==false & mocap_mode == "SwarmTF"){ // uses the crazyswarm provided tf, where structure is world -> cf# , very accurate
            Debug.Log("using crazyswarm TF data, may be unstable");
            for(int i=0; i<childtf.transform.childCount; i++){
                // GameObject cfx = childtf.transform.GetChild(i).gameObject;
                GameObject cfx = childtf.transform.GetChild(i).gameObject;
                if(cfx.name.Contains("cf")){ // ensure that other optitrack objects, are not before 
                    if(AllCF.TryGetValue(cfx.name,out GameObject cfxobj)){ // fully works as intended DO NOT TOUCH!!!! <--- 3/26/24
                        Debug.Log($"Found the object for detected crazyflie: {cfx.name}");
                        GameObject cfob = cfx; // temp ref for getting position -> ensure baselink is the only one
                        Vector3 vect_conv = ConvertRightHandedToLeftHandedVector(cfob.transform.position); // map the interactable to the scene
                        vect_conv += new Vector3(0,0.2f,0); // add a small offset to the y-axis, to prevent the cf from being stuck in the ground/crashing on the trajectory launch
                        cfxobj.transform.position = vect_conv; // temp ref for getting position -> ensure baselink is the only one  
                    }   
                    else{ 
                        Vector3 position = ConvertRightHandedToLeftHandedVector(cfx.transform.position);
                        Quaternion rotation = new Quaternion(0,0,0,1); // rotation does not matter for static sphere interactable
                        GameObject cfxr = Instantiate(root,position,rotation); // duplicate this attached object and set the position accordingly, rotation is pose rotation, parent is the object this script is attached to;
                        cfxr.name = cfx.name;
                        cfxr.gameObject.GetComponent<CF_interactable>().c2 = new Color((float)rand.NextDouble(),(float)rand.NextDouble(),(float)rand.NextDouble()); // assign tracer color to be random;
                        AllCF.Add(cfxr.name,cfxr);
                        Allnames.Add(cfxr.name);
                        Debug.Log($"succesfully created interactable object for {cfx.name}, added to hash");
                    }
                }
                else if(!cfx.name.Contains("cf")){
                    Debug.Log("Either a Non-cf namespace object detected under hierachy of 'world' transform was detected or no cf-transform detected, ending loop");
                    break;
                }
            }
        }
        else{
            TEST_CF();
        } // only for testing, otherwise dis-regard and return;
        try{
            AllCF[root.name].name = root.name; // just call n re-assign name, just used to check if it existss
            Debug.Log("check for cf1 was true,re-positioned");
        }
        catch (KeyNotFoundException ex){
            Debug.Log("check for cf1 was false,hiding the original object, enable it if debugging");
            
            root.SetActive(false);
        }
        Debug.Log("UseTFfetch finished succesfully");       

    }
    private void FallBack(){
        // Debug.Log("fallback called; no update was sent t/o the ros-side");
        if(emergency==false){
            ros.Publish("/swarm_status",new Str("..."));
        }
        else{
            Emerg();
        }
    }
    public void launch(){ // broadcast that we want to execute the uploaded trajectories (calls Fetch first then broadcast)
        Debug.Log("Executing takeoff and land for the swarm");
        ros.Publish("/launch",new Str("all"));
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
        Debug.Log($"created a marker publisher obj for with index {i}]");
        return mark;
    }
    public void ROS_Pos_Read(){
        List<Marker> markers_toPub = new List<Marker>();
        int i=0;
        foreach(KeyValuePair<string,GameObject> cf in AllCF){
            Marker Cf_b = market_init(i); // create and return the marker 
            Cf_b.pose.position = LeftToRightVect(cf.Value.transform.position).To<FLU>(); // set the positioin just as uploaded in the /pose
            ros.Publish($"/CF_READ_{i}",Cf_b); // publish using the name set in market_Init(i) for hte ith sepcific marker 
            Debug.Log($"published : /CF_READ_{i}");
            i++;
        }
    }   
    void callback_emergency(Empty response)
    {
        Debug.Log("Crazyswarm emergency ros service succesfully called");
    }
    public void Emerg(){// broadcast the emergency status in /swarm_stauts for the ros/linux side;
        Debug.Log("the emergency function was called, broadcasting to swarm");
        emergency = true;
        ros.Publish("/emergency",new Str("EM"));
    }
    public void ExecuteAll(){ // broadcast that we want to execute the uploaded trajectories (calls Fetch first then broadcast)
        Debug.Log("Executing swarm trajectories");
        ros.Publish("/launch",new Str("all"));
        FallBack();
    }
    public void Fetch(){ // broadcast that a new path all topic was released
        Debug.Log("calling fetch for the ros side [new path published]"); 
        ros.Publish("/swarm_status",new Str("fetch"));
        FallBack();
    }
    public void End(){
        Debug.Log("calling end for swarm trajectories on the ros side [new path published]"); 
        ros.Publish("/swarm_status",new Str("end"));
        FallBack();
    }
    public void SwitchTF_type(){
        // for debugging: switch from the mocap_optitrack translated world transform, to the one created by the crazyswarm 
        // works if the hover_swarm.launch is set to mocap mode
        mocap_mode = "SwarmTF";
        Debug.Log("switched mocap mode succesfully");
    }




    //-------------------------------------------------
    // START OF: VOXL2  Starling implement for HoloLens 2 control

    // -------------------------------------------------
    private void updateHLpose(PoseStamped data){
        posemsg = data.pose;
        Debug.Log($"updated HL pose to {posemsg.position.x},{posemsg.position.y},{posemsg.position.z}");
    }
    public void Optitrack_Mapping(){
        // maps the origin of the hololens space in relation to the 1st initialized crazyflie and the 
        // tf position of the hololens device (optitrack)
        // a vector transform occurs from the position of and the position of the crazyflie/MAV
        // converted to Unity-based vector3 first 
        // TimeR timestamp = posemsg.header.stamp;
        Vector3 HLpose = posemsg.position.From<FLU>();
        // get pose of 1st crazyflie in dictionary [assumed to be first initialized] as well. 
        Vector3 CF1 = new Vector3(0,0,0);
        foreach(KeyValuePair<string,GameObject> cf in AllCF){
            CF1 = cf.Value.transform.position; // get first cf then exit
            break;
        }
        Vector3 NewOrigin = (HLpose + CF1) / 2.0f;
        Vector3 offset = NewOrigin - Vector3.zero;
        cube = GameObject.Find("NewOrigin");
        cube.transform.position = NewOrigin;
        cube.transform.localScale = new Vector3(0.1f, 0.1f, 0.1f);      
        // A re-allignment of all objects in the 3d-space is done to the new calculated origin
        foreach (GameObject obj in UnityEngine.Object.FindObjectsOfType(typeof(GameObject)))
        {
            obj.transform.position -= offset;
        }
    }
    private void SwitchDroneType(){
        // allows switching the environment to 
        // starling 2 drone control
        // the only changes in code are 
        // -> publish/string types
        // -> reading of TFdata from the starlings position
        // a global origin is assigned/maintained in relation to optitrack start
        if(DroneType > 1){
            DroneType = 0;
            Debug.Log("Crazyflie-based control enabled");
        }
        else{ 
            Debug.Log("Starling-based control enabled");
            ros.Subscribe<poseROS>("/mavscripts/starling", Starling_OBJ);
            DroneType = 1;
        }
        Debug.Log($"Drone type is now set to {DroneType}");
    }

    private void Starling_OBJ(poseROS posemsg){

        if(starling == null){
            GameObject starling = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            starling.GetComponent<Renderer>().material.color = Color.red;
        }
        starling.transform.localScale = new Vector3(0.2f, 0.2f, 0.2f);
        starling.transform.position = posemsg.position.From<FLU>();
        Debug.Log("a starling object was created and updated");
    }   
    public void Publish_Paths(){
        List<Path> paths_all = new List<Path>();
        List<string> cf_ids = new List<string>();
        foreach(KeyValuePair<string,GameObject> cf in AllCF){
            Path pathrc = cf.Value.GetComponent<CF_interactable>().public_path;
            paths_all.Add(pathrc);
            cf_ids.Add(cf.Key);
        }   
        PathList published_all = new PathList(paths_all.Count,paths_all.ToArray(),cf_ids.ToArray());
        // Fetch();
        ros.Publish("/path_all",published_all);
    }




    // new control-method for further experimation, 

    public void Simulate_Path(){
        // a customer MAV-simulation is visualized with a small 3D-DRONE
        // following the path with physics applied to it
        poseROS currentpose = new poseROS();
        currentpose.position = starling.transform.position.To<FLU>();
        // publish the current position of the starling to a specific service/topic call, this will create a 
        // call for the px4 gazebo simulation (sitl simulation)

        


    }



    public void Delete_Paths(){ // alternative to pathvisual delete, since we have access to all the CF's here;
        Debug.Log("path deletion called");
        foreach(KeyValuePair<string,GameObject> cf in AllCF){
            cf.Value.GetComponent<CF_interactable>().DeletePath();
            Debug.Log($"accessed {cf.Value.name} for deletion of path");
        }
        Debug.Log("all path's were deleted");
    }
    public void NavGoalSwarm(){
        // we call publish paths but with the command flag as navgoal
        // on the ros side we will handle the removing of middle points nad only get the first and last point as the nav goal start and end
        // positions
        PoseArray poseArray = new PoseArray();
        List<poseROS> temparr = new List<poseROS>();
        poseArray.header.frame_id = "world";
        foreach (KeyValuePair<string, GameObject> cf in AllCF)
        {
            poseROS pose = new poseROS();
            pose.position = cf.Value.transform.position.To<FLU>();
            pose.orientation = cf.Value.transform.rotation.To<FLU>();
            temparr.Add(pose);
        }
        // the nav gaol is the current spot of the 3d-interactable,
        // each tied to a cf as we do in the path creation
        // slate for publishing:
        poseArray.poses = temparr.ToArray();   
        ros.Publish("/navgoal", poseArray); // publish an array of nav goal position for each drone

        // Now you can use the poseArray for further processing or publishing
    }
    private Vector3 ConvertRightHandedToLeftHandedVector(Vector3 rightHandedVector)
    {      // keep the z since it is uniform, but convert the rest and multiply by *-1
    // the inputted ros vector3 was (X=ros_Y*-1,Y=ros_Z,Z=ros_X)
        Debug.Log($"old assigned vector3 was {rightHandedVector.x*1},{rightHandedVector.y*1},{rightHandedVector.z*1}");
        //Vector3 From_ROSVECT= new Vector3(rightHandedVector.y*-1,rightHandedVector.z,rightHandedVector.x*-1);
        return rightHandedVector;
      //  return From_ROSVECT;
    } // works currently, Z and Y are kept positive but swapped, x is inverted [ X Y Z ] -> [-X Z Y] 
    private Vector3 LeftToRightVect(Vector3 leftVect){
        // original: Vector3(rightHandedVector.z*1,rightHandedVector.y*1,rightHandedVector.x*1); // conversion is done by swapping the z and y axis of the input
        // the inputted ros vector3 was (X=ros_Y*-1,Y=ros_Z,Z=ros_X) 
        // keep the z coordinate positive, since that is uniform, but convert the x and y accordingly & multiply by -1: 
        // return new Vector3(leftVect.x,leftVect.y*-1,leftVect.z); // conversion is done by swapping the z and y axis of the input
        Debug.Log("returned vector3 def");
        return leftVect;
    }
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
