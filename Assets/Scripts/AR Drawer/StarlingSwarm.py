#! /usr/bin/env python

import rospy
from geometry_msgs.msg import PoseStamped,Pose,PoseArray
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

Trajectories are created from the crazyswarm uav trajectory package:
https://github.com/whoenig/uav_trajectories/tree/main


In-development, place in mavscripts/scripts within a ~/voxelstarling_ws/src/[mavros PX4-Autopilot mavlink mavscripts] setup 

'''

import rospy
import time
from mavros_msgs.srv import CommandLong, SetMode
from geometry_msgs.msg import PoseStamped,Pose,PoseArray,Point,Path
import tf
import rosbag
from sensor_msgs.msg import PointCloud2,Odometry




class StarlingSwarm:

    def __init__(self):
        # sets up the simulator/publishers needed for handling in MAVROS
        rospy.init_node('StarlingSwarm', anonymous=True)
        self.current_state = State() # state of MAV
        # initializ MAVROS subscribers and publishers to MAV services
        self.state_sub = rospy.Subscriber("mavros/state",State,callback=self.state_cb)
        self.local_pos_pub = rospy.Publisher("mavros/setpoint_position/local", PoseStamped, queue_size=10)
        self.arming_client = rospy.ServiceProxy("mavros/cmd/arming", CommandBool)
        self.set_mode_client = rospy.ServiceProxy("mavros/set_mode", SetMode)
        self.rate = rospy.Rate(20)
        
        self.set_mode = SetModeRequest()
        self.set_mode.custom_mode = 'OFFBOARD' # set it to OFFBOARD mde for mavros commands/autopilot
        self.arm = CommandBoolRequest()
        self.arm.value = True # arm the MAV
    
        self.lastreq_time = rospy.Time.now() # time help    
    def state_cb(self,msg):
        self.current_state = msg


    def mission_handler(self,state):
        # handles a given task based on the string value of state ("path","pointcloud","tf","emergency","land","return")
        # ensures that repeat commands arent done, (since we have the commands running in a while loop)
        if state == "path":
            self.csv_to_path()
            self.run_trajectory(self.poses)

    def emergency_shutdown(self):
        # for live usage only, may not work in simulation    
        if self.current_state.armed:
            self.arm(False)  # Disarm the drone

        # Set mode to MANUAL or STABILIZE to prevent further movement
        self.set_mode("MANUAL")  # use the remote to land safely or its own shutoff command 
        rospy.logerr("Emergency shutdown was executed")

    def csv_to_path(self,file_path="basic_demo.csv"):
        self.poses = []
        with open(file_path, "r") as f:
            reader = csv.DictReader(f)
            for row in reader:
                pose = Pose()
                pose.position.x = float(row['x'])
                pose.position.y = float(row['y'])
                pose.position.z = float(row['z'])
                self.poses.append(pose)

        rospy.loginfo("generated paths from a csv file, publishing to Rviz")
        self.publish_receivedpath()



        
    def run_trajectory(self, poses, timer=0.25):

        for pose in poses:
            self.local_pos_pub.publish(pose)
            rospy.loginfo(f"succesfully sent position {pose.position} to starling")
            self.rate.sleep()
            
    def goTo(self,posemsg):
        rospy.loginfo(f"Going to position {posemsg.pose.position.x},{posemsg.pose.position.y},{posemsg.pose.position.z}")
        self.local_pos_pub.publish(posemsg)
        self.rate.sleep()
        
    def recordpointcloud_data(self):
        # subscribe to the output pointcloud of the starling and store into a rosbag
        rospy.Subscriber("starling_pointcloud_topic", PointCloud2, self.pointcloud_callback)

    def pointcloud_callbakc(self,msg):
        bag = rosbag.Bag('sensors/starlingpointcloud.bag', 'w')
        bag.write('pointcloud', msg)
        bag.close()
        rospy.loginfo("Point cloud data saved to rosbag")

    def tf_publishcallback(self,posemsg):
        # publishes a marker topic that can be subscribed to in Rviz or HoloLens
        br = tf.TransformBroadcaster()
        br.sendTransform((posemsg.position.x, posemsg.position.y, 0),
                            tf.transformations.quaternion_from_euler(0, 0, msg.rotation),
                            rospy.Time.now(),
                            f"starling_{self.id_rq}",
                            "world")
        rospy.loginfo(f"published starling_{self.id_rq} as a transform under world tree")
    
    def publish_receivedpath(self):
        self.path_received = Path()
        self.path_received.header.frame_id = "world"
        self.path_received.header.stamp = rospy.Time.now()
        for pose in self.poses:
            self.path_received.poses.append(pose)
        
        self.pathpublisher = rospy.Publisher("starling_path", Path, queue_size=10)    
        self.pathpublisher.publish(self.path_received)
        rospy.loginfo("published recieved path to starling_path topic")

            




    def set_tf(self):
        rospy.Subscriber("mavros/lcoal")



if __name__ == "__main__":


    # # Setpoint publishing MUST be faster than 2Hz
    # rate = rospy.Rate(20)

    # # Wait for Flight Controller connection
    # while(not rospy.is_shutdown() and not current_state.connected):
    #     rospy.logwarn("awaiting flight controller connection")
    #     rate.sleep()

    pose = PoseStamped()

    pose.pose.position.x = 0.5
    pose.pose.position.y = -1.5
    pose.pose.position.z = 4

    starlingserver = StarlingSwarm()
    # offb_set_mode = SetModeRequest()
    # offb_set_mode.custom_mode = 'OFFBOARD'

    # arm_cmd = CommandBoolRequest()
    # arm_cmd.value = True

    last_req = rospy.Time.now()
    # id_rq = 1 
    
    # convert the trajectory before execution by reducing number of points from .csv for input to the MAV
    while(not rospy.is_shutdown() and starlingserver.current_state):
        if(starlingserver.current_state.mode != "OFFBOARD" and (rospy.Time.now() - last_req) > rospy.Duration(5.0)):
            if(starlingserver.set_mode_client.call(starlingserver.offb_set_mode).mode_sent == True):
                rospy.loginfo("OFFBOARD enabled")
            last_req = rospy.Time.now()
        else:
            if(not starlingserver.current_state.armed and (rospy.Time.now() - last_req) > rospy.Duration(5.0)):
                if(starlingserver.arming_client.call(starlingserver.arm_cmd).success == True):
                    rospy.loginfo("Vehicle armed")
                last_req = rospy.Time.now()

        # control mav starling here after arming/setup: 
                
        starlingserver.goTo(pose)

         
        starlingserver.rate.sleep()
    