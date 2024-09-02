using UnityEngine;

using System.Linq;

// this is the fetch for the HoloLens global position/origin 




// ROS # & ROS TCP Unity API:
using Unity.Robotics.ROSTCPConnector.ROSGeometry;
using RosMessageTypes.Geometry;
using Unity.Robotics.ROSTCPConnector;

// we need marker for this call:
using Marker = RosMessageTypes.Visualization.MarkerMsg;

// C# System:
using System.Collections.Generic;
using System;

using Unity.Robotics.ROSTCPConnector.ROSGeometry;
using Point = RosMessageTypes.Geometry.PointMsg;
using Unity.Robotics.ROSTCPConnector;
// using Path = RosMessageTypes.Nav.PathMsg;
using PoseStamped = RosMessageTypes.Geometry.PoseStampedMsg;
using Pose = RosMessageTypes.Geometry.PoseMsg;
// using Path = RosMessageTypes..PathMsg;
using BoolStringPrimative = RosMessageTypes.Std.StringMsg;
using RosQuart = RosMessageTypes.Geometry.QuaternionMsg;
using Header = RosMessageTypes.Std.HeaderMsg;
using TimeR = RosMessageTypes.BuiltinInterfaces.TimeMsg;
public class ARDmapper : MonoBehaviour
{
    // Start is called before the first frame update
    protected int DesampleScale; 
    protected bool LiveMAP;

    [SerializeField] 
    public GameObject HL2; // input camera scene object to avoid searching for it
    protected ROSConnection ros;
    private Vector3 Optitrack_Origin;
    protected Vector3 LocalizedHS2_point;
    protected Quaternion HS2_dir;
    public GameObject FenceObj;
    private Header header;
    private bool enable = false;
    private Marker HLposmark;
    private TimeR timeros; 
    protected Pose posr;
    protected Marker mark = new Marker();
    public GameObject pathobj;
    void Start(){    



        ros = ROSConnection.GetOrCreateInstance();
        ros.RegisterPublisher<Marker>("/HL_Position"); // use pose since marker results in buffer errors
        
        timeros = new TimeR((uint)(1+1),(uint)1);
        // Marker mark = new Marker(); // initialize the marker for later usage/publishing
        mark.header.frame_id = "world";
        mark.header.stamp = timeros;
        mark.type=Marker.ARROW;
        mark.pose = new Pose();
        // mark.pose.orientation = new RosQuart();
        mark.scale.x = 0.3f;
        mark.scale.y = 0.1f;
        mark.scale.z = 0.1f;
        mark.color.a = 1;
        mark.color.r = 1;
        mark.color.g = 0;
        mark.color.b = 0;
        mark.id = 0;

    }
    public void check_geomarker(){
        if(enable == true){
            ros.Subscribe<Marker>("/geofence_mark", GeoFence);   
        }
        else {
            Debug.Log("Enabled boolean was checked as being falsed, Geomarker was not called");
        }   // cTODO: create a namespace package for all of the cf scripts, and a master script for the button functions, too many if's!
    }
    void GeoFence(Marker Msg)
    {
        /// geometry_msgs/Pose pose                 # Pose of the object
        // geometry_msgs/Vector3 scale             # Scale of the object 1,1,1 means default (usually 1 meter square)
        // std_msgs/ColorRGBA color             # Color [0.0-1.0]
        if(enable){
            FenceObj.transform.position = Msg.pose.position.From<FLU>();
            FenceObj.transform.localScale += FenceObj.transform.localScale - Msg.scale.From<FLU>();
        }
    }
    // optional marker publisher, replaced by Opit-track tracking of the hololens 
    public void UploadHLPosition(){
        timeros = new TimeR((uint)(1+1),(uint)1);
        Vector3 pos = HL2.transform.position;
        Quaternion rotat = HL2.transform.rotation;
        Point posrx = pos.To<FLU>();
        RosQuart rot = rotat.To<FLU>();
        mark.pose.position  = posrx;
        mark.pose.orientation = rot;
        Debug.Log("Published HL2 position as /HL_position");
        ros.Publish("/HL_Position",mark);
    }


    public void CreateZero(){ // creates objects that represent the Zero-position/start;
        // int index_1 = 0;
        // use to test where the 0,0 , 1 meter from it, and 2 meter from it are within the Hololens space,
        // for visual refernece/debugging only;
        List<GameObject> objects_path = new List<GameObject>{};
        pathobj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        pathobj.transform.localScale -= new Vector3(0.95f, 0.95f, 0.95f); //Consider using a lerp or something
        pathobj.transform.position = new Vector3(0.0f,0.0f,0.0f);
        objects_path.Add(pathobj);
      for(int j = 0;j<4;j++){ // loop for x, (1,2) to (-1,-2) meters
            int d = 1;
            if (j>2){
                d = -1;
            }
            // make a game object in unity for each position, link together with a spline/line to make it look like a path, orietnation arrows to display the direction
            pathobj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pathobj.transform.localScale -= new Vector3(0.95f, 0.95f, 0.95f); //Consider using a lerp or something
            
            pathobj.transform.position = new Vector3(j+d,0.0f,0.0f);
            objects_path.Add(pathobj);
        }
      for(int j = 0;j<4;j++){ // loop for y, (1,2) to (-1,-2) meters
            int d = 1;
            if (j>2){
                d = -1;
            }
            // make a game object in unity for each position, link together with a spline/line to make it look like a path, orietnation arrows to display the direction
            pathobj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pathobj.transform.localScale -= new Vector3(0.95f, 0.95f, 0.95f); //Consider using a lerp or something 
            pathobj.transform.position = new Vector3(0.0f,j+d,0.0f);
            objects_path.Add(pathobj);
        }
        pathobj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        pathobj.transform.localScale -= new Vector3(0.95f, 0.95f, 0.95f); //Consider using a lerp or something
        pathobj.transform.position = new Vector3(0.0f,0.0f,1.0f);
        objects_path.Add(pathobj);
        Debug.Log("Displaying Local Zero in Local Space");
    }

    public void CalibrationExperiment(){
        // we allign the 3D-origin in relation to a set 3D-sphere at the center of the room 
        // world locking tools are used to maintain this origin throughout experimentation







    }


    
}



