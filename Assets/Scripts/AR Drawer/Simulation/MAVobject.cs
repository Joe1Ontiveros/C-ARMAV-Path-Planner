using System.Collections;
using UnityEngine;
using Unity.Robotics.ROSTCPConnector;
using Unity.Robotics.ROSTCPConnector.ROSGeometry;
using PoseStamped = RosMessageTypes.Geometry.PoseStampedMsg;

public class MAVobject : MonoBehaviour
{
    [Header("Simulation")]
    public bool active_sim = false;                       // when true, object follows incoming ROS poses
    [Tooltip("ROS topic to subscribe to. If empty will use '<name>_sim/position'")]
    public string topicOverride = "";
    [Header("Motion")]
    public float positionLerpSpeed = 5f;
    public float rotationSlerpSpeed = 10f;

    // runtime
    private ROSConnection ros;
    private string topicName;
    private Vector3 targetPosition;
    private Quaternion targetRotation;
    private bool haveTarget = false;
    private readonly object targetLock = new object();
    private bool subscribed = false;

    void Start()
    {
        // initialize targets to current transform
        targetPosition = transform.position;
        targetRotation = transform.rotation;

        // compute topic name up front
        topicName = string.IsNullOrEmpty(topicOverride) ? $"{gameObject.name}_sim/position" : topicOverride;

        // start a coroutine to ensure ROSConnection is available and subscribe safely
        StartCoroutine(EnsureRosAndSubscribe());
    }

    IEnumerator EnsureRosAndSubscribe()
    {
        // Wait until ROSConnection instance is available. This avoids null references if ROS initializes late.
        while (ros == null)
        {
            ros = ROSConnection.GetOrCreateInstance();
            if (ros != null) break;
            yield return null;
        }

        // Attempt subscribe; guard with try/catch to avoid exceptions bubbling up
        if (!subscribed)
        {
            try
            {
                ros.Subscribe<PoseStamped>(topicName, ReceivePose);
                subscribed = true;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[{name}] Failed to subscribe to '{topicName}': {e.Message}");
            }
        }
    }

    void OnDestroy()
    {
        // best-effort unsubscribe (silently ignore failures)
        // if (ros != null && subscribed)
        // {
        //     try
        //     {
        //         // ROSConnection Unsubscribe API varies by version; try both common forms
        //         try { ros.Unsubscribe(topicName); }
        //         catch { ros.Unsubscribe<PoseStamped>(topicName); }
        //     }
        //     catch { /* ignore */ }
        // }
        Debug.Log("attempted to unsub, failed/skippped...");
    }

    void Update()
    {
        // fast path: do nothing if not simulating
        if (!active_sim) return;

        // Copy target state under lock quickly to minimize contention with ReceivePose
        Vector3 pos;
        Quaternion rot;
        bool have;
        lock (targetLock)
        {
            have = haveTarget;
            pos = targetPosition;
            rot = targetRotation;
        }

        if (!have) return;

        // compute clamped interpolation factors to avoid overshoot for large speeds/frames
        float tPos = Mathf.Clamp01(positionLerpSpeed * Time.deltaTime);
        float tRot = Mathf.Clamp01(rotationSlerpSpeed * Time.deltaTime);

        transform.position = Vector3.Lerp(transform.position, pos, tPos);
        transform.rotation = Quaternion.Slerp(transform.rotation, rot, tRot);
    }

    // Called by ROS on incoming PoseStamped for this MAV
    private void ReceivePose(PoseStamped msg)
    {
        if (msg == null) return;
        // Protect against exceptions from message conversion; don't allow exceptions to escape thread/callback
        try
        {
            Vector3 rosPos = msg.pose.position.From<FLU>();
            Quaternion rosRot = msg.pose.orientation.From<FLU>();

            lock (targetLock)
            {
                targetPosition = rosPos;
                targetRotation = rosRot;
                haveTarget = true;
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[{name}] Error processing incoming pose: {e.Message}");
        }
    }

    // Convenience inspector/context menu controls
    [ContextMenu("Enable Simulation")]
    public void EnableSim() => active_sim = true;

    [ContextMenu("Disable Simulation")]
    public void DisableSim() => active_sim = false;
}
