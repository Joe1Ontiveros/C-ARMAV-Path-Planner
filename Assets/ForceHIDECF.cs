using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ForceHIDECF : MonoBehaviour
{
    public void HIDECFX()
    {
        GameObject[] allObjects = GameObject.FindObjectsOfType<GameObject>();
        foreach (GameObject obj in allObjects)
        {
            if (obj.name == "CF1")
            {
                obj.SetActive(false);
                Debug.Log("Successfully hid CF1 origin marker: " + obj.name);
            }
        }
    }
}
