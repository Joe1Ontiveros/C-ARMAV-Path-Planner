using UnityEngine;
using TMPro;
using System.Linq;
using  Unity.Robotics.ROSTCPConnector;
using Str = RosMessageTypes.Std.StringMsg;

public class logout : MonoBehaviour
{
    public TextMeshProUGUI tmpTextElement; //set in inspector  
    protected ROSConnection ros;
    void Start()
    {
        ros = ROSConnection.GetOrCreateInstance(); // Get ROS connection static instance
        ros.RegisterPublisher<Str>("/hololens/log");
        if (tmpTextElement != null)
        {
            // Log the text content of the TMP element
            Debug.Log("TMP Text Content: " + tmpTextElement.text);
        }
        else
        {

            Debug.LogError("TMP Text Element is not assigned!");
        }
        // Retrieve all logs from the Unity console and display them here
        Application.logMessageReceived += HandleLog;
    }
    void OnDestroy()
    {
        Application.logMessageReceived -= HandleLog;
    }
    public void HandleLog(string logString, string stackTrace, LogType type)
    {
        if (tmpTextElement != null)
        {
            // Maintain a list of log entries with a maximum of 8 items
            var logEntries = tmpTextElement.text.Split('\n').Where(line => !string.IsNullOrWhiteSpace(line)).ToList();

            // Compose full log message with type and stack trace
            string fullLog = $"[{type}] {logString}";
            if (!string.IsNullOrEmpty(stackTrace))
            {
                fullLog += $"\n<color=grey>StackTrace:</color> {stackTrace}";
            }

            // Apply color based on log type
            string coloredLogString = fullLog;
            switch (type)
            {
                case LogType.Warning:
                    coloredLogString = $"<color=yellow>{fullLog}</color>";
                    break;
                case LogType.Error:
                case LogType.Exception:
                    coloredLogString = $"<color=red>{fullLog}</color>";
                    break;
                default:
                    break;
            }
            logEntries.Add(coloredLogString);
            // Always keep only the last 8 log entries
            if (logEntries.Count > 8)
            {
                logEntries = logEntries.Skip(logEntries.Count - 8).ToList();
            }
            tmpTextElement.text = string.Join("\n> ", logEntries) + "\n";
            // Publish the full log to ROS
            ros = ROSConnection.GetOrCreateInstance();
            ros.Publish("/hololens/log", new Str { data = fullLog });
        }
    }

}