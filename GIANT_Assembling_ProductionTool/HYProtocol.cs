using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;

internal static class Generic_Protocol
{
	public enum SensorState
	{
		MagnetBit = 0x04,
		I2CAckBit = 0x02
	}
    /*
	public enum ID
	{
		//DJI free CANFD ID
		DJI_JOIN_REQ = 0x701,
		RD_STATE = 0x7A0,
		DFU_REQ = 0x7A1,
		SHIFT = 0x7A2,
		ADJ_REQ = 0x7A3,
		ADJ_RSP = 0x7A3,
		TRP_REQ = 0x7A4,
		TRP_RSP = 0x7A5
	}
	*/
    public enum ID
    {
        GIANT_GEN_CAN_RD_REQ_HW = 0x428,
        GIANT_GEN_CAN_RD_REQ_SN = 0x528,
        GIANT_GEN_CAN_RD_RSP_HW = 0x511,
        GIANT_GEN_CAN_RD_RSP_SN_1 = 0x513,
        GIANT_GEN_CAN_RD_RSP_SN_2 = 0x514,

        //Free CANFD ID : 0x630-0x639 for GIANT
        //DJI_JOIN_REQ = 0x701,  //原本方法
        GIANT_GEN_CAN_RD_STATE_ID = 0x630,
        GIANT_GEN_CAN_RD_DFU_ID = 0x631,
        GIANT_GEN_CAN_RD_SHIFTING_ID = 0x632,
        GIANT_GEN_CAN_RD_ADJ_REQ_ID = 0x633,
        //ADJ_RSP = 0x7A3,  //原本方法
        GIANT_GEN_CAN_TRP_CMD_REQ_ID = 0x634,
        GIANT_GEN_CAN_TRP_CMD_RSP_ID = 0x635,
       
    };

    public static readonly byte[] production_key = new byte[16] { 0X46, 0X39, 0XB6, 0XAD, 0XB3, 0X54, 0X4C, 0X03, 0XBE, 0XC5, 0X9C, 0X87, 0X9C, 0XF0, 0XF9, 0X08 };

	// Test Request
	public static readonly Byte[] TEST_REQ_GAPS = new Byte[] { 0x04 };
	public static readonly Byte[] TEST_REQ_POSITIONS = new Byte[] { 0x06 };

	// Test Rsp
	public const int TEST_RSP_GAPS = 0x05;
	public const int TEST_RSP_POSITIONS = 0x07;


	//TRP REQ
	public static readonly Byte[] ENABLE_TRP_CMD = new Byte[] { 0x00, 0x54, 0x52, 0x50 }; //Byte 0: 0x00 => CAN_TRP_REQ_ENABLED
	public static readonly Byte[] TRP_REQ_MAC_ADDR = new Byte[] { 0x01 };                 //Byte 0: 0x01 => CAN_TRP_REQ_READ_ADDR
	public static readonly Byte[] TRP_SET_DEFAULT_OFFSET_AT_IDX5 = new Byte[] { 0x02 };   //Byte 0: 0x02 => CAN_TRP_REQ_SET_OFFSET
	public static Byte[] TRP_SET_SPEED(int speed)                                         //Byte 0: 0x03 => CAN_TRP_REQ_SET_MAX_GEAR_IDX
	{
		Byte speedByte = Convert.ToByte(speed);
		return new Byte[] { 0x03, speedByte };
	}
	public static readonly Byte[] TRP_REQ_DETAIL_INFO = new Byte[] { 0x04 };              //Byte 0: 0x04 => CAN_TRP_REQ_READ_ENCODER_INFO
	public static readonly Byte[] TRP_REQ_SHIFT_INFO = new Byte[] { 0x05 };               //Byte 0: 0x05 => CAN_TRP_REQ_SHIFT_INFO

	public static Byte[] TRP_CUSTOMS_GAPS_ENABLE(int enabled)                             //Byte 0: 0x06 => CAN_TRP_REQ_CUSTOM_GAPS_ENABLE
	{
		Byte byte1 = Convert.ToByte(enabled);
		return new Byte[] { 0x06, byte1 };
	}

	public static Byte[] TRP_REQ_SET_GAP_VALUE(int idx, int newValue)                     //Byte 0: 0x07 => CAN_TRP_REQ_SET_GAP_VALUE
	{
		Byte byte1 = Convert.ToByte(idx);

		Byte byte2 = Convert.ToByte((newValue >> 8) & 0xFF);

		Byte byte3 = Convert.ToByte(newValue & 0xFF);

		return new Byte[] { 0x07, byte1, byte2, byte3 };
	}


	public static readonly Byte[] TRP_REQ_GET_ALL_GAPS = new Byte[] { 0x08 };            //Byte 0: 0x08 => CAN_TRP_REQ_GET_ALL_GAPS

	public static readonly Byte[] TRP_REQ_GET_STORE_GAPS = new Byte[] { 0x09 };          //Byte 0: 0x09 => CAN_TRP_REQ_STORE_GAPS

	public static readonly Byte[] TRP_REQ_GET_ALL_POSITIONS = new Byte[] { 0x0A };       //Byte 0: 0x0A => CAN_TRP_REQ_GET_ALL_POSITIONS
	public static readonly Byte[] TRP_REQ_PROD_AUTH_CHAP = new Byte[] { 0x10 };
	public static readonly Byte[] TRP_REQ_FW_VERSION = new Byte[] { 0x15 };
    public static readonly Byte[] CAN_RD_GET_BATT_INFO = new Byte[] { 0x17 };

    public static readonly Byte[] CAN_RD_SERIAL_NUM_SET = new Byte[] { 0x81 };
    


    public static Byte[] TEST_CUSTOM_OUTPUT(MoveDir dir, int period, int duty)           //Byte 0: 0x0B => CAN_TRP_REQ_CUSTOM_OUTPUT
	{
		//UP 080301
		//Down 080302

		Byte dirByte;
		if (dir == MoveDir.To_Bigger_Cog)
		{
			dirByte = 0x01;
		}
		else
		{
			dirByte = 0x02;
		}

		Byte dutyByte = Convert.ToByte(duty);
		Byte periodHiByte = Convert.ToByte((period >> 8) & 0xFF);
		Byte periodHLoByte = Convert.ToByte((period) & 0xFF);

		return new Byte[] { 0x0B, dirByte, dutyByte, periodHiByte, periodHLoByte };
	}

	public static Byte[] TEST_CUSTOM_OUTPUT_WITH_INFO(MoveDir dir, int period, int duty) //Byte 0: 0x0C => CAN_TRP_REQ_CUSTOM_OUTPUT_WITH_INFO
	{
		//UP 080301
		//Down 080302
		Byte dirByte;

		if (dir == MoveDir.To_Bigger_Cog)
		{
			dirByte = 0x01;
		}
		else
		{
			dirByte = 0x02;
		}

		Byte dutyByte = Convert.ToByte(duty);
		Byte periodHiByte = Convert.ToByte((period >> 8) & 0xFF);
		Byte periodHLoByte = Convert.ToByte((period) & 0xFF);

		return new Byte[] { 0x0C, dirByte, dutyByte, periodHiByte, periodHLoByte };
	}

	public static Byte[] TRP_REQ_SHIFT_TO_TARGET_POS(int position) //Byte 0: 0x0D => CAN_TRP_REQ_SHIFT_TO_TARGET_POS
	{
		//UP 080301
		//Down 080302


		Byte positionHiByte = Convert.ToByte((position >> 8) & 0xFF);
		Byte positionLoByte = Convert.ToByte((position) & 0xFF);

		return new Byte[] { 0x0D, positionHiByte, positionLoByte };
	}

	// TRP RSP
	public const int TRP_RSP_PROD_AUTH_RSP = 0x00;
	public const int TRP_RSP_TYPE_MAC_ADDR = 0x01;
	public const int TRP_RSP_TYPE_RD_INFO = 0x02;
	public const int TRP_RSP_TYPE_SET_GEAR_IDX = 0x03;       //x
	public const int TRP_RSP_TYPE_RD_NOTIFY_INFO = 0x04;
	public const int TRP_RSP_TYPE_SHIFT_INFO = 0x05;
	public const int TRP_RSP_CUSTOM_GAPS_ENABLE = 0x06;      //x
	public const int TRP_RSP_SET_GAP_VALUE = 0x07;           //x
	public const int TRP_RSP_GET_ALL_GAPS = 0x08;
	public const int TRP_RSP_STORE_GAPS = 0x09;              //x
	public const int TRP_RSP_GET_ALL_POSITIONS = 0x0A;
	public const int TRP_RSP_CUSTOM_OUTPUT = 0x0B;           //x
	public const int TRP_RSP_CUSTOM_OUTPUT_WITH_INFO = 0x0C;
	public const int TRP_RSP_INTERNAL_ERROR_CODE = 0x0D;     //x
	public const int TRP_RSP_PROD_STATE = 0x0E;
	public const int TRP_RSP_FW_VERSION = 0x0F;
    public const int TRP_RSP_BATT_INFO = 0x17;
    


    public static readonly Byte[] SHIFT_TO_BIGGER_COG = new Byte[] { 0x01, 0x02, 0x01 };  //0x796 => shift_inward_req
	public static readonly Byte[] SHIFT_TO_SMALLER_COG = new Byte[] { 0x01, 0x02, 0x02 }; //0x796 => shift_outward_req
																						  // enable adj (calibration)
	public static readonly Byte[] ENABLE_ADJ_CMD = new Byte[] { 0x02, 0x00, 0x01 };       //0x798 => calibration_enable_req

	public static readonly Byte[] ADJ_RESET_CMD = new Byte[] { 0x00 };
	// adj up
	public static readonly Byte[] ADJ_UP_CMD = new Byte[] { 0x02, 0x01, 0x01 };           //0x798 => calibration_inward_req
																						  // adj down
	public static readonly Byte[] ADJ_DWON_CMD = new Byte[] { 0x02, 0x01, 0x02 };         //0x798 => calibration_outward_req
																						  // adj confirm
	public static readonly Byte[] ADJ_CONFIRM_CMD = new Byte[] { 0x02, 0x02, 0x01 };      //0x798 => calibration_confirm_req
																						  // adj cancel
	public static readonly Byte[] ADJ_CANCEL_CMD = new Byte[] { 0x04 };

	// parsing model

	// DFU 0x79A
	public static readonly Byte[] ENABLE_DFU_CMD = new Byte[] { 0x04, 0x01, 0x00, 0x00, 0x00 };
	public static readonly Byte[] DISABLE_DFU_CMD = new Byte[] { 0x04, 0x02, 0x00, 0x00, 0x00 };

	public static string getMacAddr(byte[] data)
	{
		string addr = Convert.ToInt32(data[1]).ToString("X2") +
			Convert.ToInt32(data[2]).ToString("X2") +
			Convert.ToInt32(data[3]).ToString("X2") +
			Convert.ToInt32(data[4]).ToString("X2") +
			Convert.ToInt32(data[5]).ToString("X2") +
			Convert.ToInt32(data[6]).ToString("X2");
		Debug.WriteLine("Mac addr " + addr); // Mac address

		return addr;
	}


	public static int getDefaultOffset(byte[] data)
	{
		return (Convert.ToInt32(data[1]) << 8) + Convert.ToInt32(data[2]);
	}

	public static int getUserOffset(byte[] data)
	{
		return (Convert.ToInt32(data[3]) << 8) + Convert.ToInt32(data[4]);
	}

	public static int getEncoderCalValue(byte[] data)
	{
		return (Convert.ToInt32(data[5]) << 8) + Convert.ToInt32(data[6]);
	}

	public static int getEncoderState(byte[] data)
	{
		return Convert.ToInt32(data[7]);
	}

	public static int getShiftPeriod(byte[] data)
	{
		return (Convert.ToInt32(data[1]) << 8) + Convert.ToInt32(data[2]);
	}

	public static int getShiftCompletedGearIdx(byte[] data)
	{
		return Convert.ToInt32(data[3]);
	}


	public static int getGearIdx(byte[] data)
	{
		return data[4];
	}

	public static int getSensorState(byte[] data)
	{
		return (Convert.ToInt32(data[5])) & 0x06;
	}

	public static uint getFWVersion(byte[] data)
	{
		return (Convert.ToUInt32(data[1]) << 24) +
			(Convert.ToUInt32(data[2]) << 16) +
			(Convert.ToUInt32(data[3]) << 8) +
			(Convert.ToUInt32(data[4]) << 0);
	}

	public static int getGapTableNo(byte[] data)
	{
		return data[7];
	}

	public static bool getCalState(byte[] data)
	{
		return (data[6] & 0x01) == 0x01 ? true : false;
	}

	public static int getSpeed(byte[] data)
	{
		return data[3];
	}

	public static int getCustomoutputCostTime(byte[] data)
	{
		return (Convert.ToInt32(data[1]) << 8) + Convert.ToInt32(data[2]);
	}
	public static int getCustomoutputFrom(byte[] data)
	{
		return (Convert.ToInt32(data[3]) << 8) + Convert.ToInt32(data[4]);
	}

	public static int getCustomoutputTo(byte[] data)
	{
		return (Convert.ToInt32(data[5]) << 8) + Convert.ToInt32(data[6]);
	}

	public static int getCustomoutputToGearIdx(byte[] data)
	{
		return Convert.ToInt32(data[7]);
	}
}

