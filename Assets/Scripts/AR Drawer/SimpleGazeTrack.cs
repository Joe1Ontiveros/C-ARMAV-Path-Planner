using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SimpleGazeTrack : MonoBehaviour

{
    private GameObject Camera;
    // Start is called before the first frame update
    void Start()
    {
        
    }

    // Update is called to record gaze data (for experimentation or other-use)
    void FixedUpdate()
    {
        Camera = GameObject.Find("CameraRig");
        



        Debug.Log("Updated gaze outgoing tracking topic (record in rosbag)");
    }

}
