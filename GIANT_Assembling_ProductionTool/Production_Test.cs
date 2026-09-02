#define use_power_supply

using System;
using System.Diagnostics;
using System.Windows;
using System.Threading;
using System.Linq;
using System.IO;

namespace testwork
{
	public enum mode
	{
		NULL,
		Step1,
		Step2,
		Step3,
		No_test
	}

	public enum step
	{
		Init,
		Connect,
        Set_Speed,
        Auto_Adj,
		End,
		NULL
	}

	public enum test_status
	{
		NULL,
		OK,
		NG,
		ERROR,
		Runing,
	}

	internal class Production_Test
	{
		public delegate void Test_Status_Event_Handler(test_status result);
		public event Test_Status_Event_Handler Test_Status_Handler;

		public delegate void Update_Inf_Event_Handler(string Data);
		public event Update_Inf_Event_Handler Update_Inf_Handler;

#if use_power_supply
		PowerSupply powersupply = new PowerSupply();
#endif
		HeightGage_SWISS height_Gage = new HeightGage_SWISS();
        private ProtocolManager protocolManager = new ProtocolManager();

		Stopwatch stopwatch = new Stopwatch();
		private static System.Timers.Timer time_out;
       // private static System.Timers.Timer adj_timer;

        mode Test_Mode;
		step Test_Step;

		bool is_read_Status = false;
		bool is_read_MacAdde = false;
		bool is_read_IdentificationData = false;

        decimal Indicator_value;
        double target = 1;

        public Production_Test()
		{
			protocolManager.onRD_Event += new ProtocolManager.OnRDEvent_Event_Handler(onRDEvent);

            //set timer
            time_out = new System.Timers.Timer(40000);
            time_out.Elapsed += new System.Timers.ElapsedEventHandler(Test_timeout);

   //         adj_timer = new System.Timers.Timer(500); //250
			//adj_timer.AutoReset = false;
			//adj_timer.Enabled = true;
   //         adj_timer.Elapsed += new System.Timers.ElapsedEventHandler(Time_to_Adj);
        }

		private void Test_timeout(Object sender, System.Timers.ElapsedEventArgs e)
		{
			Update_Inf_Handler("Time Out!");
			update_test_status(test_status.NG);
		}

        private void Time_to_Adj(object sender, System.Timers.ElapsedEventArgs e)
        {
            if (Test_Step == step.Auto_Adj)
                S3_test();
        }

#if use_power_supply
		private bool Check_Device()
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
#endif
        private void Init_Value()
		{
			stopwatch.Restart();
			time_out.Start();

			Test_Mode = mode.NULL;
			Test_Step = step.NULL;

			is_read_Status = false;
			is_read_MacAdde = false;
			is_read_IdentificationData = false;

			protocolManager.model = new RDModel();
			protocolManager.model.sensorState = 0x02;
			protocolManager.model.gaps = new int[11];
			protocolManager.model.positions = new int[12];
		}

		private string bool_to_result(bool test_result)
		{
			return test_result ? "PASS" : "FAIL";
		}

		public void Test_End()
		{
            TimeSpan timeSpan = new TimeSpan();
            time_out.Stop();
			protocolManager.OnDisconnection();
#if use_power_supply
			powersupply.Power_supply_output_off();
			Thread.Sleep(200);
			powersupply.Disconnect_to_2200();
#endif

			//Test_Step = step.NULL;
			//Test_Mode = mode.NULL;

			stopwatch.Stop();
			timeSpan = stopwatch.Elapsed;

			string infrom_text = "耗用時間： " + timeSpan.Seconds.ToString() + "." + timeSpan.Milliseconds.ToString() + "s";
			Update_Inf_Handler(infrom_text);
		}

		private void S3_test()
		{
			switch (Test_Step)
			{
				case step.Init:
					{
						Debug.WriteLine("Init");

                        if (!height_Gage.HeightGage_Init(Config_Tool.HeightGage_comport))
                        {
                            Test_Status_Handler(test_status.ERROR);
                            Update_Inf_Handler("無法連接高度規");
                            return;
                        }
#if use_power_supply
						if (!Check_Device())
						{
							Update_Inf_Handler("無法連接電源供應器: Device2200!");
							update_test_status(test_status.ERROR);
							return;
						}

						//power on.
						powersupply.Power_supply_output_on();

						//wait.
						Thread.Sleep(300);
#endif
                        Test_Step = step.Connect;
                        S3_test();
						break;
      //                  Test_Step = step.Connect;
						//goto case step.Connect;
					}
				case step.Connect:
					{
						Debug.WriteLine("Connect");
						protocolManager.DoConnect(CAN_TYPE.CAN_20_500K);
						break;
					}
                case step.Set_Speed:
                    {
                        Debug.WriteLine("Set_Speed");
                        //adj_timer.Start();

						switch (Test_Mode)
						{
							case mode.Step1:
								{
									target = Convert.ToDouble(Config_Tool.Step1_HeightGage_Target);
                                    Update_Inf_Handler("執行Step1");
                                    Update_Inf_Handler("高度規Target值=" + target.ToString());
                                    Update_Inf_Handler("誤差值正負" + Config_Tool.HeightGage_Tolerance.ToString());
                                    break;
								}
							case mode.Step2:
								{
                                    target = Convert.ToDouble(Config_Tool.Step2_HeightGage_Target);
                                    Update_Inf_Handler("執行Step2");
                                    Update_Inf_Handler("高度規Target值=" + target.ToString());
                                    Update_Inf_Handler("誤差值正負" + Config_Tool.HeightGage_Tolerance.ToString());
                                    break;
								}
							case mode.Step3:
								{
                                    target = Convert.ToDouble(Config_Tool.Step3_HeightGage_Target);
                                    Update_Inf_Handler("執行Step3");
                                    Update_Inf_Handler("高度規Target值=" + target.ToString());
                                    Update_Inf_Handler("誤差值正負" + Config_Tool.HeightGage_Tolerance.ToString());
                                    break;
								}
						}
                        Test_Step = step.Auto_Adj;
                        S3_test();
						break;
                        //Test_Step = step.Auto_Adj;
                        //goto case step.Auto_Adj;
                    }
                case step.Auto_Adj:
                    {
                        Debug.WriteLine("Auto_Adj");
                        MoveDir moveDir;
                        double error_current;

                        Indicator_value = height_Gage.Request_Measure_value();
                        Debug.WriteLine("Height_Gage_value{0}", Indicator_value);
                        Update_Inf_Handler("Height_Gage_value = " + Indicator_value.ToString());

						if (Indicator_value == 9999)
						{
                            //adj_timer.Start();
                            S3_test();
                            break; // timer out
						}

                        error_current = target - (double)Indicator_value;
                        if (error_current > 0) 
							moveDir = MoveDir.To_Smaller_Cog;
                        else 
							moveDir = MoveDir.To_Bigger_Cog;

                        double error_current_abs = Math.Abs(error_current);

						if (error_current_abs <= Convert.ToDouble(Config_Tool.HeightGage_Tolerance))
						{
							//adj_timer.Stop();
							Test_Step = step.End;
							Thread.Sleep(1000);
							//goto case step.End;
						}
						else if (error_current_abs > 0.1)
						{
							Debug.WriteLine("error_current_abs > 0.1");
							protocolManager.CustomOutput(moveDir, 25, 100, false);
						}
						else if (error_current_abs > 0.01)
						{
							Debug.WriteLine("error_current_abs > 0.01");
							protocolManager.CustomOutput(moveDir, 5, 50, false);
						}
						else if (error_current_abs > 0.001)
						{
							Debug.WriteLine("error_current_abs > 0.001");
							protocolManager.CustomOutput(moveDir, 1, 60, false);
						}
						Thread.Sleep(50);
						S3_test();
                        //adj_timer.Start();
                        //error_current = target - (double)Indicator_value;

                        //double error_current_abs = Math.Abs(error_current);
                        //if (error_current_abs <= Config_Tool.Height_Gage_Tolerance)
                        //{
                        //    adj_timer.Stop();
                        //    Test_Step = step.End;
                        //    goto case step.End;
                        //}
                        //else
                        //                      protocolManager.CustomOutput(MoveDir.To_Bigger_Cog, 25, 100, false);

                        break;
                    }
                case step.End:
					{
						Debug.WriteLine("End");
						//Thread.Sleep(500);
						update_test_status(test_status.OK);
						break;
					}
			}
		}

		public void onRDEvent(RDEvent evt)
		{
			Debug.WriteLine("RDEvent:" + evt);
			switch (evt)
			{
				case RDEvent.InfoUpdated:
					{
						if (Test_Step == step.Connect)
						{
							is_read_Status = true;
						}
						break;
					}
				case RDEvent.MacAddr:
					{
						if (Test_Step == step.Connect)
						{
							is_read_MacAdde = true;
						}
						break;
					}

				case RDEvent.Read_IdentificationData:
					{
						if (Test_Step == step.Connect)
						{
							is_read_IdentificationData = true;
						}
						break;
					}
			}

			if (Test_Step == step.Connect)
			{
				Debug.WriteLine("Test_Step == step.Connect{0} {1} {2}", is_read_Status, is_read_MacAdde, is_read_IdentificationData);
				//if (is_read_Status && is_read_MacAdde && is_read_IdentificationData)
                if (is_read_Status && is_read_IdentificationData)
                {
					is_read_Status = false;
					is_read_MacAdde = false;
					is_read_IdentificationData = false;

                    Test_Step++;
                    S3_test();
				}
			}
		}

		private void update_test_status(test_status status)
		{
            Test_Status_Handler(status);
            if (status != test_status.Runing)
			{
				Test_End();
			}
			
		}

		public void Step1()
		{
			update_test_status(test_status.Runing);
			Init_Value();
			Test_Mode = mode.Step1;
			Test_Step = step.Init;
			S3_test();
		}

		public void Step2()
		{
			update_test_status(test_status.Runing);
			Init_Value();
			Test_Mode = mode.Step2;
			Test_Step = step.Init;
			S3_test();
		}

		public void Step3()
		{
			update_test_status(test_status.Runing);
			Init_Value();
			Test_Mode = mode.Step3;
			Test_Step = step.Init;
			S3_test();
		}
	}
}