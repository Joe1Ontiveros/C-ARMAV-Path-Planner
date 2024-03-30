using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System;

using Unity.Robotics.ROSTCPConnector.ROSGeometry;
using PointArray = RosMessageTypes.ROSMessages.PointArrayMsg;
using Point = RosMessageTypes.Geometry.PointMsg;
using Unity.Robotics.ROSTCPConnector;
using Path = RosMessageTypes.Nav.PathMsg;
using PathL = RosMessageTypes.Swarm.PathListMsg;
using PoseStamped = RosMessageTypes.Geometry.PoseStampedMsg;
using Str = RosMessageTypes.Std.StringMsg;
using QuaternionMsg = RosMessageTypes.Geometry.QuaternionMsg;
// using BoolStringPrimative = RosMessageTypes.Std.StringMsg;
using RosQuart = RosMessageTypes.Geometry.QuaternionMsg;
using Header = RosMessageTypes.Std.HeaderMsg;
using TimeR = RosMessageTypes.BuiltinInterfaces.TimeMsg;

// 
// we want to read the path topic from Linux and display it within unity in steps,while the interactable is on 
public class PathVisual : MonoBehaviour
{
    protected ROSConnection ros;
    int num_path=0;
    protected bool on;
    protected int type=1;
    protected List<GameObject> objects_path;
    protected List<PoseStamped> posestamps;
    protected Path pt;
    protected Header header;
    protected TimeR timeros;
    
    public GameObject parental_obj; // input the parent-transform object that all paths will attach to, default is cuboid at 0,0,0
    [SerializeField]
    protected Color c1 = Color.white;
    public Color c2 = new Color(0, 0, 0, 0);
    protected Color c3 = new Color(1, 0, 1, 1);

    // Start is called before the first frame update
    void Start()

    {
        ros = ROSConnection.GetOrCreateInstance();
        // topicname = $"{gameObject.name}_path";
        // Interactable = Interactable.GetComponent<GameObject>();
        ros.RegisterPublisher<PathL>("/path_all");  
        // ros.RegisterPublisher<BoolStringPrimative>("pathgen_HL2");
    }

    // Update is called once per frame
    public void CallPath()
    {
        on = true;
        display_path();
    }
    // public void ROSpathconverted(){
    //     // if(on == true){ // while the on status is set to true, run the display_path() [we want to prevent crashes/lagging from while loops, so use iterative if statemetns and updates  ]
    //     ros = ROSConnection.GetOrCreateInstance();
    //     type = 2;
    //     ros.Subscribe<Path>("/cfpath_optitracked",DisplayViz);
    //     Debug.Log("Subscribed to inputted path, /cfpath_optitracked");
    //     on = false; // only update/run once, then end, re-run if button pressed x2
    // }
    
    void display_path(){
        // if(on == true){ // while the on status is set to true, run the display_path() [we want to prevent crashes/lagging from while loops, so use iterative if statemetns and updates  ]
        ros = ROSConnection.GetOrCreateInstance();
        type = 1;
        num_path = 1;
        Debug.Log("loading the path generated (processed by ros)");
        // ros.Subscribe<Str>("/cf_nums",/);
        ros.Subscribe<PathL>("/cf_all_convert",DisplayViz);
        // if (num_path == null || num_path < 2){
        //     ros.Subscribe<Path>("/1_pathfinal",DisplayViz);
        // }
        // else{
        //     for(int i=0;i<num_path;i++){
        //         ros.Subscribe<Path>($"/{i}_pathfinal",DisplayViz);
        //     }
        // }
        Debug.Log("Subscribed to inputted path, /Path_holo");
        on = false; // only update/run once, then end, re-run if button pressed x2
    }
    void numtr(Str msg){
        num_path = Int32.Parse(msg.data);
    }    
    List<PoseStamped> desample(List<PoseStamped> array){
        int steps = 4;
        List<PoseStamped> desampled_array = new List<PoseStamped>();
        for(int i=0;i<array.Count;i++){
            if(i%steps==0){
                desampled_array.Add(array[i]);
            }
        }
        return desampled_array;   
    }
    // the visualization for Paths matters alot more for perfomance, since there are hundreds of points made on screen, we desample to the lowest we can go while being accurate
    void DisplayViz(PathL msg){ // only call when receiving the generated path from ROS, on ROS side, ensure we desample the path to be <64
        // PoseArray poses
        
        if (msg.pathlist[0].poses.Length > 64){
            Debug.Log("Path message contains more than 64 poses, Visualization canceled [Performance Patch 1]");
            return;
        }
        List<PoseStamped> array_poses = new List<PoseStamped>{};
        List<GameObject> objects_path = new List<GameObject>{};
        int index_1 = 0;
        for(int i=0;i<msg.pathlist.Length;i++){
            foreach(PoseStamped pose in msg.pathlist[i].poses){ 
                // make a game object in unity for each position of the path, link together with a spline/line to make it look like a path, orietnation arrows to display the direction
                array_poses.Add(pose);
                GameObject pathobj = GameObject.CreatePrimitive(PrimitiveType.Cube);   
                pathobj.transform.localScale -= new Vector3(0.99f, 0.99f, 0.99f); //
                pathobj.transform.position = pose.pose.position.From<FLU>();
                // pathobj.transform.position = ConvertRightHandedToLeftHandedVector(pose.pose.position.From<FLU>());
                Quaternion rosquart = pose.pose.orientation.From<FLU>();
                pathobj.transform.rotation = rosquart;   
                objects_path.Add(pathobj);
                index_1 += 1;
                // vector line handling:
                    // index += 1;, so index_2 should be +1;
                var lr = pathobj.AddComponent<LineRenderer>();
                lr.material = new Material(Shader.Find("Sprites/Default"));
                lr.SetColors(c1, c2); // white to cyan
                lr.SetWidth(.0009f,.0009f);
                lr.SetPosition(0, objects_path[index_1-1].transform.position); // the first pos of line is made, with the previous pathobj as start 
                lr.SetPosition(1, pathobj.transform.position); // the first pos of line is made, with pathobj as end 
            }
        }
            Debug.Log("Displaying Path of swarm in Local Space");
            Debug.Log("Drawing Vector Lines of each");
    }

    private Vector3 ConvertRightHandedToLeftHandedVector(Vector3 rightHandedVector)
    {      
        return new Vector3(-1.0f*rightHandedVector.x, -1.0f*rightHandedVector.y, -1.0f*rightHandedVector.z); // conversion is done by swapping the z and y axis of the input
    }
    // fix the use of the loop; learn namespaces and extensions of classes, such that a master class can keep track of all paths made
    public void PublishAll_Paths(){

        // new pathlist message is as follows:
        // int32 length
        // path[] pathlist
        // string[] names
        // on publish all paths, do a fetch for the cf4/object's name, appending it linearly with its pose, such that 
        // every pose added correspondes with an added cf name/id;
        // this will make it easier to call cf and execute its created path in the SwarmServr.py 


        // fetch all the cf gameobjects that were made earlier
        // demo with just 1 to 8 on the screen atm:
        List<Path> all_paths = new List<Path>();
        for(int i = 0;i<8;i++){ // change to use dictionary/reduce .find calls when done w demo
            try{
                Path cf1 = GameObject.Find($"cf{i}").GetComponent<CF_interactable>().public_path;
                
                Debug.Log($"Found a path for cf{i}, adding to list of paths to publish");
                if(cf1 != null){
                    string topicname = $"cf{i}_path";
                    all_paths.Add(cf1);
                    // ros.RegisterPublisher<Path>(topicname);  
                    // ros.Publish(topicname,cf1);
                    Debug.Log($"published  {topicname} to ros node ");
                }
        
            }
            catch (NullReferenceException ex) {
                Debug.Log($"cf{i} wasnt found, skipping step");
                continue;
            }
        }
        PathL pathpub = new PathL(all_paths.Count,all_paths.ToArray());
        ros.Publish("/path_all",pathpub);

    }

    public void DeleteAll_Paths(){
        GameObject cfx = GameObject.Find($"cf{1}");
        cfx.transform.position = new Vector3(-0.073f,1.546f,0.76f);

        Path Pt = cfx.GetComponent<CF_interactable>().public_path;
        timeros = new TimeR(0,0);
        header = new Header(2,timeros,"world");
        List<PoseStamped> posestamps = new List<PoseStamped>{}; // empty list
        // posemsgs = new List<Pose>();
        List<GameObject> objects_path = new List<GameObject>{};
        pt =new Path(
            header,
            posestamps.ToArray()
        );
        objects_path = cfx.GetComponent<CF_interactable>().objects_path;
        TrailRenderer tr = cfx.GetComponent<TrailRenderer>();
        tr.Clear();

        if(objects_path != null){
            for(int j=0;j<objects_path.Count;j++){
                GameObject.Destroy(objects_path[j]);
            }
        }
        Debug.Log($"reset position and deleted the path of the following: cf{1}");
    }
}
