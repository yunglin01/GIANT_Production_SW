using System;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.IO;
using System.Windows.Controls;
using System.Data.SqlTypes;
using System.Data;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using NationalInstruments.Restricted;

namespace testwork
{
    public enum DBConnState
    {
        NoThing,
        Disconnected,
        Connected

    }

    public class Config
    {
        public static string path = @".\Config.txt";
        public static string PROD_DB = "TRP";
        public static string TEST_DB = "TRP_TEST";

        //從Config檔案中取得的資訊
        public const string DB_IP_SERVER = "[DB_IP_SERVER]";
        public const string DB_NAME = "[DB_NAME]";
        public const string TESTPROG_NO = "[TESTPROG NO]";
        public const string LINE_ID = "[LINE ID]";
        public const string STEP_ID = "[STEP ID]";
        public const string FW_PATH = "[FW PATH]";
        public const string NET_PATH = "[NET PATH]";
        public const string BARCODE_SCANNER_COMPORT = "[BARCODE SCANNER COMPORT]";
        public const string HEIGHT_GAGE_COMPORT = "[HEIGHT GAGE COMPORT]";

        public static string DB_IP_Server = "";
        public static string DB_Name = "";
        public static string TestProg_NO = "";
        public static string Line_ID = "";
        public static string Step_ID = "";
        public static string FW_Path = "";
        public static string NET_Path = "";
        public static string Barcode_Scanner_Comport = "";
        public static string Height_Gage_comport = "";

        //從DB取得的資訊
        public const string TESTPROG_EXE = "[TESTPROG_EXE]";
        public const string TESTPROG_VER = "[TESTPROG_VER]";
        public const string STEP_ID_REQ = "[STEP_ID_REQ]";
        public const string DB_IP_REQ = "[DB_IP_REQ]";
        public const string RECIPE_ID = "[RECIPE_ID]";
        public const string PRODFLOW_ID = "[PRODFLOW_ID]";
        public const string PRODFLOW_SEQ = "[PRODFLOW_SEQ]";
        public const string JIG_ID = "[JIG_ID]";

        public static string TestProg_exe = "";
        public static string TestProg_ver = "";
        public static string Step_ID_Req = "";
        public static string DB_IP_Req = "";
        public static string Recipe_ID = ""; //DB正常時,才會有值
        public static string ProdFlow_ID = "";
        public static string ProdFlow_Seq = "";
        public static string Jig_ID = "";

        public static DataTable dtRecipe = new DataTable();

        public static bool bCan_Run_Flag = true;

        static SQLManager oDB = new SQLManager();


        public static void Read_Config(bool bSaveFlag)
        {
            DB_IP_Server = Read_Config_String(DB_IP_SERVER);
            if (DB_Name.Length == 0)
                DB_Name = Read_Config_String(DB_NAME);
            TestProg_NO = Read_Config_String(TESTPROG_NO);
            Line_ID = Read_Config_String(LINE_ID);
            Step_ID = Read_Config_String(STEP_ID);
            FW_Path = Read_Config_String(FW_PATH);
            NET_Path = Read_Config_String(NET_PATH);
            bSaveFlag = CheckServerConfig() || bSaveFlag;
            Barcode_Scanner_Comport = Read_Config_String(BARCODE_SCANNER_COMPORT);
            Height_Gage_comport = Read_Config_String(HEIGHT_GAGE_COMPORT);

            //設定Server與Local SQL DB連結字串
            SQLControl.ReConnect();

            try
            {
                string sqlstr = "";

                if (SQLControl.DBConnState_Server == DBConnState.Connected)
                {
                    DataTable dtTestInfo = new DataTable();
                    sqlstr += " select a.TESTPROG_EXE, b.TESTPROG_VER, a.PROD_ID,";
                    sqlstr += "        d.STEP_ID, ISNULL(e.DB_IP, '') as DB_IP,";
                    sqlstr += "        d.RECIPE_ID, c.PRODFLOW_ID , d.PRODFLOW_SEQ, ISNULL(e.JIG_ID, '') as JIG_ID,";
                    sqlstr += "        ISNULL(d.STEP_ID_REQ, '') as STEP_ID_REQ_LIST,";
                    sqlstr += "        ISNULL(f.STEP_ID, '') as STEP_ID_REQ, ISNULL(f.DB_IP, '') as DB_IP_REQ";
                    sqlstr += " from TESTPROGRAM a left join TESTPROGRAM_VER b";
                    sqlstr += "                           on a.TESTPROG_NO = b.TESTPROG_NO";
                    sqlstr += "                    left join PRODFLOW c left join PRODFLOW_STEP d left join LINESTEP e";
                    sqlstr += "                                                                          on d.STEP_ID = e.STEP_ID";
                    sqlstr += "                                                                   left join LINESTEP f";
                    sqlstr += "                                                                          on charindex(f.STEP_ID, ISNULL(d.STEP_ID_REQ, '')) > 0";
                    sqlstr += "                                                on c.PRODFLOW_ID = d.PRODFLOW_ID";
                    sqlstr += "                           on a.PROD_ID = c.PROD_ID";
                    sqlstr += " where a.TESTPROG_NO = '" + TestProg_NO + "'";

                    sqlstr += " and ((isdate(b.INVAILD_DATE) = 0) or (isdate(b.INVAILD_DATE) <> 0 and b.INVAILD_DATE >= getdate()))";
                    sqlstr += " and b.RELEASE_FLAG = 'Y'";
                    sqlstr += " and b.RELEASE_DATE <= getdate()";

                    sqlstr += " and ((isdate(c.INVAILD_DATE) = 0) or (isdate(c.INVAILD_DATE) <> 0 and c.INVAILD_DATE >= getdate()))";
                    sqlstr += " and c.RELEASE_FLAG = 'Y'";
                    sqlstr += " and c.RELEASE_DATE <= getdate()";

                    sqlstr += " and c.PROD_ID = e.PROD_ID";
                    sqlstr += " and e.LINE_ID = '" + Line_ID + "'";
                    sqlstr += " and (ISNULL(f.PROD_ID, '') = '' or c.PROD_ID = f.PROD_ID)";
                    sqlstr += " and (ISNULL(f.LINE_ID, '') = '' or f.LINE_ID = '" + Line_ID + "')";
                    sqlstr += " and d.STEP_ID = '" + Step_ID + "'";
                    sqlstr += " and (charindex(a.PROD_ID, e.JIG_ID) > 0 or e.JIG_ID is null)";

                    try
                    {
                        dtTestInfo = SQLControl.oDB_Server.QuerySQL(sqlstr);
                    }
                    catch (Exception ex)
                    {
                    }

                    if (dtTestInfo.Rows.Count == 0)
                    {
                        TestProg_exe = "";
                        TestProg_ver = "";
                        Step_ID_Req = "";
                        DB_IP_Req = "";
                        Recipe_ID = "";
                        ProdFlow_ID = "";
                        ProdFlow_Seq = "";
                        Jig_ID = "";
                    }
                    else
                    {
                        TestProg_exe = dtTestInfo.Rows[0]["testprog_exe"].ToString();
                        TestProg_ver = dtTestInfo.Rows[0]["testprog_ver"].ToString();

                        Step_ID_Req = "";
                        DB_IP_Req = "";
                        for (int i = 0; i < dtTestInfo.Rows.Count;i++)
                        {
                            Step_ID_Req += dtTestInfo.Rows[i]["step_id_req"].ToString();
                            DB_IP_Req += dtTestInfo.Rows[i]["DB_IP_Req"].ToString();

                            if (i != (dtTestInfo.Rows.Count-1))
                            {
                                Step_ID_Req += ";";
                                DB_IP_Req += ";";
                            }
                        }

                        Recipe_ID = dtTestInfo.Rows[0]["recipe_id"].ToString();
                        ProdFlow_ID = dtTestInfo.Rows[0]["ProdFlow_ID"].ToString();
                        ProdFlow_Seq = dtTestInfo.Rows[0]["ProdFlow_Seq"].ToString();
                        Jig_ID = dtTestInfo.Rows[0]["Jig_ID"].ToString();
                    }

                    //取得Recipe參數
                    //不同的站點，以下Recipe不同
                    sqlstr = "";
                    sqlstr += " select param_seq, param_item, param_value";
                    sqlstr += " from RECIPE_PARAM";
                    sqlstr += " where recipe_id = '" + Recipe_ID + "'";
                    dtRecipe = SQLControl.oDB_Server.QuerySQL(sqlstr);

                    if (bSaveFlag)
                        Save_Config(); //同步DB的設定
                }
                else
                {
                    //DB斷線：從本機端作讀取
                    TestProg_exe = Read_Config_String(TESTPROG_EXE);
                    TestProg_ver = Read_Config_String(TESTPROG_VER);
                    Step_ID_Req = Read_Config_String(STEP_ID_REQ);
                    DB_IP_Req = Read_Config_String(DB_IP_REQ);
                    Recipe_ID = Read_Config_String(RECIPE_ID);
                    ProdFlow_ID = Read_Config_String(PRODFLOW_ID);
                    ProdFlow_Seq = Read_Config_String(PRODFLOW_SEQ);
                    Jig_ID = Read_Config_String(JIG_ID);

                    dtRecipe = new DataTable();
                    dtRecipe.Columns.Add("param_seq");
                    dtRecipe.Columns.Add("param_item");
                    dtRecipe.Columns.Add("param_value");

                    Read_Config_Param(); //讀取本機端的設定檔

                    if (bSaveFlag)
                        Save_Config(); //同步DB的設定
                }
            }
            catch (Exception ex)
            {
    
            }
        }

        public static void Read_Config_Param()
        {
            string line;
            try
            {
                System.IO.StreamReader file = new System.IO.StreamReader(path);
                while ((line = file.ReadLine()) != null)
                {
                    Console.WriteLine(line);
                    if (line.Contains("DB離線參數設定"))
                    {
                        while ((line = file.ReadLine()) != null)
                        {

                            string[] str_arr = line.Split(',');
                            if (str_arr.Length == 3)
                                 dtRecipe.Rows.Add(str_arr[0], str_arr[1], str_arr[2]);
                        }
                        break;
                    }
                }

                file.Close();
            }
            catch
            {
            }
        }

        public static string Read_Config_String(string text)
        {
            string line;
            string target_text = "";
            try
            {
                if (!File.Exists(Config.path))
                {
                    Config.New_Config();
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
        public static string Read_Config_String(string sFilePath, string text)
        {
            string line;
            string target_text = "";
            try
            {

                System.IO.StreamReader file = new System.IO.StreamReader(sFilePath);
                while ((line = file.ReadLine()) != null)
                {
                    Console.WriteLine(line);
                    if (line.Contains(text))
                    {
                        string[] str_arr = line.Split(',');
                        target_text = str_arr[1];
                        break;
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
                        sw.WriteLine(DB_IP_SERVER + "," + "192.168.191.168");
                        sw.WriteLine(DB_NAME + "," + TEST_DB);
                        sw.WriteLine(TESTPROG_NO + ",P_RDJ00");
                        sw.WriteLine(LINE_ID + ",01");
                        sw.WriteLine(STEP_ID + ",RD_S1");
                        sw.WriteLine(FW_PATH + "," + "D:\\report\\");
                        sw.WriteLine(NET_PATH + "," + "\\\\iss\\temp\\UlaTest");
                        sw.WriteLine(BARCODE_SCANNER_COMPORT + "," + "COM6");
                        sw.WriteLine(HEIGHT_GAGE_COMPORT + ",COM10");
                        sw.WriteLine("----------DB離線設定----------");
                        sw.WriteLine(TESTPROG_EXE + ",");
                        sw.WriteLine(TESTPROG_VER + ",");
                        sw.WriteLine(STEP_ID_REQ + ",");
                        sw.WriteLine(DB_IP_REQ + ",");
                        sw.WriteLine(RECIPE_ID + ",");
                        sw.WriteLine(PRODFLOW_ID + ",");
                        sw.WriteLine(PRODFLOW_SEQ + ",");
                        sw.WriteLine(JIG_ID + ",");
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
                    sw.WriteLine(DB_IP_SERVER + "," + DB_IP_Server);
                    sw.WriteLine(DB_NAME + "," + DB_Name);
                    sw.WriteLine(STEP_ID + "," + Step_ID);
                    sw.WriteLine(LINE_ID + "," + Line_ID);
                    sw.WriteLine(TESTPROG_NO + "," + TestProg_NO);
                    sw.WriteLine(FW_PATH + "," + FW_Path);
                    sw.WriteLine(NET_PATH + "," + NET_Path);
                    sw.WriteLine(BARCODE_SCANNER_COMPORT + "," + Barcode_Scanner_Comport);
                    if (Step_ID == "RD_S4")
                    {
                        sw.WriteLine(HEIGHT_GAGE_COMPORT + "," + Height_Gage_comport);
                    }
                    sw.WriteLine("----------DB離線設定----------");
                    sw.WriteLine(TESTPROG_EXE + "," + TestProg_exe);
                    sw.WriteLine(TESTPROG_VER + "," + TestProg_ver);
                    sw.WriteLine(STEP_ID_REQ + "," + Step_ID_Req);
                    sw.WriteLine(DB_IP_REQ + "," + DB_IP_Req);
                    sw.WriteLine(RECIPE_ID + "," + Recipe_ID);
                    sw.WriteLine(PRODFLOW_ID + "," + ProdFlow_ID);
                    sw.WriteLine(PRODFLOW_SEQ + "," + ProdFlow_Seq);
                    sw.WriteLine(JIG_ID + "," + Jig_ID);
                    sw.WriteLine("----------DB離線參數設定----------");
                    for (int i = 0; i < dtRecipe.Rows.Count; i++)
                    {
                        sw.WriteLine(dtRecipe.Rows[i]["PARAM_SEQ"].ToString() + "," + dtRecipe.Rows[i]["PARAM_ITEM"].ToString() + "," + dtRecipe.Rows[i]["PARAM_VALUE"].ToString());
                    }

                    sw.Close();
                }
            }
            catch
            {

            }
        }

        public static bool CheckNetStatus(bool bAcceptLocal_Flag)
        {
            //取得本機乙太網路IP
            string sIP_tmp = "";

            foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.NetworkInterfaceType == NetworkInterfaceType.Ethernet && ni.OperationalStatus == OperationalStatus.Up)
                {
                    foreach (UnicastIPAddressInformation ip in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (ip.Address.AddressFamily == AddressFamily.InterNetwork)
                        {
                            sIP_tmp = ip.Address.ToString();
                        }
                    }
                }
            }

            if (sIP_tmp.Length > 0)
                return true;
            else if (bAcceptLocal_Flag && (Config.Step_ID_Req.Length == 0 || Config.DB_IP_Req.IndexOf("127.0.0.1") >= 0))
                return true;
            else
                return false;
        }

        public static bool CheckServerConfig()
        {
            if (CheckNetStatus(false) == false)
                return false;

            string sTmp = "";
            try
            {
                if (File.Exists(Config.NET_Path + "\\ServerConfig.txt"))
                {
                    sTmp = Read_Config_String(Config.NET_Path + "\\ServerConfig.txt", DB_IP_SERVER);
                    if (sTmp.Length > 0 && Config.DB_IP_Server != sTmp)
                    {
                        Config.DB_IP_Server = sTmp;
                        return true;
                    }
                    else
                    {
                        return false;
                    }
                }
            }
            catch (Exception ex)
            {
            }
            return false;
        }
    }
}
