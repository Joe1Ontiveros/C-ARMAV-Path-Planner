using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System;


///





//  USE THIS THE SCENE/UNITY PROJECT WHERE THIS SCRIPT IS LOCATED! 








//
// using Console;

using Unity.Robotics.ROSTCPConnector.ROSGeometry;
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
using UnityEditor.UI;

// we use this script to handle path creation as the user picks up a an object, attached to each CF representative object

// we use this script to handle path creation as the user picks up a an object, attached to each CF representative object
public class CF_interactable : MonoBehaviour
{
    private Header header;
    private DateTime lastInteractionTime;

    // [SerializeField]
    // public GameObject CF_viz = null; // must be declared for it's usage in visualizing the path
    private TimeR timeros;
    [SerializeField]
    private MeshRenderer meshRenderer;
    [SerializeField]
    private Material[] materials;
    private int currentMaterialSelection;
    private ROSConnection ros;
    public Transform rosExamples;
    public float interaction_status;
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
    private List<Path> Paths_to_pub = new List<Path>();
    private bool cf_offline = false;
    public bool selected = false; // bool for determining if self is selected or not 
    public bool IndivSwarm = false; // bool for individual tasking
    private bool ActiveTrack = false;
    // private float publishMessageFrequency = 0.5f;
    private List<Pose> posemsgs = new List<Pose>();
    private string StringParam;
    private PoseStamped postimed;
    // public LineRenderer lr;
    private float timeStart;
    private int timeout = 0; // var for time-out status of while loops
    private List<Vector3> positions_path = new List<Vector3>();

    // private List<Path> Paths_All;
    private Pose newmsg;
    // private float timeLIMIT = 60.0f;
    public Path public_path;
    public List<GameObject> objects_path = new List<GameObject> { };
    private BoolStringPrimative ROSMsgStr;
    private DebugUser debug;
    public string topicname;
    private Transform parentTransform;
    // private obj
    // Start is called before the first frame update
    void Start()
    {
        if (meshRenderer == null)
        {
            meshRenderer = GetComponent<MeshRenderer>();
        }
        ros = ROSConnection.GetOrCreateInstance();
        timeros = new TimeR(0, 0);
        header = new Header(2, timeros, "world");
        debug = GameObject.Find("Statexp")?.GetComponent<DebugUser>();
    }
    public void DeletePath()
    {
        public_path = null;
        gameObject.transform.position = new Vector3(0f, 0f, 0f);
        TrailRenderer tr = gameObject.GetComponent<TrailRenderer>();
        if (tr != null)
        {
            tr.Clear();
        }

        debug.Log($"reset position and deleted the path of the following: {gameObject.name}");
        if (objects_path != null && objects_path.Count > 2)
        {
            for (int i = 2; i < objects_path.Count; i++)
            {
                LineRenderer lr = objects_path[i].GetComponent<LineRenderer>();
                if (lr != null)
                {
                    GameObject.Destroy(lr);
                }
            }
        }
        if (objects_path != null)
        {
            foreach (GameObject obj in objects_path)
            {
                if (obj != null)
                {
                    GameObject.Destroy(obj);
                }
            }
        }
        objects_path = new List<GameObject>();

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
    // todo: ensure courotine does delete the path/restart its creation unless delete function, 


    IEnumerator IllustratePath() // because of the coroutine, we need to place this script elsewhere and have it called by the interaction object, to prevent the obj being un-interactable during execution
    {
        if(public_path!= null)
        {
            // delete the path and clear the 3d objects (call delete path)
            DeletePath();
            
        }


        debug.Log($"Interactable for {gameObject.name} was called");
        posemsgs = new List<Pose>();
        List<PoseStamped> posestamps = new List<PoseStamped>();
        objects_path = new List<GameObject> { };
        int i = 0;
        timeout = 0;
        // create an empty object, this will house our truth path made by the user which can be turned on or off
        // 2-step check/add for positions, until timeout reached or button end-press
        while (ActiveTrack == true && timeout < 800)
        {
            i += 1;
            Vector3 pos = Interactable.transform.position;
            Quaternion rotat = Interactable.transform.rotation;

            // Convert the position and rotation using FromROS function
            (Vector3 localPosition, Quaternion localRotation) = FromROS(pos, rotat, parentTransform.position, true);
        
            // Create the new Pose message directly
            Point posr = new Point(localPosition.x, localPosition.y, -1*localPosition.z);
            RosQuart rot = new RosQuart(localRotation.x, localRotation.y, localRotation.z, localRotation.w);
            newmsg = new Pose(posr, rot);

            timeros = new TimeR((uint)(i + 1), (uint)i);
            header.stamp = timeros;
            header.frame_id = "map";
            postimed = new PoseStamped(header, newmsg);
            posestamps.Add(postimed);
            timeout += 1;
            debug.Log("added new positional data to interacted object ROS Msg");
            yield return new WaitForSeconds(0.25f);

            // Creating vector-lines:
            GameObject pathobj = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            pathobj.name = $"Path_{gameObject.name}_";
            // pathobj.transform.SetParent(gameObject.transform.GetChild(0)); // make it child to CF_viz obj for ease of deletion and handling
            pathobj.transform.localScale -= new Vector3(0.99f, 0.99f, 0.99f); //
            pathobj.transform.position = pos;


            // if (i == 800 || !ActiveTrack)
            // {
            GameObject finalPathObj = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            finalPathObj.transform.localScale -= new Vector3(0.99f, 0.99f, 0.99f);
            finalPathObj.transform.position = localPosition;
            // finalPathObj.transform.rotation = localRotation;
            // rotations do not get visualized due the transform (its not really accurate in Unity )
            finalPathObj.GetComponent<Renderer>().material.color = Color.green;
            objects_path.Add(finalPathObj); // add to the list so we can delete as normal

            // }

            if (i > 2 && objects_path.Count > i - 2)
            {
                pathobj.AddComponent<LineRenderer>();
                LineRenderer lr = pathobj.GetComponent<LineRenderer>();
                lr.material = new Material(Shader.Find("Sprites/Default"));
                lr.material.SetColor("_WireColor", meshRenderer.material.GetColor("_WireColor"));
                lr.SetColors(c1, c2); // white to [C2], we will change C2 to align with each CF (different colors for each CF)
                lr.SetWidth(.0009f, .0009f);
                lr.SetPosition(0, objects_path[i - 2].transform.position); // the first pos of line is made, with the previous pathobj as start 
                lr.SetPosition(1, pathobj.transform.position); // the first pos of line is made, with pathobj as end 
            }
            objects_path.Add(pathobj);
            public_path = new Path(header, posestamps.ToArray());
        }
        debug.Log($"exiting Coroutine of {gameObject.name}");
        // the path is assigned to the publicly accessible path object, we save it until its time to upload, then upload all the poses
        // from each cf# object on the gamescene
    }

   // that is start from end of array and append as needed (if exists, add positions, else anew/as current script)
    // IEnumerator IllustratePath() // becauuse of the courtine, we need to place this script elsewhere and have it called by the interaction object, to prevent the obj being un-interactable during execution
    // {
    //     posemsgs = new List<Pose>();
    //     List<PoseStamped> posestamps = new List<PoseStamped>();
    //     objects_path = new List<GameObject> { };
    //     int i = 0;
    //     timeout = 0;
    //     // create an empty object, this will house our truth path made by the user which can be turned on or off
    //     // 2-step check/add for positions, until timeout reached or button end-press
    //     while (ActiveTrack == true && timeout < 800)
    //     {
    //         i += 1;
    //         Vector3 pos = Interactable.transform.position;
    //         //if(Check_Pose(pos)==false){ // chekc if the pose is valid before entering  -> pushed to the ros side (less compute)
    //         Quaternion rotat = new Quaternion(Interactable.transform.localScale.x, Interactable.transform.localScale.y, Interactable.transform.localScale.z, 1);
    //         Point posr = pos.To<FLU>(); // we convert back to the original optitrack coordinate frame then add
    //         RosQuart rot = rotat.To<FLU>();
    //         newmsg = new Pose
    //         (
    //             posr,
    //             rot
    //         );
    //         // Undo the transforms from the origin alignment
    //         Vector3 unityWorldPosition = newmsg.position.From<FLU>();
    //         Vector3 localPosition = new Vector3(-unityWorldPosition.x, unityWorldPosition.y, -unityWorldPosition.z) + parentTransform.position;
    //         Quaternion localRotation = newmsg.orientation.From<FLU>();
    //         newmsg.position = localPosition.To<FLU>();
    //         newmsg.orientation = localRotation.To<FLU>();
    //         // concatination of CreatePath() to reduce general runtime [Perfomance Patch 1]: reduction from ~O(n^2) to O(n)->64
    //         timeros = new TimeR((uint)(i + 1), (uint)i);
    //         header.stamp = timeros;
    //         header.frame_id = "map";
    //         postimed = new PoseStamped(header, newmsg);
    //         posestamps.Add(postimed);
    //         timeout += 1;
    //         debug.Log("added new positional data to interacted object ROS Msg");
    //         yield return new WaitForSeconds(0.25f);
    //         // creating vector-lines:
    //         GameObject pathobj = GameObject.CreatePrimitive(PrimitiveType.Capsule);
    //         // pathobj.transform.SetParent(gameObject.transform.GetChild(0)); // make it child to CF_viz obj for ease of deletion and handling
    //         pathobj.transform.localScale -= new Vector3(0.99f, 0.99f, 0.99f); //
    //         pathobj.transform.position = pos;
    //         // Quaternion rosquart = newmsg.pose.orientation.From<FLU>();
    //         // pathobj.transform.rotation = rosquart;
    //         if (i > 2 && objects_path.Count > i - 2)
    //         { // we create the line as the cf is being interacted with, so user can see it [broken]
    //             // index += 1;, so index_2 should be +1;
    //             pathobj.AddComponent<LineRenderer>();
    //             LineRenderer lr = pathobj.GetComponent<LineRenderer>();
    //             lr.material = new Material(Shader.Find("Sprites/Default"));
    //             lr.material.SetColor("_WireColor", meshRenderer.material.GetColor("_WireColor"));
    //             lr.SetColors(c1, c2); // white to [C2] , we will change C2 to aligh with each CF (different colors for each CF)
    //             lr.SetWidth(.0009f, .0009f);
    //             lr.SetPosition(0, objects_path[i - 2].transform.position); // the first pos of line is made, with the previous pathobj as start 
    //             lr.SetPosition(1, pathobj.transform.position); // the first pos of line is made, with pathobj as end 
    //         }
    //         objects_path.Add(pathobj);
    //         public_path = new Path(
    //             header,
    //             posestamps.ToArray()
    //         );
    //     }
    //     debug.Log($"exiting Courotine of {gameObject.name}");
    //     // the path is assigned to  the publicly accesible path object, we save it until its time to upload, then upload all the poses
    //     // from each cf# object on the gamescene
    // }

    public void CF_select()
    {
        // when the user clicks/is clicking the object ("click means interacts with")
        // we want to add visual feedback, then add to a list of CF's selected,
        // until user clicks again, or trashcan selected,
        // only works if nav-goal mode is true, that is dis-regard interactive couritine for this 

        if (GameObject.Find("") == true)
        {

        }
        selected = true;
        debug.Log($"User selected {gameObject.name} object as indiv");

        // set the visualization:

        // save timestamp 
        float timest = CheckTimestampAndAssignValue();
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

        rosExamples = arMarker.Find("ROSExamples");
        if (rosExamples == null)
        {
            debug.Log("ROSExamples not found under ARMarker.");
            // debug.LogError($"COULD NOT FIND ROSExamples under ARMARKER {arMarker.name}");
            return null;
        }
        else{
            Transform mapTransform = GameObject.Find("map")?.transform;

            rosExamples.rotation = mapTransform.rotation;
            // debug.Log($"Found correct parent: {rosExamples}");
            return rosExamples;
        }

        // // Set the orientation of the parent to match the "map" GameObject
        // Transform mapTransform = GameObject.Find("map")?.transform;
        // if (mapTransform != null)
        // {
        //     rosExamples.rotation = mapTransform.rotation;
        // }

        // if (rosExamples != null)
        // {
        //     debug.Log($"Found correct parent: {rosExamples}");
        // }
        // else
        // {
        //     debug.Log("ROSExamples is null.");
        // }
        // return rosExamples;
    }


    public (Vector3, Quaternion) FromROS(Vector3 ps, Quaternion rot,Vector3 parentTf, bool inverse = false)
    {
        Vector3 position;
        Quaternion rotation;

        if (!inverse)
        {
            position = new Vector3(-ps.y, ps.z, ps.x) + parentTf; // ROS TO UNITY
            rotation = Quaternion.Inverse(rot);
        }
        else
        {
            position = new Vector3(ps.z, ps.x, -ps.y) -  parentTf; // UNITY TO ROS
            rotation = Quaternion.Inverse(rot);
        }

        return (position, rotation);
    }


    public void Init_CFtrack()
    {
        // initializes the drawing of the cf's position using VICON/CrazySwarm /pose/
        // this simply publishes a readable node on the linux side with different states, the drawing/recording is done on there
        ActiveTrack = true;
        parentTransform = FindCorrectParentTransform();
        if (parentTransform == null)
        {
            parentTransform = new GameObject().transform;
            parentTransform.position = new Vector3(0, 0, 0);
        }
        StartCoroutine(IllustratePath());
        interaction_status = CheckTimestampAndAssignValue();

    }
    public void single_selection()
    {
        // using a booelan vlaue, we allow users to select individual cf's for tasking and management of the swarm

    }
    public void EndTrackingCf()
    {
        ActiveTrack = false;
        debug.Log("finished tracking end CF");
    }
}