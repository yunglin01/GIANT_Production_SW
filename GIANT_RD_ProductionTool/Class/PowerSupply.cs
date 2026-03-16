using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NationalInstruments.VisaNS;
using System.Threading;

public class PowerSupply
{
    public readonly string[] mb_2200_init_cmd_arr_custom = new string[] { "*RST", "SOURCE:FUNC:MODE FIX", "SOURCE:VOLT ",
                                                  "SOURCE:CURR  ", "OUTPUT:STATE ON" };

    private MessageBasedSession mbSession_2200;

    public bool Connect_to_2200()
    {
        //Cursor.Current = Cursors.WaitCursor;

        try
        {
            string[] resources = ResourceManager.GetLocalManager().FindResources("USB?*");
            foreach (var str in resources)
            {
                if (str.Contains("0x2200"))
                {
                    mbSession_2200 = (MessageBasedSession)ResourceManager.GetLocalManager().Open(str);
                    if (mbSession_2200 != null)
                    {
                        break;
                    }
                }
            }

            if (mbSession_2200 != null)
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

    public void Disconnect_to_2200()
    {
        //Cursor.Current = Cursors.WaitCursor;

        try
        {
            mbSession_2200.Dispose();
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
            if (mbSession != null)
                mbSession.Write(text);
        }
        catch
        {
            Console.WriteLine("mbSession_write FAIL");
        }
    }
    public void Power_supply_start_custom(string voltage, string current)
    {
        mbSession_write(mbSession_2200, "SOURCE:FUNC:MODE FIX");
        Thread.Sleep(10);

        mbSession_write(mbSession_2200, "SOURCE:VOLT " + voltage + "V");
        Thread.Sleep(10);

        mbSession_write(mbSession_2200, "SOURCE:CURR  " + current + "A");
        Thread.Sleep(10);
    }

    public void Power_supply_output_on()
    {
        mbSession_write(mbSession_2200, "OUTPUT:STATE ON");
        Thread.Sleep(10);
    }

    public void Power_supply_output_off()
    {
        mbSession_write(mbSession_2200, "OUTPUT:STATE OFF");
        Thread.Sleep(10);
    }

    public decimal Power_supply_read_curr()
    {
        decimal current = 0;
        try
        {
            string responseString_curr = mbSession_2200.Query("MEAS:CURR?");

            current = Decimal.Parse(responseString_curr, System.Globalization.NumberStyles.Float);
        }
        catch
        {
            current = 0;
        }
        Console.WriteLine("current:{0}", current);
        return current;
    }

    public decimal Power_supply_read_volt()
    {
        string responseString_volt = mbSession_2200.Query("MEAS:VOLT?");
        try
        {
            return Decimal.Parse(responseString_volt, System.Globalization.NumberStyles.Float);
        }
        catch
        {
            return 0;
        }
        //return voltage;
    }

    public void Power_supply_stop()
    {
        mbSession_2200.Write("OUTPUT:STATE OFF");
        Thread.Sleep(10);
    }
}



