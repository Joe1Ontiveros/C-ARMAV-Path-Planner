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
    public GameObject menu2;
    [SerializeField]
    public GameObject FPS;
    [SerializeField]
    public GameObject Guide;
    [SerializeField]
    public TMPro.TextMeshProUGUI PathFail;
    public GameObject DebugCS;
    private List<GameObject> All_UI;
    private List<CanvasElementRoundedRect> UI_shadercomps; // list of UI components that can be edited in settings;
    private List<GameObject> All_UI_text;
    public void Start(){
        HideMenu2();
    }
    // Start is called before the first frame update
    public void ShowMenu2(){
        menu2.SetActive(true);
        Guide.SetActive(false);
        Debug.Log("Showing Advanced Controls menu");
    }
    public void HideMenu2(){
        menu2.SetActive(false);
        Debug.Log("Hid Advanced Controls menu");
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
    public void ChangePathState(bool state){
        // pathfailed = state;
        // if(pathfailed){

        //     PathFail.text = "Error, Path was detected to collide with a object, rewrite! (spatial mesh conflict)";
        //     // PathFail.VertexColor = Colorx
        //     pathfailed = false;
        // }
        // else{
            
        //     PathFail.text = "Path passed check and was succesfully uploaded to the Swarm";
        // }
        
    }
    void TextSize(){

    }
    public void ColorChange(Color UI_NewColor){
        Debug.Log("Colr changed button was selected");
        // foreach(CanvasElementRoundedRect ui_c in UI_shadercomps){
        //     ui_c.Color(UI_NewColor);
        // }
    }



    
}



