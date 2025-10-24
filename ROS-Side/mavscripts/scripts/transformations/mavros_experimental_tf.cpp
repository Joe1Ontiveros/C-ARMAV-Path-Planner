#include <ros/ros.h>
#include <tf2_ros/transform_listener.h>
#include <tf2_ros/transform_broadcaster.h>
#include <tf2_ros/static_transform_broadcaster.h>
#include <geometry_msgs/TransformStamped.h>
#include <nav_msgs/Odometry.h>
#include <sensor_msgs/PointCloud2.h>
#include <tf2/LinearMath/Quaternion.h>
#include <geometry_msgs/PoseStamped.h>
#include <pcl_ros/point_cloud.h>
#include <pcl/point_types.h>
#include <pcl/common/transforms.h>
#include <pcl_conversions/pcl_conversions.h>
#include <Eigen/Dense>
bool test_exp = true;
bool mav1_init = false;
geometry_msgs::Point mav_april_offset;

void ToF_IMU_static_broadcaster(void) {
    static tf2_ros::StaticTransformBroadcaster static_broadcaster;
    geometry_msgs::TransformStamped static_transformStamped;

    static_transformStamped.header.stamp.sec = 0;
    static_transformStamped.header.stamp.nsec = 0;
    static_transformStamped.header.frame_id = "world"; // ToF frame
    static_transformStamped.child_frame_id = "base_link"; // IMU frame

    static_transformStamped.transform.translation.x = 0.068;
    static_transformStamped.transform.translation.y = -0.0116;
    static_transformStamped.transform.translation.z = -0.0168;

    tf2::Quaternion quat;
    quat.setRPY(0, M_PI / 2, M_PI);  // 90 degrees pitch and 180 degrees yaw
    quat.normalize();
    static_transformStamped.transform.rotation.x = quat.x();
    static_transformStamped.transform.rotation.y = quat.y();
    static_transformStamped.transform.rotation.z = quat.z();
    static_transformStamped.transform.rotation.w = quat.w();

    static_broadcaster.sendTransform(static_transformStamped);
}

void map_NED_static_broadcaster(void) {
    static tf2_ros::StaticTransformBroadcaster static_broadcaster;
    geometry_msgs::TransformStamped static_transformStamped_NED;

    static_transformStamped_NED.header.stamp.sec = 0;
    static_transformStamped_NED.header.stamp.nsec = 0;
    static_transformStamped_NED.header.frame_id = "map"; // map frame
    static_transformStamped_NED.child_frame_id = "map_ned"; // NED frame

    static_transformStamped_NED.transform.translation.x = 0;
    static_transformStamped_NED.transform.translation.y = 0;
    static_transformStamped_NED.transform.translation.z = 0;

    tf2::Quaternion quat;
    quat.setRPY(0, M_PI / 2, 0);  // Adjust rotation to match NED frame
    quat.normalize();
    static_transformStamped_NED.transform.rotation.x = quat.x();
    static_transformStamped_NED.transform.rotation.y = quat.y();
    static_transformStamped_NED.transform.rotation.z = quat.z();
    static_transformStamped_NED.transform.rotation.w = quat.w();

    static_broadcaster.sendTransform(static_transformStamped_NED);
}

void pose_tfcallback(const geometry_msgs::PoseStamped::ConstPtr& msg, const std::string& mav_frame) {
    static tf2_ros::TransformBroadcaster br;
    geometry_msgs::TransformStamped transformStamped;

    transformStamped.header.stamp = msg->header.stamp;
    transformStamped.header.frame_id = "map";
    transformStamped.child_frame_id = mav_frame;
    mav_april_offset.x = 0;
    mav_april_offset.y = 0;
    mav_april_offset.z = 0;

    // if (mav_frame == "APRIL") {
    //     ROS_WARN("April tag offset received");
    //     mav_april_offset = msg->pose.position;
    //     // mav1_init = true;
    // }

    transformStamped.transform.translation.x = msg->pose.position.x;
    transformStamped.transform.translation.y = msg->pose.position.y;
    transformStamped.transform.translation.z = msg->pose.position.z; // height is Z
    if(test_exp){
        transformStamped.transform.translation.x = 0;
        transformStamped.transform.translation.y = 0;
        transformStamped.transform.translation.z = .35; // height is Z
    
    }
    // PRINT:
    ROS_INFO("READ FROM {%s} -> x: %f, y: %f, z: %f", mav_frame ,msg->pose.position.x, msg->pose.position.y, msg->pose.position.z);

    // transformStamped.transform.translation.z = msg->pose.position.z + mav_april_offset.z;
    // msg
    // Validate quaternion
    tf2::Quaternion q(msg->pose.orientation.x, msg->pose.orientation.y, msg->pose.orientation.z, msg->pose.orientation.w);
    if (q.length2() < 1e-6) {
        q.setRPY(0, 0, 0);  // Yaw = 0 radians (facing east)
        q.normalize();
        // ROS_WARN("Invalid quaternion detected. Using default orientation facing east. );
    } else {
        q.normalize();
    }

    transformStamped.transform.rotation.x = q.x();
    transformStamped.transform.rotation.y = q.y();
    transformStamped.transform.rotation.z = q.z();
    transformStamped.transform.rotation.w = q.w();
    transformStamped.header.stamp = ros::Time::now();
    br.sendTransform(transformStamped);
}

class pc_subscribe_and_publish {
public:
    pc_subscribe_and_publish() {
        sub1 = node.subscribe("/uav1/tof_pc", 10, &pc_subscribe_and_publish::pc_callback1, this);
        pub1 = node.advertise<sensor_msgs::PointCloud2>("/uav1/starling_out_cloud", 100);
        sub2 = node.subscribe("/uav2/tof_pc", 10, &pc_subscribe_and_publish::pc_callback2, this);
        pub2 = node.advertise<sensor_msgs::PointCloud2>("/uav2/starling_out_cloud", 100);
    }

    void pc_callback1(const sensor_msgs::PointCloud2ConstPtr& msg) {
        processPointCloud(msg, pub1);
    }

    void pc_callback2(const sensor_msgs::PointCloud2ConstPtr& msg) {
        processPointCloud(msg, pub2);
    }

private:
    ros::NodeHandle node;
    ros::Publisher pub1;
    ros::Subscriber sub1;
    ros::Publisher pub2;
    ros::Subscriber sub2;

    void processPointCloud(const sensor_msgs::PointCloud2ConstPtr& msg, ros::Publisher& pub) {
        sensor_msgs::PointCloud2 msg_out;
        pcl::PointCloud<pcl::PointXYZ> cloud_in, cloud_out;

        pcl::fromROSMsg(*msg, cloud_in);

        Eigen::Matrix4f transform = Eigen::Matrix4f::Identity();
        float theta = M_PI / 2;
        transform(0, 0) = cos(theta);
        transform(0, 2) = sin(theta);
        transform(2, 0) = -sin(theta);
        transform(2, 2) = cos(theta);

        pcl::transformPointCloud(cloud_in, cloud_out, transform);
        pcl::toROSMsg(cloud_out, msg_out);

        msg_out.header.frame_id = "map";
        msg_out.header.stamp = msg->header.stamp;

        pub.publish(msg_out);
    }
};

int main(int argc, char** argv) {
    ros::init(argc, argv, "tof_tf_broadcaster");
    ros::NodeHandle node;
    // std::string apriltp = "/apriltag_config/mavros/local_position/april_offset";
    ToF_IMU_static_broadcaster();
    map_NED_static_broadcaster();

    ros::Subscriber sub1 = node.subscribe<geometry_msgs::PoseStamped>("/mavros_2/local_position/pose", 10, 
        boost::bind(&pose_tfcallback, _1, "MAV_1"));
    // ros::Subscriber sub2 = node.subscribe<geometry_msgs::PoseStamped>("/apriltag_config/mavros_2/local_position/april_offset", 10, 
    //     boost::bind(&pose_tfcallback, _1, "MAV_2"));
    // ros::Subscriber sub3 = node.subscribe<geometry_msgs::PoseStamped>("/apriltag_config/mavros/local_position/april_offset", 10, 
    //     boost::bind(&pose_tfcallback, _1, "APRIL"));

    pc_subscribe_and_publish sapobject;

    ROS_INFO("Starling and MAVROS transform node is active");
    ros::spin();
    return 0;
}