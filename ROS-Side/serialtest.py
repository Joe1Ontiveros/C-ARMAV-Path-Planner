import serial
# test for HITL usb port to see if bytes are sent (working)
try:
    ser= serial.Serial('/dev/ttyUSB0',115200,timeout=1)
    print("Serial port /dev/ttyUSB0 is open")
    ser.close()
except serial.SerialException as e:
    print(f"Error opening serial port {e}")
