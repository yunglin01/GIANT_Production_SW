using System;
using System.Windows;
using System.Windows.Media;
using System.Diagnostics;
using System.Threading;

namespace testwork
{
	/// <summary>
	/// Interaction logic for MainWindow.xaml
	/// </summary>
	public partial class MainWindow : Window
	{
		Barcode_Scanner barcode_Scanner = new Barcode_Scanner();
		Production_Test production_test = new Production_Test();
		Barcode_Decode barcode_Decode = new Barcode_Decode();

		public MainWindow()
		{
			InitializeComponent();

#if ENABLE_MOTOR_REVERSE
			this.Title = "GIANT_TORQUE_ProductionTool{Motor Reverse} - (T00.00.08)";
#else
			this.Title = "GIANT_TORQUE_ProductionTool - (T00.00.08)";
#endif

			production_test.Test_Status_Handler += new Production_Test.Test_Status_Event_Handler(UI_result_update);
			production_test.Update_Inf_Handler += new Production_Test.Update_Inf_Event_Handler(Show_infromion_BOX);
            production_test.EncoderWarningReceived += OnEncoderWarningReceived;




            Config_Tool.Read_Config();

			if (barcode_Scanner.Serial_Port_Init(Config_Tool.Scanner_comport))
			{
				barcode_Scanner.Scanner_Handler += new Barcode_Scanner.ScannerDataReceivedEventHandler(Scanner_Data_Handler);
			}
			else
			{
				Show_infromion_BOX("無法連接掃描器，請接上掃描器重新啟動程式");
				MessageBox.Show("無法連接掃描器，請接上掃描器重新啟動程式");
			}
		}
		private void UI_result_update(test_status result)
		{
			Dispatcher.BeginInvoke(new Action(() =>
			{
				switch (result)
				{
					case test_status.NULL:
						{

							break;
						}
					case test_status.PASS:
						{
							production_test.Test_End();
							BtnConfig.IsEnabled = true;
							Label_result.Content = "PASS";
							Label_result.Background = new SolidColorBrush(Colors.Green);
							break;
						}
					case test_status.FAIL:
						{
							production_test.Test_End();
							BtnConfig.IsEnabled = true;
							Label_result.Content = "FAIL";
							Label_result.Background = new SolidColorBrush(Colors.Red);
							break;
						}
					case test_status.ERROR:
						{
							production_test.Test_End();
							BtnConfig.IsEnabled = true;
							Label_result.Content = "ERROR";
							Label_result.Background = new SolidColorBrush(Colors.Red);
							break;
						}
					case test_status.Testing:
						{
							Label_result.Content = "Testing";
							Label_result.Background = new SolidColorBrush(Colors.Yellow);
							break;
						}
					case test_status.Programing:
						{
							Label_result.Content = "Programing";
							Label_result.Background = new SolidColorBrush(Colors.Orange);
							break;
						}
					case test_status.WAITING:
						{
							Label_result.Content = "Waiting";
							Label_result.Background = new SolidColorBrush(Colors.Yellow);
							break;
						}
					case test_status.Adjust:
						{
							Label_result.Content = "Adjust";
							Label_result.Background = new SolidColorBrush(Colors.Yellow);
							break;
						}
				}
			}));
		}

		private void Show_infromion_BOX(string text)
		{
			Dispatcher.BeginInvoke(new Action(() =>
			{
               
                if (infromion_BOX.Text == "")
					infromion_BOX.Text = text;
				else
					infromion_BOX.Text += "\n" + text;
			}));
		}

        private void OnEncoderWarningReceived(string text)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (string.IsNullOrEmpty(text))
                {
                    EncoderWarning_BOX.Visibility = Visibility.Collapsed;
                    EncoderWarning_BOX.Text = string.Empty;
                }
                else
                {
                    EncoderWarning_BOX.Visibility = Visibility.Visible;
                    EncoderWarning_BOX.Text = text;
                }
            }));
        }

        private void Scanner_Data_Handler(string data)
		{
			Debug.WriteLine("bar_code = " + data + " len:" + data.Length);
			if (data.Length > 20) return;

			Dispatcher.BeginInvoke(new Action(() =>
			{
				if (Label_result.Content.ToString() != "")
		{
					//clean_UI();
		}
				string identify = data[0].ToString() + data[1].ToString();


				if (barcode_Decode.qrcode_check_legal(data))

		{
					switch (data[0])
					{
						case 'G':
							{
								production_test.gb_serial_num = data;
			BtnConfig.IsEnabled = false;
            EncoderWarning_BOX.Visibility = Visibility.Collapsed;
            EncoderWarning_BOX.Text = "";
			infromion_BOX.Text = "";
			Thread thread = new Thread(production_test.Test_Process);
			thread.IsBackground = true;
			thread.Start();
								break;
							}
						default:
							{
								Show_infromion_BOX("無效條碼");
								MessageBox.Show("無效條碼");
							}
							break;
					}
				}
				else
				{
					Show_infromion_BOX("無效條碼");
					MessageBox.Show("無效條碼");
				}
			}));
		}

		private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
		{
			barcode_Scanner.Serial_Port_Close();
		}

		private void Config(object sender, RoutedEventArgs e)
		{
			Config config = new Config();
			bool? t = config.ShowDialog();
		}
	}
}
