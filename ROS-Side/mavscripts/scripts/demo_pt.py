#!/usr/bin/env python3

import rospy
from mavros_msgs.msg import State, PositionTarget
from mavros_msgs.srv import CommandBool, SetMode, CommandTOL
from geometry_msgs.msg import PoseStamped, Point,Pose,Quaternion
from nav_msgs.msg import Path
from std_msgs.msg import Header,String
import math
import time
import re
import numpy as np
import rosnode
from visualization_msgs.msg import Marker




def subscr_poseHL(msg:PoseStamped):
    print('received the following MAV pose message',msg.data)

def subscr_posePath(msg:Path):
    print('received the following path poses: \n')
    for i,pose in enumerate(msg.poses):
        print(f"Pose {i} --> {pose} \n")



if __name__ == "__main__":
    try:
        rospy.init_node("debug_mav")
        rospy.loginfo("Connected to UAV swarm and ready to execute commands")

        rospy.Subscriber("/pose_debug_mav",PoseStamped,subscr_poseHL,queue_size=1)
        # rospy.Subscriber("/mav_marker_flu",Marker,queue_size=1)
        # rospy.Subscriber("/mav_marker_raw",Marker,queue_size=1)

        rospy.Subscriber("/MAV_1_path_starling,",Path,subscr_posePath,queue_size=1)
        # rospy.Subscriber("/emergency",String,swarm.emergency_stop_all,queue_size=1)
        rospy.spin()
    except rospy.ROSInterruptException:
        pass