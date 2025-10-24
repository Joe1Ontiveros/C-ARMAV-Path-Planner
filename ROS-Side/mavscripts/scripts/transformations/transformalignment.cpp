#include <ros/ros.h>
#include <tf/transform_broadcaster.h>
// a constant transform applied to the Starling TF-tree to align it to the world
// the starling has a frame Z-axis that is Z-down, but Rviz expects Z-Up
// transform is applied :

// ensure this runs in parellel with any MAVROS scripts

int main(int argc,char** argv){
    ros::init(argc,argv,"starling_transform");
    ros::NodeHandle N;

    ros::Rate r(100);

    tf::TransformBroadcaster broadcaster;
    // static definition (fallback)    
    tf::Quaternion Rotation = tf::Quaternion(0,0,180,1); // params: yaw (Xrotate) Yrotate and Zrotate (W scalar/effect amnt ) 
    // rotation rotates vector by z-axis 180 degrees (negative to positive )
    tf::Vector3 VectorSpace = tf::Vector3(0.025,0.0,0.1); // adjust z-axis to be slightly above and the x into the middle of starling

    while(N.ok()){
        broadcaster.sendTransform(
            tf::StampedTransform(
                tf::Transform(Rotation,VectorSpace), // the transform with above defined vectors
                ros::Time::now(), // rostime 
                "world","starling_link")); // name/parent/child of tf-tree
        r.sleep(); // sleep for rospy rate
    }

}
