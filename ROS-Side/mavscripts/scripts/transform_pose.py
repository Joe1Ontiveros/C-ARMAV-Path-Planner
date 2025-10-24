#!/usr/bin/env python

import rospy

import sys
import tf
import tf_conversions
import tf2_ros
from tf.transformations import *
from geometry_msgs.msg import TransformStamped,PoseStamped, Quaternion,Pose
from nav_msgs.msg import Odometry

# pose is relative to the starling's starting position and not tied to any global truth

# does not work atm!! dont use 
rospy.init_node("starling_transformposepy") # start node then create tf, then loop and publish
starlingpose_tf = TransformStamped()

def create_starling_tf(data:PoseStamped):

    starlingpose_tf.header.stamp = rospy.Time.now()
    starlingpose_tf.header.frame_id = "world"
    starlingpose_tf.child_frame_id = "Qvio_starling"
    # the Vector (x-y-z coords) to transform by:
    starlingpose_tf.transform.translation.x = data.pose.position.x
    starlingpose_tf.transform.translation.y = data.pose.position.y
    starlingpose_tf.transform.translation.z = data.pose.position.z
    starlingpose_tf.transform.rotation.x = data.pose.orientation.x
    starlingpose_tf.transform.rotation.y = data.pose.orientation.y
    starlingpose_tf.transform.rotation.z = data.pose.orientation.z
    starlingpose_tf.transform.rotation.w = data.pose.orientation.w
    rospy.loginfo("created a tf transform for starling relative to QVIO position estimate")

broadcaster = tf2_ros.StaticTransformBroadcaster()
rospy.Subscriber("/qvio/pose",PoseStamped,create_starling_tf)
fixedposed_starling = TransformStamped()

def ToF_transformation():
    # a bug fix attempt to get a tf-tree/map for octomap based off this: 
    # https://forum.modalai.com/topic/2959/voxl-mpa-to-ros-odometry-transform-missing-transform/

    fixedposed_starling.header.stamp = rospy.Time()
    fixedposed_starling.header.frame_id = "world"
    fixedposed_starling.child_frame_id = "base_linked"

    fixedposed_starling.transform.translation.x = 0 
    fixedposed_starling.transform.translation.y = 0 
    fixedposed_starling.transform.translation.z = 0

    # rotate by 180 deg
    quarttf = Quaternion(0,0,3.14)
    fixedposed_starling.transform.rotation.x = quarttf.x
    fixedposed_starling.transform.rotation.y = quarttf.y
    fixedposed_starling.transform.rotation.z = quarttf.z
    fixedposed_starling.transform.rotation.w = quarttf.w

    broadcaster.sendTransform(fixedposed_starling)

def poseodom_callback(Odom:Odometry):
    x  = Odom.pose.pose.position.x
    y  = Odom.pose.pose.position.y
    z  = Odom.pose.pose.position.z
    x_o  = Odom.pose.pose.orientation.x
    y_o  = Odom.pose.pose.orientation.y
    z_o  = Odom.pose.pose.orientation.z
    w_o  = Odom.pose.pose.orientation.w

    transform_rotat = TransformStamped()
    transform_translation = TransformStamped()




r = rospy.Rate(35) # 2.5hz 
if __name__ == "__main__":

    try:
        while not rospy.is_shutdown():
            broadcaster.sendTransform(starlingpose_tf)
            rospy.loginfo("published Qvio transform under name Qvio_starling relative to world")
            r.sleep()
    except rospy.ROSInterruptException:
        rospy.logerr("interrupted starling transform! ending tf node")
        pass    