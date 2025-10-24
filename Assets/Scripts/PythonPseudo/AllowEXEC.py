#!/usr/bin/env python
import rospy
from std_msgs.msg import String

def main():
    # Initialize the ROS node
    rospy.init_node('Allow_execution_pub', anonymous=True)    
    # Create a publisher for the /swarm_exec/ topic
    pub = rospy.Publisher('/swarm_exec/', String, queue_size=10)
    rospy.loginfo("Press '1' or 'spacebar' to publish 'EXEC' to /swarm_exec/. Press Ctrl+C to exit.")
    try:
        while not rospy.is_shutdown():
            user_input = input("Enter input: ").strip()
            if user_input == '1' or user_input == '':
                # Publish "EXEC" to the topic
                pub.publish("EXEC")
                rospy.loginfo("Published: EXEC")
    except rospy.ROSInterruptException:
        pass
    except KeyboardInterrupt:
        rospy.loginfo("Shutting down.")
        
if __name__ == '__main__':
    main()