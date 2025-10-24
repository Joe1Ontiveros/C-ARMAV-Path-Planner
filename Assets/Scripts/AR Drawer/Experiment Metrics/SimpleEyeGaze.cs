using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

using Unity.Robotics.ROSTCPConnector;
using Unity.Robotics.ROSTCPConnector.ROSGeometry;

// ROS 1 message aliases (safe; no alias named "Time")
using Str = RosMessageTypes.Std.StringMsg;
using Header = RosMessageTypes.Std.HeaderMsg;

using Point = RosMessageTypes.Geometry.PointMsg;
using PointStamped = RosMessageTypes.Geometry.PointStampedMsg;

using PointCloud2 = RosMessageTypes.Sensor.PointCloud2Msg;
using PointField = RosMessageTypes.Sensor.PointFieldMsg;

using MixedReality.Toolkit.Input;

// last minute CLEANED UP - base code by you
public class SimpleEyeGaze : MonoBehaviour
{
    // ----- Original fields (kept) -----
    public GameObject hitPointDisplayPrefab;
    private GameObject hitPointDisplayer;
    public GameObject objectOfInterest;
    public GazeInteractor gazeInteractor;
    private ROSConnection ros;

    private float publishInterval = 0.5f;   // seconds
    private double lastPublishTime = 0.0;   // epoch seconds

    // ----- Minimal, non-breaking additions for ROS visualization/bagging -----
    [Header("ROS (Non-breaking additions)")]
    [SerializeField] private string frameId = "hololens_world";
    [SerializeField] private string topicPoint = "hololens/eyegaze/point";
    [SerializeField] private string topicCloud = "hololens/eyegaze/pointcloud";
    [SerializeField] private int maxCloudPoints = 2000;

    [SerializeField] private bool alwaysAccumulate = true;          // keep every frame hit
    [SerializeField] private bool publishEveryFrame = false;        // optional override
    [SerializeField] private float maxRayDistance = 5f;
    [SerializeField] private bool requireSpecificObject = true;     // if false, take any hit
    [SerializeField] private bool publishEmptyOnStart = true;

    // buffered trail for PointCloud2
    private readonly List<Vector3> _unityPoints = new List<Vector3>();

    // Ring buffer optimization
    private int _startIdx = 0;

    private void OnEnable()
    {
        ros = ROSConnection.GetOrCreateInstance();
        ros.RegisterPublisher<PointStamped>(topicPoint);
        ros.RegisterPublisher<PointCloud2>(topicCloud);
        ros.RegisterPublisher<Str>("hololens/eyegaze_data");
        if (publishEmptyOnStart)
            PublishPointCloudSnapshot(); // publish empty cloud to initialize
        if (hitPointDisplayPrefab != null && hitPointDisplayer == null)
            hitPointDisplayer = Instantiate(hitPointDisplayPrefab);
    }

    private void Start()
    {
        // (moved logic to OnEnable to allow re-enable cycles)
        if (hitPointDisplayPrefab != null && hitPointDisplayer == null)
            hitPointDisplayer = Instantiate(hitPointDisplayPrefab);
    }

    private void Update()
    {
        if (gazeInteractor == null || gazeInteractor.rayOriginTransform == null)
            return;

        var origin = gazeInteractor.rayOriginTransform.position;
        var dir    = gazeInteractor.rayOriginTransform.forward;
        Ray ray    = new Ray(origin, dir);

        if (Physics.Raycast(ray, out var hit, maxRayDistance))
        {
            if (!requireSpecificObject || (objectOfInterest != null && hit.collider.gameObject == objectOfInterest))
            {
                if (hitPointDisplayer != null)
                {
                    hitPointDisplayer.transform.position = hit.point;
                    if (!hitPointDisplayer.activeSelf) hitPointDisplayer.SetActive(true);
                }

                // Always keep (store) the point if requested
                if (alwaysAccumulate)
                    BufferPoint(hit.point);

                double nowSec = (DateTime.UtcNow - new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc)).TotalSeconds;
                bool timeReady = (nowSec - lastPublishTime) > publishInterval;

                if (publishEveryFrame || timeReady)
                {
                    PublishEyeGazeData(hit.point);   // also buffers (legacy path)
                    PublishPointCloudSnapshot();     // explicit full cloud publish
                    lastPublishTime = nowSec;
                }
            }
        }
    }

    // Store a gaze point into ring buffer
    private void BufferPoint(Vector3 p)
    {
        if (_unityPoints.Count < maxCloudPoints)
        {
            _unityPoints.Add(p);
        }
        else
        {
            // ring overwrite
            _unityPoints[_startIdx] = p;
            _startIdx = (_startIdx + 1) % maxCloudPoints;
        }
    }

    private void PublishPointCloudSnapshot()
    {
        var header = MakeHeader(frameId);
        var cloud = BuildPointCloud2(_unityPoints, header);
        ros.Publish(topicCloud, cloud);
    }

    // =================== EXISTING METHOD (remade) ===================
    // Keeps your CSV publish; adds ROS 1 PointStamped + PointCloud2 without changing outer flow
    private void PublishEyeGazeData(Vector3 hitPoint)
    {
        BufferPoint(hitPoint); // ensure kept even if interval-limited previously

        // 1) Original CSV string (unchanged behavior)
        var timestampIso = DateTime.UtcNow.ToString("o");
        var csv = new Str($"{timestampIso},{(objectOfInterest? objectOfInterest.name : "any")},{hitPoint.x:F4},{hitPoint.y:F4},{hitPoint.z:F4}");
        ros.Publish("hololens/eyegaze_data", csv);

        // 2) PointStamped (ROS 1) for RViz/rosbag
        var header = MakeHeader(frameId);
        var rosPoint = UnityToRosFLU(hitPoint);
        var ps = new PointStamped(header, rosPoint);
        ros.Publish(topicPoint, ps);
        // cloud publish handled separately for clarity
    }

    // =================== Helpers (ROS 1–safe time + conversions) ===================

    private static Header MakeHeader(string frameId)
    {
        var (sec, nsec) = UnixNow();
        var stamp = new RosMessageTypes.BuiltinInterfaces.TimeMsg(sec, nsec); // ROS1 std_msgs/Time(secs, nsecs)
        return new Header(0u, stamp, frameId);               // seq can be 0
    }

    private static (uint sec, uint nsec) UnixNow()
    {
        var now = DateTime.UtcNow;
        var epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var span = now - epoch;

        uint sec = (uint)Math.Floor(span.TotalSeconds);
        // 1 tick = 100 ns
        long ticksRemainder = span.Ticks % TimeSpan.TicksPerSecond;
        uint nsec = (uint)(ticksRemainder * 100);

        return (sec, nsec);
    }

    // Unity (x right, y up, z forward) -> ROS FLU (x forward, y left, z up)
    private static Point UnityToRosFLU(Vector3 u) => new Point(u.z, -u.x, u.y);

    private static PointCloud2 BuildPointCloud2(List<Vector3> unityPts, Header header)
    {
        int count = unityPts.Count;
        const int pointStep = 12; // 3 * float32
        int rowStep = pointStep * count;
        byte[] data = new byte[rowStep];

        int offset = 0;
        for (int i = 0; i < count; i++)
        {
            var p = unityPts[i];
            float x = p.z;
            float y = -p.x;
            float z = p.y;

            Buffer.BlockCopy(BitConverter.GetBytes(x), 0, data, offset, 4); offset += 4;
            Buffer.BlockCopy(BitConverter.GetBytes(y), 0, data, offset, 4); offset += 4;
            Buffer.BlockCopy(BitConverter.GetBytes(z), 0, data, offset, 4); offset += 4;
        }

        var fields = new PointField[]
        {
            new PointField("x", 0, PointField.FLOAT32, 1),
            new PointField("y", 4, PointField.FLOAT32, 1),
            new PointField("z", 8, PointField.FLOAT32, 1)
        };

        return new PointCloud2(
            header: header,
            height: 1u,
            width: (uint)count,
            fields: fields,
            is_bigendian: false,
            point_step: (uint)pointStep,
            row_step: (uint)rowStep,
            data: data,
            is_dense: true
        );
    }
}
