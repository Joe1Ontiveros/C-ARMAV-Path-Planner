using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;

public class TimeHandler : MonoBehaviour
{
    public DateTime[] timeStamps_global;
    public DateTime instance_timestamp;
    public DateTime time_of_experiment;

    private float nsecs;
    private uint minutes;
    private CF_server cfServer;
    private GameObject origin_p;

    public void FetchInteractTimes(CF_server cfServer)
    {
        // Collect timestamps from each CF_interactable in the scene
        List<string> formattedTimes = new List<string>();
        foreach (var kv in cfServer.AllCF)
        {
            var cfInteractable = kv.Value.GetComponent<CF_interactable>();
            if (cfInteractable != null)
            {
                // Use the time function from CF_interactable
                DateTime lastTime = cfInteractable.GetLastInteractionTime();
                string name = kv.Key;
                string formatted = $"{name}: {lastTime:yyyy-MM-dd HH:mm:ss.fff}";
                formattedTimes.Add(formatted);
            }
        }
        // Store or export as needed
        timeStamps_global = new DateTime[formattedTimes.Count];
        for (int i = 0; i < formattedTimes.Count; i++)
        {
            Debug.Log(formattedTimes[i]);
        }

        string exportString = string.Join("\n", formattedTimes);
        Debug.Log("All interaction times:\n" + exportString);

        // If you want to publish to ROS:
        // cfServer.ros.Publish("hololens/interaction_times_all", new Str(exportString));
    }

    private Coroutine intervalCoroutine;

    private void OnEnable()
    {
        intervalCoroutine = StartCoroutine(CollectTimesEveryMinute());
    }

    private void OnDisable()
    {
        if (intervalCoroutine != null)
            StopCoroutine(intervalCoroutine);
    }
    private void Start() {
        origin_p = GameObject.Find("ROSExamples");
        cfServer = origin_p.GetComponent<CF_server>();
    }
    private IEnumerator CollectTimesEveryMinute()
    {
        while (true)
        {
            if (cfServer != null)
            {
                FetchInteractTimes(cfServer);
            }
            yield return new WaitForSeconds(60f);
        }
    }
}