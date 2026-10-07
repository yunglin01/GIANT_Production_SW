using CustomExtensions;
using Newtonsoft.Json;
using System;
using System.Diagnostics;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;

namespace testwork
{
	public enum test_mode
	{
		NULL,
		S3_test,
		S3_retest,
		No_test
	}
	public enum test_step
	{
		Init,
		Wait_Start_Test,
		Power_ON,
		Connect_RD,
        Get_Encoder_Value_1,
		Run_RD,
        End_Test,
        Get_Encoder_Value_2,
        Get_Encoder_Value_3,
        Get_Encoder_Value_4,
        Read_Result,
		Adjust,
		Report_Test,
		NULL
	}
	public enum test_status
	{
		NULL,
		PASS,
		FAIL,
		ERROR,
		Testing,
		Programing,
		WAITING,
		Adjust,
		Report_Test,
		Test_End,
	}

	public class TestData
	{
		[JsonProperty("QR Code")]
		public string QRCode { get; set; }
		public string Operator { get; set; }

		[JsonProperty("torque limit")]
		public int torquelimit { get; set; }

		[JsonProperty("torque threshold")]
		public int torquethreshold { get; set; }
		public string DateTime { get; set; }
		public string Site { get; set; }
		public string MaxValue { get; set; }
		public string TestTime { get; set; }
		public string Result { get; set; }
	}

	public class TestDataRoot
	{
		public TestData TestData { get; set; }
	}

	public class QRCodeData
	{
		[JsonProperty("QR Code")]
		public string QRCode { get; set; }
		public string Operator { get; set; }

		[JsonProperty("Allow testing")]
		public string Allowtesting { get; set; }

		[JsonProperty("torque limit")]
		public int torquelimit { get; set; }

		[JsonProperty("torque threshold")]
		public int torquethreshold { get; set; }
		public string reserve { get; set; }
	}

	public class Root
	{
		[JsonProperty("QR Code Data")]
		public QRCodeData QRCodeData { get; set; }
	}

	internal class Production_Test
	{
		public delegate void Test_Status_Event_Handler(test_status result);
		public event Test_Status_Event_Handler Test_Status_Handler;

		public delegate void Update_Inf_Event_Handler(string Data);
		public event Update_Inf_Event_Handler Update_Inf_Handler;

        public delegate void EncoderWarningEventHandler(string warningMessage);
        public event EncoderWarningEventHandler EncoderWarningReceived;

        PowerSupply powersupply = new PowerSupply();
		FileManager filemanager = new FileManager();
		private ProtocolManager protocolManager = new ProtocolManager();

		Stopwatch stopwatch = new Stopwatch();
		TimeSpan timeSpan = new TimeSpan();
		private static System.Timers.Timer time_out;
		private static System.Timers.Timer timer_start_test;

		public string gb_serial_num = "";

		public string test_type_mode = "";

		test_mode Test_Mode;
		test_step Test_Step;

		const string Test_type_mode_text_file_name = "Test_type_mode.txt";
		const string QR_Code_data_text_file_name = "QR_Code_data.txt";
		const string QR_Code_clear_text_file_name = "QRcode_clear.txt";
		const string start_text_file_name = "start.txt";
		const string end_text_file_name = "stop.txt";
		const string ready_text_file_name = "Ready.txt";
		const string ex_text_file_name = "Emergency.txt";
		const string complete_text_file_name = "Complete.txt";
		const string adjust_text_file_name = "Adjust.txt";
		const int check_file_time_out_s = 20;
		const int check_file_interval_ms = 500;
		const int check_ex_file_interval_ms = 100;
		const int check_file_time_out_cnt = check_file_time_out_s * 1000 / check_file_interval_ms;
		int check_file_cnt = 0;

        int Encoder_Value_1;
        int Encoder_Value_2;
        int Encoder_Value_3;
        int Encoder_Value_4;

        bool motor_encoder_test = false;

        bool is_read_Status = false;
		bool is_read_MacAdde = false;
		bool is_read_DetailInfo = false;
		bool is_read_IdentificationData = false;

		bool check_adjust = false;
		TestDataRoot TestDataResult = new TestDataRoot();

		public Production_Test()
		{
			protocolManager.onRD_Event += new ProtocolManager.OnRDEvent_Event_Handler(onRDEvent);
			Timer_init();
		}
		private void Timer_init()
		{
			//set timer

			time_out = new System.Timers.Timer(60000);
			time_out.Elapsed += new System.Timers.ElapsedEventHandler(Test_timeout);

			timer_start_test = new System.Timers.Timer(500);
			timer_start_test.AutoReset = false;
			timer_start_test.Elapsed += new System.Timers.ElapsedEventHandler(TimerHandler_start_test);
		}
		private void Test_timeout(Object sender, System.Timers.ElapsedEventArgs e)
		{
			Test_Timeout();
		}
		private void Test_Timeout()
		{
			Test_Status_Handler(test_status.FAIL);
			Update_Inf_Handler("Test Time Out!");
			bool is_file_exists = filemanager.File_CreateText(Config_Tool.Report_Path, end_text_file_name, "");
			if (!(Test_Step == test_step.NULL))
			{
				Test_Step = test_step.NULL;
				Test_S3();
			}
		}
		private void TimerHandler_start_test(Object sender, System.Timers.ElapsedEventArgs e)
		{
			Debug.WriteLine("TimerHandler_shift_test");
			if (Test_Step == test_step.Connect_RD)
			{
				Test_Step = test_step.Get_Encoder_Value_1;
                Test_S3();
			}
		}
		private bool Cheak_Device()
		{
			if (!powersupply.Connect_to_2200())
			{
				return false;
			}
			powersupply.Power_supply_output_off();
			Thread.Sleep(200);
			powersupply.Power_supply_start_custom(Config_Tool.PowerSupply_voltage, Config_Tool.PowerSupply_current);

			return true;
		}
		private void Init_Value()
		{
			stopwatch.Restart();
			time_out.Start();

			Test_Mode = test_mode.NULL;
			Test_Step = test_step.NULL;

			is_read_Status = false;
			is_read_MacAdde = false;
			is_read_DetailInfo = false;
			is_read_IdentificationData = false;

            Encoder_Value_1 = 0;

            check_adjust = false;
			check_file_cnt = 0;

			check_file_cnt = 0;
			TestDataResult = new TestDataRoot();
			TestDataResult.TestData = new TestData();
        }
		private string bool_to_result(bool test_result)
		{
			return test_result ? "PASS" : "FAIL";
		}
		public void Test_End()
		{
			time_out.Stop();
			stopwatch.Stop();
			protocolManager.OnDisconnection();
			powersupply.Power_supply_output_off();
			Test_Step = test_step.NULL;
		}
		private void S3_test()
		{
			switch (Test_Step)
			{
				case test_step.Init:
					{
						Debug.WriteLine("Init");
						if (!Cheak_Device())
						{
							Test_Status_Handler(test_status.ERROR);
							Update_Inf_Handler("無法連接電源供應器: Device2200!");
							return;
						}

						filemanager.File_Clear(Config_Tool.Report_Path, QR_Code_data_text_file_name);
						filemanager.File_Clear(Config_Tool.Report_Path, QR_Code_clear_text_file_name);
						filemanager.File_Clear(Config_Tool.Report_Path, start_text_file_name);
						filemanager.File_Clear(Config_Tool.Report_Path, end_text_file_name);
						filemanager.File_Clear(Config_Tool.Report_Path, ready_text_file_name);
						filemanager.File_Clear(Config_Tool.Report_Path, ex_text_file_name);
						filemanager.File_Clear(Config_Tool.Report_Path, complete_text_file_name);
						filemanager.File_Clear(Config_Tool.Report_Path, adjust_text_file_name);

						if (filemanager.File_Exists(Config_Tool.Report_Path, Test_type_mode_text_file_name))
						{
							test_type_mode = filemanager.File_Read(Config_Tool.Report_Path, Test_type_mode_text_file_name);
							Update_Inf_Handler("Read " + Test_type_mode_text_file_name + ":" + test_type_mode);

							Root test_data = new Root
							{
								QRCodeData = new QRCodeData
								{
									QRCode = gb_serial_num,
									Operator = Config_Tool.Operator,
									Allowtesting = Config_Tool.Allowtesting,
									torquelimit = Config_Tool.Torque_limit,
									torquethreshold = Config_Tool.Torque_threshold,
									reserve = "reserve"
								}
							};
							string Josn_body = JsonConvert.SerializeObject(test_data, Formatting.Indented);
							Debug.WriteLine(Josn_body);

							filemanager.File_CreateText(Config_Tool.Report_Path, QR_Code_data_text_file_name, Josn_body);
						}
						else
						{
							Test_Status_Handler(test_status.ERROR);
							Update_Inf_Handler(Test_type_mode_text_file_name + "檔案不存在");
							return;
						}

						Test_Step = test_step.Wait_Start_Test;
						goto case test_step.Wait_Start_Test;
						//break;
					}
				case test_step.Wait_Start_Test:
					{
						Debug.WriteLine("Wait_Start_Test");
						Test_Status_Handler(test_status.WAITING);

						bool is_ready_file_exists = false;
						while (check_file_cnt < check_file_time_out_cnt)
						{
							Thread.Sleep(check_file_interval_ms);

							if (is_ready_file_exists)
							{
								bool is_file_exists = filemanager.File_Exists(Config_Tool.Report_Path, start_text_file_name);
								Debug.WriteLine("is_file_exists:{0}", is_file_exists);
								if (is_file_exists)
								{
									Update_Inf_Handler("find " + start_text_file_name);
									Thread.Sleep(300);
									filemanager.File_Delete(Config_Tool.Report_Path, start_text_file_name);
									Test_Status_Handler(test_status.Testing);
									Test_Step = test_step.Power_ON;
									goto case test_step.Power_ON;
								}
							}
							else
							{
								is_ready_file_exists = filemanager.File_Exists(Config_Tool.Report_Path, ready_text_file_name);
								if (is_ready_file_exists)
								{
									Update_Inf_Handler("find " + ready_text_file_name);
								}
								filemanager.File_Delete(Config_Tool.Report_Path, ready_text_file_name);
								check_file_cnt++;
							}
						}
						Test_Status_Handler(test_status.ERROR);
						filemanager.File_CreateText(Config_Tool.Report_Path, QR_Code_clear_text_file_name, "");
						Update_Inf_Handler("等待測試開始超時");
						break;
					}
				case test_step.Power_ON:
					{
						Debug.WriteLine("Power_ON");
						//power on.
						powersupply.Power_supply_output_on();

						//wait.
						Thread.Sleep(1000);
						Test_Step = test_step.Connect_RD;
						goto case test_step.Connect_RD;
						//break;
					}
				case test_step.Connect_RD:
					{
						Debug.WriteLine("Connect_RD");
						protocolManager.DoConnect(CAN_TYPE.CAN_20_500K);
						break;
					}
				case test_step.Get_Encoder_Value_1:
					{
						Encoder_Value_1 = 0;
                        Debug.WriteLine("Get_Encoder_Value_1");
						protocolManager.RequestDetailInfo();
						break;
					}
				case test_step.Run_RD:
					{
						Debug.WriteLine("Run_RD");
#if ENABLE_MOTOR_REVERSE
						protocolManager.CustomOutput(MoveDir.To_Smaller_Cog, Config_Tool.Motor_period, Config_Tool.Motor_duty, false);
#else
                        protocolManager.CustomOutput(MoveDir.To_Bigger_Cog, Config_Tool.Motor_period, Config_Tool.Motor_duty, false);
#endif
						check_file_cnt = 0;
						int check_ex_file_time_out_cnt = (Config_Tool.Motor_period + 500) / check_ex_file_interval_ms;


						while (check_file_cnt < check_ex_file_time_out_cnt)
						{
							Thread.Sleep(check_ex_file_interval_ms);
							check_file_cnt++;
							bool is_file_exists = filemanager.File_Exists(Config_Tool.Report_Path, ex_text_file_name);
							Debug.WriteLine("is_file_exists:{0}", is_file_exists);
							if (is_file_exists)
							{
								Update_Inf_Handler("find " + ex_text_file_name);
								filemanager.File_CreateText(Config_Tool.Report_Path, end_text_file_name, "");
								filemanager.File_Delete(Config_Tool.Report_Path, ex_text_file_name);
								powersupply.Power_supply_output_off();

								Test_End();
								powersupply.Disconnect_to_2200();
								timeSpan = stopwatch.Elapsed;

								Update_Inf_Handler("測試時間： " + timeSpan.Seconds.ToString() + "." + timeSpan.Milliseconds.ToString() + "s");

								Test_Status_Handler(test_status.ERROR);
								Test_Step = test_step.NULL;
								goto case test_step.NULL;
							}
						}

						//Thread.Sleep(Config_Tool.Motor_period + 500);
						Test_Step = test_step.End_Test;
						goto case test_step.End_Test;
					}
				case test_step.End_Test:
					{
						Debug.WriteLine("End_Test");
#if ENABLE_MOTOR_REVERSE
						//protocolManager.CustomOutput(MoveDir.To_Bigger_Cog, 40, 100, false);
#else
                        //protocolManager.CustomOutput(MoveDir.To_Smaller_Cog, 40, 100, false);
#endif
						//Thread.Sleep(200);
                        //protocolManager.RequestShiftTo_Target_Pos(2341);
                        bool is_file_exists = filemanager.File_CreateText(Config_Tool.Report_Path, end_text_file_name, "");
                        Update_Inf_Handler("等待進行推回原位");
                        Thread.Sleep(7000);
                        protocolManager.RequestShiftTo_Target_Pos(Encoder_Value_1);
                        Thread.Sleep(3000);
                        Test_Step = test_step.Get_Encoder_Value_2;
						goto case test_step.Get_Encoder_Value_2;
					}
                case test_step.Get_Encoder_Value_2:
                    {
                        Encoder_Value_2 = 0;
                        Debug.WriteLine("Get_Encoder_Value_2");
                        //protocolManager.RequestDetailInfo();
                        break;
                    }
                case test_step.Get_Encoder_Value_3:
                    {
                        Encoder_Value_3 = 0;
                        Debug.WriteLine("Get_Encoder_Value_3");
                        //protocolManager.RequestDetailInfo();
                        break;
                    }
                case test_step.Get_Encoder_Value_4:
                    {
                        Encoder_Value_4 = 0;
                        Debug.WriteLine("Get_Encoder_Value_4");
                        //protocolManager.RequestDetailInfo();
                        break;
                    }
                case test_step.Read_Result:
					{
						Debug.WriteLine("Read_Result");

						int check_complete_file_cnt = 0;
						int check_complete_file_time_out_cnt = 10000 / check_ex_file_interval_ms;

						while (check_complete_file_cnt < check_complete_file_time_out_cnt)
						{
							Thread.Sleep(check_ex_file_interval_ms);
							check_complete_file_cnt++;
							if (filemanager.File_Exists(Config_Tool.Report_Path, complete_text_file_name))
							{
                                //filemanager.CopyCompleteFile(Path.Combine(Config_Tool.Report_Path, complete_text_file_name),
                                //Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "test"));

                                Update_Inf_Handler("find " + complete_text_file_name);
								string complete_text = filemanager.File_Read(Config_Tool.Report_Path, complete_text_file_name);

                                Debug.WriteLine($"Encoder_Value_1: {Encoder_Value_1}, Encoder_Value_2: {Encoder_Value_2}, Encoder_Value_3: {Encoder_Value_3}, Encoder_Value_4: {Encoder_Value_4}");
                                Update_Inf_Handler($"原始Encoder值: {Encoder_Value_1}, 最終Encoder值: {Encoder_Value_4}");
                                if (Math.Abs(Encoder_Value_4 - Encoder_Value_1) <= 5)
                                {
                                    motor_encoder_test = true;

                                    EncoderWarningReceived?.Invoke(string.Empty);
                                }
                                else
                                {
                                    motor_encoder_test = false;

                                    string warningMsg = "測試後Encoder未回到原點，需進行原點校正";
                                    EncoderWarningReceived?.Invoke(warningMsg); 
                                }

                                TestDataRoot Josn_body = JsonConvert.DeserializeObject<TestDataRoot>(complete_text);
								TestDataResult = Josn_body;
								Update_Inf_Handler(string.Format("---complete report---\n" +
									"QRCode:{0}\n" +
									"Operator:{1}\n" +
									"torquelimit:{2}\n" +
									"torquethreshold:{3}\n" +
									"DateTime:{4}\n" +
									"Site:{5}\n" +
									"MaxValue:{6}\n" +
									"TestTime:{7}\n" +
									"Result:{8}\n" +
									"------------------------------",
									Josn_body.TestData.QRCode,
									Josn_body.TestData.Operator,
									Josn_body.TestData.torquelimit,
									Josn_body.TestData.torquethreshold,
									Josn_body.TestData.DateTime,
									Josn_body.TestData.Site,
									Josn_body.TestData.MaxValue,
									Josn_body.TestData.TestTime,
									Josn_body.TestData.Result));

								//filemanager.File_Delete(Config_Tool.Report_Path, complete_text_file_name);

								Test_Step = test_step.Adjust;
								goto case test_step.Adjust;
							}
						}
						Update_Inf_Handler("not find " + complete_text_file_name);
						Test_Step = test_step.Report_Test;
						goto case test_step.Report_Test;
					}
				case test_step.Adjust:
					{
						Debug.WriteLine("Adjust");
						Test_Status_Handler(test_status.Adjust);
						int adjust_cnt = 0;
						int adjust_cnt_time_out_cnt = 10000 / check_ex_file_interval_ms;
						
							while (adjust_cnt < adjust_cnt_time_out_cnt)
							{
								Thread.Sleep(check_ex_file_interval_ms);
								adjust_cnt++;
								if (filemanager.File_Exists(Config_Tool.Report_Path, adjust_text_file_name))
								{
									protocolManager.CustomOutput(MoveDir.To_Bigger_Cog, 10, 100, false);
								}
								else
								{
									check_adjust = true;
									Test_Step = test_step.Report_Test;
									goto case test_step.Report_Test;
								}
							}
						
						check_adjust = false;
						Update_Inf_Handler("adjust time out");
						Test_Step = test_step.Report_Test;
						goto case test_step.Report_Test;
					}
				case test_step.Report_Test:
					{
						Debug.WriteLine("Report_Test");
                       // Test_Status_Handler(test_status.Report_Test);
                        Test_End();
                       // Test_Status_Handler(test_status.Test_End);
                        powersupply.Disconnect_to_2200();
						timeSpan = stopwatch.Elapsed;

                        Update_Inf_Handler("測試時間： " + timeSpan.Seconds.ToString() + "." + timeSpan.Milliseconds.ToString() + "s");

                        if (!string.IsNullOrEmpty(TestDataResult.TestData.Result))
						{

							if (TestDataResult.TestData.Result.Equals("OK") && check_adjust)
							{
								Test_Status_Handler(test_status.PASS);
							}
							else
							{
								Test_Status_Handler(test_status.FAIL);
							}
						}
						else
						{
							Test_Status_Handler(test_status.ERROR);
						}
						Test_Step = test_step.NULL;
						break;
					}
				case test_step.NULL:
					{
						break;
					}
			}
		}
		private void Test_S3()
		{
			switch (Test_Mode)
			{
				case test_mode.S3_test:
				case test_mode.S3_retest:
					{
						S3_test();
						break;
					}
				case test_mode.No_test:
					{
						Test_Status_Handler(test_status.PASS);
						Test_Step = test_step.NULL;
						Update_Inf_Handler("測試品已測試通過");
						MessageBox.Show("測試品已測試通過");
						break;
					}
				case test_mode.NULL:
					{
						Test_Status_Handler(test_status.ERROR);
						Test_Step = test_step.NULL;
						Update_Inf_Handler("報告格式錯誤");
						MessageBox.Show("報告格式錯誤");
						break;
					}
			}
		}
		public void Test_Process()
		{
			Test_Status_Handler(test_status.Testing);
			Init_Value();

			Test_Mode = test_mode.S3_test;
			Test_Step = test_step.Init;

			Test_S3();
		}
        private readonly object _rdLock = new object();
        public void onRDEvent(RDEvent evt)
		{
			lock (_rdLock)
			{
				switch (evt)
				{
					case RDEvent.InfoUpdated:
						{
							if (Test_Step == test_step.Connect_RD)
							{
								is_read_Status = true;
							}
							break;
						}
					case RDEvent.MacAddr:
						{
							if (Test_Step == test_step.Connect_RD)
							{
								is_read_MacAdde = true;
							}
							break;
						}
					case RDEvent.DetailInfoUpdated:
						{
							if (Test_Step == test_step.Connect_RD)
							{
								is_read_DetailInfo = true;
							}
							else if (Test_Step == test_step.Get_Encoder_Value_1)
							{
								Encoder_Value_1 = protocolManager.model.encoderCalValue;
								Test_Step = test_step.Run_RD;
								Test_S3();
							}
							else if (Test_Step == test_step.Get_Encoder_Value_2)
							{
								Encoder_Value_2 = protocolManager.model.encoderCalValue;
								Test_Step = test_step.Get_Encoder_Value_3;
								Test_S3();
							}
							else if (Test_Step == test_step.Get_Encoder_Value_3)
							{
								Encoder_Value_3 = protocolManager.model.encoderCalValue;
								Test_Step = test_step.Get_Encoder_Value_4;
								Test_S3();
							}
							else if (Test_Step == test_step.Get_Encoder_Value_4)
							{
								Encoder_Value_4 = protocolManager.model.encoderCalValue;
								Test_Step = test_step.Read_Result;
								Test_S3();
							}
							break;
						}
					case RDEvent.Read_IdentificationData:
						{
							if (Test_Step == test_step.Connect_RD)
							{
								is_read_IdentificationData = true;
							}
							break;
						}
				}
				if (is_read_Status && is_read_MacAdde && is_read_DetailInfo && is_read_IdentificationData)
				{
					is_read_Status = false;
					is_read_MacAdde = false;
					is_read_DetailInfo = false;
					is_read_IdentificationData = false;
					//Test_Step++;
					timer_start_test.Start();
				}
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