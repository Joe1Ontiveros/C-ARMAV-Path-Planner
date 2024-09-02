using System.Collections;
using System.Collections.Generic;
using UnityEngine;

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// public class MeshToROS : MonoBehaviour
// {
//     public string rosBridgeServerUrl = "ws://localhost:9090";
//     public string pointCloudTopic = "/point_cloud";

//     private RosSocket rosSocket;
//     private PointCloud2 pointCloudMessage;

//     // Start is called before the first frame update
//     void Start()
//     {
//         rosSocket = new RosSocket(rosBridgeServerUrl);
//         pointCloudMessage = new PointCloud2();
//         pointCloudMessage.header = new Header();
//         pointCloudMessage.header.frame_id = "map";
//         pointCloudMessage.fields = new PointField[3];
//         pointCloudMessage.fields[0] = new PointField();
//         pointCloudMessage.fields[0].name = "x";
//         pointCloudMessage.fields[0].offset = 0;
//         pointCloudMessage.fields[0].datatype = 7; // FLOAT32
//         pointCloudMessage.fields[0].count = 1;
//         pointCloudMessage.fields[1] = new PointField();
//         pointCloudMessage.fields[1].name = "y";
//         pointCloudMessage.fields[1].offset = 4;
//         pointCloudMessage.fields[1].datatype = 7; // FLOAT32
//         pointCloudMessage.fields[1].count = 1;
//         pointCloudMessage.fields[2] = new PointField();
//         pointCloudMessage.fields[2].name = "z";
//         pointCloudMessage.fields[2].offset = 8;
//         pointCloudMessage.fields[2].datatype = 7; // FLOAT32
//         pointCloudMessage.fields[2].count = 1;
//         pointCloudMessage.is_bigendian = false;
//         pointCloudMessage.point_step = 12;
//         pointCloudMessage.row_step = 0;
//         pointCloudMessage.is_dense = true;
//     }

//     // Update is called once per frame
//     void Update()
//     {
//         // Convert mesh vertices to point cloud
//         Mesh mesh = GetComponent<MeshFilter>().mesh;
//         Vector3[] vertices = mesh.vertices;
//         int numPoints = vertices.Length;

//         pointCloudMessage.width = (uint)numPoints;
//         pointCloudMessage.height = 1;
//         pointCloudMessage.data = new byte[numPoints * 12];

//         for (int i = 0; i < numPoints; i++)
//         {
//             byte[] xBytes = System.BitConverter.GetBytes(vertices[i].x);
//             byte[] yBytes = System.BitConverter.GetBytes(vertices[i].y);
//             byte[] zBytes = System.BitConverter.GetBytes(vertices[i].z);

//             System.Array.Copy(xBytes, 0, pointCloudMessage.data, i * 12, 4);
//             System.Array.Copy(yBytes, 0, pointCloudMessage.data, i * 12 + 4, 4);
//             System.Array.Copy(zBytes, 0, pointCloudMessage.data, i * 12 + 8, 4);
//         }

//         rosSocket.Publish(pointCloudTopic, pointCloudMessage);
//     }
// }
