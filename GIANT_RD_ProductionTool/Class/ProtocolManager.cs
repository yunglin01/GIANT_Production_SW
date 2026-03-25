using System;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Threading;
using System.Timers;
using System.Windows.Interop;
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

    // authChallengeTimer

    private System.Timers.Timer authChallengeTimer = null;
    private int authChallengeCount = 0;
    private const int MAX_AUTH_CHALLENGE = 6;
    private const double AUTH_CHALLENGE_INTERVAL_MS = 500.0;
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
        if (position < 50)
        {
            position = 50;
        }

        if (position > 4000)
        {
            position = 4000;
        }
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
            /*
			case Generic_Protocol.ID.ADJ_RSP: // 0x799
				{
					Debug.WriteLine("ADJ_RSP");
					model.gapTableNo = newData[1];
					break;
				}
            */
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
                                    //Array.Fill<byte>(auth_challenge_buff, 0x00);
                                    Array.Copy(newData, 2, auth_challenge_buff, 0, 6);
                                }
                                else if (newData[1] == 1)
                                {
                                    if (dlc != 8) return;
                                    Array.Copy(newData, 2, auth_challenge_buff, 6, 6);
                                }
                                else if (newData[1] == 2)
                                {
                                    if (dlc != 6) return;
                                    Array.Copy(newData, 2, auth_challenge_buff, 12, 4);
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

                        default:
                            break;

                    } // end of switch - case
                    break;
                } // case Generic_Protocol.ID.TRP_RSP:



            /* case Generic_Protocol.ID.TRP_TEST:
				 {
					 int testRspType = newData[0];
					 switch (testRspType)
					 {
						 case Generic_Protocol.TEST_RSP_GAPS:
							 {
								 int gapIdx = newData[1] - 1;
								 int gap = (newData[2] << 8) + newData[3];
								 model.gaps[gapIdx] = gap;

								 //eventHandler(RDEvent.GapTableUpdated);
								 break;
							 }

						 case Generic_Protocol.TEST_RSP_POSITIONS:
							 {
								 int posIdx = newData[1] - 1;
								 int position = (newData[2] << 8) + newData[3];

								 model.positions[posIdx] = position;
								 model.isPosChanged = false;

								 //eventHandler(RDEvent.GapTableUpdated);
								 break;
							 }

						 default: break;
					 }
					 break;
				 }*/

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


