using UnityEngine;
using System.Linq;
using System;
// this is the fetch for the HoloLens global position/origin
// ROS # & ROS TCP Unity API:
using Unity.Robotics.ROSTCPConnector.ROSGeometry;
using RosMessageTypes.Geometry;
using Unity.Robotics.ROSTCPConnector;
// C# System:
using System.Collections.Generic;
using Point = RosMessageTypes.Geometry.PointMsg;
using PoseStamped = RosMessageTypes.Geometry.PoseStampedMsg;
using Pose = RosMessageTypes.Geometry.PoseMsg;
using RosQuart = RosMessageTypes.Geometry.QuaternionMsg;
using Header = RosMessageTypes.Std.HeaderMsg;
using PointCloud = RosMessageTypes.Sensor.PointCloudMsg;
using TimeR = RosMessageTypes.BuiltinInterfaces.TimeMsg;

using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Management;

public class uniformTFROS : MonoBehaviour
{
    // passed on class with the transform operation we want the entire system to use, 
    public Transform cachedParentTransform = null;
    public (Vector3, Quaternion) FromROS(Vector3 ps, Quaternion rot, bool inverse = false)
    {// works DO NOT TOUCH
        Vector3 position;
        Quaternion rotation;
        rotation = rot;
        if (!inverse)
        {
            // ROS uses counter-clockwise (CCW) for orientation, Unity uses clockwise (CW)
            // Convert ROS position (X, Y, Z) to Unity position (Z, X, Y)
            Vector3 unityLocal = new Vector3(ps.z, ps.x, ps.y); // ROS (X,Y,Z) → Unity (Z,X,Y)
            Vector3 unityWorld = cachedParentTransform != null ? cachedParentTransform.TransformPoint(unityLocal) : unityLocal;
            // Invert rotation for orientation difference (CCW to CW)
            // rotation = new Quaternion(-rot.x, -rot.y, -rot.z, rot.w);
            position = unityWorld;
        }
        else
        {
            // Convert Unity world position to local relative to parent
            Vector3 unityLocal = cachedParentTransform != null ? cachedParentTransform.InverseTransformPoint(ps) : ps;
            // Convert Unity local (Z, X, Y) back to ROS (X, Y, Z)
            Vector3 ros = new Vector3(unityLocal.x,unityLocal.y,unityLocal.z);
            // Invert rotation back to ROS convention
            // rotation = new Quaternion(-rot.x, -rot.y, -rot.z, rot.w);
            position = ros;
            // If a ROS to FLU (Forward-Left-Up) conversion is called after this,
            // ensure that the returned position is still in ROS (X, Y, Z) order.
            // The conversion above maintains the correct mapping for subsequent FLU conversion.
        }
        // Adjust the y position based on the specific requirements
        // position.y = ps.y; // Set y to the original y value from the input position
        return (position, rotation);
    }
    public Transform FindCorrectParentTransform()
    {
        if (cachedParentTransform != null)
            return cachedParentTransform;

        Transform worldTracking = GameObject.Find("WorldLocking")?.transform;
        if (worldTracking == null) return null;

        Transform trackables = worldTracking.Find("Trackables");
        if (trackables == null) return null;

        // Find AR marker
        Transform arMarker = null;
        foreach (Transform child in trackables)
        {
            if (child.name.StartsWith("ARMarker"))
            {
                arMarker = child;
                break;
            }
        }
        if (arMarker == null) return null;
        // Apply positional correction
        arMarker.position = arMarker.position;
        Transform rosExamples = arMarker.Find("ROSExamples");
        if (rosExamples == null) return null;
        // Set orientation to match map
        Transform mapTransform = GameObject.Find("map")?.transform;
        if (mapTransform != null)
        {
            rosExamples.rotation = mapTransform.rotation;
        }
        Debug.Log($"Found correct parent: {rosExamples.name}");
        cachedParentTransform = rosExamples;
        return cachedParentTransform;
    }


}
