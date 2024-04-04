using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

using Microsoft.MixedReality.GraphicsTools;
// handles various miscellenous/non-swarm related UI controls and settings for the HoloLens
public class SceneEnabler : MonoBehaviour 

{
    [SerializeField]
    public GameObject root;
    [SerializeField]
    public GameObject menu2;
    [SerializeField]
    public GameObject FPS;
    [SerializeField]
    public GameObject Guide;
    private List<GameObject> All_UI;
    private List<CanvasElementRoundedRect> UI_shadercomps; // list of UI components that can be edited in settings;
    private List<GameObject> All_UI_text;
    public void Start(){
        HideMenu2();
        // fetch all UI elements pre-tagged with Interface in the Unity Scene
        GameObject[] tagged_ui=GameObject.FindGameObjectsWithTag("interface");
        foreach(GameObject ui in tagged_ui){
            All_UI.Add(ui);
            UI_shadercomps.Add(ui.GetComponent<CanvasElementRoundedRect>());
        }
    }
    // Start is called before the first frame update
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
    void ShowGuide(){

    }
    void HideGuide(){

    }
    void TextSize(){

    }
    void ColorChange(Color UI_NewColor){
        Debug.Log("Colr changed button was selected");
        // foreach(CanvasElementRoundedRect ui_c in UI_shadercomps){
        //     ui_c.Color(UI_NewColor);
        // }
    }
}
