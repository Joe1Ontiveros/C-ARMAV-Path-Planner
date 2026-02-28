using UnityEngine;
using System.Linq;
using System;
// this is the fetch for the HoloLens global position/origin
// ROS # & ROS TCP Unity API:
using Unity.Robotics.ROSTCPConnector.ROSGeometry;
using RosMessageTypes.Geometry;
using Unity.Robotics.ROSTCPConnector;

// we need marker for this call:
using Marker = RosMessageTypes.Visualization.MarkerMsg;

// C# System:
using System.Collections.Generic;
using System.Collections.Concurrent; // Added reference to Concurrent namespace

using Point = RosMessageTypes.Geometry.PointMsg;
using PoseStamped = RosMessageTypes.Geometry.PoseStampedMsg;
using Pose = RosMessageTypes.Geometry.PoseMsg;
using BoolStringPrimative = RosMessageTypes.Std.StringMsg;
using RosQuart = RosMessageTypes.Geometry.QuaternionMsg;
using Header = RosMessageTypes.Std.HeaderMsg;
using PointCloud = RosMessageTypes.Sensor.PointCloudMsg;
using TimeR = RosMessageTypes.BuiltinInterfaces.TimeMsg;
using System.Collections;
using System.Threading.Tasks;
using Microsoft.MixedReality.SceneUnderstanding;
using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Management;

#if ENABLE_WINMD_SUPPORT
using Windows.Perception.Spatial;
using Windows.Perception.Spatial.Preview;
using Microsoft.MixedReality.OpenXR;
#endif
public class ARDmapper : MonoBehaviour
{
    // Start is called before the first frame update
    private Transform cachedParentTransform = null;
    public bool PT_Setup = false;
    [SerializeField] 
    public GameObject HL2; // input camera scene object to avoid searching for it
    protected ROSConnection ros;
    public GameObject FenceObj;
    private Header header;
    private bool enable = false;
    private Marker HLposmark;
    private TimeR timeros; 
    protected Pose posr;
    protected Marker mark = new Marker();
    public GameObject pathobj;
    XRInputSubsystem xrInputSubsystem;
    void StartMarkers(){    

        ros = ROSConnection.GetOrCreateInstance();
        ros.RegisterPublisher<Marker>("/HL_Position"); // use pose since marker results in buffer errors
        timeros = new TimeR((uint)(1+1),(uint)1);

        mark.header.frame_id = "world";
        mark.header.stamp = timeros;
        mark.type=Marker.ARROW;
        mark.pose = new Pose();
        // mark.pose.orientation = new RosQuart();
        mark.scale.x = 0.3f;
        mark.scale.y = 0.1f;
        mark.scale.z = 0.1f;
        mark.color.a = 1;
        mark.color.r = 1;
        mark.color.g = 0;
        mark.color.b = 0;
        mark.id = 0;
    }
    public async Task<bool> SetupSpatialMeshForCollisionChecks()
    {
        Debug.Log("Setting up spatial mesh for collision checks...");
        // Initialize Scene Understanding
        bool initialized = await InitializeSceneUnderstanding();
        if (!initialized)
        {
            Debug.LogError("Failed to initialize Scene Understanding.");
            return false;
        }
        // Update the scene to get the latest spatial mesh
        await UpdateScene();
        // Process the scene meshes to prepare for collision checks
        // ProcessSceneMeshes();
        Debug.Log("Spatial mesh setup complete. Ready for collision checks.");
        return true;
    }
    // optional marker publisher, replaced by Opit-track tracking of the hololens 
    public async void FetchSpatial()
    {
        if (!PT_Setup)
        {
            bool setupComplete = await SetupSpatialMeshForCollisionChecks();
            if (setupComplete)
            {
                Debug.Log("Spatial mesh is ready for collision checks.");
                PT_Setup = true;
            }
            else
            {
                Debug.LogError("Failed to set up spatial mesh.");
            }
        }
        else
        {
            Debug.Log("already setup collision pointcloud, skipping for performance...");
        }

    }
// SPATIAL UNDERSTANDING, COLLISION AVOIDANCE MESH CHECK
// the following code was developed in part by AI to quickly bring it up to a standard similiar to 
// drone brush's methodology, we debug the collision area by generating a visualizde pointcloud centered to the QR-code Scene origin
// uses some threading optimization to prevent lagging the hololens, may crash anyways after several calls
[Header("Scene Understanding Settings")]
    [SerializeField] private float sceneRadius = 10.0f;
    // upped the collision threshold so its clearer seen in the experiment and fixes missed spots
    [SerializeField] private float collisionThreshold = 0.35f; // Distance threshold for near collisions
    [SerializeField] private SceneMeshLevelOfDetail meshLOD = SceneMeshLevelOfDetail.Coarse;
    [SerializeField] private bool enableQuads = false; // Disable quads for performance
    [SerializeField] private bool enableObstaclesOnly = true; // Focus on obstacles only
    [SerializeField] private Color pointColor = new Color(1, 0, 0, 0.7f); // Default point color
    [Header("Point Cloud Settings")]
    [SerializeField] private float pointSpacing = 0.25f; // Spacing between points (larger = fewer points)
    [SerializeField] private float pointSize = 0.01f; // Size of each point
    [SerializeField] private int maxPointsPerFrame = 30; // limit of  points per frame for performance
    [SerializeField] private bool useInstancing = false; // Use instanced rendering for better performance
    // Scene objects
    private Scene currentScene;
    private Transform sceneRoot;
    private bool isInitialized = false;
    // Point cloud data
    private GameObject pointTemplate;
    private List<GameObject> pointObjects = new List<GameObject>();
    private Dictionary<SceneObjectKind, Color> objectColors = new Dictionary<SceneObjectKind, Color>();
    private Material pointMaterial;
    // Spatial partitioning for collision detection
    private Dictionary<Vector3Int, List<Vector3>> spatialGrid = new Dictionary<Vector3Int, List<Vector3>>();
    private float gridCellSize = 0.5f; // Size of each spatial grid cell
    // Async processing for better performance
    private ConcurrentQueue<Vector3> pointsToProcess = new ConcurrentQueue<Vector3>();
    private bool isProcessingPoints = false;
    private List<Vector3> accumulatedPoints = new List<Vector3>();
    // Add this field to cache if point cloud objects have been created
    private bool pointCloudVisualized = false;
    private List<Vector3> cachedPointCloud = new List<Vector3>(); // Add this field for cached points
    public void Init_1()
    { // manual call due to crashes 
        if (isInitialized)
        {
            //FetchSpatial(); // no double calls for performance
            return;
        }
        ;
        isInitialized = true;
        SetupXRTracking();
        sceneRoot = new GameObject("SceneUnderstandingRoot").transform;
        sceneRoot.parent = transform;
        // SetupObjectColors();
        SetupPointVisuals();
        FetchSpatial();
    }

    private void SetupXRTracking()
    {
        List<XRInputSubsystem> inputSubsystems = new List<XRInputSubsystem>();
        SubsystemManager.GetInstances(inputSubsystems);
        xrInputSubsystem = inputSubsystems.FirstOrDefault();

        if (xrInputSubsystem != null)
        {
            bool success = xrInputSubsystem.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor);
            if (!success)
            {
                Debug.LogWarning("Failed to set tracking origin mode to Floor. Trying Unbounded...");
                success = xrInputSubsystem.TrySetTrackingOriginMode(TrackingOriginModeFlags.Unbounded);
            }
            Debug.Log($"Tracking origin mode set to {(success ? "requested mode" : "FAILED")}.");
        }
        else
        {
            Debug.LogWarning("No XRInputSubsystem found to set tracking origin mode.");
        }
    }


    private void SetupPointVisuals()
    {
        // Create point visualization template (sphere) for all instanced objects 
        if (pointTemplate != null)
        {
            Destroy(pointTemplate);
        }
        pointTemplate = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        pointTemplate.name = "PointTemplate";
        pointTemplate.transform.localScale = Vector3.one * pointSize;
        // Create optimized material
        pointMaterial = new Material(Shader.Find("Standard"));
        pointMaterial.color = new Color(pointColor.r, pointColor.g, pointColor.b, 0.6f); // 60% opacity
        pointMaterial.SetFloat("_Glossiness", 0f);
        pointMaterial.SetFloat("_Metallic", 0f);
        pointMaterial.enableInstancing = true;
        var renderer = pointTemplate.GetComponent<MeshRenderer>();
        if (renderer != null)
            renderer.material = pointMaterial;
        var collider = pointTemplate.GetComponent<SphereCollider>();
        if (collider != null)
            collider.enabled = true; // Enable collider for each point
        pointTemplate.SetActive(false);
    }

    public async Task<bool> InitializeSceneUnderstanding()
    {
        if (!SceneObserver.IsSupported())
        {
            Debug.LogError("Scene Understanding is not supported on this device");
            return false;
        }

        try
        {
            await SceneObserver.RequestAccessAsync();
            Debug.Log("Scene Understanding initialized successfully");
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogError($"Failed to initialize Scene Understanding: {ex.Message}");
            return false;
        }
    }

    public async Task UpdateScene()
    {
        if (!isInitialized) Init_1();   
        try
        {
            // Clear previous point cloud
            ClearPointCloud();
            SceneQuerySettings querySettings = new SceneQuerySettings
            {
                EnableSceneObjectQuads = enableQuads,
                EnableSceneObjectMeshes = true,
                EnableWorldMesh = true,
                EnableOnlyObservedSceneObjects = true,
                RequestedMeshLevelOfDetail = meshLOD
            };

            // Compute the scene
            if (currentScene != null)
            {
                currentScene = await SceneObserver.ComputeAsync(querySettings, sceneRadius, currentScene);
            }
            else
            {
                currentScene = await SceneObserver.ComputeAsync(querySettings, sceneRadius);
            }

            // Process scene data into point cloud
            await ProcessSceneToPointCloud();
        }
        // source of overflow reference error at times
        catch (Exception ex)
        {
            Debug.LogError($"Failed to update scene: {ex.Message}");
        }
    }

    private void ClearPointCloud()
    {
        // Remove GameObject destruction for points
        pointObjects.Clear(); // This list is now unused for points
        cachedPointCloud.Clear();
        spatialGrid.Clear();
        while (pointsToProcess.TryDequeue(out _)) { }
        Debug.Log("Point cloud cleared successfully.");
    }
    private async Task ProcessSceneToPointCloud()
    {
        if (currentScene == null) return;
        // get the  transform from Scene Understanding coordinate system to Unity world space
        Matrix4x4? sceneToUnityTransform = GetSceneToUnityTransformMatrix();
        if (!sceneToUnityTransform.HasValue)
        {
            Debug.LogError("Could not get transform from scene to Unity coordinate system");
            return;
        }
        // get parent transform for better alignment
        Transform parentTF = FindCorrectParentTransform();
        if (parentTF == null)
        {
            Debug.LogWarning("Parent transform not found, using scene root instead");
            parentTF = sceneRoot;
        }
        // reset spatial grid 
        spatialGrid.Clear();
        // process all scene objects in the current scene ioncludiong the 3d mehs 
        foreach (var sceneObject in currentScene.SceneObjects)
        {
            // we skip non-obstacle objects if we're only interested in obstacles
            if (enableObstaclesOnly && 
                sceneObject.Kind != SceneObjectKind.Wall && 
                sceneObject.Kind != SceneObjectKind.Platform &&
                sceneObject.Kind != SceneObjectKind.World)
            {
                continue;
            }
            if (sceneObject.Meshes.Count == 0) continue;
            System.Numerics.Matrix4x4 objectToSceneOriginNumerics = sceneObject.GetLocationAsMatrix();
            Matrix4x4 objectToSceneOrigin = ConvertNumericsToUnityMatrix(objectToSceneOriginNumerics);
            Matrix4x4 objectToUnityTransform = objectToSceneOrigin * sceneToUnityTransform.Value;
            // Get the color for this object type
            Color objectColor = objectColors.ContainsKey(sceneObject.Kind) 
                ? objectColors[sceneObject.Kind] 
                : pointColor;
            // Process each mesh to extract points
            foreach (var mesh in sceneObject.ColliderMeshes)
            {
                await ExtractPointsFromMesh(mesh, ConvertRightHandedToLeftHanded(objectToUnityTransform), parentTF, objectColor, sceneObject.Kind);
            }
        }
        // Only process queue and create objects if not already visualized
        if (!pointCloudVisualized && !isProcessingPoints)
        {
            isProcessingPoints = true;
            _ = ProcessPointQueueAsync(parentTF);
        }
        else
        {
            Debug.Log("Point cloud visualization already exists, skipping object creation.");
        }

        Debug.Log($"Generated point cloud with {spatialGrid.Values.Sum(list => list.Count)} points in spatial grid");
    }
    private Matrix4x4 ConvertNumericsToUnityMatrix(System.Numerics.Matrix4x4 matrix)
    {
        // system.numerics to unity parsable matrix ttransform
        return new Matrix4x4(
            new Vector4(matrix.M11, matrix.M12, matrix.M13, matrix.M14),
            new Vector4(matrix.M21, matrix.M22, matrix.M23, matrix.M24),
            new Vector4(matrix.M31, matrix.M32, matrix.M33, matrix.M34),
            new Vector4(matrix.M41, matrix.M42, matrix.M43, matrix.M44)
        );
    }
    private async Task ExtractPointsFromMesh(SceneMesh sceneMesh, Matrix4x4 transform, Transform parent, Color color, SceneObjectKind kind)
    {
        // Get mesh data
        System.Numerics.Vector3[] tempVertices = new System.Numerics.Vector3[sceneMesh.VertexCount];
        sceneMesh.GetVertexPositions(tempVertices);

        Vector3[] vertices = new Vector3[tempVertices.Length];
        for (int i = 0; i < tempVertices.Length; i++)
        {
            // Convert to Unity coordinates and transform to world space
            vertices[i] = transform.MultiplyPoint3x4(new Vector3(
                tempVertices[i].X,
                tempVertices[i].Y,
                -tempVertices[i].Z
            ));
        }
        // Only cache points spaced by pointSpacing
        for (int i = 0; i < vertices.Length; i += Mathf.Max(1, Mathf.RoundToInt(1f / pointSpacing)))
        {
            Vector3 worldPoint = vertices[i];
            AddPointToPointCloud(worldPoint);
            cachedPointCloud.Add(worldPoint);
            Vector3Int spatialKey = GetSpatialGridKey(worldPoint);
            if (!spatialGrid.ContainsKey(spatialKey))
            {
                spatialGrid[spatialKey] = new List<Vector3>();
            }
            spatialGrid[spatialKey].Add(worldPoint);
            pointsToProcess.Enqueue(worldPoint);

            if (i % 500 == 0) await Task.Yield();
        }
        PublishPointCloudROS();
    }
    
     private async Task ProcessPointQueueAsync(Transform parent)
    {
        // No GameObject creation, just mark as processed
        isProcessingPoints = false;
        pointCloudVisualized = true;
        Debug.Log($"Finished processing point cloud with {cachedPointCloud.Count} cached points");
    }

    private Vector3Int GetSpatialGridKey(Vector3 position)
    {
        return new Vector3Int(
            Mathf.FloorToInt(position.x / gridCellSize),
            Mathf.FloorToInt(position.y / gridCellSize),
            Mathf.FloorToInt(position.z / gridCellSize)
        );
    }
    private Matrix4x4 ConvertRightHandedToLeftHanded(Matrix4x4 matrix)
    {
        matrix.m02 = -matrix.m02;
        matrix.m12 = -matrix.m12;
        matrix.m32 = -matrix.m32;

        matrix.m20 = -matrix.m20;
        matrix.m21 = -matrix.m21;
        matrix.m23 = -matrix.m23;

        return matrix;
    }
    public bool CheckCollision(Vector3 point)
    {
        // Get the grid cell for fast lookup
        Vector3Int key = GetSpatialGridKey(point);
        Debug.Log($"Getting collisions for {point}");
        // Check the target cell and surrounding cells
        for (int x = -1; x <= 1; x++)
        {
            for (int y = -1; y <= 1; y++)
            {
                for (int z = -1; z <= 1; z++)
                {
                    Vector3Int checkKey = new Vector3Int(key.x + x, key.y + y, key.z + z);
                    if (spatialGrid.TryGetValue(checkKey, out List<Vector3> cellPoints))
                    {
                        // Check distance to each point in the cell
                        foreach (var cellPoint in cellPoints)
                        {
                            if (Vector3.Distance(point, cellPoint) < collisionThreshold)
                            {
                                return true;
                            }
                        }
                    }
                }
            }
        }
        return false;
    }
    // Optimize GetCollisionInfo (remove inefficient triple loop if possible)
    public CollisionInfo GetCollisionInfo(Vector3 point)
    {
        CollisionInfo info = new CollisionInfo
        {
            IsColliding = false,
            Distance = float.MaxValue
        };

        Vector3Int key = GetSpatialGridKey(point);
        if (spatialGrid.TryGetValue(key, out List<Vector3> cellPoints))
        {
            foreach (var cellPoint in cellPoints)
            {
                float distance = Vector3.Distance(point, cellPoint);
                if (distance < info.Distance)
                {
                    info.Distance = distance;
                    info.ClosestPoint = cellPoint;
                    info.IsColliding = distance < collisionThreshold;
                }
            }
        }
        return info;
    }
    private Transform FindCorrectParentTransform()
    {
        if (cachedParentTransform != null)
            return cachedParentTransform;
        var worldTrackingObj = GameObject.Find("WorldLocking");
        if (worldTrackingObj == null) return null;
        Transform worldTracking = worldTrackingObj.transform;
        Transform trackables = worldTracking.Find("Trackables");
        if (trackables == null) return null;
        Transform arMarker = null;
        foreach (Transform child in trackables)
        {
            if (child != null && child.name.StartsWith("ARMarker"))
            {
                arMarker = child;
                break;
            }
        }
        if (arMarker == null) return null;
        Transform rosExamples = arMarker.Find("ROSExamples");
        if (rosExamples == null) return null;
        var mapObj = GameObject.Find("map");
        if (mapObj != null)
        {
            rosExamples.rotation = mapObj.transform.rotation;
        }
        cachedParentTransform = rosExamples;
        return cachedParentTransform;
    }
    public void AddPointToPointCloud(Vector3 point)
    {
        if (accumulatedPoints == null)
            accumulatedPoints = new List<Vector3>();
        accumulatedPoints.Add(point);
        // cachedPointCloud.Add(point); // Already added in ExtractPointsFromMesh
    }

    public void PublishPointCloudROS()
    {
        if (accumulatedPoints == null || accumulatedPoints.Count == 0)
            return;

        List<RosMessageTypes.Geometry.Point32Msg> rosPoints = new List<RosMessageTypes.Geometry.Point32Msg>();
        Matrix4x4? sceneToUnityTransform = GetSceneToUnityTransformMatrix();
        if (!sceneToUnityTransform.HasValue)
            return;

        foreach (var point in accumulatedPoints)
        {
            Vector3 transformedPoint = sceneToUnityTransform.Value.MultiplyPoint3x4(point);
            var rosPoint = new RosMessageTypes.Geometry.Point32Msg((float)transformedPoint.x, (float)transformedPoint.y, (float)transformedPoint.z);
            rosPoints.Add(rosPoint);
        }

        PointCloud pointCloudMsg = new PointCloud
        {
            header = new Header
            {
                frame_id = "map",
                stamp = new TimeR((uint)DateTime.UtcNow.Second, (uint)DateTime.UtcNow.Millisecond * 1000000)
            },
            points = rosPoints.ToArray()
        };

        if (ros != null)
            ros.Publish("/hololens/out_cloud", pointCloudMsg);

        accumulatedPoints.Clear();
    }

    private Matrix4x4? GetSceneToUnityTransformMatrix()
    {
#if ENABLE_WINMD_SUPPORT && UNITY_WSA
        try
        {
            // Check if the current scene has a valid spatial graph node ID
            if (currentScene == null || currentScene.OriginSpatialGraphNodeId == Guid.Empty)
            {
                Debug.LogError("Current scene or spatial graph node ID is null or empty");
                return null;
            }
            // Use the spatial graph node ID directly
            System.Guid spatialGraphNodeId = currentScene.OriginSpatialGraphNodeId;
            // Get the scene coordinate system from the spatial graph node
            Microsoft.MixedReality.OpenXR.SpatialGraphNode sceneNode = 
                Microsoft.MixedReality.OpenXR.SpatialGraphNode.FromStaticNodeId(spatialGraphNodeId);
            if (sceneNode == null || !sceneNode.TryLocate(Microsoft.MixedReality.OpenXR.FrameTime.OnUpdate, out UnityEngine.Pose scenePose))
            {
                Debug.LogError("Failed to locate scene node in the spatial graph");
                return null;
            }
            
            // Convert Pose to Matrix4x4
            Matrix4x4 scenePoseMatrix = Matrix4x4.TRS(scenePose.position, scenePose.rotation, Vector3.one);
            
            // Return with coordinate system adjustment
            return AdjustCoordinateSystemIfNeeded(scenePoseMatrix);
        }
        catch (Exception ex)
        {
            Debug.LogError($"Failed to get scene to unity transform: {ex.Message}\n{ex.StackTrace}");
            return null;
        }
#else
        // Fallback for when not building for Windows Mixed Reality
        Debug.LogWarning("GetSceneToUnityTransformMatrix: ENABLE_WINMD_SUPPORT or UNITY_WSA not defined");
        return Matrix4x4.identity;
#endif
    }
    // Helper method to adjust the coordinate system if needed
    private Matrix4x4 AdjustCoordinateSystemIfNeeded(Matrix4x4 matrix)
    {
#if ENABLE_WINMD_SUPPORT && UNITY_WSA
        // Unity uses a left-handed coordinate system, while Windows Mixed Reality uses right-handed
        // Mirror the Z-axis to convert between left-handed and right-handed coordinate systems
        Matrix4x4 flipZ = Matrix4x4.Scale(new Vector3(1, 1, -1));
        
        // Apply coordinate system conversion
        return flipZ * matrix * flipZ;
#else
        return matrix;
#endif
    }
    // Structure containing detailed collision information
    public struct CollisionInfo
    {
        public bool IsColliding;              // True if point is colliding with mesh
        public float Distance;                // Distance to closest point on mesh
        public Vector3 ClosestPoint;          // Closest point on mesh surface
        public GameObject ColliderObject;     // Reference to the collider game object
    }}

