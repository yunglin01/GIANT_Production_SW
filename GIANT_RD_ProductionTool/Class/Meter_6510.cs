using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NationalInstruments.VisaNS;
using System.Threading;

public class Meter_6510
{
	private MessageBasedSession mbSession_6510;

	//string ResourceName_6510 = "USB0::0x05E6::0x6510::04392871::INSTR";

	string[] mb_6510_set_Vtest_cmd_arr = new string[] { "*RST", "SENS:FUNC 'VOLT:DC', (@101)", "SENS:VOLT:RANG 10, (@101)", "SENS:VOLT:NPLC 10, (@101)", "DISP:VOLT:DIG 4, (@101)",
														"SENS:VOLT:DC:AZER ON, (@101)", "ROUT:SCAN (@101)", "ROUT:SCAN:COUN:SCAN 1" };

	string[] mb_6510_set_Itest_cmd_arr = new string[] { "*RST", "SENS:FUNC 'CURR:DC', (@122)", "SENS:CURR:NPLC 10, (@122)", "ROUT:SCAN (@122)", "ROUT:SCAN:COUN:SCAN 1" };


	//string[] mb_6510_set_Ttest_cmd_arr = new string[] { "*RST", "TRAC:CLE", "TRAC:POIN 3600",  "SENS:FUNC 'TEMP', (@102)", "SENS:TEMP:TRAN TC, (@102)", "SENS:TEMP:TC:TYPE K, (@102)", "SENS:TEMP:TC:RJUN:RSEL INT, (@102)", "SENS:TEMP:ODET ON, (@102)", "TEMP:NPLC 1, (@102)",
	//    "ROUT:SCAN (@102)", "ROUT:SCAN:COUN:SCAN 1" };

	string[] mb_6510_set_Ttest_cmd_arr = new string[] { "*RST", "TRAC:CLE", "TRAC:POIN 3600", "SENS:FUNC 'TEMP', (@102)", "SENS:TEMP:TRAN TC, (@102)", "SENS:TEMP:TC:TYPE K, (@102)", "SENS:TEMP:TC:RJUN:RSEL INT, (@102)", "SENS:TEMP:ODET ON, (@102)", "TEMP:NPLC 1, (@102)", "ROUT:CLOS (@102)" };


	string[] mb_6510_set_test_cmd_arr = new string[] { "*RST", "SENS:FUNC 'VOLT:DC', (@101)", "SENS:VOLT:RANG 10, (@101)", "SENS:VOLT:NPLC 10, (@101)", "DISP:VOLT:DIG 4, (@101)",
														"SENS:VOLT:DC:AZER ON, (@101)",  "SENS:FUNC 'CURR:DC', (@122)", "SENS:CURR:NPLC 10, (@122)",
														 "SENS:FUNC 'TEMP', (@102)", "SENS:TEMP:TRAN TC, (@102)", "SENS:TEMP:TC:TYPE K, (@102)", "SENS:TEMP:TC:RJUN:RSEL INT, (@102)", "SENS:TEMP:ODET ON, (@102)",
														 "ROUT:SCAN:COUN:SCAN 10", "ROUT:SCAN CRE (@101, 102, 122)" };

	string[] mb_6010_scan_current_cmd_arr = new string[] { "*RST", "TRAC:CLE", "SENS:FUNC 'CURR:DC', (@121)", "SENS:CURR:NPLC 0.0005, (@121)", "SENS:CURR:RANG 3,(@121)", "ROUT:SCAN (@121)", "ROUT:SCAN:CREate (@121)", "ROUT:SCAN:COUNt:SCAN 701",
															   "ROUT:SCAN:INTerval 0.0001"};

	string[] mb_6010_start_get_scan_result_cmd_arr = new string[] { "TRAC:CLE", "INIT", "TRAC:DATA? 1, 700, \"defbuffer1\",READ", "ABORt" };


	public bool Connect_to_meter_6510()
	{
		//Cursor.Current = Cursors.WaitCursor;
		try
		{
			string[] resources = ResourceManager.GetLocalManager().FindResources("USB?*");
			foreach (var str in resources)
			{
				//SetupControlState(true);
				if (str.Contains("0x6510"))
				{
					mbSession_6510 = (MessageBasedSession)ResourceManager.GetLocalManager().Open(str);
				}
			}

			if (mbSession_6510 != null)
			{
				return true;
			}
			else
			{
				return false;
			}
		}
		catch (InvalidCastException)
		{
			Console.WriteLine("Resource selected must be a message-based session");
			return false;
		}
		catch (Exception exp)
		{
			Console.WriteLine(exp.Message);
			return false;
		}
		finally
		{
			//Cursor.Current = Cursors.Default;
		}
	}


	public void Disconnect_to_meter_6510()
	{
		//Cursor.Current = Cursors.WaitCursor;

		try
		{
			//if (mbSession_6510 != null)
				mbSession_6510.Dispose();
			//SetupControlState(true);
		}
		catch (InvalidCastException)
		{
			Console.WriteLine("Resource selected must be a message-based session");
		}
		catch (Exception exp)
		{
			Console.WriteLine(exp.Message);
		}
		finally
		{
			//Cursor.Current = Cursors.Default;
		}
	}


	private void mbSession_write(MessageBasedSession mbSession, string text)
	{
		try
		{
			mbSession.Write(text);
		}
		catch (Exception exp)
		{
			Console.WriteLine(exp.Message);
		}

	}

	public void Meter_6510_write(string text)
	{
		mbSession_write(mbSession_6510, text);
	}


	public void Meter_6510_set_voltage()
	{

		foreach (string text in mb_6510_set_Vtest_cmd_arr)
		{
			mbSession_write(mbSession_6510, text);
			Thread.Sleep(10);
		}

	}

	public decimal Meter_6510_get_voltage()
	{
		mbSession_write(mbSession_6510, "INIT");

		Thread.Sleep(2000);

		string responseString_volt = mbSession_6510.Query("FETCH?");

		return Decimal.Parse(responseString_volt, System.Globalization.NumberStyles.Float);
	}

	public void Meter_6510_set_current()
	{

		foreach (string text in mb_6510_set_Itest_cmd_arr)
		{
			mbSession_write(mbSession_6510, text);
			Thread.Sleep(10);
		}

	}

	public decimal Meter_6510_get_current()
	{
		mbSession_write(mbSession_6510, "INIT");

		Thread.Sleep(2000);

		string responseString_curr = mbSession_6510.Query("FETCH?");

		return Decimal.Parse(responseString_curr, System.Globalization.NumberStyles.Float);
	}

	public void Meter_6510_set_temperature()
	{

		foreach (string text in mb_6510_set_Ttest_cmd_arr)
		{
			mbSession_write(mbSession_6510, text);
			Thread.Sleep(10);
		}

	}

	public decimal Meter_6510_get_temperature()
	{
		string responseString_temp = mbSession_6510.Query("READ?");

		return Decimal.Parse(responseString_temp, System.Globalization.NumberStyles.Float);
	}

	public void Meter_6510_set_scan()
	{
		foreach (string text in mb_6010_scan_current_cmd_arr)
		{
			mbSession_6510.Write(text);
			mbSession_6510.Query("SYST:ERR?");
			mbSession_6510.Query("*OPC?");
		}
	}


	public void Meter_6510_start_scan()
	{
		//clear buffer
		mbSession_write(mbSession_6510, mb_6010_start_get_scan_result_cmd_arr[0]);
		Thread.Sleep(200);
		mbSession_6510.Query("SYST:ERR?");
		Thread.Sleep(100);
		mbSession_6510.Query("*OPC?");
		Thread.Sleep(100);

		//start scan
		mbSession_write(mbSession_6510, mb_6010_start_get_scan_result_cmd_arr[1]);

	}

	public string Meter_6510_get_scan_result()
	{
		//return mbSession_6510.Query(mb_6010_start_get_scan_result_cmd_arr[2]);

        try
        {
            return mbSession_6510.Query(mb_6010_start_get_scan_result_cmd_arr[2]);
        }
        catch
        {
            return "0";
        }

    }

	public void Meter_6510_get_abort_scan()
	{
		mbSession_write(mbSession_6510, mb_6010_start_get_scan_result_cmd_arr[3]);

	}

	public void Meter_6510_set_test()
	{

		foreach (string text in mb_6510_set_test_cmd_arr)
		{
			mbSession_write(mbSession_6510, text);
			Thread.Sleep(10);
		}

	}

	public decimal Meter_6510_get_test()
	{
		decimal temperature = 0;

		mbSession_write(mbSession_6510, "INIT");

		Thread.Sleep(2000);

		string responseString_temp = mbSession_6510.Query("FETCH?");

		temperature = Decimal.Parse(responseString_temp, System.Globalization.NumberStyles.Float);

		return temperature;
	}
	public void Meter_6510_reset()
	{
		mbSession_6510.Write("*RST");
	}

	public void Set_volt_temp_scan_init(int port_num)
	{
		string volt_port = "";
		string temp_port = "";
		string all_port = "";


		if (port_num > 9)
			return;
		else if (port_num < 10 && port_num > 1)
		{
			volt_port = "(@101:10" + port_num.ToString() + ")";
			temp_port = "(@111:11" + port_num.ToString() + ")";
			all_port = "(@101:10" + port_num.ToString() + ", 111:11" + port_num.ToString() + ")";
		}
		else if (port_num == 1)
		{
			volt_port = "(@101)";
			temp_port = "(@111)";
			all_port = "(@101, 111)";
		}



		Meter_6510_reset();
		Thread.Sleep(100);

		// set voltage port.
		Meter_6510_write("SENS:FUNC 'VOLT:DC', " + volt_port);
		Thread.Sleep(100);

		Meter_6510_write("SENS:VOLT:RANG 1, " + volt_port);
		Thread.Sleep(100);
		Meter_6510_write("SENS:VOLT:NPLC 1, " + volt_port);
		Thread.Sleep(100);
		Meter_6510_write("DISP:VOLT:DIG 4, " + volt_port);
		Thread.Sleep(100);
		Meter_6510_write("SENS:VOLT:DC:AZER ON, " + volt_port);
		Thread.Sleep(100);




		//set temperature port.
		Meter_6510_write("SENS:FUNC 'VOLT:DC', " + temp_port);
		Thread.Sleep(100);
		Meter_6510_write("SENS:FUNC 'TEMP', " + temp_port);
		Thread.Sleep(100);
		Meter_6510_write("SENS:TEMP:TRAN TC, " + temp_port);
		Thread.Sleep(100);
		Meter_6510_write("SENS:TEMP:TC:TYPE K, " + temp_port);
		Thread.Sleep(100);
		Meter_6510_write("SENS:TEMP:TC:RJUN:RSEL INT, " + temp_port);
		Thread.Sleep(100);
		Meter_6510_write("SENS:TEMP:ODET ON, " + temp_port);
		Thread.Sleep(100);


		Meter_6510_write("ROUTe:SCAN:COUNt:SCAN 1");
		Thread.Sleep(100);

		Meter_6510_write(":ROUT:DEL 0.01, " + all_port);
		Thread.Sleep(100);

		Meter_6510_write("ROUTe:SCAN:CREate " + all_port);
		Thread.Sleep(100);
	}

	public void Start_Volt_Temp_Scan()
	{
		Meter_6510_write("INIT");
	}

	public string Get_Volt_Temp_result(int port_num)
	{
		string cmd = "TRAC:DATA? 1, " + (port_num * 2).ToString() + ", \"defbuffer1\",READ";
		return mbSession_6510.Query(cmd);
	}
}