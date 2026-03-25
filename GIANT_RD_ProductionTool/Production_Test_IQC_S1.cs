using System;
using System.Diagnostics;
using System.Windows;
using System.Threading;
using System.Linq;
using System.IO;
using static testwork.Production_Test;
using Microsoft.Data.SqlClient;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Data;
using System.Collections.Generic;
using Azure.Core;
using System.Diagnostics.Eventing.Reader;
using System.Runtime.Intrinsics.X86;
using NationalInstruments.DataInfrastructure;

namespace testwork
{
    public enum test_mode
    {
        NULL,
        IQC_test,
        IQC_retest,
        S1_test,
        S1_retest,
        No_test
    }
    public enum test_step
    {
        Init,
        Read_Info_0, //X
        Program,
        Read_Info_1,
        Write_Test_Parameter,
        Reset,
        Read_Info_2,
        Write_Default_Parameter,
        Output_Report,
        NULL
    }

    internal class Production_Test_IQC_S1 : Production_Test
    {
        public override event ShowUIResult_Event_Handler onShow_UI_Result;
        public override event ShowInformationBox_Event_Handler onShow_Information_Box;
        public override event ShowStatusBar_Event_Handler onShow_StatusBar;
        public override event RunTestTimer_Event_Handler onRunTestTimer;

        PowerSupply oPowerSupply = new PowerSupply();
        FileManager oFileManager = new FileManager();
        CMD_Process oCMD_Process = new CMD_Process();
        ProtocolManager oProtocolManager = new ProtocolManager();

        Stopwatch stopwatch = new Stopwatch();
        System.Timers.Timer TimerOut;
        System.Timers.Timer TimerReset;

        test_mode Test_Mode;
        test_step Test_Step;

        bool no_error = false;
        string fail_msg = "";

        readonly Byte[] Flash_Test_Data = { 0x12, 0x34, 0x56, 0x78, 0x9A, 0xBC, 0xDE, 0xF0 };
        readonly Byte[] Flash_Default_Data = { 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF };

        const string IQC_report_title_db = "FW Version,CAN-bus,Encoder,Flash,Current-init(mA),Current-test(mA),Init-Current Max(mA),Init-Current Min(mA),Fw-Current Max(mA),Fw-Current Min(mA)";

        const string S1_report_title_db = "FW Version old,FW Version new,CAN-bus,Encoder,Flash,Current-test,FW-Current Max,FW-Current Min";

        string mac_id_log = ""; //歷史記錄的mac_id

        decimal Init_current;
        decimal Output_current;
        uint last_version;
        string PCBA_Old_Version;

        int set_defaultoffset;
        int read_defaultoffset;

        bool test_Can = false;
        bool test_Encode = false;
        bool test_Flash = false;

        bool is_read_Status = false;
        bool is_read_MacAdde = false;
        bool is_read_DetailInfo = false;
        bool is_read_IdentificationData = false;

        public Production_Test_IQC_S1()
        {
            oCMD_Process.onCMD_Event += new CMD_Process.CMDEvent_Event_Handler(CMD_Event);
            oProtocolManager.onRD_Event += RD_Event;

            //set timer
            TimerOut = new System.Timers.Timer(30000);
            TimerOut.Elapsed += new System.Timers.ElapsedEventHandler(TimerOut_Interval);

            TimerReset = new System.Timers.Timer(2000);
            TimerReset.AutoReset = false;
            TimerReset.Elapsed += new System.Timers.ElapsedEventHandler(TimerHandler_shift_test);

        }

        private void TimerOut_Interval(Object sender, System.Timers.ElapsedEventArgs e)
        {
            no_error = false;
            fail_msg = "Test Time Out!";
            onShow_Information_Box("Test Time Out!");
            onShow_UI_Result(test_status.ERROR);
            if ((Test_Step != test_step.NULL) && (Test_Step != test_step.Output_Report))
            {
                Test_Step = test_step.Output_Report;
                Test_Mode_Run();
            }
        }

        private void TimerHandler_shift_test(Object sender, System.Timers.ElapsedEventArgs e)
        {
            Debug.WriteLine("TimerHandler_shift_test");
            if (Test_Step == test_step.Reset)
            {
                Test_Step = test_step.Read_Info_2;
                Test_Mode_Run();
            }
        }

        public override void New_Default_Config()
        {
            if (Config.dtRecipe.Rows.Count == 0)
            {
                Config.dtRecipe.Rows.Add("001", "VOLTAGE", "9");
                Config.dtRecipe.Rows.Add("002", "CURRENT", "3");
                Config.dtRecipe.Rows.Add("003", "INIT CURRENT AVERAGE", "10");
                Config.dtRecipe.Rows.Add("004", "INIT CURRENT ERROR", "5");
                Config.dtRecipe.Rows.Add("005", "OUTPUT CURRENT AVERAGE", "10");
                Config.dtRecipe.Rows.Add("006", "OUTPUT CURRENT ERROR", "5");

                Config.Save_Config();
            }
        }

        private bool Check_Device()
        {
            if (!oPowerSupply.Connect_to_2200())
            {
                return false;
            }
            oPowerSupply.Power_supply_output_off();
            Thread.Sleep(200);
            oPowerSupply.Power_supply_start_custom(GetParam_Value("VOLTAGE"), GetParam_Value("CURRENT"));

            return true;
        }
        private void Init_Value()
        {
            stopwatch.Restart();
            TimerOut.Start();
            onRunTestTimer(true);

            dtStartDate = DateTime.Now;

            oCMD_Process.chip_mac_address = 0;

            Test_Step = test_step.Init; //Ula Test
                                        // Test_Step = test_step.Output_Report;

            no_error = true;
            fail_msg = "";

            is_read_Status = false;
            is_read_MacAdde = false;
            is_read_DetailInfo = false;
            is_read_IdentificationData = false;

            test_Can = false;
            test_Encode = false;
            test_Flash = false;

            Init_current = 0;
            Output_current = 0;

            set_defaultoffset = 0;
            read_defaultoffset = 0;

            oProtocolManager.model = new RDModel();
            oProtocolManager.model.sensorState = (int)(Generic_Protocol.SensorState.I2CAckBit | Generic_Protocol.SensorState.MagnetBit);
            oProtocolManager.model.gaps = new int[11];
            oProtocolManager.model.positions = new int[12];
            oProtocolManager.model.macAddr = "";

            PCBA_Old_Version = "";

        }

        public void Test_End()
        {
            TimerOut.Stop();
            stopwatch.Stop();
            onRunTestTimer(false);
            oProtocolManager.OnDisconnection();
            oPowerSupply.Power_supply_output_off();
            dtEndDate = DateTime.Now;
        }
        private void PCBA_IQC()
        {
            switch (Test_Step)
            {
                case test_step.Init:
                    {
                        Debug.WriteLine("Init");
                        onShow_StatusBar("Init - " + SerialNumber);
                        if (test_step_init())
                        {
                            Test_Step = test_step.Program;
                            Test_Mode_Run();
                        }
                        break;
                    }
                case test_step.Read_Info_0:
                    {
                        Debug.WriteLine("Read_Info_0");
                        onShow_StatusBar("Read_Info_0");
                        break;
                    }
                case test_step.Program:
                    {
                        Debug.WriteLine("Program");
                        onShow_StatusBar("Program");
                        oCMD_Process.last_fw_path = get_last_fw_path(Config.FW_Path);
                        if (oCMD_Process.last_fw_path == "")
                        {
                            Debug.WriteLine("oCMD_Process.last_fw_path == ");
                            Test_End();
                            onShow_Information_Box("找不到韌體檔案!");
                            onShow_UI_Result(test_status.ERROR);
                            //MessageBox.Show("找不到韌體檔案!");
                            Test_Mode = test_mode.NULL;
                            Test_Mode_Run();
                            //return;
                        }
                        else
                        {
                            onShow_UI_Result(test_status.Programing);
                            //program
                            if (!oCMD_Process.start_program())
                            {
                                Debug.WriteLine("!oCMD_Process.start_program()");
                                Test_End();
                                onShow_Information_Box("無法連接燒錄治具!");
                                onShow_UI_Result(test_status.ERROR);
                                //MessageBox.Show("無法連接燒錄治具!");
                                Test_Mode = test_mode.NULL;
                                Test_Mode_Run();
                                // return;
                            }
                        }
                        break;
                    }
                case test_step.Read_Info_1:
                    {
                        Debug.WriteLine("Read_Info_1");
                        onShow_StatusBar("Read_Info_1");
                        onShow_UI_Result(test_status.Testing);
                        Output_current = oPowerSupply.Power_supply_read_curr() * 1000;

                        Debug.WriteLine("ConnectToRD");
                        onShow_StatusBar("ConnectToRD");
                        oProtocolManager.DoConnect(CAN_TYPE.CAN_20_500K);

                        break;
                    }
                case test_step.Write_Test_Parameter:
                    {
                        Debug.WriteLine("Write_Test_Parameter");
                        onShow_StatusBar("Write_Test_Parameter");
                        oProtocolManager.SetDefaultOffsetAtIdx5();

                        break;
                    }
                case test_step.Reset:
                    {
                        Debug.WriteLine("Reset");
                        onShow_StatusBar("Reset");
                        Thread.Sleep(100);

                        /////////////////////

                        //20260318

                        //埋Log確認Reset

                        Debug.WriteLine("尋找目前問題如何產生-源頭");

                        oProtocolManager.OnDisconnection();
                        oPowerSupply.Power_supply_output_off();
                        TimerReset.Start();
                        //if (!oCMD_Process.Reset_chip())
                        //{
                        //    Test_End();
                        //    onShow_Information_Box("無法連接燒錄治具!");
                        //    onShow_UI_Result(test_status.ERROR);
                        //    //MessageBox.Show("無法連接燒錄治具!");
                        //    Test_Mode = test_mode.NULL;
                        //    Test_Mode_Run();
                        //}
                        break;
                    }
                case test_step.Read_Info_2:
                    {
                        Debug.WriteLine("Read_Info_2");
                        onShow_StatusBar("Read_Info_2");
                        oPowerSupply.Power_supply_output_on();
                        oProtocolManager.DoConnect(CAN_TYPE.CAN_20_500K);
                        break;
                    }
                case test_step.Write_Default_Parameter:
                    {
                        Debug.WriteLine("Write_Default_Parameter");
                        onShow_StatusBar("Write_Default_Parameter");
                        Thread.Sleep(1000);
                        Test_Step = test_step.Output_Report;
                        Test_Mode_Run();
                        break;
                    }
                case test_step.Output_Report:
                    {
                        TimeSpan timeSpan = new TimeSpan();
                        Debug.WriteLine("Output_Report");
                        onShow_StatusBar("Output_Report");

                        decimal Init_current_max = Convert.ToDecimal(GetParam_Value("INIT CURRENT AVERAGE")) + Convert.ToDecimal(GetParam_Value("INIT CURRENT ERROR"));
                        decimal Init_current_min = Convert.ToDecimal(GetParam_Value("INIT CURRENT AVERAGE")) - Convert.ToDecimal(GetParam_Value("INIT CURRENT ERROR"));
                        decimal Output_current_max = Convert.ToDecimal(GetParam_Value("OUTPUT CURRENT AVERAGE")) + Convert.ToDecimal(GetParam_Value("OUTPUT CURRENT ERROR"));
                        decimal Output_current_min = Convert.ToDecimal(GetParam_Value("OUTPUT CURRENT AVERAGE")) - Convert.ToDecimal(GetParam_Value("OUTPUT CURRENT ERROR"));

                        timeSpan = stopwatch.Elapsed;
                        Test_End();

                        //Encode
                        if ((oProtocolManager.model.sensorState & 0x02) == 0 && (oProtocolManager.model.sensorState & 0x04) == 0x04)
                        {
                            test_Encode = true;
                        }

                        //Flash
                        if (0 <= set_defaultoffset && set_defaultoffset < 4096)
                        {
                            if (set_defaultoffset == read_defaultoffset)
                            {
                                test_Flash = true;
                            }
                        }

                        //Current
                        bool test_Init_current = false;
                        bool test_Output_current = false;
                        if (Init_current_min < Init_current && Init_current < Init_current_max)
                        {
                            test_Init_current = true;
                        }

                        if (Output_current_min < Output_current && Output_current < Output_current_max)
                        {
                            test_Output_current = true;
                        }

                        string result;
                        test_status result_ts;
                        if (test_Can && test_Encode && test_Flash && test_Init_current && test_Output_current && no_error)
                        {
                            result = "PASS";
                            result_ts = test_status.PASS;
                        }
                        else
                        {
                            result = "FAIL";
                            result_ts = test_status.FAIL;
                        }


                        //DB連線沒有問題，則將測試結果作資料庫寫入
                        SQLControl.ReConnect();
                        if (SQLControl.DBConnState_Server == DBConnState.Connected || SQLControl.DBConnState_Local == DBConnState.Connected)
                        {

                            //因為IQC與S1為同一支程式,故IQC要作另外處理
                            string sqlstr = "";
                            //string sProdFlow_SEQ = "";
                            //string sRecipe_ID = "";
                            //string sStep_ID = "";
                            //string sJIG_ID = "";
                            //sqlstr += " select b.PRODFLOW_SEQ, b.recipe_id, b.step_id, ISNULL(c.jig_id, '') as jig_id";
                            //sqlstr += " from prodflow a left join prodflow_step b left join stepjig c";
                            //sqlstr += "                                                  on b.step_id = c.step_id";
                            //sqlstr += "                        on a.prodflow_id = b.prodflow_id";
                            //sqlstr += " where a.prodflow_id = '" + Config.ProdFlow_ID + "'";
                            //sqlstr += " and b.prodflow_seq = format(cast('" + Config.ProdFlow_Seq + "' as int) -1,'00')";
                            //sqlstr += " and charindex(a.prod_id, c.jig_id) > 0";

                            //DataTable dt = SQLControl.oDB_Server.QuerySQL(sqlstr);
                            //if (dt != null)
                            //{
                            //    sProdFlow_SEQ = dt.Rows[0]["PRODFLOW_SEQ"].ToString();
                            //    sRecipe_ID = dt.Rows[0]["RECIPE_ID"].ToString();
                            //    sStep_ID = dt.Rows[0]["step_id"].ToString();
                            //    sJIG_ID = dt.Rows[0]["jig_id"].ToString();
                            //}

                            List<string> sqlstr_list = new List<string>();

                            sqlstr = "";
                            sqlstr += "insert into device_run(runindex, device_sn_m1, line_id,";
                            sqlstr += " testprog_no, testprog_ver, prodflow_id, prodflow_seq, recipe_id,";
                            sqlstr += " step_id, jig_id, order_number, device_sn_m2,";
                            sqlstr += " macid, result, start_date, end_date, note,";
                            sqlstr += " create_date, create_user, modi_date, modi_user {1})";
                            sqlstr += "Values({0},";
                            sqlstr += "'" + SerialNumber + "',";
                            sqlstr += "'" + Config.Line_ID + "',";
                            sqlstr += "'" + Config.TestProg_NO + "',";
                            sqlstr += "'" + Config.TestProg_ver + "',";
                            sqlstr += "'" + Config.ProdFlow_ID + "',";
                            sqlstr += "'" + Config.ProdFlow_Seq + "',";
                            sqlstr += "'" + Config.Recipe_ID + "',";
                            sqlstr += "'" + Config.Step_ID + "',";
                            sqlstr += "'" + Config.Jig_ID + "',";
                            //sqlstr += "'" + sProdFlow_SEQ + "',";
                            //sqlstr += "'" + sRecipe_ID + "',";
                            //sqlstr += "'" + sStep_ID + "',";
                            //sqlstr += "'" + sJIG_ID + "',";
                            sqlstr += "'" + TestNumber + "',";
                            sqlstr += "'',"; //DEVICE_SN_M2
                            sqlstr += "'" + oProtocolManager.model.macAddr + "',";
                            sqlstr += "'" + result + "',";
                            sqlstr += "'" + dtStartDate.ToString("yyyy/MM/dd HH:mm:ss.fff") + "',"; //START_DATE
                            sqlstr += "'" + dtEndDate.ToString("yyyy/MM/dd HH:mm:ss.fff") + "',"; //END_DATE
                            sqlstr += "'" + fail_msg + "',"; //note
                            sqlstr += "GETDATE(),";
                            sqlstr += "'" + OperatorNumber + "',";
                            sqlstr += "GETDATE(),";
                            sqlstr += "'" + OperatorNumber + "'";
                            sqlstr += "{2})";
                            sqlstr_list.Add(sqlstr);

                            //Recipe條件記錄
                            for (int i = 0; i < Config.dtRecipe.Rows.Count; i++)
                            {
                                sqlstr = "";
                                sqlstr += "insert into device_config(runindex, param_seq, param_item, param_value)";
                                sqlstr += "values({0},";
                                sqlstr += "'" + i.ToString("000") + "',";
                                sqlstr += "'" + Config.dtRecipe.Rows[i]["param_item"].ToString() + "',";
                                sqlstr += "'" + Config.dtRecipe.Rows[i]["param_value"].ToString() + "')";
                                sqlstr_list.Add(sqlstr);
                            }

                            //輸出量測結果
                            string[] aryTitle = IQC_report_title_db.Split(',');
                            string[] aryResult = new string[aryTitle.Length];
                            aryResult[0] = oProtocolManager.model.FWVersion_string;
                            aryResult[1] = bool_to_result(test_Can);
                            aryResult[2] = bool_to_result(test_Encode);
                            aryResult[3] = bool_to_result(test_Flash);
                            aryResult[4] = Init_current.ToString("#0.000");
                            aryResult[5] = Output_current.ToString("#0.000");
                            aryResult[6] = Init_current_max.ToString();
                            aryResult[7] = Init_current_min.ToString();
                            aryResult[8] = Output_current_max.ToString();
                            aryResult[9] = Output_current_min.ToString();

                            for (int i = 1; i <= aryTitle.Length; i++)
                            {
                                sqlstr = "";
                                sqlstr += "insert into device_result(runindex, param_seq, param_item, param_value)";
                                sqlstr += "values({0},";
                                sqlstr += "'" + i.ToString("000") + "',";
                                sqlstr += "'" + aryTitle[i - 1].ToString() + "',";
                                sqlstr += "'" + aryResult[i - 1].ToString() + "')";
                                sqlstr_list.Add(sqlstr);
                            }

                            try
                            {
                                SQLControl.ExecuteSQL(sqlstr_list);
                            }
                            catch (Exception)
                            {
                                onShow_Information_Box("測試結果寫入SQL " + Config.DB_Name + " DB Error，請確認");
                                //MessageBox.Show("測試結果寫入SQL " + Config.DB_Name+ " DB Error，請確認");
                            }
                        }
                        else
                        {
                            onShow_Information_Box("無法連線SQL " + Config.DB_Name + " DB，測試結果無法記錄，請確認");
                            //MessageBox.Show("無法連線SQL " + Config.DB_Name+ " DB，測試結果無法記錄，請確認");
                        }


                        if (Test_Mode == test_mode.IQC_test)
                        {
                            onShow_Information_Box("PCB IQC Test " + result);
                        }
                        else
                        {
                            onShow_Information_Box("PCB IQC Retest " + result);
                        }

                        string inform_text = "";
                        inform_text += "耗用時間： " + timeSpan.Seconds.ToString() + "." + timeSpan.Milliseconds.ToString() + "s" + "\n";
                        inform_text += "MACID： " + oProtocolManager.model.macAddr + "\n";
                        inform_text += "韌體版本： " + oProtocolManager.model.FWVersion_string + "\n";
                        inform_text += "CAN-Bus通訊： " + bool_to_result(test_Can) + "\n";
                        inform_text += "編碼器通訊： " + bool_to_result(test_Encode) + "\n";
                        inform_text += "記憶體： " + bool_to_result(test_Flash) + "\n";
                        inform_text += "初始電流： " + Init_current.ToString("#0.000") + " mA" + "\n";
                        inform_text += "韌體電流： " + Output_current.ToString("#0.000") + " mA";

                        onShow_Information_Box(inform_text);
                        onShow_UI_Result(result_ts);
                        Test_Step = test_step.NULL;
                        Test_Mode = test_mode.NULL;
                        break;
                    }
            }
        }
        private void PCBA_S1()
        {
            switch (Test_Step)
            {
                case test_step.Init:
                    {
                        Debug.WriteLine("Init");
                        onShow_StatusBar("Init - " + SerialNumber);
                        if (test_step_init())
                        {
                            Test_Step = test_step.Read_Info_0;
                            Test_Mode_Run();
                        }

                        break;
                    }
                case test_step.Read_Info_0:
                    {
                        Debug.WriteLine("Read_Info_0");
                        onShow_StatusBar("Read_Info_0");
                        onShow_UI_Result(test_status.Testing);
                        oProtocolManager.DoConnect(CAN_TYPE.CAN_20_500K);
                        break;
                    }
                case test_step.Program:
                    {
                        PCBA_Old_Version = oProtocolManager.model.FWVersion_string;
                        oCMD_Process.last_fw_path = get_last_fw_path(Config.FW_Path);
                        if (oCMD_Process.last_fw_path == "")
                        {
                            Test_End();
                            onShow_Information_Box("找不到韌體檔案!");
                            onShow_UI_Result(test_status.ERROR);
                            // MessageBox.Show("找不到韌體檔案!");
                            Test_Mode = test_mode.NULL;
                            Test_Mode_Run();
                            //return;
                        }

                        Debug.WriteLine("last_version:{0}FW_Version:{1}", last_version, oProtocolManager.model.FWVersion);
                        onShow_StatusBar("last_version:" + last_version + "FW_Version:" + oProtocolManager.model.FWVersion);

                        if (last_version > oProtocolManager.model.FWVersion)
                        {
                            Debug.WriteLine("Program new fw");
                            onShow_StatusBar("Program new fw");
                            onShow_UI_Result(test_status.Programing);
                            //program
                            if (!oCMD_Process.start_program())
                            {
                                Test_End();
                                onShow_Information_Box("無法連接燒錄治具!");
                                onShow_UI_Result(test_status.ERROR);
                                // MessageBox.Show("無法連接燒錄治具!");
                                Test_Mode = test_mode.NULL;
                                Test_Mode_Run();
                                // return;
                            }
                        }
                        else
                        {
                            Test_Step = test_step.Write_Test_Parameter;
                            Test_Mode_Run();
                        }

                        break;
                    }
                case test_step.Read_Info_1:
                    {
                        Debug.WriteLine("Read_Info_1");
                        onShow_StatusBar("Read_Info_1");
                        onShow_UI_Result(test_status.Testing);
                        Output_current = oPowerSupply.Power_supply_read_curr() * 1000;
                        oProtocolManager.DoConnect(CAN_TYPE.CAN_20_500K);

                        break;
                    }
                case test_step.Write_Test_Parameter:
                    {
                        Debug.WriteLine("Write_Test_Parameter");
                        onShow_StatusBar("Write_Test_Parameter");
                        oProtocolManager.SetDefaultOffsetAtIdx5();

                        break;
                    }
                case test_step.Reset:
                    {
                        Debug.WriteLine("Reset");
                        onShow_StatusBar("Reset");
                        Thread.Sleep(100);
                        oProtocolManager.OnDisconnection();
                        oPowerSupply.Power_supply_output_off();
                        TimerReset.Start();
                        //if (!oCMD_Process.Reset_chip())
                        //{
                        //    Test_End();
                        //    onShow_Information_Box("無法連接燒錄治具!");
                        //    onShow_UI_Result(test_status.ERROR);
                        //   // MessageBox.Show("無法連接燒錄治具!");
                        //    Test_Mode = test_mode.NULL;
                        //    Test_Mode_Run();
                        //}
                        break;
                    }
                case test_step.Read_Info_2:
                    {
                        Debug.WriteLine("Read_Info_2");
                        onShow_StatusBar("Read_Info_2");
                        oPowerSupply.Power_supply_output_on();
                        oProtocolManager.DoConnect(CAN_TYPE.CAN_20_500K);
                        break;
                    }
                case test_step.Write_Default_Parameter:
                    {
                        Debug.WriteLine("Write_Default_Parameter");
                        onShow_StatusBar("Write_Default_Parameter");
                        Test_Step = test_step.Output_Report;
                        Test_Mode_Run();
                        break;
                    }
                case test_step.Output_Report:
                    {
                        TimeSpan timeSpan = new TimeSpan();
                        Debug.WriteLine("Output_Report");
                        onShow_StatusBar("Output_Report");

                        decimal Init_current_max = Convert.ToDecimal(GetParam_Value("INIT CURRENT AVERAGE")) + Convert.ToDecimal(GetParam_Value("INIT CURRENT ERROR"));
                        decimal Init_current_min = Convert.ToDecimal(GetParam_Value("INIT CURRENT AVERAGE")) - Convert.ToDecimal(GetParam_Value("INIT CURRENT ERROR"));

                        timeSpan = stopwatch.Elapsed;
                        Test_End();

                        //Encode
                        if ((oProtocolManager.model.sensorState & 0x02) == 0 && (oProtocolManager.model.sensorState & 0x04) == 0x04)
                        {
                            test_Encode = true;
                        }

                        //Flash
                        if (0 <= set_defaultoffset && set_defaultoffset < 4096)
                        {
                            if (set_defaultoffset == read_defaultoffset)
                            {
                                test_Flash = true;
                            }
                        }

                        //Current
                        bool test_Init_current = false;
                        if (Init_current_min < Init_current && Init_current < Init_current_max)
                        {
                            test_Init_current = true;
                        }


                        string result;
                        test_status result_ts;
                        if (test_Can && test_Encode && test_Flash && test_Init_current && no_error)
                        {
                            result = "PASS";
                            result_ts = test_status.PASS;
                        }
                        else
                        {
                            result = "FAIL";
                            result_ts = test_status.FAIL;
                        }

                        //DB連線沒有問題，則將測試結果作資料庫寫入
                        SQLControl.ReConnect();
                        if (SQLControl.DBConnState_Server == DBConnState.Connected || SQLControl.DBConnState_Local == DBConnState.Connected)
                        {
                            List<string> sqlstr_list = new List<string>();

                            string sqlstr = "";
                            sqlstr += "insert into device_run(runindex, device_sn_m1, line_id,";
                            sqlstr += " testprog_no, testprog_ver, prodflow_id, prodflow_seq, recipe_id,";
                            sqlstr += " step_id, jig_id, order_number, device_sn_m2,";
                            sqlstr += " macid, result, start_date, end_date, note,";
                            sqlstr += " create_date, create_user, modi_date, modi_user {1})";
                            sqlstr += "Values({0},";
                            sqlstr += "'" + SerialNumber + "',";
                            sqlstr += "'" + Config.Line_ID + "',";
                            sqlstr += "'" + Config.TestProg_NO + "',";
                            sqlstr += "'" + Config.TestProg_ver + "',";
                            sqlstr += "'" + Config.ProdFlow_ID + "',";
                            sqlstr += "'" + Config.ProdFlow_Seq + "',";
                            sqlstr += "'" + Config.Recipe_ID + "',";
                            sqlstr += "'" + Config.Step_ID + "',";
                            sqlstr += "'" + Config.Jig_ID + "',";
                            sqlstr += "'" + TestNumber + "',";
                            sqlstr += "'',"; //DEVICE_SN_M2
                            sqlstr += "'" + oProtocolManager.model.macAddr + "',";
                            sqlstr += "'" + result + "',";
                            sqlstr += "'" + dtStartDate.ToString("yyyy/MM/dd HH:mm:ss.fff") + "',"; //START_DATE
                            sqlstr += "'" + dtEndDate.ToString("yyyy/MM/dd HH:mm:ss.fff") + "',"; //END_DATE
                            sqlstr += "'" + fail_msg + "',"; //note
                            sqlstr += "GETDATE(),";
                            sqlstr += "'" + OperatorNumber + "',";
                            sqlstr += "GETDATE(),";
                            sqlstr += "'" + OperatorNumber + "'";
                            sqlstr += "{2})";
                            sqlstr_list.Add(sqlstr);

                            //Recipe條件記錄
                            for (int i = 0; i < Config.dtRecipe.Rows.Count; i++)
                            {
                                sqlstr = "";
                                sqlstr += "insert into device_config(runindex, param_seq, param_item, param_value)";
                                sqlstr += "values({0},";
                                sqlstr += "'" + i.ToString("000") + "',";
                                sqlstr += "'" + Config.dtRecipe.Rows[i]["param_item"].ToString() + "',";
                                sqlstr += "'" + Config.dtRecipe.Rows[i]["param_value"].ToString() + "')";
                                sqlstr_list.Add(sqlstr);
                            }

                            //輸出量測結果
                            string[] aryTitle = S1_report_title_db.Split(',');
                            string[] aryResult = new string[aryTitle.Length];
                            aryResult[0] = PCBA_Old_Version.ToString();
                            aryResult[1] = oProtocolManager.model.FWVersion_string;
                            aryResult[2] = bool_to_result(test_Can);
                            aryResult[3] = bool_to_result(test_Encode);
                            aryResult[4] = bool_to_result(test_Flash);
                            aryResult[5] = Init_current.ToString("#0.000");
                            aryResult[6] = Init_current_max.ToString();
                            aryResult[7] = Init_current_min.ToString();

                            for (int i = 1; i <= aryTitle.Length; i++)
                            {
                                sqlstr = "";
                                sqlstr += "insert into device_result(runindex, param_seq, param_item, param_value)";
                                sqlstr += "values({0},";
                                sqlstr += "'" + i.ToString("000") + "',";
                                sqlstr += "'" + aryTitle[i - 1].ToString() + "',";
                                sqlstr += "'" + aryResult[i - 1].ToString() + "')";
                                sqlstr_list.Add(sqlstr);
                            }

                            try
                            {
                                SQLControl.ExecuteSQL(sqlstr_list);
                            }
                            catch (Exception)
                            {
                                onShow_Information_Box("測試結果寫入SQL " + Config.DB_Name + " DB Error，請確認");
                                //MessageBox.Show("測試結果寫入SQL " + Config.DB_Name+ " DB Error，請確認");
                            }
                        }
                        else
                        {
                            onShow_Information_Box("無法連線SQL " + Config.DB_Name + " DB，測試結果無法記錄，請確認");
                            // MessageBox.Show("無法連線SQL " + Config.DB_Name+ " DB，測試結果無法記錄，請確認");
                        }

                        if (Test_Mode == test_mode.S1_test)
                        {
                            onShow_Information_Box("PCB S1 Test " + result);
                        }
                        else
                        {
                            onShow_Information_Box("PCB S1 Retest " + result);
                        }

                        string inform_text = "";
                        inform_text += "耗用時間： " + timeSpan.Seconds.ToString() + "." + timeSpan.Milliseconds.ToString() + "s" + "\n";
                        inform_text += "MACID： " + oProtocolManager.model.macAddr + "\n";
                        inform_text += "韌體版本： " + oProtocolManager.model.FWVersion_string + "\n";
                        inform_text += "CAN-Bus通訊： " + bool_to_result(test_Can) + "\n";
                        inform_text += "編碼器通訊： " + bool_to_result(test_Encode) + "\n";
                        inform_text += "記憶體： " + bool_to_result(test_Flash) + "\n";
                        inform_text += "測試電流： " + Init_current.ToString("#0.000") + " mA";

                        onShow_Information_Box(inform_text);
                        onShow_UI_Result(result_ts);
                        Test_Step = test_step.NULL;
                        Test_Mode = test_mode.NULL;
                        break;
                    }
            }
        }
        private void Test_Mode_Run()
        {
            switch (Test_Mode)
            {
                case test_mode.IQC_test:
                case test_mode.IQC_retest:
                    {
                        PCBA_IQC();
                        break;
                    }
                case test_mode.S1_test:
                case test_mode.S1_retest:
                    {
                        PCBA_S1();
                        break;
                    }
                case test_mode.NULL:
                    {
                        Test_End();
                        Test_Step = test_step.NULL;
                        break;
                    }
            }
        }
        public override void Test_Process()
        {

            SQLControl.ReConnect();
            if (SQLControl.DBConnState_Server != DBConnState.Connected && SQLControl.DBConnState_Local != DBConnState.Connected)
            {
                onShow_Information_Box("無法連線Server與Local SQL " + Config.DB_Name + " DB，請確認");
                MessageBox.Show("無法連線Server與Local SQL " + Config.DB_Name + " DB，請確認");
                return;
            }

            string sqlstr = "";
            DataTable dt = new DataTable();

            //===========================================
            // 判斷 本站與前一站的測試狀況
            //===========================================
            string sSTEP = "";     //目前站點(PCBA_IQC) (RD_S1)
            string sSTEP_REQ = ""; //前一站點(DTM) (PCBA_IQC)

            try
            {
                sqlstr = "";
                sqlstr += " select *";
                sqlstr += " from device_run";
                sqlstr += " where device_sn_m1 = '" + SerialNumber + "'";
                sqlstr += " and PRODFLOW_ID = '" + Config.ProdFlow_ID + "'";
                sqlstr += " and PRODFLOW_SEQ <= '" + Config.ProdFlow_Seq + "'";
                sqlstr += " and DEL_FLAG = 'N'";
                sqlstr += " order by prodflow_seq";
                dt = SQLControl.QuerySQL(sqlstr);
            }
            catch (Exception)
            {
                onShow_Information_Box("SQL指令無法執行完成，請確認");
                MessageBox.Show("SQL指令無法執行完成，請確認");
                return;
            }

            mac_id_log = "";
            DataRow[] dr;

            //本站, 是否有PASS
            dr = dt.Select("Step_id = '" + Config.Step_ID + "'");
            if (dr.Length > 0)
            {
                //取得MAC ID
                dr = dt.Select("len(macid) > 0");
                if (dr.Length > 0)
                    mac_id_log = dr[0]["macid"].ToString();

                dr = dt.Select("Step_id = '" + Config.Step_ID + "' and result='PASS'");
                if (dr.Length > 0) //有STEP資料
                {
                    sSTEP = "PASS";
                }
                else
                {
                    sSTEP = "RETEST";
                }
            }
            else
            {
                sSTEP = "TEST";
            }

            //正式區, 本站未PASS
            //前一站，是否有PASS
            if (Config.DB_Name == Config.PROD_DB && sSTEP != "PASS" && Config.Step_ID_Req.Length > 0)
            {
                dr = dt.Select("Step_id = '" + Config.Step_ID_Req + "' and result='PASS'"); //有STEP_REQ且已測過
                if (dr.Length > 0)
                {
                    sSTEP_REQ = "PASS";
                }
                else //Server端記錄STEP_REQ無通過測試,故需至STEP_REQ的Local DB再作confirm
                {
                    SQLManager oDB_Req = new SQLManager();
                    DataTable dtReq = new DataTable();
                    oDB_Req.SetConn(Config.DB_IP_Req, Config.DB_Name);
                    try
                    {
                        dtReq = oDB_Req.QuerySQL(sqlstr);
                    }
                    catch (Exception)
                    {
                        onShow_Information_Box("無法連線Local資料庫(" + Config.DB_IP_Req + "," + Config.DB_Name + ")，前一站測試結果無法得知，請確認!!");
                        MessageBox.Show("無法連線Local資料庫(" + Config.DB_IP_Req + "," + Config.DB_Name + ")，前一站測試結果無法得知，請確認!!");
                        return;
                    }

                    if (dtReq != null && dtReq.Rows.Count > 0)
                    {

                        DataRow[] drReq;
                        drReq = dtReq.Select("Step_id = '" + Config.Step_ID_Req + "' and result='PASS'"); //有STEP_REQ資料
                        if (dt != null && drReq.Length > 0)
                        {
                            sSTEP_REQ = "PASS";
                        }
                    }
                }

                if (sSTEP_REQ != "PASS")
                {
                    onShow_Information_Box("未通過" + Config.Step_ID_Req);
                    onShow_UI_Result(test_status.FAIL);
                    return;
                }
            }  //正式區

            //測試區, 不限制測試次數(PASS還是可以重覆測試)
            if (Config.DB_Name == Config.TEST_DB && sSTEP == "PASS")
            {
                sSTEP = "RETEST";
            }

            Test_Mode = test_mode.No_test;
            if (Config.Step_ID == "PCBA_IQC" && sSTEP == "TEST")
                Test_Mode = test_mode.IQC_test;
            else if (Config.Step_ID == "PCBA_IQC" && sSTEP == "RETEST")
                Test_Mode = test_mode.IQC_retest;
            else if (Config.Step_ID == "RD_S1" && sSTEP == "TEST")
                Test_Mode = test_mode.S1_test;
            else if (Config.Step_ID == "RD_S1" && sSTEP == "RETEST")
                Test_Mode = test_mode.S1_retest;

            if (Test_Mode == test_mode.No_test)
            {
                Test_Step = test_step.NULL;
                onShow_UI_Result(test_status.PASS);
                onShow_Information_Box("測試品已測試通過");
                MessageBox.Show("測試品已測試通過");
                return;
            }

            //===========================================
            // 測試開始
            //===========================================
            onShow_UI_Result(test_status.Testing);
            Init_Value();

            Test_Mode_Run();
        }

        public void CMD_Event(CMDEvent evt)
        {
            switch (evt)
            {
                case CMDEvent.Get_nrf52_sn_fail:
                    {
                        no_error = false;
                        fail_msg = "Get_nrf52 S/N fail";
                        onShow_Information_Box("Get_nrf52 S/N fail");
                        onShow_UI_Result(test_status.FAIL);
                        if ((Test_Step != test_step.NULL) && (Test_Step != test_step.Output_Report))
                        {
                            Test_Step = test_step.Output_Report;
                            Test_Mode_Run();
                        }
                        break;
                    }
                case CMDEvent.ERROR:
                    {
                        if (Test_Mode == test_mode.NULL)
                            return;

                        no_error = false;
                        fail_msg = "Program Error";
                        onShow_Information_Box("Program Error");
                        onShow_UI_Result(test_status.FAIL);
                        if ((Test_Step != test_step.NULL) && (Test_Step != test_step.Output_Report))
                        {
                            Test_Step = test_step.Output_Report;
                            Test_Mode_Run();
                        }
                        break;
                    }
                case CMDEvent.Fail:
                    {
                        no_error = false;
                        fail_msg = "Program Fail";
                        onShow_Information_Box("Program Fail");
                        onShow_UI_Result(test_status.FAIL);
                        if ((Test_Step != test_step.NULL) && (Test_Step != test_step.Output_Report))
                        {
                            Test_Step = test_step.Output_Report;
                            Test_Mode_Run();
                        }
                        break;
                    }
                case CMDEvent.Verified_OK:
                    {
                        if (Test_Step == test_step.Program)
                        {
                            Debug.WriteLine("Verified_OK in CMD_Event");
                            onShow_StatusBar("Verified_OK in CMD_Event");
                            Thread.Sleep(1000);
                            Test_Step++;
                            Test_Mode_Run();
                        }
                        break;
                    }
                case CMDEvent.System_reset:
                    {
                        if (Test_Step == test_step.Reset)
                        {
                            Thread.Sleep(1000);
                            Test_Step++;
                            Test_Mode_Run();
                        }
                        break;
                    }
            }
        }

        public void RD_Event(RDEvent evt)
        {
            Debug.WriteLine("RD_Event:" + evt);
            switch (evt)
            {
                case RDEvent.InfoUpdated:
                    {
                        //if (Test_Step == test_step.Read_Info_0 || Test_Step == test_step.Read_Info_1)
                        //{
                        test_Can = true;
                        is_read_Status = true;
                        //}
                        break;
                    }

                case RDEvent.MacAddr:
                    {
                        //if (Test_Step == test_step.Read_Info_0 || Test_Step == test_step.Read_Info_1)
                        //{
                        is_read_MacAdde = true;

                        string sqlstr = "";
                        sqlstr += " select distinct device_sn_m1";
                        sqlstr += " from device_run";
                        sqlstr += " where macid = '" + oProtocolManager.model.macAddr + "'";
                        sqlstr += " and device_sn_m1 <> '" + SerialNumber + "'";
                        sqlstr += " and DEL_FLAG = 'N'";

                        DataTable dt = null;
                        try
                        {
                            dt = SQLControl.QuerySQL(sqlstr);
                        }
                        catch (Exception)
                        {
                            Test_End();
                            onShow_Information_Box("SQL指令無法執行完成，請確認");
                            onShow_UI_Result(test_status.ERROR);
                            //MessageBox.Show("SQL指令無法執行完成，請確認");
                            Test_Mode = test_mode.NULL;
                            Test_Mode_Run();
                        }

                        if (dt != null && dt.Rows.Count > 0)
                        {
                            //MsgManager.WriteLog("現在的mac=" + oProtocolManager.model.macAddr + ", 原本序號=" + dt.Rows[0]["device_sn_m1"].ToString() + "的mac=" + mac_id_log);
                            //判斷回讀的MAC與SerialNumber對應到的MAC是否相同
                            if (mac_id_log.Length == 0)
                            {
                                Test_End();
                                onShow_Information_Box("此MAC(" + oProtocolManager.model.macAddr + ")對應的S/N為:" + dt.Rows[0]["device_sn_m1"].ToString());
                                onShow_UI_Result(test_status.ERROR);
                                // MessageBox.Show("此MAC(" + oProtocolManager.model.macAddr + ")對應的S/N為:" + dt.Rows[0]["device_sn_m1"].ToString());
                                Test_Mode = test_mode.NULL;
                                Test_Mode_Run();

                            }

                            if (mac_id_log.Length > 0 && oProtocolManager.model.macAddr != mac_id_log)
                            {
                                Test_End();
                                onShow_Information_Box("與紀錄的MAC Address(" + mac_id_log + ")不相符，此MAC(" + oProtocolManager.model.macAddr + ")對應的S/N為:" + dt.Rows[0]["device_sn_m1"].ToString());
                                onShow_UI_Result(test_status.ERROR);
                                // MessageBox.Show("與紀錄的MAC Address(" + mac_id_log + ")不相符，此MAC(" + oProtocolManager.model.macAddr + ")對應的S/N為:" + dt.Rows[0]["device_sn_m1"].ToString());
                                Test_Mode = test_mode.NULL;
                                Test_Mode_Run();
                            }
                        }
                        else
                        {
                            //MsgManager.WriteLog("現在的mac=" + oProtocolManager.model.macAddr + ", 歷史mac=" + mac_id_log);
                            if (mac_id_log.Length > 0 && oProtocolManager.model.macAddr != mac_id_log)
                            {
                                Test_End();
                                onShow_Information_Box("與紀錄的MAC Address(" + mac_id_log + ")不相符，此MAC(" + oProtocolManager.model.macAddr + ")未使用過");
                                onShow_UI_Result(test_status.ERROR);
                                //MessageBox.Show("與紀錄的MAC Address(" + mac_id_log + ")不相符，此MAC(" + oProtocolManager.model.macAddr + ")未使用過");
                                Test_Mode = test_mode.NULL;
                                Test_Mode_Run();
                            }
                        }
                        //}
                        break;
                    }
                case RDEvent.DetailInfoUpdated:
                    {
                        //if (Test_Step == test_step.Read_Info_0 || Test_Step == test_step.Read_Info_1)
                        //{
                        is_read_DetailInfo = true;
                        //}
                        //if (Test_Step == test_step.Read_Info_2 || Test_Step == test_step.Write_Test_Parameter || Test_Step == test_step.Write_Default_Parameter)
                        //{
                        //Thread.Sleep(100);
                        if (Test_Step == test_step.Write_Test_Parameter)
                        {

                            set_defaultoffset = oProtocolManager.model.defaultOffset;
                            Debug.WriteLine("set_defaultoffset:{0}", set_defaultoffset);

                            Test_Step++;
                            Test_Mode_Run();
                        }
                        if (Test_Step == test_step.Read_Info_2)
                        {
                            read_defaultoffset = oProtocolManager.model.defaultOffset;
                            Debug.WriteLine("read_defaultoffset:{0}", read_defaultoffset);
                        }
                        else
                        {
                            Debug.WriteLine("defaultoffset:{0}", oProtocolManager.model.defaultOffset);
                        }

                        //}
                        break;
                    }
                case RDEvent.Read_IdentificationData:
                    {
                        is_read_IdentificationData = true;
                        break;
                    }
            }
            if (is_read_Status && is_read_MacAdde && is_read_DetailInfo && is_read_IdentificationData)
            {
                is_read_Status = false;
                is_read_MacAdde = false;
                is_read_DetailInfo = false;
                is_read_IdentificationData = false;
                Test_Step++;
                Test_Mode_Run();
            }
        }

        private bool test_step_init()
        {
            if (!Check_Device())
            {
                Test_End();
                onShow_Information_Box("無法連接電源供應器: Device2200!");
                onShow_UI_Result(test_status.ERROR);
                //MessageBox.Show("無法連接電源供應器: Device2200!");
                Test_Mode = test_mode.NULL;
                return false;
            }
            try
            {
                //power on.
                oPowerSupply.Power_supply_output_on();

                //wait.
                Thread.Sleep(500);

                //read init current.
                Init_current = oPowerSupply.Power_supply_read_curr() * 1000;
                return true;
            }
            catch
            {
                return false;
            }
        }

        static bool VerIsNewer(byte[] cur, byte[] last)
        {
            // 高位到低位逐段比
            if (cur[0] != last[0]) return cur[0] > last[0];
            if (cur[1] != last[1]) return cur[1] > last[1];
            if (cur[2] != last[2]) return cur[2] > last[2];
            return cur[3] > last[3];
        }

        private string get_last_fw_path(string FW_FOLDER_PATH)
        {
            var files = Directory.GetFiles(FW_FOLDER_PATH);
            byte[] last_ver_bytes = new byte[3];

            string version_str;
            string file_path = "";

            foreach (var file in files)
            {
                // DJI_RD_T00.21.06.00_20251201
                // raw file name = DJI_RD_T[Major].[Minor].[Build].[Revision]_[RELEASE_DATE].hex
                Debug.WriteLine("file = " + file);

                string[] temp = file.Replace(FW_FOLDER_PATH + "\\", "").Split('_');
                if (temp[0] != "GIANT" || temp[1] != "RD")// || temp[2].Contains("T"))
                {
                    continue;
                }

                version_str = file.Replace(FW_FOLDER_PATH, "").Split('_')[2].Replace("T", "");
                string[] version_parts_str = version_str.Split('.');

                if (version_parts_str.Length != 3)
                {
                    continue;
                }

                byte[] ver_bytes = new byte[3];
                for (int i = 0; i < 3; i++)
                {
                    if (!byte.TryParse(version_parts_str[i], out ver_bytes[i]))
                        continue;
                }

                if (VerIsNewer(ver_bytes, last_ver_bytes))
                {
                    Array.Copy(ver_bytes, 0, last_ver_bytes, 0, 3);
                    file_path = file;

                    Debug.WriteLine("ver_bytes = {0},{1},{2}", ver_bytes[0], ver_bytes[1], ver_bytes[2]);
                    Debug.WriteLine("last_ver_bytes = {0},{1},{2}", last_ver_bytes[0], last_ver_bytes[1], last_ver_bytes[2]);
                    Debug.WriteLine("file_path =" + file_path);
                }
            }

            last_version = (Convert.ToUInt32(last_ver_bytes[0]) << 16) +
                            (Convert.ToUInt32(last_ver_bytes[1]) << 8) +
                            (Convert.ToUInt32(last_ver_bytes[2]) << 0);

            Debug.WriteLine("last_version = {0}", last_version);
            //Debug.WriteLine("file_path = {0}", file_path);
            return file_path;
        }
    }
}
