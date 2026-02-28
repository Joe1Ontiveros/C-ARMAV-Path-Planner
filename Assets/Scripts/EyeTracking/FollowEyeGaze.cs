// // Copyright (c) Mixed Reality Toolkit Contributors
// // Licensed under the BSD 3-Clause

// using global::Unity.XR.CoreUtils;
// using System.Collections.Generic;
// using UnityEngine;
// using UnityEngine.InputSystem;
// using UnityEngine.XR.Interaction.Toolkit;
// using UnityEngine.XR.Interaction.Toolkit.Inputs;
// using Unity.Robotics.Hub;
// using Unity.Robotics.ROSTCPConnector;
// using RosMessageTypes.Sensor;
// using RosMessageTypes.Geometry;

// namespace MixedReality.Toolkit.Examples
// {
//     /// <summary>
//     /// Sample for allowing the game object that this script is attached to follow the user's eye gaze
//     /// at a given distance of <see cref="defaultDistanceInMeters"/>. 
//     /// </summary>
//     /// 

//     /// Edited to publish a ROS position that can be tagged in ROSbag
//     /// and to format for a pointcloud scene representation
//     /// 
//     [AddComponentMenu("Scripts/MRTK/Examples/FollowEyeGaze")]
//     public class FollowEyeGaze : MonoBehaviour
//     {
//         [Tooltip("Display the game object along the eye gaze ray at a default distance (in meters).")]
//         [SerializeField]
//         private float defaultDistanceInMeters = 2f;

//         [Tooltip("The default color of the GameObject.")]
//         [SerializeField]
//         private Color idleStateColor;

//         [Tooltip("The highlight color of the GameObject when hovered over another StatefulInteractable.")]
//         [SerializeField]
//         private Color hightlightStateColor;

//         private Material material;

//         [SerializeField]
//         private ActionBasedController gazeController;

//         [SerializeField]
//         private InputActionProperty _gazeTranslationAction;

//         private IGazeInteractor gazeInteractor;
//         private List<IXRInteractable> targets;

//         private void Awake()
//         {
//             material = GetComponent<Renderer>().material;

//             gazeInteractor = gazeController.GetComponentInChildren<IGazeInteractor>();

//             targets = new List<IXRInteractable>();
//         }

//         private void OnEnable()
//         {
//             if (_gazeTranslationAction == null || _gazeTranslationAction.action == null)
//             {
//                 return;
//             }

//             _gazeTranslationAction.action.performed += FollowEyeGazeAction;
//             _gazeTranslationAction.EnableDirectAction();
//         }
        
//         private void OnDisable()
//         {
//             if (_gazeTranslationAction == null || _gazeTranslationAction.action == null)
//             {
//                 return;
//             }

//             _gazeTranslationAction.DisableDirectAction();
//             _gazeTranslationAction.action.performed -= FollowEyeGazeAction;
//         }

//         private void Update()
//         {
//             targets.Clear();

//             gazeInteractor.GetValidTargets(targets);
//             material.color = targets.Count > 0 ? hightlightStateColor : idleStateColor;

//             // Note: A better workflow would be to create and attach a prefab to the MRTK Gaze Controller object.
//             // Doing this will parent the cursor to the gaze controller transform and be updated automatically.
//             var pose = gazeController.transform.GetWorldPose();
//             transform.position = pose.position + gazeController.transform.forward * defaultDistanceInMeters;
//         }

//         private void FollowEyeGazeAction(InputAction.CallbackContext obj)
//         {
//             // Example of obtaining gaze input action properties
//             Vector3 translation = _gazeTranslationAction.action.ReadValue<Vector3>();
//         }
//     }
// }


using global::Unity.XR.CoreUtils;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using Unity.Robotics.ROSTCPConnector;
using RosMessageTypes.Sensor;
using RosMessageTypes.Geometry;

namespace MixedReality.Toolkit.Examples
{
    [AddComponentMenu("Scripts/MRTK/Examples/FollowEyeGaze")]
    public class FollowEyeGaze : MonoBehaviour
    {
        [Tooltip("Display the game object along the eye gaze ray at a default distance (in meters).")]
        [SerializeField]
        private float defaultDistanceInMeters = 2f;

        [Tooltip("The default color of the GameObject.")]
        [SerializeField]
        private Color idleStateColor;

        [Tooltip("The highlight color of the GameObject when hovered over another StatefulInteractable.")]
        [SerializeField]
        private Color hightlightStateColor;

        private Material material;

        [SerializeField]
        private ActionBasedController gazeController;

        [SerializeField]
        private InputActionProperty _gazeTranslationAction;

        private IGazeInteractor gazeInteractor;
        private List<IXRInteractable> targets;

        // ROS Connector and message
        private ROSConnection ros;
        private string pointCloudTopic = "eye_gaze_pointcloud";
        private PointCloud2Msg pointCloudMsg;

        private void Awake()
        {
            material = GetComponent<Renderer>().material;
            gazeInteractor = gazeController.GetComponentInChildren<IGazeInteractor>();
            targets = new List<IXRInteractable>();

            // Initialize ROS connection
            ros = ROSConnection.GetOrCreateInstance();
            ros.RegisterPublisher<PointCloud2Msg>(pointCloudTopic);
        }

        private void OnEnable()
        {
            if (_gazeTranslationAction == null || _gazeTranslationAction.action == null)
            {
                return;
            }

            _gazeTranslationAction.action.performed += FollowEyeGazeAction;
            _gazeTranslationAction.EnableDirectAction();
        }

        private void OnDisable()
        {
            if (_gazeTranslationAction == null || _gazeTranslationAction.action == null)
            {
                return;
            }

            _gazeTranslationAction.DisableDirectAction();
            _gazeTranslationAction.action.performed -= FollowEyeGazeAction;
        }

        private void Update()
        {
            targets.Clear();

            gazeInteractor.GetValidTargets(targets);
            material.color = targets.Count > 0 ? hightlightStateColor : idleStateColor;

            var pose = gazeController.transform.GetWorldPose();
            transform.position = pose.position + gazeController.transform.forward * defaultDistanceInMeters;

            // Publish positional data as a point cloud
            PublishPointCloud(pose.position);
        }

        private void FollowEyeGazeAction(InputAction.CallbackContext obj)
        {
            Vector3 translation = _gazeTranslationAction.action.ReadValue<Vector3>();
        }

        private void PublishPointCloud(Vector3 position)
        {
            // Create a simple point cloud with a single point (the gaze position)
            pointCloudMsg = new PointCloud2Msg
            {
                header = new RosMessageTypes.Std.HeaderMsg
                {
                    frame_id = "world"
                },
                height = 1,
                width = 1,
                is_bigendian = false,
                point_step = 12, // 3 floats (x, y, z) * 4 bytes each
                row_step = 12,
                is_dense = true,
                data = new byte[12]
            };

            // Convert position to byte array
            System.Buffer.BlockCopy(System.BitConverter.GetBytes(position.x), 0, pointCloudMsg.data, 0, 4);
            System.Buffer.BlockCopy(System.BitConverter.GetBytes(position.y), 0, pointCloudMsg.data, 4, 4);
            System.Buffer.BlockCopy(System.BitConverter.GetBytes(position.z), 0, pointCloudMsg.data, 8, 4);

            ros.Publish(pointCloudTopic, pointCloudMsg);
        }
    }
}