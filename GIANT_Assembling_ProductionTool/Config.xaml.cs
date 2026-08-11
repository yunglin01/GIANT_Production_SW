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


namespace testwork
{
	/// <summary>
	/// Config.xaml 的互動邏輯
	/// </summary>
	public partial class Config : Window
	{
		public const string Init_PowerSupply_Voltage = "12";
		public const string Init_PowerSupply_Current = "5";
		public const string Init_HeightGage_Comport = "COM7";
		public const string Init_Step1_HeightGage_Target = ""; //1.0
        public const string Init_Step2_HeightGage_Target = ""; //1.5
        public const string Init_Step3_HeightGage_Target = ""; //2.0
		public const string Init_HeightGage_Tolerance = "0.01";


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
			textBox_HeightGage_comport.Text = Config_Tool.HeightGage_comport;
			textBox_Step1_HeightGage_Target.Text = Config_Tool.Step1_HeightGage_Target.ToString();
            textBox_Step2_HeightGage_Target.Text = Config_Tool.Step2_HeightGage_Target.ToString();
            textBox_Step3_HeightGage_Target.Text = Config_Tool.Step3_HeightGage_Target.ToString();
			textBox_HeightGage_Tolerance.Text = Config_Tool.HeightGage_Tolerance.ToString();

		}

		private void btnOK_Click(object sender, RoutedEventArgs e)
		{
			
			Config_Tool.PowerSupply_voltage = textBox_PowerSupply_Voltage.Text;
			Config_Tool.PowerSupply_current = textBox_PowerSupply_Current.Text;
			Config_Tool.HeightGage_comport = textBox_HeightGage_comport.Text;
            Config_Tool.Step1_HeightGage_Target = textBox_Step1_HeightGage_Target.Text;
            Config_Tool.Step2_HeightGage_Target = textBox_Step2_HeightGage_Target.Text;
            Config_Tool.Step3_HeightGage_Target = textBox_Step3_HeightGage_Target.Text;
            Config_Tool.HeightGage_Tolerance = textBox_HeightGage_Tolerance.Text;


			bool bSetOK = true;     //設定值不可以有錯
            bool bTargetOK = false; //目標值只要有一個設定OK即可
            double tmp = 0;

            try
            {
                tmp = Convert.ToDouble(textBox_PowerSupply_Voltage.Text);
                tmp = Convert.ToDouble(textBox_PowerSupply_Current.Text);
                tmp = Convert.ToDouble(textBox_HeightGage_Tolerance.Text);
            }
            catch
            {
				bSetOK = false; //設定有錯
            }

            try
			{
                tmp = Convert.ToDouble(textBox_Step1_HeightGage_Target.Text);
                bTargetOK = true;
            }
			catch
			{		
			}

            try
            {
                tmp = Convert.ToDouble(textBox_Step2_HeightGage_Target.Text);
                bTargetOK = true;
            }
            catch
            {
            }

            try
            {
                tmp = Convert.ToDouble(textBox_Step3_HeightGage_Target.Text);
                bTargetOK = true;
            }
            catch
            {
            }

			if (bSetOK && bTargetOK) 
			{
                Config_Tool.Save_Config();
                DialogResult = true;
            }
			else
			{
				if (bSetOK == false)
					MessageBox.Show("設定值有誤");
				else if (bTargetOK == false)
					MessageBox.Show("目標值至少要設定一個(Step)");

                DialogResult = false;
			}

		}

		private void btnCancel_Click(object sender, RoutedEventArgs e)
		{
			DialogResult = false;
		}

    }

    public class Config_Tool
	{
		public static string path = @".\Config.txt";

		public const string POWER_SUPPLY_VOLTAGE = "[VOLTAGE]";
		public const string POWER_SUPPLY_CURRENT = "[CURRENT]";
        public const string HEIGHTGAGE_COMPORT = "[HEIGHTGAGE COMPORT]";
		public const string STEP1_HEIGHTGAGE_TARGET = "[STEP1_HEIGHTGAGE_TARGET]";
		public const string STEP2_HEIGHTGAGE_TARGET = "[STEP2_HEIGHTGAGE_TARGET]";
		public const string STEP3_HEIGHTGAGE_TARGET = "[STEP3_HEIGHTGAGE_TARGET]";
		public const string HEIGHTGAGE_TOLERANCE = "[HEIGHTGAGE_TOLERANCE]";
	
		public static string PowerSupply_voltage;
		public static string PowerSupply_current;
        public static string HeightGage_comport;
		public static string Step1_HeightGage_Target;
        public static string Step2_HeightGage_Target;
        public static string Step3_HeightGage_Target;
		public static string HeightGage_Tolerance;


        public static void Read_Config()
		{
            PowerSupply_voltage = Read_Config_String(POWER_SUPPLY_VOLTAGE);
            PowerSupply_current = Read_Config_String(POWER_SUPPLY_CURRENT);
            HeightGage_comport = Read_Config_String(HEIGHTGAGE_COMPORT);
            Step1_HeightGage_Target = Read_Config_String(STEP1_HEIGHTGAGE_TARGET);
            Step2_HeightGage_Target = Read_Config_String(STEP2_HEIGHTGAGE_TARGET);
            Step3_HeightGage_Target = Read_Config_String(STEP3_HEIGHTGAGE_TARGET);
            HeightGage_Tolerance = Read_Config_String(HEIGHTGAGE_TOLERANCE);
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
						sw.WriteLine(POWER_SUPPLY_VOLTAGE + "," + Config.Init_PowerSupply_Voltage);
						sw.WriteLine(POWER_SUPPLY_CURRENT + "," + Config.Init_PowerSupply_Current);
                        sw.WriteLine(HEIGHTGAGE_COMPORT + "," + Config.Init_HeightGage_Comport);
						sw.WriteLine(STEP1_HEIGHTGAGE_TARGET + "," + Config.Init_Step1_HeightGage_Target);
                        sw.WriteLine(STEP2_HEIGHTGAGE_TARGET + "," + Config.Init_Step2_HeightGage_Target);
                        sw.WriteLine(STEP3_HEIGHTGAGE_TARGET + "," + Config.Init_Step3_HeightGage_Target);
                        sw.WriteLine(HEIGHTGAGE_TOLERANCE + "," + Config.Init_HeightGage_Tolerance);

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
					sw.WriteLine(POWER_SUPPLY_VOLTAGE + "," + PowerSupply_voltage);
					sw.WriteLine(POWER_SUPPLY_CURRENT + "," + PowerSupply_current);
                    sw.WriteLine(HEIGHTGAGE_COMPORT + "," + HeightGage_comport);
					sw.WriteLine(STEP1_HEIGHTGAGE_TARGET + "," + Step1_HeightGage_Target);
                    sw.WriteLine(STEP2_HEIGHTGAGE_TARGET + "," + Step2_HeightGage_Target);
                    sw.WriteLine(STEP3_HEIGHTGAGE_TARGET + "," + Step3_HeightGage_Target);
                    sw.WriteLine(HEIGHTGAGE_TOLERANCE + "," + HeightGage_Tolerance);

                    sw.Close();
				}
			}
			catch
			{

			}
		}

	}
}
