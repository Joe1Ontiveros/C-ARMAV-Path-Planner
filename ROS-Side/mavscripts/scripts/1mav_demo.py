#! /usr/bin/env python
import rospy
import time
# import uav_trajectory
from mavros_msgs.srv import CommandLong, SetMode,CommandTOLRequest
from geometry_msgs.msg import PoseStamped,Pose,PoseArray,Point
import tf
import rosbag
from sensor_msgs.msg import PointCloud2
from nav_msgs.msg import Path
from visualization_msgs.msg import Marker
from Swarm_msgs.msg import PathList
from geometry_msgs.msg import PoseStamped,Pose,PoseArray
from mavros_msgs.msg import State
from mavros_msgs.srv import CommandBool, CommandBoolRequest, SetMode, SetModeRequest
import csv
rospy.init_node('mavsingledemo', anonymous=True)
# def determine_topics():
#     # figures out and assigns the swarms controls as needed
#     # with the current setup 1921.168.0.244 is this pc (station)
#     # 192.168.248.236 is mavros_2
#     # 192.168.249.52 is mavros_1
#     # connection verified/received, local origin/set_global_positio nneeddf or bohth prior to running flying commands for localizations
#     # this demo only tests arming/connections by arming and disarming each drone in order.
#     # bind both to one controller with emergency stop ready (or two users with two controllers)
#     pass
rospy.loginfo("started node and fetching states")
current_state_1 = State() # state of MAV
current_state_2 = State()
def state_cb1(data:State):
    global current_state_1
    if(current_state_1.connected == False):
        rospy.loginfo(f"state callback return for uav 1: {data.connected}")
    current_state_1 = data
# def state_cb2(data:State):
#     global current_state_2
#     if(current_state_2.connected == False):
#         rospy.loginfo(f"state callback return for uav 2: {data.connected}")
#     current_state_2 = data
# 1st starling init
rospy.loginfo("setting up topics")
# initializ MAVROS subscribers and publishers to MAV services
state_sub1 = rospy.Subscriber("mavros_1/state",State,callback=state_cb1)
# takeoff_1 = rospy.ServiceProxy("/mavros_1/cmd/takeoff",CommandTOLRequest)
# land_1 = rospy.ServiceProxy("/mavros_1/cmd/land",CommandTOLRequest)
local_pos_pub1 = rospy.Publisher("mavros_1/setpoint_position/local", PoseStamped, queue_size=10)
arming_client1 = rospy.ServiceProxy("mavros_1/cmd/arming", CommandBool)
set_mode_client1 = rospy.ServiceProxy("mavros_1/set_mode", SetMode)
# # 2nd starling init
# state_sub2 = rospy.Subscriber("mavros_2/state",State,callback=state_cb2)
# local_pos_pub2 = rospy.Publisher("mavros_2/setpoint_position/local", PoseStamped, queue_size=10)
# arming_client2 = rospy.ServiceProxy("mavros_2/cmd/arming", CommandBool)
# set_mode_client2 = rospy.ServiceProxy("mavros_2/set_mode", SetMode)
rate = rospy.Rate(15)
rospy.loginfo("awaiting flight controller connection")
# Wait for Flight Controller connection
while(not rospy.is_shutdown() and not current_state_1.connected):
    rospy.logwarn(f"no connection status: uav1: {current_state_1.connected} ")
    rate.sleep()
rospy.loginfo("UAV 1 CONNECTED ")
# while(not rospy.is_shutdown() and not current_state_2.connected):
#     rospy.logwarn(f"no connection status: uav2: {current_state_2.connected}")
#     rate.sleep()
# rospy.loginfo("UAV 2 CONNECTED ")
pose = PoseStamped()
pose.pose.position.x = 0
pose.pose.position.y = 0
pose.pose.position.z = 0.45
rospy.loginfo("sending points before start")
# Send a few setpoints before starting
for i in range(100):
    if(rospy.is_shutdown()):
        break
    local_pos_pub1.publish(pose)
    # local_pos_pub2.publish(pose)
    rate.sleep()
lastreq_time = rospy.Time.now() # time help
offb_set_mode = SetModeRequest()
offb_set_mode.custom_mode = 'OFFBOARD'
arm_cmd = CommandBoolRequest()
arm_cmd.value = True
# takeoff_req = CommandTOLRequest()
# takeoff_req.altitude = 0.35
# # land_req = CommandTOLRequest()
# land_req.altitude = 0.05
# def disarm_mav():
    # if(current_state_1.armed and (rospy.Time.now() - last_req) > rospy.Duration(3.0)):
    #         if(arming_client1.call(arm_cmd).success == True):
    #             rospy.loginfo("Vehicle 1 disarmed")
    #         last_req = rospy.Time.now()
    # if(current_state_2.armed and (rospy.Time.now() - last_req) > rospy.Duration(3.0)):
    #     if(arming_client2.call(arm_cmd).success == True):
    #         rospy.loginfo("Vehicle 2 disarmed")
    #     last_req = rospy.Time.now()
# def takeoff_mav():
    #  if(current_state_1.armed and (rospy.Time.now() - last_req) > rospy.Duration(3.0)):
    #         if(takeoff_1.call(takeoff_req).success == True):
    #             rospy.loginfo("Vehicle 1 TAKEOFF")
    #         last_req = rospy.Time.now()
# def land_mav():
    #  if(current_state_1.armed and (rospy.Time.now() - last_req) > rospy.Duration(3.0)):
    #         if(land_1.call(land_req).success == True):
    #             rospy.loginfo("Vehicle 1 LANDED")
    #         last_req = rospy.Time.now()
last_req = rospy.Time.now()
# if __name__ == "__main__":
rospy.loginfo("starting to arm drones")
while(not rospy.is_shutdown()):
    if(current_state_1.mode != "OFFBOARD" and (rospy.Time.now() - last_req) > rospy.Duration(3.0)):
        rospy.loginfo("mavs not in offboard mode, setting to offboard")
        if(set_mode_client1.call(offb_set_mode).mode_sent == True):
            rospy.loginfo("OFFBOARD UAV 1 enabled")
        # if(set_mode_client2.call(offb_set_mode).mode_sent == True):
        #     rospy.loginfo("OFFBOARD UAV 2 enabled")
        last_req = rospy.Time.now()
    else:
        rospy.loginfo("checking armed status")
        # if(not current_state_1.armed and (rospy.Time.now() - last_req) > rospy.Duration(3.0)):
        if(arming_client1.call(arm_cmd).success == True):
            rospy.loginfo("Vehicle 1 armed")
            last_req = rospy.Time.now()
        # if(not current_state_2.armed and (rospy.Time.now() - last_req) > rospy.Duration(3.0)):
        # if(arming_client2.call(arm_cmd).success == True):
            # rospy.loginfo("Vehicle 2 armed")
            # last_req = rospy.Time.now()
    # '''
    # Arming works as of 7/31, disarming does not as this script quits out before it can process/shutdown fully
    # '''
    rospy.logwarn("PUBLISHING POINTS & TAKINGOFF")
    arm_cmd.value = False
    # # takeoff_mav()
    # if(current_state_1.armed and (rospy.Time.now() - last_req) > rospy.Duration(3.0)):
    #     if(takeoff_1.call(takeoff_req).success == True):
    #         rospy.loginfo("Vehicle 1 TAKEOFF")
    #     last_req = rospy.Time.now()
    pose.pose.position.x = 0
    pose.pose.position.y = 0
    pose.pose.position.z = 0.5
    local_pos_pub1.publish(pose)
    last_req = rospy.Time.now() # hover/go-to pose for 3 seconds then land
    rate.sleep()
    rospy.logwarn("LANDING AND DISARMING")
    # land_mav()
    # if(current_state_1.armed and (rospy.Time.now() - last_req) > rospy.Duration(4.0)):
    #     if(land_1.call(land_req).success == True):
    #         rospy.loginfo("Vehicle 1 LANDED")
    #     last_req = rospy.Time.now()
    if(current_state_1.armed and (rospy.Time.now() - last_req) > rospy.Duration(1.0)):
            if(arming_client1.call(arm_cmd).success == True):
                rospy.loginfo("Vehicle 1 disarmed")
            last_req = rospy.Time.now()
    # disarm_mav()
    # if( current_state_1.armed and (rospy.Time.now() - last_req) > rospy.Duration(3.0)):
    #     if(arming_client1.call(arm_cmd).success == True):
    #         rospy.loginfo("Vehicle 1 DISarmed")
    #     last_req = rospy.Time.now()
    #     if( current_state_2.armed and (rospy.Time.now() - last_req) > rospy.Duration(3.0)):
    #         if(arming_client2.call(arm_cmd).success == True):
    #             rospy.loginfo("Vehicle 2 DISarmed")
    #         last_req = rospy.Time.now()
    rate.sleep()
    # while(current_state_1.armed != False):
    #     disarm_mav()
    #     rate.sleep()
    rospy.loginfo("finished demo")
    break