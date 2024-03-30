using System.Collections;
using System.Collections.Generic;
using UnityEngine;
// using Console;

using Unity.Robotics.ROSTCPConnector.ROSGeometry;
using PointArray = RosMessageTypes.ROSMessages.PointArrayMsg;
using Point = RosMessageTypes.Geometry.PointMsg;
using Unity.Robotics.ROSTCPConnector;
using Path = RosMessageTypes.Nav.PathMsg;
using PoseStamped = RosMessageTypes.Geometry.PoseStampedMsg;
using Pose = RosMessageTypes.Geometry.PoseMsg;
// using Path = RosMessageTypes..PathMsg;
using BoolStringPrimative = RosMessageTypes.Std.StringMsg;
using RosQuart = RosMessageTypes.Geometry.QuaternionMsg;
using Header = RosMessageTypes.Std.HeaderMsg;
using TimeR = RosMessageTypes.BuiltinInterfaces.TimeMsg;



// we use this script to handle path creation as the user picks up a an object, attached to each CF representative object
public class CF_interactable : MonoBehaviour
{
    protected Header header;
    protected TimeR timeros;
    [SerializeField]
    private MeshRenderer meshRenderer;
    [SerializeField]
    private Material[] materials;
    private int currentMaterialSelection;
    private ROSConnection ros;
    // vars, one for each block
    public GameObject Interactable;
    // List<GameObject> objlist = new List<GameObject>();
    // List<Vector3> objvectors = new List<Vector3>();
    // public int cubeindex = 0;
    List<PoseStamped> cflist = new List<PoseStamped>();
    List<Vector3> Instn = new List<Vector3>();
    // Start is called before the first frame update
    // private float timeElapsed;
    public Color c1 = Color.white;
    public Color c2 = new Color(0, 0, 1, 1);
    private bool single_cf = true;
    protected List<Path> Paths_to_pub = new List<Path>();
    private bool cf_offline = false;
    private bool ActiveTrack = false;
    // private float publishMessageFrequency = 0.5f;
    protected List<Pose> posemsgs = new List<Pose>();
    private string StringParam;
    protected PoseStamped postimed;
    // public LineRenderer lr;
    private float timeStart;
    private int timeout=0; // var for time-out status of while loops
    protected List<Vector3> positions_path = new List<Vector3>();
    
    // private List<Path> Paths_All;
    protected Pose newmsg;
    // private float timeLIMIT = 60.0f;
    public Path public_path;
    public List<GameObject> objects_path = new List<GameObject>{};

    private BoolStringPrimative ROSMsgStr;
    public string topicname;
    // private obj
    // Start is called before the first frame update
    void Start()
    {
        // topicname = $"{gameObject.name}_path";
        if (meshRenderer == null)
        {
            meshRenderer = GetComponent<MeshRenderer>();
        }
        // Interactable = Interactable.GetComponent<GameObject>();
        ros = ROSConnection.GetOrCreateInstance();
        // ros.RegisterPublisher<BoolStringPrimative>("pathgen_HL2");
        // ros.RegisterPublisher<Path>(topicname);
        timeros = new TimeR(0,0);
        header = new Header(2,timeros,"world");
        // ros.RegisterPublisher<BoolStringPrimative>("pathgen_HL2");
    }
    protected void CubePose(PoseStamped Msg)
    {
        if(Msg.header.stamp != null){ // if the pose has a timestamp then it exists
            cf_offline = false;
        }
        else{
            cf_offline = true;
        }
        // Msg.pose.position.From<
    }
    IEnumerator IllustratePose() // becauuse of the courtine, we need to place this script elsewhere and have it called by the interaction object, to prevent the obj being un-interactable during execution
    {
        Debug.Log($"Interactable for {gameObject.name} was called");
        if(objects_path != null){
            for(int j=0;j<objects_path.Count;j++){
                GameObject.Destroy(objects_path[j]);
            }
        }
        posemsgs = new List<Pose>();
        List<PoseStamped> posestamps = new List<PoseStamped>();
        objects_path = new List<GameObject>{};


        // List<GameObject> objects_path = new List<GameObject>{};
        int i = 0;
        int index_1 = 0;
        timeout = 0;
        // create an empty object, this will house our truth path made by the user which can be turned on or off
        // GameObject .
        // 4-step check/add for positions, until timeout reached or button end-press
        while(ActiveTrack==true && timeout<200){ 
            i += 1;
            Vector3 pos = Interactable.transform.position;
            Quaternion rotat = new Quaternion(Interactable.transform.localScale.x,Interactable.transform.localScale.y,Interactable.transform.localScale.z,1);
            Point posr = pos.To<FLU>();
            RosQuart rot = rotat.To<FLU>();
            newmsg = new Pose
            (
                posr,
                rot
            );
            // concatination of CreatePath() to reduce general runtime [Perfomance Patch 1]: reduction from ~O(n^2) to O(n)->64
            timeros = new TimeR((uint)(i+1),(uint)i);
            header.stamp = timeros;
            postimed = new PoseStamped(header,newmsg);           
            posestamps.Add(postimed);
            timeout += 1;
            index_1 += 1;
            Debug.Log("added new positional data to interacted object ROS Msg");
            yield return new WaitForSeconds(0.05f); 
            // creating vector-lines:
            GameObject pathobj = GameObject.CreatePrimitive(PrimitiveType.Capsule);        
            pathobj.transform.localScale -= new Vector3(0.99f, 0.99f, 0.99f); //
            pathobj.transform.position = newmsg.position.From<FLU>();
            // Quaternion rosquart = newmsg.pose.orientation.From<FLU>();
            // pathobj.transform.rotation = rosquart;
            objects_path.Add(pathobj);
            if(index_1>1){ // we create the line as the cf is being interacted with, so user can see it [broken]
                 // index += 1;, so index_2 should be +1;
                pathobj.AddComponent<LineRenderer>();
                LineRenderer lr = pathobj.GetComponent<LineRenderer>();
                lr.material = new Material(Shader.Find("Sprites/Default"));
                lr.SetColors(c1, c2); // white to [C2] , we will change C2 to aligh with each CF (different colors for each CF)
                lr.SetWidth(.0009f,.0009f);
                lr.SetPosition(0, objects_path[index_1-1].transform.position); // the first pos of line is made, with the previous pathobj as start 
                lr.SetPosition(1, pathobj.transform.position); // the first pos of line is made, with pathobj as end 
            }
        }   
        public_path = new Path(
                    header,
                    posestamps.ToArray()
                );
        // the path is assigned to the publicly accesible path object, we save it until its time to upload, then upload all the poses
        // from each cf# object on the gamescene
    }
    public void Init_CFtrack(){
        // initializes the drawing of the cf's position using VICON/CrazySwarm /pose/
        // this simply publishes a readable node on the linux side with different states, the drawing/recording is done on there
        // if true permit the drawing of a path with the CF offline using only the VICON data
        // CF_status();
        // CF_status();
        // timeStart = Time.deltaTime;
        if(cf_offline == true){
            // T - track objects/CF position, T - track objects/CF rotation F - Use native ROS position F - re-calculate path safety 
            // StringParam = "TFF";
            ActiveTrack = true;
            // Debug.Log("publishing TTFF, pathgen_HL2 ");
            // PublishCFtrackMsg();
            StartCoroutine(IllustratePose());
        }
        else{
            // T - track objects/CF position, T - track objects/CF rotation T - Use native ROS position F - re-calculate path safety 
            // cf_offline == false;
            ActiveTrack = true;
            // Debug.Log("publishing TTTF, pathgen_HL2");
            // PublishCFtrackMsg();
            StartCoroutine(IllustratePose());
        } 
        // else subscriber to the cf's pose position and store 
        // while the cf mesh is moved we want to continue to publish this message until it is let go    3
    }
    public void EndTrackingCf(){
        ActiveTrack = false;
    }
    // Update is called once per frame

}
