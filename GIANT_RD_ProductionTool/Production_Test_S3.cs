using System;
using System.Diagnostics;
using System.Windows;
using System.Threading;
using System.Linq;
using System.IO;
using CustomExtensions;
using System.Runtime.Intrinsics.X86;
using System.Data;
using System.Collections.Generic;

namespace testwork
{
	public enum test_mode_S3
	{
		NULL,
		S3_test,
		S3_retest,
		No_test
	}
	public enum test_step_S3
	{
		Init,
		Read_Info,
		Store_Offset,
		Get_Encoder_Value_1,
		Custom_Output,
		Get_Encoder_Value_2,
		Check_Current,
		Output_Report,
		NULL
	}

	internal class Production_Test_S3 : Production_Test
	{
		public override event ShowUIResult_Event_Handler onShow_UI_Result;
		public override event ShowInformationBox_Event_Handler onShow_Information_Box;
		public override event ShowStatusBar_Event_Handler onShow_StatusBar;
		public override event RunTestTimer_Event_Handler onRunTestTimer;

		PowerSupply oPowerSupply = new PowerSupply();
		Meter_6510 oMeter_6510 = new Meter_6510();
		private ProtocolManager oProtocolManager = new ProtocolManager();

		Stopwatch stopwatch = new Stopwatch();
		System.Timers.Timer TimerOut;

		test_mode_S3 Test_Mode;
		test_step_S3 Test_Step;

		bool no_error = false;
		string fail_msg = "";

		const string S3_report_title_db = "Encoder magnet,Motor dir,Current Max (A),Current min,Current Avg (A),Encoder_Value_1,Encoder_Value_2";

		string[] motor_current_str = new string[700];
		decimal[] motor_current_val = new decimal[700];
		decimal motor_current_max;
		decimal motor_current_min;
		decimal motor_current_avg;

		int Encoder_Value_1;
		int Encoder_Value_2;

		bool motor_dir_test = false;
		bool sensorstate = false;

		bool is_read_Status = false;
		bool is_read_MacAdde = false;
		bool is_read_IdentificationData = false;

		decimal Init_current;

		public Production_Test_S3()
		{
			oProtocolManager.onRD_Event += RD_Event;

			//set timer
			TimerOut = new System.Timers.Timer(15000);
			TimerOut.Elapsed += new System.Timers.ElapsedEventHandler(TimerOut_Interval);
		}

		private void TimerOut_Interval(Object sender, System.Timers.ElapsedEventArgs e)
		{
			//Test_End();
			//onShow_Information_Box("Test Time Out!");
			//onShow_UI_Result(test_status.ERROR);
			//MessageBox.Show("Test Time Out!");
			//Test_Mode = test_mode_S3.NULL;

			no_error = false;
			fail_msg = "Test Time Out!";
			onShow_Information_Box("Test Time Out!");
			onShow_UI_Result(test_status.ERROR);
			if ((Test_Step != test_step_S3.NULL) && (Test_Step != test_step_S3.Output_Report))
			{
				Test_Step = test_step_S3.Output_Report;
				Test_Mode_Run();
			}
		}
		public override void New_Default_Config()
		{

			if (Config.dtRecipe.Rows.Count == 0)
			{
				Config.dtRecipe.Rows.Add("001", "VOLTAGE", "12");
				Config.dtRecipe.Rows.Add("002", "CURRENT", "3");
				Config.dtRecipe.Rows.Add("003", "CURRENT MAX", "1.7M");
				Config.dtRecipe.Rows.Add("004", "CURRENT MIN", "0.005M");
				Config.dtRecipe.Rows.Add("005", "CURRENT AVG", "0.05M");
				Config.dtRecipe.Rows.Add("006", "CURRENT ERROR RANGE", "0.01M");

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

			Test_Step = test_step_S3.Init;
			//Test_Step = test_step_S3.Output_Report;

			no_error = true;
			fail_msg = "";

			Init_current = 0;

			is_read_Status = false;
			is_read_MacAdde = false;
			is_read_IdentificationData = false;

			sensorstate = false;

			Encoder_Value_1 = 0;
			Encoder_Value_2 = 0;

			oProtocolManager.model = new RDModel();
			//oProtocolManager.model.FWVersion = 0;
			oProtocolManager.model.sensorState = (int)(Generic_Protocol.SensorState.I2CAckBit | Generic_Protocol.SensorState.MagnetBit);
			oProtocolManager.model.gaps = new int[11];
			oProtocolManager.model.positions = new int[12];

			//oProtocolManager.Bosch = new Bosch_Can_FD.BoschModel();

			Array.Clear(motor_current_str, 0, motor_current_str.Length);
			Array.Clear(motor_current_val, 0, motor_current_val.Length);
		}

		public void Test_End()
		{
			TimerOut.Stop();
			stopwatch.Stop();
			onRunTestTimer(false);
			oProtocolManager.OnDisconnection();
			oPowerSupply.Power_supply_output_off();
			//oMeter_6510.Disconnect_to_meter_6510();
			dtEndDate = DateTime.Now;
		}
		private void S3_test()
		{
			switch (Test_Step)
			{
				case test_step_S3.Init:
					{
						Debug.WriteLine("Init");
						onShow_StatusBar("Init - " + SerialNumber);

						if (test_step_init())
						{
							Test_Step = test_step_S3.Read_Info;
							Test_Mode_Run();
						}
						break;
					}
				case test_step_S3.Read_Info:
					{
						Debug.WriteLine("Read_Info");
						onShow_StatusBar("Read_Info");

						oProtocolManager.DoConnect(CAN_TYPE.CAN_20_500K);
						break;
					}
				case test_step_S3.Store_Offset:
					{
						Debug.WriteLine("Store_Offset");
						onShow_StatusBar("Store_Offset");
						oProtocolManager.SetDefaultOffsetAtIdx5();
						//Thread.Sleep(300);
						Test_Step = test_step_S3.Get_Encoder_Value_1;
						Test_Mode_Run();
						break;
					}
				case test_step_S3.Get_Encoder_Value_1:
					{
						Debug.WriteLine("Get_Encoder_Value_1");
						onShow_StatusBar("Get_Encoder_Value_1");
						//oProtocolManager.RequestDetailInfo();

						break;
					}
				case test_step_S3.Custom_Output:
					{
						Debug.WriteLine("Custom_Output");
						onShow_StatusBar("Custom_Output - Move To Smaller_Cog 50!");
						oProtocolManager.CustomOutput(MoveDir.To_Smaller_Cog, 50, 100, false);
						//Thread.Sleep(300);
						Test_Step = test_step_S3.Get_Encoder_Value_2;
						Test_Mode_Run();
						break;
					}
				case test_step_S3.Get_Encoder_Value_2:
					{
						Debug.WriteLine("Get_Encoder_Value_2");
						onShow_StatusBar("Get_Encoder_Value_2");
						//oProtocolManager.RequestDetailInfo();
						break;
					}
				case test_step_S3.Check_Current:
					{
						Debug.WriteLine("Check_Current");
						onShow_StatusBar("Check_Current - Move To Smaller_Cog 1000!");
						oMeter_6510.Meter_6510_start_scan();
						Thread.Sleep(30);
						oProtocolManager.CustomOutput(MoveDir.To_Smaller_Cog, 1000, 100, false);
						Thread.Sleep(3000);
						motor_current_str = oMeter_6510.Meter_6510_get_scan_result().Replace("\r", "").Replace("\n", "").Split(',');
						for (int i = 0; i < 700; i++)
						{
							if (motor_current_str[i] == "9.900000E+37")
							{
								motor_current_val[i] = 3;
								continue;
							}
							motor_current_val[i] = decimal.Parse(motor_current_str[i], System.Globalization.NumberStyles.Float);
						}
						motor_current_max = motor_current_val.Max();
						motor_current_min = motor_current_val.Min();
						motor_current_avg = motor_current_val.SubArray(550, 100).Average();

						oMeter_6510.Meter_6510_get_abort_scan();

						onShow_StatusBar("Check_Current - Move To Bigger_Cog 1050!");
						oProtocolManager.CustomOutput(MoveDir.To_Bigger_Cog, 1050, 100, false);

						Thread.Sleep(1000);

						Test_Step = test_step_S3.Output_Report;
						Test_Mode_Run();
						break;
					}
				case test_step_S3.Output_Report:
					{
						TimeSpan timeSpan = new TimeSpan();
						Debug.WriteLine("Output_Report");
						onShow_StatusBar("Output_Report");

						decimal current_avg_max = Convert.ToDecimal(GetParam_Value("CURRENT AVG")) + Convert.ToDecimal(GetParam_Value("CURRENT ERROR RANGE"));
						decimal current_avg_min = Convert.ToDecimal(GetParam_Value("CURRENT AVG")) - Convert.ToDecimal(GetParam_Value("CURRENT ERROR RANGE"));

						timeSpan = stopwatch.Elapsed;
						Test_End();
						string magnet_status;
						if ((oProtocolManager.model.sensorState & (int)(Generic_Protocol.SensorState.I2CAckBit | Generic_Protocol.SensorState.MagnetBit)) == 0)
						{
							sensorstate = true;
							magnet_status = "PASS";
						}
						else
						{
							sensorstate = false;
							magnet_status = oProtocolManager.model.encoderStateStr;
						}
						//if ((Encoder_Value_2 - Encoder_Value_1) > 100)
						if ((Encoder_Value_2 - Encoder_Value_1) >= 95) //20241212 泊毅:調整為95後觀察
						{
							motor_dir_test = true;
						}
						else
						{
							motor_dir_test = false;
						}
						bool check_current_pass = true;
						if (motor_current_max > Convert.ToDecimal(GetParam_Value("CURRENT MAX")))
						{
							check_current_pass = false;
							onShow_Information_Box("電流過高");
						}

						if (motor_current_min < Convert.ToDecimal(GetParam_Value("CURRENT MIN")))
						{
							check_current_pass = false;
							onShow_Information_Box("電流過低");
						}

						if (motor_current_avg < current_avg_min || motor_current_avg > current_avg_max)
						{
							check_current_pass = false;
							onShow_Information_Box("平均電流超過範圍");
						}


						string result;
						test_status result_ts;
						if (sensorstate && motor_dir_test && check_current_pass && no_error)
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
							sqlstr += "'" + SerialNumber + "',";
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
							string[] aryTitle = S3_report_title_db.Split(',');
							string[] aryResult = new string[aryTitle.Length];
							aryResult[0] = bool_to_result(sensorstate);
							aryResult[1] = bool_to_result(motor_dir_test);
							aryResult[2] = motor_current_max.ToString("0.00000");
							aryResult[3] = motor_current_min.ToString("0.00000");
							aryResult[4] = motor_current_avg.ToString("0.00000");
							aryResult[5] = Encoder_Value_1.ToString();
							aryResult[6] = Encoder_Value_2.ToString();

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

						if (Test_Mode == test_mode_S3.S3_test)
						{
							onShow_Information_Box("S3 Test " + result);
						}
						else
						{
							onShow_Information_Box("S3 Retest " + result);
						}

						string inform_text = "";
						inform_text += "耗用時間： " + timeSpan.Seconds.ToString() + "." + timeSpan.Milliseconds.ToString() + "s" + "\n";
						inform_text += "編碼器磁鐵： " + magnet_status + "\n";
						inform_text += "馬達方向： " + bool_to_result(motor_dir_test) + "\n";
						inform_text += "最大電流值(A)： " + motor_current_max.ToString("0.00000") + "\n";
						inform_text += "最小電流值(A)： " + motor_current_min.ToString("0.00000") + "\n";
						inform_text += "平均電流值(A)： " + motor_current_avg.ToString("0.00000") + "\n";
						inform_text += "Encoder_Value_1： " + Encoder_Value_1.ToString() + "\n";
						inform_text += "Encoder_Value_2： " + Encoder_Value_2.ToString() + "\n";


						onShow_Information_Box(inform_text);
						onShow_UI_Result(result_ts);
						Test_Step = test_step_S3.NULL;
						Test_Mode = test_mode_S3.NULL;
						break;
					}
			}
		}
		private void Test_Mode_Run()
		{
			switch (Test_Mode)
			{
				case test_mode_S3.S3_test:
				case test_mode_S3.S3_retest:
					{
						S3_test();
						break;
					}
				case test_mode_S3.NULL:
					{
						Test_End();
						Test_Step = test_step_S3.NULL;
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

			//先作前二站的處理
			string[] aryStep_ID_Req = Config.Step_ID_Req.Split(";");
			string[] aryDB_IP_Req = Config.DB_IP_Req.Split(";");

			//===========================================
			// 判斷 本站與前二站的測試狀況
			//===========================================
			string sSTEP = "";      //目前站點RD_S3
			string sSTEP_REQ_S1 = ""; //前一站點RD_S1
			string sSTEP_REQ_S2 = ""; //前一站點RD_S2

			try
			{
				//取得現在站點與前一站點的測試記錄
				sqlstr = "";
				sqlstr += " select *";
				sqlstr += " from device_run";
				sqlstr += " where (device_sn_m1 = '" + SerialNumber + "'";
				//sqlstr += "     or device_sn_m2 = '" + SerialNumber + "'";
				sqlstr += "     or device_sn_m1 = '" + GearBoxSerialNumber + "')";
				//sqlstr += "     or device_sn_m2 = '" + GearBoxSerialNumber + "')";
				sqlstr += " and PRODFLOW_ID = '" + Config.ProdFlow_ID + "'";
				sqlstr += " and charindex(STEP_ID, '" + Config.Step_ID + ";" + Config.Step_ID_Req + "') > 0";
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
				if (dr.Length > 0)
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
			//前二站，是否有PASS
			if (Config.DB_Name == Config.PROD_DB && sSTEP != "PASS" && Config.Step_ID_Req.Length > 0)
			{

				for (int i = 0; i < aryStep_ID_Req.Length; i++)
				{
					dr = dt.Select("Step_id = '" + aryStep_ID_Req[i] + "' and result='PASS'");
					if (dr.Length > 0)
					{
						if (aryStep_ID_Req[i] == "RD_S1")
							sSTEP_REQ_S1 = "PASS";
						else
							sSTEP_REQ_S2 = "PASS";
					}
					else //Server端記錄STEP_REQ無通過測試,故需至STEP_REQ的Local DB再作confirm
					{
						SQLManager oDB_Req = new SQLManager();
						DataTable dtReq = new DataTable();
						oDB_Req.SetConn(aryDB_IP_Req[i], Config.DB_Name);
						try
						{
							dtReq = oDB_Req.QuerySQL(sqlstr);
						}
						catch (Exception)
						{
							onShow_Information_Box("無法連線Local資料庫(" + aryDB_IP_Req[i] + "," + Config.DB_Name + ")，前一站測試結果無法得知，請確認!!");
							MessageBox.Show("無法連線Local資料庫(" + aryDB_IP_Req[i] + "," + Config.DB_Name + ")，前一站測試結果無法得知，請確認!!");
							return;
						}

						if (dtReq != null && dtReq.Rows.Count > 0)
						{

							DataRow[] drReq;
							drReq = dtReq.Select("Step_id = '" + aryStep_ID_Req[i] + "' and result='PASS'"); //有STEP_REQ資料
							if (dt != null && drReq.Length > 0)
							{
								if (aryStep_ID_Req[i] == "RD_S1")
									sSTEP_REQ_S1 = "PASS";
								else
									sSTEP_REQ_S2 = "PASS";
							}
						}
					}

					if (aryStep_ID_Req[i] == "RD_S1")
					{
						if (sSTEP_REQ_S1 != "PASS")
						{
							onShow_Information_Box("未通過RD_S1");
							onShow_UI_Result(test_status.FAIL);
							return;
						}
					}
					else if (aryStep_ID_Req[i] == "RD_S2")
					{
						if (sSTEP_REQ_S2 != "PASS")
						{
							onShow_Information_Box("未通過RD_S2");
							onShow_UI_Result(test_status.FAIL);
							return;
						}
					}
				}
			} //正式區

			//測試區, 不限制測試次數(PASS還是可以重覆測試)
			if (Config.DB_Name == Config.TEST_DB && sSTEP == "PASS")
			{
				sSTEP = "RETEST";
			}

			Test_Mode = test_mode_S3.No_test;
			if (sSTEP == "TEST")
				Test_Mode = test_mode_S3.S3_test;
			else if (sSTEP == "RETEST")
				Test_Mode = test_mode_S3.S3_retest;

			if (Test_Mode == test_mode_S3.No_test)
			{
				Test_Step = test_step_S3.NULL;
				onShow_UI_Result(test_status.PASS);
				onShow_Information_Box("測試品已測試通過");
				MessageBox.Show("測試品已測試通過");
				return;
			}

			//===========================================
			// 正式區, 從歷程的記錄取得 齒輪箱與PCBA的對應記錄
			//===========================================
			string sGBNumber = "";   //齒輪箱號碼
			string sPCBANumber = ""; //PCBA號碼

			if (Config.DB_Name == Config.PROD_DB)
			{
				// 1. 從PCBA序號比對作查看
				try
				{
					sqlstr = "";
					sqlstr += " select distinct device_sn_m1";
					sqlstr += " from device_run";
					sqlstr += " where device_sn_m2 = '" + SerialNumber + "'";  //以PCBA作查看
					sqlstr += " and step_id = '" + Config.Step_ID + "'";
					sqlstr += " and len(device_sn_m1) > 0";
					sqlstr += " and DEL_FLAG = 'N'";

					dt = SQLControl.QuerySQL(sqlstr);
				}
				catch (Exception)
				{
					onShow_Information_Box("SQL指令無法執行完成，請確認");
					MessageBox.Show("SQL指令無法執行完成，請確認");
					return;
				}

				if (dt != null && dt.Rows.Count > 0)
				{
					sGBNumber = dt.Rows[0]["device_sn_m1"].ToString();
				}
				else
				{
					SQLManager oDB_Req = new SQLManager();
					DataTable dtReq = new DataTable();
					oDB_Req.SetConn(aryDB_IP_Req[aryDB_IP_Req.Length - 1], Config.DB_Name);
					try
					{
						dtReq = oDB_Req.QuerySQL(sqlstr);
					}
					catch (Exception)
					{
						onShow_Information_Box("無法連線Local資料庫(" + aryDB_IP_Req[aryDB_IP_Req.Length - 1] + "," + Config.DB_Name + ")，前一站測試結果無法得知，請確認!!");
						MessageBox.Show("無法連線Local資料庫(" + aryDB_IP_Req[aryDB_IP_Req.Length - 1] + "," + Config.DB_Name + ")，前一站測試結果無法得知，請確認!!");
						return;
					}

					if (dtReq != null && dtReq.Rows.Count > 0)
						sGBNumber = dtReq.Rows[0]["device_sn_m1"].ToString();
				}

				// 2. 從齒輪箱比對作查看
				try
				{
					sqlstr = "";
					sqlstr += " select distinct device_sn_m2";
					sqlstr += " from device_run";
					sqlstr += " where device_sn_m1 = '" + GearBoxSerialNumber + "'"; //以齒輪箱作查看
					sqlstr += " and step_id = '" + Config.Step_ID + "'";
					sqlstr += " and len(device_sn_m2) > 0";
					sqlstr += " and DEL_FLAG = 'N'";

					dt = SQLControl.QuerySQL(sqlstr);
				}
				catch (Exception)
				{
					onShow_Information_Box("SQL指令無法執行完成，請確認");
					MessageBox.Show("SQL指令無法執行完成，請確認");
					return;
				}
				if (dt != null && dt.Rows.Count > 0)
				{
					sPCBANumber = dt.Rows[0]["device_sn_m2"].ToString();
				}

				//3. 比對
				if (sGBNumber.Length > 0 && sPCBANumber.Length > 0)
				{
					if (!(GearBoxSerialNumber == sGBNumber && SerialNumber == sPCBANumber))
					{
						onShow_Information_Box("PCBA與齒輪箱組合不符");
						onShow_UI_Result(test_status.FAIL);
						return;
					}
				}

				//  PCBA無對應馬達             齒輪箱有對應齒輪箱
				if (sPCBANumber.Length == 0 && sGBNumber.Length > 0)
				{
					onShow_Information_Box("齒輪箱已存在組成表中");
					onShow_UI_Result(test_status.FAIL);
					return;
				} //PCBA有對應馬達             齒輪箱無對應齒輪箱
				if (sPCBANumber.Length > 0 && sGBNumber.Length == 0)
				{
					onShow_Information_Box("PCBA已存在組成表中");
					onShow_UI_Result(test_status.FAIL);
					return;
				}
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
						if (Test_Step == test_step_S3.Read_Info)
						{
							is_read_Status = true;
						}
						break;
					}
				case RDEvent.MacAddr:
					{
						if (Test_Step == test_step_S3.Read_Info)
						{
							is_read_MacAdde = true;
						}
						break;
					}
				case RDEvent.DetailInfoUpdated:
					{
						if (Test_Step == test_step_S3.Get_Encoder_Value_1)
						{
							Encoder_Value_1 = oProtocolManager.model.encoderCalValue;
							Test_Step++;
							Test_Mode_Run();
						}
						else if (Test_Step == test_step_S3.Get_Encoder_Value_2)
						{
							Encoder_Value_2 = oProtocolManager.model.encoderCalValue;
							Test_Step++;
							Test_Mode_Run();
						}
						break;
					}
				case RDEvent.Read_IdentificationData:
					{
						if (Test_Step == test_step_S3.Read_Info)
						{
							is_read_IdentificationData = true;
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
				Test_Mode = test_mode_S3.NULL;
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
				//MessageBox.Show("無法連接DAQ6510!");
				Test_Mode = test_mode_S3.NULL;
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

namespace CustomExtensions
{
	public static class ArrayExtension
	{
		// This is the extension method.
		// The first parameter takes the "this" modifier
		// and specifies the type for which the method is defined.
		public static T[] SubArray<T>(this T[] data, int index, int length)
		{
			T[] result = new T[length];
			Array.Copy(data, index, result, 0, length);
			return result;
		}
	}
}