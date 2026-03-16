using System;
using System.Collections.Generic;
using System.Text;
using System.Diagnostics;
using System.IO;
using System.Management;
using testwork;
public enum CMDEvent
{
    Get_nrf52_sn_fail,
    ERROR,
    Fail,
    Verified_OK,
    System_reset,
    Read_Mac_Address
}

public enum CMD_Command
{
    nothing,
    reset_chip,
    program_chip,
    read_chip_mac,
}

internal class CMD_Process
{
    public delegate void CMDEvent_Event_Handler(CMDEvent evt);
    public event CMDEvent_Event_Handler onCMD_Event;

    public Process CMD = new Process();
    public string last_fw_path = "";
    public ulong chip_mac_address = 0;
    CMD_Command cMD_Command = CMD_Command.nothing;
    bool is_nrf52_sn = false;
    bool is_program = false;
    string nrf52_sn = "";
#if false
    public const string nrfjprog_exe_path = @".\nrfjprog\nrfjprog.exe";
#else
    public const string nrfjprog_exe_path = "nrfjprog";
#endif
    public CMD_Process()
    {
        CMD.StartInfo.FileName = "cmd.exe";
        CMD.StartInfo.UseShellExecute = false;
        CMD.StartInfo.CreateNoWindow = true;
        CMD.StartInfo.RedirectStandardInput = true;
        CMD.StartInfo.RedirectStandardOutput = true;
        CMD.StartInfo.RedirectStandardError = true;

        CMD.OutputDataReceived += CMD_DataReceivedEventHandler;
        CMD.ErrorDataReceived += CMD_DataReceivedEventHandler;

        CMD.Start();

        CMD.BeginErrorReadLine();
        CMD.BeginOutputReadLine();
    }
    void CMD_DataReceivedEventHandler(object sender, DataReceivedEventArgs e)
    {
        Debug.WriteLine(e.Data);
        if (is_nrf52_sn)
        {
            if (e.Data.Length == 9 || e.Data.Length == 10)
            {
                is_nrf52_sn = false;
                nrf52_sn = e.Data;

                switch (cMD_Command)
                {
                    case CMD_Command.nothing:
                        {
                            break;
                        }
                    case CMD_Command.reset_chip:
                        {
                            CMD.StandardInput.WriteLine(nrfjprog_exe_path + @" -f NRF52 -s " + nrf52_sn + " -r");
                            cMD_Command = CMD_Command.nothing;
                            break;
                        }
                    case CMD_Command.program_chip:
                        {
                            //FW路徑不能有空白
                            is_program = false;
                            CMD.StandardInput.WriteLine(nrfjprog_exe_path + @" -f NRF52 -s " + nrf52_sn + " --recover ");
                            CMD.StandardInput.WriteLine(nrfjprog_exe_path + @" -f NRF52 -s " + nrf52_sn + " --program " + last_fw_path + " --chiperase --verify -r");
                            cMD_Command = CMD_Command.nothing;
                            break;
                        }
                    case CMD_Command.read_chip_mac:
                        {
                            CMD.StandardInput.WriteLine(nrfjprog_exe_path + @" -f NRF52 -s " + nrf52_sn + " --memrd 0x100000a4 --w 8 --n 6");
                            cMD_Command = CMD_Command.nothing;
                            break;
                        }
                    default:
                        {
                            break;
                        }
                }
            }
            else if (e.Data.Contains("nrfjprog -i") || e.Data == "")
            {

            }
            else
            {
                is_nrf52_sn = false;
                onCMD_Event(CMDEvent.Get_nrf52_sn_fail);
            }
        }

        if (e.Data.Contains("ERROR"))
        {
            onCMD_Event(CMDEvent.ERROR);
        }
        else if (e.Data.Contains("Fail"))
        {
            onCMD_Event(CMDEvent.Fail);
        }
        else if (e.Data.Contains("Verified OK") || e.Data.Contains("Verify successful"))
        {
            is_program = true;
        }
        else if (e.Data.Contains("Run."))
        {
            if (is_program)
            {
                is_program = false;
                onCMD_Event(CMDEvent.Verified_OK);
            }
            else
            {
                onCMD_Event(CMDEvent.System_reset);
            }
        }
        else if (e.Data.Contains("0x100000A4:"))
        {
            string[] arr = e.Data.Split(": ")[1].Substring(0, 17).Split(' ');
            byte[] array = new byte[arr.Length + 2];
            for (int i = 0; i < arr.Length; i++)
            {
                array[i] = Convert.ToByte(arr[i], 16);
            }
            array[5] |= 0xC0;       //mac address rule
            chip_mac_address = BitConverter.ToUInt64(array);
            onCMD_Event(CMDEvent.Read_Mac_Address);
        }
    }

    public bool Reset_chip()
    {
        is_program = false;

        if (Seatch_nrf52())
        {
            cMD_Command = CMD_Command.reset_chip;
            return true;
        }
        return false;
    }
    public bool Read_chip_MacAddress()
    {
        is_program = false;

        if (Seatch_nrf52())
        {
            cMD_Command = CMD_Command.read_chip_mac;
            return true;
        }
        return false;
    }

    public bool start_program()
    {
        is_program = true;

        if (Seatch_nrf52())
        {
            cMD_Command = CMD_Command.program_chip;
            return true;
        }
        return false;
    }
    public bool Seatch_nrf52()
    {
        string comport_name;

        Console.WriteLine("The following serial ports were found:");
        ManagementObjectSearcher searcher =
        new ManagementObjectSearcher("root\\CIMV2", "SELECT * FROM Win32_PnPEntity");

        foreach (ManagementObject queryObj in searcher.Get())
        {
            if (queryObj["Caption"] != null)
            {
                if (queryObj["Caption"].ToString().Contains("JLink CDC UART Port"))
                {
                    Console.WriteLine("serial port : {0}", queryObj["Name"]);
                    Console.WriteLine("{0}", queryObj["Name"]);
                    int start_index = queryObj["Name"].ToString().IndexOf("(") + 1;
                    int comport_name_length = queryObj["Name"].ToString().IndexOf(")") - start_index;
                    comport_name = queryObj["Name"].ToString().Substring(start_index, comport_name_length);

#if false
                    CMD.StandardInput.WriteLine(@"cd /d " + Environment.CurrentDirectory);
#endif
                    CMD.StandardInput.WriteLine(nrfjprog_exe_path + " -i");

                    is_nrf52_sn = true;
                    return true;
                }

            }
        }
        return false;
    }

}

