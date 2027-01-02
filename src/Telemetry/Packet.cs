using System;

partial class Apex
{
    // Byte offsets in the 324-byte FH6 Car Dash packet.
    static class Packet
    {
        public const int Length = 324;

        public const int IsDriving = 0,
            Timestamp = 4;
        public const int MaxRpm = 8,
            IdleRpm = 12,
            Rpm = 16;

        // Three floats each: X, Y, Z
        public const int LateralAccel = 20,
            VerticalAccel = 24;
        public const int VelocityX = 32,
            VerticalVelocity = 36;
        public const int AngularVelocityX = 44,
            YawRate = 48;
        public const int Yaw = 56;

        // Four values each, one per wheel. Add one of the wheel offsets below.
        public const int SuspensionTravel = 68,
            SlipRatio = 84,
            WheelSpeed = 100,
            RumbleStrip = 116;
        public const int PuddleDepth = 132,
            SurfaceRumble = 148,
            SlipAngle = 164,
            CombinedSlip = 180;
        public const int TravelMeters = 196,
            TireTemp = 268;
        public const int FrontRight = 4,
            RearLeft = 8,
            RearRight = 12;

        public const int CarId = 212,
            CarClass = 216,
            PerformanceIndex = 220,
            Drivetrain = 224,
            Cylinders = 228;
        public const int PositionX = 244,
            PositionY = 248,
            PositionZ = 252;
        public const int Speed = 256,
            Power = 260,
            Torque = 264,
            Boost = 284,
            Fuel = 288,
            Distance = 292;
        public const int BestLap = 296,
            LastLap = 300,
            CurrentLap = 304,
            RaceTime = 308,
            LapNumber = 312,
            RacePosition = 314;

        // Single bytes
        public const int Throttle = 315,
            Brake = 316,
            Clutch = 317,
            Handbrake = 318,
            Gear = 319,
            Steer = 320;
        public const int DrivingLine = 321,
            AiBrakeDifference = 322;
    }

    // Values of Packet.Drivetrain
    const int FrontWheelDrive = 0,
        RearWheelDrive = 1,
        AllWheelDrive = 2;

    static float ReadFloat(byte[] p, int i)
    {
        return BitConverter.ToSingle(p, i);
    }

    // Average absolute value of the left and right wheel, starting at the left wheel's offset.
    static double AxleMean(byte[] p, int i)
    {
        return (Math.Abs(ReadFloat(p, i)) + Math.Abs(ReadFloat(p, i + 4))) * .5;
    }
}
