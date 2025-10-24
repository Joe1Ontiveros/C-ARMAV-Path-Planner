#!/bin/bash

# Ensure the script is run from ~/voxelstarling_ws
cd ~/voxelstarling_ws || { echo "Failed to navigate to ~/voxelstarling_ws"; exit 1; }

# Step 1: Check if roscore is already running
if pgrep -x "roscore" > /dev/null; then
    echo "roscore is already running. Skipping setup.sh..."
else
    echo "Running setup.sh for roscore setup..."
    gnome-terminal -- bash -c "./setup.sh; exec bash" || { echo "Failed to execute setup.sh"; exit 1; }
fi

# Step 2: Launch QGroundControl in a separate terminal
echo "Launching QGroundControl..."
gnome-terminal -- bash -c "cd ~/Desktop && ./QGroundControl.AppImage; exec bash" || { echo "Failed to launch QGroundControl"; exit 1; }

# Step 3: Wait for setup_all.sh to complete before launching starling_offboard_manager
echo "Connecting to MAV via SSH and running setup_all.sh..."
gnome-terminal -- bash -c "sshpass -p 'oelinux123' ssh root@192.168.248.236 './setup_all.sh | tee /tmp/setup_all.log'; exec bash" || { echo "Failed to execute setupall.sh on MAV"; exit 1; }

# Waiting for 25 seconds or until 'CMD:' is detected in the setup_all.sh output
echo "Waiting for setup_all.sh to complete..."
timeout 25 bash -c 'while ! grep -q "CMD:" /tmp/setup_all.log; do sleep 1; done'

# Step 4: Source ROS workspace and launch starling_offboard_manager
echo "Setting up ROS workspace and launching starling_offboard_manager..."
gnome-terminal -- bash -c "source devel/setup.bash && roslaunch mavscripts starling_offboard_manager.launch; exec bash" || { echo "Failed to launch starling_offboard_manager"; exit 1; }


# Step 5: Instructions for Hololens
echo "Please start the Hololens app, stare at the centermost QR-code, and run the refresh button on CF1 alignment to QR-code."

# ensure you shut it down with failsafe on controller if MAV jerks in any non-path direction suddenly or 
# goes too high to prevent damage. 
# or if you see: 
# [ INFO] [1750468559.290903216]: FCU: Vision Failure
# in the console 


