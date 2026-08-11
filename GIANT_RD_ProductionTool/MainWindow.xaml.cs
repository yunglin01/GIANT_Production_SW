using System;
using System.Windows;
using System.Windows.Media;
using System.Diagnostics;
using Bosch_Production_Tool_Shifter_PCBA;
using System.Threading.Tasks;
using System.Windows.Controls.Primitives;

namespace testwork
{
	/// <summary>
	/// Interaction logic for MainWindow.xaml
	/// </summary>
	public partial class MainWindow : Window
	{
		Barcode_Scanner oBarcode_Scanner = new Barcode_Scanner();
		Barcode_Decode oBarcode_Decode = new Barcode_Decode();
		Production_Test oProduction_Test;

		private static System.Timers.Timer TestTimer;

		private void RunTestTimer(bool bRunFlag)
		{
			Dispatcher.Invoke(new Action(() =>
			{
				if (bRunFlag)
				{
					TestTimer.Start();
				}
				else
				{
					TestTimer.Stop();
				}
			}));
		}

		public MainWindow()
		{
			InitializeComponent();

			//測試時間
			TestTimer = new System.Timers.Timer(1000);
			TestTimer.Elapsed += new System.Timers.ElapsedEventHandler(TestTimer_Interval);

			MsgManager.onShowUIWindow += new MsgManager.ShowUIWindow_Event_Handler(Show_Information_Box);

			Task t = Task.Run(() =>
			{
				InitTask(true);
				InitStep();
			});

			WinProgress wProgress = new WinProgress();
			wProgress.ShowDialog();

		}
		private void TestTimer_Interval(Object sender, System.Timers.ElapsedEventArgs e)
		{
			Dispatcher.Invoke(new Action(() =>
			{
				lblTestTime.Content = "測試時間：" + DateTime.Now.Subtract(oProduction_Test.dtStartDate).TotalSeconds.ToString("#0");
			}));
		}

		void InitStep()
		{
			Dispatcher.Invoke(new Action(() =>
			{
				this.lblStepID.Content = "_目前站點：" + Config.Step_ID.ToString();


				switch (Config.Step_ID)
				{
					case "PCBA_IQC":
					case "RD_S1":
						if (Config.Step_ID.IndexOf("IQC") > 0)
							lblTestNumber.Content = "檢驗單號：";
						else
							lblTestNumber.Content = "工單單號：";

						lblSerialNumber.Content = "PCBA：";
						lblSerialNumber.Visibility = Visibility.Visible;
						txtSerialNumber.Visibility = Visibility.Visible;
						rowSerialNumber.Height = GridLength.Auto;
						lblGearBoxSerialNumber.Visibility = Visibility.Hidden;
						txtGearBoxSerialNumber.Visibility = Visibility.Hidden;
						rowGearBoxSerialNumber.Height = new GridLength(0);

						oProduction_Test = new Production_Test_IQC_S1();
						oProduction_Test.onShow_UI_Result += new Production_Test_IQC_S1.ShowUIResult_Event_Handler(Show_UI_Result);
						oProduction_Test.onShow_Information_Box += new Production_Test_IQC_S1.ShowInformationBox_Event_Handler(Show_Information_Box);
						oProduction_Test.onShow_StatusBar += new Production_Test_IQC_S1.ShowStatusBar_Event_Handler(Show_StatusBar);
						oProduction_Test.onRunTestTimer += new Production_Test_IQC_S1.RunTestTimer_Event_Handler(RunTestTimer);

						break;
					case "MOTOR_IQC":
						lblTestNumber.Content = "檢驗單號：";
						lblSerialNumber.Content = "馬達流水號：";
						lblSerialNumber.Visibility = Visibility.Visible;
						txtSerialNumber.Visibility = Visibility.Visible;
						rowSerialNumber.Height = GridLength.Auto;
						lblGearBoxSerialNumber.Visibility = Visibility.Hidden;
						txtGearBoxSerialNumber.Visibility = Visibility.Hidden;
						rowGearBoxSerialNumber.Height = new GridLength(0);

						oProduction_Test = new Production_Test_MOTOR();
						oProduction_Test.onShow_UI_Result += new Production_Test_MOTOR.ShowUIResult_Event_Handler(Show_UI_Result);
						oProduction_Test.onShow_Information_Box += new Production_Test_MOTOR.ShowInformationBox_Event_Handler(Show_Information_Box);
						oProduction_Test.onShow_StatusBar += new Production_Test_MOTOR.ShowStatusBar_Event_Handler(Show_StatusBar);
						oProduction_Test.onRunTestTimer += new Production_Test_MOTOR.RunTestTimer_Event_Handler(RunTestTimer);

						break;
					case "RD_S2":
						lblTestNumber.Content = "工單單號：";
						lblSerialNumber.Content = "馬達流水號：";
						lblSerialNumber.Visibility = Visibility.Visible;
						txtSerialNumber.Visibility = Visibility.Visible;
						rowSerialNumber.Height = GridLength.Auto;
						lblGearBoxSerialNumber.Content = "齒輪箱流水號：";
						lblGearBoxSerialNumber.Visibility = Visibility.Visible;
						txtGearBoxSerialNumber.Visibility = Visibility.Visible;
						rowGearBoxSerialNumber.Height = GridLength.Auto;

						oProduction_Test = new Production_Test_S2();
						oProduction_Test.onShow_UI_Result += new Production_Test_S2.ShowUIResult_Event_Handler(Show_UI_Result);
						oProduction_Test.onShow_Information_Box += new Production_Test_S2.ShowInformationBox_Event_Handler(Show_Information_Box);
						oProduction_Test.onShow_StatusBar += new Production_Test_S2.ShowStatusBar_Event_Handler(Show_StatusBar);
						oProduction_Test.onRunTestTimer += new Production_Test_S2.RunTestTimer_Event_Handler(RunTestTimer);

						break;
					case "RD_S3":
						lblTestNumber.Content = "工單單號：";
						lblSerialNumber.Content = "PCBA：";
						lblSerialNumber.Visibility = Visibility.Visible;
						txtSerialNumber.Visibility = Visibility.Visible;
						rowSerialNumber.Height = GridLength.Auto;
						lblGearBoxSerialNumber.Content = "齒輪箱流水號：";
						lblGearBoxSerialNumber.Visibility = Visibility.Visible;
						txtGearBoxSerialNumber.Visibility = Visibility.Visible;
						rowGearBoxSerialNumber.Height = GridLength.Auto;

						oProduction_Test = new Production_Test_S3();
						oProduction_Test.onShow_UI_Result += new Production_Test_S3.ShowUIResult_Event_Handler(Show_UI_Result);
						oProduction_Test.onShow_Information_Box += new Production_Test_S3.ShowInformationBox_Event_Handler(Show_Information_Box);
						oProduction_Test.onShow_StatusBar += new Production_Test_S3.ShowStatusBar_Event_Handler(Show_StatusBar);
						oProduction_Test.onRunTestTimer += new Production_Test_S3.RunTestTimer_Event_Handler(RunTestTimer);

						break;
					case "RD_S3_5":
						lblTestNumber.Content = "工單單號：";
						lblSerialNumber.Visibility = Visibility.Hidden;
						txtSerialNumber.Visibility = Visibility.Hidden;
						rowSerialNumber.Height = new GridLength(0);
						lblGearBoxSerialNumber.Content = "齒輪箱流水號：";
						lblGearBoxSerialNumber.Visibility = Visibility.Visible;
						txtGearBoxSerialNumber.Visibility = Visibility.Visible;
						rowGearBoxSerialNumber.Height = GridLength.Auto;

						oProduction_Test = new Production_Test_S3_5();
						oProduction_Test.onShow_UI_Result += new Production_Test_S3_5.ShowUIResult_Event_Handler(Show_UI_Result);
						oProduction_Test.onShow_Information_Box += new Production_Test_S3_5.ShowInformationBox_Event_Handler(Show_Information_Box);
						oProduction_Test.onShow_StatusBar += new Production_Test_S3_5.ShowStatusBar_Event_Handler(Show_StatusBar);
						oProduction_Test.onRunTestTimer += new Production_Test_S3_5.RunTestTimer_Event_Handler(RunTestTimer);

						break;
					case "RD_S4":
						lblTestNumber.Content = "工單單號：";
						lblSerialNumber.Visibility = Visibility.Hidden;
						txtSerialNumber.Visibility = Visibility.Hidden;
						rowSerialNumber.Height = new GridLength(0);
						lblGearBoxSerialNumber.Content = "齒輪箱流水號：";
						lblGearBoxSerialNumber.Visibility = Visibility.Visible;
						txtGearBoxSerialNumber.Visibility = Visibility.Visible;
						rowGearBoxSerialNumber.Height = GridLength.Auto;

						oProduction_Test = new Production_Test_S4();
						oProduction_Test.onShow_UI_Result += new Production_Test_S4.ShowUIResult_Event_Handler(Show_UI_Result);
						oProduction_Test.onShow_Information_Box += new Production_Test_S4.ShowInformationBox_Event_Handler(Show_Information_Box);
						oProduction_Test.onShow_StatusBar += new Production_Test_S4.ShowStatusBar_Event_Handler(Show_StatusBar);
						oProduction_Test.onRunTestTimer += new Production_Test_S4.RunTestTimer_Event_Handler(RunTestTimer);
						break;

					case "RD_S5":
						lblTestNumber.Content = "工單單號：";
						lblSerialNumber.Visibility = Visibility.Hidden;
						txtSerialNumber.Visibility = Visibility.Hidden;
						rowSerialNumber.Height = new GridLength(0);
						lblGearBoxSerialNumber.Content = "齒輪箱流水號：";
						lblGearBoxSerialNumber.Visibility = Visibility.Visible;
						txtGearBoxSerialNumber.Visibility = Visibility.Visible;
						rowGearBoxSerialNumber.Height = GridLength.Auto;

						oProduction_Test = new Production_Test_S5();
						oProduction_Test.onShow_UI_Result += new Production_Test_S5.ShowUIResult_Event_Handler(Show_UI_Result);
						oProduction_Test.onShow_Information_Box += new Production_Test_S5.ShowInformationBox_Event_Handler(Show_Information_Box);
						oProduction_Test.onShow_StatusBar += new Production_Test_S5.ShowStatusBar_Event_Handler(Show_StatusBar);
						oProduction_Test.onRunTestTimer += new Production_Test_S5.RunTestTimer_Event_Handler(RunTestTimer);
						break;
				}

				oProduction_Test.New_Default_Config(); //產生新的Config
			}));
		}

		void InitTask(bool bReadConfigFlag)
		{
			Config.bCan_Run_Flag = true;

			//判斷標準
			// 1. 程式版本要符合設定檔
			// 2. 產線電腦要連上區網,但不一定要連上DB Server

			//讀取環境設定
			if (bReadConfigFlag)
				Config.Read_Config(true); //重讀設定檔,但作存儲(因系統環境設定是使用Config.txt作編輯設定,啟動測試程式從DB取得測試條件)

			string sProgName = System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName;
			string[] arytmp = sProgName.Split("\\");
			sProgName = arytmp[arytmp.Length - 1];

			string sProgVer = System.Diagnostics.Process.GetCurrentProcess().MainModule.FileVersionInfo.FileVersion;


			Dispatcher.Invoke(new Action(() =>
			{
				this.Title = "GIANT_RD產測程式";
			}));

			if ((sProgName.ToUpper() != Config.TestProg_exe.ToUpper()) ||
				(sProgVer.ToUpper() != Config.TestProg_ver.ToUpper()))
			{
				string sMsg = "程式代號:" + Config.TestProg_NO + "\n";
				sMsg += "生效程式:" + Config.TestProg_exe + " ";
				sMsg += "版本:" + Config.TestProg_ver + "\n";
				sMsg += "產測程式:" + sProgName + " ";
				sMsg += "版本:" + sProgVer + "\n";
				sMsg += "二者不符，請確認!!";
				Show_Information_Box(sMsg);
				//MessageBox.Show(sMsg);
				Config.bCan_Run_Flag = false;
				return;
			}

			Dispatcher.Invoke(new Action(() =>
			{
				this.Title = "GIANT_RD產測程式 - (" + Config.TestProg_ver + ")";
				this.Title += " - " + (SQLControl.DBConnState_Server == DBConnState.Connected ? "Sever端測試" : "本機端測試") + "(" + Config.DB_Name + ")";
			}));

			//掃描Barcode連接狀況
			if (oBarcode_Scanner.Serial_Port_Init(Config.Barcode_Scanner_Comport))
			{
				oBarcode_Scanner.Scanner_Handler += new Barcode_Scanner.ScannerDataReceivedEventHandler(Scanner_Data_Handler);
			}
			else
			{
				Show_Information_Box("無法連接掃描器，請接上掃描器重新啟動程式");
				//MessageBox.Show("無法連接掃描器，請接上掃描器重新啟動程式");
				Config.bCan_Run_Flag = false;
			}

			//與DB連線狀況(至少本機端要是正常的)
			if (SQLControl.DBConnState_Server != DBConnState.Connected && SQLControl.DBConnState_Local != DBConnState.Connected)
			{
				Show_Information_Box("無法連線Server與Local資料庫" + Config.DB_Name + "，請確認後重新啟動程式");
				//MessageBox.Show("無法連線Server與Local資料庫" + Config.DB_Name + "，請確認後重新啟動程式");
				Config.bCan_Run_Flag = false;
			}
			else
			{
				if (SQLControl.DBConnState_Server != DBConnState.Connected && SQLControl.DBConnState_Local == DBConnState.Connected)
				{
					Show_Information_Box("Server連線異常，生產履歷暫存至產線電腦!!");
					//MessageBox.Show("Server連線異常，生產履歷暫存至產線電腦!!");
				}
			}

			//表示沒有連上區網(會影響取得前一站點旳生產履歷)
			if (Config.DB_Name == Config.PROD_DB && Config.CheckNetStatus(true) == false)
			{
				Show_Information_Box("此產線電腦[正式區]沒有連上區域網路，請確認後重新啟動程式");
				//MessageBox.Show("此產線電腦[正式區]沒有連上區域網路，請確認後重新啟動程式");
				Config.bCan_Run_Flag = false;
			}
		}
		private void Show_UI_Result(test_status result)
		{
			Dispatcher.Invoke(new Action(() =>
			{
				switch (result)
				{
					case test_status.NULL:
						{

							break;
						}
					case test_status.PASS:
						{
							lblResult.Content = "PASS";
							lblResult.Background = new SolidColorBrush(Colors.Green);
							break;
						}
					case test_status.FAIL:
						{
							lblResult.Content = "FAIL";
							lblResult.Background = new SolidColorBrush(Colors.Red);
							break;
						}
					case test_status.ERROR:
						{
							lblResult.Content = "ERROR";
							lblResult.Background = new SolidColorBrush(Colors.Red);
							break;
						}
					case test_status.Testing:
						{
							lblResult.Content = "Testing";
							lblResult.Background = new SolidColorBrush(Colors.Yellow);
							break;
						}
					case test_status.Programing:
						{
							lblResult.Content = "Programing";
							lblResult.Background = new SolidColorBrush(Colors.Orange);
							break;
						}
				}
			}));
		}

		private void Show_Information_Box(string text)
		{
			Dispatcher.Invoke(new Action(() =>
			{
				if (txtInformationBox.Text == "")
					txtInformationBox.Text = text;
				else
					txtInformationBox.Text += "\n" + text;

				if (!text.Contains("耗用時間"))
				{
					if (txtGearBoxSerialNumber.Text.Length > 0)
						text = txtGearBoxSerialNumber.Text + " | " + text;

					if (txtSerialNumber.Text.Length > 0)
						text = txtSerialNumber.Text + " | " + text;

					if (txtTestNumber.Text.Length > 0)
						text = txtTestNumber.Text + " | " + text;

					//MsgManager.WriteLog(text);
				}
			}));
		}

		private void Show_StatusBar(string text)
		{
			Dispatcher.Invoke(new Action(() =>
			{
				statusBar.Items.Clear();
				statusBar.Items.Add(new StatusBarItem { Content = text });

				MsgManager.WriteLog(text);
			}));
		}

		private void Scanner_Data_Handler(string data)
		{
			if (Config.bCan_Run_Flag == false)
			{
				MessageBox.Show("請排除異常並重新啟動程式！！");
				return;
			}

			Debug.WriteLine("bar_code = " + data + " len:" + data.Length);
			if (data.Length > 20) return;
			bool start_test = false;

			Dispatcher.Invoke(new Action(() =>
			{
				if (lblResult.Content.ToString() != "" || txtInformationBox.Text != "")
				{
					Clean_UI();
				}

				string identify = data[0].ToString() + data[1].ToString();

				if (data.Length == 14)
				{
					if (oBarcode_Decode.qrcode_check_legal(data))
					{
						switch (data[0])
						{
							case 'G':
								{
									txtGearBoxSerialNumber.Text = data;
									break;
								}
							case 'M':
								{
									txtSerialNumber.Text = data;
									break;
								}
							case 'P':
								{
									if (data[1].Equals('R'))
									{
										txtSerialNumber.Text = data;
									}
									break;
								}
							case 'H':
								{
									txtGearBoxSerialNumber.Text = data;
									break;
								}
							default:
								break;
						}
					}
				}
				else if (identify == "OP")
				{
					bool bScanOK = true;
					if (data.Length > 15)
					{
						MessageBox.Show("[操作人員]長度不可>15字元");
						return;
					}

					switch (Config.Step_ID)
					{
						case "PCBA_IQC":
						case "RD_S1":
						case "MOTOR_IQC":
							if (txtSerialNumber.Text == "" || txtTestNumber.Text == "")
								bScanOK = false;
							break;

						case "RD_S2":
						case "RD_S3":
							if (txtTestNumber.Text == "" || txtGearBoxSerialNumber.Text == "" || txtSerialNumber.Text == "")
								bScanOK = false;
							break;

						case "RD_S4":
						case "RD_S5":
							if (txtTestNumber.Text == "" || txtGearBoxSerialNumber.Text == "")
								bScanOK = false;
							break;

						default:
							bScanOK = false;
							break;
					}

					if (bScanOK)
					{
						txtOperator.Text = data;

						start_test = true;
					}
					else
					{
						Clean_UI();
						MessageBox.Show("請依畫面呈現掃描所需欄位值");
					}
				}
				else if (data.Equals("Tektro@01"))  //固定為9碼
				{
					WinConfig wConfig = new WinConfig();
					bool? t = wConfig.ShowDialog();

					//if (t == true)
					//{
					Clean_UI();
					InitTask(false);
					//}

				}
				else
				{
					if (Config.Step_ID.IndexOf("IQC") > 0)
					{
						//if (data[0] == 'W' && data.Length == 13) //
						//工單固定為13碼
						if (data.Length == 12 || data.Substring(0, 5).ToUpper() == "BOSCH") //T00.01.04 改使用檢驗單號12碼
							txtTestNumber.Text = data;
						else
						{
							MessageBox.Show("[檢驗單號]長度為12字元");
							return;
						}
					}
					else
					{
						if ((data[0] == 'W' && data.Length == 13) || data.Substring(0, 5).ToUpper() == "BOSCH") //工單單號固定為13碼
							txtTestNumber.Text = data;
						else
						{
							MessageBox.Show("[工單單號]長度為13字元");
							return;
						}
					}
				}
			}));
			if (start_test)
			{
				update_Production_Test_data();
				oProduction_Test.Test_Process();
			}
		}
		private void update_Production_Test_data()
		{
			Dispatcher.Invoke(new Action(() =>
			{
				oProduction_Test.TestNumber = txtTestNumber.Text;
				oProduction_Test.SerialNumber = txtSerialNumber.Text;
				oProduction_Test.GearBoxSerialNumber = txtGearBoxSerialNumber.Text;
				oProduction_Test.OperatorNumber = txtOperator.Text;
			}));
		}
		private void Clean_UI()
		{
			lblTestTime.Content = "測試時間：";

			txtTestNumber.Text = "";
			txtSerialNumber.Text = "";
			txtGearBoxSerialNumber.Text = "";
			txtOperator.Text = "";

			txtInformationBox.Text = "";
			lblResult.Content = "";
			lblResult.Background = new SolidColorBrush(Colors.White);
		}
		private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
		{
			oBarcode_Scanner.Serial_Port_Close();
		}

		private void lblStepID_MouseUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
		{
			WinConfig wConfig = new WinConfig();
			bool? t = wConfig.ShowDialog();

			//if (t == true)
			//{
			Clean_UI();
			InitTask(false);
			//}
		}

		private void lblTestTime_MouseUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
		{
            /*
			return;
			
			if (Config.bCan_Run_Flag == false)
			{
				MessageBox.Show("請排除異常並重新啟動程式！！");
				return;
			}
			*/
            Clean_UI();

			if (Config.Step_ID.Equals("MOTOR_IQC") || Config.Step_ID.Equals("RD_S2"))
			{
				txtSerialNumber.Text = "M0030000000001";
			}
			else
			{
				txtSerialNumber.Text = "PR03000000173D";
			}

			txtTestNumber.Text = "dji_test_drive";
			txtGearBoxSerialNumber.Text = "GRDJ0000000001";
			txtOperator.Text = "20230019";

			update_Production_Test_data();
			oProduction_Test.Test_Process();
		}

	}
}
