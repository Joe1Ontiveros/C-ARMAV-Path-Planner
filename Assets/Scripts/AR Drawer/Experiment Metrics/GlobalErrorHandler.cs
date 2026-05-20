using UnityEngine;
using Unity.Robotics.ROSTCPConnector;
using Str = RosMessageTypes.Std.StringMsg;

public class GlobalErrorHandler : MonoBehaviour
{
    private ROSConnection ros;
    private bool isRosReady = false;
    private const string DEBUG_TOPIC = "/DEBUG_AR";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    public static void Initialize()
    {
        GameObject go = new GameObject("GlobalErrorHandler_AR");
        DontDestroyOnLoad(go);
        go.AddComponent<GlobalErrorHandler>();
    }

    private void Awake()
    {
        Application.logMessageReceived += HandleLog;
    }

    private void Start()
    {
        ros = ROSConnection.GetOrCreateInstance();
        if (ros != null)
        {
            ros.RegisterPublisher<Str>(DEBUG_TOPIC);
            isRosReady = true;
            Debug.Log("[GlobalErrorHandler] Initialized and publishing to " + DEBUG_TOPIC);
        }
    }

    private void OnDestroy()
    {
        Application.logMessageReceived -= HandleLog;
    }

    private void HandleLog(string logString, string stackTrace, LogType type)
    {
        if (type == LogType.Error || type == LogType.Exception)
        {
            if (isRosReady && ros != null)
            {
                string message = $"[{type}] {logString}\nStackTrace: {stackTrace}";
                try
                {
                    ros.Publish(DEBUG_TOPIC, new Str(message));
                }
                catch
                {
                    // Prevent circular errors if publish fails
                }
            }
        }
    }
}
