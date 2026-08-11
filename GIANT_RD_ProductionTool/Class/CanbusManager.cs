using System;
using Kvaser.CanLib;
using System.Diagnostics;
using System.ComponentModel;

public enum CanbusEvent
{
	BusOn,
	BusOff,
	BusError
}
public enum CAN_TYPE
{
	CAN_FD_500K,
	CAN_20_1M,
	CAN_20_500K,
	CAN_20_250K
}
public class CanbusManager
{
	public delegate void OnCanbusEventHandler(CanbusEvent evt);

	public delegate void OnReciveNewDataHandler(int handle, int id, byte[] newData, int dlc, int flag, long time);

	public event OnCanbusEventHandler eventHandler;

	public event OnReciveNewDataHandler cmdHandler;

	Canlib.canStatus status;

	private int handle = -1;
	private int channel = 0;

	//public bool Shifting = false;

	public CanbusManager()
	{

	}

	public void init(CAN_TYPE can_type)
	{
		Canlib.canStatus status;

		Canlib.canInitializeLibrary();

		int chanCount = 0;
		status = Canlib.canGetNumberOfChannels(out chanCount);

		if (chanCount < 0 || chanCount > 300)
		{
			Debug.WriteLine("ChannelCount = {0} but I don't believe it.\n", chanCount);
		}
		else
		{
			Debug.WriteLine("{0} channels.\n", chanCount);
		}

		//int i = 0;
		//Object obj;
		//for (i = 0; i < chanCount; i++)
		//{
		//    status = Canlib.canGetChannelData(i, Canlib.canCHANNELDATA_REMOTE_PROFILE_NAME, out obj);
		//    Debug.WriteLine(obj);

		//    status = Canlib.canGetChannelData(i, Canlib.canCHANNELDATA_REMOTE_HOST_NAME, out obj);
		//    Debug.WriteLine(obj);

		//    status = Canlib.canGetChannelData(i, Canlib.canCHANNEL_IS_OPEN, out obj);
		//    Debug.WriteLine(obj);

		//    status = Canlib.canGetChannelData(i, Canlib.canCHANNEL_IS_EXCLUSIVE, out obj);
		//    Debug.WriteLine(obj);
		//}
		if (can_type == CAN_TYPE.CAN_FD_500K)
		{
			handle = Canlib.canOpenChannel(channel, Canlib.canOPEN_CAN_FD | Canlib.canOPEN_ACCEPT_VIRTUAL);
		}
		else
		{
			handle = Canlib.canOpenChannel(channel, Canlib.canOPEN_ACCEPT_VIRTUAL);
		}

		if (handle < 0)
		{
			Debug.WriteLine("open channel fail");
			//return;
		}

		//status = Canlib.canSetBusParams(handle, Canlib.canBITRATE_250K, 0, 0, 0, 0, 0);

		switch (can_type)
		{
			case CAN_TYPE.CAN_FD_500K:
				{
					status = Canlib.canSetBusParams(handle, Canlib.canBITRATE_500K, 16, 63, 16, 16);
					status = Canlib.canSetBusParamsFd(handle, Canlib.canFD_BITRATE_2M_80P, 15, 4, 4);
					break;
				}
			case CAN_TYPE.CAN_20_1M:
				{
					status = Canlib.canSetBusParams(handle, Canlib.canBITRATE_1M, 0, 0, 0, 0);
					break;
				}
			case CAN_TYPE.CAN_20_500K:
				{
					status = Canlib.canSetBusParams(handle, Canlib.canBITRATE_500K, 11, 4, 4, 3);
					break;
				}
			case CAN_TYPE.CAN_20_250K:
				{
					status = Canlib.canSetBusParams(handle, Canlib.canBITRATE_250K, 11, 4, 4, 0);
					break;
				}
		}

		Debug.WriteLine("init {0}", status);
		Debug.WriteLine("handle {0}", handle);

		//Canlib.kvDeviceSetMode(handle, Canlib.kvDEVICE_MODE_INTERFACE);
		//Canlib.canSetDriverMode(handle, Canlib.canTRANSCEIVER_LINEMODE_NORMAL, Canlib.canTRANSCEIVER_RESNET_NA);
	}
	public void unInit()
	{
		status = Canlib.canClose(handle);
		handle = -1;
	}

	public Canlib.canStatus busOn()
	{
		Canlib.canStatus status = Canlib.canResetBus(handle);
		Debug.WriteLine("canResetBus status {0}", status);

		status = Canlib.canBusOn(handle);

		if (status == Canlib.canStatus.canOK)
		{

		}

		Debug.WriteLine("busOn status {0}", status);

		return status;
	}

	public void busOff()
	{
		status = Canlib.canBusOff(handle);
	}

	public void readCanBuff()
	{
		Canlib.canStatus status;
		int id;
		byte[] data = new byte[64];
		int dlc;
		int flags;
		long time;

		status = Canlib.canReadWait(handle, out id, data, out dlc, out flags, out time, 10);

		if (status == Canlib.canStatus.canOK)
		{
			//if ((flags & Canlib.canMSG_ERROR_FRAME) == Canlib.canMSG_ERROR_FRAME)
			if ((flags & Canlib.canMSG_ERROR_FRAME) != 0)
			{
				Debug.WriteLine("***ERROR FRAME RECEIVED*** 0x{0:X4}", flags);

				long flags2;
				Canlib.canReadStatus(handle, out flags2);
				Debug.WriteLine("canReadStatus 0x{0:X4}", flags2);

				if ((flags2 & Canlib.canSTAT_ERROR_PASSIVE) != 0)
				{
					Debug.WriteLine("canSTAT_ERROR_PASSIVE ");
					//Canlib.canResetBus(handle);
					//Canlib.canFlushReceiveQueue(handle);
					//Canlib.canFlushTransmitQueue(handle);
				}

				if ((flags2 & Canlib.canSTAT_BUS_OFF) != 0)
				{
					Debug.WriteLine("canSTAT_BUS_OFF ");
				}

				if ((flags2 & Canlib.canSTAT_ERROR_WARNING) != 0)
				{
					Debug.WriteLine("canSTAT_ERROR_WARNING ");
				}

				if ((flags2 & Canlib.canSTAT_ERROR_ACTIVE) != 0)
				{
					Debug.WriteLine("canSTAT_ERROR_ACTIVE ");
				}

				if ((flags2 & Canlib.canSTAT_TX_PENDING) != 0)
				{
					Debug.WriteLine("canSTAT_TX_PENDING ");
				}

				if ((flags2 & Canlib.canSTAT_RX_PENDING) != 0)
				{
					Debug.WriteLine("canSTAT_RX_PENDING ");
				}

				if ((flags2 & Canlib.canSTAT_TXERR) != 0)
				{
					Debug.WriteLine("canSTAT_TXERR ");
				}

				if ((flags2 & Canlib.canSTAT_RXERR) != 0)
				{
					Debug.WriteLine("canSTAT_RXERR ");
				}

				if ((flags2 & Canlib.canSTAT_HW_OVERRUN) != 0)
				{
					Debug.WriteLine("canSTAT_HW_OVERRUN ");
				}

				if ((flags2 & Canlib.canSTAT_SW_OVERRUN) != 0)
				{
					Debug.WriteLine("canSTAT_SW_OVERRUN ");
				}
				return;
			}
			string data_str = "";
			for (int i = 0; i < dlc; i++)
			{
				data_str += data[i].ToString("X2") + ", ";
			}

			Debug.WriteLine("readCanBuff : ID : 0x{0:X4}, DLC : 0x{1:X2}, data：" + data_str, id, dlc);
			cmdHandler(handle, id, data, dlc, flags, time);
		}
	}

	public Canlib.canStatus canWrite(int id, byte[] msg, int dlc, int flag)
	{
		return Canlib.canWrite(this.handle, id, msg, dlc, flag);
	}

	public bool canWrite(int id, byte[] msg)
	{
		//Canlib.canStatus status = Canlib.canWrite(this.handle, id, msg, msg.Length, 0);
		// canMSG_EXT
		//canMSG_STD OR canFDMSG_FDF OR canFDMSG_BRS;
		int can_MSG_flag = 0;
		string data_str = "";
		for (int i = 0; i < msg.Length; i++)
		{
			data_str += msg[i].ToString("X2") + ", ";
		}

		if (msg.Length > 8)
		{
			if ((msg.Length % 4) != 0) return false;
			can_MSG_flag |= Canlib.canFDMSG_FDF | Canlib.canFDMSG_BRS;
		}
		if (id >= 0x7FF)
		{
			can_MSG_flag |= Canlib.canMSG_EXT;
		}
		Debug.WriteLine("sendCanBuff : ID : 0x{0:X4}, DLC : 0x{1:X2}, flag : 0x{2:X}, data：" + data_str, id, msg.Length, can_MSG_flag);

		Canlib.canStatus status = Canlib.canWriteWait(handle, id, msg, msg.Length, can_MSG_flag, 100);

		if (status != Canlib.canStatus.canOK)
		{
			eventHandler(CanbusEvent.BusError);
		}

		return (status == Canlib.canStatus.canOK);
	}

    public bool canWrite_remote_frame(int id)
    {
        //Canlib.canStatus status = Canlib.canWrite(this.handle, id, msg, msg.Length, 0);
        // canMSG_EXT
        //canMSG_STD OR canFDMSG_FDF OR canFDMSG_BRS;
        int can_MSG_flag = 0;
    
        if (id >= 0x7FF)
        {
            can_MSG_flag |= Canlib.canMSG_EXT;
        }
        can_MSG_flag |= Canlib.canMSG_RTR;
		Debug.WriteLine("sendRemoteFrame : ID : 0x{0:X4}, flag : 0x{1:X}" , id, can_MSG_flag);

		Canlib.canStatus status = Canlib.canWriteWait(handle, id, null, 0, can_MSG_flag, 100);

        if (status != Canlib.canStatus.canOK)
        {
            eventHandler(CanbusEvent.BusError);
        }

        return (status == Canlib.canStatus.canOK);
    }
}