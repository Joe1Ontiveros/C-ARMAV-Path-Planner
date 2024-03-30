using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;

using Unity.Robotics.ROSTCPConnector.ROSGeometry;
using PoseStamped = RosMessageTypes.Geometry.PoseStampedMsg;
using Unity.Robotics.ROSTCPConnector;

// succesfully connects and displays the connection status to the hololens, 
// currently having trouble connecting to the ros with another script as well/at the same time;
// TODO: figure out a way to close subscribers,
// WARNING: Possible memory leak

public class TCPstatus : MonoBehaviour
{
    public TMPro.TextMeshProUGUI messageText;
    private string status = "IP Offline"; 
    private ROSConnection ros;
    Color c = new Color(1.0f, 0.8f, 0f, 1.0f);


    // Start is called before the first frame update
    void Start()
    {  
        ros = ROSConnection.GetOrCreateInstance(); // Get ROS connection static instance
        if(ros.HasConnectionError){
            status="ROS OFFLINE";
            Debug.Log("ROS is not connected");

        }
        else{
            // ros.Subscribe<PoseStamped>("/cf3/pose", Status);   
            status="Online";
            Debug.Log(" ");
        }
    }
    private void Status(PoseStamped Msg) {   
        if(Msg.header.stamp.sec > 0.0f){ // if the pose has a timestamp epoch greater than 0s then it exists
            status = "Online";
        }
        else{
            status = "Offline";
            Debug.Log("Cf1 is not connected");
        }
    }

    public void Update() // Or other method
    {
   
    }
    public void update_stat(){
         
        messageText.SetText(status);
        if(status == "Online"){
            messageText.color = Color.green;
        }
        else{
            messageText.color = Color.red;
        }
    }
    // Update is called once per frame
}
