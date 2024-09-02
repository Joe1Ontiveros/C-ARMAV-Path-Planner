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
public class CognitiveLoad1 : MonoBehaviour
{


    public GameObject SimpleGazeOBJ;

    public void Start(){

        // fetches all relevant objects and scripts/variables for experiment and to publish as ROS, back to host
        
        //get gaze-track script + diagnostics.
        SimpleGazeOBJ = GameObject.Find("SimpleGaze");




        Debug.Log("Experiment 1 is ready to launch");


    }


    // public void Initialize(){
    //     // setup the experimental sapce nad 
    // }




}