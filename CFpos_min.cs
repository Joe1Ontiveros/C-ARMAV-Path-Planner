using System.Collections;
using System.Collections.Generic;
using UnityEngine;
// using Console;

using Unity.Robotics.ROSTCPConnector.ROSGeometry;
using PointArray = RosMessageTypes.ROSMessages.PointArrayMsg;
using Point32 = RosMessageTypes.Geometry.Point32Msg;
using Point = RosMessageTypes.Geometry.PointMsg;
using Unity.Robotics.ROSTCPConnector;
using Path = RosMessageTypes.Nav.PathMsg;
using PoseStamped = RosMessageTypes.Geometry.PoseStampedMsg;
using PoseArray = RosMessageTypes.Geometry.PoseArrayMsg;
using poseROS = RosMessageTypes.Geometry.PoseMsg;
using Quart = RosMessageTypes.Geometry.QuaternionMsg;
using Random = System.Random;
using Str = RosMessageTypes.Std.StringMsg;
using PathList = RosMessageTypes.Swarm.PathListMsg;
using PointCloud = RosMessageTypes.Sensor.PointCloudMsg;
// using 
// we sacrifice performance when starting/getting positions and publishing tasks/paths,
// but during execution, we run entirely on Linux, other than a shutoff topic for the HoloLens
public class CFpos_min : MonoBehaviour
{
    protected ROSConnection ros;
    protected Dictionary<string, GameObject> AllCF =new Dictionary<string, GameObject>(); // for keeping track of the crazyflies in the game scene
    protected Random rand = new Random();
    protected GameObject cube; // temp ref for in-game objects
    protected GameObject Hololens; // set it to be the default camera of the scene by default (hololens view)
    private Quart OrientRS;
    protected GameObject Boundary;
    List<GameObject> objlist = new List<GameObject>();
    // List<Vector3> objvectors = new List<Vector3>();
    private int cubeindex = 0;
    Vector3 HoloStart_pos = new Vector3(0,0,0);
    List<poseROS> cflist = new List<poseROS>();
    List<string> nametrack = new List<string>();
    [SerializeField]
    public GameObject root;
    protected GameObject childtf = null;
    protected bool was_clicked = false; // alternating boolean to track button click status
    List<object> Instn = new List<object>();
    // Start is called before the first frame update
    // sets a world-anchor at the base of the optitrack node, so evey other object is relatively positioned to it, 
    // rather than to the hololens 2;

    void Start()
    {   
        ros = ROSConnection.GetOrCreateInstance(); // Get ROS connection static instance
        Debug.Log("CFpos_min.cs Start() was called");
    }

    public void Init_1cf(){
        Debug.Log("Using 1 crazyflie test script, fetching position");
        string cfstr = "/opti/all";
        // ros.Subscribe<PoseStamped>(cfstr,CubePose1);
        // ros.Unsubscribe(cfstr);
        ros.Subscribe<PoseArray>(cfstr,CubePoseSwarm);
        ros.Unsubscribe(cfstr);
    }
    public void CubePose1(PoseStamped Msg){
        // int num = 4;
        string namestr = $"cf4" ;  
        if(AllCF.ContainsKey(namestr) == false){
            poseROS posex = Msg.pose;
            Vector3 position = ToVector(posex.position);
            Quaternion rotation = new Quaternion((float)posex.orientation.x,(float)posex.orientation.y,(float)posex.orientation.z,1);
            GameObject cube = Instantiate(root,posex.position.From<FLU>(),rotation); // duplicate this attached object and set the position accordingly, rotation is pose rotation, parent is the object this script is attached to;
            cube.name = namestr;
            // cube.gameObject.GetComponent<CF_interactable>().c2 = new Color((float)rand.NextDouble(),(float)rand.NextDouble(),(float)rand.NextDouble()); // assign tracer color to be random;
            AllCF.Add(namestr,cube);
            Debug.Log("succesfully created a representative object for the cf [debug, 1 cf only]");
        }
        else{
            poseROS posex = Msg.pose;
            Vector3 position = ToVector(posex.position);
            AllCF[namestr].transform.position = position;
            Debug.Log($"updated the position for {namestr}");
        }
    }
    public void UseTFfetch(){ // using the tf world, parent the cf object to the detected cf -> null errors/cant reach root, would be best method if fixable!
        // for demo only: 

        // we will stick to this rather than pose calling and fetching for ease of use and creation of reference list for path array
        if(childtf == null){
            childtf = GameObject.Find("world");
        }
        for(int i=0; i< childtf.transform.childCount; i++){
            // GameObject.gameObject.tag="Player";
            GameObject cfx = childtf.transform.GetChild(i).gameObject;
            if(cfx.name.Contains("cf")){ // ensure that other optitrack objects, are not before 
                if(AllCF.TryGetValue(cfx.name,out GameObject cfxobj)){ // fully works as intended DO NOT TOUCH!!!! <--- 3/26/24
                    Debug.Log($"Found the object for detected crazyflie: {cfx.name}");
                    GameObject cfob = cfx.transform.GetChild(0).gameObject; // temp ref for getting position -> ensure baselink is the only one
                    cfxobj.transform.position = ConvertRightHandedToLeftHandedVector(cfob.transform.position); // map the interactable to the scene
                }   
                else{ 
                    GameObject cfob = cfx.transform.GetChild(0).gameObject; // temp ref for getting position
                    Vector3 position = ConvertRightHandedToLeftHandedVector(cfob.transform.position);
                    Quaternion rotation = new Quaternion(0,0,0,1); // rotation does not matter for static sphere interactable
                    GameObject cfxr = Instantiate(root,position,rotation); // duplicate this attached object and set the position accordingly, rotation is pose rotation, parent is the object this script is attached to;
                    cfxr.name = cfx.name;
                    cfxr.gameObject.GetComponent<CF_interactable>().c2 = new Color((float)rand.NextDouble(),(float)rand.NextDouble(),(float)rand.NextDouble()); // assign tracer color to be random;
                    AllCF.Add(cfxr.name,cfxr);
                    Debug.Log($"succesfully created interactable object for {cfx.name}, added to hash");
                }
            }
            else if(!cfx.name.Contains("cf")){
                Debug.Log("Either a Non-cf namespace object detected under hierachy of 'world' transform was detected or no cf-transform detected, ending loop");
                break;
            }
        } // for object in the world tag , tag the ones called "cf#" as cf for ease of access later , maybe use a dictionary?
        // GameObject cf = GameObject.Find("base"); // temporary, change (recall that .find searches all objects/very slow!) -> for one word
        // root.transform.position = ConvertRightHandedToLeftHandedVector(cf.transform.position);       
        Debug.Log("re-assigned the root cf1 to cf4 based on the tf read topic");
    }
    
    void CubePoseSwarm(PoseArray Msg){ // for use with the flowdeck,
        for(int i=0; i< childtf.transform.childCount; i++){
        // GameObject.gameObject.tag="Player";
        GameObject cfx = childtf.transform.GetChild(i).gameObject;
        if(cfx.name.Contains("cf")){ // ensure that other optitrack objects, are not before 
            if(AllCF.TryGetValue(cfx.name,out GameObject cfxobj)){
                GameObject cfob = cfx.transform.GetChild(0).gameObject; // temp ref for getting position -> ensure baselink is the only one
                cfxobj.transform.position = ConvertRightHandedToLeftHandedVector(cfob.transform.position); // map the interactable to the scene
            }   
            else{ 
                GameObject cfob = cfx.transform.GetChild(0).gameObject; // temp ref for getting position
                Vector3 position = ConvertRightHandedToLeftHandedVector(cfob.transform.position);
                Quaternion rotation = new Quaternion(0,0,0,1); // rotation does not matter for static sphere interactable
                GameObject cfxr = Instantiate(root,position,rotation); // duplicate this attached object and set the position accordingly, rotation is pose rotation, parent is the object this script is attached to;
                cfxr.name = cfx.name;
                cfxr.gameObject.GetComponent<CF_interactable>().c2 = new Color((float)rand.NextDouble(),(float)rand.NextDouble(),(float)rand.NextDouble()); // assign tracer color to be random;
                AllCF.Add(cfxr.name,cfxobj);
                Debug.Log($"succesfully created interactable object for {cfx.name}, added to hash");
            }
        }
        else if(!cfx.name.Contains("cf")){
            Debug.Log("Either a Non-cf namespace object detected under hierachy of 'world' transform was detected or no cf-transform detected, ending loop");
            break;
        }

        } // for object in the world tag , tag the ones called "cf#" as cf for ease of access later , maybe use a dictionary?
    }
    protected void cull_distance(){
        // handle the culling and re-calculating of the 
    }
    // the optitrack system is righthanded, the native unity system is left handed, so a conversion is needed when using optitrack
    private Vector3 ConvertRightHandedToLeftHandedVector(Vector3 rightHandedVector)
    {      
        return new Vector3(-1.0f*rightHandedVector.x, -1.0f*rightHandedVector.y, -1.0f*rightHandedVector.z); // conversion is done by swapping the z and y axis of the input
    }
    private Quaternion ConvertRightHandedToLeftHandedQuaternion (Quaternion rightHandedQuaternion)
    {   
    return new Quaternion (-1* rightHandedQuaternion.x,
                           -1* rightHandedQuaternion.y,
                           -1* rightHandedQuaternion.z,
                            rightHandedQuaternion.w);
    }
    Vector3 ToVector(Point Msg){
        // OrientRS = Msg.orientation.From<FLU>();
        return Msg.From<FLU>();
        // return LocalTransform(Msg.From<FLU>());
    }

    void ExecuteSwarm(){
        Str Status = new Str("yes");
        ros.Publish("/swarm_launch",Status);
        // ros); // pub string/ca                                                   ll execution service, assign path ton an id
    }
}


// coordinate frame is offset, both in the optitracks side (inverse is read, where z up is negative, vice versa)
// additionally, need to convert from right handed to unity left handed. 
// still exists some degree of offset from the hololens two, tommorow 1-2:30, work on and test the code; 

// compelete code-refactor needed, think about using a namespace/mega class here in c#, that handles each object/path, etc. 
// reduce the number of for loops and while loops, write custom Path[] message type on both sides for lesser loops and lag
// Keep note, on the linux side; Path[] == PathList.msg , where the subclass name is .paths


// work on inveritng the cf recorded obj (vector * -1) additionally, published vectors/positions must be inverted as well *-1 so they 
// can be read on the ros side, the only issue now is ensuring the world position is alligned properly (as there is still some degree of offset)

// achieved near-ground truth call for cf_posmin, Optitrack is detecting it as being above (0.5 meters, instead of 0/near zero for the Z-axis, )
// reminder to start the hololens at the x & y position labeled by the pink tape, (small offset to the right is detected too)

// look into how to fix the tf transform 
// begin interface/re-strucuture of code <- do not restruct until end, need working demo!!
