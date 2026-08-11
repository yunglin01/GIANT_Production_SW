using System;
using System.Timers;
using System.Diagnostics;
using System.Threading;


public enum RDEvent
{
    MacAddr,
    InfoUpdated,
    DetailInfoUpdated,
    ShiftInfoUpdated,
    GapTableUpdated,
    StartConnecting,
    OnConnection,
    OnDisconnection,
    CustomoutputInfoUpdated,
    BoschTest,
    Read_IdentificationData,
    battery_info,
    Read_SN1,
    Read_SN2,
    Read_HW
}

public enum EncoderState
{
    MH = 0x08,
    ML = 0x10,
    MD = 0x20
}

public enum RDConnState
{
    Disconnected,
    Connecting,
    Connected
}

public enum MoveDir
{
    To_Bigger_Cog,
    To_Smaller_Cog
}

abstract class RD
{

    public RDModel model = new RDModel();


    public abstract void OnConnection();
    public abstract void OnDisconnection();
    public abstract void DoConnect(CAN_TYPE can_type);
    public abstract void Shift(MoveDir dir);
    public abstract void EnableAdj();
    public abstract void AdjDown();
    public abstract void AdjUp();
    public abstract void AdjSave();
    public abstract void AdjCancel();
    public abstract void AdjReset();
    public abstract void EnableTRPCmd();
    public abstract void RequestMacAddr();
    public abstract void SetDefaultOffsetAtIdx5();
    public abstract void RequestDetailInfo();
    public abstract void RequestShiftInfo();
    public abstract void SetSpeed(int speed);
    public abstract void CustomOutput(MoveDir dir, int period, int duty, bool infoEnabled);
    public abstract void RequestGaps();
    public abstract void RequestPositions();

}

public struct RDModel
{
    public uint FWVersion;
	public string FWVersion_string
    {
        get
        {
			byte b3 = (byte)((FWVersion >> 24) & 0xFF);
			byte b2 = (byte)((FWVersion >> 16) & 0xFF);
			byte b1 = (byte)((FWVersion >> 8) & 0xFF);
			byte b0 = (byte)(FWVersion & 0xFF);

            return $"{b3:D2}.{b2:D2}.{b1:D2}.{b0:D2}";
		}
    }
	public string macAddr;
    public int defaultOffset;
    public int userOffset;
    public int encoderCalValue;
    public int encoderCalValuePrevious;
    public int gearIdx;
    public int shiftPeriod;
    public int gapTableNo;
    public int sensorState;

    public int speed;
    public int encoderState;

    public byte[] setsn;
    public byte[] sethw;
    public byte[] rspsn;
    public byte[] rsphw;
    public string encoderStateStr
    {
        get
        {
            string ret = (encoderState & (int)EncoderState.MD) != 0 ? "MD" : "";
            ret += (encoderState & (int)EncoderState.MH) != 0 ? "MH" : "";
            ret += (encoderState & (int)EncoderState.ML) != 0 ? "ML" : "";
            return ret;
        }
    }
    public bool adjEnabled;

    public bool isUpdated;

    public int connectionCnt;
    public RDConnState connState;

    public int[] gaps;
    public int[] positions;
    public bool isPosChanged;


    // custom output
    public int customoutputFrom;
    public int customoutputTo;
    public int customoutputToGearIdx;
    public int customoutputFromToInterval;

    public byte batt_info_batt_level;
    public UInt16 batt_info_batt_raw;
    public Int16 batt_info_batt_adj_gain;
    public Int16 batt_info_batt_adj_offset;
    public double batt_info_batt_vol;
}



