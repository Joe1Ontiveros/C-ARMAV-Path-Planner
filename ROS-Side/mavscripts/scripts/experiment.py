#!/usr/bin/env python3
import rospy
from std_msgs.msg import String
import rosbag
import time
import os
from datetime import datetime
LOG_FILE_PATH = "/tmp/setup_all.log"
FORMATTED_LOG_FILE_PATH = "/home/arise-lab/voxelstarling_ws/experiment_log/MAVROS_LOG_RECENT.txt"
BAG_FILE_PATH = "/home/arise-lab/voxelstarling_ws/experiment_log/experiment_data.bag"
def monitor_log_file(bag):
    """Monitor the log file for vision failure messages and log them sequentially."""
    if not os.path.exists(LOG_FILE_PATH):
        rospy.logwarn(f"Log file {LOG_FILE_PATH} does not exist. Ensure setup_all.sh is running.")
        return
    # Make sure the formatted log directory exists
    os.makedirs(os.path.dirname(FORMATTED_LOG_FILE_PATH), exist_ok=True)
    with open(LOG_FILE_PATH, "r") as log_file, open(FORMATTED_LOG_FILE_PATH, "a") as formatted_log_file:
        log_file.seek(0, os.SEEK_END)  # starting at the end of the file
        while not rospy.is_shutdown():
            line = log_file.readline()
            if not line:
                time.sleep(0.01)  # wait for the new lines
                continue  
            # Add timestamp and log sequentially
            timestamp = datetime.now().strftime("%Y-%m-%d %H:%M:%S")
            formatted_log_file.write(f"[{timestamp}] {line}")
            formatted_log_file.flush()  # Ensure immediate write to file
            if "FCU: Vision Failure" in line:
                rospy.loginfo("Vision Failure detected! Triggering failsafe/emergency shutdown.")
                pub.publish("FAILSAFE")
                print("Published: FAILSAFE")
                formatted_log_file.write(f"[{timestamp}] Vision Failure detected! FAILSAFE triggered.\n")
                formatted_log_file.flush()
                # Record the event in the bag file
                bag.write('/experiment/status', String(data="FAILSAFE"))

def main():
    global pub
    rospy.init_node('experiment_status_publisher', anonymous=True)
    pub = rospy.Publisher('/experiment/status', String, queue_size=10)

    print("ROS Experiment Status Publisher")
    print("Monitoring log file for failures...")
    print("Enter commands: 'X', 'cancel', 'stop' to publish 'STOP', or 'start', 'Z', 'continue', 'exec' to publish 'EXECUTE'.")
    print("Type 'exit' to quit.")

    # Ensure the bag file directory exists
    os.makedirs(os.path.dirname(BAG_FILE_PATH), exist_ok=True)

    # Open a bag file for recording
    with rosbag.Bag(BAG_FILE_PATH, 'w') as bag:
        # Start monitoring the log file in a separate thread
        import threading
        log_monitor_thread = threading.Thread(target=monitor_log_file, args=(bag,))
        log_monitor_thread.daemon = True
        log_monitor_thread.start()

        while not rospy.is_shutdown():
            user_input = input("Enter command: ").strip().lower()
            
            if user_input in ['x', 'cancel', 'stop']:
                pub.publish("NO")
                print("Published: NO")
                bag.write('/experiment/status', String(data="NO"))
            elif user_input in ['start', 'z', 'continue', 'exec', 'execute']:
                pub.publish("EXE")
                print("Published: EXE")
                bag.write('/experiment/status', String(data="EXE"))
            elif user_input == 'exit':
                print("Exiting...")
                break
            else:
                print("Invalid command. Please try again.")

                
        log_monitor_thread.join()


if __name__ == "__main__":
    try:
        main()
    except rospy.ROSInterruptException:
        pass