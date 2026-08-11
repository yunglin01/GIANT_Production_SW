using System;
using System.Diagnostics;
using System.Windows;
using System.Threading;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Data;
using System.Runtime.Intrinsics.X86;

namespace testwork
{
	public enum test_mode_S4
	{
		NULL,
		S4_test,
		S4_retest,
		No_test
	}
	public enum test_step_S4
	{
		Init,
		Read_Info,
		Set_Speed,
		Auto_Adj,
		Set_Offset_At_Idx5,
		Move_To_Index1,

        Set_Batt_Max_Volt_And_Read_Batt_Info,
        Set_Batt_Min_Volt_And_Read_Batt_Info,
        Set_Batt_Adjust,
        Set_Batt_Test_Volt_And_Read_Batt_Info,

        Output_Report,
		NULL
	}

	internal class Production_Test_S4 : Production_Test
	{
        private struct BatteryInfo
        {
            public byte batt_info_batt_level;
            public UInt16 batt_info_batt_raw;
            public Int16 batt_info_batt_adj_gain;
            public Int16 batt_info_batt_adj_offset;
            public double batt_info_batt_vol;
        }
        public override event ShowUIResult_Event_Handler onShow_UI_Result;
		public override event ShowInformationBox_Event_Handler onShow_Information_Box;
		public override event ShowStatusBar_Event_Handler onShow_StatusBar;
		public override event RunTestTimer_Event_Handler onRunTestTimer;

		PowerSupply oPowerSupply = new PowerSupply();
		HeightGage_SWISS oHeight_Gage = new HeightGage_SWISS();
		private ProtocolManager oProtocolManager = new ProtocolManager();

		Stopwatch stopwatch = new Stopwatch();
		private static System.Timers.Timer TimerOut;
		private static System.Timers.Timer AdjTimer;

		test_mode_S4 Test_Mode;
		test_step_S4 Test_Step;

		bool no_error = false;
		string fail_msg = "";

		const string S4_report_title_db = "Default offset,User offset,Encoder Cal,Height Gage,Adjust Gain,Adjust Offset,Battery level";

		decimal Indicator_value;

		int defaultOffset;
		int userOffset;
		int encoderCalValue;

		const double target = -0.64;
		const double kp = 100;
		const int idx5_encoderCalValue = 2047;

		bool is_read_Status = false;
		bool is_read_MacAdde = false;
		bool is_read_IdentificationData = false;

		decimal Init_current;


        BatteryInfo batt_info_max_volt = new BatteryInfo();
        BatteryInfo batt_info_min_volt = new BatteryInfo();
        BatteryInfo batt_info_set_adj = new BatteryInfo();
        BatteryInfo batt_info_test_volt = new BatteryInfo();
        const decimal batt_adj_max_volt = 14M;
        const decimal batt_adj_min_volt = 10M;
        const UInt16 batt_adj_max_volt_adc_target = 846;
        const UInt16 batt_adj_min_volt_adc_target = 604;

        const Int16 batt_adj_min_gain = 13107;   //16384 * 0.8
        const Int16 batt_adj_max_gain = 19661;  //16384 * 1.2

        const Int16 batt_adj_min_offset = -50;
        const Int16 batt_adj_max_offset = 50;

        const decimal batt_adj_test_volt = 12M;
        const byte batt_adj_test_batt_level = 50;

        Int16 batt_adj_gain = 0;
        Int16 batt_adj_offset = 0;
        public Production_Test_S4()
		{
			oProtocolManager.onRD_Event += new ProtocolManager.OnRDEvent_Event_Handler(RD_Event);

			//set timer
			TimerOut = new System.Timers.Timer(60000);
			TimerOut.Elapsed += new System.Timers.ElapsedEventHandler(TimerOut_Interval);

			AdjTimer = new System.Timers.Timer(350);
			AdjTimer.Elapsed += new System.Timers.ElapsedEventHandler(AdjTimer_Interval);
		}

		private void TimerOut_Interval(Object sender, System.Timers.ElapsedEventArgs e)
		{
			//Test_End();
			//onShow_Information_Box("Test Time Out!");
			//onShow_UI_Result(test_status.ERROR);
			//MessageBox.Show("Test Time Out!");
			//Test_Mode = test_mode_S4.NULL;

			no_error = false;
			fail_msg = "Test Time Out!";
			onShow_Information_Box("Test Time Out!");
			onShow_UI_Result(test_status.ERROR);
			if ((Test_Step != test_step_S4.NULL) && (Test_Step != test_step_S4.Output_Report))
			{
				Test_Step = test_step_S4.Output_Report;
				Test_Mode_Run();
			}
		}

		private void AdjTimer_Interval(object sender, System.Timers.ElapsedEventArgs e)
		{
			if (Test_Step == test_step_S4.Auto_Adj)
				Test_Mode_Run();
		}

		public override void New_Default_Config()
		{

			if (Config.dtRecipe.Rows.Count == 0)
			{
				Config.dtRecipe.Rows.Add("001", "VOLTAGE", "12");
				Config.dtRecipe.Rows.Add("002", "CURRENT", "3");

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

			Test_Step = test_step_S4.Init;
			// Test_Step = test_step_S4.Output_Report;

			no_error = true;
			fail_msg = "";

			is_read_Status = false;
			is_read_MacAdde = false;
			is_read_IdentificationData = false;

			Indicator_value = 0;

			defaultOffset = 0;
			userOffset = 0;
			encoderCalValue = 0;

			oProtocolManager.model = new RDModel();
			// oProtocolManager.model.FWVersion = 0;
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
		private void S4_test()
		{
			switch (Test_Step)
			{
				case test_step_S4.Init:
					{
						Debug.WriteLine("Init");
						onShow_StatusBar("Init - " + GearBoxSerialNumber);

						if (test_step_init())
						{
							Test_Step = test_step_S4.Read_Info;
							Test_Mode_Run();
						}
						break;
					}
				case test_step_S4.Read_Info:
					{
						Debug.WriteLine("Read_Info");
						onShow_StatusBar("Read_Info");
						oProtocolManager.DoConnect(CAN_TYPE.CAN_20_500K);
						break;
					}
				case test_step_S4.Set_Speed:
					{
						Debug.WriteLine("Set_Speed");
						onShow_StatusBar("Set_Speed");
						oProtocolManager.SetDefaultOffsetAtIdx5();

						for (int i = 0; i < 3; i++)
						{
							oProtocolManager.Shift(MoveDir.To_Smaller_Cog);
							Thread.Sleep(500);
						}
						Thread.Sleep(3000);
						Test_Step = test_step_S4.Auto_Adj;
                        Test_Mode_Run();
                        AdjTimer.Start();
                        break;
					}
				case test_step_S4.Auto_Adj:
					{
						Debug.WriteLine("Auto_Adj");
						onShow_StatusBar("Auto_Adj");
						MoveDir moveDir;
						double error_current;
						double output;

						Indicator_value = oHeight_Gage.Request_Measure_value();
						Debug.WriteLine("Indicator_value = " + Indicator_value);

						if (Indicator_value == 9999)
							return; // timer out

						error_current = target - (double)Indicator_value;
#if false
						output = (int)(kp * error_current);

						if (output > 0) moveDir = MoveDir.UP;
						else moveDir = MoveDir.DOWN;

						output = Math.Abs(output);
						Debug.WriteLine("output:{0}", output);

						if (output > 100) output = 100;
						if (output < 15) output = 15;

						if (-0.01 <= error_current && error_current <= 0.01)
						{
							AdjTimer.Stop();
							Test_Step = test_step_S4.Set_Offset_At_Idx5;
							goto case test_step_S4.Set_Offset_At_Idx5;
						}
						else
						{
							oProtocolManager.CustomOutput(moveDir, 10, (int)output, false);
						}
#else
						if (error_current > 0)
							moveDir = MoveDir.To_Bigger_Cog;
						else
							moveDir = MoveDir.To_Smaller_Cog;

						double error_current_abs = Math.Abs(error_current);
						if (error_current_abs > 1.5)
						{
							Debug.WriteLine("error_current_abs > 1.5");
							oProtocolManager.CustomOutput(moveDir, 25, 100, false);
						}
						else if (error_current_abs > 0.1)
						{
							Debug.WriteLine("error_current_abs > 0.1");
							oProtocolManager.CustomOutput(moveDir, 5, 50, false);
						}
						else if (error_current_abs > 0.01)
						{
							Debug.WriteLine("error_current_abs > 0.01");
							oProtocolManager.CustomOutput(moveDir, 1, 60, false);
						}
						else if (error_current_abs <= 0.01)
						{
							AdjTimer.Stop();
							Test_Step = test_step_S4.Set_Offset_At_Idx5;
							Test_Mode_Run();
						}
#endif
						break;
					}
				case test_step_S4.Set_Offset_At_Idx5:
					{
						Debug.WriteLine("SetOffsetAtIdx5");
						onShow_StatusBar("SetOffsetAtIdx5");
						oProtocolManager.SetDefaultOffsetAtIdx5();
						break;
					}
				case test_step_S4.Move_To_Index1:
					{
						Debug.WriteLine("Move_To_Index1");
						onShow_StatusBar("Move_To_Index1");
						for (int i = 0; i < 3; i++)
						{
							oProtocolManager.Shift(MoveDir.To_Smaller_Cog);
							Thread.Sleep(500);
						}
						Thread.Sleep(3000);
						Test_Step = test_step_S4.Output_Report;
						Test_Mode_Run();
						break;
					}

                case test_step_S4.Set_Batt_Max_Volt_And_Read_Batt_Info:
                    {
                        Debug.WriteLine("flow - Set_Batt_Max_Volt_And_Read_Batt_Info");
                        onShow_StatusBar("Set_Batt_Max_Volt_And_Read_Batt_Info");
                        oPowerSupply.Power_supply_start_custom(batt_adj_max_volt.ToString(), GetParam_Value("CURRENT"));
                        Thread.Sleep(2000);
                        oProtocolManager.GetBattInfo();
                        break;
                    }
                case test_step_S4.Set_Batt_Min_Volt_And_Read_Batt_Info:
                    {
                        Debug.WriteLine("flow - Set_Batt_Min_Volt_And_Read_Batt_Info");
                        onShow_StatusBar("Set_Batt_Min_Volt_And_Read_Batt_Info");
                        oPowerSupply.Power_supply_start_custom(batt_adj_min_volt.ToString(), GetParam_Value("CURRENT"));
                        Thread.Sleep(2000);
                        oProtocolManager.GetBattInfo();
                        break;
                    }
                case test_step_S4.Set_Batt_Adjust:
                    {
                        Debug.WriteLine("flow - Set_Batt_Adjust");
                        onShow_StatusBar("Set_Batt_Adjust");

                        decimal gain_decimal = (decimal)(batt_adj_max_volt_adc_target - batt_adj_min_volt_adc_target) * 16384
                            / (batt_info_max_volt.batt_info_batt_raw - batt_info_min_volt.batt_info_batt_raw);
                        batt_adj_gain = (short)Math.Round(gain_decimal, MidpointRounding.AwayFromZero);

                        decimal offset_double = batt_adj_max_volt_adc_target - gain_decimal * batt_info_max_volt.batt_info_batt_raw / 16384;
                        batt_adj_offset = (short)Math.Round(offset_double, MidpointRounding.AwayFromZero);

                        onShow_StatusBar(string.Format("batt_info_max_volt.batt_info_batt_raw:{0}, batt_info_min_volt.batt_info_batt_raw:{1}",
                            batt_info_max_volt.batt_info_batt_raw, batt_info_min_volt.batt_info_batt_raw));
                        onShow_StatusBar(string.Format("batt_adj_gain:{0}, batt_adj_offset:{1}", batt_adj_gain, batt_adj_offset));

                        if (batt_adj_min_gain <= batt_adj_gain && batt_adj_gain <= batt_adj_max_gain &&
                            batt_adj_min_offset <= batt_adj_offset && batt_adj_offset <= batt_adj_max_offset)
                        {
                            oProtocolManager.SetBattAdjust(batt_adj_gain, batt_adj_offset);
                        }
                        else
                        {
                            onShow_Information_Box(string.Format("電池校正值超過範圍 Gain:{0}, Offset:{1}", batt_adj_gain, batt_adj_offset));
                            onShow_UI_Result(test_status.ERROR);
                            Test_Mode = test_mode_S4.NULL;
                        }
                        break;
                    }
                case test_step_S4.Set_Batt_Test_Volt_And_Read_Batt_Info:
                    {
                        Debug.WriteLine("flow - Set_Batt_Test_Volt_And_Read_Batt_Info");
                        onShow_StatusBar("Set_Batt_Test_Volt_And_Read_Batt_Info");
                        oPowerSupply.Power_supply_start_custom(batt_adj_test_volt.ToString(), GetParam_Value("CURRENT"));
                        Thread.Sleep(2000);
                        oProtocolManager.GetBattInfo();
                        break;
                    }
                case test_step_S4.Output_Report:
					{
						TimeSpan timeSpan = new TimeSpan();
						Debug.WriteLine("Output_Report");
						onShow_StatusBar("Output_Report");

						timeSpan = stopwatch.Elapsed;
						Test_End();

						bool Check_encoder_Value = false;
						if (encoderCalValue == idx5_encoderCalValue) //2403
							Check_encoder_Value = true;

						bool Check_Indicator_value = false;
						if ((decimal)(target - 0.01) <= Indicator_value && Indicator_value <= (decimal)(target + 0.01)) //target -1.4
							Check_Indicator_value = true;

                        bool Check_Batt_Adj = false;
						//V01.01以上電池電壓校正

						if (batt_info_test_volt.batt_info_batt_adj_gain == batt_adj_gain &&
						batt_info_test_volt.batt_info_batt_adj_offset == batt_adj_offset &&
						Math.Abs(batt_info_test_volt.batt_info_batt_level - batt_adj_test_batt_level) <= 1)
						{
							Check_Batt_Adj = true;
						}
                        
                        string result;
						test_status result_ts;
						if (Check_encoder_Value && Check_Indicator_value && Check_Batt_Adj&& no_error)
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
							sqlstr += "'',"; //MAC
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
							string[] aryTitle = S4_report_title_db.Split(',');
							string[] aryResult = new string[aryTitle.Length];
							aryResult[0] = defaultOffset.ToString();
							aryResult[1] = userOffset.ToString();
							aryResult[2] = encoderCalValue.ToString();
							aryResult[3] = Indicator_value.ToString("0.00");

                            aryResult[4] = batt_info_test_volt.batt_info_batt_adj_gain.ToString();
                            aryResult[5] = batt_info_test_volt.batt_info_batt_adj_offset.ToString();
                            aryResult[6] = batt_info_test_volt.batt_info_batt_level.ToString();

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


						if (Test_Mode == test_mode_S4.S4_test)
						{
							onShow_Information_Box("S4 Test " + result);
						}
						else
						{
							onShow_Information_Box("S4 Retest " + result);
						}

						string inform_text = "";
						inform_text += "耗用時間： " + timeSpan.Seconds.ToString() + "." + timeSpan.Milliseconds.ToString() + "s" + "\n";
						inform_text += "Default offset： " + defaultOffset.ToString() + "\n";
						inform_text += "User offset： " + userOffset.ToString() + "\n";
						inform_text += "Encoder Cal： " + encoderCalValue.ToString() + "\n";
						inform_text += "Height Gage： " + Indicator_value.ToString();

						onShow_Information_Box(inform_text);
						onShow_UI_Result(result_ts);
						Test_Step = test_step_S4.NULL;
						Test_Mode = test_mode_S4.NULL;
						break;
					}
			}
		}
		private void Test_Mode_Run()
		{
			switch (Test_Mode)
			{
				case test_mode_S4.S4_test:
				case test_mode_S4.S4_retest:
					{
						S4_test();
						break;
					}
				case test_mode_S4.NULL:
					{
						Test_End();
						Test_Step = test_step_S4.NULL;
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
			string sSTEP = "";     //目前站點(RD_S4)
			string sSTEP_REQ = ""; //前一站點(RD_S3_5)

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
			} //正式區

			//測試區, 不限制測試次數(PASS還是可以重覆測試)
			if (Config.DB_Name == Config.TEST_DB && sSTEP == "PASS")
			{
				sSTEP = "RETEST";
			}

			Test_Mode = test_mode_S4.No_test;
			if (sSTEP == "TEST")
				Test_Mode = test_mode_S4.S4_test;
			else if (sSTEP == "RETEST")
				Test_Mode = test_mode_S4.S4_retest;

			if (Test_Mode == test_mode_S4.No_test)
			{
				Test_Step = test_step_S4.NULL;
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
						if (Test_Step == test_step_S4.Read_Info)
						{
							is_read_Status = true;
						}
						break;
					}
				case RDEvent.MacAddr:
					{
						if (Test_Step == test_step_S4.Read_Info)
						{
							is_read_MacAdde = true;
						}
						break;
					}
				case RDEvent.DetailInfoUpdated:
					{
						if (Test_Step == test_step_S4.Set_Offset_At_Idx5)
						{
							Debug.WriteLine("defaultOffset:{0},userOffset:{1},encoderCalValue:{2}", oProtocolManager.model.defaultOffset, oProtocolManager.model.userOffset, oProtocolManager.model.encoderCalValue);
							defaultOffset = oProtocolManager.model.defaultOffset;
							userOffset = oProtocolManager.model.userOffset;
							encoderCalValue = oProtocolManager.model.encoderCalValue;
							Test_Step++;
							Test_Mode_Run();
						}
						break;
					}
				case RDEvent.Read_IdentificationData:
					{
						if (Test_Step == test_step_S4.Read_Info)
						{
							is_read_IdentificationData = true;
						}
						break;
					}
				case RDEvent.battery_info:
					{
						BatteryInfo BattInfo_buff = new BatteryInfo
						{
							batt_info_batt_level = oProtocolManager.model.batt_info_batt_level,
							batt_info_batt_raw = oProtocolManager.model.batt_info_batt_raw,
							batt_info_batt_adj_gain = oProtocolManager.model.batt_info_batt_adj_gain,
							batt_info_batt_adj_offset = oProtocolManager.model.batt_info_batt_adj_offset,
							batt_info_batt_vol = oProtocolManager.model.batt_info_batt_vol
						};

						if (Test_Step == test_step_S4.Set_Batt_Max_Volt_And_Read_Batt_Info)
						{
							batt_info_max_volt = BattInfo_buff;
							Test_Step++;
							Test_Mode_Run();
						}
						else if (Test_Step == test_step_S4.Set_Batt_Min_Volt_And_Read_Batt_Info)
						{
							batt_info_min_volt = BattInfo_buff;
							Test_Step++;
							Test_Mode_Run();
						}
						else if (Test_Step == test_step_S4.Set_Batt_Adjust)
						{
							batt_info_set_adj = BattInfo_buff;
							Test_Step++;
							Test_Mode_Run();
						}
						else if (Test_Step == test_step_S4.Set_Batt_Test_Volt_And_Read_Batt_Info)
						{
							batt_info_test_volt = BattInfo_buff;
							Test_Step++;
							Test_Mode_Run();
						}
						break;
					}
			}
			if (is_read_Status && is_read_MacAdde && is_read_IdentificationData)
			{
				is_read_Status = false;
				is_read_MacAdde = false;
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
				Test_Mode = test_mode_S4.NULL;
				return false;
			}

			if (!oHeight_Gage.HeightGage_Init(Config.Height_Gage_comport))
			{
				Test_End();
				onShow_Information_Box("無法連接高度規");
				onShow_UI_Result(test_status.ERROR);
				//MessageBox.Show("無法連接高度規");
				Test_Mode = test_mode_S4.NULL;
				return false;
			}

			try
			{
				//power on.
				oPowerSupply.Power_supply_output_on();

				//wait.
				Thread.Sleep(300);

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
