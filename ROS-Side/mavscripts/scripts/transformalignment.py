#!/usr/bin/env python

import rospy

import sys
import tf
import tf_conversions
import tf2_ros
import tf2_geometry_msgs
from geometry_msgs.msg import TransformStamped,PoseStamped,PoseArray
from visualization_msgs.msg import Marker
from std_msgs.msg import Header


# rotates the coordinate frame to Rviz desired frame
# not tested in flight, but it aligns pointcloud to a usable frame
rospy.init_node("starling_transformpy") # start node then create tf, then loop and publish
mark_pub = rospy.Publisher("marker_starling_pose",Marker,queue_size=10)
r = rospy.Rate(35) # 2.5hz 

def create_starling_tf():

    static_stampedtf = TransformStamped()
    static_stampedtf.header.stamp = rospy.Time.now()
    static_stampedtf.header.frame_id = "world"
    static_stampedtf.child_frame_id = "starlinglink"
    # the Vector (x-y-z coords) to transform by:
    static_stampedtf.transform.translation.x = float(-0.025)
    static_stampedtf.transform.translation.y = float(0.0)
    static_stampedtf.transform.translation.z = float(-0.5)

    quat = tf_conversions.transformations.quaternion_from_euler(-1.5708,0,1.5708)
    static_stampedtf.transform.rotation.x = quat[0]
    static_stampedtf.transform.rotation.y = quat[1]
    static_stampedtf.transform.rotation.z = quat[2]
    static_stampedtf.transform.rotation.w = quat[3]
    rospy.loginfo("created a tf transform for starling with paramaters -> 90* rotate and small shift")
    return static_stampedtf

mark = Marker()

def initmarkerdemo():

    mark.header = Header()
    mark.header.frame_id = "map"
    mark.header.stamp = rospy.Time.now()
    mark.type = Marker.CUBE
    mark.action = Marker.ADD

    mark.pose.position.x=0
    mark.pose.position.y=0
    mark.pose.position.z=0
    mark.pose.orientation.x=0.0
    mark.pose.orientation.y=0.0
    mark.pose.orientation.z=0.0
    mark.pose.orientation.w=1.0

    mark.scale.x = 0.2
    mark.scale.y = 0.2
    mark.scale.z = 0.2

    mark.color.r = 1.0
    mark.color.g = 0.0
    mark.color.b = 0.25
    mark.color.a = 0.80 # alpha/transparency

    mark_pub.publish(mark)


broadcaster = tf2_ros.StaticTransformBroadcaster()
tf_buffer = tf2_ros.Buffer(rospy.Duration(120.0))
tf_listener = tf2_ros.TransformListener(tf_buffer)

def pose_sender(data:PoseStamped):
    transformed = tf_buffer.lookup_transform("world",data.header.frame_id,data.header.stamp,rospy.Duration(1.0))

    transformpose = tf2_geometry_msgs.do_transform_pose(data,transformed)
    rospy.loginfo("publishing a changed transform from map -> world [QVIO/POSE]")
    broadcaster.sendTransform(transformpose)

def update_demo_marker(data:PoseStamped):
    mark.pose.position = data.pose.position
    mark.header.frame_id = data.header.frame_id
    mark.header.stamp = rospy.Time.now()
    mark.pose.orientation = data.pose.orientation

    rospy.loginfo("published a marker based on the pose for the starling to rviz")
    mark_pub.publish(mark)

    r.sleep()





static_stamp = create_starling_tf()
if __name__ == "__main__":
    # rospy.Subscriber("/mavros/local_position/pose",PoseStamped,pose_sender)
    rospy.Subscriber("/mavros/local_position/pose",PoseStamped,update_demo_marker)
    rospy.spin()