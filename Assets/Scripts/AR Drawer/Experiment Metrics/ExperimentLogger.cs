using System;
using System.IO;
using System.Text;
using System.Collections;
using UnityEngine;
using MixedReality.Toolkit.Examples; // For SpeechKeywordRecognitionHandler
using MixedReality.Toolkit.Input; // For MRTK3 GazeInteractor

/// <summary>
/// Production-grade experiment data logger for HoloLens 2 builds.
/// Logs gaze position, voice commands, button clicks, and POV screenshots to CSV.
/// All data is buffered in memory and flushed periodically + on shutdown to avoid I/O stutter.
/// Files are written to Application.persistentDataPath (accessible via Device Portal).
/// </summary>
public class ExperimentLogger : MonoBehaviour
{
    public static ExperimentLogger Instance { get; private set; }

    [Header("Logging Settings")]
    [Tooltip("Interval in seconds to record cursor/eye-gaze position.")]
    public float gazeLogInterval = 0.5f;
    [Tooltip("Interval in seconds to capture user POV screenshots.")]
    public float screenshotInterval = 20.0f;
    [Tooltip("Interval in seconds to flush buffered CSV data to disk. Lower = safer but more I/O.")]
    public float flushInterval = 5.0f;

    [Header("References")]
    [Tooltip("Transform used for Gaze data. If null, Camera.main is used.")]
    public Transform gazeTransform;

    // MRTK3 Gaze support
    private GazeInteractor mrtkGazeInteractor;

    // ---- Internal State ----
    private string csvFilePath;
    private string screenshotDir;
    private int voiceCommandCount = 0;
    private int buttonClickCount = 0;
    private float lastClickTime = 0f;
    private float sessionStartTime = 0f;
    private bool isInitialized = false;

    // Write buffer — avoids opening the file on every single event
    private readonly StringBuilder writeBuffer = new StringBuilder(4096);
    private readonly object bufferLock = new object();

    // ===================== Lifecycle =====================

    private void Awake()
    {
        // Singleton
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("[ExperimentLogger] Duplicate instance detected — destroying this one.");
            Destroy(gameObject);
            return;
        }
        Instance = this;

        try
        {
            InitializeFileSystem();
            isInitialized = true;
        }
        catch (Exception e)
        {
            Debug.LogError($"[ExperimentLogger] CRITICAL — Failed to initialize file system: {e.Message}\n{e.StackTrace}");
            isInitialized = false;
        }
    }

    private void Start()
    {
        if (!isInitialized)
        {
            Debug.LogError("[ExperimentLogger] Skipping Start() — initialization failed in Awake().");
            return;
        }

        // Resolve MRTK3 Gaze Interactor
        try
        {
#if UNITY_2023_1_OR_NEWER
            mrtkGazeInteractor = FindAnyObjectByType<GazeInteractor>();
#else
            mrtkGazeInteractor = FindObjectOfType<GazeInteractor>();
#endif
            if (mrtkGazeInteractor != null)
                Debug.Log("[ExperimentLogger] Found MRTK3 GazeInteractor. Will log true eye gaze.");
        }
        catch (Exception) { /* Ignored if MRTK3 Input is missing */ }

        // Resolve gaze transform fallback
        if (gazeTransform == null && mrtkGazeInteractor == null)
        {
            if (Camera.main != null)
            {
                gazeTransform = Camera.main.transform;
                Debug.Log("[ExperimentLogger] Gaze transform auto-assigned to Camera.main.");
            }
            else
            {
                Debug.LogWarning("[ExperimentLogger] Camera.main is null — gaze logging will use Vector3.zero until a camera is available.");
            }
        }

        sessionStartTime = Time.time;
        lastClickTime = Time.time;

        // Hook into MRTK speech events
        HookSpeechEvents();

        // Start coroutines
        StartCoroutine(LogGazeRoutine());
        StartCoroutine(ScreenshotRoutine());
        StartCoroutine(FlushBufferRoutine());

        LogEvent("SessionStart", GetGazePosition(), GetGazeRotation(), 0f);
        Debug.Log($"[ExperimentLogger] Session started. CSV: {csvFilePath}");
    }

    private void OnApplicationPause(bool pauseStatus)
    {
        if (!isInitialized) return;

        if (pauseStatus)
        {
            // App is being backgrounded/suspended — flush immediately
            LogEvent("AppPaused", GetGazePosition(), GetGazeRotation(), 0f);
            FlushBufferToDisk();
            Debug.Log("[ExperimentLogger] Flushed on application pause.");
        }
        else
        {
            LogEvent("AppResumed", GetGazePosition(), GetGazeRotation(), 0f);
        }
    }

    private void OnApplicationQuit()
    {
        FinalizeSession("AppQuit");
    }

    private void OnDestroy()
    {
        FinalizeSession("Destroyed");
    }

    // ===================== Initialization =====================

    private void InitializeFileSystem()
    {
        string basePath = Application.persistentDataPath;

        // Ensure base directory exists (should always exist, but be defensive)
        if (!Directory.Exists(basePath))
        {
            Directory.CreateDirectory(basePath);
            Debug.Log($"[ExperimentLogger] Created base directory: {basePath}");
        }

        // Create a subdirectory for screenshots
        screenshotDir = Path.Combine(basePath, "ExperimentScreenshots");
        if (!Directory.Exists(screenshotDir))
        {
            Directory.CreateDirectory(screenshotDir);
            Debug.Log($"[ExperimentLogger] Created screenshot directory: {screenshotDir}");
        }

        // Create CSV file with timestamp
        string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        csvFilePath = Path.Combine(basePath, $"ExperimentData_{timestamp}.csv");

        // Write header immediately (not buffered) to ensure file is created
        string header = "Timestamp,EventType,PosX,PosY,PosZ,RotX,RotY,RotZ,VoiceCmdCount,BtnClickCount,TimeSinceLastClick_Seconds\n";
        File.WriteAllText(csvFilePath, header, Encoding.UTF8);

        Debug.Log($"[ExperimentLogger] CSV initialized at: {csvFilePath}");
    }

    // ===================== Speech Event Hooking =====================

    private void HookSpeechEvents()
    {
        SpeechKeywordRecognitionHandler speechHandler = null;

        try
        {
#if UNITY_2023_1_OR_NEWER
            speechHandler = FindAnyObjectByType<SpeechKeywordRecognitionHandler>();
#else
            speechHandler = FindObjectOfType<SpeechKeywordRecognitionHandler>();
#endif
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[ExperimentLogger] Error searching for SpeechKeywordRecognitionHandler: {e.Message}");
        }

        if (speechHandler != null)
        {
            // Ensure the globalEvent is not null before subscribing
            if (speechHandler.globalEvent != null)
            {
                speechHandler.globalEvent.AddListener(OnVoiceCommandRecognized);
                Debug.Log("[ExperimentLogger] Successfully hooked into SpeechKeywordRecognitionHandler.globalEvent.");
            }
            else
            {
                Debug.LogWarning("[ExperimentLogger] SpeechKeywordRecognitionHandler found but globalEvent is null. " +
                                 "Ensure the globalEvent UnityEvent is assigned in the Inspector.");
            }
        }
        else
        {
            Debug.LogWarning("[ExperimentLogger] No SpeechKeywordRecognitionHandler found in scene. " +
                             "Voice command metrics will require manual hooking via OnVoiceCommandRecognized().");
        }
    }

    // ===================== Core Logging =====================

    /// <summary>
    /// Writes an event row to the internal buffer. Thread-safe.
    /// Data is flushed to disk periodically and on shutdown.
    /// </summary>
    public void LogEvent(string eventType, Vector3 pos, Vector3 rot, float timeSinceClick)
    {
        if (!isInitialized) return;

        string timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff");

        // Sanitize eventType to prevent CSV injection or corruption
        if (eventType != null)
        {
            eventType = eventType.Replace(",", "_").Replace("\n", " ").Replace("\r", " ");
        }
        else
        {
            eventType = "Unknown";
        }

        string line = $"{timestamp},{eventType},{pos.x:F4},{pos.y:F4},{pos.z:F4},{rot.x:F4},{rot.y:F4},{rot.z:F4},{voiceCommandCount},{buttonClickCount},{timeSinceClick:F3}\n";

        lock (bufferLock)
        {
            writeBuffer.Append(line);
        }
    }

    // ===================== Coroutines =====================

    private IEnumerator LogGazeRoutine()
    {
        // Small initial delay to let the scene fully initialize
        yield return new WaitForSeconds(0.1f);

        while (true)
        {
            yield return new WaitForSeconds(gazeLogInterval);

            // Re-check gaze transform in case Camera.main was late-initialized
            if (gazeTransform == null && Camera.main != null)
            {
                gazeTransform = Camera.main.transform;
            }

            LogEvent("EyeGaze_Interval", GetGazePosition(), GetGazeRotation(), 0f);
        }
    }

    private IEnumerator ScreenshotRoutine()
    {
        // Wait a bit before the first screenshot to let the scene load
        yield return new WaitForSeconds(Mathf.Max(screenshotInterval, 5f));

        while (true)
        {
            TakeScreenshot();
            yield return new WaitForSeconds(screenshotInterval);
        }
    }

    private IEnumerator FlushBufferRoutine()
    {
        while (true)
        {
            yield return new WaitForSeconds(flushInterval);
            FlushBufferToDisk();
        }
    }

    // ===================== Screenshot =====================

    private void TakeScreenshot()
    {
        try
        {
            string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
            // ScreenCapture.CaptureScreenshot takes a FILENAME, not a full path.
            // On UWP/HoloLens it saves relative to Application.persistentDataPath.
            // We use a subdirectory-relative path to keep screenshots organized.
            string relativePath = Path.Combine("ExperimentScreenshots", $"POV_{timestamp}.png");

            ScreenCapture.CaptureScreenshot(relativePath);

            LogEvent("ScreenshotTaken", GetGazePosition(), GetGazeRotation(), 0f);
            Debug.Log($"[ExperimentLogger] Screenshot queued: {relativePath}");
        }
        catch (Exception e)
        {
            Debug.LogError($"[ExperimentLogger] Screenshot failed: {e.Message}");
            LogEvent("ScreenshotFailed", Vector3.zero, Vector3.zero, 0f);
        }
    }

    // ===================== Public Event Callbacks =====================

    /// <summary>
    /// Call this when a voice command is successfully recognized.
    /// Auto-hooked to SpeechKeywordRecognitionHandler.globalEvent if available.
    /// Can also be manually wired via UnityEvents in the Inspector.
    /// </summary>
    public void OnVoiceCommandRecognized()
    {
        voiceCommandCount++;
        LogEvent("VoiceCommand_Used", GetGazePosition(), GetGazeRotation(), 0f);
        Debug.Log($"[ExperimentLogger] Voice command #{voiceCommandCount} recognized.");
    }

    /// <summary>
    /// Call this from any UI Button's OnClick event.
    /// </summary>
    public void OnButtonClicked(string buttonName)
    {
        buttonClickCount++;
        float timeSince = Time.time - lastClickTime;
        lastClickTime = Time.time;

        if (string.IsNullOrEmpty(buttonName))
            buttonName = "Unnamed";

        LogEvent($"ButtonClicked_{buttonName}", GetGazePosition(), GetGazeRotation(), timeSince);
        Debug.Log($"[ExperimentLogger] Button '{buttonName}' clicked (#{buttonClickCount}). Time since last: {timeSince:F2}s");
    }

    // ===================== Helpers =====================

    private Vector3 GetGazePosition()
    {
        if (gazeTransform != null) return gazeTransform.position;
        if (mrtkGazeInteractor != null && mrtkGazeInteractor.rayOriginTransform != null) 
            return mrtkGazeInteractor.rayOriginTransform.position;
        if (Camera.main != null) return Camera.main.transform.position;
        return Vector3.zero;
    }

    private Vector3 GetGazeRotation()
    {
        if (gazeTransform != null) return gazeTransform.eulerAngles;
        if (mrtkGazeInteractor != null && mrtkGazeInteractor.rayOriginTransform != null) 
            return mrtkGazeInteractor.rayOriginTransform.eulerAngles;
        if (Camera.main != null) return Camera.main.transform.eulerAngles;
        return Vector3.zero;
    }

    // ===================== Disk I/O =====================

    /// <summary>
    /// Flushes the in-memory write buffer to the CSV file on disk.
    /// Called periodically by FlushBufferRoutine and on shutdown.
    /// </summary>
    private void FlushBufferToDisk()
    {
        string dataToWrite;

        lock (bufferLock)
        {
            if (writeBuffer.Length == 0) return;
            dataToWrite = writeBuffer.ToString();
            writeBuffer.Clear();
        }

        try
        {
            File.AppendAllText(csvFilePath, dataToWrite, Encoding.UTF8);
        }
        catch (Exception e)
        {
            Debug.LogError($"[ExperimentLogger] FLUSH FAILED — {dataToWrite.Length} chars may be lost. Error: {e.Message}");

            // Attempt to re-buffer the data so it can be retried next flush
            lock (bufferLock)
            {
                writeBuffer.Insert(0, dataToWrite);
            }
        }
    }

    // ===================== Session End =====================

    private bool sessionFinalized = false;

    private void FinalizeSession(string reason)
    {
        if (!isInitialized || sessionFinalized) return;
        sessionFinalized = true;

        float sessionDuration = Time.time - sessionStartTime;

        LogEvent($"SessionEnd_{reason}", GetGazePosition(), GetGazeRotation(), 0f);
        LogEvent($"SessionSummary_Duration_{sessionDuration:F1}s_Voice_{voiceCommandCount}_Buttons_{buttonClickCount}",
                 Vector3.zero, Vector3.zero, 0f);

        // Final flush — this is the most important one
        FlushBufferToDisk();

        Debug.Log($"[ExperimentLogger] === SESSION FINALIZED ===");
        Debug.Log($"  Reason:          {reason}");
        Debug.Log($"  Duration:        {sessionDuration:F1}s");
        Debug.Log($"  Voice Commands:  {voiceCommandCount}");
        Debug.Log($"  Button Clicks:   {buttonClickCount}");
        Debug.Log($"  CSV Path:        {csvFilePath}");
    }
}
