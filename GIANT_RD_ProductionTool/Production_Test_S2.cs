using System;
using System.Diagnostics;
using System.Windows;
using System.Threading;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Data;
using System.Runtime.Intrinsics.X86;
using System.Text.Json.Serialization;

namespace testwork
{
	public enum test_mode_S2
	{
		NULL,
		MOTRO_test,
		MOTRO_retest,
		No_test
	}
	public enum test_step_S2
	{
		Init,
		Motor_Test,
		Output_Report,
		NULL
	}

	internal class Production_Test_S2 : Production_Test
	{
		public override event ShowUIResult_Event_Handler onShow_UI_Result;
		public override event ShowInformationBox_Event_Handler onShow_Information_Box;
		public override event ShowStatusBar_Event_Handler onShow_StatusBar;
		public override event RunTestTimer_Event_Handler onRunTestTimer;

		PowerSupply oPowerSupply = new PowerSupply();
		FileManager oFileManager = new FileManager();

		Stopwatch stopwatch = new Stopwatch();
		System.Timers.Timer TimerOut;

		test_mode_S2 Test_Mode;
		test_step_S2 Test_Step;

		bool no_error = false;
		string fail_msg = "";

		const string S2_report_title_db = "Current(mA),Current Avg(mA),Current Err(mA)";

		decimal Init_current;
		decimal output_current;

		public Production_Test_S2()
		{
			//set timer
			TimerOut = new System.Timers.Timer(50000);
			TimerOut.Elapsed += new System.Timers.ElapsedEventHandler(TimerOut_Interval);
		}

		private void TimerOut_Interval(Object sender, System.Timers.ElapsedEventArgs e)
		{
			no_error = false;
			fail_msg = "Test Time Out!";
			onShow_Information_Box("Test Time Out!");
			onShow_UI_Result(test_status.ERROR);
			if ((Test_Step != test_step_S2.NULL) && (Test_Step != test_step_S2.Output_Report))
			{
				Test_Step = test_step_S2.Output_Report;
				Test_Mode_Run();
			}
		}

		public override void New_Default_Config()
		{

			if (Config.dtRecipe.Rows.Count == 0)
			{
				Config.dtRecipe.Rows.Add("001", "VOLTAGE", "9");
				Config.dtRecipe.Rows.Add("002", "CURRENT", "3");
				Config.dtRecipe.Rows.Add("003", "OUTPUT CURRENT AVERAGE", "80");
				Config.dtRecipe.Rows.Add("004", "OUTPUT CURRENT ERROR", "10");
				Config.dtRecipe.Rows.Add("005", "TEST TIME", "20000");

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

			Test_Step = test_step_S2.Init;
			// Test_Step = test_step_S2.Output_Report;

			no_error = true;
			fail_msg = "";

			Init_current = 0;
			output_current = 0;
		}
		public void Test_End()
		{
			TimerOut.Stop();
			stopwatch.Stop();
			onRunTestTimer(false);
			oPowerSupply.Power_supply_output_off();
			dtEndDate = DateTime.Now;
		}
		private void S2_test()
		{
			switch (Test_Step)
			{
				case test_step_S2.Init:
					{
						Debug.WriteLine("Init");
						onShow_StatusBar("Init - " + SerialNumber);
						if (test_step_init())
						{
							Test_Step = test_step_S2.Motor_Test;
							Test_Mode_Run();
						}
						break;
					}
				case test_step_S2.Motor_Test:
					{
						Debug.WriteLine("read output current");
						onShow_StatusBar("read output current");
						output_current = oPowerSupply.Power_supply_read_curr() * 1000;
						Test_Step = test_step_S2.Output_Report;
						Test_Mode_Run();
						break;
					}
				case test_step_S2.Output_Report:
					{
						TimeSpan timeSpan = new TimeSpan();
						Debug.WriteLine("Output_Report");
						onShow_StatusBar("Output_Report");

						decimal Output_current_max = Convert.ToDecimal(GetParam_Value("OUTPUT CURRENT AVERAGE")) + Convert.ToDecimal(GetParam_Value("OUTPUT CURRENT ERROR"));
						decimal Output_current_min = Convert.ToDecimal(GetParam_Value("OUTPUT CURRENT AVERAGE")) - Convert.ToDecimal(GetParam_Value("OUTPUT CURRENT ERROR"));

						timeSpan = stopwatch.Elapsed;
						Test_End();

						string result;
						test_status result_ts;
						if (Output_current_min <= output_current && output_current <= Output_current_max && no_error)
						{
							result = "PASS";
							result_ts = test_status.PASS;
						}
						else
						{
							result = "FAIL";
							result_ts = test_status.FAIL;
							if (output_current > Output_current_max)
							{
								onShow_Information_Box("電流過高");
							}
							if (output_current < Output_current_min)
							{
								onShow_Information_Box("電流過低");
							}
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
							string[] aryTitle = S2_report_title_db.Split(',');
							string[] aryResult = new string[aryTitle.Length];
							aryResult[0] = output_current.ToString("#0.000");
							aryResult[1] = GetParam_Value("OUTPUT CURRENT AVERAGE");
							aryResult[2] = GetParam_Value("OUTPUT CURRENT ERROR");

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
								// MessageBox.Show("測試結果寫入SQL " + Config.DB_Name+ " DB Error，請確認");
							}
						}
						else
						{
							onShow_Information_Box("無法連線SQL " + Config.DB_Name + " DB，測試結果無法記錄，請確認");
							// MessageBox.Show("無法連線SQL " + Config.DB_Name+ " DB，測試結果無法記錄，請確認");
						}

						if (Test_Mode == test_mode_S2.MOTRO_test)
						{
							onShow_Information_Box("S2 Test " + result);
						}
						else
						{
							onShow_Information_Box("S2 Retest " + result);
						}

						string inform_text = "";
						inform_text += "耗用時間： " + timeSpan.Seconds.ToString() + "." + timeSpan.Milliseconds.ToString() + "s" + "\n";
						inform_text += "工作電流： " + Init_current + " mA";

						onShow_Information_Box(inform_text);
						onShow_UI_Result(result_ts);
						Test_Step = test_step_S2.NULL;
						Test_Mode = test_mode_S2.NULL;
						break;
					}
			}


		}
		private void Test_Mode_Run()
		{
			switch (Test_Mode)
			{
				case test_mode_S2.MOTRO_test:
				case test_mode_S2.MOTRO_retest:
					{
						S2_test();
						break;
					}
				case test_mode_S2.NULL:
					{
						Test_End();
						Test_Step = test_step_S2.NULL;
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
			string sSTEP = "";     //目前站點(RD_S2)
			string sSTEP_REQ = ""; //前一站點(MOTOR_IQC)

			try
			{
                //取得現在站點與前一站點的測試記錄
                //sqlstr = "";
                //sqlstr += " select *";
                //sqlstr += " from device_run";
                //sqlstr += " where (device_sn_m1 = '" + SerialNumber + "'";
                //// sqlstr += "       or device_sn_m2 = '" + SerialNumber + "'";
                //sqlstr += "       or device_sn_m1 = '" + GearBoxSerialNumber + "')";
                //// sqlstr += "       or device_sn_m2 = '" + GearBoxSerialNumber + "')";
                //sqlstr += " and PRODFLOW_ID = '" + Config.ProdFlow_ID + "'";//"F_RDJ00_01"
                //sqlstr += " and charindex(STEP_ID, '" + Config.Step_ID + "," + Config.Step_ID_Req + "') > 0";
                //sqlstr += " and DEL_FLAG = 'N'";
                //dt = SQLControl.QuerySQL(sqlstr);

                sqlstr = "";
                sqlstr += " select *";
                sqlstr += " from device_run";
                sqlstr += " where ((device_sn_m1 = '" + SerialNumber + "'";
                sqlstr += "         and PRODFLOW_ID = '" + "F_RDJ00_01" + "'";
                sqlstr += "         and STEP_ID = '" + Config.Step_ID_Req + "')";
                sqlstr += "     or (device_sn_m1 = '" + GearBoxSerialNumber + "'";
                sqlstr += "         and PRODFLOW_ID = '" + Config.ProdFlow_ID + "'";//"F_RGT00_01"
                sqlstr += "         and STEP_ID = '" + Config.Step_ID + "'))";//"RD_S2"
                sqlstr += " and DEL_FLAG = 'N'";
                sqlstr += " order by START_DATE";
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
			//前一站，是否有PASS
			if (sSTEP != "PASS" && Config.DB_Name == Config.PROD_DB && Config.Step_ID_Req.Length > 0)
			{
				dr = dt.Select("Step_id = '" + Config.Step_ID_Req + "' and result='PASS'"); //有PCBA_IQC且已測過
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
						if (drReq.Length > 0)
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
			}   //正式區

			//測試區, 不限制測試次數(PASS還是可以重覆測試)
			if (Config.DB_Name == Config.TEST_DB && sSTEP == "PASS")
			{
				sSTEP = "RETEST";
			}

			Test_Mode = test_mode_S2.No_test;
			if (sSTEP == "TEST")
				Test_Mode = test_mode_S2.MOTRO_test;
			else if (sSTEP == "RETEST")
				Test_Mode = test_mode_S2.MOTRO_retest;

			if (Test_Mode == test_mode_S2.No_test)
			{
				Test_Step = test_step_S2.NULL;
				onShow_UI_Result(test_status.PASS);
				onShow_Information_Box("測試品已測試通過");
				MessageBox.Show("測試品已測試通過");
				return;
			}

			//===========================================
			// 正式區, 從歷程的記錄取得 PCBA與機構件號的對應記錄
			//===========================================
			string sGBNumber = "";
			string sMCNumber = "";

			if (Config.DB_Name == Config.PROD_DB)
			{
				// 1. 從馬達序號比對作查看
				try
				{
					sqlstr = " select distinct device_sn_m1";
					sqlstr += " from device_run";
					sqlstr += " where device_sn_m2 = '" + SerialNumber + "'"; //以馬達作查看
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
						sGBNumber = dtReq.Rows[0]["device_sn_m1"].ToString();
				}

				// 2. 從齒輪箱序號比對作查看
				try
				{
					sqlstr = "";
					sqlstr += " select distinct device_sn_m2";
					sqlstr += " from device_run";
					sqlstr += " where device_sn_m1 = '" + GearBoxSerialNumber + "'"; //以齒輪箱作查看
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
					sMCNumber = dt.Rows[0]["device_sn_m2"].ToString();
				}
				else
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
						sMCNumber = dtReq.Rows[0]["device_sn_m2"].ToString();
				}

				//3. 比對
				if (sGBNumber.Length > 0 && sMCNumber.Length > 0)
				{
					if (!(GearBoxSerialNumber == sGBNumber && SerialNumber == sMCNumber))
					{
						onShow_Information_Box("馬達與齒輪箱組合不符");
						onShow_UI_Result(test_status.FAIL);
						return;
					}
				}
				else
				{
					// 齒輪箱無對應馬達          馬達有對應齒輪箱
					if (sMCNumber.Length == 0 && sGBNumber.Length > 0)
					{
						onShow_Information_Box("馬達已存在組成表中");
						onShow_UI_Result(test_status.FAIL);
						return;
					} //齒輪箱有對應馬達          馬達無對應齒輪箱
					if (sMCNumber.Length > 0 && sGBNumber.Length == 0)
					{
						onShow_Information_Box("齒輪箱已存在組成表中");
						onShow_UI_Result(test_status.FAIL);
						return;
					}
				}
			}

			//===========================================
			// 測試開始
			//===========================================
			onShow_UI_Result(test_status.Testing);
			Init_Value();

			Test_Mode_Run();
		}

		private bool test_step_init()
		{
			if (!Check_Device())
			{
				Test_End();
				onShow_Information_Box("無法連接電源供應器: Device2200!");
				onShow_UI_Result(test_status.ERROR);
				// MessageBox.Show("無法連接電源供應器: Device2200!");
				Test_Mode = test_mode_S2.NULL;
				return false;
			}
			try
			{
				//power on.
				oPowerSupply.Power_supply_output_on();

				//wait.
				Thread.Sleep(Convert.ToInt32(GetParam_Value("TEST TIME")));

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
