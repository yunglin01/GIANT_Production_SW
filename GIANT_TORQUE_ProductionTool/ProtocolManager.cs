using System;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Threading;
using System.Timers;
using System.Windows.Interop;
using System.Windows.Media.Media3D;
using static CanbusManager;


internal class ProtocolManager : RD
{
    private const int CONN_TIMEOUT_CNT = 400;
    private const int CAN_UPDATE_PERIOD_IN_MS = 5;

    private CanbusManager canManager = new CanbusManager();

    public delegate void OnRDEvent_Event_Handler(RDEvent evt);
    public event OnRDEvent_Event_Handler onRD_Event;

    //private System.Timers.Timer connectionTimer;
    private Thread connectionThread;

    private bool protuct_auth_requested = false;

    private bool first_read_data = true;

    private bool first_read_IdentificationData = true;

    private bool completed_read_IdentificationData = false;

    private Thread Time_Sync_Thread;

    public bool F_BikeCntrldManualModeFeat = false;
    public bool F_BikeCntrldAutoModeFeat = false;
    public bool F_EshiftOperationModeFeat = false;
    public bool F_CasRevBasedTrqRedFeat = false;

    public ushort est_shift_duration = 0;

    private byte[] auth_challenge_buff = new byte[16];
    private byte receivedPacketMask = 0b000; // bit0=包0, bit1=包1, bit2=包2
    private const byte ALL_PACKETS_RECEIVED = 0b111;

    // authChallengeTimer

    private System.Timers.Timer authChallengeTimer = null;
    private int authChallengeCount = 0;
    private const int MAX_AUTH_CHALLENGE = 6;
    private const double AUTH_CHALLENGE_INTERVAL_MS = 1500.0;
    private bool authChallengeInProgress = false;          // 防止重複啟動
    private bool authChallengeFailedHandled = false;       // 確保失敗只處理一次
    private volatile bool _shouldStopConnectionThread = false;  // volatile 確保多執行緒可見


    public string sensorStateStr
    {
        get
        {
            string ret = "";
            if ((model.sensorState & (int)Generic_Protocol.SensorState.MagnetBit) == 0)
            {
                ret = "MD";
            }
            else
            {
                ret = "MH or ML";
            }
            if ((model.sensorState & (int)Generic_Protocol.SensorState.I2CAckBit) == 0)
            {
                ret = ret + ", Ack";
            }
            else
            {
                ret = ret + ", NAck";
            }

            return ret;

        }
    }


    public ProtocolManager()
    {

        canManager.eventHandler += new CanbusManager.OnCanbusEventHandler(onCanbusEventHandler);
        canManager.cmdHandler += new CanbusManager.OnReciveNewDataHandler(CanCMDHandler);

        model.gaps = new int[11];
        model.positions = new int[12];
    }


    public override void DoConnect(CAN_TYPE can_type)
    {

        //if (model.connState != RDConnState.Disconnected)
        //{
        //    return;
        //}

        first_read_data = true;
        first_read_IdentificationData = true;
        completed_read_IdentificationData = false;

        model = new RDModel();
        model.sensorState = 0x02;
        model.gaps = new int[11];
        model.positions = new int[12];
        model.macAddr = "";
        model.setsn = new byte[16];
        model.sethw = new byte[3];
        model.rspsn = new byte[16];
        model.rsphw = new byte[3];
        est_shift_duration = 0;

        protuct_auth_requested = false;
        Array.Fill<byte>(auth_challenge_buff, 0x00);

        model.connState = RDConnState.Connecting;

        onRD_Event(RDEvent.StartConnecting);

        canManager.init(can_type);
        canManager.busOn();

        startConnectionThread();

        //啟動挑戰定時器
        StartProductionAuthChallengeTimer();

        Debug.WriteLine("DoConnect 完成，已重新啟動挑戰定時器，將發送 6 次挑戰");
    }

    public override void OnConnection()
    {
        Debug.WriteLine("OnConnection");

        Thread.Sleep(100);
        EnableTRPCmd();

        Thread.Sleep(100);
        RequestMacAddr();

        Thread.Sleep(100);
        RequestDetailInfo();

        Thread.Sleep(100);
        RequestFwVersion();
        //  Thread.Sleep(50);

        model.connState = RDConnState.Connected;

        onRD_Event(RDEvent.OnConnection);
    }

    public override void OnDisconnection()
    {
        _shouldStopConnectionThread = true;  // 通知 thread 停止

        authChallengeFailedHandled = false;

        model.connState = RDConnState.Disconnected;
        model.adjEnabled = false;
        canManager.busOff();

        canManager.unInit();

        //if (connectionTimer != null)
        //{

        //	connectionTimer.Stop();
        //}

        onRD_Event(RDEvent.OnDisconnection);

    }

    public override void AdjSave() //0x798
    {
        canManager.canWrite((int)Generic_Protocol.ID.GIANT_GEN_CAN_RD_ADJ_REQ_ID, Generic_Protocol.ADJ_CONFIRM_CMD);

    }

    public override void AdjCancel() //0x798
    {
        canManager.canWrite((int)Generic_Protocol.ID.GIANT_GEN_CAN_RD_ADJ_REQ_ID, Generic_Protocol.ADJ_CANCEL_CMD);

    }

    public override void AdjReset() //0x798
    {
        model.isPosChanged = true;
        canManager.canWrite((int)Generic_Protocol.ID.GIANT_GEN_CAN_RD_ADJ_REQ_ID, Generic_Protocol.ADJ_RESET_CMD);
    }

    public override void AdjDown() //0x798
    {
        model.isPosChanged = true;
        canManager.canWrite((int)Generic_Protocol.ID.GIANT_GEN_CAN_RD_ADJ_REQ_ID, Generic_Protocol.ADJ_DWON_CMD);
    }

    public override void AdjUp() //0x798
    {
        model.isPosChanged = true;
        canManager.canWrite((int)Generic_Protocol.ID.GIANT_GEN_CAN_RD_ADJ_REQ_ID, Generic_Protocol.ADJ_UP_CMD);
    }

    public override void EnableAdj() //0x798
    {
        model.adjEnabled = true;
        canManager.canWrite((int)Generic_Protocol.ID.GIANT_GEN_CAN_RD_ADJ_REQ_ID, Generic_Protocol.ENABLE_ADJ_CMD);
    }

    public override void EnableTRPCmd() //0x79C => Byte 0: 0x00
    {
        canManager.canWrite((int)Generic_Protocol.ID.GIANT_GEN_CAN_TRP_CMD_REQ_ID, Generic_Protocol.ENABLE_TRP_CMD);
    }

    public override void RequestMacAddr() //0x79C => Byte 0: 0x01
    {
        canManager.canWrite((int)Generic_Protocol.ID.GIANT_GEN_CAN_TRP_CMD_REQ_ID, Generic_Protocol.TRP_REQ_MAC_ADDR);
    }


    public override void SetDefaultOffsetAtIdx5() //0x79C => Byte 0: 0x02
    {
        canManager.canWrite((int)Generic_Protocol.ID.GIANT_GEN_CAN_TRP_CMD_REQ_ID, Generic_Protocol.TRP_SET_DEFAULT_OFFSET_AT_IDX5);
    }

    public override void SetSpeed(int speed) //0x79C => Byte 0: 0x03
    {
        canManager.canWrite((int)Generic_Protocol.ID.GIANT_GEN_CAN_TRP_CMD_REQ_ID, Generic_Protocol.TRP_SET_SPEED(speed));
    }
    public override void RequestDetailInfo() //0x79C => Byte 0: 0x04
    {
        canManager.canWrite((int)Generic_Protocol.ID.GIANT_GEN_CAN_TRP_CMD_REQ_ID, Generic_Protocol.TRP_REQ_DETAIL_INFO);
    }
    public override void RequestShiftInfo() //0x79C => Byte 0: 0x05
    {
        canManager.canWrite((int)Generic_Protocol.ID.GIANT_GEN_CAN_TRP_CMD_REQ_ID, Generic_Protocol.TRP_REQ_SHIFT_INFO);
    }
    public override void RequestGaps() //0x79C => Byte 0: 0x08
    {
        canManager.canWrite((int)Generic_Protocol.ID.GIANT_GEN_CAN_TRP_CMD_REQ_ID, Generic_Protocol.TRP_REQ_GET_ALL_GAPS);
    }

    public override void RequestPositions() //0x79C => Byte 0: 0x0A
    {
        canManager.canWrite((int)Generic_Protocol.ID.GIANT_GEN_CAN_TRP_CMD_REQ_ID, Generic_Protocol.TRP_REQ_GET_ALL_POSITIONS);
    }

    public override void CustomOutput(MoveDir dir, int period, int duty, bool infoEnabled) //0x79C
    {

        if (duty > 100)
        {
            duty = 100;
        }

        if (period > 4000)
        {
            period = 4000;
        }

        if (infoEnabled)
        {
            canManager.canWrite((int)Generic_Protocol.ID.GIANT_GEN_CAN_TRP_CMD_REQ_ID, Generic_Protocol.TEST_CUSTOM_OUTPUT_WITH_INFO(dir, period, duty)); //Byte 0: 0x0C
        }
        else
        {
            canManager.canWrite((int)Generic_Protocol.ID.GIANT_GEN_CAN_TRP_CMD_REQ_ID, Generic_Protocol.TEST_CUSTOM_OUTPUT(dir, period, duty));           //Byte 0: 0x0B
        }

    }
    public void RequestShiftTo_Target_Pos(int position) //0x79C => Byte 0: 0x0D
    {
        //if (position < 50)
        //{
        //    position = 50;
        //}

        //if (position > 4000)
        //{
        //    position = 4000;
        //}
        canManager.canWrite((int)Generic_Protocol.ID.GIANT_GEN_CAN_TRP_CMD_REQ_ID, Generic_Protocol.TRP_REQ_SHIFT_TO_TARGET_POS(position));
    }

    public override void Shift(MoveDir dir) //0x632
    {
        if (dir == MoveDir.To_Bigger_Cog)
        {
            canManager.canWrite((int)Generic_Protocol.ID.GIANT_GEN_CAN_RD_SHIFTING_ID, Generic_Protocol.SHIFT_TO_BIGGER_COG); //{ 0x01, 0x02, 0x01 } (往大盤)
        }
        else
        {
            canManager.canWrite((int)Generic_Protocol.ID.GIANT_GEN_CAN_RD_SHIFTING_ID, Generic_Protocol.SHIFT_TO_SMALLER_COG); //{ 0x01, 0x02, 0x02 } (往小盤)
        }
    }

    public void Enable_DFU() //0x79A
    {
        canManager.canWrite((int)Generic_Protocol.ID.GIANT_GEN_CAN_RD_DFU_ID, Generic_Protocol.ENABLE_DFU_CMD);
    }

    public void Disable_DFU() //0x79A
    {
        canManager.canWrite((int)Generic_Protocol.ID.GIANT_GEN_CAN_RD_DFU_ID, Generic_Protocol.DISABLE_DFU_CMD);
    }

    public void RequestProductionAuthChallenge()
    {
        canManager.canWrite((int)Generic_Protocol.ID.GIANT_GEN_CAN_TRP_CMD_REQ_ID, Generic_Protocol.TRP_REQ_PROD_AUTH_CHAP);
    }
    public bool GetBattInfo()
    {
        Debug.WriteLine("---------------GetBattInfo-----------------");
        byte[] can_cmd = new byte[2];
        can_cmd[0] = 0x17;   // Byte 0: Item idx
        can_cmd[1] = 0x00;   // Byte 1: 0x00 = get RD batt info
                             // Byte 2~7: unused (0x00)
        return canManager.canWrite((int)Generic_Protocol.ID.GIANT_GEN_CAN_TRP_CMD_REQ_ID, can_cmd);
    }

    public void SetBattAdjust(Int16 gain, Int16 offset)
    {
        Debug.WriteLine("---------------SetBattAdjust-----------------");
        byte[] can_cmd = new byte[6];

        can_cmd[0] = 0x17;                        // Byte 0: Item idx
        can_cmd[1] = 0x01;                        // Byte 1: 0x01 = set RD batt info
        can_cmd[2] = (byte)((gain >> 8) & 0xFF);  // Byte 2: batt gain hi
        can_cmd[3] = (byte)(gain & 0xFF);         // Byte 3: batt gain lo
        can_cmd[4] = (byte)((offset >> 8) & 0xFF);// Byte 4: batt offset hi
        can_cmd[5] = (byte)(offset & 0xFF);       // Byte 5: batt offset lo
                                                  // Byte 6, Byte 7: unused (0x00)

        canManager.canWrite((int)Generic_Protocol.ID.GIANT_GEN_CAN_TRP_CMD_REQ_ID, can_cmd);
    }
    public void Set_SN_HWver(string snhwStr)
    {
        Debug.WriteLine("---------------Set_SN_HWver-----------------");

        if (snhwStr.Length != 22)
        {
            Debug.WriteLine("SN+HW string length error!");
            return;
        }

        // SN: 直接轉 ASCII byte
        for (int i = 0; i < 16; i++)
        {
            model.setsn[i] = (byte)snhwStr[i];
        }

        // HW: 十進位數值字串 → byte
        model.sethw[0] = (byte)int.Parse(snhwStr.Substring(16, 2));  // month: "04" → 0x04
        model.sethw[1] = (byte)int.Parse(snhwStr.Substring(18, 2));  // year:  "26" → 0x1A
        model.sethw[2] = (byte)int.Parse(snhwStr.Substring(20, 2));  // sn:    "01" → 0x01

        // === CAN_RD_SERIAL_NUM_SET message 0 (sn[0]~sn[5]) ===
        byte[] sn_msg0 = new byte[8];
        sn_msg0[0] = 0x81;   // Byte 0: Item idx
        sn_msg0[1] = 0x00;   // Byte 1: message index 0
        sn_msg0[2] = model.setsn[0];  // Byte 2: sn[0]  = 'S' (giant)
        sn_msg0[3] = model.setsn[1];  // Byte 3: sn[1]  = 'T' (giant)
        sn_msg0[4] = model.setsn[2];  // Byte 4: sn[2]  = 'A' (giant)
        sn_msg0[5] = model.setsn[3];  // Byte 5: sn[3]  = 'A' (giant)
        sn_msg0[6] = model.setsn[4];  // Byte 6: sn[4]  = version
        sn_msg0[7] = model.setsn[5];  // Byte 7: sn[5]  = year_h
        canManager.canWrite((int)Generic_Protocol.ID.GIANT_GEN_CAN_TRP_CMD_REQ_ID, sn_msg0);

        // === CAN_RD_SERIAL_NUM_SET message 1 (sn[6]~sn[11]) ===
        byte[] sn_msg1 = new byte[8];
        sn_msg1[0] = 0x81;   // Byte 0: Item idx
        sn_msg1[1] = 0x01;   // Byte 1: message index 1
        sn_msg1[2] = model.setsn[6];  // Byte 2: sn[6]  = year_l
        sn_msg1[3] = model.setsn[7];  // Byte 3: sn[7]  = month
        sn_msg1[4] = model.setsn[8];  // Byte 4: sn[8]  = day_h
        sn_msg1[5] = model.setsn[9];  // Byte 5: sn[9]  = day_l
        sn_msg1[6] = model.setsn[10]; // Byte 6: sn[10] = sn digit 1
        sn_msg1[7] = model.setsn[11]; // Byte 7: sn[11] = sn digit 2
        canManager.canWrite((int)Generic_Protocol.ID.GIANT_GEN_CAN_TRP_CMD_REQ_ID, sn_msg1);

        // === CAN_RD_SERIAL_NUM_SET message 2 (sn[12]~sn[17]) ===
        byte[] sn_msg2 = new byte[8];
        sn_msg2[0] = 0x81;   // Byte 0: Item idx
        sn_msg2[1] = 0x02;   // Byte 1: message index 2
        sn_msg2[2] = model.setsn[12]; // Byte 2: sn[12] = sn digit 3
        sn_msg2[3] = model.setsn[13]; // Byte 3: sn[13] = sn digit 4
        sn_msg2[4] = model.setsn[14]; // Byte 4: sn[14] = sn digit 5
        sn_msg2[5] = model.setsn[15]; // Byte 5: sn[15] = sn digit 6
        sn_msg2[6] = 0x00;   // Byte 6: sn[16] = 0x00 (unused)
        sn_msg2[7] = 0x00;   // Byte 7: sn[17] = 0x00 (unused)
        canManager.canWrite((int)Generic_Protocol.ID.GIANT_GEN_CAN_TRP_CMD_REQ_ID, sn_msg2);

        // === CAN_RD_SERIAL_NUM_SET message 3 (sn[18]~sn[19] + hw[0]~hw[2]) ===
        byte[] sn_msg3 = new byte[8];
        sn_msg3[0] = 0x81;   // Byte 0: Item idx
        sn_msg3[1] = 0x03;   // Byte 1: message index 3
        sn_msg3[2] = 0x00;   // Byte 2: sn[18] = 0x00 (unused)
        sn_msg3[3] = 0x00;   // Byte 3: sn[19] = 0x00 (unused)
        sn_msg3[4] = model.sethw[0];  // Byte 4: hw[0]  = month (e.g. 0x04)
        sn_msg3[5] = model.sethw[1];  // Byte 5: hw[1]  = year  (e.g. 0x1A)
        sn_msg3[6] = model.sethw[2];  // Byte 6: hw[2]  = sn    (e.g. 0x01)
        sn_msg3[7] = 0x00;   // Byte 7: hw[3]  = 0x00  (unused)
        canManager.canWrite((int)Generic_Protocol.ID.GIANT_GEN_CAN_TRP_CMD_REQ_ID, sn_msg3);

        Debug.WriteLine($"SN: {snhwStr.Substring(0, 16)} " +
                        $"HW: month=0x{model.sethw[0]:X2} year=0x{model.sethw[1]:X2}({2000 + model.sethw[1]}) sn=0x{model.sethw[2]:X2}");
    }
    public void Get_SN()
    {
        Debug.WriteLine("---------------Get_SN-----------------");
        canManager.canWrite_remote_frame((int)Generic_Protocol.ID.GIANT_GEN_CAN_RD_REQ_SN);
        canManager.canWrite_remote_frame((int)Generic_Protocol.ID.GIANT_GEN_CAN_RD_REQ_HW);
    }

    public void ResponseProductionAuthResponse(byte[] Challenge)
    {
        byte[] buff_response = EncryptECB(Challenge, Generic_Protocol.production_key);
        byte[] can_cmd = new byte[8];
        can_cmd[0] = 0x11;

        can_cmd[1] = 0x00;
        Array.Copy(buff_response, 0, can_cmd, 2, 6);
        canManager.canWrite((int)Generic_Protocol.ID.GIANT_GEN_CAN_TRP_CMD_REQ_ID, can_cmd);

        can_cmd[1] = 0x01;
        Array.Copy(buff_response, 6, can_cmd, 2, 6);
        canManager.canWrite((int)Generic_Protocol.ID.GIANT_GEN_CAN_TRP_CMD_REQ_ID, can_cmd);

        can_cmd[1] = 0x02;
        Array.Resize(ref can_cmd, 6);
        Array.Copy(buff_response, 12, can_cmd, 2, 4);
        canManager.canWrite((int)Generic_Protocol.ID.GIANT_GEN_CAN_TRP_CMD_REQ_ID, can_cmd);
    }

    public void write_serial_number(string serrial_number)
    {
        byte[] serrial_number_bytes = System.Text.Encoding.ASCII.GetBytes(serrial_number);
        byte[] can_cmd = new byte[24];
        Array.Fill(can_cmd, (byte)0xff);

        can_cmd[0] = 0x12;
        Array.Copy(serrial_number_bytes, 0, can_cmd, 1, serrial_number_bytes.Length);
        canManager.canWrite((int)Generic_Protocol.ID.GIANT_GEN_CAN_TRP_CMD_REQ_ID, can_cmd);
    }

    public void RequestFwVersion()
    {
        canManager.canWrite((int)Generic_Protocol.ID.GIANT_GEN_CAN_TRP_CMD_REQ_ID, Generic_Protocol.TRP_REQ_FW_VERSION);
    }

    public byte[] EncryptECB(byte[] content, byte[] Key)
    {
        using (RijndaelManaged rijAlg = new RijndaelManaged())
        {
            rijAlg.Padding = PaddingMode.None;
            rijAlg.Mode = CipherMode.ECB;
            rijAlg.Key = Key;
            //rijAlg.KeySize = 128;
            //rijAlg.BlockSize = 128;

            ICryptoTransform encryptor = rijAlg.CreateEncryptor();
            byte[] buff = encryptor.TransformFinalBlock(content, 0, content.Length);
            encryptor.Dispose();
            return buff;
        }
    }

    public byte[] DecryptECB(byte[] content, byte[] Key)
    {
        using (RijndaelManaged rijAlg = new RijndaelManaged())
        {
            rijAlg.Padding = PaddingMode.None;
            rijAlg.Mode = CipherMode.ECB;
            rijAlg.Key = Key;
            //rijAlg.KeySize = 128;
            //rijAlg.BlockSize = 128;

            ICryptoTransform decryptor = rijAlg.CreateDecryptor();
            byte[] buff = decryptor.TransformFinalBlock(content, 0, content.Length);
            decryptor.Dispose();
            return buff;
        }
    }

    //private void connectionTimerHandler(Object source, ElapsedEventArgs e)
    //{

    //	model.connectionCnt++;

    //	if (model.connectionCnt > CONN_TIMEOUT_CNT)
    //	{
    //		OnDisconnection();

    //		return;
    //	}

    //	canManager.readCanBuff();

    //}
    //private void startConnectionTimer()
    //{
    //	// Create a timer with a two second interval.

    //	if (connectionTimer == null)
    //	{
    //		Debug.WriteLine("start connection timer");
    //		connectionTimer = new System.Timers.Timer(CAN_UPDATE_PERIOD_IN_MS);
    //		connectionTimer.Elapsed += connectionTimerHandler;
    //		connectionTimer.AutoReset = true;
    //		connectionTimer.Enabled = true;
    //	}
    //	else
    //	{
    //		connectionTimer.Start();
    //		Debug.WriteLine("connectionTimer.Enabled {0}", connectionTimer.Enabled);
    //	}

    //	model.connectionCnt = 0;

    //}

    private void connectionThreadHandler()
    {
        while (model.connState != RDConnState.Disconnected)
        {
            //Debug.WriteLine("start connection thread");
            model.connectionCnt++;
            //Debug.WriteLine("connectionCnt:{0}", model.connectionCnt);
            if (model.connectionCnt > CONN_TIMEOUT_CNT)
            {
                Debug.WriteLine("start connection thread_timeout");
                OnDisconnection();

                return;
            }

            canManager.readCanBuff();
        }

    }
    private void startConnectionThread()
    {
        // Create a timer with a two second interval.

        if (connectionThread == null)
        {
            Debug.WriteLine("start connection thread");

            connectionThread = new Thread(connectionThreadHandler);
            connectionThread.IsBackground = true;
            connectionThread.Start();
        }
        else
        {
            if (connectionThread.IsAlive)
            {
                connectionThread.Interrupt();
            }
            connectionThread = new Thread(connectionThreadHandler);
            connectionThread.IsBackground = true;
            connectionThread.Start();
        }

        model.connectionCnt = 0;
    }

    public void onCanbusEventHandler(CanbusEvent evt)
    {
        Debug.WriteLine("onCanbusEventHandler");
        Debug.WriteLine(evt);

        // reset conter once recieving new model. RD is still connected.
        model.connectionCnt = 0;

        switch (evt)
        {

            case CanbusEvent.BusError:
                {
                    Debug.WriteLine("CanbusEvent.BusError");
                    OnDisconnection();
                    break;
                }

            default:
                break;
        }// switch

    }// onCanbusEventHandler


    // handle commands base on HY protol
    void CanCMDHandler(int handle, int id, byte[] newData, int dlc, int flag, long time)
    {

        model.connectionCnt = 0;
        Debug.WriteLine("CanCMDHandler");
        switch ((Generic_Protocol.ID)id)
        {
            case Generic_Protocol.ID.GIANT_GEN_CAN_TRP_CMD_REQ_ID: //0x634：發驗證挑戰
                {
                    if (!protuct_auth_requested)
                    {
                        protuct_auth_requested = true;
                        RequestProductionAuthChallenge();
                    }
                    break;
                }
            case Generic_Protocol.ID.GIANT_GEN_CAN_RD_STATE_ID: //0x630：rd_basic_info
                {
                    if (model.connState != RDConnState.Connected && first_read_data)
                    {
                        first_read_data = false;
                        OnConnection();
                    }

                    if (newData[0] == 0x07)
                    {
                        model.sensorState = Generic_Protocol.getSensorState(newData); // sensor state
                                                                                      //model.FWVersion = Generic_Protocol.getFWVersion(newData); //((Convert.ToInt32(newData[3]) << 8) + Convert.ToInt32(newData[2])); // FW version
                        model.speed = Generic_Protocol.getSpeed(newData);
                        model.gearIdx = Generic_Protocol.getGearIdx(newData);
                        model.gapTableNo = Generic_Protocol.getGapTableNo(newData);
                        model.adjEnabled = Generic_Protocol.getCalState(newData);
                        onRD_Event(RDEvent.InfoUpdated);
                    }
                    break;
                }
            case Generic_Protocol.ID.GIANT_GEN_CAN_TRP_CMD_RSP_ID: //0x635
                {
                    int trpRspType = newData[0];
                    switch (trpRspType)
                    {
                        case Generic_Protocol.TRP_RSP_PROD_AUTH_RSP:
                            {
                                Debug.WriteLine("TRP_RSP_PROD_AUTH_RSP[{0}], dlc:{1}", newData[1], dlc);
                                if (newData[1] == 0)
                                {
                                    if (dlc != 8) return;
                                    StopAuthChallengeTimer();
                                    Array.Copy(newData, 2, auth_challenge_buff, 0, 6);
                                    receivedPacketMask |= 0b001;
                                }
                                else if (newData[1] == 1)
                                {
                                    if (dlc != 8) return;
                                    Array.Copy(newData, 2, auth_challenge_buff, 6, 6);
                                    receivedPacketMask |= 0b010;
                                }
                                else if (newData[1] == 2)
                                {
                                    if (dlc != 6) return;
                                    Array.Copy(newData, 2, auth_challenge_buff, 12, 4);
                                    receivedPacketMask |= 0b100;
                                }
                                else
                                {
                                    return;
                                }

                                // 三包都收到才送 response
                                if (receivedPacketMask == ALL_PACKETS_RECEIVED)
                                {
                                    receivedPacketMask = 0; // reset，準備下次
                                    ResponseProductionAuthResponse(auth_challenge_buff);
                                }

                                // 停止挑戰定時器（避免繼續重發）
                                //StopAuthChallengeTimer();
                                string data_str = "";

                                for (int i = 0; i < auth_challenge_buff.Length; i++)
                                {
                                    data_str += auth_challenge_buff[i].ToString("X2") + ", ";
                                }
                                Debug.WriteLine("auth_challenge:" + data_str);

                                break;
                            }

                        case Generic_Protocol.TRP_RSP_TYPE_MAC_ADDR: //0x01
                            {
                                model.macAddr = Generic_Protocol.getMacAddr(newData);
                                Debug.WriteLine("CanbusEvent.MacAddr:" + model.macAddr);
                                onRD_Event(RDEvent.MacAddr);
                                break;
                            }
                        case Generic_Protocol.TRP_RSP_TYPE_RD_INFO: //0x02
                        case Generic_Protocol.TRP_RSP_TYPE_RD_NOTIFY_INFO: //0x04
                            {
                                model.defaultOffset = Generic_Protocol.getDefaultOffset(newData);
                                model.userOffset = Generic_Protocol.getUserOffset(newData);
                                model.encoderCalValuePrevious = model.encoderCalValue;
                                model.encoderCalValue = Generic_Protocol.getEncoderCalValue(newData);
                                model.encoderState = Generic_Protocol.getEncoderState(newData);
                                onRD_Event(RDEvent.DetailInfoUpdated);
                                break;
                            }
                        case Generic_Protocol.TRP_RSP_TYPE_SHIFT_INFO: //0x05
                            {

                                model.shiftPeriod = Generic_Protocol.getShiftPeriod(newData);
                                //model.gearIdx = Generic_Protocol.getShiftCompletedGearIdx(newData);
                                onRD_Event(RDEvent.ShiftInfoUpdated);

                                Debug.WriteLine("TRP_RSP_TYPE_SHIFT_INFO {0} {1} {2} ", newData[1], newData[2], newData[3]);

                                break;
                            }
                        //case Generic_Protocol.TEST_RSP_GAPS:
                        case Generic_Protocol.TRP_RSP_GET_ALL_GAPS: //0x08
                            {
                                int gapIdx = newData[1] - 1;
                                int gap = (newData[2] << 8) + newData[3];
                                model.gaps[gapIdx] = gap;



                                //eventHandler(RDEvent.GapTableUpdated);
                                break;
                            }
                        //case Generic_Protocol.TEST_RSP_POSITIONS:
                        case Generic_Protocol.TRP_RSP_GET_ALL_POSITIONS: //0x0A
                            {
                                int posIdx = newData[1] - 1;
                                int position = (newData[2] << 8) + newData[3];

                                model.positions[posIdx] = position;
                                model.isPosChanged = false;

                                //eventHandler(RDEvent.GapTableUpdated);
                                break;
                            }
                        case Generic_Protocol.TRP_RSP_CUSTOM_OUTPUT_WITH_INFO: //0x0C
                            {
                                model.customoutputFromToInterval = Generic_Protocol.getCustomoutputCostTime(newData);
                                model.customoutputFrom = Generic_Protocol.getCustomoutputFrom(newData);
                                model.customoutputTo = Generic_Protocol.getCustomoutputTo(newData);
                                model.customoutputToGearIdx = Generic_Protocol.getCustomoutputToGearIdx(newData);
                                onRD_Event(RDEvent.CustomoutputInfoUpdated);
                                break;
                            }

                        case Generic_Protocol.TRP_RSP_FW_VERSION:
                            {
                                model.FWVersion = Generic_Protocol.getFWVersion(newData);
                                Debug.WriteLine("model.FWVersion : {0}", model.FWVersion);

                                string FWVersion_string = model.FWVersion_string;
                                Debug.WriteLine("FWVersion_string :" + FWVersion_string);
                                onRD_Event(RDEvent.Read_IdentificationData);
                                break;
                            }
                        case Generic_Protocol.TRP_RSP_BATT_INFO:
                            {
                                model.batt_info_batt_level = newData[1];

                                model.batt_info_batt_raw = (UInt16)((newData[2] << 8) | newData[3]);
                                model.batt_info_batt_adj_gain = (Int16)((newData[4] << 8) | newData[5]);
                                model.batt_info_batt_adj_offset = (Int16)((newData[6] << 8) | newData[7]);

                                onRD_Event(RDEvent.battery_info);
                            }
                            break;
                        default:
                            break;

                    } // end of switch - case
                    break;
                }
            case Generic_Protocol.ID.GIANT_GEN_CAN_RD_RSP_SN_1: // Serial Number 1 (data address 0x3)
                        // Byte 0~3: giant  ('S','T','A','A')
                        // Byte 4:   version (ASCII '0'~'9' or 'A'~'Z')
                        // Byte 5~6: year_h, year_l (ASCII "00"~"99")
                        // Byte 7:   month  (ASCII '1'~'9','X','Y','Z')
                model.rspsn[0] = newData[0];  // Byte 0: giant 'S' (0x53)
                model.rspsn[1] = newData[1];  // Byte 1: giant 'T' (0x54)
                model.rspsn[2] = newData[2];  // Byte 2: giant 'A' (0x41)
                model.rspsn[3] = newData[3];  // Byte 3: giant 'A' (0x41)
                model.rspsn[4] = newData[4];  // Byte 4: version
                model.rspsn[5] = newData[5];  // Byte 5: year_h
                model.rspsn[6] = newData[6];  // Byte 6: year_l
                model.rspsn[7] = newData[7];  // Byte 7: month
                Debug.WriteLine($"SN1(0x513): giant={(char)model.rspsn[0]}{(char)model.rspsn[1]}{(char)model.rspsn[2]}{(char)model.rspsn[3]} " +
                                $"ver={(char)model.rspsn[4]} " +
                                $"year={(char)model.rspsn[5]}{(char)model.rspsn[6]} " +
                                $"month={(char)model.rspsn[7]}");
                onRD_Event(RDEvent.Read_SN1);
                break;

            case Generic_Protocol.ID.GIANT_GEN_CAN_RD_RSP_SN_2: // Serial Number 2 (data address 0x4)
                        // Byte 0~1: day_h, day_l (ASCII "00"~"99")
                        // Byte 2~7: model.sn (ASCII "000001"~"999999", 6 bytes)
                model.rspsn[8] = newData[0];  // Byte 0: day_h
                model.rspsn[9] = newData[1];  // Byte 1: day_l
                model.rspsn[10] = newData[2];  // Byte 2: model.sn digit 1
                model.rspsn[11] = newData[3];  // Byte 3: model.sn digit 2
                model.rspsn[12] = newData[4];  // Byte 4: model.sn digit 3
                model.rspsn[13] = newData[5];  // Byte 5: model.sn digit 4
                model.rspsn[14] = newData[6];  // Byte 6: model.sn digit 5
                model.rspsn[15] = newData[7];  // Byte 7: model.sn digit 6
                Debug.WriteLine($"SN2(0x514): day={(char)model.rspsn[8]}{(char)model.rspsn[9]} " +
                                $"model.sn={(char)model.rspsn[10]}{(char)model.rspsn[11]}{(char)model.rspsn[12]}" +
                                   $"{(char)model.rspsn[13]}{(char)model.rspsn[14]}{(char)model.rspsn[15]}");
                onRD_Event(RDEvent.Read_SN2);

                break;
            case Generic_Protocol.ID.GIANT_GEN_CAN_RD_RSP_HW: // Hardware Version (data address 0x1)
                                                              // Byte 0: month (0x01~0x0C: January~December)
                                                              // Byte 1: year  (0x00~0x31: 2000~2049, offset from 2000)
                                                              // Byte 2: sn    (0x00~0xFF: 0~255)
                model.rsphw[0] = newData[0];  // Byte 0: month (0x04 = April)
                model.rsphw[1] = newData[1];  // Byte 1: year  (0x1A = 26 → 2026)
                model.rsphw[2] = newData[2];  // Byte 2: sn    (0x01)
                Debug.WriteLine($"HW(0x511): month={model.rsphw[0]} year={2000 + model.rsphw[1]} sn={model.rsphw[2]}");
                onRD_Event(RDEvent.Read_HW);
                break;
            default:
                {
                    break;
                }
        } // end of switch - case
    }
    //待確認

    //20260225

    
    private void AuthChallengeTimer_Elapsed(object sender, ElapsedEventArgs e)
    {
        //if (model.connState != RDConnState.Connecting)
        //{
        //    //StopAuthChallengeTimer();
        //    //return;
        //}

        // 第一次觸發（500ms）不發送，只開始計數
        if (authChallengeCount == 0)
        {
            authChallengeCount = 1;  // 標記進入發送階段
            Debug.WriteLine("前 500ms 等待結束，開始進入發送階段");
            //return;
        }

        // 從第 1 次發送開始（1000ms、1500ms、...）
        RequestProductionAuthChallenge();
        Debug.WriteLine($"主動發送生產驗證挑戰，第 {authChallengeCount}/{MAX_AUTH_CHALLENGE} 次");

        authChallengeCount++;
        
            // 第 6 次發送後，再過 500ms（即第 7 次 Timer 觸發時）判定失敗
            if (authChallengeCount > MAX_AUTH_CHALLENGE)
            {
                Debug.WriteLine($"已發送 {MAX_AUTH_CHALLENGE} 次挑戰，第 6 次後 500ms 仍無回應，視為失敗，直接結束測試");
            StopAuthChallengeTimer();
            /*
            if (!authChallengeFailedHandled)
            {
                authChallengeFailedHandled = true;
                OnDisconnection();  // 直接斷線，觸發測試結束流程
            }
            */
            //return;
        }
    }

    private void StartProductionAuthChallengeTimer()
    {
        //if (authChallengeInProgress) return;

        authChallengeInProgress = true;
        authChallengeCount = 0;
        authChallengeFailedHandled = false;
        protuct_auth_requested = true;  // 標記已請求

        /*
        if (authChallengeTimer != null)
        {
            authChallengeTimer.Stop();
            authChallengeTimer.Dispose();
            authChallengeTimer = null;
        }
        */
        authChallengeTimer = new System.Timers.Timer(AUTH_CHALLENGE_INTERVAL_MS);
        authChallengeTimer.AutoReset = true;
        authChallengeTimer.Elapsed += AuthChallengeTimer_Elapsed;
        authChallengeTimer.Start();


        Debug.WriteLine("連線開始，主動啟動生產驗證挑戰定時器：延遲 500ms 開始，最多發送 6 次");
    }

    private void StopAuthChallengeTimer()
    {
        if (authChallengeTimer != null)
        {
            authChallengeTimer.Stop();
            authChallengeTimer.Elapsed -= AuthChallengeTimer_Elapsed;
            authChallengeTimer.Dispose();
            authChallengeTimer = null;
        }
        authChallengeInProgress = false;
    }
}


