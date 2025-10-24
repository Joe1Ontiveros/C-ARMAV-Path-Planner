#! /usr/bin/env python


'''
    Creates a marker in Rviz of the SITL/HITL drone using MAVROS & MAVLINK

    Also useful for visualizing the starlings position relative to rviz/optitrack origin

'''
import rospy
from geometry_msgs.msg import PoseStamped,PoseArray,Vector3
from std_msgs.msg import String
from visualization_msgs.msg import Marker
from mavros_msgs.msg import State
from mavros_msgs.srv import CommandBool, CommandBoolRequest, SetMode, SetModeRequest

def setup_marker():
    global mark
    mark = Marker()
    mark.header.frame_id = "/map"
    mark.id = 0
    mark.header.stamp = 1.0
    mark.type = 1
    mark.action = 0 
    mark.scale.x = 0.5
    mark.scale.y = 0.5
    mark.scale.z = 0.5
    mark.color.r = 1.0
    mark.color.g = 0.0
    mark.color.b = 0.0
    mark.color.a = 1.0
    mark.pose.position.x =0.0
    mark.pose.position.y =0.0
    mark.pose.position.z =1.0
    mark.pose.orientation.x =0.0
    mark.pose.orientation.y =0.0
    mark.pose.orientation.z =0.0
    mark.pose.orientation.w =1.0
    return mark
current_state = State()
def state_cb(msg):
    global current_state
    current_state = msg
def setpose_callback(data):
    # re-allign the created marker position to the pose position
    mark.pose = data.pose
    # rospy.loginfo(f"updated pose of MAV to {data.pose} ")


if __name__ == "__main__":
    global mark
    mark = setup_marker()
    rospy.init_node("track_mav")
    rospy.loginfo("starting Rviz visualization of MAV ")
    rospy.Subscriber("/mavros/local_position/pose",PoseStamped,setpose_callback)
    publish_mark = rospy.Publisher("/mavscripts/mav_mark",Marker,queue_size=10)
    # publish_mark.publish(mark)
    rate = rospy.Rate(10)
    while not rospy.is_shutdown():
        publish_mark.publish(mark)
        rate.sleep()
        rospy.spin()
