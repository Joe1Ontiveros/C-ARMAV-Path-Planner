using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class LocalCheck : MonoBehaviour
{
    private GameObject pathobj;
    private List<GameObject> objects_path;
    // Start is called before the first frame update
    void Start()
    {
        
    }

    public void CalibrateZero(){ // the hololens 2 default zero is the place were the app starts, which needs to be changed to a ground-truth zero for controlling the swarm
        // here we will be mapping the local HOLOLENS 2 zero position, and shifting it to match the position of the Opti-track zero position
        // using custom zero-mark pose message;
        // using a given equation, transform the other objects, all based off the zero-point of the optitrack, being the CF# at position [0,0,0]
        

        // Currently not needed, since when we utilize CFPOS_REF(): we fetch and re-adjust interactables to the CF positions, which  
        
    }
    public void Reset_CF_OBJ(){
        // 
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

    // Update is called once per frame
    void Update()
    {
        
    }
}
