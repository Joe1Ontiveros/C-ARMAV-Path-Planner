#include <ros/ros.h>
#include <tf2_ros/transform_listener.h>
#include <tf2_ros/transform_broadcaster.h>
#include <tf2_ros/static_transform_broadcaster.h>
#include <geometry_msgs/TransformStamped.h>
#include <nav_msgs/Odometry.h>
#include <sensor_msgs/PointCloud2.h>
#include <tf2/LinearMath/Quaternion.h>
#include <geometry_msgs/PoseStamped.h>

void ToF_IMU_static_broadcaster(void) {
    static tf2_ros::StaticTransformBroadcaster static_broadcaster;
    geometry_msgs::TransformStamped static_transformStamped;

    static_transformStamped.header.stamp.sec = 0;
    static_transformStamped.header.stamp.nsec = 0;
    static_transformStamped.header.frame_id = "world"; // default is world 
    static_transformStamped.child_frame_id = "base_link"; // baselink mavros

    static_transformStamped.transform.translation.x = 0.0407;
    static_transformStamped.transform.translation.y = -0.006;
    static_transformStamped.transform.translation.z = 0.0188; // Inverted Z translation

    tf2::Quaternion quat;
    quat.setRPY(0, 0, 0);  // No rotation
    quat.normalize();
    static_transformStamped.transform.rotation.x = quat.x();
    static_transformStamped.transform.rotation.y = quat.y();
    static_transformStamped.transform.rotation.z = quat.z();
    static_transformStamped.transform.rotation.w = quat.w();

    static_broadcaster.sendTransform(static_transformStamped);
}

void poseCallback(const nav_msgs::Odometry::ConstPtr& msg) {
    float x = msg->pose.pose.position.x;
    float y = msg->pose.pose.position.y;
    float z = msg->pose.pose.position.z;
    float x_o = msg->pose.pose.orientation.x;
    float y_o = msg->pose.pose.orientation.y;
    float z_o = msg->pose.pose.orientation.z;
    float w_o = msg->pose.pose.orientation.w;

    static tf2_ros::TransformBroadcaster br;
    geometry_msgs::TransformStamped transform_rotation;
    geometry_msgs::TransformStamped transform_translation;

    tf2::Quaternion q(x_o, y_o, z_o, w_o);

    transform_rotation.header.stamp = msg->header.stamp;
    transform_rotation.header.frame_id = "odom"; // imu frame -> odom in mavros
    transform_rotation.child_frame_id = "odom_ned"; // odom_ned
    transform_rotation.transform.translation.x = 0;
    transform_rotation.transform.translation.y = 0;
    transform_rotation.transform.translation.z = 0;
    transform_rotation.transform.rotation.x = q.x();
    transform_rotation.transform.rotation.y = q.y();
    transform_rotation.transform.rotation.z = q.z();
    transform_rotation.transform.rotation.w = q.w();
    br.sendTransform(transform_rotation);

    transform_translation.header.stamp = msg->header.stamp;
    transform_translation.header.frame_id = "odom_ned";
    transform_translation.child_frame_id = "map"; //mavros map frame
    transform_translation.transform.translation.x = x;
    transform_translation.transform.translation.y = y;
    transform_translation.transform.translation.z = z; // Inverted Z translation
    transform_translation.transform.rotation.x = 0;
    transform_translation.transform.rotation.y = 0;
    transform_translation.transform.rotation.z = 0;
    transform_translation.transform.rotation.w = 1;
    br.sendTransform(transform_translation);
}

void map_NED_static_broadcaster(void) {
    static tf2_ros::StaticTransformBroadcaster static_broadcaster;
    geometry_msgs::TransformStamped static_transformStamped_NED;

    static_transformStamped_NED.header.stamp.sec = 0;
    static_transformStamped_NED.header.stamp.nsec = 0;
    static_transformStamped_NED.header.frame_id = "map"; // map to map_ned in mavros
    static_transformStamped_NED.child_frame_id = "map_ned";

    static_transformStamped_NED.transform.translation.x = 0;
    static_transformStamped_NED.transform.translation.y = 0;
    static_transformStamped_NED.transform.translation.z = 0;

    tf2::Quaternion quat;
    quat.setRPY(0, 1.5708, 0);  // Adjust rotation to match NED frame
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

    transformStamped.transform.translation.x = msg->pose.position.x;
    transformStamped.transform.translation.y = msg->pose.position.y;
    transformStamped.transform.translation.z = msg->pose.position.z;

    transformStamped.transform.rotation.x = msg->pose.orientation.x;
    transformStamped.transform.rotation.y = msg->pose.orientation.y;
    transformStamped.transform.rotation.z = msg->pose.orientation.z;
    transformStamped.transform.rotation.w = msg->pose.orientation.w;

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
        sensor_msgs::PointCloud2 msg_out;
        msg_out.header.frame_id = "map";
        msg_out.header.stamp = msg->header.stamp;
        msg_out.height = msg->height;
        msg_out.width = msg->width;
        msg_out.fields = msg->fields;
        msg_out.is_bigendian = msg->is_bigendian;
        msg_out.point_step = msg->point_step;
        msg_out.row_step = msg->row_step;
        msg_out.data = msg->data;
        msg_out.is_dense = msg->is_dense;
        pub1.publish(msg_out);
    }

    void pc_callback2(const sensor_msgs::PointCloud2ConstPtr& msg) {
        sensor_msgs::PointCloud2 msg_out;
        msg_out.header.frame_id = "map";
        msg_out.header.stamp = msg->header.stamp;
        msg_out.height = msg->height;
        msg_out.width = msg->width;
        msg_out.fields = msg->fields;
        msg_out.is_bigendian = msg->is_bigendian;
        msg_out.point_step = msg->point_step;
        msg_out.row_step = msg->row_step;
        msg_out.data = msg->data;
        msg_out.is_dense = msg->is_dense;
        pub2.publish(msg_out);
    }

private:
    ros::NodeHandle node;
    ros::Publisher pub1;
    ros::Subscriber sub1;
    ros::Publisher pub2;
    ros::Subscriber sub2;
    ros::Subscriber sub3;
};

int main(int argc, char** argv) {
    ros::init(argc, argv, "tof_tf_broadcaster");
    ros::NodeHandle node;

    ToF_IMU_static_broadcaster();
    map_NED_static_broadcaster();

    ros::Subscriber sub1 = node.subscribe<geometry_msgs::PoseStamped>("/uav0/mavros/local_position/pose", 10, 
        boost::bind(&pose_tfcallback, _1, "MAV_1"));
    ros::Subscriber sub2 = node.subscribe<geometry_msgs::PoseStamped>("/uav1/mavros/local_position/pose", 10, 
        boost::bind(&pose_tfcallback, _1, "MAV_2"));
        ros::Subscriber sub3 = node.subscribe<geometry_msgs::PoseStamped>("/uav2/mavros/local_position/pose", 10,
        boost::bind(&pose_tfcallback, _1, "MAV_3"));
    pc_subscribe_and_publish sapobject;

    ROS_INFO("Starling and MAVROS transform node is active");
    ros::spin();
    return 0;
}
