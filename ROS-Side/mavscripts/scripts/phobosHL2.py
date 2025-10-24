#!/usr/bin/env python3

import rospy
from mavros_msgs.msg import State, PositionTarget, Trajectory
from mavros_msgs.srv import CommandBool, SetMode, CommandTOL
from geometry_msgs.msg import PoseStamped, Point, Pose, Quaternion
from nav_msgs.msg import Path
from std_msgs.msg import Header, String
from Swarm_msgs.msg import PathList
import numpy as np
import rosnode
from rdp import rdp
import re
# Safety bounds
MAX_HEIGHT = 1.45
TAKEOFF_HEIGHT = 0.25
LAND_HEIGHT = 0.095
APRILTAG_RELOCATE = True



class PHOBOHL:
    def __init__(self):
        self.goto_cmd = ""
        print("started PHOBOS HOLOLENS 2 COMMANDER")






if __name__ == "__main__":

    Ph = PHOBOHL()
    
    try:
        # Ph = MAVROSSwarmControl(conv)
        # Ph.wait_for_connections()
        rospy.loginfo("Connected to PHOBOS and ready to execute commands")
        # swarm.info()
        # rospy.Subscriber("/swarm_status", String, swarm.HoloStatus, queue_size=1)
        # rospy.Subscriber("/launch", String, swarm.follow_trajectories, queue_size=1)
        # rospy.Subscriber("/path_all_starling", PathList, swarm.upload_direct_trajectories, queue_size=1)
        # rospy.Subscriber("/emergency", String, swarm.emergency_stop_all, queue_size=1)
        rospy.spin()
    except rospy.ROSInterruptException:
        pass