using System;
using System.IO.Ports;
using System.Diagnostics;
using System.Collections.Generic;
using System.Text;
using testwork;

class HeightGage_SWISS
{
	private static SerialPort serialPort;
	delegate void Display(Byte[] buffer);

	private byte[] byteBuffers = null;
	private bool receiveState = true;
	private Decimal MeasurementData;

	private volatile bool IsWaitingData = false;
	private UInt32 timeout_cnt = 0;

	public bool HeightGage_Init(string comport)
	{
		if (serialPort == null)
		{
			serialPort = new SerialPort(comport, 4800, System.IO.Ports.Parity.Even, 7, StopBits.Two);
		}
		else
		{
			return true;
		}

		try
		{
			serialPort.DtrEnable = true;
			serialPort.RtsEnable = true;
			serialPort.ReadTimeout = 500;
			serialPort.WriteTimeout = 500;
			serialPort.DataReceived += new System.IO.Ports.SerialDataReceivedEventHandler(serialPort_dataEventHandler);

			serialPort.Open();
			serialPort.DiscardOutBuffer();
			serialPort.DiscardInBuffer();
			return true;
		}
		catch
		{
			serialPort.Close();
			//barcode_scanner.Dispose();
			serialPort = null;
			GC.Collect();
			//MessageBox.Show(String.Format("無法連接序列阜: {0}", barcode_scanner_comport));
			//Environment.Exit(Environment.ExitCode);
			return false;
		}

		//serialPort.Encoding = System.Text.Encoding.ASCII;
		//byteBuffers = null;

		//serialPort.DiscardInBuffer();
		//serialPort.DiscardOutBuffer();
		//byteBuffers = null;
		//receiveState = true;

		//return true;
	}

	public bool SerialPort_Close()
	{
		serialPort.DtrEnable = false;
		serialPort.RtsEnable = false;
		serialPort.Close();

		serialPort.Dispose();
		byteBuffers = null;

		if (serialPort.IsOpen)
		{
			return false;
		}
		else
		{
			return true;
		}
	}

	public Decimal Request_Measure_value()
	{
		if (!IsWaitingData)
		{
			serialPort.Write("?");

			IsWaitingData = true;
			timeout_cnt = 250000000;

			while (IsWaitingData && timeout_cnt > 0)
			{
				timeout_cnt--;
			}

			Debug.WriteLine(timeout_cnt);
			if (timeout_cnt == 0)
			{
				Debug.WriteLine("TIMEOUT");
				IsWaitingData = false;

				return 9999;
			}
			else
			{
				return MeasurementData;
			}
		}
		return 9999;
	}

	private void serialPort_dataEventHandler(object sender, SerialDataReceivedEventArgs e)
	{
		byte workbyte;

		if (serialPort.IsOpen == false)
		{
			HeightGage_Init(Config_Tool.HeightGage_comport);
			return;
        }

		while (serialPort.BytesToRead > 0)
		{
			workbyte = (byte)serialPort.ReadByte();
			if (workbyte == 13) // CR (carriage return)
			{
				if (byteBuffers.Length > 0)
				{
					System.Text.Encoding workEncoding = System.Text.Encoding.Default;
					var Value = workEncoding.GetString(byteBuffers, 0, byteBuffers.Length);
					try
					{
						MeasurementData = Convert.ToDecimal(Value);
                        IsWaitingData = false;
                    }
					catch (Exception ex)
					{
                        Debug.WriteLine("MeasurementData" + MeasurementData.ToString());
                    }
                    byteBuffers = null;
                    //Debug.WriteLine(MeasurementData);
                }
				receiveState = true;
			}
			else if (receiveState)
			{
				receiveState = false;
				byte[] workBytes = new byte[1];
				workBytes[0] = workbyte;
				byteBuffers = workBytes;

			}
			else
			{
				byte[] workBytes = new byte[byteBuffers.Length + 1];
				byteBuffers.CopyTo(workBytes, 0);
				workBytes[byteBuffers.Length] = workbyte;
				byteBuffers = workBytes;
			}
		}
	}
}

