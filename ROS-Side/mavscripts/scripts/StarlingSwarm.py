#! /usr/bin/env python

import rospy
from geometry_msgs.msg import PoseStamped
from mavros_msgs.msg import State
from mavros_msgs.srv import CommandBool, CommandBoolRequest, SetMode, SetModeRequest
import csv
import numpy as np 
import uav_trajectory

'''
A crazyswarm-esque API wrapper that covers basic Starling 
controls and attempts multi-Starling handling, 
intended for simulation only at the moment

assumes starlings are in softAP mode with static findable hostnames

Trajectories are from the crazyswarm uav trajectory package:
https://github.com/whoenig/uav_trajectories/tree/main


In-development, place in mavscripts/scripts within a ~/voxelstarling_ws/src/[mavros PX4-Autopilot mavlink mavscripts] setup 

'''


class StarlingSwarm:
    def __init__(self):
        # sets up the simulator/publishers needed for handling in MAVROS

        self.current_state = State()
        rospy.init_node("offboard_path")
        self.state_sub = rospy.Subscriber("mavros/state", State, callback = self.state_cb)
        self.local_pos_pub = rospy.Publisher("mavros/setpoint_position/local", PoseStamped, queue_size=10)
        rospy.wait_for_service("/mavros/cmd/arming")
        self.arming_client = rospy.ServiceProxy("mavros/cmd/arming", CommandBool)
        rospy.wait_for_service("/mavros/set_mode")
        self.set_mode_client = rospy.ServiceProxy("mavros/set_mode", SetMode)
        # Setpoint publishing MUST be faster than 2Hz
        self.rate = rospy.Rate(20)
        # Wait for Flight Controller connection
        while(not rospy.is_shutdown() and not current_state.connected):
            rospy.logwarn("awaiting flight controller connection")
            self.rate.sleep()
        self.offb_set_mode = SetModeRequest()
        self.offb_set_mode.custom_mode = 'OFFBOARD'

        self.arm_cmd = CommandBoolRequest()
        self.arm_cmd.value = True

        self.last_req = rospy.Time.now()
        self.id_rq = 1 


    def state_cb(self,msg):
        global current_state
        current_state = msg
    
    def csv_to_path(self,file_path="basic_demo.csv"):

        with open(file_path,"r+") as f:
            pass
        pass
    
    def runTrajectory(self,trajectory,timer=0.25,masking=0,simulator=True):
        # based on the crazyswarm implementation of the same function
        # executes a polynomial trajectory by guiding the MAV through the 
        # series of points

        #timer is time between the goTo command send 
        pass

    def goTo(self,posemsg):
        
        
        pass

    def readout_sensors(self):
        # will display the sensors as bunch of web windows
        # similiar to the default modalAI webclient
        pass
    
    def rviz_sensors(self):
        # same as above but with Rviz/ros topics
        pass
    
    def collision_avoidance(self,enable=True):
        # enable the on-board Starling collision avoidance
        pass

    def receive_external_paths(self,pathmsg):
        #receive a list of path (custom message) [HoloLens Software support]        
        pass

if __name__ == "__main__":


    # # Setpoint publishing MUST be faster than 2Hz
    # rate = rospy.Rate(20)

    # # Wait for Flight Controller connection
    # while(not rospy.is_shutdown() and not current_state.connected):
    #     rospy.logwarn("awaiting flight controller connection")
    #     rate.sleep()

    pose = PoseStamped()

    pose.pose.position.x = 12
    pose.pose.position.y = 1.2
    pose.pose.position.z = 2

    starlingserver = StarlingSwarm()
    # offb_set_mode = SetModeRequest()
    # offb_set_mode.custom_mode = 'OFFBOARD'

    # arm_cmd = CommandBoolRequest()
    # arm_cmd.value = True

    # last_req = rospy.Time.now()
    # id_rq = 1 
    
    # convert the trajectory before execution by reducing number of points from .csv for input to the MAV
    while(not rospy.is_shutdown()):
        if(current_state.mode != "OFFBOARD" and (rospy.Time.now() - last_req) > rospy.Duration(5.0)):
            if(starlingserver.set_mode_client.call(starlingserver.offb_set_mode).mode_sent == True):
                rospy.loginfo("OFFBOARD enabled")
            last_req = rospy.Time.now()
        else:
            if(not current_state.armed and (rospy.Time.now() - last_req) > rospy.Duration(5.0)):
                if(starlingserver.arming_client.call(starlingserver.arm_cmd).success == True):
                    rospy.loginfo("Vehicle armed")
                last_req = rospy.Time.now()

        # control mav starling here after arming/setup: 
                

        starlingserver.local_pos_pub.publish(pose)

        starlingserver.rate.sleep()
