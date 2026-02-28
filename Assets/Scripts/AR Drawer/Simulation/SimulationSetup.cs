using System.Collections;
using System.Collections.Generic;
using UnityEngine;
public class SimulationSetup : MonoBehaviour
{
    [Header("Prefabs & Options")]
    [SerializeField] private GameObject mavPrefab;            // prefab to instantiate for each CF entry
    [SerializeField] private Transform mavParent;             // optional parent for spawned MAVs

    // internal refs
    private CF_server cfServer;
    private DebugUser debug;
    private readonly Dictionary<string, GameObject> spawnedMAVs = new Dictionary<string, GameObject>();
    void Start()
    {
        // find CF_server on ROSExamples (matches CF_server.cs startup pattern)
        GameObject origin = GameObject.Find("ROSExamples");
        if (origin != null)
            cfServer = origin.GetComponent<CF_server>();

        debug = GameObject.Find("Statexp")?.GetComponent<DebugUser>();
        if (debug == null)
            debug = gameObject.AddComponent<DebugUser>();

        if (cfServer == null)
        {
            debug.LogWarning("CF_server not found on 'ROSExamples' - SimulationSetup will be idle until SetupMAVs is called.");
            return;
        }
        // optional auto-setup if prefab assigned
        if (mavPrefab != null)
            SetupMAVs();
    }
    // Call this to create MAV instances for every entry in CF_server.AllCF
    [ContextMenu("Setup MAVs")]
    public void SetupMAVs()
    {
        if (cfServer == null)
        {
            debug.LogError("Cannot SetupMAVs: CF_server reference is null.");
            return;
        }
        if (mavPrefab == null)
        {
            debug.LogError("Cannot SetupMAVs: mavPrefab is not assigned.");
            return;
        }
        // Clear any existing spawned MAVs first
        ClearMAVs();
        foreach (KeyValuePair<string, GameObject> kv in cfServer.AllCF)
        {
            string id = kv.Key;
            GameObject sourceObj = kv.Value;
            if (sourceObj == null || sourceObj.name == "cf1")
            {
                debug.LogWarning($"CF entry '{id}' has null GameObject; skipping.");
                continue;
            }

            Vector3 pos = sourceObj.transform.position;
            Quaternion rot = sourceObj.transform.rotation;
            GameObject mav = Instantiate(mavPrefab, pos, rot, mavParent);
            mav.name = $"MAV_{id}";
            spawnedMAVs[id] = mav;
        }

        debug.Log($"Spawned {spawnedMAVs.Count} MAV(s) from CF_server.AllCF.");
    }

    // Destroy all spawned MAVs and clear mapping
    [ContextMenu("Clear MAVs")]
    public void ClearMAVs()
    {
        foreach (var kv in spawnedMAVs)
        {
            if (kv.Value != null)
                Destroy(kv.Value);
        }
        spawnedMAVs.Clear();
        debug.Log("Cleared spawned MAVs.");
    }

    // Call to update positions of spawned MAVs to match CF_server objects
    [ContextMenu("Sync MAV Positions")]
    public void UpdateMAVPositions()
    {
        if (cfServer == null)
        {
            debug.LogWarning("CF_server is null; cannot Sync MAV positions.");
            return;
        }

        foreach (KeyValuePair<string, GameObject> kv in cfServer.AllCF)
        {
            string id = kv.Key;
            GameObject sourceObj = kv.Value;
            if (sourceObj == null) continue;

            if (spawnedMAVs.TryGetValue(id, out GameObject mav))
            {
                if (mav != null)
                {
                    mav.transform.position = sourceObj.transform.position;
                    mav.transform.rotation = sourceObj.transform.rotation;
                }
            }
            else
            {
                // optionally spawn missing MAVs on-the-fly
                if (mavPrefab != null)
                {
                    GameObject newMav = Instantiate(mavPrefab, sourceObj.transform.position, sourceObj.transform.rotation, mavParent);
                    newMav.name = $"MAV_{id}";
                    spawnedMAVs[id] = newMav;
                    debug.Log($"Spawned missing MAV for {id}");
                }
            }
        }
    }
}
