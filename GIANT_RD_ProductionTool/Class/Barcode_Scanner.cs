using System;
using System.IO;
using System.Collections.Generic;
using System.Text;
using System.IO.Ports;
using System.Threading;
using System.Diagnostics;

class Barcode_Scanner
{
    public delegate void ScannerDataReceivedEventHandler(string Data);
    public event ScannerDataReceivedEventHandler Scanner_Handler;

    SerialPort barcode_scanner;
    public bool Serial_Port_Init(string comport)
    {
        if (barcode_scanner == null)
        {
            barcode_scanner = new SerialPort(comport, 115200, System.IO.Ports.Parity.None, 8, StopBits.One);
        }
        else
        {
            Scanner_Handler = null;
            return true;
        }

        try
        {
            barcode_scanner.DataReceived += new System.IO.Ports.SerialDataReceivedEventHandler(comport_DataReceived);
            barcode_scanner.Open();
            barcode_scanner.DiscardInBuffer();

            return true;
        }
        catch
        {
            barcode_scanner.Close();
            //barcode_scanner.Dispose();
            barcode_scanner = null;
            GC.Collect();
            //MessageBox.Show(String.Format("無法連接序列阜: {0}", barcode_scanner_comport));
            //Environment.Exit(Environment.ExitCode);
            return false;
        }
    }
    private void comport_DataReceived(Object sender, SerialDataReceivedEventArgs e)
    {
        var bar_code_text = "";

        Byte[] buffer = new Byte[1024];
        Int32 length = (sender as SerialPort).Read(buffer, 0, buffer.Length);
        Array.Resize(ref buffer, length);

        for (int i = 0; i < buffer.Length - 1; i++)
        {
            bar_code_text += Convert.ToChar(buffer[i]);
        }
        Scanner_Handler(bar_code_text);
    }
    public void Serial_Port_Close()
    {
        if (barcode_scanner != null)
        {
            barcode_scanner.Close();
            barcode_scanner = null;
            GC.Collect();
        }
    }
}
