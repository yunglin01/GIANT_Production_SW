using System;
using System.Diagnostics;
using System.Windows;
using System.Threading;
using System.Linq;
using System.IO;
using System.Threading.Tasks;
using System.Data;
using System.Collections.Generic;
using System.IO.Ports;
using System.Diagnostics.Eventing.Reader;

namespace testwork
{
	public enum test_mode_S5
	{
		NULL,
		S5_test,
		S5_retest,
		No_test
	}
	public enum test_step_S5
	{
		Init,
		Read_Info,
		Move_To_Index_Max, //最小盤11
		Move_Up,           //往最大盤1移動
		Move_Down,
		Set_SN_HWver,
        waitConnect1,
        Read_Info_2,
        //waitConnect2,
        Check_SN_HWver,
        Output_Report,
		NULL
	}

	class Production_Test_S5 : Production_Test
	{
		public override event ShowUIResult_Event_Handler onShow_UI_Result;
		public override event ShowInformationBox_Event_Handler onShow_Information_Box;
		public override event ShowStatusBar_Event_Handler onShow_StatusBar;
		public override event RunTestTimer_Event_Handler onRunTestTimer;

		PowerSupply oPowerSupply = new PowerSupply();
		Meter_6510 oMeter_6510 = new Meter_6510();

		private ProtocolManager oProtocolManager = new ProtocolManager();

		Stopwatch stopwatch = new Stopwatch();
		private static System.Timers.Timer TimerOut;
		private static System.Timers.Timer TimerRspFail; //有下RD指令,但在2's沒有回應結果,表示CAN有問題
        System.Timers.Timer TimerReset;

        test_mode_S5 Test_Mode;
		test_step_S5 Test_Step;

		bool no_error = false;
		string fail_msg = "";

		const string S5_report_title = "Date,Operator,Serial Number,Speed,FW Version,Time span,State";
		const string S5_report_title_db = "Speed,FW Version,SN,HW Version,strSN,strHW";
		const int dji_max_speed = 11;

		string Shift_Current_title;
		decimal[,] Shift_Current;

		bool set_command = false;
		bool is_read_Status = false;
		bool is_read_MacAdde = false;
		bool is_read_IdentificationData = false;
        bool is_read_SN1 = false;
        bool is_read_SN2 = false;
        bool is_read_HW = false;
		string SN;
		string HW_version;
		string _snhwStr;


        int RD_GearIndex = 0;

		decimal Init_current;

		public Production_Test_S5()
		{
			oProtocolManager.onRD_Event += new ProtocolManager.OnRDEvent_Event_Handler(RD_Event);

			//set timer
			TimerOut = new System.Timers.Timer(60000);
			TimerOut.Elapsed += new System.Timers.ElapsedEventHandler(TimerOut_Interval);

			TimerRspFail = new System.Timers.Timer(2000);
			TimerRspFail.AutoReset = false; //不會重覆LOOP觸發事件
			TimerRspFail.Enabled = false;   //2's結束作觸發事件
			TimerRspFail.Elapsed += new System.Timers.ElapsedEventHandler(TimerRspFail_Interval);

            TimerReset = new System.Timers.Timer(2000);
            TimerReset.AutoReset = false;
            TimerReset.Elapsed += new System.Timers.ElapsedEventHandler(TimerHandler_waitReconnect);
        }

		private void TimerOut_Interval(Object sender, System.Timers.ElapsedEventArgs e)
		{
			no_error = false;
			fail_msg = "Test Time Out!";
			onShow_Information_Box("Test Time Out!");
			onShow_UI_Result(test_status.ERROR);
			if ((Test_Step != test_step_S5.NULL) && (Test_Step != test_step_S5.Output_Report))
			{
				Test_Step = test_step_S5.Output_Report;
				Test_Mode_Run();
			}
		}

		private void TimerRspFail_Interval(Object sender, System.Timers.ElapsedEventArgs e)
		{
			no_error = false;
			fail_msg = "CAN Bus Fail Error!";
			onShow_Information_Box("CAN Bus Fail Error!");
			onShow_UI_Result(test_status.ERROR);
			if ((Test_Step != test_step_S5.NULL) && (Test_Step != test_step_S5.Output_Report))
			{
				Test_Step = test_step_S5.Output_Report;
				Test_Mode_Run();
			}
		}
        private void TimerHandler_waitReconnect(Object sender, System.Timers.ElapsedEventArgs e)
        {
            Debug.WriteLine("TimerHandler_waitReconnect");
           
                Test_Step ++;
                Test_Mode_Run();
            
        }

        public override void New_Default_Config()
		{
			if (Config.dtRecipe.Rows.Count == 0)
			{
				Config.dtRecipe.Rows.Add("001", "VOLTAGE", "12");
				Config.dtRecipe.Rows.Add("002", "CURRENT", "3");
                Config.dtRecipe.Rows.Add("003", "TYPE", "0");
                Config.dtRecipe.Rows.Add("004", "HWver", "042601");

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
			//oPowerSupply.Power_supply_start_custom(Config.PowerSupply_voltage, Config.PowerSupply_current);
			oPowerSupply.Power_supply_start_custom(GetParam_Value("VOLTAGE"), GetParam_Value("CURRENT"));

			return true;
		}
		private void Init_Value()
		{
			stopwatch.Restart();
			TimerOut.Start();
			onRunTestTimer(true);

			dtStartDate = DateTime.Now;

			Test_Step = test_step_S5.Init;
			// Test_Step = test_step_S5.Output_Report;

			no_error = true;
			fail_msg = "";

			Init_current = 0;

			Shift_Current_title = "Count,";

			set_command = false;

			is_read_Status = false;
			is_read_MacAdde = false;
			is_read_IdentificationData = false;

			oProtocolManager.model = new RDModel();
			//oProtocolManager.model.FWVersion = 0;
			oProtocolManager.model.sensorState = 0x02;
			oProtocolManager.model.gaps = new int[11];
			oProtocolManager.model.positions = new int[12];

			//oProtocolManager.Bosch = new Bosch_Can_FD.BoschModel();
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
		private void S5_test()
		{
			switch (Test_Step)
			{
				case test_step_S5.Init:
					{
						Debug.WriteLine("Init");
						onShow_StatusBar("Init - " + GearBoxSerialNumber);

						if (test_step_init())
						{
							Test_Step = test_step_S5.Read_Info;
							Test_Mode_Run();
						}
						break;
					}
				case test_step_S5.Read_Info:
					{
						Debug.WriteLine("Read_Info");
						onShow_StatusBar("Read_Info");
						oProtocolManager.DoConnect(CAN_TYPE.CAN_20_500K);
						break;
					}
				case test_step_S5.Move_To_Index_Max:
					{
						//if (oProtocolManager.model.speed != dji_max_speed)
						//{
						//	Test_End();
						//	Test_Step = test_step_S5.NULL;
						//	onShow_UI_Result(test_status.FAIL);
						//	onShow_Information_Box("速別與條碼不符");
						//	return;
						//}


						////Thread.Sleep(200);
						//if (oProtocolManager.model.gearIdx == 12) //已至小盤
						//{
						//    //oProtocolManager.Shift(MoveDir.To_Bigger_Cog); //往大盤
						//    Test_Step = test_step_S5.Move_Up; //往大盤
						//    Test_Mode_Run();
						//}
						//else
						//{
						if (oProtocolManager.model.gearIdx == oProtocolManager.model.speed)
						{
							//  Debug.WriteLine("Move_To_Index_Max (" + oProtocolManager.model.gearIdx.ToString() + ")");
							//  onShow_StatusBar("Move_To_Index_Max (" + oProtocolManager.model.gearIdx.ToString() + ")");
							Test_Step = test_step_S5.Move_Up; //往大盤(1)
							Test_Mode_Run();
						}
						else
						{
							Debug.WriteLine("Move_To_Index_Max (Move = " + (oProtocolManager.model.gearIdx + 1).ToString() + ")");
							onShow_StatusBar("Move_To_Index_Max (Move = " + (oProtocolManager.model.gearIdx + 1).ToString() + ")");
							/// Thread.Sleep(200);
							RD_GearIndex = oProtocolManager.model.gearIdx + 1;
							TimerRspFail.Start();
							oProtocolManager.Shift(MoveDir.To_Smaller_Cog); //往小盤
							set_command = true;

						}

						//}
						break;
					}
				case test_step_S5.Move_Up: //往大盤(1)
					{
						//   for (int j = 1; j < oProtocolManager.model.speed; j++)
						//	{
						Debug.WriteLine("Move_Up (Move = " + (oProtocolManager.model.gearIdx - 1).ToString() + ")");
						onShow_StatusBar("Move_Up (Move = " + (oProtocolManager.model.gearIdx - 1).ToString() + ")");

						oMeter_6510.Meter_6510_start_scan();
						Thread.Sleep(30);
						int index = oProtocolManager.model.gearIdx;
						RD_GearIndex = oProtocolManager.model.gearIdx - 1;
						TimerRspFail.Start();
						oProtocolManager.Shift(MoveDir.To_Bigger_Cog);
						set_command = true;
						Thread.Sleep(1000);


						string[] Shift_Current_str = oMeter_6510.Meter_6510_get_scan_result().Replace("\r", "").Replace("\n", "").Split(',');

						for (int i = 0; i < 700; i++)
						{
							if (Shift_Current_str[i] == "9.900000E+37")
							{
								Shift_Current[oProtocolManager.model.speed - index, i] = 3;
								continue;
							}
							Shift_Current[oProtocolManager.model.speed - index, i] = decimal.Parse(Shift_Current_str[i], System.Globalization.NumberStyles.Float);
						}

						Shift_Current_title += index.ToString() + "up to" + RD_GearIndex.ToString() + ",";
						oMeter_6510.Meter_6510_get_abort_scan();						
						break;
					}
				case test_step_S5.Move_Down: //往小盤(12)
					{
						
						Debug.WriteLine("Move_Down (Move = " + (oProtocolManager.model.gearIdx + 1).ToString() + ")");
						onShow_StatusBar("Move_Down (Move = " + (oProtocolManager.model.gearIdx + 1).ToString() + ")");

						oMeter_6510.Meter_6510_start_scan();
						Thread.Sleep(30);
						int index = oProtocolManager.model.gearIdx;
						RD_GearIndex = oProtocolManager.model.gearIdx + 1;
						TimerRspFail.Start();
						oProtocolManager.Shift(MoveDir.To_Smaller_Cog);
						set_command = true;
						Thread.Sleep(1000);

						string[] Shift_Current_str = oMeter_6510.Meter_6510_get_scan_result().Replace("\r", "").Replace("\n", "").Split(',');

						for (int i = 0; i < 700; i++)
						{
							if (Shift_Current_str[i] == "9.900000E+37")
							{
								Shift_Current[oProtocolManager.model.speed + index - 2, i] = 3;
								continue;
							}
							Shift_Current[oProtocolManager.model.speed + index - 2, i] = decimal.Parse(Shift_Current_str[i], System.Globalization.NumberStyles.Float);
						}

						Shift_Current_title += index.ToString() + "down to" + RD_GearIndex.ToString() + ",";
						oMeter_6510.Meter_6510_get_abort_scan();
						
						break;
					}
                case test_step_S5.Set_SN_HWver:
                    {
                        Debug.WriteLine("Set_SN_HWver");
                        onShow_StatusBar("Set_SN_HWver");
						string prodid = Config.TestProg_NO.Substring(2);
                        string sn = SQLControl.GetNextSequence(prodid);
						string hw = Config.dtRecipe.Rows[3]["PARAM_VALUE"].ToString();
                        DateTime now = DateTime.Now;
                        string today = $"{now:yy}{MonthToAscii(now.Month)}{now:dd}"; //(now.Day + 3):D2
                        string snhwStr = "STAAA" + today + sn + hw;
                        _snhwStr = snhwStr;
                        oProtocolManager.Set_SN_HWver(snhwStr);
                        oProtocolManager.OnDisconnection();
						Thread.Sleep(100);
                        TimerReset.Start();
                        Test_Step = test_step_S5.waitConnect1; 
                        Test_Mode_Run();
                        break;
                    }
                case test_step_S5.waitConnect1:
                    {
                        Debug.WriteLine("waitConnect1");
                        onShow_StatusBar("waitConnect1");
                        TimerReset.Start();
                        break;
                    }
                case test_step_S5.Read_Info_2:
                    {
                        Debug.WriteLine("Read_Info_2");
                        onShow_StatusBar("Read_Info_2");

                        oProtocolManager.DoConnect(CAN_TYPE.CAN_20_500K);
                        break;
                    }
      //          case test_step_S5.waitConnect2:
      //              {
      //                  Debug.WriteLine("waitConnect2");
      //                  onShow_StatusBar("waitConnect2");
						//TimerReset.Start();
      //                  break;
      //              }
                case test_step_S5.Check_SN_HWver:
                    {
                        Debug.WriteLine("Check_SN_HWver");
                        onShow_StatusBar("Check_SN_HWver");
						oProtocolManager.Get_SN();
                        break;
                    }
                case test_step_S5.Output_Report:
					{
						Thread.Sleep(500);
						TimeSpan timeSpan = new TimeSpan();
						Debug.WriteLine("Output_Report");
						onShow_StatusBar("Output_Report");

						timeSpan = stopwatch.Elapsed;
						Test_End();
						if (_snhwStr != null)
						{
							SN = _snhwStr.Substring(10, 6);         // SN: "000001" (sn digit 1~6)
							HW_version = _snhwStr.Substring(16, 6); // HW: "042601"
						}
                        string result;
						test_status result_ts;
						if (no_error&& Compare_SN_HWver())
						{
							result = "PASS";
							result_ts = test_status.PASS;
						}
						else
						{
							result = "FAIL";
							result_ts = test_status.FAIL;
						}

						string report_data_text = "";
						report_data_text += DateTime.Now.ToString("yyyy_MM_dd_HH_mm_ss") + ",";
						report_data_text += OperatorNumber + ",";
						report_data_text += GearBoxSerialNumber + ",";
						report_data_text += oProtocolManager.model.speed.ToString() + ",";
						report_data_text += oProtocolManager.model.FWVersion_string + ",";
						report_data_text += timeSpan.Seconds.ToString() + ".";
						report_data_text += timeSpan.Milliseconds.ToString() + " s,";
						report_data_text += result;

						string detail_report_data_text = S5_report_title;

						detail_report_data_text += "\n";
						detail_report_data_text += report_data_text;
						detail_report_data_text += "\n"; //Environment.NewLine + Environment.NewLine;
						detail_report_data_text += "\n";
						detail_report_data_text += "Shift Current(A)";
						detail_report_data_text += Shift_Current_title + "\n"; // Environment.NewLine;
						for (int i = 0; i < 700; i++)
						{
							detail_report_data_text += i + ",";
							for (int j = 0; j < Shift_Current.GetLength(0); j++)
							{
								detail_report_data_text += Shift_Current[j, i] + ",";
							}
							detail_report_data_text += "\n"; // Environment.NewLine;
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
							sqlstr += "'" + GearBoxSerialNumber + "',";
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
							sqlstr += "'',"; //MACID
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
							string[] aryTitle = S5_report_title_db.Split(',');
							string[] aryResult = new string[aryTitle.Length];
							aryResult[0] = oProtocolManager.model.speed.ToString();
							aryResult[1] = oProtocolManager.model.FWVersion_string;
                            aryResult[2] = SN;
                            aryResult[3] = HW_version;
							if (_snhwStr != null)
							{
								aryResult[4] = _snhwStr.Substring(0, 16);
								aryResult[5] = _snhwStr.Substring(16, 6);
							}
							else
							{
                                aryResult[4] = "NULL";
                                aryResult[5] = "NULL";
                            }
								for (int i = 1; i <= aryTitle.Length; i++)
								{
									sqlstr = "";
									sqlstr += "insert into device_result(runindex, param_seq, param_item, param_value)";
									sqlstr += "values({0},";
									sqlstr += "'" + i.ToString("000") + "',";
									sqlstr += "'" + aryTitle[i - 1].ToString() + "',";
								if(aryResult[i - 1] == null)
								{
									aryResult[i - 1] = "NULL";

                                }
									sqlstr += "'" + aryResult[i - 1].ToString() + "')";
									sqlstr_list.Add(sqlstr);
								}

							sqlstr = "";
							sqlstr += "insert into device_result_S5(runindex, S5_Report)";
							sqlstr += "values({0},";
							sqlstr += "'" + detail_report_data_text + "')";
							sqlstr_list.Add(sqlstr);

							try
							{
								SQLControl.ExecuteSQL(sqlstr_list);
							}
							catch (Exception ex)
							{
								onShow_Information_Box("測試結果寫入SQL " + Config.DB_Name + " DB Error，請確認，EX：" + ex.ToString());
								// MessageBox.Show("測試結果寫入SQL " + Config.DB_Name+ " DB Error，請確認");
							}
						}
						else
						{
							onShow_Information_Box("無法連線SQL " + Config.DB_Name + " DB，測試結果無法記錄，請確認");
							// MessageBox.Show("無法連線SQL " + Config.DB_Name+ " DB，測試結果無法記錄，請確認");
						}

						if (Test_Mode == test_mode_S5.S5_test)
						{
							onShow_Information_Box("S5 Test " + result);
						}
						else
						{
							onShow_Information_Box("S5 Retest " + result);
						}
                        string inform_text = "";
                        inform_text += "耗用時間： " + timeSpan.Seconds.ToString() + "." + timeSpan.Milliseconds.ToString() + "s" + "\n";
                        inform_text += "SN： " + _snhwStr.ToString() + "\n";
                        

						onShow_Information_Box(inform_text);
						onShow_UI_Result(result_ts);
						Test_Step = test_step_S5.NULL;
						Test_Mode = test_mode_S5.NULL;
						break;
					}
			}
		}
        public bool Compare_SN_HWver()
        {
            Debug.WriteLine("---------------Compare_SN_HWver-----------------");

            if (_snhwStr.Length != 22)
            {
                Debug.WriteLine("snhwStr length error!");
                return false;
            }

            bool result = true;

            // 比對 SN (snhwStr[0]~[15] vs rspsn[0]~rspsn[15])
            for (int i = 0; i < 16; i++)
            {
                byte set = (byte)_snhwStr[i];
                if (set != oProtocolManager.model.rspsn[i])
                {
                    Debug.WriteLine($"SN[{i}] mismatch: set=0x{set:X2}('{(char)set}') rsp=0x{oProtocolManager.model.rspsn[i]:X2}('{(char)oProtocolManager.model.rspsn[i]}')");
                    result = false;
                }
            }

            // 比對 HW (snhwStr[16~21] 數值 vs rsphw[0]~rsphw[2])
            byte hw_month = (byte)int.Parse(_snhwStr.Substring(16, 2));  // month
            byte hw_year = (byte)int.Parse(_snhwStr.Substring(18, 2));  // year
            byte hw_sn = (byte)int.Parse(_snhwStr.Substring(20, 2));  // sn

            if (hw_month != oProtocolManager.model.rsphw[0])
            {
                Debug.WriteLine($"HW month mismatch: set=0x{hw_month:X2} rsp=0x{oProtocolManager.model.rsphw[0]:X2}");
                result = false;
            }
            if (hw_year != oProtocolManager.model.rsphw[1])
            {
                Debug.WriteLine($"HW year  mismatch: set=0x{hw_year:X2}({2000 + hw_year}) rsp=0x{oProtocolManager.model.rsphw[1]:X2}({2000 + oProtocolManager.model.rsphw[1]})");
                result = false;
            }
            if (hw_sn != oProtocolManager.model.rsphw[2])
            {
                Debug.WriteLine($"HW sn    mismatch: set=0x{hw_sn:X2} rsp=0x{oProtocolManager.model.rsphw[2]:X2}");
                result = false;
            }

            if (result)
                Debug.WriteLine("Compare_SN_HWver: PASS");
            else
                Debug.WriteLine("Compare_SN_HWver: FAIL");

            return result;
        }
        private char MonthToAscii(int month)
        {
            if (month >= 1 && month <= 9) return (char)('0' + month);
            if (month == 10) return 'X';
            if (month == 11) return 'Y';
            if (month == 12) return 'Z';
            return '0';
        }
        private void Test_Mode_Run()
		{
			switch (Test_Mode)
			{
				case test_mode_S5.S5_test:
				case test_mode_S5.S5_retest:
					{
						S5_test();
						break;
					}
				case test_mode_S5.NULL:
					{
						Test_End();
						Test_Step = test_step_S5.NULL;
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
			string sSTEP = ""; //目前站點(RD_S5)
			string sSTEP_REQ = ""; //前一站點(RD_S4)

			try
			{
				//取得現在站點與前一站點的測試記錄
				sqlstr = "";
				sqlstr += " select *";
				sqlstr += " from device_run";
				sqlstr += " where device_sn_m1 = '" + GearBoxSerialNumber + "'";
				sqlstr += " and PRODFLOW_ID = '" + Config.ProdFlow_ID + "'";
				sqlstr += " and charindex(STEP_ID, '" + Config.Step_ID + "," + Config.Step_ID_Req + "') > 0";
				sqlstr += " and DEL_FLAG = 'N'";
				dt = SQLControl.QuerySQL(sqlstr);
			}
			catch (Exception)
			{
				onShow_Information_Box("SQL指令無法執行完成，請確認");
				MessageBox.Show("SQL指令無法執行完成，請確認");
				return;
			}

			DataRow[] dr;
			//本站, 是否有PASS
			dr = dt.Select("Step_id = '" + Config.Step_ID + "'");
			if (dr.Length > 0)
			{
				//STEP站點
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

			Test_Mode = test_mode_S5.No_test;
			if (sSTEP == "TEST")
				Test_Mode = test_mode_S5.S5_test;
			else if (sSTEP == "RETEST")
				Test_Mode = test_mode_S5.S5_retest;

			if (Test_Mode == test_mode_S5.No_test)
			{
				Test_Step = test_step_S5.NULL;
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

		public void RD_Event(RDEvent evt)
		{
			switch (evt)
			{
				case RDEvent.InfoUpdated:
					{
						if (Test_Step == test_step_S5.Read_Info && is_read_Status == false)
						{
							Shift_Current = new decimal[(oProtocolManager.model.speed - 1) * 2, 700];
							is_read_Status = true;
							Debug.WriteLine("Read_Info (Current = " + oProtocolManager.model.gearIdx.ToString() + ")");
							onShow_StatusBar("Read_Info (Current = " + oProtocolManager.model.gearIdx.ToString() + ")");
							RD_GearIndex = oProtocolManager.model.gearIdx; //取得目前RD的GearIndex
						}
						else if (Test_Step == test_step_S5.Move_To_Index_Max)
						{
							if (set_command) //表示有下指令
							{
								if (oProtocolManager.model.gearIdx == RD_GearIndex) //符合要換檔的檔位
								{
									set_command = false;
									TimerRspFail.Stop();
									Debug.WriteLine("Move_To_Index_Max (Current = " + oProtocolManager.model.gearIdx.ToString() + ")");
									onShow_StatusBar("Move_To_Index_Max (Current = " + oProtocolManager.model.gearIdx.ToString() + ")");

									if (oProtocolManager.model.gearIdx == oProtocolManager.model.speed) //小盤                               
										Test_Step = test_step_S5.Move_Up; //往大盤

									Test_Mode_Run(); //持續test_step_S5.Move_To_Index_Max
								}
							}
						}
						else if (Test_Step == test_step_S5.Move_Up)
						{
							if (set_command) //表示有下指令
							{
								if (oProtocolManager.model.gearIdx == RD_GearIndex) //符合要換檔的檔位
								{

									TimerRspFail.Stop();
									set_command = false;

									Debug.WriteLine("Move_UP (Current = " + oProtocolManager.model.gearIdx.ToString() + ")");
									onShow_StatusBar("Move_UP (Current = " + oProtocolManager.model.gearIdx.ToString() + ")");
									if (oProtocolManager.model.gearIdx <= 1)
										Test_Step = test_step_S5.Move_Down;     //往小盤

									Test_Mode_Run();
								}
							}

						}
						else if (Test_Step == test_step_S5.Move_Down)
						{
							if (set_command) //表示有下指令
							{
								if (oProtocolManager.model.gearIdx == RD_GearIndex) //符合要換檔的檔位
								{
									TimerRspFail.Stop();
									set_command = false;

									Debug.WriteLine("Move_Down (Current = " + oProtocolManager.model.gearIdx.ToString() + ")");
									onShow_StatusBar("Move_Down (Current = " + oProtocolManager.model.gearIdx.ToString() + ")");
									if (oProtocolManager.model.gearIdx >= oProtocolManager.model.speed)
										Test_Step = test_step_S5.Set_SN_HWver;

									Test_Mode_Run();
								}
							}

						}
						else if (Test_Step == test_step_S5.Read_Info_2 && is_read_Status == false)
                        {
                            Shift_Current = new decimal[(oProtocolManager.model.speed - 1) * 2, 700];
                            is_read_Status = true;
                            Debug.WriteLine("Read_Info (Current = " + oProtocolManager.model.gearIdx.ToString() + ")");
                            onShow_StatusBar("Read_Info (Current = " + oProtocolManager.model.gearIdx.ToString() + ")");
                            RD_GearIndex = oProtocolManager.model.gearIdx; //取得目前RD的GearIndex
                        }		
							break;
					}
				case RDEvent.MacAddr:
					{
						if (Test_Step == test_step_S5.Read_Info|| Test_Step == test_step_S5.Read_Info_2)
						{
							is_read_MacAdde = true;
						}
						break;
					}
				case RDEvent.DetailInfoUpdated:
					{
						//if (Test_Step == test_step_S5.Read_Info)
						//{
						//	Test_Step++;
						//                      Test_Mode_Run();
						//}
						//else if (Test_Step == test_step_S5.NULL)
						//{
						//	Debug.WriteLine("defaultOffset:{0},userOffset:{1},encoderCalValue:{2}", oProtocolManager.model.defaultOffset, oProtocolManager.model.userOffset, oProtocolManager.model.encoderCalValue);
						//	Test_Step++;
						//                      Test_Mode_Run();
						//}
						break;
					}
				case RDEvent.Read_IdentificationData:
					{
						if (Test_Step == test_step_S5.Read_Info|| Test_Step == test_step_S5.Read_Info_2)
						{
							is_read_IdentificationData = true;
						}
						break;
					}
                case RDEvent.Read_SN1:
					{
                        if (Test_Step == test_step_S5.Check_SN_HWver)
                        {
                            is_read_SN1 = true;
                        }
                        break;
					}
                case RDEvent.Read_SN2:
                    {
                        if (Test_Step == test_step_S5.Check_SN_HWver)
                        {
                            is_read_SN2 = true;
                        }
                        break;
                    }
                case RDEvent.Read_HW:
                    {
                        if (Test_Step == test_step_S5.Check_SN_HWver)
                        {
                            is_read_HW = true;
                        }
                        break;
                    }
            }
			if (Test_Step == test_step_S5.Read_Info|| Test_Step == test_step_S5.Read_Info_2)
			{
				if (is_read_Status && is_read_MacAdde && is_read_IdentificationData)
				{
					is_read_Status = false;
					is_read_MacAdde = false;
					is_read_IdentificationData = false;
					Test_Step++;
					Test_Mode_Run();
				}

			}

            if (Test_Step == test_step_S5.Check_SN_HWver)
            {
				if(is_read_SN1 && is_read_SN2&& is_read_HW)
				{
                    is_read_SN1 = false;
                    is_read_SN2 = false;
					is_read_HW = false;
                    Test_Step++;
                    Test_Mode_Run();
                }                 
            }
        }

		private bool test_step_init()
		{
			if (!Check_Device())
			{
				Test_End();
				onShow_Information_Box("無法連接電源供應器: Device2200!");
				onShow_UI_Result(test_status.ERROR);
				// MessageBox.Show("無法連接電源供應器: Device2200!");
				Test_Mode = test_mode_S5.NULL;
				return false;
			}

			if (oMeter_6510.Connect_to_meter_6510())
			{
				oMeter_6510.Meter_6510_set_scan();
			}
			else
			{
				Test_End();
				onShow_Information_Box("無法連接DAQ6510!");
				onShow_UI_Result(test_status.ERROR);
				// MessageBox.Show("無法連接DAQ6510!");
				Test_Mode = test_mode_S5.NULL;
				return false;
			}

			try
			{
				//power on.
				oPowerSupply.Power_supply_output_on();

				//wait.
				Thread.Sleep(1000);

				//read init current.
				Init_current = oPowerSupply.Power_supply_read_curr() * 1000;
				return true;
			}
			catch
			{
				return false;
			}
		}
	}
}
