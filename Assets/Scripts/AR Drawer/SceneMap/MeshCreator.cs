using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Microsoft.MixedReality.SceneUnderstanding;
using Microsoft.MixedReality;
using System.Threading.Tasks;
// // using 
// public class MeshCreator : MonoBehaviour
// {
//     // Start is called before the first frame update
//     public GameObject UInotify;
//     protected SceneQuerySettings querySettings;

//     public async Task InitializeScan(){ // from SDK, edited
//         // Create Query settings for the scene update
//         await SceneObserver.RequestAccessAsync(); // once we get the observer access, run;
//         SceneQuerySettings querySettings = new SceneQuerySettings();


//         querySettings.EnableSceneObjectQuads = true;                                       // Requests that the scene updates quads.
//         querySettings.EnableSceneObjectMeshes = true;                                      // Requests that the scene updates watertight mesh data.
//         querySettings.EnableOnlyObservedSceneObjects = false;                              // Do not explicitly turn off quad inference.
//         querySettings.EnableWorldMesh = true;                                              // Requests a static version of the spatial mapping mesh.
//         querySettings.RequestedMeshLevelOfDetail = SceneMesahLevelOfDetail.Fine;            // Requests the finest LOD of the static spatial mapping mesh.

//         // Initialize a new Scene
//         Scene MeshScene = SceneObserver.ComputeAsync(querySettings, 10.0f).GetAwaiter().GetResult();
//     }
//     void SavedLocalScene(){ // from SDK, edited
//         // Create Query settings for the scene update
//         SceneQuerySettings querySettings = new SceneQuerySettings();
//         // Compute a scene but serialized as a byte array
//         SceneBuffer newSceneBuffer = SceneObserver.ComputeSerializedAsync(querySettings, 10.0f).GetAwaiter().GetResult();
//         // If we want to use it immediately we can de-serialize the scene ourselves
//         byte[] newSceneData = new byte[newSceneBuffer.Size];
//         newSceneBuffer.GetData(newSceneData);
//         Scene mySceneDeSerialized = Scene.Deserialize(newSceneData);
//     // Save newSceneData for later
//     }


//     void Start()
//     {
//         if(!SceneObserver.IsSupported()){
//             // we prompt a dialog that is closable, end script/dont scan, run as base, ROS MeshBridge will call existing mesh or return null;

//         }
//         // await SceneObserver.RequestAccessAsync(); // once we get the observer access, run;
//         InitializeScan();
//     }
// }
