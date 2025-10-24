// #include <ros/ros.h>
// #include <tf2_ros/transform_listener.h>
// #include <tf2_ros/transform_broadcaster.h>
// #include <tf2_ros/static_transform_broadcaster.h>
// #include <geometry_msgs/TransformStamped.h>
// #include <geometry_msgs/PoseStamped.h>
// #include <geometry_msgs/Quaternion.h>
// #include <geometry_msgs/Pose.h>
// #include <geometry_msgs/Twist.h>
// #include <nav_msgs/Odometry.h>
// #include <sensor_msgs/PointCloud2.h>
// #include <ros/console.h>
// void ToF_IMU_static_broadcaster(void) {

//     // SETUP ////////////////////////////////////////////////////////////////////////////////
//     static tf2_ros::StaticTransformBroadcaster static_broadcaster;
//     geometry_msgs::TransformStamped static_transformStamped;

//     // HEADER TIMESTAMP AND TF FRAMES ///////////////////////////////////////////////////////
//     static_transformStamped.header.stamp.sec = 0;
//     static_transformStamped.header.stamp.nsec = 0;
//     // world is ToF frame we start with
//     static_transformStamped.header.frame_id = "world"; // imu_apps 
//     static_transformStamped.child_frame_id = "IMU_Frame"; 
//     // CAN BE ANYTHING; I USED BASE_LINK

//     // TRANSLATION; NO TRANSLATION //////////////////////////////////////////////////////////
//     static_transformStamped.transform.translation.x = 0;
//     static_transformStamped.transform.translation.y = 0;
//     static_transformStamped.transform.translation.z = 0;
    
//     // ORIENTATION //////////////////////////////////////////////////////////////////////////
//     // See ModalAI VOXL extrinsics for more information on the relationship
//     // between the ToF and the VIO coordinate frames. Essentially, the yaw axes are offset
//     tf2::Quaternion quat; // convert imu_apps <- ToF
//     quat.setRPY(0,0,3.14);
//     //          X Y Z   
//     // 45* X-AXIS, Z-AXIS 90* OR 180*, Y-AXIS UNTOUCHED

//     // quat.setRPY(0,-0.785398/,-1.5708);
//     // Starling 2 voxl 2 offset was read as :
//     // "parent": "imu_apps",
//     // 			"child":  "tracking",
//     // 			"T_child_wrt_parent": [0.0229, 0.006, 0.023],
//     // 			"RPY_parent_to_child":    [0, 45, 90]
//     // default was [0,90,90] = 180* change
//     // so here 45+90, 135*
//     // so new yaw offset is set to 45, 90 in radians
//     // quat.setRPY(0,-0.785398,1.5708);


//     quat.normalize();
//     static_transformStamped.transform.rotation.x = quat.x();
//     static_transformStamped.transform.rotation.y = quat.y();
//     static_transformStamped.transform.rotation.z = quat.z();
//     static_transformStamped.transform.rotation.w = quat.w();

//     // SEND //////////////////////////////////////////////////////////////////////////////////
//     static_broadcaster.sendTransform(static_transformStamped);
// }


// void poseCallback(const nav_msgs::Odometry::ConstPtr& msg) {

//     // RETRIEVE POSE DATA ///////////////////////////////////////////////////////////////////
//     float x = msg->pose.pose.position.x;
//     float y = msg->pose.pose.position.y;
//     float z = msg->pose.pose.position.z;
//     float x_o = msg->pose.pose.orientation.x;
//     float y_o = msg->pose.pose.orientation.y;
//     float z_o = msg->pose.pose.orientation.z;
//     float w_o = msg->pose.pose.orientation.w;

//     // TRANSFORM HANDLERS ////////////////////////////////////////////////////////////////////
//     static tf2_ros::TransformBroadcaster br;
//     geometry_msgs::TransformStamped transform_rotation;
//     geometry_msgs::TransformStamped transform_translation;

//     // ROTATION //////////////////////////////////////////////////////////////////////////////
//     tf2::Quaternion q(-1.0 * x_o, -1.0 * y_o, -1.0 * z_o, 1.0 * w_o);

//     // SEND TRANSFORMS ////////////////////////////////////////////////////////////////////////
//     // ROTATION
//     transform_rotation.header.stamp = msg->header.stamp;
//     transform_rotation.header.frame_id = "IMU_Frame";
//     transform_rotation.child_frame_id = "Inter_Frame";
//     transform_rotation.transform.translation.x = 0 * x;
//     transform_rotation.transform.translation.y = 0 * y;
//     transform_rotation.transform.translation.z = 0 * z;
//     transform_rotation.transform.rotation.x = q.x();
//     transform_rotation.transform.rotation.y = q.y();
//     transform_rotation.transform.rotation.z = q.z();
//     transform_rotation.transform.rotation.w = q.w();
//     br.sendTransform(transform_rotation);

//     // TRANSLATION
//     transform_translation.header.stamp = msg->header.stamp;
//     transform_translation.header.frame_id = "Inter_Frame";
//     transform_translation.child_frame_id = "Map_Frame";
//     transform_translation.transform.translation.x = -1.0 * x;
//     transform_translation.transform.translation.y = -1.0 * y;
//     transform_translation.transform.translation.z = -1.0 * z;
//     transform_translation.transform.rotation.x = 0;
//     transform_translation.transform.rotation.y = 0;
//     transform_translation.transform.rotation.z = 0;
//     transform_translation.transform.rotation.w = 1;
//     br.sendTransform(transform_translation);

// }

// void map_NED_static_broadcaster(void) {

//     // SETUP ////////////////////////////////////////////////////////////////////////////////
//     static tf2_ros::StaticTransformBroadcaster static_broadcaster;
//     geometry_msgs::TransformStamped static_transformStamped_NED;

//     // HEADER TIMESTAMP AND TF FRAMES ///////////////////////////////////////////////////////
//     static_transformStamped_NED.header.stamp.sec = 0;
//     static_transformStamped_NED.header.stamp.nsec = 0;
//     static_transformStamped_NED.header.frame_id = "Map_Frame";
//     static_transformStamped_NED.child_frame_id ="NED";

//     // TRANSLATION; NO TRANSLATION //////////////////////////////////////////////////////////
//     static_transformStamped_NED.transform.translation.x = 0;
//     static_transformStamped_NED.transform.translation.y = 0;
//     static_transformStamped_NED.transform.translation.z = 0;
    
//     // ORIENTATION //////////////////////////////////////////////////////////////////////////
//     static_transformStamped_NED.transform.rotation.x = 0.0;
//     static_transformStamped_NED.transform.rotation.y = 0.5;
//     static_transformStamped_NED.transform.rotation.z = 0.5;
//     static_transformStamped_NED.transform.rotation.w = 0.5;

//     // SEND //////////////////////////////////////////////////////////////////////////////////
//     static_broadcaster.sendTransform(static_transformStamped_NED);
// }

// class pc_subscribe_and_publish {
//     public:
//         pc_subscribe_and_publish() {

//             // TOPIC WE ARE SUBSCRIBING TO //////////////////////////////////////////////////////////
//             sub = node.subscribe("/tof_pc", 10, &pc_subscribe_and_publish::pc_callback, this);

//             // TOPIC WE ARE PUBLISHING //////////////////////////////////////////////////////////////
//             pub = node.advertise<sensor_msgs::PointCloud2>("starling_out_cloud", 100);

//         }
//         void pc_callback(const sensor_msgs::PointCloud2ConstPtr& msg) {

//             // KEEP ALL DATA THE SAME, ONLY CHANGE TIMESTAMP ////////////////////////////////////////
//             sensor_msgs::PointCloud2 msg_out;
//             msg_out.header = std_msgs::Header();
//             msg_out.header.frame_id ="NED";
//             msg_out.header.stamp = msg->header.stamp;
//             msg_out.height = msg->height;
//             msg_out.width = msg->width;
//             msg_out.fields = msg->fields;
//             msg_out.is_bigendian = msg->is_bigendian;
//             msg_out.point_step = msg->point_step;
//             msg_out.row_step = msg->row_step;
//             msg_out.data = msg->data;
//             msg_out.is_dense = msg->is_dense;
//             pub.publish(msg_out);
//         }
//     private:
//         ros::NodeHandle node;
//         ros::Publisher pub;
//         ros::Subscriber sub;
// };


// int main(int argc, char** argv) {

//     // SETUP ////////////////////////////////////////////////////////////////////////////////
//     ros::init(argc, argv, "tof_tf_broadcaster");
//     ros::NodeHandle node;

//     // BASE LINK TF BROADCASTER /////////////////////////////////////////////////////////////
//     ros::Subscriber sub = node.subscribe("/qvio/odometry", 10, &poseCallback);

//     // SENSOR FRAME TF BROADCASTER //////////////////////////////////////////////////////////
//     map_NED_static_broadcaster();
//     ToF_IMU_static_broadcaster();

//     // PC2 SUBSCRIBER/PUBLISHER /////////////////////////////////////////////////////////////
//     pc_subscribe_and_publish sapobject; // subscribes/publish automatically, names chosen are: "star_map" for tf, "starling_out_cloud" for the outgoing cloud
//     ROS_INFO("Starling transform node active");
//     // RUN
//     ros::spin();
//     return 0;

// }



#include <ros/ros.h>
#include <tf2_ros/transform_listener.h>
#include <tf2_ros/transform_broadcaster.h>
#include <tf2_ros/static_transform_broadcaster.h>
#include <geometry_msgs/TransformStamped.h>
#include <geometry_msgs/PoseStamped.h>
#include <geometry_msgs/Quaternion.h>
#include <geometry_msgs/Pose.h>
#include <geometry_msgs/Twist.h>
#include <nav_msgs/Odometry.h>
#include <sensor_msgs/PointCloud2.h>
#include <ros/console.h>
#include <tf2/LinearMath/Quaternion.h>

void ToF_IMU_static_broadcaster(void) {
    static tf2_ros::StaticTransformBroadcaster static_broadcaster;
    geometry_msgs::TransformStamped static_transformStamped;

    static_transformStamped.header.stamp.sec = 0;
    static_transformStamped.header.stamp.nsec = 0;
    static_transformStamped.header.frame_id = "world"; 
    static_transformStamped.child_frame_id = "IMU_Frame";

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
    transform_rotation.header.frame_id = "IMU_Frame"; // imu frame
    transform_rotation.child_frame_id = "Inter_Frame";
    transform_rotation.transform.translation.x = 0;
    transform_rotation.transform.translation.y = 0;
    transform_rotation.transform.translation.z = 0;
    transform_rotation.transform.rotation.x = q.x();
    transform_rotation.transform.rotation.y = q.y();
    transform_rotation.transform.rotation.z = q.z();
    transform_rotation.transform.rotation.w = q.w();
    br.sendTransform(transform_rotation);

    transform_translation.header.stamp = msg->header.stamp;
    transform_translation.header.frame_id = "Inter_Frame";
    transform_translation.child_frame_id = "Map_Frame";
    transform_translation.transform.translation.x = x;
    transform_translation.transform.translation.y = y;
    transform_translation.transform.translation.z = -z; // Inverted Z translation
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
    static_transformStamped_NED.header.frame_id = "Map_Frame";
    static_transformStamped_NED.child_frame_id = "NED";

    static_transformStamped_NED.transform.translation.x = 0;
    static_transformStamped_NED.transform.translation.y = 0;
    static_transformStamped_NED.transform.translation.z = 0;

    tf2::Quaternion quat;
    quat.setRPY(M_PI, 0, M_PI / 2);  // Adjust rotation to match NED frame
    quat.normalize();
    static_transformStamped_NED.transform.rotation.x = quat.x();
    static_transformStamped_NED.transform.rotation.y = quat.y();
    static_transformStamped_NED.transform.rotation.z = quat.z();
    static_transformStamped_NED.transform.rotation.w = quat.w();

    static_broadcaster.sendTransform(static_transformStamped_NED);
}

class pc_subscribe_and_publish {
public:
    pc_subscribe_and_publish() {
        sub = node.subscribe("/voxl_mapper_aligned_ptcloud", 10, &pc_subscribe_and_publish::pc_callback, this);
        pub = node.advertise<sensor_msgs::PointCloud2>("starling_out_cloud", 100);
    }
    void pc_callback(const sensor_msgs::PointCloud2ConstPtr& msg) {
        sensor_msgs::PointCloud2 msg_out;
        msg_out.header = std_msgs::Header();
        msg_out.header.frame_id = "NED";
        msg_out.header.stamp = msg->header.stamp;
        msg_out.height = msg->height;
        msg_out.width = msg->width;
        msg_out.fields = msg->fields;
        msg_out.is_bigendian = msg->is_bigendian;
        msg_out.point_step = msg->point_step;
        msg_out.row_step = msg->row_step;
        msg_out.data = msg->data;
        msg_out.is_dense = msg->is_dense;
        pub.publish(msg_out);
    }
private:
    ros::NodeHandle node;
    ros::Publisher pub;
    ros::Subscriber sub;
};

int main(int argc, char** argv) {
    ros::init(argc, argv, "tof_tf_broadcaster");
    ros::NodeHandle node;

    ros::Subscriber sub = node.subscribe("/uav1/qvio/odometry", 10, &poseCallback);

    map_NED_static_broadcaster();
    ToF_IMU_static_broadcaster();

    pc_subscribe_and_publish sapobject;
    ROS_INFO("Starling transform node active 44");
    ros::spin();
    return 0;
}