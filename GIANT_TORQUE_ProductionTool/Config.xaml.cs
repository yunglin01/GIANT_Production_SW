using System;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.IO;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Forms;

namespace testwork
{
	/// <summary>
	/// Config.xaml 的互動邏輯
	/// </summary>
	public partial class Config : Window
	{
		public const int Init_Motor_period = 1000;
		public const int Init_Motor_duty = 100;

		public const int Init_Torque_limit = 15;
		public const int Init_Torque_threshold = 13;

		public Config()
		{
			InitializeComponent();
			Init();

		}

		void Init()
		{
			if (!File.Exists(Config_Tool.path))
			{
				Config_Tool.New_Config();
			}

			Config_Tool.Read_Config();


			textBox_PowerSupply_Voltage.Text = Config_Tool.PowerSupply_voltage;
			textBox_PowerSupply_Current.Text = Config_Tool.PowerSupply_current;

			textBox_motor_period.Text = Config_Tool.Motor_period.ToString();
			textBox_motor_duty.Text = Config_Tool.Motor_duty.ToString();

			textBox_report_path.Text = Config_Tool.Report_Path;

			textBox_Barcode_scanner_comport.Text = Config_Tool.Scanner_comport;
			textBox_Operator.Text = Config_Tool.Operator;
			textBox_Allowtesting.Text = Config_Tool.Allowtesting;
			textBox_torque_limit.Text = Config_Tool.Torque_limit.ToString();
			textBox_torque_threshold.Text = Config_Tool.Torque_threshold.ToString();
		}

		private void But_OK_Click(object sender, RoutedEventArgs e)
		{
			Config_Tool.PowerSupply_voltage = textBox_PowerSupply_Voltage.Text;
			Config_Tool.PowerSupply_current = textBox_PowerSupply_Current.Text;

			Config_Tool.Scanner_comport = textBox_Barcode_scanner_comport.Text;
			Config_Tool.Operator = textBox_Operator.Text;
			Config_Tool.Allowtesting = textBox_Allowtesting.Text;

			try
			{
				Config_Tool.Motor_period = Convert.ToInt32(textBox_motor_period.Text);
			}
			catch
			{
				Config_Tool.Motor_period = Init_Motor_period;
			}
			try
			{
				Config_Tool.Motor_duty = Convert.ToInt32(textBox_motor_duty.Text);
			}
			catch
			{
				Config_Tool.Motor_duty = Init_Motor_duty;
			}

			try
			{
				Config_Tool.Torque_limit = Convert.ToInt32(textBox_torque_limit.Text);
			}
			catch
			{
				Config_Tool.Torque_limit = Init_Torque_limit;
			}
			try
			{
				Config_Tool.Torque_threshold = Convert.ToInt32(textBox_torque_threshold.Text);
			}
			catch
			{
				Config_Tool.Torque_threshold = Init_Torque_threshold;
			}


			Config_Tool.Report_Path = textBox_report_path.Text;

			Config_Tool.Save_Config();
			DialogResult = true;
		}

		private void But_Cancel_Click(object sender, RoutedEventArgs e)
		{
			DialogResult = false;
		}

		private void Button_Click(object sender, RoutedEventArgs e)
		{
			FolderBrowserDialog path = new FolderBrowserDialog();
			path.ShowDialog();
			this.textBox_report_path.Text = path.SelectedPath;
		}
	}

	public class Config_Tool
	{
		public static string path = @".\Config.txt";

		public const string PATH_REPORT = "[TEST REPORT PATH]";

		public const string POWER_SUPPLY_VOLTAGE = "[VOLTAGE]";
		public const string POWER_SUPPLY_CURRENT = "[CURRENT]";

		public const string MOTOR_PERIOD = "[MOTOR PERIOD]";
		public const string MOTOR_DUTY = "[MOTOR DUTY]";

		public const string BARCODE_SCANNER_COMPORT = "[BARCODE SCANNER COMPORT]";
		public const string OPERATOR = "[OPERATOR]";
		public const string ALLOWTESTING = "[ALLOWTESTING]";
		public const string TORQUE_LIMIT = "[TORQUE LIMIT]";
		public const string TORQUE_THRESHOLD = "[TORQUE THRESHOLD]";


		public static string Report_Path;
		public static string PowerSupply_voltage;
		public static string PowerSupply_current;
		public static int Motor_period;
		public static int Motor_duty;

		public static string Scanner_comport;
		public static string Operator;
		public static string Allowtesting;
		public static int Torque_limit;
		public static int Torque_threshold;

		public static void Read_Config()
		{
			Report_Path = Read_Config_String(PATH_REPORT);
			PowerSupply_voltage = Read_Config_String(POWER_SUPPLY_VOLTAGE);
			PowerSupply_current = Read_Config_String(POWER_SUPPLY_CURRENT);

			Scanner_comport = Read_Config_String(BARCODE_SCANNER_COMPORT);
			Operator = Read_Config_String(OPERATOR);
			Allowtesting = Read_Config_String(ALLOWTESTING);
			try
			{
				Motor_period = Convert.ToInt32(Read_Config_String(MOTOR_PERIOD));
			}
			catch
			{
				Motor_period = Config.Init_Motor_period;
			}
			try
			{
				Motor_duty = Convert.ToInt32(Read_Config_String(MOTOR_DUTY));
			}
			catch
			{
				Motor_duty = Config.Init_Motor_duty;
			}

			try
			{
				Torque_limit = Convert.ToInt32(Read_Config_String(TORQUE_LIMIT));
			}
			catch
			{
				Torque_limit = Config.Init_Torque_limit;
			}
			try
			{
				Torque_threshold = Convert.ToInt32(Read_Config_String(TORQUE_THRESHOLD));
			}
			catch
			{
				Torque_threshold = Config.Init_Torque_threshold;
			}
		}

		public static string Read_Config_String(string text)
		{
			string line;
			string target_text = "";
			try
			{
				if (!File.Exists(Config_Tool.path))
				{
					Config_Tool.New_Config();
				}

				System.IO.StreamReader file = new System.IO.StreamReader(path);
				while ((line = file.ReadLine()) != null)
				{
					Console.WriteLine(line);
					if (line.Contains(text))
					{
						string[] str_arr = line.Split(',');
						target_text = str_arr[1];
					}
				}

				file.Close();

				return target_text;
			}
			catch
			{
				return "";
			}
		}
		public static void New_Config()
		{
			try
			{
				if (!File.Exists(path))
				{
					using (StreamWriter sw = File.CreateText(path))
					{
						sw.WriteLine(PATH_REPORT + "," + "C:\\");
						sw.WriteLine(POWER_SUPPLY_VOLTAGE + "," + "12");
						sw.WriteLine(POWER_SUPPLY_CURRENT + "," + "5");
						sw.WriteLine(MOTOR_PERIOD + "," + Config.Init_Motor_period);
						sw.WriteLine(MOTOR_DUTY + "," + Config.Init_Motor_duty);

						sw.WriteLine(BARCODE_SCANNER_COMPORT + "," + "COM3");
						sw.WriteLine(OPERATOR + "," + "OP_ABC");
						sw.WriteLine(ALLOWTESTING + "," + "yes");
						sw.WriteLine(TORQUE_LIMIT + "," + Config.Init_Torque_limit);
						sw.WriteLine(TORQUE_THRESHOLD + "," + Config.Init_Torque_threshold);
						sw.Close();
					}
				}
			}
			catch
			{

			}
		}
		public static void Save_Config()
		{
			try
			{
				using (StreamWriter sw = new StreamWriter(path, false))
				{
					sw.WriteLine(PATH_REPORT + "," + Report_Path);
					sw.WriteLine(POWER_SUPPLY_VOLTAGE + "," + PowerSupply_voltage);
					sw.WriteLine(POWER_SUPPLY_CURRENT + "," + PowerSupply_current);
					sw.WriteLine(MOTOR_PERIOD + "," + Motor_period);
					sw.WriteLine(MOTOR_DUTY + "," + Motor_duty);

					sw.WriteLine(BARCODE_SCANNER_COMPORT + "," + Scanner_comport);
					sw.WriteLine(OPERATOR + "," + Operator);
					sw.WriteLine(ALLOWTESTING + "," + Allowtesting);
					sw.WriteLine(TORQUE_LIMIT + "," + Torque_limit);
					sw.WriteLine(TORQUE_THRESHOLD + "," + Torque_threshold);
					sw.Close();
				}
			}
			catch
			{

			}
		}

	}
}
