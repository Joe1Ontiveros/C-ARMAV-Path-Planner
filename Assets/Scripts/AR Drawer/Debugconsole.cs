using UnityEngine;

public class Debugconsole : MonoBehaviour
{
    TextMesh textMesh;

 // Use this for initialization
    void Start (){
        textMesh = gameObject.GetComponentInChildren<TextMesh>();
        OnEnable();
    }

    public void OnEnable()
    {
        Debug.developerConsoleVisible = true;
    }

    public void OnDisable()
    {
        Debug.developerConsoleVisible = false;
    }
}