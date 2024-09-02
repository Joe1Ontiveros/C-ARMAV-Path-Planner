using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System;
using Unity.Robotics.ROSTCPConnector;
using TMPro;

public class DebugUser : MonoBehaviour
{
    [SerializeField]
    public GameObject Text_obj;
    public bool debug_log;
    private string debug_log_txt = "Null";
    private TMP_Text textMeshPro;

    public void Log(string msg)
    {
        debug_log_txt = msg;
        Debug.Log(msg);
        if (textMeshPro != null)
        {
            textMeshPro.color = Color.green;
            textMeshPro.text = debug_log_txt; // Update textMeshPro.text
        }
    }

    public void LogWarning(string msg)
    {
        debug_log_txt = msg;
        Debug.LogWarning(msg);
        if (textMeshPro != null)
        {
            textMeshPro.color = Color.yellow;
            textMeshPro.text = debug_log_txt; // Update textMeshPro.text
        }
    }

    public void LogError(string msg)
    {
        debug_log_txt = msg;
        Debug.LogError(msg);
        if (textMeshPro != null)
        {
            textMeshPro.color = Color.red;
            textMeshPro.text = debug_log_txt; // Update textMeshPro.text
        }
    }

    public void Start()
    {
        if (Text_obj != null)
        {
            textMeshPro = Text_obj.GetComponent<TMP_Text>();
            if (textMeshPro != null)
            {
                textMeshPro.text = "Initialized....";
                Debug.Log("TMP_Text component found and text set.");
            }
            else
            {
                Debug.LogWarning("TMP_Text component not found on the Text_obj.");
            }
        }
        else
        {
            Debug.LogWarning("Text_obj is not assigned.");
        }
    }

    public void Update()
    {
        if (debug_log && textMeshPro != null)
        {
            textMeshPro.text = debug_log_txt;
        }
    }
}