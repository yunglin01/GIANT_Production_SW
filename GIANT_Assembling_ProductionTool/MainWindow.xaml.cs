using System;
using System.Windows;
using System.Windows.Media;
using System.Diagnostics;

namespace testwork
{
	/// <summary>
	/// Interaction logic for MainWindow.xaml
	/// </summary>
	public partial class MainWindow : Window
	{
		Production_Test production_test = new Production_Test();
		public MainWindow()
		{
			InitializeComponent();

            //將作業系統中，同樣的 Process 名稱全都取回來存進 Process 陣列
            string ProcessName = Process.GetCurrentProcess().ProcessName;
            Process[] p = Process.GetProcessesByName(ProcessName);
            if (p.Length > 1)
            {
                System.Environment.Exit(1);
            }

            production_test.Test_Status_Handler += new Production_Test.Test_Status_Event_Handler(UI_result_update);
			production_test.Update_Inf_Handler += new Production_Test.Update_Inf_Event_Handler(Show_infromion_BOX);

			Config_Tool.Read_Config();

			BtnStep1.IsEnabled = false;
			BtnStep2.IsEnabled = false;
			BtnStep3.IsEnabled = false;
            if (Config_Tool.Step1_HeightGage_Target.Length > 0)
                BtnStep1.IsEnabled = true;

			if(Config_Tool.Step2_HeightGage_Target.Length > 0)
                BtnStep2.IsEnabled = true;

			if(Config_Tool.Step3_HeightGage_Target.Length > 0)
				BtnStep3.IsEnabled = true;
        }

		private void UI_result_update(test_status result)
		{
            Show_infromion_BOX("test_status = " + result.ToString());

            Dispatcher.Invoke(new Action(() =>
			{
                switch (result)
				{
					case test_status.NULL:
						{

							break;
						}
					case test_status.OK:
						{
							Label_result.Content = "OK";
							Label_result.Background = new SolidColorBrush(Colors.Green);
                            if (Config_Tool.Step1_HeightGage_Target.Length > 0)
                                BtnStep1.IsEnabled = true;

                            if (Config_Tool.Step2_HeightGage_Target.Length > 0)
                                BtnStep2.IsEnabled = true;

                            if (Config_Tool.Step3_HeightGage_Target.Length > 0)
                                BtnStep3.IsEnabled = true;
                            break;
						}
					case test_status.NG:
						{
							Label_result.Content = "NG";
							Label_result.Background = new SolidColorBrush(Colors.Red);
                            if (Config_Tool.Step1_HeightGage_Target.Length > 0)
                                BtnStep1.IsEnabled = true;

                            if (Config_Tool.Step2_HeightGage_Target.Length > 0)
                                BtnStep2.IsEnabled = true;

                            if (Config_Tool.Step3_HeightGage_Target.Length > 0)
                                BtnStep3.IsEnabled = true;
                            break;
						}
					case test_status.ERROR:
						{
							Label_result.Content = "ERROR";
							Label_result.Background = new SolidColorBrush(Colors.Red);
                            if (Config_Tool.Step1_HeightGage_Target.Length > 0)
                                BtnStep1.IsEnabled = true;

                            if (Config_Tool.Step2_HeightGage_Target.Length > 0)
                                BtnStep2.IsEnabled = true;

                            if (Config_Tool.Step3_HeightGage_Target.Length > 0)
                                BtnStep3.IsEnabled = true;
                            break;
						}
					case test_status.Runing:
						{
							Label_result.Content = "Runing";
							Label_result.Background = new SolidColorBrush(Colors.Yellow);
							break;
						}
				}


			}));
		}

		private void Show_infromion_BOX(string text)
		{
			Dispatcher.Invoke(new Action(() =>
			{
				if (infromion_BOX.Text == "")
					infromion_BOX.Text = text;
				else
					infromion_BOX.Text += "\n" + text;
			}));
		}

		private void clean_UI()
		{
			infromion_BOX.Text = "";
			Label_result.Content = "";
			Label_result.Background = new SolidColorBrush(Colors.White);
		}

		private void BtnStep1_Click(object sender, RoutedEventArgs e)
		{
			clean_UI();
			BtnStep1.IsEnabled = false;
			BtnStep2.IsEnabled = false;
			BtnStep3.IsEnabled = false;
			production_test.Step1();
		}

		private void BtnStep2_Click(object sender, RoutedEventArgs e)
		{
			clean_UI();
			BtnStep1.IsEnabled = false;
			BtnStep2.IsEnabled = false;
			BtnStep3.IsEnabled = false;
			production_test.Step2();
		}

		private void BtnStep3_Click(object sender, RoutedEventArgs e)
		{
			clean_UI();
			BtnStep1.IsEnabled = false;
			BtnStep2.IsEnabled = false;
			BtnStep3.IsEnabled = false;
			production_test.Step3();
		}
	}
}
