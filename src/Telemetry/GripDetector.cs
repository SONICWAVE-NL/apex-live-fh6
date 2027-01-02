using System;
using System.Collections.Generic;
using System.Linq;

partial class Apex
{
    // All slides of one kind in one corner phase, such as "Power oversteer · exit".
    class Episode
    {
        public string title;
        public int field,
            count,
            abrupt;
        public double seconds;
    }

    readonly Dictionary<string, Episode> incidents = new Dictionary<string, Episode>();
    string grip = "Waiting for motion"; // what the driver sees
    string candidate = ""; // slide seen in the latest packets, not yet confirmed
    string active = ""; // confirmed slide
    string activeLabel = ""; // confirmed slide with its corner phase

    // All durations are in milliseconds.
    double slideTime,
        stableTime,
        settleTime,
        sinceInput,
        liftTime;
    double priorSteer,
        priorGas,
        priorBrake;
    uint packetTime;
    bool hasPreviousPacket,
        roughStart;

    void EndGrip()
    {
        hasPreviousPacket = false;
        candidate = active = "";
        stableTime = slideTime = 0;
        grip = "Waiting for motion";
        sinceInput = liftTime = settleTime = 0;
    }

    // Returns true when the sample is suitable for the run statistics.
    bool DetectGrip(byte[] p, int drive)
    {
        double steer = (sbyte)p[Packet.Steer] / 127.0,
            gas = p[Packet.Throttle] / 255.0,
            brake = p[Packet.Brake] / 255.0;
        double dt = TrackInputs(BitConverter.ToUInt32(p, Packet.Timestamp), steer, gas, brake);

        string disturbance = Disturbance(p);
        if (disturbance != "")
        {
            settleTime = 220;
            candidate = active = "";
            slideTime = stableTime = 0;
            grip = disturbance;
            return false;
        }
        settleTime = Math.Max(0, settleTime - dt);
        if (settleTime > 0)
        {
            grip = "Settling";
            return false;
        }

        double yaw = Math.Abs(ReadFloat(p, Packet.YawRate));
        bool corner = Math.Abs(ReadFloat(p, Packet.LateralAccel)) > 3.5 || Math.Abs(steer) > .18 && yaw > .1;
        string state = ClassifySlide(p, drive, gas, brake, yaw, corner);
        if (state == "")
        {
            slideTime = 0;
            candidate = "";
            stableTime += dt;
            if (stableTime >= 350)
                active = "";
            double slip = Math.Max(AxleMean(p, Packet.SlipAngle), AxleMean(p, Packet.SlipAngle + Packet.RearLeft));
            grip = slip > .7 ? "Near grip limit" : "Stable";
            return true;
        }

        if (state != candidate)
        {
            candidate = state;
            slideTime = 0;
            roughStart = sinceInput > 0;
        }
        slideTime += dt;
        if (slideTime < 150)
        {
            grip = "Near limit  /  " + state;
            return false;
        }

        stableTime = 0;
        if (driftMode && state.Contains("oversteer") && slideTime >= 750)
            state = "Sustained drift";
        if (active != state)
        {
            string phase =
                brake > .15 || liftTime > 0 ? "entry"
                : corner ? (gas > .60 ? "exit" : "mid-corner")
                : "straight";
            StartIncident(state, phase, drive, ReadFloat(p, Packet.Speed) * 3.6, dt);
        }
        incidents[activeLabel].seconds += dt / 1000;
        grip = activeLabel;
        return !roughStart && !driftMode && state != "Four-wheel slide";
    }

    // Remembers abrupt pedal and steering changes. Returns the time since the previous packet.
    double TrackInputs(uint time, double steer, double gas, double brake)
    {
        double dt = hasPreviousPacket ? unchecked(time - packetTime) : 0;
        if (dt > 250)
        {
            EndGrip();
            dt = 0;
        }
        if (hasPreviousPacket && dt > 0)
        {
            if (gas - priorGas > .24 || brake - priorBrake > .28 || Math.Abs(steer - priorSteer) > .30)
                sinceInput = 400;
            if (priorGas - gas > .17)
                liftTime = 650;
        }
        packetTime = time;
        hasPreviousPacket = true;
        priorSteer = steer;
        priorBrake = brake;
        priorGas = gas;
        sinceInput = Math.Max(0, sinceInput - dt);
        liftTime = Math.Max(0, liftTime - dt);
        return dt;
    }

    // Anything that makes tire slip meaningless for tuning, or "" on normal road.
    static string Disturbance(byte[] p)
    {
        bool airborne = true,
            kerb = false;
        for (int i = 0; i < 4; i++)
        {
            int wheel = i * 4;
            airborne &= ReadFloat(p, Packet.SuspensionTravel + wheel) < .006;
            kerb |=
                BitConverter.ToInt32(p, Packet.RumbleStrip + wheel) != 0
                || ReadFloat(p, Packet.PuddleDepth + wheel) > .12;
        }
        // Require motion across a crest as well as unloaded suspension.
        airborne &=
            Math.Abs(ReadFloat(p, Packet.VerticalVelocity)) > 1.5 || Math.Abs(ReadFloat(p, Packet.VerticalAccel)) > 6;
        if (airborne)
            return "Unloaded suspension";
        if (kerb)
            return "Kerb or water";
        return p[Packet.Handbrake] > 30 ? "Handbrake" : "";
    }

    string ClassifySlide(byte[] p, int drive, double gas, double brake, double yaw, bool corner)
    {
        double front = AxleMean(p, Packet.SlipAngle),
            rear = AxleMean(p, Packet.SlipAngle + Packet.RearLeft);
        double frontSpin = AxleMean(p, Packet.SlipRatio),
            rearSpin = AxleMean(p, Packet.SlipRatio + Packet.RearLeft);
        bool wheelLocked = Enumerable.Range(0, 4).Any(i => Math.Abs(ReadFloat(p, Packet.WheelSpeed + i * 4)) < 2);

        if (brake > .55 && wheelLocked)
            return "Brake lock";
        if (front > .9 && rear > .9 && Math.Max(front, rear) < 1.32 * Math.Min(front, rear))
            return "Four-wheel slide";
        if (rear > .85 && rear > front * 1.22 && (corner || yaw > .25))
        {
            if (gas > .6 && drive != FrontWheelDrive)
                return "Power oversteer";
            return liftTime > 0 ? "Lift oversteer" : "Rear oversteer";
        }
        if (front > .85 && front > rear * 1.22 && corner)
        {
            if (brake > .2)
                return "Brake understeer";
            return gas > .65 && drive != RearWheelDrive ? "Power understeer" : "Front understeer";
        }
        if (gas > .55 && brake < .1)
        {
            if (drive != FrontWheelDrive && rearSpin > .95 && (drive == RearWheelDrive || rearSpin >= frontSpin))
                return "Rear wheelspin";
            if (drive != RearWheelDrive && frontSpin > .95)
                return "Front wheelspin";
        }
        double combined = Math.Max(
            AxleMean(p, Packet.CombinedSlip),
            AxleMean(p, Packet.CombinedSlip + Packet.RearLeft)
        );
        return combined > 1.18 ? "Grip loss" : "";
    }

    void StartIncident(string state, string phase, int drive, double speed, double dt)
    {
        active = state;
        activeLabel = state + " · " + phase;
        Episode record;
        if (!incidents.TryGetValue(activeLabel, out record))
        {
            record = new Episode { title = activeLabel, field = GripField(state, drive) };
            incidents.Add(activeLabel, record);
        }
        record.count++;
        if (roughStart)
            record.abrupt++;
        record.seconds += Math.Max(0, slideTime - dt) / 1000;
        LogEvent(activeLabel, speed, roughStart);
    }

    // The setting most likely to influence this kind of slide, or -1.
    static int GripField(string name, int drive)
    {
        if (name == "Rear wheelspin" || name == "Power oversteer")
            return drive == FrontWheelDrive ? Setting.RearAntiRoll : Setting.RearAccel;
        if (name == "Front wheelspin" || name == "Power understeer")
            return drive == RearWheelDrive ? Setting.FrontAntiRoll : Setting.FrontAccel;
        if (name == "Brake lock")
            return Setting.BrakePressure;
        if (name.Contains("understeer"))
            return Setting.FrontAntiRoll;
        if (name.Contains("oversteer"))
            return Setting.RearAntiRoll;
        return -1;
    }

    string EpisodeReport()
    {
        return String.Join(
            "\r\n",
            incidents
                .Values.OrderByDescending(x => x.seconds)
                .Select(x =>
                    Describe(x.title)
                    + "   "
                    + x.count
                    + " time(s) over "
                    + x.seconds.ToString("0.0")
                    + " seconds. Sudden inputs nearby: "
                    + x.abrupt
                )
        );
    }
}
