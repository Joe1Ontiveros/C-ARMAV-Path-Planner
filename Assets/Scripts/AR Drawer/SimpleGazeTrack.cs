using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.IO;

public class SimpleGazeTrack : MonoBehaviour
{
    private GameObject cameraRig;
    private GameObject hitObject;
    private float timer = 0f;
    private float clearInterval = 60f; // Clear data every 60 seconds
    private bool tracking;
    void Start()
    {
        cameraRig = GameObject.Find("CameraRig");
    }
    void Update()
    {   
        if(tracking){
            RaycastHit hit;
            if (Physics.Raycast(transform.position, transform.forward, out hit))
            {
                hitObject = hit.collider.gameObject;
                // Store hitObject data in a file
                string filePath = Application.persistentDataPath + "/gazeData.txt";
                string data = hitObject.name + "," + hit.point.ToString() + "," + hit.normal.ToString();
                Debug.Log(data);
                File.AppendAllText(filePath, data + "\n");
            }
            timer += Time.deltaTime;
            if (timer >= clearInterval)
            {
                // Clear the data file
                string filePath = Application.persistentDataPath + "/gazeData.txt";
                File.WriteAllText(filePath, string.Empty);
                timer = 0f;
            }

        }
    }
    void PositionalData()
    {
        Vector3 cameraRigPosition = cameraRig.transform.position;
        Quaternion cameraRigRotation = cameraRig.transform.rotation;
        string filePath = Application.persistentDataPath + "/analyticsData.txt";
        string data = "CameraRigPosition: " + cameraRigPosition.ToString() + ", CameraRigRotation: " + cameraRigRotation.ToString();
        Debug.Log(data);
        File.AppendAllText(filePath, data + "\n");
    }
    

    void StartAnalytics(){
        tracking = true;
        
    }
}   

