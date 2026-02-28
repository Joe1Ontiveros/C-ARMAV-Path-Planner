using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Microsoft.MixedReality.GraphicsTools;
// handles various miscellenous/non-swarm related UI controls and settings for the HoloLens
public class SceneEnabler : MonoBehaviour 
{
    bool pathfailed = true;
    [SerializeField]
    public GameObject root;
    [SerializeField]
    public GameObject FPS;
    [SerializeField]
    public GameObject Guide;
    public bool manual = false;
    [SerializeField]
    public GameObject waypointplate;
    [SerializeField]
    public TMPro.TextMeshProUGUI PathFail;
    public GameObject DebugCS;
    private List<GameObject> All_UI;
    private List<CanvasElementRoundedRect> UI_shadercomps; // list of UI components that can be edited in settings;
    private List<GameObject> All_UI_text;
    private DebugUser debug;
    public void Start(){
        // HideMenu2();
        debug = GameObject.Find("Statexp")?.GetComponent<DebugUser>();
        if (debug == null)
        {
            debug = gameObject.AddComponent<DebugUser>();
        }
    }
    public void HideDebugFPS(){
        FPS.SetActive(false);
        DebugCS.SetActive(false);
        Debug.Log("hiding Diagnostic menu");
    }
    public void ShowDebugFPS(){
        FPS.SetActive(true);
        DebugCS.SetActive(true);
        Debug.Log("showing Diagnostic menu");
    }
    public void ShowGuide(){
        Guide.SetActive(true);
        Debug.Log("Showing Tutorial");
    }
    public void HideGuide(){
        Guide.SetActive(false);
        Debug.Log("Hid Tutorial");
    }
    public void HideWayPlace(){
        waypointplate.SetActive(false);
    }   
    public void ShowWayPlace(){
        manual = !manual;
        waypointplate.SetActive(manual);
    }
}



