using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SceneEnabler : MonoBehaviour

{

    public GameObject menu2;
    // Start is called before the first frame update
    void Start()
    {
    //  menu2 = GameObject.Find("AdvControls");   
    }

    // Update is called once per frame
    void Update()
    {
        
    }
    public void ShowMenu2(){
        menu2.SetActive(true);
        Debug.Log("Showing Advanced Controls menu");

    }
    public void HideMenu2(){
        menu2.SetActive(false);
        Debug.Log("Hid Advanced Controls menu");
    }

    void HideDebugFPS(){

    }
    void ShowDebugFPS(){

    }
    void ShowDebugROS(){

    }
    void HideDebugROS(){

    }





}
