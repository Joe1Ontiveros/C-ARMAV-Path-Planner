To setup for a HoloLens build, clone into a new folder and open Unity Hub

From Unity Hub, select add and select the folder

After building, open the ROS_SwarmARD_1 scene and let it compile
to fix the compilation error, go into 
Edit > Project Settings > MKTR3 > Player  and scroll down to Script Define Symbols and remove everything there

It should compile fine afterwards :) 


To Compile and Run on the HoloLens 2:

Go to File > Build Settings 
ensure you select the Universal Windows Platform and the settings match the following: 
![image](https://github.com/ARISE-Lab-DU/Unity-swarmdraw/assets/115441506/661daa58-e4ac-421b-952e-533ec9f5bc26)

and click on Build

once done building, go to the folder and click on the SwarmARD_v3.sln , open in Visual Studio 2019 or 2022 and change it to match the following:
![image](https://github.com/ARISE-Lab-DU/Unity-swarmdraw/assets/115441506/6677feb4-d434-4bc3-bd32-5d0f93e47f62)

With the HoloLens 2 connected to the computer via USB-C, navigate to Debug and click start without debugging
![image](https://github.com/ARISE-Lab-DU/Unity-swarmdraw/assets/115441506/360b543f-7ee2-43fd-b93a-0cd49fe5aa5e)

it should then build onto the HoloLens 2 and run! Ensure the HoloLens is connected to the wi-fi network of the ROS-side PC (arise-lab 5 by default) and start the ROS-node there

delete the QRCODE package in assets/packages/ if runtime error 
