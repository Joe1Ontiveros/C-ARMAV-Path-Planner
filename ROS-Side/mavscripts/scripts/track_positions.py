#!/usr/bin/env python3

import rospy
from geometry_msgs.msg import PoseStamped
from std_msgs.msg import ColorRGBA
from visualization_msgs.msg import Marker, MarkerArray

# Global publishers for markers
qvio_marker_pub = None
mavros_marker_pub = None

def init_markers():
    global qvio_marker_pub, mavros_marker_pub

    # Initialize publishers
    qvio_marker_pub = rospy.Publisher("/qvio_marker", Marker, queue_size=10)
    mavros_marker_pub = rospy.Publisher("/mavros_marker", Marker, queue_size=10)

    # Initialize markers
    qvio_marker = Marker()
    qvio_marker.header.frame_id = "map"
    qvio_marker.id = 0
    qvio_marker.type = Marker.SPHERE
    qvio_marker.action = Marker.ADD
    qvio_marker.scale.x = qvio_marker.scale.y = qvio_marker.scale.z = 0.2
    qvio_marker.color = ColorRGBA(1, 0, 0, 1)  # Red color

    mavros_marker = Marker()
    mavros_marker.header.frame_id = "map"
    mavros_marker.id = 1
    mavros_marker.type = Marker.SPHERE
    mavros_marker.action = Marker.ADD
    mavros_marker.scale.x = mavros_marker.scale.y = mavros_marker.scale.z = 0.2
    mavros_marker.color = ColorRGBA(1, 1, 0, 1)  # Yellow color

    return qvio_marker, mavros_marker

def track_callback_qvio(msg: PoseStamped):
    rospy.loginfo(f"Rviz Recording QVIO pose: {msg.pose.position}")
    
    qvio_marker.header.stamp = rospy.Time.now()
    qvio_marker.pose = msg.pose
    qvio_marker_pub.publish(qvio_marker)

def track_callback_mavros(msg: PoseStamped):
    rospy.loginfo(f"Rviz Recording MAVROS pose: {msg.pose.position}")

    mavros_marker.header.stamp = rospy.Time.now()
    mavros_marker.pose = msg.pose
    mavros_marker_pub.publish(mavros_marker)

if __name__ == "__main__":
    rospy.init_node("tracking_pose_uav")
    
    qvio_marker, mavros_marker = init_markers()
    # [ WARN] [1725396076.312675100]: PositionTargetGlobal failed because no origin

    # Initialize subscribers
    rospy.Subscriber("/uav2/qvio/pose", PoseStamped, track_callback_qvio)
    rospy.Subscriber("/mavros_2/local_position/pose", PoseStamped, track_callback_mavros)
    
    rospy.spin()
